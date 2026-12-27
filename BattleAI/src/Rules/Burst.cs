using System;

namespace OverhaulBattleAI.Rules
{
    /// <summary>What a man has in mind with his guard. How he holds it is Combat's.</summary>
    public enum Guarding { None, DefendFirst, Threaten, Attack }

    /// <summary>
    /// A man who goes in strikes a few times in a row, to hammer through a guard, and then gets out to recover. We only keep him in reach:
    /// when he swings is the engine's business, what a blow does to a guard is Combat's. The same for everyone.
    /// </summary>
    public static class Burst
    {
        /// <summary>
        /// Blows he can strike and never come to zero, a miss or a block at the end included, with something left for his guard. Combat's own word
        /// comes first; without it, by <see cref="Tuning.BlowCost"/>.
        /// </summary>
        public static int Safe(in Facing f) => f.GoodBlows ?? Safe(1 - f.Winded, Tuning.BlowCost, Tuning.WastedCost);

        public static int Safe(float breath, float cost, float wasted)
        {
            int n = 0;
            for (; n < Tuning.BlowsCounted && breath - cost - wasted >= Tuning.KeepsBreath - 0.001f; n++) breath -= cost;
            return n;
        }

        /// <summary>He has the breath for a blow, or as much as he will ever get: then he strikes all the same.</summary>
        public static bool CanStrike(in Facing f) => Safe(f) > 0 || 1 - f.Winded >= (1 - f.Exhaustion) * Tuning.RestsNearCap;

        /// <summary>The same against a man on the ground, who can't block: there one blow is worth the breath he would otherwise save.</summary>
        public static bool CanFinish(in Facing f) => CanStrike(f) || 1 - f.Winded >= Tuning.BlowCost + Tuning.KeepsBreath;

        /// <summary>How many blows he means to strike in this turn: more with skill and stamina, never more than are safe, and always at least one.</summary>
        public static int Blows(in Facing f, in Exposure him)
        {
            float skill = Math.Max(0, Math.Min(1, f.Skill));
            float fresh = Math.Max(0, Math.Min(1, 1 - f.Exhaustion));
            float n = Tuning.BurstLeast + (SwingTimes.Links(f) - Tuning.BurstLeast) * (f.Timed ? fresh : (skill + fresh) / 2);
            // Only a guard that is held has to be broken: as many blows as that takes, or no more than a short try.
            bool? breaks = him.GuardHeld > 0 || him.GuardWear > 0 ? Breaks(f, him) : (bool?)null;
            if (f.OnlyStabs) n = Math.Min(n, Tuning.BurstStabs);
            else if (breaks == true) n = Needs(him);
            else if (breaks == false) n = Math.Min(n, Tuning.BurstLeast);
            return Math.Max(1, Math.Min(Most(f, him), Math.Min(Safe(f), (int)Math.Round(n))));
        }

        /// <summary>The most he strikes in one turn: more only when that breaks the guard.</summary>
        public static int Most(in Facing f, in Exposure him) => !f.OnlyStabs && (Finishes(him) || (Breaks(f, him) == true && Needs(him) > SwingTimes.Links(f))) ? SwingTimes.Links(f) + 1 : SwingTimes.Links(f);

        /// <summary>Blows it takes to break his guard as it is now; 0 = nobody tells.</summary>
        public static int Needs(in Exposure him) => him.BlowWear <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling((1 - him.GuardWear) / him.BlowWear - 0.001f));

        /// <summary>Whether one burst is sure to do that. Null = nobody tells. Who can only stab never tries: stabs go past a guard or into a
        /// shield, they don't wear it down.</summary>
        public static bool? Breaks(in Facing f, in Exposure him) => f.OnlyStabs ? false : him.BlowWear <= 0 ? (bool?)null : Needs(him) <= Math.Min(SwingTimes.Links(f) + 1, Safe(f));

        /// <summary>He only holds up a guard that a rested man breaks in one burst, but this one hasn't the breath for that yet: better to rest a little longer.</summary>
        public static bool Gathers(in Facing f, in Exposure him) => him.GuardHeld > 0 && Breaks(f, him) == false && !f.OnlyStabs
            && Needs(him) <= Math.Min(SwingTimes.Links(f) + 1, Safe((1 - f.Exhaustion) * Tuning.RestsNearCap, Tuning.BlowCost, Tuning.WastedCost));

        /// <summary>A miss or a block shortens his burst. Not when the guard is nearly gone, or is only held up: that one he means to wear down.</summary>
        public static bool GoesOn(in Exposure him) => Finishes(him) || him.GuardHeld >= Tuning.GuardHeldFor;

        /// <summary>One more might do it: the guard is nearly gone.</summary>
        public static bool Finishes(in Exposure him) => him.GuardWear >= Tuning.GuardNearlyGone;

        /// <summary>What ends it before its time. The heavy blow is <see cref="Engagement"/>'s.</summary>
        /// <param name="between">Between two blows of the burst, not on the way in.</param>
        public static bool Stops(in Surroundings s, bool between) =>
            s.Parried || s.Man.GuardWear >= Tuning.GuardNearlyGone
            || (between && (s.Threatened || !(s.Him.Down ? CanFinish(s.Man) : CanStrike(s.Man)) || s.Man.Gap > Distance.Reach(s.Man) + Tuning.BurstFollowsM));

        /// <summary>
        /// A swing that has begun goes on: taking it back costs him breath and gains nothing. So the hint stays as it is while he draws back, unless
        /// he draws back against someone else. An order to attack that was only just given stays a moment too, for his swing may be about to begin;
        /// but then a blow that is coming is reason enough to guard.
        /// </summary>
        /// <param name="last">The hint that still runs; None = none does.</param>
        /// <param name="fresh">It was given less than <see cref="Tuning.HintHolds"/> ago, and he let go of no blow since.</param>
        public static Guarding Keeps(Guarding next, Guarding last, bool drawsBack, bool sameMan, bool fresh, bool blowComes) =>
            sameMan && last > Guarding.DefendFirst && next < last && (drawsBack || (fresh && !blowComes)) ? last : next;

        /// <summary>
        /// Attack in his turn, once he reaches his opponent. Threaten, so a blow only at an opening, beside a friend's turn, behind a friend, and
        /// while his block moves him, within reach too. Everywhere else the guard first, also while someone other than his opponent strikes at
        /// him. None = Combat decides alone: nobody near, or the game's own charge.
        /// </summary>
        /// <param name="reaches">His opponent is within reach, the quick step included.</param>
        /// <param name="alone">Seconds without an opponent. After a while he may use an opening, or he would be beaten without ever answering.</param>
        public static Guarding Guards(Cause why, bool bursting, bool reaches = true, bool has = true, float alone = 0, bool side = false)
        {
            if (why == Cause.NoEnemyNear || why == Cause.OrderToCharge) return Guarding.None;
            if (side || !reaches) return Guarding.DefendFirst;
            if (!has) return alone >= Tuning.AloneFor ? Guarding.Threaten : Guarding.DefendFirst;
            if (bursting) return Guarding.Attack;
            switch (why)
            {
                case Cause.Inside: case Cause.BlockMovesOn: return Guarding.Threaten;
                // A threat counts as an attacker, and two of those are what a man can't block.
                case Cause.Threatens: case Cause.FriendAhead: return Choices.OneStriker ? Guarding.DefendFirst : Guarding.Threaten;
                default: return Guarding.DefendFirst;
            }
        }
    }
}
