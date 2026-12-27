using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

using Outfit = System.Collections.Generic.Dictionary<string, string>;

/// <summary>One character of the merged data: its battle outfits, and everything else about it.</summary>
sealed class Troop
{
    public readonly XElement Node;
    public string Id => (string)Node.Attribute("id");
    public string Name { get { string s = (string)Node.Attribute("name") ?? Id; return s[(s.IndexOf('}') + 1)..]; } }
    public int Tier => Math.Clamp((int)Math.Ceiling((((int?)Node.Attribute("level") ?? 1) - 5) / 5.0), 0, 7);
    public List<string> Upgrades => Node.Descendants("upgrade_target").Select(u => ((string)u.Attribute("id")).Replace("NPCCharacter.", "")).Distinct().ToList();
    public XElement Equipment => Node.Element("Equipments") ?? Node.Element("equipments");
    public Troop(XElement node) { Node = node; }

    static bool IsPiece(XElement e) => string.Equals(e.Name.LocalName, "equipment", StringComparison.OrdinalIgnoreCase);

    static bool IsBattle(XElement e) =>
        !string.Equals((string)e.Attribute("civilian"), "true", StringComparison.OrdinalIgnoreCase) && ((string)e.Attribute("equipmentType") ?? "Battle") == "Battle";

    // Some of the game's outfits name a slot twice; the game keeps the last.
    static Outfit Read(IEnumerable<XElement> pieces)
    {
        var outfit = new Outfit();
        foreach (XElement p in pieces) outfit[(string)p.Attribute("slot")] = ((string)p.Attribute("id")).Replace("Item.", "");
        return outfit;
    }

    /// <summary>What is written in each battle outfit, without what the troop wears in all of them.</summary>
    public List<Outfit> Own() => Equipment.Elements("EquipmentRoster").Where(IsBattle).Select(r => Read(r.Elements().Where(IsPiece))).ToList();

    /// <summary>Pieces written once for every outfit, such as the horse. They win over an outfit's own.</summary>
    public Outfit Shared() => Read(Equipment.Elements().Where(IsPiece));

    /// <summary>What he really wears.</summary>
    public List<Outfit> Worn()
    {
        Outfit shared = Shared();
        return Own().Select(o => { var w = new Outfit(o); foreach (var (k, v) in shared) w[k] = v; return w; }).ToList();
    }

    public IEnumerable<XElement> NotBattle() => Equipment.Elements().Where(e => !(e.Name.LocalName == "EquipmentRoster" && IsBattle(e)));
    public bool UsesBattleSets => Equipment.Elements("EquipmentSet").Any(IsBattle);

    /// <summary>The troop without its battle outfits: must stay the same to the letter.</summary>
    public string Rest()
    {
        var copy = new XElement(Node);
        XElement e = copy.Element("Equipments") ?? copy.Element("equipments");
        e.Elements().Where(x => x.Name.LocalName == "EquipmentRoster" && IsBattle(x)).Remove();
        e.RemoveAttributes();
        return copy.ToString(SaveOptions.DisableFormatting);
    }

    public XElement Entry(IEnumerable<Outfit> outfits) =>
        new("NPCCharacter", new XAttribute("id", Id), new XElement("Equipments", new XAttribute("_replaceWhileMerging", "true"),
            outfits.Select(o => new XElement("EquipmentRoster", o.Select(p => new XElement("equipment", new XAttribute("slot", p.Key), new XAttribute("id", "Item." + p.Value))))),
            NotBattle().Select(x => new XElement(x))));
}
