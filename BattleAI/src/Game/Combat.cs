using System;

namespace OverhaulBattleAI
{
    /// <summary>How a blow ended, as Combat tells it.</summary>
    public enum Ending { Missed, Hit, Blocked, Parried, GuardBroken }

    /// <summary>What Combat knows about a man. The bridge fills these in; without it, or below Combat's Exhaustion test level, there is no answer.</summary>
    public static class Combat
    {
        /// <summary>Seconds before he can attack or guard again. Null = no answer, so we guess.</summary>
        public static Func<int, float?> Open = _ => null;
        /// <summary>His breath now, how far it can still come back in this battle, and how exhausted he is, all 0 to 1. Null = a fresh man.</summary>
        public static Func<int, (float Breath, float Cap, float Tired)?> Stamina = _ => null;
        /// <summary>Asks for a sprint of <see cref="Rules.Tuning.SprintSeconds"/>, and ends it. Not true = he can't now, so he runs. Main thread.</summary>
        public static Func<int, bool?> Sprint = _ => null, StopSprint = _ => null;
        /// <summary>The quick step he would take with a blow right now: its length, and where it ends from middle to middle. Null = none. Main thread.</summary>
        public static Func<int, (float StepM, float EndsAtM)?> Step = _ => null;

        /// <summary>He lies on the ground, by Damage's word, and for how many more seconds when it tells. Null = nobody tells, so we look ourselves.</summary>
        public static Func<int, Rules.Lying?> Down = _ => null;

        /// <summary>Tells what a man has in mind with his guard, for so many seconds. Null = nobody listens, false = not now. Main thread.</summary>
        public static Func<int, Rules.Guarding, float, bool?> Guard = (_, __, ___) => null;

        /// <summary>
        /// The same, and whom he fights: agent, enemy, what, whether he turns to him, seconds. In place of <see cref="Guard"/>. Null = this Combat
        /// doesn't know it, false = not now. Main thread, and so is ending it at once.
        /// </summary>
        public static Func<int, int, Rules.Guarding, bool, float, bool?> Focus = (_, __, ___, ____, _____) => null;
        /// <summary>Who has the initiative: the other man, and seconds as in <see cref="Rules.Surroundings.Lead"/>. Null until Combat tells it.</summary>
        public static Func<int, (int Other, float Seconds)?> Lead = _ => null;
        public static Action<int> ClearFocus = _ => { };
        /// <summary>Combat has short timed blocks instead of a standing guard: both came with 0.16.0, so whoever knows the one has the other.</summary>
        public static Func<bool> Timed = () => false;

        /// <summary>How worn a man's guard is, 0 to 1 (it breaks), and how many blows he can strike before he gets clearly slower. Null = no answer.</summary>
        public static Func<int, float?> GuardWear = _ => null;
        public static Func<int, int?> GoodBlows = _ => null;
        /// <summary>What a full blow of the first man would add to the held guard of the second. Null = no answer.</summary>
        public static Func<int, int, float?> BlowWear = (_, __) => null;
        /// <summary>Listens for <see cref="Ended"/> as soon as Combat is there; to be called now and then. True = listening.</summary>
        public static Func<bool> Listen = () => false;
        /// <summary>Attacker, victim or -1, and how his blow ended. Main thread, a tick late.</summary>
        public static Action<int, int, Ending> Ended;
    }
}
