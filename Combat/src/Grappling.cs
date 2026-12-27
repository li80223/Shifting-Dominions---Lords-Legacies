using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Events = TaleWorlds.MountAndBlade.Agent.EventControlFlag;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>What the player's keys said since the last tick.</summary>
    public struct HoldInput
    {
        public bool Grapple, Space, Blow, Forward, Back, Parry;
        /// <summary>Where his next swing comes from, and the side he put his guard on (None: he chose none).</summary>
        public Side BlowSide, GuardSide;
        /// <summary>Only for the newer hold: movement keys, how far the mouse went (up is above 0), and what was pressed.</summary>
        public float X, Y, MouseX, MouseY;
        public bool Stab, Takedown;
    }

    /// <summary>
    /// Grapples in the battle: who holds whom, keeping two men together, and carrying out what the rules in
    /// Rules/Grapple.cs say. The engine has nothing made for this, so whatever it may refuse is measured and written to the log.
    /// Every way out of a grapple goes through End, which gives both men back. Main thread, unless it says otherwise.
    /// </summary>
    public static partial class Grappling
    {
        private sealed class Man
        {
            public Agent Agent;
            public bool Seizer;
            public readonly HeldSoldier Mind = new HeldSoldier();
            /// <summary>From Battle AI.</summary>
            public HoldAct? Wish;
            public EquipmentIndex Weapon;
            public bool Disarmed, Struck;
            // One blow: until when we ask the engine for an attack, whether it hit, and how long we wait for that.
            public float Blow = float.NaN, AskUntil = float.NegativeInfinity, WaitUntil = float.NaN;
            public bool EngineHit;
            // The newer hold.
            public readonly SoldierContest Contest = new SoldierContest();
            public Side From = Side.Up, StruckFrom;
            public CloseBlow Kind;
            public readonly HoldPose Pose = new HoldPose();
            public readonly HoldClip Clip = new HoldClip();
            public readonly List<int> Strikers = new List<int>();
        }

        private sealed class Pair
        {
            public Man Seizer, Held;
            public Grapple Rules;
            /// <summary>The newer hold, once the hands have closed for good. Rules then only says that they are a pair.</summary>
            public Contest Contest;
            public float MountedAt = float.NaN, NextFall, MostControl, LeastControl;
            public int Falls;
            public bool CantFall;
            public Vec2 Middle, Along;
            public float Apart, Began, HeldSince, LeastGap = float.MaxValue, MostGap, Off, Moved;
            public bool WasHeld;
            /// <summary>Since when something has been in their way, and what.</summary>
            public float BlockedSince = float.NaN;
            public string Blocked;
            public int EngineHits, OtherHits, Lost, Parried;

            public Man Of(int agent) => Seizer.Agent.Index == agent ? Seizer : Held.Agent.Index == agent ? Held : null;
            public Man Other(Man man) => ReferenceEquals(man, Seizer) ? Held : Seizer;
            public bool HasPlayer => Seizer.Agent.IsMainAgent || Held.Agent.IsMainAgent;
        }

        private static readonly List<Pair> Pairs = new List<Pair>();
        private static readonly GrabRests Rests = new GrabRests();
        private static readonly StoppedBlows Stopped = new StoppedBlows();
        private static int _byArmour;
        private static readonly List<Agent> Near = new List<Agent>();
        /// <summary>Men whose input we decide, and the attack we want from them now. Read by the engine's threads.</summary>
        private static readonly ConcurrentDictionary<int, Flags> Bound = new ConcurrentDictionary<int, Flags>();
        /// <summary>Soldiers who must not strike now, because two others already strike that man. Never changed, only replaced.</summary>
        private static volatile HashSet<int> _barred = new HashSet<int>();
        private static Mission _mission;
        private static HoldInput _keys;
        private static Turns _turns;
        private static bool _led, _delivering;
        private static int _engineHits, _engineMisses;

        /// <summary>Who lost his weapon, and to whom.</summary>
        public static event Action<int, int> Disarmed;

        private const Events ChangesWeapon = Events.Wield0 | Events.Wield1 | Events.Wield2 | Events.Wield3 | Events.Sheath0 | Events.Sheath1 | Events.ToggleAlternativeWeapon;

        // ---- Safe on any thread ----

        /// <summary>We decide his input now: he reaches for someone, or is one of a pair.</summary>
        public static bool Binds(int agent) => Bound.ContainsKey(agent);

        /// <summary>What is left of a soldier's own wishes.</summary>
        public static bool Hold(int agent, ref Events events, ref Flags flags, ref Vec2 move)
        {
            if (Bound.TryGetValue(agent, out Flags attack))
            {
                events &= ~(Events.Kick | Events.Jump);
                if (Contested.ContainsKey(agent)) events &= ~ChangesWeapon;
                flags = attack;
                move = Vec2.Zero;
                return true;
            }
            if (_barred.Contains(agent)) flags &= ~Flags.AttackMask;
            return false;
        }

        // ---- The player ----

        /// <summary>Before the game's controller, each tick. Keys that were only pressed are kept until the next tick of the battle.</summary>
        /// <returns>Whether the grapple has his controls.</returns>
        public static bool Player(Mission mission, Agent player, Agent locked, in HoldInput keys)
        {
            _keys = new HoldInput
            {
                Grapple = _keys.Grapple | keys.Grapple, Parry = _keys.Parry | keys.Parry, Blow = _keys.Blow | keys.Blow,
                Stab = _keys.Stab | keys.Stab, Takedown = _keys.Takedown | keys.Takedown, X = keys.X, Y = keys.Y,
                Space = keys.Space, Forward = keys.Forward, Back = keys.Back, BlowSide = keys.BlowSide, GuardSide = keys.GuardSide
            };
            if (InContest(player.Index)) Mouse.Move(keys.MouseX, keys.MouseY);
            if (keys.Grapple && PairOf(player.Index) == null)
            {
                _keys.Grapple = false;
                try { Reach(mission, player, locked); }
                catch (Exception e) { TurnOff(e); }
            }
            return Binds(player.Index);
        }

        /// <summary>After the game's controller: nothing he pressed reaches the engine but what the hold allows.</summary>
        public static void HoldPlayer(Agent player)
        {
            Flags flags = player.MovementFlags;
            Events events = player.EventControlFlags;
            Vec2 move = player.MovementInputVector;
            if (!Hold(player.Index, ref events, ref flags, ref move)) return;
            player.MovementFlags = flags;
            player.EventControlFlags = events;
            player.MovementInputVector = move;
        }

        /// <summary>For the player on the display: what is happening to him in a hold, and his keys. The newer hold has a display of its own. Main thread.</summary>
        public static string LineFor(int player)
        {
            Pair pair = PairOf(player);
            if (pair == null || pair.Contest != null) return "";
            bool seizer = pair.Of(player).Seizer;
            switch (pair.Rules.Phase)
            {
                case GrapplePhase.Reach: return seizer ? "" : "He reaches for you   " + Keys.Grapple + (Choices.ParryStopsGrab ? " or " + Keys.Block : "") + ": stop him";
                case GrapplePhase.Counter: return seizer ? "" : "He has hold of you   " + Keys.Grapple + ": slip out now";
                case GrapplePhase.Hold:
                    return (seizer ? "You hold him   " : "He holds you   ") + Keys.Jump + ": throw   " + Keys.Attack + ": strike   " + Keys.Forward + (seizer ? ": push   " + Keys.Grapple + ": let go" : ": push free   " + Keys.Block + ": parry");
                default: return "";
            }
        }

        /// <summary>The hands have closed around him, or his around someone.</summary>
        public static bool InHold(int agent) => PairOf(agent)?.Rules.Closed ?? false;

        private static void Reach(Mission mission, Agent player, Agent locked)
        {
            FindNear(mission, player, SeesWithin);
            if (locked != null && locked.IsActive() && !Near.Contains(locked)) Near.Add(locked);
            var men = new List<GrabTarget>();
            foreach (Agent other in Near) men.Add(new GrabTarget { Agent = other.Index, Gap = Gap(player, other), Facing = Facing(player, other) });
            int at = Grabs.Pick(men, locked?.Index ?? -1, true);
            if (at < 0) { Refuse(NoGrab.NobodyThere, null, 0f, mission.CurrentTime); TestLog.Write("grab pressed: no enemy within " + SeesWithin + " m"); return; }
            Agent best = Near[at];
            NoGrab no = Start(player, best);
            TestLog.Write("grab pressed: " + Name(best) + (ReferenceEquals(best, locked) ? " (locked)" : locked == null ? " (nobody locked)" : " (not the locked one)") + ", "
                + men[at].Gap.ToString("0.00") + " m, " + (Math.Acos(Math.Max(-1f, Math.Min(1f, men[at].Facing))) * 57.29578).ToString("0") + " degrees aside, " + Near.Count + " enemies near: "
                + (no == NoGrab.None ? "goes" : no.ToString()));
            if (no != NoGrab.None) Refuse(no, best, men[at].Gap, mission.CurrentTime);
        }

        /// <summary>Enemies this near are looked at when the player presses the key.</summary>
        private const float SeesWithin = 5f;
        private static NoGrab _refused;
        private static float _refusedAt = float.NegativeInfinity;

        /// <summary>Says why, but not again and again for the same reason. The log has every press.</summary>
        private static void Refuse(NoGrab no, Agent target, float gap, float now)
        {
            bool again = no == _refused && now - _refusedAt < 2f && now >= _refusedAt;
            _refused = no;
            _refusedAt = now;
            if (!again) TestLog.Show(Grabs.Say(no, target?.Name?.ToString(), gap, true));
        }

        // ---- For Battle AI ----

        /// <summary>Battle AI decides from its first wish on, and our own rule for soldiers falls silent.</summary>
        public static bool TryStart(int agent, int enemy)
        {
            if (!Features.Grapple || _mission == null) return false;
            _led = true;
            Agent soldier = _mission.FindAgentWithIndex(agent), victim = _mission.FindAgentWithIndex(enemy);
            if (soldier == null || victim == null || soldier.IsMainAgent) return false;
            try { return Start(soldier, victim) == NoGrab.None; }
            catch (Exception e) { TurnOff(e); return false; }
        }

        public static bool TryGetPartner(int agent, out int partner)
        {
            Pair pair = PairOf(agent);
            bool held = pair != null && pair.Rules.Closed;
            partner = held ? pair.Other(pair.Of(agent)).Agent.Index : -1;
            return held;
        }

        /// <param name="act">None: he only parries.</param>
        public static bool TryMove(int agent, HoldAct act)
        {
            Pair pair = PairOf(agent);
            if (pair == null || pair.Rules.Phase != GrapplePhase.Hold) return false;
            Man man = pair.Of(agent);
            if (man.Agent.IsMainAgent || (act == HoldAct.LetGo && !man.Seizer)) return false;
            _led = true;
            man.Wish = act;
            return true;
        }

        public static float ThrowChance(int agent, int enemy)
        {
            Pair pair = PairOf(agent);
            // In the newer hold a throw is the takedown: it works once he has enough control, and not before.
            if (pair?.Contest != null && pair.Of(enemy) != null) return pair.Contest.Phase == ContestPhase.Standing && pair.Contest.TierOf(pair.Of(agent).Seizer) == Tier.Two ? 1f : 0f;
            if (pair != null && pair.Of(enemy) != null && pair.Rules.Closed) return pair.Rules.ThrowChance(pair.Of(agent).Seizer);
            return Between(agent, enemy, (a, b) => ThrowChance(a, b));
        }

        public static float DisarmChance(int agent, int enemy) =>
            Between(agent, enemy, (a, b) => Wrestling.DisarmChance(Describe(a), ShareOf(a), Describe(b), ShareOf(b)));

        public static bool IsStriking(int agent) { Pair pair = PairOf(agent); return pair != null && (pair.Contest != null ? pair.Contest.BlowOf(pair.Of(agent).Seizer) != CloseBlow.None : pair.Rules.Striking(pair.Of(agent).Seizer)); }

        public static bool IsSeizer(int agent) { Pair pair = PairOf(agent); return pair != null && pair.Rules.Closed && pair.Of(agent).Seizer; }

        private static float Between(int agent, int enemy, Func<Agent, Agent, float> chance)
        {
            if (!Features.Grapple || _mission == null) return 0f;
            Agent a = _mission.FindAgentWithIndex(agent), b = _mission.FindAgentWithIndex(enemy);
            return a == null || b == null || !a.IsActive() || !b.IsActive() ? 0f : chance(a, b);
        }

        // ---- Beginning ----

        /// <param name="givesUp">A soldier whose blows this man's armour stops.</param>
        private static NoGrab Start(Agent seizer, Agent held, bool givesUp = false)
        {
            float now = _mission.CurrentTime;
            if (!held.IsActive() || !held.IsHuman || !held.IsEnemyOf(seizer) || !seizer.IsActive()) return NoGrab.NobodyThere;
            bool lunges = seizer.IsMainAgent || Choices.SoldiersLunge || givesUp && Choices.StoppedLunges;
            var chance = new GrabChance
            {
                Lunges = lunges,
                Gap = Gap(seizer, held), Facing = Facing(seizer, held), HandsFit = Fighter.HasMeleeInHand(seizer),
                OnFoot = QuickStep.OnFeet(seizer) && QuickStep.OnFeet(held), Busy = Busy(seizer, now), Winded = ShareOf(seizer) <= 0f,
                Taken = PairOf(seizer.Index) != null || PairOf(held.Index) != null, SinceLast = Rests.Since(seizer.Index, held.Index, now)
            };
            NoGrab no = Wrestling.CanReach(chance);
            if (no == NoGrab.None && !seizer.IsMainAgent && !Rests.SoldierMay(seizer.Index, held.Index, now, givesUp)) no = NoGrab.TooSoon;
            if (no != NoGrab.None) return no;

            float lunge = Grabs.Lunge(chance.Gap, lunges);
            var pair = new Pair
            {
                Seizer = new Man { Agent = seizer, Seizer = true, Weapon = seizer.GetPrimaryWieldedItemIndex() },
                Held = new Man { Agent = held, Weapon = held.GetPrimaryWieldedItemIndex() },
                Rules = new Grapple(Describe(seizer), BreathOf(seizer), Describe(held), BreathOf(held), now, lunge), Began = now
            };
            Pairs.Add(pair);
            Bound[seizer.Index] = Flags.None;
            Lunge.Start(seizer, held, lunge, Tuning.GrabArrives, Grabs.Seconds(lunge), now, "lunge with a grab");
            string line = Name(seizer) + (seizer.IsMainAgent ? " reach for " : " reaches for ") + Name(held) + " (" + chance.Gap.ToString("0.00") + " m)" + (givesUp ? ", his blows don't get through" : "");
            if (givesUp) _byArmour++;
            if (held.IsMainAgent) TestLog.Show(line + ": C or right click"); else TestLog.Write(line);
            return NoGrab.None;
        }

        /// <summary>A soldier's own cautious rule, as long as Battle AI says nothing.</summary>
        private static void Consider(Mission mission, float dt)
        {
            if (!Choices.SoldiersGrab || _led) return;
            var agents = mission.Agents;
            int count = agents.Count;
            for (int due = _turns.Due(count, dt, Tuning.LookEvery); due > 0; due--)
            {
                Agent agent = agents[_turns.Next(count)];
                if (!agent.IsHuman || !agent.IsActive() || !agent.IsAIControlled || Binds(agent.Index) || Features.LeavesOut("grabs", agent.Index)) continue;
                try { Thinks(mission, agent); }
                catch (Exception e) { Features.Skip("grabs", agent.Index, e); }
            }
        }

        private static void Thinks(Mission mission, Agent agent)
        {
                Agent enemy = agent.GetTargetAgent();
                if (enemy == null || !enemy.IsActive() || !enemy.IsHuman || !enemy.IsEnemyOf(agent)) return;
                bool stops = Choices.StoppedLunges && Stopped.Of(agent.Index, enemy.Index, mission.CurrentTime) > 0;
                if (Grabs.Reach(Gap(agent, enemy), Facing(agent, enemy), Choices.SoldiersLunge || stops) != NoGrab.None) return;
                GrabMoment moment = Moment(mission, agent, enemy, ThrowChance(agent, enemy));
                if (SoldierGrab.Wants(moment)) Start(agent, enemy, SoldierGrab.GivesUpBlows(moment));
        }

        private static GrabMoment Moment(Mission mission, Agent agent, Agent enemy, float throwChance)
        {
            FindNear(mission, agent, Tuning.GrabCrowd);
            bool second = false;
            foreach (Agent other in Near) second |= !ReferenceEquals(other, enemy);
            Weapon weapon = Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent));
            return new GrabMoment
            {
                EnemyOpen = Men.TryGetOpening(enemy.Index, out float open, out _) && open >= Grabs.Seconds(Grabs.Lunge(Gap(agent, enemy), Choices.SoldiersLunge)), EnemyTired = Men.TiredOf(enemy), OwnTired = Men.TiredOf(agent),
                OwnFitness = Hooks.FitnessOf(agent.Index), SecondEnemy = second, TightLine = InTightLine(agent), Mounted = agent.MountAgent != null,
                ShortBlade = !agent.WieldedWeapon.IsEmpty && weapon.LengthM <= Tuning.HoldShortBlade && Fighter.CanStab(agent),
                HeavyArmour = enemy.GetBaseArmorEffectivenessForBodyPart(BoneBodyPartType.Chest) >= Tuning.GrabArmour, ThrowChance = throwChance,
                Stops = Stopped.Of(agent.Index, enemy.Index, mission.CurrentTime), HeavyWeapon = !agent.WieldedWeapon.IsEmpty && SoldierGrab.Heavy(weapon),
                EnemyStrikes = Fighter.SwingOf(enemy) != Swing.None, SpentByThrow = SpentByThrow(mission, agent, enemy)
            };
        }

        /// <summary>After a throw he would have no breath for a blow, and nobody else is there to use it.</summary>
        private static bool SpentByThrow(Mission mission, Agent agent, Agent enemy)
        {
            float blow = Fighter.HasMeleeInHand(agent) ? Fighter.BlowCost(agent, Fighter.IsStab(agent, Agent.UsageDirection.AttackLeft)) : 0f;
            if (!SoldierGrab.Spends(BreathOf(agent).Left, blow, Tuning.ThrowCost)) return false;
            var search = AgentProximityMap.BeginSearch(mission, enemy.Position.AsVec2, FriendNear);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent other = search.LastFoundAgent;
                if (!ReferenceEquals(other, agent) && other.IsActive() && other.IsHuman && other.IsFriendOf(agent) && !Binds(other.Index) && Fighter.HasMeleeInHand(other)) return false;
            }
            return true;
        }

        /// <summary>Metres from the man who falls: a step and a blow.</summary>
        private const float FriendNear = 2.5f;

        private static bool InTightLine(Agent agent)
        {
            if (agent.Formation == null || agent.IsDetachedFromFormation) return false;
            var order = agent.Formation.ArrangementOrder.OrderEnum;
            return order == ArrangementOrder.ArrangementOrderEnum.ShieldWall || order == ArrangementOrder.ArrangementOrderEnum.Square || order == ArrangementOrder.ArrangementOrderEnum.Circle;
        }

        // ---- Going on ----

        public static void Tick(Mission mission, float dt)
        {
            if (!ReferenceEquals(mission, _mission)) { Reset(); _mission = mission; }
            if (!Features.Grapple) { if (Pairs.Count > 0) ReleaseAll("switched off"); return; }
            try
            {
                Consider(mission, dt);
                for (int i = Pairs.Count - 1; i >= 0; i--) if (i < Pairs.Count)
                {
                    Pair pair = Pairs[i];
                    try { Step(mission, pair, dt); }
                    // These two let go of each other; everyone else's hold goes on.
                    catch (Exception e) { Release(pair); Features.Skip("holds", pair.Seizer.Agent.Index, e); Features.Skip("grabs", pair.Seizer.Agent.Index, e); }
                }
                Bar(mission);
                _keys.Grapple = _keys.Parry = _keys.Blow = _keys.Stab = _keys.Takedown = false;
            }
            catch (Exception e) { TurnOff(e); }
        }

        private static void Step(Mission mission, Pair pair, float dt)
        {
            if (pair.Contest != null)
            {
                if (!Features.Contest) { Release(pair); TestLog.Write("hold over: the newer hold was switched off"); return; }
                StepContest(mission, pair);
                return;
            }
            float now = mission.CurrentTime;
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            bool there = a.IsActive() && b.IsActive();
            float gap = there ? Gap(a, b) : 99f;
            GrappleInput seizer = Input(mission, pair, pair.Seizer, now), held = Input(mission, pair, pair.Held, now);
            GrapplePhase before = pair.Rules.Phase;
            bool noRoom = now - pair.BlockedSince >= Tuning.HoldNoRoom;
            float facing = there ? Facing(a, b) : 0f;
            GrappleOutput o = pair.Rules.Step(seizer, held, gap, facing, noRoom, now, dt);
            if (o.End == GrappleEnd.Missed && before == GrapplePhase.Reach)
                Tell(pair, (a.IsMainAgent ? "you miss " : Name(a) + " misses ") + Name(b) + ": " + (gap > Tuning.GrabReach ? "he got away, " + gap.ToString("0.0") + " m" : "he got past the hands"));

            if (before == GrapplePhase.Reach && pair.Rules.Closed) Close(pair, gap, now);
            if (before == GrapplePhase.Counter && o.Phase == GrapplePhase.Hold) { pair.WasHeld = true; pair.HeldSince = now; }
            Settle(pair, pair.Seizer, o.SeizerBlow, now);
            Settle(pair, pair.Held, o.HeldBlow, now);
            // A blow may have killed one of them; then everything is over already.
            if (!Pairs.Contains(pair)) return;
            if (o.SeizerDisarmed) Disarm(pair, pair.Seizer);
            if (o.HeldDisarmed) Disarm(pair, pair.Held);
            if (o.Phase == GrapplePhase.Over) { End(pair, o, now); return; }
            if (pair.Rules.Closed) KeepTogether(mission, pair, o.Along, gap);
            if (pair.Rules.Phase == GrapplePhase.Hold && before == GrapplePhase.Counter && Features.Contest) BeginContest(pair, now);
        }

        private static GrappleInput Input(Mission mission, Pair pair, Man man, float now)
        {
            Agent agent = man.Agent;
            var input = new GrappleInput { Gone = IsGone(man), Struck = man.Struck, Roll = MBRandom.RandomFloat };
            man.Struck = false;
            if (input.Gone) return input;
            bool holds = pair.Rules.Phase == GrapplePhase.Hold;
            input.Busy = !pair.Rules.Closed && Busy(agent, now);
            if (agent.IsMainAgent)
            {
                input.Counter = !man.Seizer && _keys.Grapple;
                input.Parry = _keys.Parry;
                input.BlowSide = _keys.BlowSide;
                input.GuardSide = _keys.GuardSide;
                input.GuardByHand = Choices.Guard == GuardTurns.Player;
                if (holds) input.Act = HoldKeys.Act(_keys.Grapple && man.Seizer, _keys.Space, _keys.Blow, _keys.Forward, _keys.Back);
                return input;
            }

            Agent other = pair.Other(man).Agent;
            float skill = Fighter.SkillOf(agent, Fighter.WeaponOf(agent));
            if (!man.Seizer && !holds)
                input.Counter = man.Mind.Counters(skill, pair.Rules.Closed || (!input.Busy && Facing(agent, other) > 0f), MBRandom.RandomFloat, pair.Rules.Closes, now);
            if (!holds) return input;
            input.Parry = man.Mind.Parries(skill, pair.Rules.LandsAt(!man.Seizer), MBRandom.RandomFloat, now);
            input.BlowSide = (Side)(MBRandom.RandomInt(3) == 0 ? (int)Side.Up : MBRandom.RandomInt(2) == 0 ? (int)Side.Left : (int)Side.Right);
            if (man.Wish.HasValue)
            {
                input.Act = SoldierGrab.Allowed(man.Wish.Value, man.Wish == HoldAct.Throw && SpentByThrow(mission, agent, other));
                if (input.Act == HoldAct.Throw) man.Wish = HoldAct.None;
            }
            else if (!_led) input.Act = SoldierGrab.Act(man.Seizer, Moment(mission, agent, other, pair.Rules.ThrowChance(man.Seizer)));
            // Battle AI gets a moment to say what it wants.
            else if (now - pair.HeldSince > WishWait) input.Act = HeldSoldier.Act(HoldAct.None, man.Seizer, ShareOf(agent));
            return input;
        }

        private const float WishWait = 0.6f;

        /// <summary>Dead, down, mounted, swimming, running away, or with another weapon in his hand.</summary>
        private static bool IsGone(Man man)
        {
            Agent agent = man.Agent;
            return !agent.IsActive() || !QuickStep.OnFeet(agent) || agent.IsRunningAway || (agent.IsAIControlled && agent.IsRetreating())
                || (agent.IsMainAgent && !PlayerControls.On) || (!man.Disarmed && agent.GetPrimaryWieldedItemIndex() != man.Weapon);
        }

        private static void Close(Pair pair, float gap, float now)
        {
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            pair.Along = (b.Position - a.Position).AsVec2.Normalized();
            pair.Apart = Math.Max(HoldLeast, Math.Min(HoldFurthest, gap));
            pair.Middle = (a.Position.AsVec2 + b.Position.AsVec2) * 0.5f;
            pair.HeldSince = now;
            Bound[b.Index] = Flags.None;
            Tell(pair, Name(a) + (a.IsMainAgent ? " have hold of " : " has hold of ") + Name(b) + (b.IsMainAgent ? ": C now to slip out" : ""));
        }

        /// <summary>Metres from middle to middle in a hold.</summary>
        private const float HoldLeast = 1.15f, HoldFurthest = 1.25f;

        /// <summary>
        /// The game keeps a man who works a machine on a place and a facing in this way, the player too. Whether that still holds when the place
        /// moves, only the game can show: the log has how far off they were.
        /// </summary>
        private static void KeepTogether(Mission mission, Pair pair, float along, float gap)
        {
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            Vec2 half = pair.Along * (pair.Apart * 0.5f), here = pair.Middle, next = here + pair.Along * along;
            if (along != 0f)
            {
                Agent gives = along > 0f ? b : a;
                Vec2 place = along > 0f ? next + half : next - half;
                float ground = mission.Scene.GetGroundHeightAtPosition(place.ToVec3(gives.Position.z) + Vec3.Up * Tuning.StepClimb);
                bool steep = Math.Abs(ground - gives.Position.z) > Tuning.StepClimb;
                if (steep || !gives.CanMoveDirectlyToPosition(place))
                {
                    // They stand still meanwhile.
                    if (float.IsNaN(pair.BlockedSince)) pair.BlockedSince = mission.CurrentTime;
                    pair.Blocked = steep ? "steep ground" : "the engine says he can't go there";
                }
                else
                {
                    pair.BlockedSince = float.NaN;
                    pair.Middle = next;
                    pair.Moved += along;
                }
            }
            Vec2 first = pair.Middle - half, second = pair.Middle + half;
            a.SetTargetPositionAndDirection(first, pair.Along.ToVec3());
            b.SetTargetPositionAndDirection(second, (-pair.Along).ToVec3());
            pair.LeastGap = Math.Min(pair.LeastGap, gap);
            pair.MostGap = Math.Max(pair.MostGap, gap);
            pair.Off = Math.Max(pair.Off, Math.Max((a.Position.AsVec2 - first).Length, (b.Position.AsVec2 - second).Length));
        }

        // ---- Blows ----

        /// <summary>How long we ask for an attack before it is let go, and how long after our moment the engine's hit may still come.</summary>
        private const float AskFor = 0.12f, HitWait = 0.5f;
        /// <summary>After so many of its attacks without any hit we stop waiting for the engine.</summary>
        private const int EngineTries = 3;

        /// <summary>
        /// Our rules say when a blow lands and whether it was parried. First we let the engine make the attack and do its own hit, with all of
        /// Damage's rules. When none comes, Damage does it through the contracts, if it offers that.
        /// </summary>
        private static void Settle(Pair pair, Man man, BlowResult result, float now)
        {
            int index = man.Agent.Index;
            float lands = pair.Rules.LandsAt(man.Seizer);
            if (!float.IsNaN(lands) && lands != man.Blow)
            {
                man.Blow = lands;
                man.AskUntil = now + AskFor;
                man.EngineHit = false;
                Men.StrikesInHold(man.Agent, pair.Rules.ForceOf(man.Seizer), now);
            }
            Side from = pair.Rules.BlowFrom(man.Seizer);
            Flags attack = AttackFrom(from);
            if (Bound.ContainsKey(index)) Bound[index] = now < man.AskUntil ? attack : Flags.None;

            if (result == BlowResult.Parried)
            {
                pair.Parried++;
                man.WaitUntil = float.NaN;
                // His weapon was caught: the engine's attack must not go on and hit.
                man.Agent.SetActionChannel(Fighter.UpperBody, ActionIndexCache.act_none, ignorePriority: true);
                if (man.EngineHit) TestLog.Write("hold: parried, but the engine's hit had come before");
                if (pair.HasPlayer) TestLog.Show((man.Agent.IsMainAgent ? "he parries you" : "you parry") + (from == Side.None ? "" : " (from his " + from + ")"));
            }
            else if (result == BlowResult.Lands && !man.EngineHit)
            {
                if (_engineHits == 0 && _engineMisses >= EngineTries) Deliver(pair, man, from != Side.None);
                else man.WaitUntil = now + HitWait;
            }
            if (now > man.WaitUntil)
            {
                man.WaitUntil = float.NaN;
                _engineMisses++;
                Deliver(pair, man, from != Side.None);
            }
        }

        private static Flags AttackFrom(Side from) =>
            from == Side.Left ? Flags.AttackLeft : from == Side.Right ? Flags.AttackRight : from == Side.Up ? Flags.AttackUp : Flags.AttackDown;

        private static void Deliver(Pair pair, Man man, bool swing)
        {
            bool done = false;
            _delivering = true;
            try { done = Hooks.HoldBlow != null && Hooks.HoldBlow(pair.Other(man).Agent.Index, man.Agent.Index, swing); }
            finally { _delivering = false; }
            if (done) pair.OtherHits++; else pair.Lost++;
        }

        /// <summary>Somebody was hurt by a hit of the engine.</summary>
        public static void Hit(Agent victim, Agent attacker)
        {
            Pair pair = PairOf(victim.Index);
            if (pair == null) return;
            Man by = attacker == null ? null : pair.Of(attacker.Index);
            if (by == null) { pair.Of(victim.Index).Struck = true; return; }
            if (_delivering || !pair.Rules.Closed || by.EngineHit) return;
            by.EngineHit = true;
            by.WaitUntil = float.NaN;
            _engineHits++;
            pair.EngineHits++;
        }

        /// <summary>A push made him stagger, so his hands miss.</summary>
        public static void Pushed(Agent victim)
        {
            Pair pair = PairOf(victim.Index);
            if (pair != null) pair.Of(victim.Index).Struck = true;
        }

        private static void Disarm(Pair pair, Man man)
        {
            EquipmentIndex index = man.Agent.GetPrimaryWieldedItemIndex();
            man.Disarmed = true;
            if (index == EquipmentIndex.None) return;
            man.Agent.DropItem(index);
            Agent winner = pair.Other(man).Agent;
            Tell(pair, man.Agent.IsMainAgent ? "you lose your weapon" : Name(man.Agent) + " loses his weapon");
            Action<int, int> listeners = Disarmed;
            if (listeners == null) return;
            foreach (Action<int, int> listener in listeners.GetInvocationList().Cast<Action<int, int>>())
                try { listener(man.Agent.Index, winner.Index); }
                catch (Exception e) { TestLog.Error(e); }
        }

        /// <summary>At most two soldiers strike at a man in a hold, those who came first.</summary>
        private static void Bar(Mission mission)
        {
            HashSet<int> barred = null;
            foreach (Pair pair in Pairs)
            {
                if (!pair.Rules.Closed) continue;
                foreach (Man man in new[] { pair.Seizer, pair.Held })
                {
                    FindNear(mission, man.Agent, BarWithin);
                    // Someone who only watches from the ring takes nobody's turn.
                    man.Strikers.RemoveAll(s => !Near.Any(n => n.Index == s && Aims(n, man.Agent) && SoldierGuards.Attacks(n, man.Agent, mission.CurrentTime)));
                    foreach (Agent other in Near)
                    {
                        if (!Aims(other, man.Agent) || pair.Of(other.Index) != null || man.Strikers.Contains(other.Index) || !SoldierGuards.Attacks(other, man.Agent, mission.CurrentTime)) continue;
                        if (ThirdMan.MayStrike(man.Agent.IsMainAgent, man.Strikers.Count)) man.Strikers.Add(other.Index);
                        else (barred ??= new HashSet<int>()).Add(other.Index);
                    }
                }
            }
            if (barred != null || _barred.Count > 0) _barred = barred ?? new HashSet<int>();
        }

        private const float BarWithin = 5f;

        private static bool Aims(Agent soldier, Agent at) => soldier.IsAIControlled && ReferenceEquals(soldier.GetTargetAgent(), at);

        // ---- The end ----

        private static void End(Pair pair, in GrappleOutput o, float now)
        {
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            if (o.End == GrappleEnd.GrabParried && b.IsMainAgent) PlayerControls.Parry.Cancel();
            Release(pair);
            Rests.Over(a.Index, b.Index, pair.WasHeld, now);
            Tell(pair, "grapple over: " + o.End + " after " + (now - pair.Began).ToString("0.0") + " s; " + Name(a) + ": " + o.Seizer + ", " + Name(b) + ": " + o.Held);
            if (pair.MostGap > 0f)
                TestLog.Write("  they stood " + pair.LeastGap.ToString("0.00") + " to " + pair.MostGap.ToString("0.00") + " m apart (meant " + pair.Apart.ToString("0.00") + "), at most "
                    + pair.Off.ToString("0.00") + " m off their places, and moved " + pair.Moved.ToString("0.0") + " m; blows: " + pair.EngineHits + " by the engine, "
                    + pair.OtherHits + " by Damage, " + pair.Lost + " that nobody carried out, " + pair.Parried + " parried" + (pair.Blocked == null ? "" : "; in the way: " + pair.Blocked) + "; free again: " + Free(a) + ", " + Free(b));
            Vec2 apart = (b.Position - a.Position).AsVec2.Normalized();
            Carry(o.Seizer, a, b, -apart, now);
            Carry(o.Held, b, a, apart, now);
        }

        private static string Free(Agent agent) => agent.IsActive() ? agent.MovementLockedState == AgentMovementLockedState.None ? "yes" : "NO" : "gone";

        private static void Carry(After what, Agent agent, Agent other, Vec2 away, float now)
        {
            if (what == After.Free || !agent.IsActive()) return;
            if (what == After.Open)
            {
                if (agent.IsMainAgent) Committing.Open(now, Tuning.GrabOpening);
                Men.Opens(agent.Index, Tuning.GrabOpening, now);
                return;
            }
            if (what == After.KnockDown && (Hooks.KnockDown?.Invoke(agent.Index, other.Index, Tuning.ThrowDownTime, true) ?? false)) return;
            Pushing.Stagger(agent, away, what == After.KnockDown ? 3 : 2);
            Men.Staggers(agent.Index, Tuning.StruckTime, now);
        }

        /// <summary>Gives both men back to themselves, whatever state they are in.</summary>
        private static void Release(Pair pair)
        {
            Pairs.Remove(pair);
            Lunge.Stop(pair.Seizer.Agent);
            foreach (Man man in new[] { pair.Seizer, pair.Held })
            {
                Bound.TryRemove(man.Agent.Index, out _);
                Contested.TryRemove(man.Agent.Index, out _);
                try { man.Pose.Clear(man.Agent); }
                catch (Exception e) { TestLog.Error(e); }
                try { man.Clip.Clear(man.Agent); }
                catch (Exception e) { TestLog.Error(e); }
                // Not touched unless we made him kneel.
                try { if (!float.IsNaN(pair.MountedAt) && man.Agent.IsActive()) man.Agent.SetCrouchMode(false); }
                catch (Exception e) { TestLog.Error(e); }
                try { if (man.Agent.IsActive()) man.Agent.ClearTargetFrame(); }
                catch (Exception e) { TestLog.Error(e); }
            }
        }

        private static void ReleaseAll(string why)
        {
            while (Pairs.Count > 0) Release(Pairs[Pairs.Count - 1]);
            Bound.Clear();
            Contested.Clear();
            _barred = new HashSet<int>();
            _keys = default;
            TestLog.Write("grapples: everyone let go, " + why);
        }

        private static void TurnOff(Exception e)
        {
            ReleaseAll("after an error");
            Features.TurnOff(ref Features.Grapples, "grappling", e);
        }

        /// <summary>He died or left the field. The other one is free at once.</summary>
        public static void Forget(Agent agent)
        {
            Pair pair = PairOf(agent.Index);
            if (pair != null)
            {
                Release(pair);
                Agent other = pair.Other(pair.Of(agent.Index)).Agent;
                if (_mission != null) Rests.Over(pair.Seizer.Agent.Index, pair.Held.Agent.Index, pair.WasHeld, _mission.CurrentTime);
                TestLog.Write("grapple over: " + Name(agent) + " is gone; " + Name(other) + " free again: " + Free(other));
            }
            Rests.Forget(agent.Index);
            Stopped.Forget(agent.Index);
        }

        /// <summary>The battle is over; its men are no longer touched.</summary>
        public static void Reset()
        {
            Pairs.Clear();
            Bound.Clear();
            Contested.Clear();
            if (_byArmour > 0) TestLog.Write("grapples: " + _byArmour + " tries by soldiers whose blows didn't get through armour");
            _byArmour = 0;
            Rests.Clear();
            Stopped.Clear();
            _barred = new HashSet<int>();
            _keys = default;
            _turns = default;
            _led = false;
            _engineHits = _engineMisses = 0;
            _mission = null;
        }

        /// <summary>A blow by hand reached a man's body, and Damage said whether his armour stopped it. Main thread.</summary>
        public static void Told(Agent attacker, Agent victim, bool stopped)
        {
            if (Mission.Current != null) Stopped.Landed(attacker.Index, victim.Index, stopped, Mission.Current.CurrentTime);
        }

        // ---- Reading the men ----

        private static Pair PairOf(int agent)
        {
            foreach (Pair pair in Pairs) if (pair.Of(agent) != null) return pair;
            return null;
        }

        /// <summary>Active enemies on foot or not, into Near.</summary>
        private static void FindNear(Mission mission, Agent around, float within)
        {
            Near.Clear();
            var search = AgentProximityMap.BeginSearch(mission, around.Position.AsVec2, within);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent found = search.LastFoundAgent;
                if (found.IsHuman && found.IsActive() && found.IsEnemyOf(around)) Near.Add(found);
            }
        }

        /// <summary>An enemy near him draws back or strikes, and looks his way. Main thread.</summary>
        public static bool IsStruckAt(Mission mission, Agent man, float within)
        {
            FindNear(mission, man, within);
            foreach (Agent enemy in Near) if (Fighter.SwingOf(enemy) != Swing.None && Facing(enemy, man) > 0.5f) return true;
            return false;
        }

        private static bool Busy(Agent agent, float now) =>
            Fighter.SwingOf(agent) != Swing.None || agent.IsInBeingStruckAction || Committing.BusyUntil(agent.Index, now) > now || Men.IsOpen(agent.Index, now)
            || (agent.IsMainAgent && (QuickStep.Active || Committing.Busy(agent, now)));

        private static float Gap(Agent a, Agent b) => a.Position.Distance(b.Position);

        private static float Facing(Agent from, Agent to) => from.LookDirection.AsVec2.Normalized().DotProduct((to.Position - from.Position).AsVec2.Normalized());

        /// <summary>With everyone's breath kept, wounds count as strength; otherwise by Choices.Wounds.</summary>
        private static Wrestler Describe(Agent agent) =>
            new Wrestler(agent.GetTotalMass(), Fighter.AthleticsOf(agent), Fighter.SkillOf(agent, Fighter.WeaponOf(agent)),
                Fighter.WeaponOf(agent) == null ? default : Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent)), Fighter.CanStab(agent),
                Hooks.FitnessOf(agent.Index), soldier: !agent.IsMainAgent && !Features.Exhaustion);

        private static Breath BreathOf(Agent agent) =>
            Features.Exhaustion ? Men.BreathOf(agent) : agent.IsMainAgent ? new Breath() : HeldSoldier.StartingBreath(Hooks.FitnessOf(agent.Index), _mission.CurrentTime);

        private static float ShareOf(Agent agent) => Men.TryGetStamina(agent.Index, out float breath, out _, out _) ? breath : 1f;

        private static float ThrowChance(Agent a, Agent b) => Wrestling.ThrowChance(Describe(a), ShareOf(a), Describe(b), ShareOf(b));

        private static string Name(Agent agent) => agent.IsMainAgent ? "you" : agent.Name + " " + agent.Index;

        private static void Tell(Pair pair, string line) { if (pair.HasPlayer) TestLog.Show(line); else TestLog.Write(line); }
    }
}
