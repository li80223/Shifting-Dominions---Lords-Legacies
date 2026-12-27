using System;

namespace OverhaulCombat
{
    /// <summary>
    /// Where a soldier's guard is, and where it is going. While it moves it covers no side at all. A guard that he moves across
    /// by hand, from one side to another, turns a stab aside if it passes just as the stab arrives. Never changed, only replaced,
    /// so many threads can read it.
    /// </summary>
    public readonly struct GuardMove
    {
        /// <summary>None = the guard is down.</summary>
        public readonly Side From, To;
        public readonly float Start, Duration;
        /// <summary>He moved it himself; a guard that follows the enemy by itself never turns a stab.</summary>
        public readonly bool ByHand;
        private readonly bool _counts;
        private readonly float _lastSweep, _upFrom;

        private GuardMove(Side from, Side to, float start, float duration, bool byHand, bool counts, float lastSweep, float upFrom)
        {
            From = from; To = to; Start = start; Duration = duration; ByHand = byHand; _counts = counts; _lastSweep = lastSweep; _upFrom = upFrom;
        }

        public static GuardMove Standing(Side side) => new GuardMove(side, side, float.NegativeInfinity, 0f, false, false, float.NegativeInfinity, float.NegativeInfinity);

        public float End => Start + Duration;
        private float Middle => Start + Duration * 0.5f;

        /// <param name="seconds">What his weapon needs from one side to another.</param>
        public GuardMove Next(Side side, float now, float seconds, bool byHand)
        {
            if (side == To) return this;
            if (side == Side.None) return new GuardMove(To, side, now, 0f, false, false, _lastSweep, float.PositiveInfinity);
            // Lifting a guard from below isn't a sweep, and is quicker.
            if (To == Side.None) return new GuardMove(To, side, now, seconds * Tuning.GuardRaise, byHand, false, _lastSweep, now + seconds * Tuning.GuardRaise);
            // Only from a guard that stood still, and not again at once: waving the weapon about stops nothing.
            bool counts = byHand && Covers(now) && !(now - _lastSweep < Tuning.SweepAgain);
            return new GuardMove(To, side, now, seconds, byHand, counts, byHand ? now : _lastSweep, _upFrom);
        }

        /// <summary>It is there, and stops what comes from its side.</summary>
        public bool Covers(float now) => To != Side.None && now >= End;

        /// <summary>On its way from one side to another. Lifting it from below doesn't count.</summary>
        public bool Crossing(float now) => From != Side.None && To != Side.None && now < End;

        /// <summary>
        /// Raised, wherever it is turning to. Enough for a shield: it covers the whole front in the game, whichever side it is
        /// held to, so turning it must not be worse than leaving it where it is.
        /// </summary>
        public bool IsUp(float now) => To != Side.None && now >= _upFrom;

        /// <summary>A timed parry meets the blow on the way, so it is enough to be halfway there.</summary>
        public bool Halfway(float now) => To != Side.None && now >= Middle;

        /// <summary>Seconds between the moment the guard passes the middle and now: below 0 the attack came first.</summary>
        public float SincePassing(float now) => now - Middle;

        public static float Window(float skill) => Tuning.SweepWindow + Tuning.SweepWindowSkill * Blocking.Clamp01(skill / 300f);

        /// <summary>A sweep that is worth something, whether or not it comes at the right moment.</summary>
        public bool IsSweep => _counts;

        /// <summary>The guard passes in front of him now, and turns a stab aside.</summary>
        public bool TurnsStab(float now, float skill, float window = 1f) => _counts && now >= Start && Math.Abs(SincePassing(now)) <= Window(skill) * window * 0.5f;
    }

    /// <summary>How quickly a weapon can guard another side.</summary>
    public static class GuardSpeed
    {
        /// <summary>
        /// From one side to another: heavy, long and top-heavy weapons are slow, a second hand helps. Skill makes it quicker,
        /// wounds and lack of breath slower.
        /// </summary>
        public static float Seconds(in Weapon guard, float skill, float fitness = 1f)
        {
            float man = (Tuning.GuardMoveUnskilled - Tuning.GuardMoveSkill * Blocking.Clamp01(skill / 300f)) / Math.Max(0.5f, Blocking.Clamp01(fitness));
            if (guard.Shield) return (Tuning.GuardMoveShield + Tuning.GuardMoveShieldPerKg * guard.WeightKg) * man;
            return (Tuning.GuardMoveBase + Tuning.GuardMoveInertia * Turning(guard)) * (guard.Paired ? Tuning.GuardMovePaired : 1f) * man;
        }

        /// <summary>How hard a weapon is to swing round: 0.15 for a dagger, 0.6 for a sword, 0.9 for a great axe.</summary>
        public static float Turning(in Weapon weapon)
        {
            float balance = Blocking.Clamp01(weapon.Balance), centre = balance * weapon.LengthM;
            // Around the hand: the weight at its middle, and the length it is spread over.
            float inertia = weapon.WeightKg * (centre * centre + weapon.LengthM * weapon.LengthM / 12f);
            return (float)Math.Sqrt(Math.Max(0f, inertia) / (weapon.TwoHanded ? Tuning.GuardMoveTwoHanded : 1f)) * (1f + Tuning.GuardMoveTopHeavy * Math.Max(0f, balance - 0.4f));
        }

        /// <summary>The same as a multiplier on the game's own guard animations; 1 = an ordinary sword.</summary>
        public static float Pace(float seconds) =>
            !(seconds > 0f) ? 1f : Math.Max(Tuning.GuardPaceLeast, Math.Min(Tuning.GuardPaceMost, Tuning.GuardPaceReference / seconds));

        /// <summary>Soldiers can't sweep on purpose, so they turn a stab aside this often: more with skill and a quick weapon.</summary>
        public static float StabChance(in Weapon guard, float skill, float fitness = 1f)
        {
            if (!guard.HasGuard) return 0f;
            float quick = Math.Max(0.6f, Math.Min(1.5f, Tuning.GuardPaceReference / Seconds(guard, 150f)));
            return Math.Min(Tuning.StabChanceMost, (Tuning.StabChance + Tuning.StabChanceSkill * Blocking.Clamp01(skill / 300f)) * quick) * Blocking.Clamp01(fitness);
        }

        /// <summary>A number from 0 to 1 for one attack: the same on every thread, however often the engine asks.</summary>
        public static float Roll(int attacker, int victim, float now)
        {
            unchecked
            {
                uint h = (uint)attacker * 0x9E3779B1u ^ (uint)victim * 0x85EBCA77u ^ (uint)now.GetHashCode() * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return h / 4294967296f;
            }
        }
    }
}
