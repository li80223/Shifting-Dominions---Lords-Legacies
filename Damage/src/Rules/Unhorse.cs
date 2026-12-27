using System;

namespace OverhaulDamage.Rules
{
    /// <summary>
    /// What throws a rider. A blow counts by its push, mass times speed (kg m/s), not by its wound: armour stops an edge, but not the shove.
    /// Riding and weight hold him in the saddle. What doesn't throw him shakes him, and shakes from several men add up for some seconds.
    /// </summary>
    public static class Unhorse
    {
        /// <summary>The push of a hit: its energy and the mass behind it turned back into momentum.</summary>
        /// <param name="winged">A stab with a spear whose wings or hooks catch him.</param>
        public static float Push(float energyJ, float massKg, BodyPart part, bool winged = false) =>
            energyJ <= 0f || massKg <= 0f ? 0f : (float)Math.Sqrt(2f * energyJ * massKg) * Tuning.SeatByPart[(int)part] * (winged ? Tuning.WingedPush : 1f);

        /// <summary>What a hook adds when a man on foot catches a rider with it. The faster the horse, the sooner it is torn from him.</summary>
        public static float Hook(float horseSpeed) => Tuning.HookPull * Slow(horseSpeed, Tuning.HookFullTo, Tuning.HookNoneFrom);

        /// <summary>A man on foot who drags at a rider with his hands for this long. Nothing once the horse moves off.</summary>
        /// <param name="strength">1 = an average man with all his breath, unhurt.</param>
        public static float Drag(float seconds, float horseSpeed, float strength = 1f) =>
            horseSpeed > Tuning.DragUpTo ? 0f : Tuning.DragPerSecond * Math.Max(0f, seconds) * Math.Max(0f, Math.Min(Tuning.DragStrongest, strength));

        /// <summary>Whether men with this much strength together get him off if they go on long enough. He settles while they pull, so a weak pull only comes so far.</summary>
        public static bool Suffices(float strength, float hold) => Drag(1f, 0f, 1f) * strength * Tuning.SeatHalfLife / (float)Math.Log(2) > hold;

        /// <summary>The push it takes to throw him.</summary>
        /// <param name="resistance">The game's resistance to being unhorsed: 0.4, and 0.1 more for every 100 points of riding. Perks are in it.</param>
        public static float Hold(float resistance, float armourKg) =>
            Tuning.SeatHold * Math.Max(Tuning.SeatLeast, Math.Min(Tuning.SeatMost, resistance / Tuning.SeatAverage))
            * (Tuning.RiderKg + Math.Max(0f, armourKg)) / (Tuning.RiderKg + Tuning.RiderUsualArmourKg);

        private static float Slow(float speed, float fullTo, float noneFrom) => Math.Max(0f, Math.Min(1f, (noneFrom - speed) / (noneFrom - fullTo)));
    }

    /// <summary>What came of a moment of dragging at a rider.</summary>
    public enum RiderPull
    {
        /// <summary>He is no rider, one of the two is out of it, or the man who pulls sits on a horse himself. Let go.</summary>
        NotPossible,
        /// <summary>The horse is too fast now; nothing was pulled.</summary>
        TooFast,
        /// <summary>He still sits, but those who pull now get him off if they go on.</summary>
        HoldsOn,
        /// <summary>He still sits, and those who pull now never get him off without more men.</summary>
        NeedsHelp,
        /// <summary>He comes off with this pull and is on the ground.</summary>
        Off
    }

    /// <summary>How shaken one rider is: 0 = firm, 1 = he falls. It fades.</summary>
    public sealed class Seat
    {
        private float _shaken, _at;

        public float Shaken(float now) => _shaken <= 0f ? 0f : _shaken * (float)Math.Pow(0.5, Math.Max(0f, now - _at) / Tuning.SeatHalfLife);

        /// <summary>Whether this push would throw him. Changes nothing.</summary>
        /// <param name="share">The push divided by his hold.</param>
        public bool Falls(float share, float now) => Counts(share) && Shaken(now) + share >= 1f;

        /// <summary>The push has really happened. True, and he starts afresh, when it throws him.</summary>
        public bool Shake(float share, float now)
        {
            if (!Counts(share)) return false;
            float shaken = Shaken(now) + share;
            _at = now;
            _shaken = shaken >= 1f ? 0f : shaken;
            return shaken >= 1f;
        }

        private readonly System.Collections.Generic.Dictionary<int, (float strength, float at)> _hands = new System.Collections.Generic.Dictionary<int, (float strength, float at)>();

        /// <summary>The strength of all who pull at him now, this man included, with what he has now.</summary>
        /// <param name="takesHold">Off: he only asks, and isn't remembered.</param>
        public float Hands(int by, float strength, float now, bool takesHold)
        {
            float all = strength;
            foreach (var hand in _hands) if (hand.Key != by && now >= hand.Value.at && now - hand.Value.at <= Tuning.DragForgets) all += hand.Value.strength;
            if (takesHold) _hands[by] = (strength, now);
            return all;
        }

        /// <summary>A steady pull counts however small each moment of it is.</summary>
        public bool Drag(float share, float now)
        {
            float shaken = Shaken(now) + Math.Max(0f, share);
            _at = now;
            _shaken = shaken >= 1f ? 0f : shaken;
            return shaken >= 1f;
        }

        /// <summary>Arrows and light cuts don't move him, however many there are.</summary>
        private static bool Counts(float share) => share >= Tuning.SeatIgnores;
    }
}
