using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

/// <summary>The game's own data, read the way the game reads it. Read only.</summary>
static class Game
{
    public static readonly string Folder = Environment.GetEnvironmentVariable("GameFolder") is { Length: > 0 } f ? f
        : @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";

    // The game's modules in their load order. Ours comes after all of them.
    static readonly string[] Modules = { "SandBoxCore", "CustomBattle", "SandBox", "StoryMode", "NavalDLC" };
    public static readonly string[] Kinds = { "Campaign", "CampaignStoryMode", "CustomGame" };

    static bool _ready;

    static IEnumerable<(string Path, string Module)> Files(string id, string kind)
    {
        foreach (string module in Modules)
        {
            string folder = Path.Combine(Folder, "Modules", module);
            foreach (XElement node in XDocument.Load(Path.Combine(folder, "SubModule.xml")).Descendants("XmlNode"))
            {
                XElement name = node.Element("XmlName");
                if ((string)name?.Attribute("id") != id) continue;
                var kinds = node.Descendants("GameType").Select(g => (string)g.Attribute("value")).ToList();
                if (kinds.Count > 0 && !kinds.Contains(kind)) continue;
                string path = Path.Combine(folder, "ModuleData", (string)name.Attribute("path"));
                if (File.Exists(path + ".xsl") || File.Exists(path + ".xslt")) throw new Exception("A stylesheet changes " + path + "; the generator doesn't apply those");
                if (Directory.Exists(path)) foreach (string x in Directory.GetFiles(path, "*.xml").OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) yield return (x, module);
                else yield return (path + ".xml", module);
            }
        }
    }

    /// <summary>All characters as the game ends up with them, with our files last. Uses the game's own merging and its schema check.</summary>
    public static XDocument Characters(string kind, IEnumerable<string> ours)
    {
        string xsd = Path.Combine(Folder, "XmlSchemas", "NPCCharacters.xsd");
        if (!_ready)
        {
            Common.PlatformFileHelper = new PlatformFileHelperPC("TroopArmour");
            typeof(XmlResource).GetMethod("ReadXsdFileAndExtractInformation", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { xsd });
            _ready = true;
        }
        var files = Files("NPCCharacters", kind).Select(f => f.Path).Concat(ours.Select(Path.GetFullPath)).Select(p => Tuple.Create(p, xsd)).ToList();
        XmlDocument merged = MBObjectManager.CreateMergedXmlFile(files, files.Select(_ => "").ToList(), false);
        return XDocument.Parse(merged.OuterXml);
    }

    /// <summary>Skill lists that several troops share, such as the militia's.</summary>
    public static Dictionary<string, Dictionary<string, int>> Skills(string kind)
    {
        var all = new Dictionary<string, Dictionary<string, int>>();
        foreach (var (path, _) in Files("SkillSets", kind))
            foreach (XElement n in XDocument.Load(path).Root.Elements())
                if ((string)n.Attribute("id") is { } id) all[id] = n.Descendants().Where(x => x.Attribute("value") != null && x.Attribute("id") != null).ToDictionary(x => (string)x.Attribute("id"), x => (int)x.Attribute("value"));
        return all;
    }

    public sealed class Item
    {
        public string Id, Name, Type, Ammo, Material; public double Kg; public int Head, Body, Arms, Legs, Difficulty; public HashSet<string> Classes = new();
    }

    public static Dictionary<string, Item> Items(string kind)
    {
        var all = new Dictionary<string, Item>();
        foreach (var (path, _) in Files("Items", kind))
            foreach (XElement n in XDocument.Load(path).Root.Elements())
            {
                string id = (string)n.Attribute("id"); if (id == null) continue;
                string text = (string)n.Attribute("name") ?? id;
                var i = new Item { Id = id, Name = text[(text.IndexOf('}') + 1)..], Type = (string)n.Attribute("Type") ?? n.Name.LocalName,
                    Kg = (double?)n.Attribute("weight") ?? 0, Difficulty = (int?)n.Attribute("difficulty") ?? 0 };
                if (n.Descendants("Armor").FirstOrDefault() is { } a)
                {
                    i.Head = (int?)a.Attribute("head_armor") ?? 0; i.Body = (int?)a.Attribute("body_armor") ?? 0;
                    i.Arms = (int?)a.Attribute("arm_armor") ?? 0; i.Legs = (int?)a.Attribute("leg_armor") ?? 0; i.Material = (string)a.Attribute("material_type");
                }
                foreach (XElement w in n.Descendants("Weapon")) { i.Classes.Add((string)w.Attribute("weapon_class") ?? ""); i.Ammo ??= (string)w.Attribute("ammo_class"); }
                all[id] = i;
            }
        return all;
    }
}
