// Runtime loop, player input handling, AI cooperative dragging, and breath/control management for seizing riders on foot (IRiderDrag).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Events = TaleWorlds.MountAndBlade.Agent.EventControlFlag;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// Tracks active foot-vs-rider drags for both the player and AI soldiers, feeds Damage's IRiderDrag every tick,
    /// drains breath, and keeps both hands occupied while holding on. Pure rules live in Rules/RiderDrag.cs.
    /// Hold() is safe on any thread; everything else runs on the main thread.
    /// </summary>
    public static class RiderSeizing
    {
        private const Flags Defends = Flags.DefendMask | Flags.DefendBlock;
        private const float SeesWithin = RiderDragTuning.StartReachM + 1.5f;

        private static readonly Dictionary<int, RiderDragSession> Sessions = new Dictionary<int, RiderDragSession>();
        /// <summary>Agents currently pulling a rider. Read from engine AI input threads by Hold().</summary>
        private static readonly ConcurrentDictionary<int, byte> Pulling = new ConcurrentDictionary<int, byte>();
        private static readonly List<Agent> Near = new List<Agent>();
        private static readonly List<Agent> NearCandidates = new List<Agent>();
        private static readonly List<DragTarget> Targets = new List<DragTarget>();
        private static readonly List<float> Beside = new List<float>();
        private static readonly List<int> ActiveIds = new List<int>();
        private static Turns _turns;
        private static DragEnd _refused;
        private static float _refusedAt = float.NegativeInfinity;

        // ---- Safe on any thread ----

        /// <summary>True while this agent is actively holding onto and dragging a mounted enemy.</summary>
        public static bool IsPulling(int agent) => Pulling.ContainsKey(agent);

        /// <summary>Suppresses weapon attacks, blocks, kicks, and jumps for an AI soldier while dragging a rider.</summary>
        public static bool Hold(int agent, ref Events events, ref Flags flags, ref Vec2 move)
        {
            if (!Pulling.ContainsKey(agent)) return false;
            events &= ~(Events.Kick | Events.Jump);
            flags &= ~(Flags.AttackMask | Defends);
            return true;
        }

        // ---- Main thread ----

        /// <summary>Index of the rider this agent is currently pulling, or -1 if none.</summary>
        public static int TargetOf(int agent) => Sessions.TryGetValue(agent, out RiderDragSession s) && s.Active ? s.Rider : -1;

        /// <summary>Number of footmen currently dragging the given rider.</summary>
        public static int CountDraggers(int rider)
        {
            int count = 0;
            foreach (RiderDragSession s in Sessions.Values) if (s.Active && s.Rider == rider) count++;
            return count;
        }

        /// <summary>
        /// Handles the player's hold-grapple key for rider seizing before the game's controller runs.
        /// Returns true when the player is actively pulling OR when a rider-specific refusal consumed this press
        /// (so foot-vs-foot Grappling does not also emit a contradictory "both of you must be on foot" message).
        /// </summary>
        public static bool Player(Mission mission, Agent player, Agent locked, bool keyDown, bool keyPressed, float now)
        {
            if (mission == null || player == null || !player.IsActive()) return false;
            if (!Features.SeizeRider || Hooks.DragRider == null || player.MountAgent != null)
            {
                Release(player.Index, now);
                return false;
            }
            if (Sessions.TryGetValue(player.Index, out RiderDragSession current) && current.Active)
            {
                if (!keyDown)
                {
                    current.Release(now);
                    Pulling.TryRemove(player.Index, out _);
                    TestLog.Write("rider drag: player let go");
                    return false;
                }
                return true;
            }
            if (!keyPressed || Grappling.Binds(player.Index)) return false;

            try
            {
                return TryBeginPlayer(mission, player, locked, now);
            }
            catch (Exception e)
            {
                TurnOff(e, now);
                return false;
            }
        }

        /// <summary>After the game's controller: keeps both hands occupied while dragging a rider.</summary>
        public static void HoldPlayer(Agent player)
        {
            if (player == null || !IsPulling(player.Index)) return;
            player.MovementFlags &= ~(Flags.AttackMask | Defends);
            player.EventControlFlags &= ~(Events.Kick | Events.Jump);
        }

        /// <summary>Polls nearby AI foot soldiers for cooperative dragging and advances every active drag by one tick.</summary>
        public static void Tick(Mission mission, float dt)
        {
            if (mission == null) return;
            float now = mission.CurrentTime;
            if (!Features.SeizeRider || Hooks.DragRider == null)
            {
                ReleaseAll("switched off", now);
                return;
            }
            try
            {
                ConsiderSoldiers(mission, dt, now);

                ActiveIds.Clear();
                foreach (var entry in Sessions) if (entry.Value.Active) ActiveIds.Add(entry.Key);
                for (int i = 0; i < ActiveIds.Count; i++)
                {
                    int attackerId = ActiveIds[i];
                    if (!Sessions.TryGetValue(attackerId, out RiderDragSession session) || !session.Active) continue;
                    Agent attacker = mission.FindAgentWithIndex(attackerId);
                    Agent rider = mission.FindAgentWithIndex(session.Rider);
                    if (attacker == null || rider == null || !attacker.IsActive() || !rider.IsActive()
                        || attacker.MountAgent != null || rider.MountAgent == null || !attacker.IsEnemyOf(rider)
                        || (attacker.IsAIControlled && (attacker.IsRunningAway || attacker.IsRetreating())))
                    {
                        EndSession(attackerId, session, DragEnd.NotPossible, now);
                        continue;
                    }

                    float gap = attacker.Position.Distance(rider.Position);
                    float breathLeft = BreathOf(attacker);
                    float strength = RiderDrag.Strength(breathLeft / Tuning.BreathFull, SkillStrengthOf(attacker));
                    DragAnswer? answer = Hooks.DragRider(attackerId, rider.Index, dt, strength);
                    if (!answer.HasValue)
                    {
                        EndSession(attackerId, session, DragEnd.NotPossible, now);
                        continue;
                    }

                    DragStepResult step = session.Step(dt, gap, breathLeft, answer.Value.Outcome, answer.Value.Progress, now);
                    if (step.BreathCost > 0f) SpendBreath(attacker, step.BreathCost, now);
                    if (!step.Active)
                    {
                        Pulling.TryRemove(attackerId, out _);
                        TestLog.Write("rider drag ended (" + Name(attacker) + " -> " + Name(rider) + "): " + step.Ended
                            + ", progress " + (step.Progress * 100f).ToString("0") + "%");
                        if (attacker.IsMainAgent && step.Ended == DragEnd.Unhorsed) TestLog.Show("Unhorsed!");
                    }
                }
            }
            catch (Exception e) { TurnOff(e, now); }
        }

        /// <summary>Ends an active drag cleanly when the attacker lets go or controls turn off.</summary>
        public static void Release(int agent, float now)
        {
            if (Sessions.TryGetValue(agent, out RiderDragSession s) && s.Active) s.Release(now);
            Pulling.TryRemove(agent, out _);
        }

        /// <summary>A real hit breaks the attacker's grip on a rider.</summary>
        public static void Hit(Agent victim)
        {
            if (victim == null || !Sessions.TryGetValue(victim.Index, out RiderDragSession s) || !s.Active) return;
            float now = Mission.Current?.CurrentTime ?? 0f;
            EndSession(victim.Index, s, DragEnd.Struck, now);
            TestLog.Write("rider drag broken by hit: " + Name(victim));
        }

        /// <summary>An agent died or left the field: drop their session and free anyone pulling them.</summary>
        public static void Forget(Agent agent)
        {
            if (agent == null) return;
            float now = Mission.Current?.CurrentTime ?? 0f;
            Sessions.Remove(agent.Index);
            Pulling.TryRemove(agent.Index, out _);
            foreach (var entry in Sessions)
            {
                if (!entry.Value.Active || entry.Value.Rider != agent.Index) continue;
                EndSession(entry.Key, entry.Value, DragEnd.NotPossible, now);
            }
        }

        /// <summary>Clears all drag sessions between battles.</summary>
        public static void Reset()
        {
            Sessions.Clear();
            Pulling.Clear();
            Near.Clear();
            NearCandidates.Clear();
            Targets.Clear();
            Beside.Clear();
            ActiveIds.Clear();
            _turns = default;
            _refused = DragEnd.None;
            _refusedAt = float.NegativeInfinity;
        }

        /// <summary>HUD status line for the player while dragging or briefly afterwards.</summary>
        public static string LineFor(int agent, float now) =>
            Sessions.TryGetValue(agent, out RiderDragSession s) ? s.StatusLine(now) : "";

        // ---- AI soldier cooperative dragging ----

        private static void ConsiderSoldiers(Mission mission, float dt, float now)
        {
            var agents = mission.Agents;
            int count = agents.Count;
            for (int due = _turns.Due(count, dt, RiderDragTuning.SoldierLookEvery); due > 0; due--)
            {
                Agent soldier = agents[_turns.Next(count)];
                if (soldier == null || !soldier.IsHuman || !soldier.IsActive() || !soldier.IsAIControlled
                    || soldier.MountAgent != null || soldier.IsRunningAway || soldier.IsRetreating()
                    || Pulling.ContainsKey(soldier.Index) || Grappling.Binds(soldier.Index)
                    || Features.LeavesOut("pulling riders", soldier.Index))
                    continue;
                try { TryBeginSoldier(mission, soldier, now); }
                catch (Exception e) { Features.Skip("pulling riders", soldier.Index, e); }
            }
        }

        private static void TryBeginSoldier(Mission mission, Agent soldier, float now)
        {
            float breath = BreathOf(soldier);
            float breathShare = breath / Tuning.BreathFull;
            if (breathShare < RiderDragTuning.SoldierMinBreathShare || Busy(soldier, now)) return;

            if (Sessions.TryGetValue(soldier.Index, out RiderDragSession session) && session.OnCooldown(now)) return;

            FindNearRiders(mission, soldier, null, RiderDragTuning.StartReachM);
            if (Near.Count == 0) return;

            Targets.Clear();
            NearCandidates.Clear();
            for (int i = 0; i < Near.Count; i++)
            {
                Agent r = Near[i];
                int draggers = CountDraggers(r.Index);
                bool allyPulling = draggers > 0 && HasAllyDragger(mission, soldier, r.Index);
                bool weaponIneffective = !allyPulling && IsWeaponIneffective(soldier, r);
                if (!allyPulling && !weaponIneffective) continue;
                NearCandidates.Add(r);
                Targets.Add(new DragTarget
                {
                    Agent = r.Index,
                    Gap = soldier.Position.Distance(r.Position),
                    Facing = FacingOf(soldier, r),
                    HorseSpeed = r.MountAgent.MovementVelocity.Length,
                    CurrentDraggers = draggers
                });
            }
            if (Targets.Count == 0) return;

            Agent preferred = soldier.GetTargetAgent();
            int pick = RiderDrag.PickForSoldier(Targets, preferred?.Index ?? -1, weaponIneffective: true);
            if (pick < 0) return;

            Agent target = NearCandidates[pick];
            DragTarget info = Targets[pick];
            bool helping = info.CurrentDraggers > 0 && HasAllyDragger(mission, soldier, target.Index);
            bool ineffective = !helping || IsWeaponIneffective(soldier, target);

            DragOutcome askOutcome = DragOutcome.HoldsOn;
            if (Hooks.AskRiderDrag != null)
            {
                float strength;
                if (helping) strength = RiderDrag.Strength(breathShare, SkillStrengthOf(soldier));
                else
                {
                    // The first man asks for all who can join him, so that a rider too heavy for one is still seized by several.
                    FindBeside(mission, soldier, target, now);
                    strength = RiderDrag.TeamStrength(RiderDrag.PlannedStrength(breathShare, SkillStrengthOf(soldier)), Beside);
                }
                DragAnswer? ask = Hooks.AskRiderDrag(soldier.Index, target.Index, strength);
                if (!ask.HasValue) return;
                askOutcome = ask.Value.Outcome;
            }
            if (!RiderDrag.SoldierShouldPull(askOutcome, breathShare, info.CurrentDraggers, helping, ineffective)) return;

            session ??= SessionOf(soldier.Index);
            if (!session.TryStart(target.Index, info.Gap, info.Facing, info.HorseSpeed, breath, info.CurrentDraggers, false, now, out _)) return;
            Pulling[soldier.Index] = 1;
            TestLog.Write("soldier rider drag started: " + Name(soldier) + " -> " + Name(target)
                + (helping ? " (helping ally)" : " (armour too heavy)") + ", gap " + info.Gap.ToString("0.00") + " m");
        }

        /// <summary>
        /// Fills Beside with the strength of the AI soldiers who would pile on once this one takes hold: already in reach of the rider, facing him,
        /// with breath and both hands to spare. Nobody walks up to a rider for this, so men further away don't count.
        /// </summary>
        private static void FindBeside(Mission mission, Agent soldier, Agent rider, float now)
        {
            Beside.Clear();
            var search = AgentProximityMap.BeginSearch(mission, rider.Position.AsVec2, RiderDragTuning.StartReachM);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent man = search.LastFoundAgent;
                if (man.Index == soldier.Index || !man.IsHuman || !man.IsActive() || !man.IsAIControlled || man.MountAgent != null
                    || !man.IsFriendOf(soldier) || man.IsRunningAway || man.IsRetreating()
                    || Pulling.ContainsKey(man.Index) || Grappling.Binds(man.Index) || Features.LeavesOut("pulling riders", man.Index)
                    || (Sessions.TryGetValue(man.Index, out RiderDragSession his) && his.OnCooldown(now))
                    || man.Position.Distance(rider.Position) > RiderDragTuning.StartReachM || FacingOf(man, rider) < RiderDragTuning.FacingMin)
                    continue;
                float breathShare = BreathOf(man) / Tuning.BreathFull;
                if (breathShare >= RiderDragTuning.SoldierMinBreathShare) Beside.Add(RiderDrag.PlannedStrength(breathShare, SkillStrengthOf(man)));
            }
        }

        private static bool HasAllyDragger(Mission mission, Agent soldier, int riderId)
        {
            foreach (var entry in Sessions)
            {
                if (!entry.Value.Active || entry.Value.Rider != riderId || entry.Key == soldier.Index) continue;
                Agent other = mission.FindAgentWithIndex(entry.Key);
                if (other != null && other.IsActive() && other.IsFriendOf(soldier)) return true;
            }
            return false;
        }

        private static bool IsWeaponIneffective(Agent soldier, Agent rider)
        {
            if (Hooks.HitsNeeded?.Invoke(soldier.Index, rider.Index) is float hits)
                return float.IsInfinity(hits) || hits >= RiderDragTuning.SoldierHitsIneffective;
            return rider.GetBaseArmorEffectivenessForBodyPart(BoneBodyPartType.Chest) >= RiderDragTuning.SoldierWeaponHardArmour;
        }

        // ---- Player initiation ----

        private static bool TryBeginPlayer(Mission mission, Agent player, Agent locked, float now)
        {
            FindNearRiders(mission, player, locked, SeesWithin);
            if (Near.Count == 0) return false;

            Targets.Clear();
            for (int i = 0; i < Near.Count; i++)
            {
                Agent r = Near[i];
                Targets.Add(new DragTarget
                {
                    Agent = r.Index,
                    Gap = player.Position.Distance(r.Position),
                    Facing = FacingOf(player, r),
                    HorseSpeed = r.MountAgent.MovementVelocity.Length,
                    CurrentDraggers = CountDraggers(r.Index)
                });
            }

            int pick = RiderDrag.Pick(Targets, locked?.Index ?? -1);
            if (pick < 0)
            {
                if (locked != null && locked.IsActive() && locked.MountAgent != null && locked.IsEnemyOf(player))
                {
                    DragEnd why = RiderDrag.CanStart(
                        player.Position.Distance(locked.Position),
                        FacingOf(player, locked),
                        locked.MountAgent.MovementVelocity.Length,
                        BreathOf(player),
                        CountDraggers(locked.Index),
                        Busy(player, now),
                        SessionOf(player.Index).OnCooldown(now));
                    Refuse(why, now);
                    return true;
                }
                return false;
            }

            Agent target = Near[pick];
            DragTarget info = Targets[pick];
            float breath = BreathOf(player);
            bool busy = Busy(player, now);
            RiderDragSession session = SessionOf(player.Index);
            float strength = RiderDrag.Strength(breath / Tuning.BreathFull, SkillStrengthOf(player));

            if (Hooks.AskRiderDrag != null)
            {
                DragAnswer? ask = Hooks.AskRiderDrag(player.Index, target.Index, strength);
                if (!ask.HasValue || ask.Value.Outcome == DragOutcome.NotPossible)
                {
                    Refuse(DragEnd.NotPossible, now);
                    return true;
                }
                if (ask.Value.Outcome == DragOutcome.TooFast)
                {
                    Refuse(DragEnd.TooFast, now);
                    return true;
                }
            }

            if (!session.TryStart(target.Index, info.Gap, info.Facing, info.HorseSpeed, breath, info.CurrentDraggers, busy, now, out DragEnd reason))
            {
                Refuse(reason, now);
                return true;
            }

            Pulling[player.Index] = 1;
            TestLog.Write("rider drag started: " + Name(player) + " -> " + Name(target) + ", gap " + info.Gap.ToString("0.00")
                + " m, horse " + info.HorseSpeed.ToString("0.0") + " m/s");
            return true;
        }

        private static void FindNearRiders(Mission mission, Agent around, Agent locked, float within)
        {
            Near.Clear();
            var search = AgentProximityMap.BeginSearch(mission, around.Position.AsVec2, within);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent found = search.LastFoundAgent;
                if (found.IsHuman && found.IsActive() && found.MountAgent != null && found.IsEnemyOf(around)) Near.Add(found);
            }
            if (locked != null && locked.IsHuman && locked.IsActive() && locked.MountAgent != null && locked.IsEnemyOf(around) && !Near.Contains(locked))
                Near.Add(locked);
        }

        private static RiderDragSession SessionOf(int agent)
        {
            if (!Sessions.TryGetValue(agent, out RiderDragSession s)) Sessions[agent] = s = new RiderDragSession();
            return s;
        }

        private static void EndSession(int attackerId, RiderDragSession session, DragEnd reason, float now)
        {
            session.Interrupt(reason, now);
            Pulling.TryRemove(attackerId, out _);
        }

        private static void Refuse(DragEnd reason, float now)
        {
            if (reason == DragEnd.None) return;
            bool again = reason == _refused && now >= _refusedAt && now - _refusedAt < 2f;
            _refused = reason;
            _refusedAt = now;
            if (again) return;
            string msg = reason == DragEnd.TooFast ? "horse is too fast to seize"
                : reason == DragEnd.TooFar ? "rider is out of reach to seize"
                : reason == DragEnd.Winded ? "too winded to seize rider"
                : "can't seize rider right now";
            TestLog.Show(msg);
        }

        private static void ReleaseAll(string why, float now)
        {
            bool any = false;
            foreach (RiderDragSession s in Sessions.Values)
            {
                if (!s.Active) continue;
                s.Release(now);
                any = true;
            }
            Pulling.Clear();
            if (any) TestLog.Write("rider drag: everyone let go, " + why);
        }

        private static void TurnOff(Exception e, float now)
        {
            ReleaseAll("after an error", now);
            Features.TurnOff(ref Features.RiderDrag, "pulling riders", e);
        }

        private static bool Busy(Agent agent, float now) =>
            Fighter.SwingOf(agent) != Swing.None || agent.IsInBeingStruckAction || Committing.BusyUntil(agent.Index, now) > now
            || Men.IsOpen(agent.Index, now) || (agent.IsMainAgent && (QuickStep.Active || Committing.Busy(agent, now)));

        private static float BreathOf(Agent agent) =>
            agent.IsMainAgent ? Exertion.BreathLeft : Men.TryGetStamina(agent.Index, out float share, out _, out _) ? share * Tuning.BreathFull : Tuning.BreathFull;

        private static void SpendBreath(Agent agent, float amount, float now)
        {
            if (agent.IsMainAgent && !Features.Exhaustion) Exertion.Spend(amount, now);
            else Men.Spend(agent, amount, now);
        }

        private static float SkillStrengthOf(Agent agent) => Blocking.Clamp01(Fighter.AthleticsOf(agent) / 300f);

        private static float FacingOf(Agent from, Agent to)
        {
            Vec2 delta = (to.Position - from.Position).AsVec2;
            return delta.Normalize() < 0.001f ? 1f : from.LookDirection.AsVec2.Normalized().DotProduct(delta);
        }

        private static string Name(Agent agent) => agent.IsMainAgent ? "you" : agent.Name + " " + agent.Index;
    }
}
