using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using D = OverhaulDamage.Rules;

/// <summary>
/// The three corrections that came out of this list and that Damage 0.3.0 took over, each before and after. Before is worked out
/// by undoing them in Damage's numbers for a moment, in memory only. Then the armour pieces in Gear's table, with and without it.
/// </summary>
static class Fixes
{
    /// <summary>Runs something with Damage's numbers from before 0.3.0. Not while anything else is using them.</summary>
    public static T Before<T>(Func<T> run)
    {
        int scale = (int)D.ArmourMaterial.Scale, plate = (int)D.ArmourMaterial.Plate;
        var (cut, pierce, share, half, stab, hands, edge) = (D.Tuning.CutResist[scale], D.Tuning.PierceResist[scale], D.Tuning.ShareAboveFull, D.Tuning.StabHalfKg, D.Tuning.StabScale, D.Tuning.StabTwoHands, D.Tuning.WorkmanshipEdge);
        try
        {
            D.Tuning.CutResist[scale] = D.Tuning.CutResist[plate]; D.Tuning.PierceResist[scale] = D.Tuning.PierceResist[plate];
            D.Tuning.ShareAboveFull = 1f;
            D.Tuning.StabHalfKg = 0f; D.Tuning.StabScale = 1f; D.Tuning.StabTwoHands = 1f;
            D.Tuning.WorkmanshipEdge = 0f;
            return run();
        }
        finally
        {
            D.Tuning.CutResist[scale] = cut; D.Tuning.PierceResist[scale] = pierce; D.Tuning.ShareAboveFull = share;
            D.Tuning.StabHalfKg = half; D.Tuning.StabScale = stab; D.Tuning.StabTwoHands = hands; D.Tuning.WorkmanshipEdge = edge;
        }
    }

    /// <summary>How much more or less an edge bites for its workmanship.</summary>
    public static float EdgeShare(D.Workmanship made) => 1f + D.Tuning.WorkmanshipEdge * D.Tuning.WorkmanshipStep[(int)made];

    /// <summary>The same stab with the energy the game gives it.</summary>
    static Blow Unweighted(WeaponRow w) => w.Thrust.With(joules: 1f / new D.Weapon(w.Kg, w.Length, w.Balance).StabShare(w.TwoHanded));

    public static string Text(List<WeaponRow> weapons, List<ArmourRow> armours, List<Suit> suits)
    {
        var text = new StringBuilder();
        string Both(float before, float after) => $"{before:0} / **{after:0}**";
        string OnPiece(Blow blow, ArmourRow a) => Both(Before(() => Hits.Try(blow, a.Piece, a.Part).Damage), Hits.Try(blow, a.Piece, a.Part).Damage);
        var body = armours.Where(a => a.Slot == "BodyArmor" && a.Item.ForSale && a.Value > 0).ToList();
        bool IsScale(ArmourRow a) => a.Piece?.Material == D.ArmourMaterial.Scale;

        text.AppendLine("Average damage, before / after.\n\n## 1. Scale and lamellar between mail and plate\n");
        text.AppendLine($"Counted as scale: {armours.Count(a => IsScale(a) && a.Slot == "BodyArmor")} body armours, {armours.Count(a => IsScale(a) && a.Slot == "BodyArmor" && a.Scales)} of them scale, lamellar or brigandine by name; {armours.Count(a => IsScale(a) && a.Slot == "Cape")} shoulder pieces, {armours.Count(a => IsScale(a) && a.Slot == "Cape" && a.Scales)} by name.\n");
        ArmourRow Named(string name) => armours.First(a => a.Slot == "BodyArmor" && a.Item.Name == name);
        ArmourRow Top(D.ArmourMaterial m) => body.Where(a => a.Material == m).OrderByDescending(a => a.Value).ThenBy(a => a.Item.Id).First();
        ArmourRow Middle(D.ArmourMaterial m) { var l = body.Where(a => a.Material == m).OrderBy(a => a.Value).ThenBy(a => a.Item.Id).ToList(); return l[l.Count / 2]; }
        var helmets = armours.Where(a => a.Slot == "HeadArmor" && a.Material == D.ArmourMaterial.Plate && a.Item.ForSale).OrderBy(a => a.Value).ThenBy(a => a.Item.Id).ToList();
        var pieces = new[] { Named("Southern Chain Mail"), Middle(D.ArmourMaterial.Mail), Top(D.ArmourMaterial.Mail), Named("Rough Scale Mail"), Middle(D.ArmourMaterial.Plate), Named("Light Lamellar Armor"), Top(D.ArmourMaterial.Plate), helmets[helmets.Count / 2] };
        WeaponRow Best(string kind) => weapons.Where(w => w.Ordinary && w.Class == kind && w.Missile != null).OrderByDescending(w => w.Missile.Joules).ThenBy(w => w.Item.Id).First();
        var reference = Reference.Choose(weapons);
        var tries = new (string Name, Blow Blow)[]
        {
            ("Middle bow", reference.First(r => r.Name == "Bow").Blow), ("Best bow", Best("Bow").Missile), ("Best crossbow", reference.First(r => r.Name == "Best crossbow").Blow),
            ("Sword cut", reference.First(r => r.Name == "Sword cut").Blow),
        };
        text.AppendLine("| Armour | Value | " + string.Join(" | ", tries.Select(t => $"{t.Name} ({t.Blow.Joules:0} J)")) + " |\n|---|---|" + string.Concat(tries.Select(_ => "---|")));
        foreach (ArmourRow a in pieces)
            text.AppendLine($"| {a.Item.Name} ({a.Slot}, {a.Piece.Material.ToString().ToLowerInvariant()}) | {a.Value:0} | " + string.Join(" | ", tries.Select(t => OnPiece(t.Blow, a))) + " |");

        text.AppendLine("\n## 2. A light weapon carries less of the arm's push\n");
        text.AppendLine("| Stab with | kg | J before | J after | " + string.Join(" | ", suits.Select(s => s.Name)) + " |\n|---|---|---|---|" + string.Concat(suits.Select(_ => "---|")));
        foreach (var (name, kind) in new[] { ("Dagger", "Dagger"), ("Sword", "OneHandedSword"), ("Greatsword", "TwoHandedSword"), ("Spear, one hand", "OneHandedPolearm"), ("Spear, two hands", "TwoHandedPolearm") })
        {
            WeaponRow w = MiddleStab(weapons, kind);
            Blow before = Unweighted(w);
            text.AppendLine($"| {name} ({w.Item.Name}) | {w.Kg:0.00} | {before.Joules:0} | {w.Thrust.Joules:0} | " + string.Join(" | ", suits.Select(s => Both(Before(() => Hits.Try(before, s.Piece).Damage), Hits.Try(w.Thrust, s.Piece).Damage))) + " |");
        }

        text.AppendLine("\n## 3. Workmanship in the edge\n\nBefore, every row was like the plain one.\n");
        text.AppendLine("| Middle sword, cut | Sharpness x | " + string.Join(" | ", suits.Select(s => s.Name)) + " |\n|---|---|" + string.Concat(suits.Select(_ => "---|")));
        Blow sword = reference.First(r => r.Name == "Sword cut").Blow;
        foreach (D.Workmanship made in Enum.GetValues<D.Workmanship>())
            text.AppendLine($"| {(made == D.Workmanship.Common ? "Plain" : made.ToString())} | {EdgeShare(made):0.00} | " + string.Join(" | ", suits.Select(s => $"{Hits.Try(sword.With(sharpness: EdgeShare(made)), s.Piece).Damage:0}")) + " |");
        text.AppendLine("\nThe tier isn't counted, because the game's edge and point already get better with it. Middle sharpness by tier:\n");
        text.AppendLine("| | 1 | 2 | 3 | 4 | 5 | 6 |\n|---|---|---|---|---|---|---|");
        string ByTier(string kind, Func<WeaponRow, Blow> blow) => string.Join(" | ", Enumerable.Range(1, 6).Select(t => weapons.Where(w => w.Ordinary && w.Class == kind && w.Item.Tier == t && blow(w) != null && blow(w).Kind != D.DamageKind.Blunt).Select(w => blow(w).Sharpness).ToList() is { Count: > 0 } l ? $"{Rows.Median(l):0.00}" : "-"));
        text.AppendLine($"| Sword edge | {ByTier("OneHandedSword", w => w.Swing)} |\n| Spear point, two hands | {ByTier("TwoHandedPolearm", w => w.Thrust)} |\n| Dagger point | {ByTier("Dagger", w => w.Thrust)} |");

        text.AppendLine("\n## 4. Gear's corrected armour materials\n\nWithout Gear's table / with it, hit on the part the piece is for.\n");
        text.AppendLine("| Piece | Value | Filed as | Counts as | " + string.Join(" | ", reference.Select(r => r.Name)) + " |\n|---|---|---|---|" + string.Concat(reference.Select(_ => "---|")));
        foreach (ArmourRow a in armours.Where(a => a.Listed))
        {
            D.ArmourPiece rule = Rows.ByRule(a);
            text.AppendLine($"| {a.Item.Name} ({a.Slot}) | {a.Value:0} | {a.Material} | {rule.Material} / **{a.Piece.Material}** | " + string.Join(" | ", reference.Select(r => $"{Hits.Try(r.Blow, rule, a.Part).Damage:0.0} / **{Hits.Try(r.Blow, a.Piece, a.Part).Damage:0.0}**")) + " |");
        }
        return text.ToString();
    }

    public static WeaponRow MiddleStab(List<WeaponRow> weapons, string kind)
    {
        // By the weapon's own energy, so that the same weapon stands for its kind whatever the rules do with its weight.
        // Throwing knives and javelins in the hand would blur the picture.
        var l = weapons.Where(w => w.Ordinary && w.Class == kind && w.Thrust?.Kind == D.DamageKind.Pierce && !w.Item.Uses.Any(u => u.IsRangedWeapon))
            .OrderBy(w => Unweighted(w).Joules * w.Thrust.Sharpness).ThenBy(w => w.Item.Id).ToList();
        return l[l.Count / 2];
    }
}
