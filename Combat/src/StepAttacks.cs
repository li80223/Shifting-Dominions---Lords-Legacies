using System;
using System.Collections.Concurrent;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// The step a man takes with his blow (rules in Rules/StepIn.cs), and blows that Battle AI asks for from that far. Nothing shows yet that
    /// the engine takes an attack we put into a soldier's input, so the log counts what was asked and what came of it.
    /// </summary>
    public static class StepAttacks
    {
        /// <summary>A blow somebody asked for. The engine's threads read it, the main thread decides.</summary>
        private sealed class Asked
        {
            public Agent Target;
            public Flags Attack;
            public float GiveUp;
            /// <summary>Until then he pulls back; NaN: we haven't seen him begin.</summary>
            public volatile float LetGo = float.NaN;
        }

        private static readonly ConcurrentDictionary<int, Asked> Asks = new ConcurrentDictionary<int, Asked>();
        private static readonly StepCount Came = new StepCount();
        private static int _steps, _asked, _begun, _went, _unreached;
        private static float _metres;

        // ---- Safe on any thread ----

        /// <summary>Puts the blow into a soldier's input. All else he wants stays, but a guard would take the blow back.</summary>
        public static Flags Input(int agent, Flags flags, float now)
        {
            if (!Asks.TryGetValue(agent, out Asked ask)) return flags;
            flags &= ~(Flags.AttackMask | Flags.DefendMask | Flags.DefendBlock);
            float letGo = ask.LetGo;
            return float.IsNaN(letGo) || now < letGo ? flags | ask.Attack : flags;
        }

        // ---- Main thread ----

        private static bool Fits(Agent man) => Features.Steps && man != null && man.IsActive() && man.IsHuman && QuickStep.OnFeet(man) && Fighter.HasMeleeInHand(man)
            && (!man.IsMainAgent || PlayerControls.On && Choices.PlayerStepsIn);

        private static Weapon WeaponOf(Agent man) => Fighter.Describe(man.WieldedWeapon, Fighter.WeaponOf(man));
        private static float LengthOf(Agent man) => WeaponOf(man).LengthM;
        private static float EndsAt(in Weapon weapon) => StepIn.EndsAt(weapon.LengthM, weapon.Head);

        public static bool TryGet(int agent, out float step, out float endsAt)
        {
            step = endsAt = 0f;
            Agent man = Mission.Current?.FindAgentWithIndex(agent);
            if (!Fits(man)) return false;
            step = StepIn.Most(Men.TiredOf(man));
            endsAt = EndsAt(WeaponOf(man));
            return step > 0f;
        }

        /// <summary>He has just let go of a blow.</summary>
        public static void Released(Agent man) { if (Asks.TryRemove(man.Index, out _)) _went++; }

        /// <summary>A blow is over.</summary>
        public static void Ended(bool step, bool touched) => Came.Add(step, touched);

        /// <summary>He is about to let go of a blow: the step comes first.</summary>
        /// <returns>The metres he steps with it.</returns>
        public static float Begin(Agent man, float now, out Agent enemy)
        {
            bool asked = Asks.TryGetValue(man.Index, out Asked ask);
            enemy = null;
            if (!Fits(man) || Lunge.Carries(man.Index) || man.IsMainAgent && QuickStep.Active || Grappling.Binds(man.Index)) return 0f;
            enemy = asked ? ask.Target : man.IsMainAgent ? PlayerControls.LockedOn ?? Ahead(man) : man.GetTargetAgent();
            if (enemy == null || !enemy.IsActive() || !enemy.IsHuman || enemy.MountAgent != null || !enemy.IsEnemyOf(man)) return 0f;
            Vec2 to = enemy.Position.AsVec2 - man.Position.AsVec2;
            float gap = to.Normalize(), tired = Men.TiredOf(man);
            // The player's key counts too: at a combat walk he has hardly begun to move.
            bool comes = asked || Vec2.DotProduct(man.Velocity.AsVec2, to) >= Tuning.StepInFrom || man.IsMainAgent && Fighter.MoveInput(man).y > 0.3f;
            Weapon weapon = WeaponOf(man);
            // Nobody has to be on his way to a man who lies there.
            bool down = Hooks.IsDown(enemy.Index);
            comes |= down && !man.IsMainAgent;
            float ends = down ? StepIn.EndsAtDown(weapon.LengthM) : EndsAt(weapon), length = StepIn.Length(gap, weapon.LengthM, tired, Vec2.DotProduct(man.LookDirection.AsVec2.Normalized(), to), comes, weapon.Head, down);
            if (!(length > 0f)) { if (comes && gap > ends) _unreached++; return 0f; }
            Lunge.Start(man, enemy, length, ends, Tuning.StepInTime, now, "step with a blow");
            float cost = Tuning.StepInCost * length;
            if (man.IsMainAgent) Exertion.Spend(cost, now); else Men.Spend(man, cost, now);
            _steps++;
            _metres += length;
            return length;
        }

        /// <summary>Without a lock: the nearest enemy in front of him.</summary>
        internal static Agent Ahead(Agent man)
        {
            Agent best = null;
            float nearest = Tuning.StepInLooks;
            Vec2 here = man.Position.AsVec2, look = man.LookDirection.AsVec2.Normalized();
            Mission mission = Mission.Current;
            var search = AgentProximityMap.BeginSearch(mission, here, Tuning.StepInLooks);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent other = search.LastFoundAgent;
                if (ReferenceEquals(other, man) || !other.IsActive() || !other.IsHuman || !other.IsEnemyOf(man)) continue;
                Vec2 to = other.Position.AsVec2 - here;
                float gap = to.Normalize();
                if (gap >= nearest || Vec2.DotProduct(look, to) < Tuning.GrabFacing) continue;
                nearest = gap;
                best = other;
            }
            return best;
        }

        /// <summary>Battle AI wants this soldier to strike now, from where only the step brings him into reach.</summary>
        public static bool TryStart(int agent, int enemy)
        {
            Mission mission = Mission.Current;
            return mission != null && Choices.SoldiersStepAttack && Start(mission, agent, enemy);
        }

        /// <summary>The same for our own rules.</summary>
        public static bool Start(Mission mission, int agent, int enemy)
        {
            Agent man = mission.FindAgentWithIndex(agent), target = mission.FindAgentWithIndex(enemy);
            if (!Fits(man) || man.IsMainAgent || target == null || !target.IsActive() || !target.IsHuman || target.MountAgent != null || !target.IsEnemyOf(man)) return false;
            float now = mission.CurrentTime;
            if (Asks.ContainsKey(agent) || Fighter.SwingOf(man) != Swing.None || man.IsInBeingStruckAction || Committing.Frozen(man, out _) || Men.IsOpen(agent, now) || Committing.Rests(agent, now)
                || Grappling.Binds(agent) || Lunge.Carries(agent) || Hooks.FitnessOf(agent) <= 0f) return false;
            Vec2 to = target.Position.AsVec2 - man.Position.AsVec2;
            float gap = to.Normalize();
            if (gap - StepIn.Most(Men.TiredOf(man)) > StepIn.Reach(LengthOf(man)) || Vec2.DotProduct(man.LookDirection.AsVec2.Normalized(), to) < Tuning.GrabFacing) return false;
            Asks[agent] = new Asked { Target = target, Attack = Side(man), GiveUp = now + Tuning.StepAskWait };
            _asked++;
            return true;
        }

        /// <summary>Left, right or from above, whichever his weapon can swing; else a stab.</summary>
        private static Flags Side(Agent man)
        {
            if (Fighter.IsStab(man, Agent.UsageDirection.AttackLeft)) return Flags.AttackDown;
            int side = TaleWorlds.Core.MBRandom.RandomInt(3);
            return side == 0 ? Flags.AttackLeft : side == 1 ? Flags.AttackRight : Flags.AttackUp;
        }

        public static void Tick(Mission mission)
        {
            float now = mission.CurrentTime;
            foreach (var one in Asks)
            {
                try { Go(mission, one.Key, one.Value, now); }
                catch (Exception e) { Features.Skip("blows asked for", one.Key, e); Asks.TryRemove(one.Key, out _); }
            }
        }

        private static void Go(Mission mission, int agent, Asked ask, float now)
        {
                Agent man = mission.FindAgentWithIndex(agent);
                if (!Fits(man) || !Features.Commit || man.IsInBeingStruckAction || !ask.Target.IsActive() || Grappling.Binds(agent) || now >= ask.GiveUp) { Asks.TryRemove(agent, out _); return; }
                if (!float.IsNaN(ask.LetGo) || Fighter.SwingOf(man) != Swing.Ready) return;
                float windUp = Committing.WindUpOf(man, (ask.Attack & Flags.AttackDown) != 0);
                ask.LetGo = now + windUp;
                ask.GiveUp = now + windUp + StepIn.Takes + Tuning.StepAskWait;
                _begun++;
        }

        public static void Forget(int agent) => Asks.TryRemove(agent, out _);

        public static void Reset()
        {
            if (_steps + _unreached + _asked > 0)
                TestLog.Write("steps with a blow: " + _steps + ", " + (_steps > 0 ? (_metres / _steps).ToString("0.00") : "-") + " m on average; blows let go on the way in without one: " + _unreached
                    + "; blows asked for: " + _asked + ", begun: " + _begun + ", let go: " + _went);
            if (Came.Any) TestLog.Write("blows let go on foot: " + Came);
            Came.Clear();
            Asks.Clear();
            _steps = _asked = _begun = _went = _unreached = 0;
            _metres = 0f;
        }
    }
}
