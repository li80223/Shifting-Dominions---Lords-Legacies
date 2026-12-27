using System;

namespace OverhaulDamage.Rules
{
    /// <summary>Same order as the game's DamageTypes.</summary>
    public enum DamageKind { Cut, Pierce, Blunt }
    public enum BodyPart { Head, Neck, Chest, Abdomen, Shoulders, Arms, Legs }
    /// <summary>Same order as the game's ArmorMaterialTypes, then our own: the game files scale and lamellar under Plate (see ArmourPiece.Of), and knows no piece of two layers.</summary>
    public enum ArmourMaterial { None, Cloth, Leather, Mail, Plate, Scale, ScaleOverMail }
    public enum ArmourSlot { Head, Cape, Body, Gloves, Boots }
    /// <summary>How well this one piece was made. Same order as the game's ItemQuality; Common is a piece without a modifier.</summary>
    public enum Workmanship { Poor, Inferior, Common, Fine, Masterwork, Legendary }
    /// <summary>Same order as HitDefence in the contracts.</summary>
    public enum Defence { Open, Blocked, Parried, Overpowered }

    /// <summary>Same values as Injury in the contracts.</summary>
    [Flags]
    public enum Injuries { None = 0, KnockedDown = 1, Bleeding = 2, WeakArm = 4, WeakLeg = 8, Internal = 16, Unconscious = 32 }

    /// <summary>What a weapon is, physically. Mirrors WeaponPhysics in the contracts.</summary>
    public readonly struct Weapon
    {
        public readonly float WeightKg, LengthM, Balance, Condition;

        public Weapon(float weightKg, float lengthM, float balance, float condition = 1f)
        {
            WeightKg = weightKg; LengthM = lengthM; Balance = balance; Condition = condition;
        }

        /// <summary>The mass that is behind a swing landing at this point (0 = the hand, 1 = the tip).</summary>
        public float MassBehindSwing(float impact)
        {
            float off = impact - Balance;
            return WeightKg / (1f + off * off / Tuning.MassSpread);
        }

        /// <summary>Share of the game's energy a stab by hand really has: a light weapon carries less of the arm's push, two hands push harder.</summary>
        public float StabShare(bool twoHands) =>
            WeightKg <= 0f ? 0f : WeightKg / (WeightKg + Tuning.StabHalfKg) * Tuning.StabScale * (twoHands ? Tuning.StabTwoHands : 1f);

        /// <summary>1 = a good edge or point in good condition. Workmanship comes on top of the limits, so it shows on the best weapons too.</summary>
        public float Sharpness(DamageKind kind, float damageFactor, Workmanship made = Workmanship.Common)
        {
            if (kind == DamageKind.Blunt) return 0f;
            float good = kind == DamageKind.Cut ? Tuning.GoodEdgeFactor : Tuning.GoodPointFactor;
            float sharp = Math.Max(Tuning.MinSharpness, Math.Min(Tuning.MaxSharpness, damageFactor / good));
            return sharp * (0.5f + 0.5f * Condition) * (1f + Tuning.WorkmanshipEdge * Tuning.WorkmanshipStep[(int)made]);
        }
    }

    /// <summary>One hit as it arrives at the body, in physical terms.</summary>
    public struct Strike
    {
        public DamageKind Kind;
        public BodyPart Part;
        /// <summary>A thrust can be aimed at gaps; an arrow can't.</summary>
        public bool Thrust;
        public float EnergyJ;
        /// <summary>Mass behind the hit.</summary>
        public float MassKg;
        public float Sharpness;
        /// <summary>0 = untrained, 1 = master.</summary>
        public float Skill;
        /// <summary>The victim's: 1 = average.</summary>
        public float Toughness;
        public Defence Defence;
        /// <summary>How much more often than usual he finds a gap: 1 = twice as often. For a man who holds his victim.</summary>
        public float GapSeek;
        /// <summary>How short the weapon is for a stab: 1 = a dagger, 0 = a sword or longer. A short point finds the gaps of a man who is open. See Reach.ShortPoint.</summary>
        public float ShortPoint;
        /// <summary>What earlier blows have left in the victim, in joules. See BodyState.Shaken.</summary>
        public float Shaken;
        /// <summary>Share of the edge, the point or a blunt weapon's blow that is lost because the weapon was too long for the distance. See Reach.</summary>
        public float AngleLoss;
        /// <summary>The shaft or grip hit, not the edge, point or head.</summary>
        public bool Shaft;
        /// <summary>What an arrow's head adds to the open wound: 0.3 = 30% more, 0 = a plain one. Not to the bruise.</summary>
        public float ExtraWound;

        /// <summary>The same shot with this arrow or bolt. Once per shot: both factors multiply.</summary>
        public Strike With(ArrowPoint point)
        {
            Strike s = this;
            s.Sharpness *= point.Sharpness;
            s.ExtraWound = (1f + s.ExtraWound) * point.Wound - 1f;
            return s;
        }
    }

    /// <summary>What an arrow's or bolt's head does. Factors; 1 = plain. A blunt one has sharpness 0.</summary>
    public readonly struct ArrowPoint
    {
        public readonly float Sharpness, Wound;
        public ArrowPoint(float sharpness, float wound) { Sharpness = Sound(sharpness); Wound = Sound(wound); }
        private static float Sound(float value) => value >= 0f && !float.IsInfinity(value) ? value : 1f;
    }

    /// <summary>What a hit did. The armour's wear is only applied when the hit is committed.</summary>
    public sealed class HitResult
    {
        public BodyPart Part;
        public DamageKind Kind;
        /// <summary>Hit points: the open wound, and bruising from the blow.</summary>
        public float Wound, Bruise;
        public float Damage => Wound + Bruise;
        /// <summary>The blow that got through the armour, in joules.</summary>
        public float Blow;
        /// <summary>1 or more knocks the victim down.</summary>
        public float KnockDownPower;
        /// <summary>It knocks a standing man down or injures him inside.</summary>
        public bool IsStrong => KnockDownPower >= 1f || Internal;
        public float KnockDownSeconds;
        public bool Internal;
        public bool Staggers;
        /// <summary>The hit found an exposed section.</summary>
        public bool FoundGap;
        /// <summary>Armour kept the edge or point from making any wound, whatever the bruise. Never for a blunt weapon or a hit with the shaft: they make none anyway.</summary>
        public bool Stopped => Kind != DamageKind.Blunt && Wound <= 0f && StoppedBy != ArmourMaterial.None;
        /// <summary>The piece that stopped the edge or point, if any.</summary>
        public ArmourMaterial StoppedBy;
        /// <summary>The strike's energy and the mass behind it before any armour, for its push on a rider.</summary>
        public float EnergyJ, MassKg;
        /// <summary>Its push on a rider as a share of what throws him, and whether it does. Set by the game side.</summary>
        public float SeatShare;
        public bool Thrown;
        internal ArmourPiece[] WornPieces;
        internal float[] Wear;

        /// <summary>Set for a result that is used again and again: it keeps its lists.</summary>
        private readonly bool _again;
        private float[] _wear;
        private ArmourPiece[] _pieces;

        public HitResult() { }
        internal HitResult(bool again) { _again = again; }

        internal void MakeWear(int count)
        {
            if (!_again) { Wear = new float[count]; WornPieces = new ArmourPiece[count]; return; }
            if (_wear == null || _wear.Length < count) { _wear = new float[count]; _pieces = new ArmourPiece[count]; }
            Array.Clear(_wear, 0, _wear.Length); Array.Clear(_pieces, 0, _pieces.Length);
            Wear = _wear; WornPieces = _pieces;
        }

        internal void Clear()
        {
            Wound = Bruise = Blow = KnockDownPower = KnockDownSeconds = EnergyJ = MassKg = SeatShare = 0f;
            Internal = Staggers = FoundGap = Thrown = false;
            StoppedBy = ArmourMaterial.None;
            Wear = null; WornPieces = null;
        }
    }
}
