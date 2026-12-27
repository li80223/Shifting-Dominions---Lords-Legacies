using System;
using System.Collections.Concurrent;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The player's sprint and breath, and the pace Damage's stat model reads. With exhaustion switched off only he has breath, his own;
    /// otherwise it is the one Men keeps for the soldier he is.
    /// Everything runs on the main thread except TryGetPace, Met and GuardFactor.
    /// </summary>
    public static class Exertion
    {
        private static readonly Breath Own = new Breath();
        private static volatile Breath _kept;
        private static readonly ConcurrentDictionary<int, Pace> Paces = new ConcurrentDictionary<int, Pace>();
        private static Pace _current = Pace.Normal;
        private static Agent _who;
        private static float _notBefore = float.NegativeInfinity;
        private static bool _paceTried, _paceWorks, _sayWinded;

        public static bool Sprinting { get; private set; }

        // ---- Safe on any thread ----

        /// <summary>The player's sprint and breath, and for everyone how quickly his weapon guards.</summary>
        public static bool TryGetPace(int agent, out Pace pace)
        {
            bool changed = Paces.TryGetValue(agent, out pace);
            if (!changed) pace = Pace.Normal;
            float guard = GuardMoves.PaceOf(agent);
            if (guard == 1f) return changed;
            pace = new Pace(pace.Move, pace.Swing, pace.Guard * guard);
            return true;
        }

        private static Breath Breath => Features.Exhaustion && _kept is Breath kept ? kept : Own;

        /// <summary>The player's active breath pool while breath/stamina is on, or null while it is turned down.</summary>
        internal static Breath ActiveBreath => Features.Breath ? Breath : null;

        /// <summary>How exhausted the player is, 0 to 1. Always 0 with exhaustion switched off; then he is winded or not.</summary>
        public static float Tired => Features.Exhaustion && _kept is Breath kept ? kept.Tired : 0f;

        public static bool Winded => Features.Breath && Breath.Winded;
        public static float BreathLeft => Breath.Left;
        /// <summary>His stamina for the battle: as far as his breath can come back.</summary>
        public static float Cap => Breath.Cap;
        public static bool AtRest(float now) => Breath.AtRest(now);

        public static float GuardFactor => Winded ? Tuning.WindedGuard : Exhaustion.Guard(Tired);
        public static float GuardSpeedFactor => Winded ? Tuning.WindedGuardSpeed : Exhaustion.GuardSpeed(Tired);

        public static void Met(Defence defence, float strain, float now)
        {
            if (Features.Breath) Breath.Met(defence, strain, now);
        }

        // ---- Main thread ----

        public static void Spend(float amount, float now) { if (Features.Breath) Breath.Spend(amount, now); }

        /// <param name="wants">The key is down and nothing else he does stands in the way.</param>
        public static void Tick(Agent player, bool wants, float now, float dt)
        {
            if (!ReferenceEquals(player, _who))
            {
                // He took over another soldier: the one before goes back to normal, and this one has his own breath.
                Stop(_who);
                Own.Reset();
                _who = player;
                // He may be tired already.
                _current = Paces.TryGetValue(player.Index, out Pace his) ? his : Pace.Normal;
            }
            _kept = Features.Exhaustion ? Men.BreathOf(player) : null;
            if (!Features.Breath) { Stop(player); return; }
            // Whoever is hit on the way in has to fight where he stands.
            if (player.IsInBeingStruckAction) _notBefore = now + Tuning.SprintAfterHit;
            Sprinting = wants && Features.Sprint && now >= _notBefore && !Breath.Winded && (_paceWorks || !_paceTried) && player.MountAgent == null && !player.CrouchMode
                && player.Velocity.AsVec2.Length >= Tuning.SprintFrom && Hooks.FitnessOf(player.Index) > 0f;
            if (Sprinting) Breath.Spend(Tuning.SprintCost * dt, now);
            else Breath.Rest(now, dt, Fighter.AthleticsOf(player), (player.MountAgent != null ? 1f : GuardedPace.Recovers(player.Velocity.AsVec2.Length)) * Fighter.ShieldRest(player));

            float tired = Tired;
            bool winded = Breath.Winded || tired >= 0.5f;
            if (winded != _sayWinded)
            {
                _sayWinded = winded;
                TestLog.Show(winded ? _kept == null ? "out of breath" : "exhausted" : "breath is back");
            }
            Use(player, _kept == null ? Pace.Of(Sprinting, winded) : Pace.For(Sprinting, Breath.Left, Fighter.HasMeleeInHand(player), Men.QuickOf(player)));
        }

        /// <summary>The player is dead, or our controls are off: back to the game's own pace.</summary>
        public static void Stop(Agent player)
        {
            Sprinting = false;
            if (player != null && player.IsActive()) Use(player, Pace.Normal);
            else { if (!Features.Exhaustion) Paces.Clear(); _current = Pace.Normal; }
        }

        /// <summary>A soldier's pace, when it changes.</summary>
        public static void UseFor(Agent soldier, Pace pace)
        {
            bool was = Paces.TryGetValue(soldier.Index, out Pace before);
            if (pace.Same(was ? before : Pace.Normal)) return;
            if (pace.IsNormal) Paces.TryRemove(soldier.Index, out _);
            else Paces[soldier.Index] = pace;
            soldier.UpdateAgentProperties();
        }

        public static void Forget(int agent) => Paces.TryRemove(agent, out _);

        /// <summary>A new battle.</summary>
        public static void Reset()
        {
            Sprinting = _paceTried = _paceWorks = _sayWinded = false;
            _current = Pace.Normal;
            _notBefore = float.NegativeInfinity;
            _who = null;
            Paces.Clear();
            _kept = null;
            Own.Reset();
        }

        private static void Use(Agent player, Pace pace)
        {
            if (pace.Same(_current)) return;
            bool test = !_paceTried && pace.Move > 1f;
            float before = 0f;
            if (test)
            {
                player.UpdateAgentProperties();
                before = player.AgentDrivenProperties.MaxSpeedMultiplier;
            }
            _current = pace;
            if (pace.IsNormal) Paces.TryRemove(player.Index, out _);
            else Paces[player.Index] = pace;
            player.UpdateAgentProperties();
            if (!test) return;

            // Nobody but Damage passes the pace on. Without it there is no sprint, and he must not pay for one.
            _paceTried = true;
            float after = player.AgentDrivenProperties.MaxSpeedMultiplier;
            _paceWorks = after > before * (1f + (pace.Move - 1f) * 0.5f);
            TestLog.Write("sprint: speed multiplier " + before.ToString("0.000") + " -> " + after.ToString("0.000"));
            if (_paceWorks) return;
            Sprinting = false;
            Paces.TryRemove(player.Index, out _);
            _current = Pace.Normal;
            TestLog.Show("no sprint: it needs the Damage and Contracts modules");
        }
    }
}
