using System;

namespace OverhaulCombat
{
    /// <summary>Whose parries count for soldiers.</summary>
    public enum SoldierParry
    {
        /// <summary>The engine's: a guard that has just come up.</summary>
        Game,
        /// <summary>Ours: like the player he has to see the attack and time his parry. Skill decides how often he does.</summary>
        Timed
    }

    public enum ParryTry { None, Parries, Mistimed }

    /// <summary>
    /// How a soldier's guard follows the player's rules. He can't press a key, so skill says how quickly he answers an attack and
    /// how often he answers it well. What holds, what it costs and what exhaustion does is the same as for the player.
    /// </summary>
    public static class SoldierGuard
    {
        /// <summary>Seconds from seeing an attack to answering it. An attack that came quicker he can only block.</summary>
        public static float Reaction(float skill, float tired) =>
            (Tuning.SoldierReaction - Tuning.SoldierReactionSkill * Blocking.Clamp01(skill / 300f)) / Exhaustion.Timing(tired);

        /// <summary>How often he times it, given time enough to see it.</summary>
        public static float ParryChance(float skill, float tired) =>
            (Tuning.SoldierParry + Tuning.SoldierParrySkill * Blocking.Clamp01(skill / 300f)) * Exhaustion.Timing(tired);

        /// <summary>How often he tries and is wrong. He still blocks, but like the player he then stands open.</summary>
        public static float MistimeChance(float skill, float tired) =>
            (Tuning.SoldierMistime - Tuning.SoldierMistimeSkill * Blocking.Clamp01(skill / 300f)) * Exhaustion.Recovery(tired);

        /// <param name="roll">0 to 1, the same however often one asks about this attack.</param>
        /// <param name="seenFor">Seconds since the attack was begun.</param>
        public static ParryTry Try(float roll, float skill, float tired, float seenFor)
        {
            if (!(seenFor >= Reaction(skill, tired))) return ParryTry.None;
            float parries = ParryChance(skill, tired);
            return roll < parries ? ParryTry.Parries : roll < parries + MistimeChance(skill, tired) ? ParryTry.Mistimed : ParryTry.None;
        }
    }

    /// <summary>How long a man can't answer. For whoever wants to use the moment.</summary>
    public static class Opening
    {
        /// <summary>Seconds, 0 = he can guard now. Each of the others is a moment in time, or something past for "not at all".</summary>
        /// <param name="attackEnds">His own attack and the recovery from it.</param>
        /// <param name="staggerEnds">After a hit he took, or a parry he ran into.</param>
        public static float Seconds(float attackEnds, float parryMissedUntil, float staggerEnds, float guardArrives, float now)
        {
            float until = Math.Max(Math.Max(attackEnds, parryMissedUntil), Math.Max(staggerEnds, guardArrives));
            // Nothing here lasts longer; a clock that jumped back must not leave him open for ever.
            return until > now ? Math.Min(Tuning.OpenMost, until - now) : 0f;
        }
    }

    /// <summary>Spreads work evenly: everybody gets his turn once in a while, a few in each tick.</summary>
    public struct Turns
    {
        private float _due;
        private int _next;

        /// <summary>How many have their turn in this tick.</summary>
        public int Due(int count, float dt, float every)
        {
            if (count <= 0) { _due = 0f; return 0; }
            _due += count * Math.Max(0f, dt) / every;
            int now = (int)Math.Min(count, _due);
            _due = Math.Min(1f, _due - now);
            return now;
        }

        /// <summary>Whose turn it is. The number of people may have changed since.</summary>
        public int Next(int count)
        {
            if (_next >= count) _next = 0;
            return _next++;
        }
    }
}
