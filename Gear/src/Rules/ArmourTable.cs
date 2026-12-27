using System;
using System.Collections.Generic;

namespace OverhaulGear.Rules
{
    /// <summary>What a piece of armour is made of. Same order as ArmourKind in the contracts, which it is cast to by number.</summary>
    public enum ArmourMade { Cloth, Leather, Mail, Scale, Plate, ScaleOverMail }

    /// <summary>One piece whose material in the game's files is clearly wrong.</summary>
    public readonly struct ArmourCorrection
    {
        public readonly string ItemId, Name, Why;
        /// <summary>What the game's files say. The check compares it, so a game update can't make an entry wrong unnoticed.</summary>
        public readonly ArmourMade Game;
        public readonly ArmourMade Ours;

        public ArmourCorrection(string itemId, string name, ArmourMade game, ArmourMade ours, string why)
        {
            ItemId = itemId; Name = name; Game = game; Ours = ours; Why = why;
        }
    }

    /// <summary>
    /// Corrections to armour materials, by item. Only clearly misjudged pieces on body and shoulders belong here; an unclear one
    /// keeps the game's material. The game has no scale: Damage counts its plate on body and shoulders as scale, so solid plate
    /// there needs an entry too. Left out on purpose, with the reasons: DESIGN.md, section 13.
    /// To change a piece, edit its line. To drop the whole idea, empty the table: everybody then goes by the game again.
    /// </summary>
    public static class ArmourTable
    {
        public static readonly ArmourCorrection[] Entries =
        {
            // Item id, name, the game's material, ours, why.
            // Body
            new ArmourCorrection("battania_brass_plate_armor", "Bronze Breastplate", ArmourMade.Plate, ArmourMade.Plate, "a solid breastplate, not scale"),
            new ArmourCorrection("studded_leather_over_aketon", "Brigandine over Aketon", ArmourMade.Leather, ArmourMade.Scale, "brigandine by name; its 22 kg fit metal, not leather"),
            new ArmourCorrection("northern_lamellar_armor", "Cured Leather Lamellar Shirt", ArmourMade.Cloth, ArmourMade.Leather, "cured leather by name"),
            // Body, two layers in one piece
            new ArmourCorrection("battania_mercenary_armor", "Luxury Brigandine", ArmourMade.Mail, ArmourMade.ScaleOverMail, "brigandine worn over mail"),
            new ArmourCorrection("aserai_scale_armor_on_chain", "Mastercrafted Southern Scale over Chain Mail", ArmourMade.Mail, ArmourMade.ScaleOverMail, "scale over mail by name"),
            new ArmourCorrection("brass_lamellar_over_mail", "Bronze Lamellar over Mail", ArmourMade.Mail, ArmourMade.ScaleOverMail, "lamellar over mail by name"),
            new ArmourCorrection("coat_of_plates_over_mail", "Brigandine over Mail", ArmourMade.Mail, ArmourMade.ScaleOverMail, "brigandine over mail by name"),
            // Shoulders
            new ArmourCorrection("a_pauldron_cape_b", "Bronze Pauldrons with Neck Guard", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("a_pauldron_cape_c", "Bronze Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("battania_warlord_pauldrons", "Heavy Warlord Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("chainmail_shoulder_armor_b", "Chainmail Shoulder Guards", ArmourMade.Plate, ArmourMade.Mail, "mail by name"),
            new ArmourCorrection("empire_plate_armor_shoulder_a", "Bronze Plate Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("empire_plate_armor_shoulder_b", "Iron Plate Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("noble_pauldron", "Ornate Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("noble_pauldron_with_cape", "Ornate Pauldrons with Cape", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("noble_pauldron_with_scarf", "Reinforced Ornate Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("pauldron_with_cape", "Pauldrons with Cape", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
            new ArmourCorrection("studded_imperial_neckguard", "Neckguard with Bronze Plate Pauldrons", ArmourMade.Plate, ArmourMade.Plate, "solid pauldrons, not scale"),
        };

        private static readonly Dictionary<string, ArmourMade> ById = Index(Entries);

        /// <summary>True only for a listed piece. Never changes, so any thread may ask.</summary>
        public static bool TryGet(string itemId, out ArmourMade made)
        {
            made = default;
            return itemId != null && ById.TryGetValue(itemId, out made);
        }

        /// <summary>Two lines for one item: the first counts. The tests don't let that through.</summary>
        internal static Dictionary<string, ArmourMade> Index(IEnumerable<ArmourCorrection> entries)
        {
            var byId = new Dictionary<string, ArmourMade>(StringComparer.Ordinal);
            foreach (ArmourCorrection e in entries) if (!byId.ContainsKey(e.ItemId)) byId.Add(e.ItemId, e.Ours);
            return byId;
        }
    }
}
