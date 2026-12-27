using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;
using OverhaulSkills.Rules;
using TaleWorlds.Core;
using D = OverhaulDamage.Rules;

/// <summary>One use of one weapon, shield or kind of ammunition.</summary>
class WeaponRow
{
    public GameItem Item;
    public WeaponComponentData Use;
    public int UseIndex;
    public WeaponSkill Skill;
    /// <summary>False for ammunition and siege stones: they have no weapon stats of their own.</summary>
    public bool HasStats;
    public WeaponStats Stats;
    public Blow Swing, Thrust, Missile;
    public readonly List<string> Marks = new List<string>();

    public string Class => Use.WeaponClass.ToString();
    public string UseName => string.IsNullOrEmpty(Use.WeaponDescriptionId) ? Class : Use.WeaponDescriptionId;
    public float Kg => Item.Item.Weight;
    public float Length => Use.GetRealWeaponLength();
    public float Balance => HasStats ? Stats.Balance : 0.5f;
    public bool Melee => Use.IsMeleeWeapon;
    public bool Shield => Use.IsShield;
    public bool Ammunition => Use.IsAmmo;
    public bool Siege => Class is "Boulder" or "BallistaBoulder" or "BallistaStone" || Item.Id.Contains("ballista") || Item.Id.Contains("boulder");
    public bool TwoHanded => (Use.WeaponFlags & WeaponFlags.NotUsableWithOneHand) != 0;
    /// <summary>Practice weapons, tools and quest pieces would blur the averages.</summary>
    public bool Ordinary => Item.ForSale && !Siege && Item.Tier > 0;
}

/// <summary>One piece of armour.</summary>
class ArmourRow
{
    public GameItem Item;
    public string Slot;
    public ArmorComponent Armour;
    /// <summary>What the game files it as. Piece.Material is what Damage counts it as.</summary>
    public D.ArmourMaterial Material;
    /// <summary>The body part it is mainly for, and its value there.</summary>
    public D.BodyPart Part;
    public D.ArmourSlot DamageSlot;
    public float Value;
    public bool Horse;
    public D.ArmourPiece Piece;
    /// <summary>In Gear's table of corrected materials: Damage then takes the material as it is given.</summary>
    public bool Listed;
    /// <summary>By Reference hit: average damage, and the share of edges or points that never reach the body.</summary>
    public float[] Damage, Stopped;
    public readonly List<string> Marks = new List<string>();
    public float Kg => Item.Item.Weight;
    /// <summary>Scale, lamellar and brigandine by name. The game has no material for them.</summary>
    public bool Scales => Names.Scales.IsMatch(Item.Name);
}

/// <summary>A blow as it leaves the weapon, before Damage's rules.</summary>
class Blow
{
    public D.DamageKind Kind;
    public bool IsThrust;
    public float Joules, MassKg, Sharpness;
    public D.Strike Strike(D.BodyPart part) => new D.Strike { Kind = Kind, Part = part, Thrust = IsThrust, EnergyJ = Joules, MassKg = MassKg, Sharpness = Sharpness, Skill = 1f / 3, Toughness = 1 };
    public Blow With(float joules = 1f, float sharpness = 1f) => new Blow { Kind = Kind, IsThrust = IsThrust, Joules = Joules * joules, MassKg = MassKg, Sharpness = Sharpness * sharpness };
}

static class Rows
{
    /// <summary>Where on the weapon a swing lands, as in tools/conversion.</summary>
    const float SwingAt = 0.78f;

    public static List<WeaponRow> Weapons(List<GameItem> items)
    {
        var rows = new List<WeaponRow>();
        foreach (GameItem item in items)
        {
            int index = 0;
            foreach (WeaponComponentData use in item.Uses)
            {
                var row = new WeaponRow { Item = item, Use = use, UseIndex = index++, Skill = WeaponSkills.IsShield(use.WeaponClass.ToString()) ? WeaponSkill.None : WeaponSkills.Ours(use.WeaponClass.ToString()) };
                if (OverhaulGear.Items.TryFamily(use.WeaponClass, out WeaponFamily family))
                {
                    row.HasStats = true;
                    row.Stats = WeaponStats.From(new ItemFacts { Family = family, WeightKg = item.Item.Weight, LengthM = row.Length, CentreOfMassM = use.CenterOfMass, Tier = item.Tier, Made = Workmanship.Common });
                }
                rows.Add(row);
            }
        }
        // A bow is tried with the middle one of the arrows for sale, a crossbow with the middle bolt, a sling with the middle stone.
        WeaponRow Ammo(WeaponClass kind) => rows.Where(r => r.Use.WeaponClass == kind && r.Ordinary).OrderBy(r => r.Use.ThrustDamage).ThenBy(r => r.Item.Id).ToList() is var all ? all[all.Count / 2] : null;
        foreach (WeaponRow row in rows) Blows(row, row.Use.IsRangedWeapon && !row.Use.IsConsumable ? Ammo(row.Use.AmmoClass) : null);
        return rows;
    }

    static void Blows(WeaponRow row, WeaponRow ammo)
    {
        WeaponComponentData w = row.Use;
        float kg = row.Kg, length = row.Length;
        if (row.Shield || row.Ammunition || row.Siege || !row.HasStats && w.WeaponClass != WeaponClass.Stone) return;
        if (!row.Melee)
        {
            float damage = w.ThrustDamage + (ammo?.Use.ThrustDamage ?? 0);
            if (damage <= 0) return;
            // A throwing axe cuts: the game reads its swing for that. Damage gives every missile the factor of a good point.
            var kind = (D.DamageKind)(int)(ammo?.Use.ThrustDamageType ?? (w.WeaponClass == WeaponClass.ThrowingAxe ? w.SwingDamageType : w.ThrustDamageType));
            row.Missile = new Blow { Kind = kind, Joules = damage * D.Tuning.JoulesPerMissileDamage, MassKg = ammo?.Kg ?? kg, Sharpness = new D.Weapon(kg, length, row.Balance).Sharpness(kind, D.Tuning.GoodPointFactor) };
            return;
        }
        var body = new D.Weapon(kg, length, row.Balance);
        if (w.SwingDamage > 0 && w.SwingDamageType != DamageTypes.Invalid)
        {
            var kind = (D.DamageKind)(int)w.SwingDamageType;
            float magnitude = CombatStatCalculator.CalculateStrikeMagnitudeForSwing(w.SwingSpeed / 4.5454545f, SwingAt, kg, length, w.TotalInertia, w.CenterOfMass, 0);
            row.Swing = new Blow { Kind = kind, Joules = magnitude / D.Tuning.SwingMagnitudePerJoule, MassKg = body.MassBehindSwing(SwingAt), Sharpness = body.Sharpness(kind, w.SwingDamageFactor) };
        }
        if (w.ThrustDamage > 0 && w.ThrustDamageType != DamageTypes.Invalid)
        {
            var kind = (D.DamageKind)(int)w.ThrustDamageType;
            float magnitude = CombatStatCalculator.CalculateStrikeMagnitudeForThrust(w.ThrustSpeed / 11.764706f, kg, 0, false);
            row.Thrust = new Blow { Kind = kind, IsThrust = true, Joules = magnitude / D.Tuning.ThrustMagnitudePerJoule * body.StabShare(row.TwoHanded), MassKg = kg + D.Tuning.ArmKg, Sharpness = body.Sharpness(kind, w.ThrustDamageFactor) };
        }
    }

    public static List<ArmourRow> Armours(List<GameItem> items)
    {
        var rows = new List<ArmourRow>();
        foreach (GameItem item in items)
        {
            if (!(item.Item.ItemComponent is ArmorComponent a)) continue;
            var row = new ArmourRow { Item = item, Armour = a, Material = (D.ArmourMaterial)(int)a.MaterialType, Slot = item.Item.Type.ToString() };
            switch (item.Item.Type)
            {
                case ItemObject.ItemTypeEnum.HeadArmor: Main(D.ArmourSlot.Head, D.BodyPart.Head, a.HeadArmor); break;
                case ItemObject.ItemTypeEnum.Cape: Main(D.ArmourSlot.Cape, D.BodyPart.Shoulders, a.BodyArmor); break;
                case ItemObject.ItemTypeEnum.HandArmor: Main(D.ArmourSlot.Gloves, D.BodyPart.Arms, a.ArmArmor); break;
                case ItemObject.ItemTypeEnum.LegArmor: Main(D.ArmourSlot.Boots, D.BodyPart.Legs, a.LegArmor); break;
                case ItemObject.ItemTypeEnum.HorseHarness: row.Horse = true; row.Value = a.BodyArmor; break;
                default: Main(D.ArmourSlot.Body, D.BodyPart.Chest, a.BodyArmor); break;
            }
            rows.Add(row);

            void Main(D.ArmourSlot slot, D.BodyPart part, float value)
            {
                row.DamageSlot = slot; row.Part = part; row.Value = value;
                row.Listed = ArmourTable.TryGet(item.Id, out ArmourMade made);
                row.Piece = row.Listed ? new D.ArmourPiece(slot, part, Named(made), value, listed: true) : ByRule(row);
            }
        }
        return rows;
    }

    /// <summary>The piece as Damage takes it without Gear's table: by how the game files it.</summary>
    public static D.ArmourPiece ByRule(ArmourRow row) => new D.ArmourPiece(row.DamageSlot, row.Part, row.Material, row.Value);

    /// <summary>By name, as Damage's bridge does: the two lists are in a different order.</summary>
    public static D.ArmourMaterial Named(ArmourMade made) => Enum.Parse<D.ArmourMaterial>(made.ToString());

    public static float Median(IEnumerable<float> values)
    {
        var v = values.OrderBy(x => x).ToList();
        return v.Count == 0 ? float.NaN : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }
}
