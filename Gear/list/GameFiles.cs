using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Xsl;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

/// <summary>An item from the game's files, with everything the game itself would work out for it.</summary>
class GameItem
{
    public ItemObject Item;
    public string Id, Name, File, ModifierGroup;
    public bool Crafted, ForSale;
    public float Tierf;
    /// <summary>The game's own price, before a town's supply and demand.</summary>
    public int Price;
    /// <summary>1 to 6; 0 for tools and toys. The game counts from 0 (-1 for none).</summary>
    public int Tier => Math.Clamp((int)MathF.Round(Tierf), 0, 6);
    public IEnumerable<WeaponComponentData> Uses => Item.WeaponComponent?.Weapons ?? Enumerable.Empty<WeaponComponentData>();
}

/// <summary>
/// Loads the single-player items of the game and of War Sails without starting the game. The game's own code builds the
/// weapons, so weights, lengths, balance and tiers are the ones a player sees.
/// </summary>
static class GameFiles
{
    public static readonly string Folder = Environment.GetEnvironmentVariable("GameFolder") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly string[] ItemFiles =
    {
        @"SandBoxCore\ModuleData\items", @"NavalDLC\ModuleData\items.xml", @"NavalDLC\ModuleData\naval_weapons.xml",
        @"NavalDLC\ModuleData\banners.xml", @"StoryMode\ModuleData\story_mode_items.xml",
    };

    /// <summary>What could not be built, and why.</summary>
    public static readonly List<string> Problems = new List<string>();

    static string At(string path) => Path.Combine(Folder, "Modules", path);
    static XmlDocument Read(string path) { var x = new XmlDocument(); x.Load(At(path)); return x; }

    /// <summary>War Sails adds its pieces to the game's lists with a stylesheet.</summary>
    static XmlDocument Read(string path, string stylesheet)
    {
        var xslt = new XslCompiledTransform();
        xslt.Load(At(stylesheet));
        var result = new XmlDocument();
        using (XmlWriter writer = result.CreateNavigator().AppendChild()) xslt.Transform(Read(path), writer);
        return result;
    }

    /// <summary>Horses and camels by id: 2 for ordinary ones, 4 for war horses, 6 for noble ones. A rough stand-in for a tier.</summary>
    public static Dictionary<string, int> HorseTiers()
    {
        var found = new Dictionary<string, int>();
        foreach (string file in ItemFiles.SelectMany(f => Directory.Exists(At(f)) ? Directory.GetFiles(At(f), "*.xml") : File.Exists(At(f)) ? new[] { At(f) } : new string[0]))
            foreach (XmlElement n in Read(file).SelectNodes("//Item[@Type='Horse']").OfType<XmlElement>())
                found[n.GetAttribute("id")] = n.GetAttribute("item_category") switch { "noble_horse" => 6, "war_horse" => 4, _ => 2 };
        return found;
    }

    public static List<GameItem> Load()
    {
        var om = MBObjectManager.Init();
        om.RegisterType<CraftingPiece>("CraftingPiece", "CraftingPieces", 1);
        om.RegisterType<WeaponDescription>("WeaponDescription", "WeaponDescriptions", 2);
        om.RegisterType<CraftingTemplate>("CraftingTemplate", "CraftingTemplates", 3);
        om.RegisterType<ItemObject>("Item", "Items", 4);

        Define(om, Read(@"Native\ModuleData\crafting_pieces.xml"), "CraftingPiece", id => new CraftingPiece { StringId = id });
        Define(om, Read(@"NavalDLC\ModuleData\naval_crafting_pieces.xml"), "CraftingPiece", id => new CraftingPiece { StringId = id });
        Define(om, Read(@"Native\ModuleData\weapon_descriptions.xml", @"NavalDLC\ModuleData\XSLT\NavalDLC_Native_WeaponDescriptions.xslt"), "WeaponDescription", id => new WeaponDescription { StringId = id });
        Define(om, Read(@"Native\ModuleData\crafting_templates.xml", @"NavalDLC\ModuleData\XSLT\NavalDLC_Native_CraftingTemplates.xslt"), "CraftingTemplate", id => new CraftingTemplate(id));

        var tiers = new DefaultItemValueModel();
        var items = new List<GameItem>();
        IEnumerable<string> files = ItemFiles.SelectMany(f => Directory.Exists(At(f)) ? Directory.GetFiles(At(f), "*.xml").OrderBy(p => p).Select(p => Path.Combine(f, Path.GetFileName(p))) : new[] { f });
        foreach (string file in files)
            foreach (XmlElement node in Read(file).DocumentElement.ChildNodes.OfType<XmlElement>())
            {
                if (node.Name != "Item" && node.Name != "CraftedItem") continue;
                var item = new GameItem
                {
                    Id = node.GetAttribute("id"), Name = Regex.Replace(node.GetAttribute("name"), @"\{=[^}]*\}", ""), File = Path.GetFileName(file),
                    Crafted = node.Name == "CraftedItem", ForSale = node.GetAttribute("is_merchandise") != "false",
                    ModifierGroup = (node.SelectSingleNode(".//*[@modifier_group]") as XmlElement)?.GetAttribute("modifier_group") ?? node.GetAttribute("modifier_group"),
                };
                try
                {
                    item.Item = item.Crafted ? Craft(om, node) : Plain(om, node);
                    if (item.Item == null) continue;
                    string fixedTier = node.GetAttribute("tier_override");
                    item.Tierf = fixedTier != "" ? float.Parse(fixedTier) : tiers.CalculateTier(item.Item);
                    if (int.TryParse(node.GetAttribute("value"), out int fixedPrice)) item.Price = fixedPrice;
                    else
                    {
                        float looks = node.HasAttribute("appearance") ? float.Parse(node.GetAttribute("appearance")) : 0.5f;
                        bool most = item.Item.ItemType is ItemObject.ItemTypeEnum.BodyArmor or ItemObject.ItemTypeEnum.HandArmor or ItemObject.ItemTypeEnum.LegArmor;
                        item.Price = (int)((most ? 120f : 100f) * tiers.GetEquipmentValueFromTier(item.Tierf) * (1f + 0.2f * (looks - 1f)) + 100f * Math.Max(0f, looks - 1f));
                    }
                    items.Add(item);
                }
                catch (Exception e) { Problems.Add($"{item.Id}: {(e.InnerException ?? e).Message}"); }
            }
        return items;
    }

    static void Define(MBObjectManager om, XmlDocument file, string tag, Func<string, MBObjectBase> make)
    {
        foreach (XmlElement node in file.SelectNodes("//" + tag).OfType<XmlElement>())
        {
            // Cultures and modifier groups aren't loaded here.
            node.RemoveAttribute("culture");
            node.RemoveAttribute("modifier_group");
            MBObjectBase made = make(node.GetAttribute("id"));
            made = tag == "CraftingPiece" ? om.RegisterPresumedObject((CraftingPiece)made)
                : tag == "WeaponDescription" ? om.RegisterPresumedObject((WeaponDescription)made)
                : (MBObjectBase)om.RegisterPresumedObject((CraftingTemplate)made);
            // A template asks the running game for its modifiers at the very end; by then the parts we need are filled in.
            try { made.Deserialize(om, node); } catch (NullReferenceException) when (tag == "CraftingTemplate") { }
        }
    }

    static void Set(ItemObject item, string property, object value) => typeof(ItemObject).GetProperty(property, All).SetValue(item, value);

    /// <summary>A weapon put together from pieces, the way the game does it when it loads.</summary>
    static ItemObject Craft(MBObjectManager om, XmlElement node)
    {
        var template = om.GetObject<CraftingTemplate>(node.GetAttribute("crafting_template"));
        var used = Enumerable.Range(0, 4).Select(i => WeaponDesignElement.GetInvalidPieceForType((CraftingPiece.PieceTypes)i)).ToArray();
        foreach (XmlElement p in node.SelectNodes("Pieces/Piece").OfType<XmlElement>())
        {
            var piece = om.GetObject<CraftingPiece>(p.GetAttribute("id")) ?? throw new Exception("no piece " + p.GetAttribute("id"));
            string scale = p.GetAttribute("scale_factor");
            used[(int)piece.PieceType] = WeaponDesignElement.CreateUsablePiece(piece, scale == "" ? 100 : int.Parse(scale));
        }
        var design = new WeaponDesign(template, new TextObject("x"), used);
        var item = new ItemObject(node.GetAttribute("id"));
        Set(item, "WeaponDesign", design);
        Set(item, "Weight", TaleWorlds.Library.MathF.Round(used.Sum(u => u.ScaledWeight), 2));
        MethodInfo generate = typeof(Crafting).GetNestedTypes(All).SelectMany(t => t.GetNestedTypes(All).Append(t)).SelectMany(t => t.GetMethods(All)).First(m => m.Name == "GenerateCraftedItem");
        if (generate.Invoke(null, new object[] { item, design, null }) == null) throw new Exception("a piece doesn't belong to its template");
        if (item.WeaponComponent == null) throw new Exception("no use fits its pieces");
        item.Type = item.WeaponComponent.GetItemType();
        return item;
    }

    /// <summary>Everything else has its numbers written down. Null when it is neither weapon nor armour.</summary>
    static ItemObject Plain(MBObjectManager om, XmlElement node)
    {
        var parts = node.SelectNodes("ItemComponent/*").OfType<XmlElement>().Where(n => n.Name == "Weapon" || n.Name == "Armor").ToList();
        if (parts.Count == 0 || node.GetAttribute("Type") is "Horse" or "Banner" or "Animal" or "Goods") return null;
        var item = new ItemObject(node.GetAttribute("id"));
        Set(item, "Weight", node.HasAttribute("weight") ? float.Parse(node.GetAttribute("weight")) : 1f);
        ItemComponent component = null;
        foreach (XmlElement part in parts)
        {
            part.RemoveAttribute("modifier_group");
            component ??= part.Name == "Weapon" ? new WeaponComponent(item) : new ArmorComponent(item);
            component.Deserialize(om, part);
        }
        Set(item, "ItemComponent", component);
        item.Type = node.HasAttribute("Type") ? Enum.Parse<ItemObject.ItemTypeEnum>(node.GetAttribute("Type"), true)
            : component is WeaponComponent w ? w.GetItemType() : ItemObject.ItemTypeEnum.Invalid;
        return item;
    }
}
