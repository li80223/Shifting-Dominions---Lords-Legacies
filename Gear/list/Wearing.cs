using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;
using D = OverhaulDamage.Rules;

/// <summary>How many blows real armour takes from real weapons until one spot is ruined. The weapons hit through Damage's own numbers.</summary>
static class Wearing
{
    public class Hitter { public string Name, From; public Blow Blow; }

    /// <summary>Middle weapon of its kind on this tier, or on the nearest one that has any.</summary>
    public static List<Hitter> Hitters(List<WeaponRow> weapons, int tier)
    {
        var all = new List<Hitter>();
        void Add(string name, string kind, D.DamageKind how, Func<WeaponRow, Blow> blow)
        {
            var found = weapons.Where(w => w.Ordinary && w.Class == kind && blow(w)?.Kind == how).ToList();
            if (found.Count == 0) return;
            int near = found.Min(w => Math.Abs(w.Item.Tier - tier));
            found = found.Where(w => Math.Abs(w.Item.Tier - tier) == near).OrderBy(w => Force(blow(w), 0.5f)).ThenBy(w => w.Item.Id).ToList();
            WeaponRow row = found[found.Count / 2];
            all.Add(new Hitter { Name = name, From = row.Item.Name + " (" + row.Item.Tier + ")", Blow = blow(row) });
        }
        Add("sword", "OneHandedSword", D.DamageKind.Cut, w => w.Swing);
        Add("2h sword", "TwoHandedSword", D.DamageKind.Cut, w => w.Swing);
        Add("axe", "OneHandedAxe", D.DamageKind.Cut, w => w.Swing);
        Add("2h axe", "TwoHandedAxe", D.DamageKind.Cut, w => w.Swing);
        Add("mace", "Mace", D.DamageKind.Blunt, w => w.Swing);
        Add("hammer", "TwoHandedMace", D.DamageKind.Blunt, w => w.Swing);
        Add("spear", "TwoHandedPolearm", D.DamageKind.Pierce, w => w.Thrust);
        Add("bow", "Bow", D.DamageKind.Pierce, w => w.Missile);
        Add("crossbow", "Crossbow", D.DamageKind.Pierce, w => w.Missile);
        return all;
    }

    /// <summary>What meets the outermost piece, as in Damage's HitRules: joules of edge or point, and of the blow behind it.</summary>
    public static (float Sharp, float Blunt) Forces(Blow b, float roll) => (b.Kind == D.DamageKind.Blunt ? 0f
        : b.Joules * b.Sharpness * (1f - D.Tuning.WorstAngleLoss * roll * (1f - 0.5f / 3f)), b.Joules * b.MassKg / (b.MassKg + D.Tuning.BodyKg) * D.Tuning.BlowShare[(int)b.Kind]);

    static float Force(Blow b, float roll) => Math.Max(Forces(b, roll).Sharp, Forces(b, roll).Blunt);

    public static float Loss(Blow b, ArmourToughness t, float share, float roll)
    {
        var (sharp, blunt) = Forces(b, roll);
        return Math.Min(1f, (b.Kind == D.DamageKind.Cut ? t.Edge : t.Point).Loss(sharp * share) + t.Blunt.Loss(blunt * share));
    }

    public static ArmourMade Made(D.ArmourMaterial m) => m switch
    {
        D.ArmourMaterial.Cloth => ArmourMade.Cloth, D.ArmourMaterial.Leather => ArmourMade.Leather, D.ArmourMaterial.Mail => ArmourMade.Mail,
        D.ArmourMaterial.Plate => ArmourMade.Plate, D.ArmourMaterial.ScaleOverMail => ArmourMade.ScaleOverMail, _ => ArmourMade.Scale
    };

    public static ArmourToughness Of(ArmourRow a, Workmanship work = Workmanship.Common) => ArmourToughness.Of(Made(a.Piece.Material),
        a.Slot switch { "HeadArmor" => Worn.Helmet, "Cape" => Worn.Shoulders, "HandArmor" => Worn.Gloves, "LegArmor" => Worn.Boots, _ => Worn.BodyArmour }, a.Value, a.Value, a.Kg, work);

    /// <summary>Average number of blows until the spot is ruined; 999 = never. swing: hits land with half to all of their force, as in Damage's duels.</summary>
    public static float Blows(Blow blow, ArmourToughness armour, bool swing = true)
    {
        var random = new Random(7);
        double lost = 0;
        for (int i = 0; i < 4000; i++)
        {
            float share = swing && !(blow.Kind == D.DamageKind.Pierce && !blow.IsThrust) ? 0.5f + 0.5f * (float)random.NextDouble() : 1f;
            lost += Loss(blow, armour, share, (float)random.NextDouble());
        }
        return lost <= 4 ? 999f : (float)(4000 / lost);
    }

    /// <summary>The middle piece of this material on the body (or the head) near this tier.</summary>
    public static ArmourRow Middle(List<ArmourRow> armours, string slot, D.ArmourMaterial material, int tier)
    {
        var of = armours.Where(a => !a.Horse && a.Slot == slot && a.Piece?.Material == material && a.Value > 0f).ToList();
        if (of.Count == 0) return null;
        int near = of.Min(a => Math.Abs(a.Item.Tier - tier));
        of = of.Where(a => Math.Abs(a.Item.Tier - tier) == near).OrderBy(a => a.Value).ThenBy(a => a.Item.Id).ToList();
        return of[of.Count / 2];
    }

    public static IEnumerable<string> Table(List<WeaponRow> weapons, List<ArmourRow> armours, bool swing)
    {
        yield return swing ? "Blows until a spot is ruined, landing with half to all of their force" : "The same, every blow at full force";
        foreach (int tier in new[] { 2, 4, 6 })
        {
            var hitters = Hitters(weapons, tier);
            if (swing) yield return $"tier {tier}: " + string.Join(", ", hitters.Select(h => $"{h.Name} {h.From} {Force(h.Blow, 0.5f):0} J"));
            yield return "".PadRight(58) + string.Concat(hitters.Select(h => h.Name.PadLeft(9)));
            foreach (var (slot, material) in new[] { ("BodyArmor", D.ArmourMaterial.Cloth), ("BodyArmor", D.ArmourMaterial.Leather), ("BodyArmor", D.ArmourMaterial.Mail), ("BodyArmor", D.ArmourMaterial.Scale), ("BodyArmor", D.ArmourMaterial.Plate), ("BodyArmor", D.ArmourMaterial.ScaleOverMail), ("HeadArmor", D.ArmourMaterial.Plate) })
            {
                ArmourRow a = Middle(armours, slot, material, tier);
                if (a == null) continue;
                ArmourToughness t = Of(a);
                yield return $"{material} {(slot == "HeadArmor" ? "helmet" : "body")}, {a.Value:0} points, tier {a.Item.Tier}".PadRight(58)
                    + string.Concat(hitters.Select(h => Blows(h.Blow, t, swing) is var n && n > 200f ? "-".PadLeft(9) : $"{n,9:0.0}"));
            }
        }
    }
}
