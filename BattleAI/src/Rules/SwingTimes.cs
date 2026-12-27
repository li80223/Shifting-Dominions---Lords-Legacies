using System;

namespace OverhaulBattleAI.Rules
{
    /// <summary>How long this man's blows take, by his skill, his weapon and his breath, and how many he links. The figures are in <see cref="Tuning"/>.</summary>
    public static class SwingTimes
    {
        /// <summary>From drawing back to letting go.</summary>
        public static float Draws(in Facing man) => Drawn(man.Skill, Heft(man.OwnLength, man.Heavy)) * Tired(man);

        /// <summary>From the start of a blow to the hit.</summary>
        public static float Lands(in Facing man) => Draws(man) + Flies(man.Skill) * Tired(man);

        /// <summary>The same for his enemy, taken as rested.</summary>
        public static float HisLands(in Facing man) => Drawn(man.HisSkill, Heft(man.HisLength, man.HisHeavy)) + Flies(man.HisSkill);

        /// <summary>After it, before he can do anything else.</summary>
        public static float Recovers(in Facing man, bool missed = false) =>
            Of(Tuning.RecoverSeconds, Heft(man.OwnLength, man.Heavy)) * (Tuning.RecoverUnskilled - Tuning.RecoverSkill * Part(man.Skill)) * (missed ? Tuning.MissRecovers : 1) * Tired(man);

        /// <summary>Blows in a row that cost nothing extra.</summary>
        public static int Links(in Facing man) => !man.Timed ? Tuning.BurstMost : Tuning.LinksLeast + (int)(Tuning.LinksSkill * Part(man.Skill) + 0.001f);

        /// <summary>How long he stays for his next blow in one turn: the last one may have missed.</summary>
        public static float Next(in Facing man) => Recovers(man, true) + Tuning.BeginsNext + Lands(man);

        /// <summary>How long a turn may take before its first blow.</summary>
        public static float First(in Facing man) => Tuning.BeginsFirst + Lands(man);

        /// <summary>How long he has for one single blow at a sudden chance.</summary>
        public static float Single(in Facing man) => Tuning.BeginsSingle + Lands(man);

        /// <summary>How long he waits, near enough for a step, for the blow to start.</summary>
        public static float Set(in Facing man) => Tuning.BeginsSet;

        // 0 = a dagger, 1 = a sword, 2 = a great axe.
        private static float Heft(float length, float heavy) => heavy > 0 ? 1 + Part(heavy) : 1 - Part((0.9f - length) / 0.45f);
        private static float Of(float[] of, float heft) { int i = heft < 1 ? 0 : 1; return of[i] + (of[i + 1] - of[i]) * (heft - i); }
        private static float Drawn(float skill, float heft) => Math.Max(Tuning.DrawLeast, Of(Tuning.DrawSeconds, heft) * (Tuning.DrawUnskilled - Tuning.DrawSkill * Part(skill)));
        private static float Flies(float skill) => Tuning.FliesSeconds - Tuning.FliesSkill * Part(skill);
        private static float Tired(in Facing man) => 1 + Tuning.TiredTakes * Part(man.Winded);
        private static float Part(float v) => Math.Max(0, Math.Min(1, v));
    }
}
