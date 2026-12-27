using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Xsl;

/// <summary>Reads troops, items and skills from the game's own data files. Only reads.</summary>
class Item
{
    public string Id, Name;
    public float Kg;
    public List<string> Kinds = new List<string>();
    public bool Horse;
}

class Troop
{
    public string Id, Name, Occupation, Culture, File, Group;
    public bool Template, Hidden;
    public int Level;
    public Dictionary<string, int> Skills = new Dictionary<string, int>();
    /// <summary>One list of items per set of battle gear.</summary>
    public HashSet<string> Next = new HashSet<string>();
    public List<List<(string slot, Item item)>> Gear = new List<List<(string, Item)>>();
}

class GameData
{
    public readonly Dictionary<string, Item> Items = new Dictionary<string, Item>();
    public readonly Dictionary<string, Troop> Troops = new Dictionary<string, Troop>();
    /// <summary>Characters named by more than one module, with the skills and sets of gear they had by the first.</summary>
    public readonly Dictionary<string, (int skills, int sets)> Merged = new Dictionary<string, (int, int)>();
    public readonly HashSet<string> MissingItems = new HashSet<string>();
    /// <summary>Characters whose file fills one slot twice.</summary>
    public readonly SortedSet<string> Twice = new SortedSet<string>();

    /// <summary>
    /// With customBattle, only the files the modules load there. Most bandits and quest fighters aren't among them, and the
    /// militia have lower skills: a campaign has a second set of the same name.
    /// </summary>
    public GameData(string gameFolder, bool customBattle = false)
    {
        string[] modules = { "Native", "SandBoxCore", "SandBox", "StoryMode", "CustomBattle", "NavalDLC" };
        var files = new List<(string path, XElement root)>();
        foreach (string module in modules)
        {
            string folder = Path.Combine(gameFolder, "Modules", module, "ModuleData");
            if (!Directory.Exists(folder)) continue;
            HashSet<string> elsewhere = customBattle ? NotInCustomBattle(Path.Combine(gameFolder, "Modules", module, "SubModule.xml")) : new HashSet<string>();
            foreach (string path in Directory.EnumerateFiles(folder, "*.xml", SearchOption.AllDirectories))
            {
                if (path.Contains("Languages") || elsewhere.Contains(Path.GetFileNameWithoutExtension(path).ToLowerInvariant())) continue;
                try { files.Add((path, Changed(gameFolder, XElement.Load(path)))); } catch (XmlException) { }
            }
        }

        var kinds = new List<(string id, string kind, HashSet<string> pieces)>();
        var templates = new Dictionary<string, List<string>>();
        var weights = new Dictionary<string, float>();
        foreach (var (_, root) in files)
        {
            foreach (XElement d in root.Name == "WeaponDescriptions" ? root.Elements("WeaponDescription") : Enumerable.Empty<XElement>())
                kinds.Add((At(d, "id"), At(d, "weapon_class"), d.Descendants("AvailablePiece").Select(p => At(p, "id")).ToHashSet()));
            foreach (XElement t in root.Name == "CraftingTemplates" ? root.Elements("CraftingTemplate") : Enumerable.Empty<XElement>())
                templates[At(t, "id")] = t.Descendants("WeaponDescription").Select(w => At(w, "id")).ToList();
            foreach (XElement p in root.Name == "CraftingPieces" ? root.Elements("CraftingPiece") : Enumerable.Empty<XElement>()) weights[At(p, "id")] = Number(p, "weight");
        }

        foreach (var (path, root) in files)
        {
            if (root.Name != "Items" || Path.GetFileName(path) == "mpitems.xml") continue;
            foreach (XElement e in root.Elements())
            {
                var item = new Item { Id = At(e, "id"), Name = Plain(At(e, "name")), Kg = Number(e, "weight") };
                item.Horse = At(e, "Type") == "Horse";
                if (e.Name == "CraftedItem")
                {
                    string[] pieces = e.Descendants("Piece").Select(p => At(p, "id")).ToArray();
                    if (templates.TryGetValue(At(e, "crafting_template") ?? "", out List<string> ways))
                    {
                        foreach (string way in ways)
                            foreach (var d in kinds.Where(k => k.id == way && pieces.All(k.pieces.Contains))) item.Kinds.Add(d.kind);
                        // Pieces in no list: the first way is the best guess.
                        if (item.Kinds.Count == 0) item.Kinds.AddRange(kinds.Where(k => k.id == ways[0]).Select(k => k.kind).Take(1));
                    }
                }
                else item.Kinds.AddRange(e.Descendants("Weapon").Select(w => At(w, "weapon_class")).Where(k => k != null));
                if (item.Id != null) Items[item.Id] = item;
            }
        }

        var skillSets = new Dictionary<string, Dictionary<string, int>>();
        var rosters = new Dictionary<string, List<XElement>>();
        foreach (var (_, root) in files)
        {
            foreach (XElement s in root.Name == "SkillSets" ? root.Elements("SkillSet") : Enumerable.Empty<XElement>()) skillSets[At(s, "id")] = Skills(s);
            foreach (XElement r in root.Name == "EquipmentRosters" ? root.Elements("EquipmentRoster") : Enumerable.Empty<XElement>()) rosters[At(r, "id")] = r.Elements("EquipmentSet").ToList();
        }

        foreach (var (path, root) in files)
        {
            if (root.Name != "NPCCharacters") continue;
            foreach (XElement c in root.Elements("NPCCharacter"))
            {
                // A later module may name a character again with only what it adds: War Sails gives 12 soldiers one more promotion. The game
                // merges the two, so what isn't named again stays.
                string id = At(c, "id");
                if (Troops.TryGetValue(id, out Troop troop)) Merged[id] = Merged.TryGetValue(id, out var first) ? first : (troop.Skills.Count, troop.Gear.Count);
                else Troops[id] = troop = new Troop { Id = id, File = Path.GetFileName(path) };
                troop.Name = Plain(At(c, "name")) ?? troop.Name;
                troop.Occupation = At(c, "occupation") ?? troop.Occupation;
                troop.Culture = Ref(At(c, "culture")) ?? troop.Culture;
                troop.Group = At(c, "default_group") ?? troop.Group;
                if (At(c, "level") != null) troop.Level = (int)Number(c, "level");
                if (At(c, "is_template") != null) troop.Template = At(c, "is_template") == "true";
                if (At(c, "is_hidden_encyclopedia") != null) troop.Hidden = At(c, "is_hidden_encyclopedia") == "true";
                foreach (XElement up in c.Descendants("upgrade_target")) troop.Next.Add(Ref(At(up, "id")));
                string template = Ref(At(c, "skill_template"));
                if (template != null && skillSets.TryGetValue(template, out var from)) foreach (var s in from) troop.Skills[s.Key] = s.Value;
                foreach (XElement s in c.Elements().Where(e => e.Name.LocalName.ToLowerInvariant() == "skills")) foreach (var one in Skills(s)) troop.Skills[one.Key] = one.Value;
                foreach (XElement all in c.Elements().Where(e => e.Name.LocalName.ToLowerInvariant() == "equipments"))
                {
                    if (At(all, "_replaceWhileMerging") == "true") troop.Gear.Clear();
                    int before = troop.Gear.Count;
                    foreach (XElement set in all.Elements("EquipmentRoster")) if (Battle(set)) troop.Gear.Add(Wear(set.Elements()));
                    foreach (XElement set in all.Elements("EquipmentSet"))
                        if (Battle(set) && At(set, "id") != null && rosters.TryGetValue(At(set, "id"), out var sets)) foreach (XElement one in sets.Where(Battle)) troop.Gear.Add(Wear(one.Elements()));
                    // Pieces named outside any set, mostly horses, belong to every set.
                    List<(string, Item)> always = Wear(all.Elements());
                    foreach (var set in troop.Gear.Skip(before)) foreach (var piece in always) Put(set, piece);
                }
            }
        }
    }

    /// <summary>War Sails adds its weapon pieces to the game's lists by a transformation. Without it, its two-handed axes pass for one-handed ones.</summary>
    private static XElement Changed(string gameFolder, XElement root)
    {
        if (root.Name != "WeaponDescriptions" && root.Name != "CraftingTemplates") return root;
        string by = Path.Combine(gameFolder, "Modules", "NavalDLC", "ModuleData", "XSLT", "NavalDLC_Native_" + root.Name + ".xslt");
        if (!File.Exists(by)) return root;
        var change = new XslCompiledTransform();
        change.Load(by);
        var changed = new XDocument();
        using (XmlReader from = new XDocument(root).CreateReader()) using (XmlWriter to = changed.CreateWriter()) change.Transform(from, to);
        return changed.Root;
    }

    private List<(string, Item)> Wear(IEnumerable<XElement> pieces)
    {
        var worn = new List<(string, Item)>();
        foreach (XElement p in pieces.Where(e => e.Name.LocalName.ToLowerInvariant() == "equipment"))
        {
            string id = Ref(At(p, "id"));
            if (id != null && Items.TryGetValue(id, out Item item)) { if (Put(worn, (At(p, "slot"), item))) Twice.Add(p.Ancestors("NPCCharacter").Select(c => At(c, "id")).FirstOrDefault() ?? "a shared set, " + At(p.Parent?.Parent, "id")); }
            else MissingItems.Add(id);
        }
        return worn;
    }

    /// <summary>A slot holds one piece, in the game too: when a file fills it twice, the last one counts. True when there was one already.</summary>
    private static bool Put(List<(string slot, Item)> worn, (string slot, Item) piece)
    {
        bool had = piece.slot != null && worn.RemoveAll(w => string.Equals(w.slot, piece.slot, StringComparison.OrdinalIgnoreCase)) > 0;
        worn.Add(piece);
        return had;
    }

    private static bool Battle(XElement set) => (At(set, "equipmentType") ?? "Battle") == "Battle" && At(set, "civilian") != "true";

    /// <summary>Files a module names for some kinds of game, custom battles not among them. One it names twice counts where any entry allows it.</summary>
    private static HashSet<string> NotInCustomBattle(string subModule) =>
        XElement.Load(subModule).Descendants("XmlNode").Where(n => n.Element("XmlName") != null)
            .GroupBy(n => At(n.Element("XmlName"), "path").ToLowerInvariant())
            .Where(g => g.All(n => n.Descendants("GameType").Any() && n.Descendants("GameType").All(t => At(t, "value") != "CustomGame")))
            .Select(g => g.Key).ToHashSet();

    private static Dictionary<string, int> Skills(XElement e) =>
        e.Elements("skill").Where(s => At(s, "id") != null).GroupBy(s => At(s, "id")).ToDictionary(g => g.Key, g => int.Parse(At(g.Last(), "value"), CultureInfo.InvariantCulture));

    private static string At(XElement e, string name) => (string)e.Attribute(name);
    private static string Ref(string id) => id == null ? null : id.Substring(id.IndexOf('.') + 1);
    private static string Plain(string name) => name == null ? null : name.Substring(name.IndexOf('}') + 1);
    private static float Number(XElement e, string name) => float.TryParse(At(e, name), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? x : 0f;
}
