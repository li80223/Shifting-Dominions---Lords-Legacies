using System;

namespace OverhaulGear.Rules
{
    /// <summary>How a crossbow is spanned. None is a bow or sling, drawn by the arm.</summary>
    public enum Spanning { None, Hand, Lever, Windlass }

    /// <summary>What the game's item says about a bow or crossbow.</summary>
    public struct RangedFacts
    {
        public bool Crossbow;
        /// <summary>A bow the game holds like a longbow, or a crossbow it reloads like a light one: a longer push on the string.</summary>
        public bool LongPull;
        /// <summary>The game's damage of the bow alone, without the arrow's.</summary>
        public float Damage;
        /// <summary>The game forbids reloading it in the saddle.</summary>
        public bool NoReloadMounted;
    }

    /// <summary>What a bow or crossbow is, whoever holds it.</summary>
    public readonly struct RangedStats
    {
        /// <summary>Force at full draw, in kilograms. x 2.2 for the pounds archers speak of.</summary>
        public readonly float DrawKg;
        /// <summary>What it gives an ordinary arrow at full draw, before the arrow's own share.</summary>
        public readonly float EnergyJ;
        public readonly Spanning Spanning;
        /// <summary>Whether it can be reloaded while walking, and in the saddle. Bows can.</summary>
        public readonly bool ReloadWalking, ReloadMounted;

        public RangedStats(float drawKg, float energyJ, Spanning spanning, bool reloadWalking, bool reloadMounted)
        {
            DrawKg = drawKg; EnergyJ = energyJ; Spanning = spanning; ReloadWalking = reloadWalking; ReloadMounted = reloadMounted;
        }

        /// <summary>
        /// The game has no draw weight, but it has the power, and the one follows from the other: energy = force x the way of the
        /// string x what isn't lost. So the power stays what Damage makes of it today, and the draw weight is what that power takes.
        /// </summary>
        public static RangedStats From(RangedFacts bow)
        {
            float joules = Math.Max(0f, bow.Damage) * Tuning.JoulesPerRangedDamage;
            float perKg = bow.Crossbow ? (bow.LongPull ? Tuning.LightCrossbowJPerKg : Tuning.HeavyCrossbowJPerKg)
                : bow.LongPull ? Tuning.LongbowJPerKg : Tuning.ShortBowJPerKg;
            float draw = joules / perKg;
            Spanning by = !bow.Crossbow ? Spanning.None : draw <= Tuning.HandSpansKg ? Spanning.Hand : draw <= Tuning.LeverSpansKg ? Spanning.Lever : Spanning.Windlass;
            return new RangedStats(draw, joules, by, by == Spanning.None || by == Spanning.Hand, by != Spanning.Windlass && !bow.NoReloadMounted);
        }
    }

    /// <summary>One man with one bow or crossbow: what his strength makes of it. Skill runs from 0 to about 330.</summary>
    public readonly struct Draw
    {
        /// <summary>The bow's draw weight as a share of what he can draw fully. Above 1 it is too strong for him. 0 for a crossbow.</summary>
        public readonly float Effort;
        /// <summary>Share of the full energy his arrows get. 1 unless the bow is too strong for him.</summary>
        public readonly float Power;
        /// <summary>Seconds from one shot to the next being ready, without aiming.</summary>
        public readonly float ReadySeconds;
        /// <summary>Breath (of 100, as in Combat) for getting ready once, and for every second at full draw.</summary>
        public readonly float BreathPerShot, BreathHolding;
        /// <summary>
        /// How long the steady moment lasts, and a factor on the shake in it for how well the bow fits the man: 1 = at the limit of his strength,
        /// less with a lighter bow, more with one that is too strong. Not the size of his shake: skill is only in here as far as it lets him draw
        /// the bow. Combat sets the size by skill and multiplies.
        /// </summary>
        public readonly float SteadySeconds, Shake;

        private Draw(float effort, float power, float ready, float perShot, float holding, float steady, float shake)
        {
            Effort = effort; Power = power; ReadySeconds = ready; BreathPerShot = perShot; BreathHolding = holding; SteadySeconds = steady; Shake = shake;
        }

        /// <summary>The heaviest bow a man can draw fully.</summary>
        /// <param name="strength">0 to 1: how far he has gone in the strength branch of Athletics.</param>
        public static float AbleKg(float skill, float strength = 0f) =>
            (Tuning.DrawKgUntrained + Tuning.DrawKgPerSkill * Skill(skill)) * (1f + Tuning.StrengthDraws * (strength > 0f ? Math.Min(1f, strength) : 0f));

        public static Draw Of(RangedStats bow, float skill, float strength = 0f)
        {
            float share = Skill(skill) / 300f;
            if (bow.Spanning != Spanning.None)
            {
                int by = (int)bow.Spanning;
                float seconds = Tuning.SpanSeconds[by] * (Tuning.SpanSlowest + (Tuning.SpanFastest - Tuning.SpanSlowest) * Math.Min(1f, share));
                return new Draw(0f, 1f, seconds, Tuning.SpanBreath[by], 0f, Tuning.CrossbowSteadySeconds, Tuning.CrossbowShake);
            }
            float effort = bow.DrawKg / AbleKg(skill, strength);
            // Too strong a bow is only drawn as far as he can pull, and a half drawn bow loses more than half.
            float power = effort <= 1f ? 1f : (float)Math.Pow(1f / effort, Tuning.HalfDrawnLoses);
            float pull = Math.Min(1f, effort), over = Math.Max(0f, effort - 1f);
            return new Draw(effort, power,
                Tuning.NockSeconds * (Tuning.NockSlowest + (Tuning.NockFastest - Tuning.NockSlowest) * Math.Min(1f, share)) + Tuning.DrawSeconds * (0.5f + effort),
                Tuning.DrawBreath * pull, Tuning.HoldBreath * pull * pull,
                Tuning.SteadyMost + (Tuning.SteadyAtLimit - Tuning.SteadyMost) * pull,
                0.5f + 0.5f * pull * pull + Tuning.TooStrongShakes * over);
        }

        /// <summary>How much the shake grows each second after the steady moment, as a share of Shake.</summary>
        public float ShakeGrowth => BreathHolding <= 0f ? 0f : Tuning.TiringPerSecond * Effort;

        /// <summary>
        /// How much he shakes after so many seconds at full draw: unsettled at first, then the steady moment, then worse and worse.
        /// Skill itself isn't in here beyond the draw; Combat owns the size of the shake and makes this a multiplier on it.
        /// </summary>
        public float ShakeAfter(float secondsHeld)
        {
            float held = Math.Max(0f, secondsHeld);
            if (held < Tuning.SettleSeconds) return Shake * (Tuning.UnsettledShake + (1f - Tuning.UnsettledShake) * held / Tuning.SettleSeconds);
            float late = held - Tuning.SettleSeconds - SteadySeconds;
            // Nobody tires of holding a crossbow.
            return late <= 0f || BreathHolding <= 0f ? Shake : Math.Min(Tuning.MostShake, Shake * (1f + ShakeGrowth * late));
        }

        // Not a number counts as untrained.
        private static float Skill(float skill) => skill > 0f ? Math.Min(330f, skill) : 0f;
    }

    /// <summary>Kinds of arrows and bolts. Add new ones at the end: saves use the names.</summary>
    public enum ArrowKind { Plain, Bodkin, Broadhead, Fire, Blunt }

    /// <summary>What an arrow's head does with the energy. Multipliers for Damage; 1 = a plain arrow.</summary>
    public readonly struct ArrowHead
    {
        /// <summary>On sharpness: how well it gets through armour. And on the wound it makes once it is through.</summary>
        public readonly float Sharpness, Wound;
        public ArrowHead(float sharpness, float wound) { Sharpness = sharpness; Wound = wound; }

        public static ArrowHead Of(ArrowKind kind) => new ArrowHead(Tuning.ArrowSharpness[(int)kind], Tuning.ArrowWound[(int)kind]);

        /// <summary>
        /// The kind by the item's id and name, because the game knows no kinds. What says nothing is plain.
        /// blunt = the game's damage type for it.
        /// </summary>
        public static ArrowKind KindOf(string itemId, string name, bool blunt = false)
        {
            string text = (itemId + " " + name).ToLowerInvariant();
            bool Says(string word) => text.IndexOf(word, StringComparison.Ordinal) >= 0;
            if (blunt || Says("blunt") || Says("tournament")) return ArrowKind.Blunt;
            if (Says("burning") || Says("fire")) return ArrowKind.Fire;
            if (Says("bodkin") || Says("piercing")) return ArrowKind.Bodkin;
            if (Says("barbed") || Says("broad")) return ArrowKind.Broadhead;
            return ArrowKind.Plain;
        }
    }
}
