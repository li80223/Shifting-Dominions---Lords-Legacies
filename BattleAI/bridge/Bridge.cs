using System;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;

namespace OverhaulBattleAI
{
    /// <summary>The only code that touches the contracts library. The main library starts it by name.</summary>
    public static class Bridge
    {
        /// <summary>Services are looked up each time: Combat may load after us, or not at all.</summary>
        public static void Connect()
        {
            Combat.Open = Known(Open);
            Combat.Stamina = Known(Stamina);
            Combat.Step = Known(Step);
            Func<int, Rules.Lying?> fallen = Known(Fallen.Of), down = Known(Down);
            Combat.Down = agent => fallen(agent) ?? down(agent);
            Combat.Sprint = Known(Sprint);
            Combat.StopSprint = Known(StopSprint);
            Combat.GuardWear = Known(Bursts.GuardWear);
            Combat.GoodBlows = Known(Bursts.GoodBlows);
            Func<int, float?> blow = Known(Bursts.BlowWear);
            Combat.BlowWear = (attacker, victim) => { Bursts.Victim = victim; return blow(attacker); };
            Func<int, bool?> guard = Known(Intents.Set);
            Combat.Guard = (agent, what, seconds) => { Intents.What = what; Intents.Seconds = seconds; return guard(agent); };
            Func<int, bool?> focus = Known(Focus.Set), clear = Known(Focus.Clear), there = Known(Focus.There);
            Combat.Focus = (agent, enemy, what, face, seconds) => { Focus.Enemy = enemy; Focus.What = what; Focus.Face = face; Focus.Seconds = seconds; return focus(agent); };
            Combat.ClearFocus = agent => clear(agent);
            Combat.Timed = () => there(0) == true;
            Combat.Lead = Known(Leads.Of);
            Func<int, bool?> listen = Known(Bursts.Listen);
            Combat.Listen = () => listen(0) == true;
        }

        // Each service in a method of its own: the runtime looks up the types a method uses when it is first called, not sooner.

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float? Open(int agent) => Services.TryGet(out IReadiness men) && men.TryGet(agent, out Readiness state) ? state.OpenSeconds : (float?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (float, float, float)? Stamina(int agent) =>
            Services.TryGet(out IExhaustion men) && men.TryGet(agent, out Exhaustion state) ? (state.Breath, state.Cap, state.Tired) : ((float, float, float)?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (float, float)? Step(int agent) => Services.TryGet(out IStepIn men) && men.TryGet(agent, out float step, out float ends) ? (step, ends) : ((float, float)?)null;

        /// <summary>Damage's, not Combat's. Also a man who is awake but can't get up. Used while nobody tells more (<see cref="Fallen"/>).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Rules.Lying? Down(int agent) => Services.TryGet(out IInjuries men) ? Rules.Lying.Only((men.Of(agent) & Injury.KnockedDown) != 0) : (Rules.Lying?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool? Sprint(int agent) => Services.TryGet(out ISprint men) ? men.TryStart(agent, Rules.Tuning.SprintSeconds) : (bool?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool? StopSprint(int agent)
        {
            if (!Services.TryGet(out ISprint men)) return null;
            men.Stop(agent);
            return true;
        }

        /// <summary>An older contracts library doesn't have every service. That counts as no answer, from then on.</summary>
        private static Func<int, T?> Known<T>(Func<int, T?> ask) where T : struct
        {
            bool missing = false;
            return agent =>
            {
                if (missing) return null;
                try { return ask(agent); }
                catch (Exception e) when (e is TypeLoadException || e is MissingMemberException) { missing = true; return null; }
            };
        }
    }

    /// <summary>
    /// Since contracts 0.3.3, and in a class of its own: an older library doesn't have these types, and whatever the compiler makes for the
    /// event must not keep <see cref="Bridge"/> from loading.
    /// </summary>
    internal static class Bursts
    {
        // Main thread only, like all who ask.
        public static int Victim;
        private static object _heard;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float? GuardWear(int agent) => Services.TryGet(out IBursts men) && men.TryGetGuardWear(agent, out float wear) ? wear : (float?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float? BlowWear(int attacker) => Services.TryGet(out IBursts men) && men.TryGetBlowWear(attacker, Victim, out float wear) ? wear : (float?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int? GoodBlows(int agent) => Services.TryGet(out IBursts men) && men.TryGetGoodBlows(agent, out int blows) ? blows : (int?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool? Listen(int _)
        {
            if (!Services.TryGet(out IBursts men)) return null;
            if (ReferenceEquals(_heard, men)) return true;
            if (_heard is IBursts before) before.BlowEnded -= Tell;
            men.BlowEnded += Tell;
            _heard = men;
            return true;
        }

        private static void Tell(int attacker, int victim, BlowEnd how)
        {
            Ending ending;
            switch (how)
            {
                case BlowEnd.Missed: ending = Ending.Missed; break;
                case BlowEnd.Hit: ending = Ending.Hit; break;
                case BlowEnd.Blocked: ending = Ending.Blocked; break;
                case BlowEnd.Parried: ending = Ending.Parried; break;
                case BlowEnd.GuardBroken: ending = Ending.GuardBroken; break;
                default: return;
            }
            Combat.Ended?.Invoke(attacker, victim, ending);
        }
    }

    /// <summary>Since contracts 0.3.10, and Damage's; in a class of its own for the same reason. A reason we don't know counts like a knock-down.</summary>
    internal static class Fallen
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Rules.Lying? Of(int agent)
        {
            if (!Services.TryGet(out IFallen men)) return null;
            Overhaul.Contracts.Fallen now = men.Of(agent);
            return Rules.Lying.Told(now.IsDown, now.SecondsLeft, now.Rising, now.Reason == FallReason.Helpless);
        }
    }

    /// <summary>Since contracts 0.3.12; in a class of its own for the same reason. No answer at all while Combat doesn't publish it; then we go by parries.</summary>
    internal static class Leads
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static (int, float)? Of(int agent)
        {
            if (!Services.TryGet(out IInitiative men)) return null;
            return men.TryGet(agent, out Initiative now) ? (now.Opponent, now.Has ? now.Seconds : -now.Seconds) : (-1, 0f);
        }
    }

    /// <summary>Since contracts 0.3.4; in a class of its own for the same reason.</summary>
    internal static class Intents
    {
        // Main thread only.
        public static Rules.Guarding What;
        public static float Seconds;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool? Set(int agent)
        {
            if (!Services.TryGet(out IGuardIntent men)) return null;
            return men.Set(agent, Of(What), Seconds);
        }

        public static GuardIntent Of(Rules.Guarding what) => what == Rules.Guarding.Attack ? GuardIntent.Attack : what == Rules.Guarding.Threaten ? GuardIntent.Threaten
            : what == Rules.Guarding.DefendFirst ? GuardIntent.DefendFirst : GuardIntent.None;
    }

    /// <summary>Since contracts 0.3.7; in a class of its own for the same reason.</summary>
    internal static class Focus
    {
        // Main thread only.
        public static int Enemy;
        public static Rules.Guarding What;
        public static bool Face;
        public static float Seconds;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool? There(int _) => Services.TryGet(out IFocus _);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool? Set(int agent) => Services.TryGet(out IFocus men) ? men.Set(agent, Enemy, Intents.Of(What), Face, Seconds) : (bool?)null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool? Clear(int agent)
        {
            if (!Services.TryGet(out IFocus men)) return null;
            men.Clear(agent);
            return true;
        }
    }
}
