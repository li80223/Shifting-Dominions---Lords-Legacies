using System;

namespace OverhaulDamage.Rules
{
    /// <summary>One piece of armour as it lies over one body part. It wears out where it is hit.</summary>
    public sealed class ArmourPiece
    {
        public readonly ArmourMaterial Material;
        public readonly float Value;
        /// <summary>0 = as new, 1 = ruined.</summary>
        public float Wear;
        /// <summary>What it takes to ruin it. By its material unless Gear says otherwise.</summary>
        public ArmourToughness Toughness;
        private readonly float _cover;

        /// <param name="listed">Somebody has said what this very item is made of, so it is taken as it is.</param>
        public ArmourPiece(ArmourSlot slot, BodyPart part, ArmourMaterial material, float value, bool listed = false)
            : this(listed ? material : Of(slot, material), value, Tuning.SlotCover[(int)slot, (int)part]
                * (Tuning.CoverAtZero + (1f - Tuning.CoverAtZero) * Math.Min(1f, value / Tuning.FullCoverAt[(int)part]))) { }

        public ArmourPiece(ArmourMaterial material, float value, float cover) : this(material, value, cover, ArmourToughness.Of(material, value)) { }

        private ArmourPiece(ArmourMaterial material, float value, float cover, in ArmourToughness toughness)
        {
            Material = material; Value = value; _cover = cover; Toughness = toughness;
        }

        /// <summary>Another one like it, not worn yet.</summary>
        public ArmourPiece AsNew() => new ArmourPiece(Material, Value, _cover, Toughness);

        /// <summary>What the game files as plate is mostly scale, lamellar or brigandine on body and shoulders; helmets, gloves and greaves are solid.</summary>
        public static ArmourMaterial Of(ArmourSlot slot, ArmourMaterial material) =>
            material == ArmourMaterial.Plate && (slot == ArmourSlot.Body || slot == ArmourSlot.Cape) ? ArmourMaterial.Scale : material;

        /// <summary>For the report at the end: the game's EquipmentIndex and the item, and how worn it was when the battle began.</summary>
        public int Slot = -1;
        public string Item;
        public float WornBefore;

        /// <summary>Share of its protection that is gone: a ruined piece still keeps a little.</summary>
        public float Lost => Tuning.OldWear ? Wear : Wear * (1f - Toughness.Keeps);
        /// <summary>The same against blows. Where scales are missing an edge is through at once, but their neighbours and the backing still spread a blow.</summary>
        private float LostToBlows => !Tuning.OldWear && Toughness.Fails == ArmourFailure.PlatesLost ? Lost * Tuning.BlowsNoticeLostPlates : Lost;

        /// <summary>Share of the body part that is covered. Holes and torn links expose more of it.</summary>
        public float Cover => _cover * (1f - 0.5f * Lost);

        /// <summary>Joules an edge or point must spend to get through.</summary>
        /// <param name="massKg">What is behind the hit: tells an arrow from a spear.</param>
        public float ResistJ(DamageKind kind, float massKg = 0f) =>
            (Material == ArmourMaterial.ScaleOverMail ? Layers(Resist(ArmourMaterial.Scale, kind, massKg), Resist(ArmourMaterial.Mail, kind, massKg)) : Resist(Material, kind, massKg)) * (1f - Lost);

        private float Resist(ArmourMaterial material, DamageKind kind, float massKg) =>
            (kind == DamageKind.Cut ? Tuning.CutResist : Tuning.PierceResist)[(int)material] * CountedPoints(material, kind, Value, massKg) * Thin(kind, massKg)
                * (material == ArmourMaterial.Scale && IsWidePoint(kind, massKg) ? Tuning.WidePointOnScale : 1f);

        /// <summary>Share of its resistance a light piece has left against a blade in the hand.</summary>
        private float Thin(DamageKind kind, float massKg) =>
            Value >= Tuning.ThinBelow || !InHand(kind, massKg) ? 1f : (float)Math.Pow(Value / Tuning.ThinBelow, Tuning.ThinPower - 1f);

        /// <summary>An edge, or a point with more behind it than an arrow has.</summary>
        public static bool InHand(DamageKind kind, float massKg) => kind == DamageKind.Cut || kind == DamageKind.Pierce && massKg >= Tuning.WidePointFromKg;

        public static bool IsWidePoint(DamageKind kind, float massKg) =>
            kind == DamageKind.Pierce && massKg >= Tuning.WidePointFromKg && massKg < Tuning.WidePointUpToKg;

        private static float Layers(float one, float other) => Math.Max(one, other) + Tuning.SecondLayer * Math.Min(one, other);

        /// <summary>The layer that is hit first and wears: scale lies on top.</summary>
        internal ArmourMaterial Outside => Material == ArmourMaterial.ScaleOverMail ? ArmourMaterial.Scale : Material;

        /// <summary>Armour points as a hit meets them: high values of scale count for less against points, those of mail against arrows and bolts, everything else in full.</summary>
        public static float CountedPoints(ArmourMaterial material, DamageKind kind, float value, float massKg = 0f)
        {
            if (kind != DamageKind.Pierce) return value;
            return material == ArmourMaterial.Scale ? Above(value, Tuning.FullPoints, Tuning.ShareAboveFull)
                : material == ArmourMaterial.Mail && massKg < Tuning.WidePointFromKg ? Above(value, Tuning.MailFullPoints, Tuning.MailShareAboveFull) : value;
        }

        private static float Above(float value, float full, float share) => value <= full ? value : full + (value - full) * share;

        /// <summary>Share of a blow the piece takes up.</summary>
        public float Absorb(float strength)
        {
            float value = Value * strength * (1f - LostToBlows);
            float Share(ArmourMaterial material) => Tuning.AbsorbMost[(int)material] * value / (value + Tuning.AbsorbHalfAt[(int)material]);
            return (Material == ArmourMaterial.ScaleOverMail ? Math.Min(Tuning.LayersAbsorbMost, Layers(Share(ArmourMaterial.Scale), Share(ArmourMaterial.Mail))) : Share(Material)) * _cover;
        }
    }
}
