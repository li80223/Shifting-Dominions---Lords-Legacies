using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

/// <summary>A soldier type from the game's files: his skills and the sets of gear he may appear in.</summary>
class Troop
{
    public string Id, Name, Culture, Occupation;
    public int Level;
    public Dictionary<string, int> Skills = new Dictionary<string, int>();
    /// <summary>Slot (Item0 to Item3, Head, Body, ...) to item id; one for each set he can wear in battle.</summary>
    public List<Dictionary<string, string>> Sets = new List<Dictionary<string, string>>();
    public int Skill(string name) => Skills.TryGetValue(name, out int v) ? v : 0;
    /// <summary>Level 6 is tier 1, 11 is 2, up to 31 and 6.</summary>
    public int Tier => Math.Clamp((Level - 1) / 5, 1, 6);

    static readonly string[] Files = { @"SandBoxCore\ModuleData\spnpccharacters.xml", @"NavalDLC\ModuleData\naval_characters.xml", @"NavalDLC\ModuleData\spnpccharacters.xml" };

    /// <summary>With the data files of a module that changes outfits read last, as the game would.</summary>
    /// <param name="extra">Full paths; none for the game alone.</param>
    public static List<Troop> Load(params string[] extra)
    {
        var troops = new List<Troop>();
        var byId = new Dictionary<string, Troop>();
        // Militia and many others name a set of skills instead of listing them.
        var skillSets = new Dictionary<string, Dictionary<string, int>>();
        foreach (string file in new[] { @"SandBoxCore\ModuleData\sandboxcore_skill_sets.xml", @"NavalDLC\ModuleData\naval_skill_sets.xml" })
        {
            string path = Path.Combine(GameFiles.Folder, "Modules", file);
            if (!File.Exists(path)) continue;
            var x = new XmlDocument(); x.Load(path);
            foreach (XmlElement s in x.SelectNodes("//SkillSet").OfType<XmlElement>())
            {
                var values = new Dictionary<string, int>();
                foreach (XmlElement k in s.SelectNodes("skill").OfType<XmlElement>()) if (int.TryParse(k.GetAttribute("value"), out int v)) values[k.GetAttribute("id")] = v;
                skillSets["SkillSet." + s.GetAttribute("id")] = values;
            }
        }
        foreach (string file in Files.Concat(extra))
        {
            string path = Path.Combine(GameFiles.Folder, "Modules", file);
            if (!File.Exists(path)) continue;
            var x = new XmlDocument(); x.Load(path);
            foreach (XmlElement n in x.SelectNodes("//NPCCharacter").OfType<XmlElement>())
            {
                // A later file may name a soldier again with only what it adds. The game merges the two, so what isn't named again stays.
                string id = n.GetAttribute("id");
                if (!byId.TryGetValue(id, out Troop t)) { byId[id] = t = new Troop { Id = id, Level = 1 }; troops.Add(t); }
                if (n.HasAttribute("name")) t.Name = Regex.Replace(n.GetAttribute("name"), @"\{=[^}]*\}", "");
                if (n.HasAttribute("culture")) t.Culture = n.GetAttribute("culture").Replace("Culture.", "");
                if (n.HasAttribute("occupation")) t.Occupation = n.GetAttribute("occupation");
                if (int.TryParse(n.GetAttribute("level"), out int l)) t.Level = l;
                if (skillSets.TryGetValue(n.GetAttribute("skill_template"), out var named)) foreach (var s in named) t.Skills[s.Key] = s.Value;
                foreach (XmlElement s in n.SelectNodes("skills/skill").OfType<XmlElement>()) if (int.TryParse(s.GetAttribute("value"), out int v)) t.Skills[s.GetAttribute("id")] = v;
                if (n.SelectSingleNode("Equipments/@_replaceWhileMerging")?.Value == "true") t.Sets.Clear();
                foreach (XmlElement r in n.SelectNodes("Equipments/EquipmentRoster").OfType<XmlElement>())
                {
                    if (r.GetAttribute("civilian") == "true") continue;
                    // A slot holds one piece, in the game too: when a file fills it twice, the last one counts.
                    var set = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (XmlElement e in r.SelectNodes("equipment").OfType<XmlElement>()) set[e.GetAttribute("slot")] = e.GetAttribute("id").Replace("Item.", "");
                    if (set.Count > 0) t.Sets.Add(set);
                }
            }
        }
        return troops.Where(t => t.Sets.Count > 0 && t.Occupation is "Soldier" or "Mercenary" or "Bandit").ToList();
    }
}
