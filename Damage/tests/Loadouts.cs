using System;
using System.Collections.Generic;
using OverhaulDamage.Rules;

/// <summary>An attack as the game would report it: speeds and factors in the game's units, from the item files.</summary>
class Attack
{
    public string Name;
    public DamageKind Kind;
    public Weapon Weapon;
    /// <summary>Game swing or thrust speed (about 60 to 100), damage factor, and where on the weapon it lands.</summary>
    public float Speed, Factor, Impact = 0.78f;
    /// <summary>
    /// Joules of a standing man's full swing or stab as the game works them out for real items (Gear's list, middle of what is for sale; battle reports
    /// agree), where the spot below hits. The formulas in At only say how they change with the spot and with running or riding. 0 = the formula alone.
    /// </summary>
    public float Joules;
    public const float ListedAt = 0.78f;
    public bool Thrust;
    public bool TwoHands;
    public Workmanship Made = Workmanship.Common;
    /// <summary>Bow, crossbow or thrown: the game's missile damage.</summary>
    public float Missile;
    /// <summary>Closing speed in m/s from running or riding; Couched for a lance held by a galloping rider.</summary>
    public float Closing;
    public bool Couched;
    /// <summary>Metres from the grip to where the edge or head begins.</summary>
    public float EdgeFrom;

    public Strike At(BodyPart part, float skill = 0.3f, float toughness = 1f, float? impact = null)
    {
        float at = impact ?? Impact;
        var s = new Strike { Kind = Kind, Part = part, Thrust = Thrust, Skill = skill, Toughness = toughness, Sharpness = Weapon.Sharpness(Kind, Factor, Made), ShortPoint = Thrust ? Reach.ShortPoint(Weapon.LengthM) : 0f };
        if (Missile > 0) { s.EnergyJ = Missile * Tuning.JoulesPerMissileDamage; s.MassKg = Weapon.WeightKg; }
        else if (Couched)
        {   // CombatStatCalculator.CalculateStrikeMagnitudeForPassiveUsage
            float m = 20f / MathF.Pow(Closing, 0.1f) + Weapon.WeightKg + Tuning.ArmKg, v = Closing * 0.83f;
            s.EnergyJ = 0.5f * m * v * v; s.MassKg = Weapon.WeightKg + Tuning.CouchedKg;
        }
        else if (Thrust)
        {
            float m = Weapon.WeightKg + Tuning.ArmKg, v = Speed / 11.764706f + Closing * 0.5f, still = Speed / 11.764706f;
            s.EnergyJ = Joules > 0f ? Joules * v * v / (still * still) : 0.5f * m * v * v * Weapon.StabShare(TwoHands); s.MassKg = m;
        }
        else
        {
            float m = Weapon.MassBehindSwing(at), v = Speed / 4.5454545f * (0.5f + at * Weapon.LengthM) + Closing * 0.7f;
            float lm = Weapon.MassBehindSwing(ListedAt), lv = Speed / 4.5454545f * (0.5f + ListedAt * Weapon.LengthM);
            s.EnergyJ = Joules > 0f ? Joules * m * v * v / (lm * lv * lv) : 0.5f * m * v * v; s.MassKg = m;
        }
        return s;
    }
}

class Armoured
{
    public readonly List<ArmourPiece>[] Parts = new List<ArmourPiece>[7];
    public Armoured()
    {
        for (int i = 0; i < 7; i++) Parts[i] = new List<ArmourPiece>();
    }
    /// <summary>Pieces go on from the outside in, as the game side does it.</summary>
    public Armoured Add(ArmourSlot slot, ArmourMaterial material, float head = 0, float body = 0, float arms = 0, float legs = 0)
    {
        void Put(BodyPart part, float value) { if (value > 0) Parts[(int)part].Add(new ArmourPiece(slot, part, material, value)); }
        Put(BodyPart.Head, head); Put(BodyPart.Neck, head > 0 ? head : body);
        if (slot != ArmourSlot.Cape) Put(BodyPart.Abdomen, body);
        Put(BodyPart.Chest, body); Put(BodyPart.Shoulders, body); Put(BodyPart.Arms, arms); Put(BodyPart.Legs, legs);
        return this;
    }
    public List<ArmourPiece> this[BodyPart part] => Parts[(int)part];
}

/// <summary>Real troops from spnpccharacters.xml and the item files (v1.5.7).</summary>
static class Troops
{
    // Tier 1-2
    public static Armoured Recruit() => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Leather, head: 8)
        .Add(ArmourSlot.Body, ArmourMaterial.Cloth, body: 5, arms: 2, legs: 2).Add(ArmourSlot.Boots, ArmourMaterial.Leather, legs: 5);
    public static Armoured Infantryman() => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Cloth, head: 9)
        .Add(ArmourSlot.Body, ArmourMaterial.Cloth, body: 15, arms: 4, legs: 7).Add(ArmourSlot.Gloves, ArmourMaterial.Leather, arms: 4)
        .Add(ArmourSlot.Boots, ArmourMaterial.Leather, legs: 5);
    // Tier 4
    public static Armoured Swordsman() => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Plate, head: 28)
        .Add(ArmourSlot.Body, ArmourMaterial.Mail, body: 25, arms: 11, legs: 13).Add(ArmourSlot.Gloves, ArmourMaterial.Cloth, arms: 9)
        .Add(ArmourSlot.Boots, ArmourMaterial.Mail, legs: 23);
    // Tier 5-6
    public static Armoured Sergeant() => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Plate, head: 46)
        .Add(ArmourSlot.Cape, ArmourMaterial.Plate, body: 16, arms: 8).Add(ArmourSlot.Body, ArmourMaterial.Mail, body: 34, arms: 12, legs: 12)
        .Add(ArmourSlot.Gloves, ArmourMaterial.Mail, arms: 23).Add(ArmourSlot.Boots, ArmourMaterial.Mail, legs: 22);
    public static Armoured Legionary() => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Plate, head: 47)
        .Add(ArmourSlot.Cape, ArmourMaterial.Plate, body: 6, arms: 11).Add(ArmourSlot.Body, ArmourMaterial.Plate, body: 48, arms: 14, legs: 24)
        .Add(ArmourSlot.Gloves, ArmourMaterial.Plate, arms: 22).Add(ArmourSlot.Boots, ArmourMaterial.Plate, legs: 22);

    // Middle of the real items by class and tier, 1-2 and 5-6 (two-handed hammers: all three that are for sale). Until 0.19 the swords here had half the joules
    // of real ones, and the hammer, at 4 kg, nearly twice as many.
    static readonly Weapon SwordT2 = new Weapon(1.46f, 0.83f, 0.38f), SwordT5 = new Weapon(1.54f, 1.06f, 0.39f);
    public static readonly Attack Pitchfork = new Attack { Name = "pitchfork", TwoHands = true, Kind = DamageKind.Pierce, Thrust = true, Weapon = new Weapon(1.47f, 1.7f, 0.5f), Speed = 80, Factor = 1.5f };
    public static readonly Attack Cut2 = new Attack { Name = "tier 2 sword cut", Kind = DamageKind.Cut, Weapon = SwordT2, Speed = 85, Factor = 3.1f, Joules = 242 };
    public static readonly Attack Stab2 = new Attack { Name = "tier 2 sword stab", Kind = DamageKind.Pierce, Thrust = true, Weapon = SwordT2, Speed = 85, Factor = 2.1f, Joules = 120 };
    public static readonly Attack Cut5 = new Attack { Name = "tier 5 sword cut", Kind = DamageKind.Cut, Weapon = SwordT5, Speed = 92, Factor = 3.9f, Joules = 265 };
    public static readonly Attack Stab5 = new Attack { Name = "tier 5 sword stab", Kind = DamageKind.Pierce, Thrust = true, Weapon = SwordT5, Speed = 90, Factor = 2.8f, Joules = 119 };
    public static readonly Attack DaggerStab = new Attack { Name = "dagger stab", Kind = DamageKind.Pierce, Thrust = true, Weapon = new Weapon(0.62f, 0.54f, 0.19f), Speed = 98, Factor = 3.3f, Joules = 83 };
    public static readonly Attack Spear = new Attack { Name = "spear", TwoHands = true, Kind = DamageKind.Pierce, Thrust = true, Weapon = new Weapon(2.02f, 2.17f, 0.27f), Speed = 85, Factor = 2.5f, Joules = 173 };
    public static readonly Attack Axe = new Attack { Name = "one-handed axe", Kind = DamageKind.Cut, Weapon = new Weapon(1.08f, 0.63f, 0.79f), Speed = 82, Factor = 3.6f, Joules = 235 };
    public static readonly Attack Mace = new Attack { Name = "sergeant's mace", Kind = DamageKind.Blunt, Weapon = new Weapon(2.10f, 0.66f, 0.56f), Speed = 82, Factor = 3.06f, Joules = 300 };
    public static readonly Attack Hammer = new Attack { Name = "two-handed hammer", Kind = DamageKind.Blunt, Weapon = new Weapon(2.17f, 1.02f, 0.58f), Speed = 65, Factor = 3f, Joules = 502 };
    public static readonly Attack GreatAxe = new Attack { Name = "two-handed axe", Kind = DamageKind.Cut, Weapon = new Weapon(1.46f, 1.16f, 0.71f), Speed = 72, Factor = 3.5f, Joules = 471 };
    public static readonly Attack GreatSword = new Attack { Name = "two-handed sword", Kind = DamageKind.Cut, Weapon = new Weapon(1.67f, 1.09f, 0.39f), Speed = 85, Factor = 3.9f, Joules = 402 };
    // Launcher + ammunition damage from the item files
    public static readonly Attack HuntingBow = new Attack { Name = "hunting bow", Kind = DamageKind.Pierce, Weapon = new Weapon(0.05f, 0.9f, 0.5f), Factor = 2.8f, Missile = 40 };
    public static readonly Attack Longbow = new Attack { Name = "noble longbow", Kind = DamageKind.Pierce, Weapon = new Weapon(0.05f, 0.9f, 0.5f), Factor = 2.8f, Missile = 67 };
    public static readonly Attack HeavyCrossbow = new Attack { Name = "heavy crossbow", Kind = DamageKind.Pierce, Weapon = new Weapon(0.04f, 0.4f, 0.5f), Factor = 2.8f, Missile = 105 };
    public static readonly Attack Lance = new Attack { Name = "couched lance", Kind = DamageKind.Pierce, Thrust = true, Weapon = new Weapon(2.2f, 2.8f, 0.45f), Factor = 2.5f, Closing = 12, Couched = true };
}
