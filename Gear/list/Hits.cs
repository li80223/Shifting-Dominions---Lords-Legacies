using System;
using System.Collections.Generic;
using System.Linq;
using D = OverhaulDamage.Rules;

/// <summary>What a man wears over the place that is hit. One piece only; real men wear several layers.</summary>
class Suit
{
    public string Name;
    public D.ArmourMaterial Material;
    public float Value;
    public D.ArmourPiece Piece;
}

/// <summary>Runs many hits through Damage's own rules.</summary>
static class Hits
{
    /// <summary>The four pieces the manager's conversion program uses, by name, so that both tables can be compared.</summary>
    static readonly string[] SuitNames = { "Layered Robe", "Studded Leather Coat", "Southern Chain Mail", "Light Lamellar Armor" };

    public static List<Suit> Suits(List<ArmourRow> armours)
    {
        var suits = new List<Suit> { new Suit { Name = "Bare" } };
        foreach (string name in SuitNames)
        {
            ArmourRow row = armours.First(a => a.Item.Name == name && a.Slot == "BodyArmor");
            suits.Add(new Suit { Name = name, Material = row.Piece.Material, Value = row.Value, Piece = row.Piece });
        }
        return suits;
    }

    public struct Outcome { public float Damage, Stopped, Blow; }

    /// <summary>The average of many hits by a man with skill 100, on a fresh man. The same luck every time, so tables can be compared.</summary>
    public static Outcome Try(Blow blow, D.ArmourPiece piece, D.BodyPart part = D.BodyPart.Chest, int hits = 20000)
    {
        if (blow == null) return default;
        D.Strike strike = blow.Strike(part);
        var armour = new List<D.ArmourPiece>();
        if (piece != null && piece.Value > 0f) armour.Add(piece);
        var random = new Random(7);
        Func<float> roll = () => (float)random.NextDouble();
        double damage = 0, force = 0;
        int stopped = 0;
        for (int i = 0; i < hits; i++)
        {
            D.HitResult hit = D.HitRules.Resolve(strike, armour, 1f, roll);
            damage += Math.Min(100f, hit.Damage);
            force += hit.Blow;
            if (hit.Wound <= 0f) stopped++;
        }
        return new Outcome { Damage = (float)(damage / hits), Stopped = (float)stopped / hits, Blow = (float)(force / hits) };
    }

    /// <summary>Average damage of a missile whose head makes bigger or smaller wounds than usual.</summary>
    public static float TryMissile(Blow blow, float wound, D.ArmourPiece piece, int hits = 20000)
    {
        D.Strike strike = blow.Strike(D.BodyPart.Chest);
        var armour = new List<D.ArmourPiece>();
        if (piece != null && piece.Value > 0f) armour.Add(piece);
        var random = new Random(7);
        double damage = 0;
        for (int i = 0; i < hits; i++) { D.HitResult hit = D.HitRules.Resolve(strike, armour, 1f, () => (float)random.NextDouble()); damage += Math.Min(100f, hit.Wound * wound + hit.Bruise); }
        return (float)(damage / hits);
    }
}

/// <summary>The hits every armour piece is tried against: middle-of-the-road weapons from the list itself, and the strongest crossbow.</summary>
class Reference
{
    public string Name, From;
    public Blow Blow;

    public static List<Reference> Choose(List<WeaponRow> weapons)
    {
        var all = new List<Reference>();
        void Add(string name, Func<WeaponRow, bool> which, Func<WeaponRow, Blow> blow, bool strongest = false)
        {
            // By energy that can do harm: joules times sharpness, or joules alone for a blunt blow.
            var found = weapons.Where(w => w.Ordinary && which(w) && blow(w) != null)
                .OrderBy(w => blow(w).Joules * (blow(w).Kind == D.DamageKind.Blunt ? 1f : blow(w).Sharpness)).ThenBy(w => w.Item.Id).ToList();
            WeaponRow row = strongest ? found[found.Count - 1] : found[found.Count / 2];
            all.Add(new Reference { Name = name, From = row.Item.Name, Blow = blow(row) });
        }
        Add("Sword cut", w => w.Class == "OneHandedSword" && w.Swing?.Kind == D.DamageKind.Cut, w => w.Swing);
        // Not the throwing knives: in the hand they count as daggers too.
        Add("Dagger stab", w => w.Class == "Dagger" && !w.Item.Uses.Any(u => u.IsRangedWeapon) && w.Thrust?.Kind == D.DamageKind.Pierce, w => w.Thrust);
        Add("Spear stab", w => w.Class == "TwoHandedPolearm" && w.Thrust?.Kind == D.DamageKind.Pierce, w => w.Thrust);
        Add("Mace", w => w.Class == "Mace" && w.Swing?.Kind == D.DamageKind.Blunt, w => w.Swing);
        Add("Bow", w => w.Class == "Bow", w => w.Missile);
        Add("Best crossbow", w => w.Class == "Crossbow", w => w.Missile, strongest: true);
        return all;
    }
}
