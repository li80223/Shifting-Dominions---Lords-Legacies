using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OverhaulBattleAI.Rules;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulBattleAI
{
    /// <summary>
    /// The link between <see cref="Engagement"/> and a field battle. Looks for AI soldiers on foot with an enemy near, lets the nearest to
    /// the player think, and hands the answer to their <see cref="Feet"/>. Everyone else, and every order, is the game's. Main thread.
    /// </summary>
    internal sealed class CarefulSoldiers : MissionLogic
    {
        /// <summary>Goes through the ways of fighting during a battle, to compare them.</summary>
        private const InputKey ModeKey = InputKey.Home;

        private sealed class Man
        {
            public Agent Agent;
            public Feet Feet;
            public readonly Engagement Engagement = new Engagement();
            public float Health, LastThought, Armour = -1;
            /// <summary>When he last let go of a blow, was parried, was told how a blow ended; since when and until when his guard was seen up.</summary>
            public float SwungAt = -99, ParriedAt = -99, WastedAt = -99, EndedAt = -99, GuardUp = -99, GuardSeen = -99, BrokenAt = -99;
            /// <summary>His opponent as we last judged it, since when, and whom he was after then, near or not.</summary>
            public Agent Opponent, Picked;
            public float OpponentSince;
            /// <summary>What Combat last took from us about his guard, and until when.</summary>
            public Guarding Hint;
            public float HintEnds = -99, HintFrom = -99;
            /// <summary>And against whom.</summary>
            public int HintFoe = -1;
            /// <summary>When he began the swing he draws back for, and under which hint.</summary>
            public float DrewAt = -99;
            public Guarding DrewUnder;
            /// <summary>The last parry he struck or suffered: with whom, until when it counts, and whose it was. Only while Combat doesn't tell who has the initiative.</summary>
            public int LeadOther = -1;
            public float LeadUntil = -99;
            public bool Leads;
            /// <summary>When a blow last got through to him, and what that says about his blocks.</summary>
            public float HitAt = -99;
            public readonly FailedBlock Failed = new FailedBlock();
            public readonly DownBlow AtDown = new DownBlow();
            /// <summary>Combat was told whom he fights, and nobody ended it.</summary>
            public bool Focused;
            /// <summary>Who else than his opponent last struck at him, and when.</summary>
            public int StruckBy = -1;
            public float StruckByAt = -99;
            public bool Thinks, Releasing, Struck, Readying, Sprints;
        }

        private readonly Dictionary<int, Man> _men = new Dictionary<int, Man>();
        private readonly List<(int Man, float ToPlayer, bool Already)> _near = new List<(int, float, bool)>();
        /// <summary>One for each enemy who has someone near.</summary>
        private readonly Dictionary<int, Turns> _turns = new Dictionary<int, Turns>();
        private readonly MBList<Agent> _around = new MBList<Agent>();
        private readonly CareLog _log = new CareLog();
        private readonly Opponents _opponents;
        private readonly List<Agent> _ours = new List<Agent>();
        private readonly int _seed = Environment.TickCount;
        private List<int> _thinkers = new List<int>();
        private float _looked, _turn;
        private int _next, _who, _leftOut;
        private bool _said, _off, _listens;

        public CarefulSoldiers() { _opponents = new Opponents(_log); }

        private static string Mode => !Choices.CarefulSoldiers ? "off (the game's own)" : "careful, " + (Choices.PairsMen ? "paired, " : "the game's targets, ") + (Choices.WalksBy == WalksBy.WalkSwitch ? "walking by the engine's switch, " : "") + (Choices.CareInCharge == InCharge.Always ? "in a charge too" : (Choices.CareInCharge == InCharge.SmallFights ? "in a charge too with few men, else " : "in a charge ") + (Choices.SpacingInCharge ? "only spaced out" : "the game's own"));

        /// <summary>What Home compares the decided way in a charge with.</summary>
        private static InCharge Other => Choices.CareInChargeDecided == InCharge.Always ? InCharge.Never : InCharge.Always;

        public override void OnMissionTick(float dt)
        {
            if (_off || !Mission.IsFieldBattle) return;
            if (Mission.Mode != MissionMode.Battle) { GiveTargetsBack(); return; }
            try
            {
                if (CareLog.Failed) { TurnOff(); return; }
                if (!_said) { _said = true; Tell(Mode + ". Home changes it"); }
                if (Input.IsKeyPressed(ModeKey)) Change();
                long start = Stopwatch.GetTimestamp();
                Look(dt);
                // Not in the same tick as everyone's thoughts: those catch up in the next.
                bool pairs = Choices.CarefulSoldiers && _opponents.Due(Mission.CurrentTime);
                if (pairs) Pair();
                Think(dt, !pairs);
                _log.Tick(Mode, dt, _thinkers.Count, _leftOut, (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
            }
            catch (Exception e) { CareLog.Error(e); TurnOff(); }
        }

        /// <summary>
        /// Everyone gets his <see cref="Feet"/> as he appears, not when he first meets an enemy: once the engine goes through a soldier's
        /// components on its own threads, nothing may be added to them. Until someone decides, they do nothing.
        /// </summary>
        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (_off || !agent.IsHuman) return;
            try
            {
                var man = new Man { Agent = agent, Feet = new Feet(agent), Health = agent.Health };
                agent.AddComponent(man.Feet);
                _men[agent.Index] = man;
            }
            catch (Exception e) { CareLog.Error(e); }
        }

        public override void OnAgentRemoved(Agent affected, Agent affector, AgentState state, KillingBlow blow)
        {
            if (affected == null) return;
            _turns.Remove(affected.Index);
            _opponents.Gone(affected.Index);
            if (_men.Remove(affected.Index) && affected.MountAgent == null && !_off && Mission.IsFieldBattle) _log.Fell(Mode);
        }

        protected override void OnEndMission()
        {
            Combat.Ended = null;
            GiveTargetsBack();
            _log.Save();
            _men.Clear();
            _turns.Clear();
        }

        // ---- Switches ----

        private void Change()
        {
            if (!Choices.CarefulSoldiers) { Choices.CarefulSoldiers = true; Choices.CareInCharge = Choices.CareInChargeDecided; Choices.PairsMen = true; }
            else if (Choices.PairsMen && Choices.WalksBy == WalksBy.Input && Choices.CareInCharge == Choices.CareInChargeDecided) Choices.PairsMen = false;
            else if (Choices.WalksBy == WalksBy.Input && Choices.CareInCharge == Choices.CareInChargeDecided) { Choices.PairsMen = true; Choices.WalksBy = WalksBy.WalkSwitch; }
            else if (Choices.CareInCharge == Choices.CareInChargeDecided) { Choices.WalksBy = WalksBy.Input; Choices.CareInCharge = Other; }
            else Choices.CarefulSoldiers = false;
            LetAllGo();
            Tell(Mode);
        }

        private void TurnOff() { _off = true; LetAllGo(); Tell("switched off after an error, see Reports\\care.txt"); }

        /// <summary>The engine's callback itself is never switched off: Combat uses it too, and there is one switch per soldier.</summary>
        private void LetAllGo() { GiveTargetsBack(); foreach (KeyValuePair<int, Man> m in _men) { m.Value.Feet.LetGo(); if (m.Value.Sprints) Combat.StopSprint(m.Key); m.Value.Sprints = false; } }

        /// <summary>Also after an error, so it may not throw one.</summary>
        private void GiveTargetsBack() { try { foreach (Man m in _men.Values) Unfocus(m); _opponents.GiveAllBack(Mission); } catch (Exception e) { CareLog.Error(e); } }

        private static void Tell(string text) => InformationManager.DisplayMessage(new InformationMessage("Soldiers: " + text, Color.FromUint(0xFFF0E0A0)));

        // ---- Who has an enemy near ----

        /// <summary>A part of the men each tick, so that everyone is seen twice a second.</summary>
        private void Look(float dt)
        {
            int all = Mission.Agents.Count;
            if (all == 0) return;
            _looked += dt;
            int some = Math.Max(1, (int)Math.Ceiling(all * dt / Tuning.LooksEvery));
            Vec2 player = Agent.Main != null ? Agent.Main.Position.AsVec2 : Mission.Scene.LastFinalRenderCameraPosition.AsVec2;
            for (; some > 0 && _next < all; some--, _next++)
            {
                Agent agent = Mission.Agents[_next];
                Hurry(agent);
                if (!Counts(agent)) continue;
                Vec2 at = agent.Position.AsVec2;
                if (Mission.GetNearbyEnemyAgents(at, Tuning.LooksFromM, agent.Team, _around).Count == 0) continue;
                if (_men.TryGetValue(agent.Index, out Man man)) _near.Add((agent.Index, at.Distance(player), man.Thinks));
            }
            if (_next < all) return;
            Combat.Ended = Ended;
            _listens = Combat.Listen();
            _next = 0;
            List<int> now = Attention.Pick(_near, Tuning.ThinkersMost);
            _leftOut = _near.Count - now.Count;
            _near.Clear();
            foreach (int gone in _turns.Where(t => t.Value.Empty(Mission.CurrentTime)).Select(t => t.Key).ToList()) _turns.Remove(gone);
            foreach (int i in _thinkers) if (_men.TryGetValue(i, out Man m)) m.Thinks = false;
            foreach (int i in now) if (_men.TryGetValue(i, out Man m)) m.Thinks = true;
            foreach (int i in _thinkers) if (_men.TryGetValue(i, out Man m) && !m.Thinks) { m.Feet.LetGo(); Forget(m); }
            _thinkers = now;
        }

        /// <summary>
        /// The burst of a charge, or for his life. For everyone and not only for those who think: a charge begins before that. How it is
        /// done is Combat's; asked again at every look, and it runs out by itself.
        /// </summary>
        private void Hurry(Agent a)
        {
            if (!a.IsHuman || !a.IsActive() || !a.IsAIControlled || a.MountAgent != null || a.Team == null || !_men.TryGetValue(a.Index, out Man man)) return;
            bool flees = a.IsRunningAway, charges = !flees && Charging(a.Formation), sprints = false;
            if (Choices.CarefulSoldiers && (flees || charges))
            {
                Vec2 at = a.Position.AsVec2;
                float gap = float.MaxValue;
                foreach (Agent foe in Mission.GetNearbyEnemyAgents(at, flees ? Tuning.SprintFleeM : Tuning.SprintFromM, a.Team, _around)) if (foe.IsHuman) gap = Math.Min(gap, foe.Position.AsVec2.Distance(at));
                Tired(a, out float winded, out _);
                sprints = gap < float.MaxValue && Paces.Sprints(man.Sprints, charges, flees, man.Feet.Now(Mission.CurrentTime), man.Feet.Going(Mission.CurrentTime), gap, 1 - winded);
                if (sprints) { sprints = Combat.Sprint(a.Index) == true; _log.Sprint(Mode, flees, sprints, a.Index, Mission.CurrentTime); }
            }
            if (man.Sprints && !sprints) Combat.StopSprint(a.Index);
            man.Sprints = sprints;
        }

        private static bool Charging(Formation formation)
        {
            if (formation == null) return false;
            MovementOrder.MovementOrderEnum order = formation.GetReadonlyMovementOrderReference().OrderEnum;
            return order == MovementOrder.MovementOrderEnum.Charge || order == MovementOrder.MovementOrderEnum.ChargeToTarget;
        }

        private static bool Counts(Agent a) =>
            a.IsHuman && a.IsActive() && a.IsAIControlled && a.MountAgent == null && a.Team != null && !a.IsRunningAway && !a.IsRetreating()
            && !a.IsUsingGameObject && !a.IsDetachedFromFormation && HasMelee(a);

        private static bool HasMelee(Agent a) { WeaponComponentData w = Weapon(a); return w == null || w.IsMeleeWeapon; }

        private static WeaponComponentData Weapon(Agent a) { MissionWeapon w = a.WieldedWeapon; return w.IsEmpty ? null : w.CurrentUsageItem; }

        // ---- Thinking ----

        /// <summary>Combat tells how a blow ended. A parry ends the burst. A swing that meets two men is told twice, but counts once.</summary>
        private void Ended(int attacker, int victim, Ending how)
        {
            if (_off) return;
            float now = Mission.CurrentTime;
            // Also when the player broke it.
            if (how != Ending.Missed && _men.TryGetValue(victim, out Man struck)) { StruckBy(struck, attacker); if (how == Ending.Hit) struck.HitAt = now; }
            if (how == Ending.GuardBroken && _men.TryGetValue(victim, out Man his)) his.BrokenAt = now;
            if (!_men.TryGetValue(attacker, out Man man) || !man.Agent.IsAIControlled) return;
            if (how == Ending.Parried)
            {
                man.ParriedAt = now;
                man.LeadOther = victim; man.LeadUntil = now + Tuning.ParryLeads; man.Leads = false;
                if (_men.TryGetValue(victim, out Man parried)) { parried.LeadOther = attacker; parried.LeadUntil = now + Tuning.ParryLeads; parried.Leads = true; }
            }
            // A swing that meets two men and gets through to one of them wasn't wasted.
            if (how == Ending.Missed || how == Ending.Blocked) { if (now - man.EndedAt >= 0.1f) man.WastedAt = now; } else man.WastedAt = -99;
            if (man.AtDown.GotThrough(victim, how == Ending.Hit)) _log.AtDown(Mode, true);
            if (now - man.EndedAt < 0.1f) return;
            man.EndedAt = now;
            _log.Ended(Mode, how, victim >= 0 && man.Opponent != null && victim != man.Opponent.Index);
        }

        /// <summary>His opponent's own blows are no news.</summary>
        private void StruckBy(Man man, int by) { if (man.Opponent == null || man.Opponent.Index != by) { man.StruckBy = by; man.StruckByAt = Mission.CurrentTime; } }

        // ---- Opponents ----

        private void Pair()
        {
            _ours.Clear();
            foreach (int i in _thinkers) if (_men.TryGetValue(i, out Man m) && Counts(m.Agent) && !CalledBack(m.Agent.Formation)) _ours.Add(m.Agent);
            long start = Stopwatch.GetTimestamp();
            _opponents.Update(Mode, Mission, _ours, ForPairing, Mission.CurrentTime);
            _log.PairWork(Mode, (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private PairMan ForPairing(Agent a)
        {
            Man man = _men[a.Index];
            Vec2 at = a.Position.AsVec2;
            WeaponComponentData w = Weapon(a);
            float length = w == null ? 0 : w.WeaponLength / 100f;
            Tired(a, out float winded, out _);
            var p = new PairMan
            {
                Id = a.Index, Side = (int)a.Team.Side, X = at.x, Y = at.y, Decides = true, ReachM = Distance.Reach(length) + StepAdds(a, length),
                Fit = (a.HealthLimit > 0 ? Math.Min(1, a.Health / a.HealthLimit) : 1) * (1 - winded), Fights = -1,
                AttackedBy = Mission.CurrentTime - man.StruckByAt < 1 ? man.StruckBy : -1
            };
            if (a.Formation == null || Charging(a.Formation)) return p;
            Vec2 place = a.Formation.GetCurrentGlobalPositionOfUnit(a, false);
            p.HasPlace = true; p.PlaceX = place.x; p.PlaceY = place.y; p.LeashM = Tight(a.Formation) ? Tuning.OffPlaceTight : Tuning.OffPlaceLoose;
            return p;
        }

        private static bool CalledBack(Formation f)
        {
            if (f == null) return false;
            MovementOrder.MovementOrderEnum order = f.GetReadonlyMovementOrderReference().OrderEnum;
            return order == MovementOrder.MovementOrderEnum.Retreat || order == MovementOrder.MovementOrderEnum.FallBack;
        }

        /// <summary>Not the game's own IsLoose: that is true for everything but a shield wall.</summary>
        private static bool Tight(Formation f)
        {
            ArrangementOrder.ArrangementOrderEnum shape = f.ArrangementOrder.OrderEnum;
            return shape != ArrangementOrder.ArrangementOrderEnum.Loose && shape != ArrangementOrder.ArrangementOrderEnum.Scatter;
        }

        private void Think(float dt, bool rounds)
        {
            if (_thinkers.Count == 0) { _turn = 0; return; }
            // A blow is over when its swing is: a step back any sooner would pull it away from the enemy.
            foreach (int i in _thinkers)
            {
                if (!_men.TryGetValue(i, out Man m) || !m.Agent.IsActive()) continue;
                Agent.ActionStage stage = m.Agent.GetCurrentActionStage(1);
                bool releasing = stage == Agent.ActionStage.AttackRelease, readying = stage == Agent.ActionStage.AttackReady || stage == Agent.ActionStage.AttackQuickReady;
                if (readying && !m.Readying && !m.Releasing) { Swings(m, false); m.DrewAt = Mission.CurrentTime; m.DrewUnder = m.DrewAt < m.HintEnds ? m.Hint : Guarding.None; }
                if (m.Readying && !readying) _log.Drew(Mode, Mission.CurrentTime - m.DrewAt, m.DrewUnder, releasing, m.Agent.IsInBeingStruckAction);
                if (releasing && !m.Releasing)
                {
                    Swings(m, true);
                    float at = Mission.CurrentTime;
                    if (m.Engagement.Bursting && at - m.SwungAt < 6) _log.Between(Mode, at - m.SwungAt);
                    _log.Blow(Mode, at - m.SwungAt);
                    m.SwungAt = at;
                }
                m.Readying = readying;
                m.Struck |= m.Releasing && !releasing;
                m.Releasing = releasing;
                // The game gave him someone else: what he was told about the last one mustn't go on until his next thought.
                if (m.Hint > Guarding.DefendFirst && Mission.CurrentTime < m.HintEnds)
                {
                    _opponents.Keeps(Mode, m.Agent, Mission.CurrentTime);
                    if (!ReferenceEquals(_opponents.Picked(m.Agent), m.Picked)) Think(m);
                }
            }
            _turn += _thinkers.Count * dt / Tuning.ThinksEvery;
            if (!rounds) return;
            for (int n = Math.Min((int)_turn, _thinkers.Count); n > 0; n--)
            {
                _turn -= 1;
                _who = (_who + 1) % _thinkers.Count;
                if (_men.TryGetValue(_thinkers[_who], out Man man)) Think(man);
            }
            if (_turn > _thinkers.Count) _turn = 0;
        }

        /// <summary>For the log: from how far he starts a blow, against the reach of the weapon in his hand.</summary>
        private void Swings(Man man, bool letsGo)
        {
            Agent foe = Opponents.Real(man.Agent);
            if (letsGo) man.AtDown.LetsGo(-1);
            if (!letsGo && HasMelee(man.Agent)) _log.Begins(Mode, Mission.CurrentTime < man.HintEnds ? man.Hint : Guarding.None, foe != null && !ReferenceEquals(foe, man.Opponent));
            if (foe == null || !foe.IsActive() || !foe.IsHuman || foe.MountAgent != null || !HasMelee(man.Agent)) return;
            if (letsGo && Lies(foe).Down) { _log.AtDown(Mode, false); man.AtDown.LetsGo(foe.Index); }
            WeaponComponentData w = Weapon(man.Agent);
            float length = w == null ? 0 : w.WeaponLength / 100f, gap = foe.Position.AsVec2.Distance(man.Agent.Position.AsVec2);
            if (gap < Tuning.LooksFromM) _log.Swing(Mode, letsGo, gap, Distance.Reach(length), StepAdds(man.Agent, length));
        }

        private static float StepAdds(Agent a, float length) { (float StepM, float EndsAtM)? s = Combat.Step(a.Index); return s == null ? 0 : Distance.StepAdds(length, s.Value.StepM, s.Value.EndsAtM); }

        private void Think(Man man)
        {
            Agent me = man.Agent;
            float now = Mission.CurrentTime, since = Math.Min(1, now - man.LastThought);
            man.LastThought = now;
            if (!Counts(me)) { man.Feet.LetGo(); Forget(man); return; }
            // On the ground himself he has no turn, so that a friend may take it.
            if (Lies(me).Down) { man.Feet.LetGo(); Forget(man); man.Engagement.Fell(); return; }
            _log.Asked |= man.Feet.Asked;
            // Only while we leave him alone does his movement show what the engine's input means.
            if (man.Feet.Now(now) == Footing.Free) _log.Frame(man.Feet.Wanted, me.LookDirection.AsVec2, me.Velocity.AsVec2);

            Mission.GetNearbyAgents(me.Position.AsVec2, Tuning.LooksFromM, _around);
            man.Picked = _opponents.Picked(me);
            Opponent opponent = _opponents.Of(me, _around);
            Meets(man, opponent, now);
            // Without an opponent the nearest enemy is only someone to keep off.
            Agent foe = opponent.Enemy ?? opponent.Watches ?? Nearest(me);
            if (foe == null) { man.Feet.LetGo(); Unfocus(man); return; }
            Surroundings s = See(man, foe, opponent.Role, out Vec2 toFoe);
            s.Watches = opponent.Watches != null;
            // Body to body nobody gets up to speed.
            if (s.Man.Gap > RoomM) _log.Speed(Mode, man.Feet.Going(now), man.Feet.Given, me.Velocity.AsVec2.Length, me.GetMaximumForwardUnlimitedSpeed());
            if (!_turns.TryGetValue(foe.Index, out Turns turns)) _turns[foe.Index] = turns = new Turns();
            turns.Look(me.Index, now, ref s);
            Footing footing = man.Engagement.Next(s, since);
            if (Opposing.Has(opponent.Role)) turns.Tell(me.Index, now, man.Engagement.Going, man.Engagement.Bursting || man.Engagement.Why == Cause.Inside, opponent.Role == OpponentRole.Main && !man.Engagement.Resting, s.Man.Gap);
            else if (s.Man.Gap <= Tuning.CareFromM) _log.NoOpponent(Mode, !opponent.Paired && man.Picked != null);
            if (man.Engagement.Finished >= 0) _log.Turn(Mode, man.Engagement.Finished);
            if (man.Engagement.Bursting) _log.Guard(Mode, s.Him.GuardHeld, s.Him.GuardWear, s.Man.GoodBlows, _listens);
            if (s.Man.Gap <= Tuning.CareFromM) _log.Around(Mode, s.Others + 1, s.HisHelpers, s.OthersGoing + (man.Engagement.Going ? 1 : 0));
            if (s.Man.Gap <= Tuning.CareFromM) _log.Breath(Mode, 1 - s.Man.Winded, 1 - s.Man.Exhaustion, now);
            if (s.Man.Gap <= Tuning.CareFromM) _log.Thought(Mode, man.Engagement.Why, footing, s.Man.Gap, s.FriendAheadM, s.FriendsOnHim);
            if (!Choices.CarefulSoldiers) { man.Feet.LetGo(); Unfocus(man); return; }
            Pace pace = man.Engagement.Pace;
            if ((footing != Footing.Free || pace != Pace.AsTheGame) && !me.GetHasOnAiInputSetCallback()) me.SetHasOnAiInputSetCallback(true);
            man.Feet.Decide(footing, pace, toFoe, now + Tuning.DecisionLasts);
            // Renewed at each thought, and it runs out by itself.
            Guarding wanted = man.Engagement.Guarding, guard = Burst.Keeps(wanted, now < man.HintEnds ? man.Hint : Guarding.None, man.Readying, man.HintFoe == foe.Index, now - man.HintFrom < Tuning.HintHolds && man.SwungAt < man.HintFrom, s.Him.Strikes || s.SideBlow);
            // Nor does he walk away from his own swing.
            if (guard != wanted && footing == Footing.Back) man.Feet.Decide(Footing.Stand, pace, toFoe, now + Tuning.DecisionLasts);
            _log.NoHint(Mode, guard, man.Engagement.Why, s.Man.Gap);
            bool? taken = null;
            if (guard == Guarding.None) Unfocus(man);
            else
            {
                // He turns to his opponent or to whom he watches, not to whoever happens to be nearest.
                taken = Combat.Focus(me.Index, foe.Index, guard, opponent.Enemy != null || opponent.Watches != null, Tuning.DecisionLasts);
                if (taken == null) taken = Combat.Guard(me.Index, guard, Tuning.DecisionLasts);
                else if (taken == true) man.Focused = true;
            }
            if (guard != Guarding.None) _log.Hint(Mode, guard, taken);
            // Without a new hint the last one runs out by itself.
            if (taken == true) { if (man.Hint != guard || now >= man.HintEnds) { man.HintFrom = now; _log.NewHint(Mode); } man.Hint = guard; man.HintFoe = foe.Index; man.HintEnds = now + Tuning.DecisionLasts; }
        }

        /// <summary>Notes a change of opponent, and gives back his turn at the old one.</summary>
        private void Meets(Man man, in Opponent now, float time)
        {
            Agent old = man.Opponent, him = now.Enemy;
            if (ReferenceEquals(old, him)) return;
            if (old != null && _turns.TryGetValue(old.Index, out Turns turns)) turns.Leave(man.Agent.Index, time);
            Vec2 at = man.Agent.Position.AsVec2;
            bool fell = old != null && !old.IsActive();
            // Pairing gives its reasons itself.
            OpponentChange? why = now.Paired ? (OpponentChange?)null : Opposing.Guess(old != null, him != null, fell, old != null && !fell && (old.IsRunningAway || old.IsRetreating()),
                old == null || fell ? 0 : old.Position.AsVec2.Distance(at), him != null && GoesFor(him, man.Agent, at - him.Position.AsVec2));
            _log.Changes(Mode, why, old == null ? (float?)null : time - man.OpponentSince);
            man.Opponent = him;
            man.OpponentSince = time;
        }

        /// <summary>We no longer look after him: no opponent, no turn, and nothing for the log.</summary>
        private void Forget(Man man)
        {
            Unfocus(man);
            if (man.Opponent != null && _turns.TryGetValue(man.Opponent.Index, out Turns turns)) turns.Leave(man.Agent.Index, Mission.CurrentTime);
            man.Opponent = man.Picked = null;
        }

        /// <summary>Combat decides about him alone again.</summary>
        private static void Unfocus(Man man) { if (man.Focused) Combat.ClearFocus(man.Agent.Index); man.Focused = false; }

        private Agent Nearest(Agent me)
        {
            Agent best = null;
            float least = float.MaxValue;
            foreach (Agent a in _around)
            {
                if (!a.IsHuman || !a.IsActive() || !a.IsEnemyOf(me)) continue;
                float gap = a.Position.AsVec2.DistanceSquared(me.Position.AsVec2);
                if (gap < least) { least = gap; best = a; }
            }
            return best;
        }

        private Surroundings See(Man man, Agent foe, OpponentRole role, out Vec2 toFoe)
        {
            Agent me = man.Agent;
            Vec2 at = me.Position.AsVec2, his = foe.Position.AsVec2, own = me.Velocity.AsVec2, theirs = foe.Velocity.AsVec2;
            toFoe = his - at;
            float gap = Math.Max(0.01f, toFoe.Normalize());
            WeaponComponentData mine = Weapon(me), other = Weapon(foe);
            var s = new Surroundings
            {
                Foe = foe.Index, Role = role,
                HeFights = foe.MountAgent == null && !foe.IsRunningAway && HasMelee(foe),
                Hurt = me.Health < man.Health - 0.5f,
                Blow = me.HealthLimit > 0 ? Math.Max(0, man.Health - me.Health) / me.HealthLimit : 0,
                Struck = man.Struck, SideMen = me.Team.ActiveAgents.Count,
                FriendAheadM = 99, FriendBehindM = 99,
                ClosesOnHim = Vec2.DotProduct(own - theirs, toFoe),
                Luck = Dice.Of(_seed, me.Index, foe.Index).Luck()
            };
            man.Health = me.Health;
            man.Struck = false;
            if (man.Armour < 0) man.Armour = Math.Min(1, me.GetBaseArmorEffectivenessForBodyPart(BoneBodyPartType.Chest) / BestArmour);

            bool friendOnHim = false;
            if (!Opposing.Has(role)) if (s.SideBlow = StrikesAt(foe, me, gap, -toFoe)) StruckBy(man, foe.Index);
            foreach (Agent a in _around)
            {
                if (ReferenceEquals(a, me) || ReferenceEquals(a, foe) || !a.IsHuman || !a.IsActive()) continue;
                Vec2 to = a.Position.AsVec2 - at;
                float away = to.Length, fromHim = a.Position.AsVec2.Distance(his);
                if (a.IsEnemyOf(me)) { if (away < NearM) { s.Man.OtherFoes++; s.Threatened |= GoesFor(a, me, -to); if (StrikesAt(a, me, away, -to)) { s.SideBlow = true; StruckBy(man, a.Index); } } if (fromHim < NearM) s.HisHelpers++; continue; }
                if (a.IsRunningAway) continue;
                float ahead = Vec2.DotProduct(to, toFoe), aside = (float)Math.Sqrt(Math.Max(0, away * away - ahead * ahead));
                if (aside < BodyWideM && ahead > 0 && ahead < gap)
                {
                    if (ahead < s.FriendAheadM)
                    {
                        s.FriendAheadM = ahead;
                        float goes = Vec2.DotProduct(a.Velocity.AsVec2, toFoe);
                        s.ClosesOnFriend = Vec2.DotProduct(own, toFoe) - goes;
                        s.FriendAheadGoes = goes > 1;
                    }
                }
                else if (aside < BodyWideM && ahead < 0) s.FriendBehindM = Math.Min(s.FriendBehindM, -ahead);
                else if (away < BesideM) s.Man.Friends++;
                if (a.MountAgent == null && fromHim < NearM) { friendOnHim = true; if (fromHim < gap && (!Choices.PairsMen || _opponents.Fights(a, foe))) s.FriendsOnHim++; }
            }

            s.Man.Gap = gap;
            s.Man.OwnLength = mine == null ? 0 : mine.WeaponLength / 100f;
            s.Man.HisLength = other == null ? 0 : other.WeaponLength / 100f;
            (float StepM, float EndsAtM)? steps = Combat.Step(me.Index);
            s.Man.StepEndsM = steps?.EndsAtM ?? 0; s.Man.StepM = steps?.StepM ?? 0;
            s.Man.Headed = mine != null && (mine.WeaponClass == WeaponClass.OneHandedAxe || mine.WeaponClass == WeaponClass.TwoHandedAxe || mine.WeaponClass == WeaponClass.Mace || mine.WeaponClass == WeaponClass.TwoHandedMace || mine.WeaponClass == WeaponClass.Pick);
            s.Man.Heavy = Heavy(mine); s.Man.HisHeavy = Heavy(other);
            s.Man.OwnStep = StepAdds(me, s.Man.OwnLength); s.Man.HisStep = StepAdds(foe, s.Man.HisLength);
            s.Man.Skill = Skill(me, mine); s.Man.HisSkill = Skill(foe, other);
            s.Man.Armour = man.Armour;
            MissionWeapon off = me.WieldedOffhandWeapon;
            s.Man.Shield = !off.IsEmpty && off.CurrentUsageItem != null && off.CurrentUsageItem.IsShield;
            s.Man.Fitness = me.HealthLimit > 0 ? Math.Min(1, me.Health / me.HealthLimit) : 1;
            s.Man.Attacker = me.Team.Side == BattleSideEnum.Attacker;

            // Low morale and shock stay 0 until a module supplies them; breath and exhaustion too, when Combat has nothing to say.
            Tired(me, out s.Man.Winded, out s.Man.Exhaustion);
            Tired(foe, out s.Him.Winded, out _);
            // Unless Combat tells how long he can't answer: a blow that is under way at someone else, or a hit he just took.
            Agent hisTarget = foe.GetTargetAgent();
            bool atMe = ReferenceEquals(hisTarget, me);
            bool striking = foe.GetCurrentActionStage(1) == Agent.ActionStage.AttackRelease;
            float? open = Combat.Open(foe.Index);
            if (open != null) (s.Him.OpenSeconds, s.Him.ShakenSeconds) = _men.TryGetValue(foe.Index, out Man opened) ? opened.Failed.Read(open.Value, Mission.CurrentTime - opened.HitAt, Mission.CurrentTime) : (open.Value, 0);
            else if (foe.IsInBeingStruckAction || (striking && (!atMe || gap > Distance.HisReach(s.Man)))) s.Him.OpenSeconds = OpenGuess;
            Lying lies = Lies(foe);
            s.Him.Down = lies.Down; s.Him.DownLeft = lies.Left; s.Him.Helpless = lies.Helpless;
            if (s.Him.Down) _log.Down(Mode, gap);
            s.Him.Busy = hisTarget != null && !atMe && friendOnHim;
            s.Him.TurnedAway = Vec2.DotProduct(foe.LookDirection.AsVec2, toFoe) > 0.2f;

            float now = Mission.CurrentTime;
            s.Parried = now - man.ParriedAt < 1;
            s.Wasted = now - man.WastedAt < 1;
            (int Other, float Seconds) lead = Combat.Lead(me.Index) ?? (man.LeadOther, now < man.LeadUntil ? man.Leads ? man.LeadUntil - now : now - man.LeadUntil : 0);
            // Who can't strike can't strike at anyone; who may, only at the man he stopped.
            s.Lead = lead.Seconds < 0 || lead.Other == foe.Index ? lead.Seconds : 0;
            man.ParriedAt = man.WastedAt = -99;
            s.Man.GuardWear = Combat.GuardWear(me.Index) ?? 0; s.Man.GoodBlows = Combat.GoodBlows(me.Index);
            s.Him.GuardWear = Combat.GuardWear(foe.Index) ?? 0; s.Him.BlowWear = Combat.BlowWear(me.Index, foe.Index) ?? 0;
            s.Him.GuardHeld = Held(foe, now);
            s.Man.Timed = Combat.Timed();
            MissionWeapon hisOff = foe.WieldedOffhandWeapon;
            s.Him.Shield = !hisOff.IsEmpty && hisOff.CurrentUsageItem != null && hisOff.CurrentUsageItem.IsShield;
            s.Him.Strikes = StrikesAt(foe, me, gap, -toFoe);
            Vec2 looks = foe.LookDirection.AsVec2;
            if (looks.Normalize() > 0.01f) Steering.Aside(toFoe.x, toFoe.y, looks.x, looks.y, out s.Him.Aside, out s.Him.FrontIs);
            s.Him.Broken = _men.TryGetValue(foe.Index, out Man hisMan) && now - hisMan.BrokenAt < Tuning.BrokenFor;
            s.Man.OnlyStabs = mine != null && mine.SwingDamageType == DamageTypes.Invalid;

            Formation formation = me.Formation;
            if (formation != null)
            {
                s.Man.Charging = Charging(formation);
                s.HasPlace = !s.Man.Charging;
                if (s.HasPlace)
                {
                    s.Tight = Tight(formation);
                    s.OffPlaceM = formation.GetCurrentGlobalPositionOfUnit(me, false).Distance(at);
                    // Called back or away: no thinking about openings.
                    if (CalledBack(formation)) s.OffPlaceM = float.MaxValue;
                }
            }
            return s;
        }

        /// <summary>A blow of that enemy, drawn or on its way, that could reach him.</summary>
        private static bool StrikesAt(Agent a, Agent me, float gap, Vec2 toMe)
        {
            Agent.ActionStage stage = a.GetCurrentActionStage(1);
            if (stage != Agent.ActionStage.AttackReady && stage != Agent.ActionStage.AttackQuickReady && stage != Agent.ActionStage.AttackRelease) return false;
            WeaponComponentData w = Weapon(a);
            return HasMelee(a) && gap <= Distance.Reach(w == null ? 0 : w.WeaponLength / 100f) + Tuning.BurstFollowsM && GoesFor(a, me, toMe);
        }

        /// <summary>Whether that enemy is after him. Whom a player means only his look tells.</summary>
        private static bool GoesFor(Agent a, Agent me, Vec2 toMe)
        {
            if (a.IsAIControlled) return ReferenceEquals(a.GetTargetAgent(), me);
            return toMe.Normalize() > 0.01f && Vec2.DotProduct(a.LookDirection.AsVec2, toMe) > 0.8f;
        }

        /// <summary>
        /// He lies on the ground. Damage says so; without it we look whether the game plays his fall, whose name is all that tells it from other
        /// hits. The second half of that is his getting up.
        /// </summary>
        private Lying Lies(Agent a)
        {
            Lying? told = Combat.Down(a.Index);
            if (told != null) return told.Value;
            ActionIndexCache action = a.GetCurrentAction(0);
            if (!_falls.TryGetValue(action.Index, out bool falls)) _falls[action.Index] = falls = action.GetName()?.StartsWith("act_strike_fall_", StringComparison.Ordinal) == true;
            return Lying.Only(falls && a.GetCurrentActionProgress(0) < 0.5f);
        }

        private readonly Dictionary<int, bool> _falls = new Dictionary<int, bool>();

        /// <summary>For how many seconds he has only held his guard up. An attack of his own ends it, a short gap while he turns it doesn't.</summary>
        private float Held(Agent foe, float now)
        {
            if (!_men.TryGetValue(foe.Index, out Man him)) return 0;
            Agent.ActionStage stage = foe.GetCurrentActionStage(1);
            if (stage == Agent.ActionStage.AttackReady || stage == Agent.ActionStage.AttackQuickReady || stage == Agent.ActionStage.AttackRelease) { him.GuardSeen = -99; return 0; }
            if (foe.CurrentGuardMode > Agent.GuardMode.None)
            {
                if (now - him.GuardSeen > GuardGap) him.GuardUp = now;
                him.GuardSeen = now;
            }
            return now - him.GuardSeen <= GuardGap ? now - him.GuardUp : 0;
        }

        private static void Tired(Agent a, out float winded, out float spent)
        {
            (float Breath, float Cap, float Tired)? s = Combat.Stamina(a.Index);
            winded = s == null ? 0 : Math.Max(0, Math.Min(1, 1 - s.Value.Breath));
            spent = s == null ? 0 : Math.Max(0, Math.Min(1, 1 - s.Value.Cap));
        }

        /// <summary>The game's own answer, so that Skills' changes arrive by themselves.</summary>
        /// <summary>For the time a swing takes: a head on a long shaft is the slowest.</summary>
        private static float Heavy(WeaponComponentData w) => w == null || !w.IsTwoHanded || w.SwingDamageType == DamageTypes.Invalid ? 0 : w.WeaponClass == WeaponClass.TwoHandedAxe || w.WeaponClass == WeaponClass.TwoHandedMace ? 1 : 0.5f;

        private static float Skill(Agent a, WeaponComponentData weapon) =>
            weapon == null ? 0 : Math.Min(1, MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkillForWeapon(a, weapon) / 300f);

        /// <summary>Metres: enemies and friends who count as near, friends beside him, and how far aside a man still stands in the way.</summary>
        private const float NearM = 2.5f, BesideM = 2f, BodyWideM = 0.4f;
        /// <summary>Metres to the enemy from which on his speed says something.</summary>
        private const float RoomM = 2f;
        /// <summary>Chest armour of the best in the game, about; seconds an enemy who struck at someone else can't answer.</summary>
        private const float BestArmour = 60f, OpenGuess = 0.4f;
        /// <summary>Seconds a guard may be down and still count as held.</summary>
        private const float GuardGap = 0.5f;
    }
}
