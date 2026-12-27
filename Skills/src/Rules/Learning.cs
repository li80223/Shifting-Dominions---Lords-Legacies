using System;

namespace OverhaulSkills.Rules
{
    public enum Lesson { Hit, GuardHeld, Parry, Sweep, Push, Throw }

    /// <summary>
    /// An idea (DESIGN.md §15, 22 to 25): what a fight teaches beside hits. Everything is a share of what the game would give for the hit in
    /// question, so its own balance of experience stays. The hit itself stays the game's.
    /// </summary>
    public static class Learning
    {
        /// <param name="timesBefore">How often this same opponent has taught him this in this battle.</param>
        public static float Share(Lesson lesson, int timesBefore) =>
            lesson == Lesson.Hit ? 1f : Of(lesson) * (float)Math.Pow(Tuning.LearnAgain, Math.Max(0, timesBefore));

        /// <summary>The weapon skill it goes to; None means Athletics. A guard teaches the weapon that held, and the one beside a shield.</summary>
        public static WeaponSkill Goes(Lesson lesson, string weapon, string offHand) =>
            lesson == Lesson.Push || lesson == Lesson.Throw ? WeaponSkill.None : WeaponSkills.InHand(weapon, offHand);

        private static float Of(Lesson lesson)
        {
            switch (lesson)
            {
                case Lesson.GuardHeld: return Tuning.LearnGuard;
                case Lesson.Parry: return Tuning.LearnParry;
                case Lesson.Sweep: return Tuning.LearnSweep;
                case Lesson.Push: return Tuning.LearnPush;
                default: return Tuning.LearnThrow;
            }
        }
    }
}
