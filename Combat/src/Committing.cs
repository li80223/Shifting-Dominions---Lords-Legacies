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
    /// Holds everyone on foot to the attack he let go: his facing is frozen until it is over and he has recovered. The player's
    /// buttons are held by Controls, soldiers through the engine's callback for their input. No part of the game shows that
    /// callback, or the lock on the look direction, at work, so both are measured and written to the log.
    /// </summary>
    public static class Committing
    {
        private const Flags Defends = Flags.DefendMask | Flags.DefendBlock;
        private const Flags Turns = Flags.TurnLeft | Flags.TurnRight;
        private const Flags Aside = Flags.Backward | Flags.StrafeLeft | Flags.StrafeRight;
        private const Flags Steps = Flags.Forward | Aside;

        private sealed class Fight
        {
            public readonly Commitment Commitment = new Commitment();
            public Vec3 Facing;
            public Vec2 Body;
            public bool Stab;
            /// <summary>Stepped: our step carries him with this blow, so his own feet stay still.</summary>
            public volatile bool Held, Landed, Stepped, Bounced, TooNear;
            /// <summary>Until then his attack isn't pulled back far enough. Read by the engine's threads.</summary>
            public volatile float WindUpEnds;
            /// <summary>When he began this attack, and about when he can guard again after it.</summary>
            public volatile float Began = float.NegativeInfinity, BusyUntil = float.NegativeInfinity;
            public float Turned;
            /// <summary>He wants to let go; we have decided about the step; until when it holds the blow back.</summary>
            public volatile bool WantsOut, Decided;
            public volatile float WantedAt, StepEnds = float.NegativeInfinity;
            public float Step, StepBegan, GapBefore, GapLetGo, GapTouched, LetGoAt;
            public bool PlacedInBlow, KeptOff;
            public Agent StepsAt;
            public Flags Attack;
            /// <summary>Until then he begins no other attack: he took one back.</summary>
            public volatile float Rests = float.NegativeInfinity;
            /// <summary>Of ours: he takes this swing back, and guards on this side instead.</summary>
            public volatile bool Breaks;
            public float Planned;
            /// <summary>When his drawn weapon came down without a blow; NaN: it didn't.</summary>
            public float BackAt = float.NaN;
        }

        private static readonly ConcurrentDictionary<int, Fight> Fights = new ConcurrentDictionary<int, Fight>();
        /// <summary>Soldiers whose enemy is still too far for a swing that doesn't wait.</summary>
        private static readonly ConcurrentDictionary<int, bool> TooFar = new ConcurrentDictionary<int, bool>();
        /// <summary>Soldiers whose enemy lies on the ground, and the attack that goes down to him.</summary>
        private static readonly ConcurrentDictionary<int, Flags> Finishing = new ConcurrentDictionary<int, Flags>();
        private static int _back, _backByPlayer, _keptOff, _keptOffYou;
        private static bool _on;
        private static volatile float _openUntil;
        private static volatile bool _asked;
        private static bool _saidAsked, _saidTurned, _lookedWhoIsLast;

        // ---- Safe on any thread ----

        /// <summary>His attack reached somebody, or something that stopped it; then he is ready again sooner.</summary>
        /// <summary>Armour stopped his edge or point: it takes him longer to get over the blow.</summary>
        public static void Bounced(Agent attacker) { if (Fights.TryGetValue(attacker.Index, out Fight fight) && fight.Held) fight.Bounced = true; }

        public static void Landed(Agent attacker) { if (Fights.TryGetValue(attacker.Index, out Fight fight)) fight.Landed = true; }

        /// <summary>Seconds since he began the attack he is in. Without a wind-up we saw, long enough for anyone.</summary>
        public static float SeenFor(int attacker, float now) => Fights.TryGetValue(attacker, out Fight fight) ? now - fight.Began : float.PositiveInfinity;

        /// <summary>When he is done with his attack and the recovery. An estimate until the swing is over.</summary>
        public static float BusyUntil(int agent, float now) =>
            !Fights.TryGetValue(agent, out Fight fight) || !fight.Held ? float.NegativeInfinity : Math.Max(fight.BusyUntil, now + 0.05f);

        /// <summary>He can't begin an attack yet, but he can block and walk: he took one back, or a block in time stopped his last.</summary>
        public static bool Rests(int agent, float now) =>
            Features.Commit && (Fights.TryGetValue(agent, out Fight fight) && now < fight.Rests || Initiatives.Rests(agent, now));

        private static bool Stepping(Fight fight, float now) => fight.Step > 0f && now < fight.StepEnds && fight.Commitment.Phase == Phase.WindUp;

        // ---- The player, main thread ----

        /// <summary>His blow stays drawn: he steps first, or we haven't decided yet.</summary>
        public static bool StepHolds(Agent player, float now) => Features.Commit && Fights.TryGetValue(player.Index, out Fight fight)
            && fight.Commitment.Phase == Phase.WindUp && (!fight.Decided || now < fight.StepEnds);

        /// <summary>The player's blow goes as soon as it may.</summary>
        public static void LetsGo(Agent player, float now)
        {
            if (!Fights.TryGetValue(player.Index, out Fight fight) || fight.Commitment.Phase != Phase.WindUp) return;
            fight.WantsOut = true;
            DecideStep(player, fight, now);
        }

        /// <summary>The player missed a parry, or his guard was broken: until when he stands open. Any thread.</summary>
        public static float OpenUntil(float now) => Features.Commit && _openUntil - now <= Tuning.OpenMost ? _openUntil : float.NegativeInfinity;

        /// <summary>His blow is over and he isn't ready yet: until when.</summary>
        public static float RecoversUntil(int agent, float now) =>
            Fights.TryGetValue(agent, out Fight fight) && fight.Commitment.Phase == Phase.Recover ? Math.Max(fight.BusyUntil, now + 0.02f) : float.NegativeInfinity;

        /// <summary>He can do nothing but finish: in his own attack or its recovery, or after a parry that met nothing.</summary>
        public static bool Busy(Agent player, float now) => Features.Commit && (now < _openUntil || Frozen(player, out _));

        /// <summary>A parry that met nothing.</summary>
        public static void Open(float now) => Open(now, Choices.MissedParryOpens);

        /// <summary>He can do nothing for so long.</summary>
        public static void Open(float now, float seconds) { if (Features.Commit && (now + seconds > _openUntil || _openUntil - now > Tuning.OpenMost)) _openUntil = now + seconds; }

        /// <summary>His facing is frozen, and this is where it stays.</summary>
        public static bool Frozen(Agent agent, out Vec3 facing)
        {
            facing = default;
            if (!Features.Commit || !Fights.TryGetValue(agent.Index, out Fight fight) || !fight.Held) return false;
            facing = fight.Facing;
            return true;
        }

        /// <summary>After the game's controller: he may carry his attack forward, but not walk about with it.</summary>
        public static void HoldPlayer(Agent player)
        {
            bool steps = Features.Commit && Fights.TryGetValue(player.Index, out Fight blow) && Stepping(blow, Mission.Current?.CurrentTime ?? 0f);
            if (steps) StandStill(player);
            else if (Features.Commit && Fights.TryGetValue(player.Index, out Fight near) && near.TooNear)
            {
                Vec2 ahead = player.MovementInputVector;
                player.MovementFlags &= ~Flags.Forward;
                if (ahead.y > 0f) player.MovementInputVector = new Vec2(ahead.x, 0f);
            }
            if (!Frozen(player, out _)) return;
            Phase phase = Fights[player.Index].Commitment.Phase;
            Flags flags = player.MovementFlags;
            Events events = player.EventControlFlags;
            Vec2 input = player.MovementInputVector, wanted = input;
            Flags held = flags;
            Events heldEvents = events;
            Hold(phase, ref heldEvents, ref held, ref wanted, Fights[player.Index].Stepped);
            if (held != flags) player.MovementFlags = held;
            if (heldEvents != events) player.EventControlFlags = heldEvents;
            if (wanted != input) player.MovementInputVector = wanted;
        }

        /// <summary>With an axe or a mace nobody walks closer during his swing than its head can still hit. Nothing pushes him back.</summary>
        private static bool TooNear(Agent man, Fight fight)
        {
            if (fight.Commitment.Phase != Phase.WindUp && fight.Commitment.Phase != Phase.Release) return false;
            Agent enemy = man.IsMainAgent ? PlayerControls.Facing : man.GetTargetAgent();
            if (enemy == null || !enemy.IsActive() || !enemy.IsHuman || enemy.MountAgent != null || Hooks.IsDown(enemy.Index)) return false;
            Weapon weapon = Fighter.Describe(man.WieldedWeapon, Fighter.WeaponOf(man));
            Vec2 to = enemy.Position.AsVec2 - man.Position.AsVec2;
            float gap = to.Normalize();
            bool near = Vec2.DotProduct(man.LookDirection.AsVec2.Normalized(), to) >= Tuning.GrabFacing && StepIn.Holds(gap, Vec2.DotProduct(man.Velocity.AsVec2, to), weapon.LengthM, weapon.Head);
            if (near && !fight.KeptOff) { fight.KeptOff = true; if (man.IsMainAgent) _keptOffYou++; else _keptOff++; }
            return near;
        }

        private static void StandStill(Agent player)
        {
            Flags flags = player.MovementFlags, still = flags & ~(Flags.Forward | Aside);
            if (still != flags) player.MovementFlags = still;
            if (player.MovementInputVector.Length > 0f) player.MovementInputVector = Vec2.Zero;
        }

        // ---- Everyone, main thread ----

        /// <summary>A soldier appears. Whether the engine asks the component is switched on with the features that need it.</summary>
        public static void Built(Agent agent)
        {
            if (!agent.IsHuman) return;
            agent.AddComponent(new Reins(agent));
            if (Features.Commit || Features.Grapple || Features.SeizeRider || Features.OwnBlock || Features.Pace || Features.Aim) agent.SetHasOnAiInputSetCallback(true);
        }

        public static void Tick(Mission mission)
        {
            try { TickAll(mission); }
            catch (Exception e)
            {
                Features.TurnOff(ref Features.Commitment, "committing to attacks", e);
                if (!Features.Commit) Switch(mission);
            }
        }

        private static void TickAll(Mission mission)
        {
            if (_on != Features.Commit) Switch(mission);
            if (!_on) return;
            float now = mission.CurrentTime;
            foreach (Agent agent in mission.Agents)
                if (agent.IsHuman && agent.IsActive() && !Features.LeavesOut("committing to attacks", agent.Index))
                    try
                    {
                        See(agent, now);
                        if (Choices.SwingsGo && !agent.IsMainAgent) Judge(agent, now);
                        if (!_lookedWhoIsLast && !agent.IsMainAgent) LookWhoIsLast(agent);
                    }
                    catch (Exception e)
                    {
                        Features.Skip("committing to attacks", agent.Index, e);
                        // Nobody stays frozen in a blow that we no longer follow.
                        if (Features.LeavesOut("committing to attacks", agent.Index)) Forget(agent);
                    }
            if (_asked && !_saidAsked)
            {
                _saidAsked = true;
                TestLog.Write("commitment: the engine asks us about the soldiers' input");
            }
        }

        /// <summary>
        /// The engine asks a soldier's components in the order they were added, which is the order of the modules. Whoever comes after us can
        /// put back a step that we took away: while he recovers, stands open, or reaches for someone.
        /// </summary>
        private static void LookWhoIsLast(Agent soldier)
        {
            _lookedWhoIsLast = true;
            string after = After(soldier.Components);
            if (after == "") TestLog.Write("load order: Combat has the last word on the soldiers' steps");
            else TestLog.Show("load order: " + after + " changes the soldiers' steps after Combat; put Overhaul Combat below it in the launcher");
        }

        /// <summary>The modules whose word on a soldier's input comes after ours. Empty: none.</summary>
        public static string After(IEnumerable<AgentComponent> components)
        {
            string after = "";
            bool ours = false;
            foreach (AgentComponent component in components)
            {
                if (component is Reins) { ours = true; after = ""; }
                else if (ours && component.GetType().GetMethod(nameof(AgentComponent.OnAIInputSet)).DeclaringType != typeof(AgentComponent))
                    after += (after == "" ? "" : ", ") + component.GetType().Assembly.GetName().Name;
            }
            return after;
        }

        /// <summary>Would a swing that he begins now find his enemy in reach? Gates and walls he is sent against are always near enough.</summary>
        private static void Judge(Agent agent, float now)
        {
            Agent enemy = Fighter.HasMeleeInHand(agent) ? agent.GetTargetAgent() : null;
            bool far = false, down = enemy != null && enemy.IsActive() && agent.MountAgent == null && Hooks.IsDown(enemy.Index);
            if (down) Finishing[agent.Index] = Fighter.CanStab(agent) ? Flags.AttackDown : Flags.AttackUp; else Finishing.TryRemove(agent.Index, out _);
            if (enemy != null && enemy.IsActive() && (agent.GetScriptedCombatFlags() & (Agent.AISpecialCombatModeFlags.AttackEntity | Agent.AISpecialCombatModeFlags.SurroundAttackEntity)) == 0)
            {
                bool rides = agent.MountAgent != null;
                Vec2 to = enemy.Position.AsVec2 - agent.Position.AsVec2;
                float gap = to.Normalize();
                // A rider far off is no fight yet, and what he strikes at is something else.
                if (gap > Tuning.StepInLooks && !rides && enemy.MountAgent != null && agent.Velocity.AsVec2.Length < 0.5f) gap = 0f;
                if (gap > Tuning.StepInLeast)
                {
                    Vec2 mine = rides ? agent.MountAgent.Velocity.AsVec2 : agent.Velocity.AsVec2, his = enemy.MountAgent != null ? enemy.MountAgent.Velocity.AsVec2 : enemy.Velocity.AsVec2;
                    Weapon weapon = Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent));
                    far = !OneSwing.Begins(gap, down ? Math.Max(StepIn.EndsAtDown(weapon.LengthM), StepIn.ReachDown(weapon.LengthM)) : StepIn.Reach(weapon.LengthM), Vec2.DotProduct(mine - his, to), WindUpFor(agent, false, now), rides || !Features.Steps ? 0f : StepIn.Most(Men.TiredOf(agent)), rides, Men.SwingSpeedOf(agent));
                }
            }
            if (far) TooFar[agent.Index] = true; else TooFar.TryRemove(agent.Index, out _);
        }

        /// <summary>He drew his weapon back and let it down again, and nobody made him.</summary>
        private static void Back(Agent agent, Fight fight, float now)
        {
            if (float.IsNaN(fight.BackAt)) return;
            fight.BackAt = float.NaN;
            if (Grappling.Binds(agent.Index)) return;
            if (agent.IsMainAgent) _backByPlayer++; else _back++;
            Men.TakesBack(agent, now);
        }

        /// <summary>May run twice in a tick; the player's controls need it before they decide.</summary>
        public static void See(Agent agent, float now)
        {
            if (!Features.Commit) return;
            // Riders keep the game's way: their facing also steers the horse.
            bool counts = agent.MountAgent == null && Fighter.HasMeleeInHand(agent) && (!agent.IsMainAgent || PlayerControls.On);
            Swing swing = counts ? Fighter.SwingOf(agent) : Swing.None;
            if (agent.MountAgent != null) RiderSwings.See(agent, now);
            if (agent.MountAgent != null && !agent.IsMainAgent) RiderPays(agent, now);
            if (!Fights.TryGetValue(agent.Index, out Fight fight))
            {
                if (swing == Swing.None) return;
                Fights[agent.Index] = fight = new Fight();
            }
            if (fight.Commitment.Phase == Phase.Free && swing == Swing.None && counts && !agent.IsInBeingStruckAction)
            {
                if (now - fight.BackAt >= OneSwing.Sure) Back(agent, fight, now);
                return;
            }
            // Being struck is worse than any recovery, and must not be added to one.
            if (!counts || agent.IsInBeingStruckAction)
            {
                if (fight.Commitment.Phase == Phase.WindUp) Drawn(agent, fight, now, 2);
                if (fight.Commitment.Phase == Phase.Release && !fight.Landed) Blows.End(agent.Index, -1, BlowEnding.Missed);
                EndStep(agent, fight, now);
                fight.BackAt = float.NaN;
                fight.Commitment.Reset();
                LetGo(agent, fight);
                return;
            }
            if (fight.Landed)
            {
                fight.Commitment.Landed();
                if (fight.Bounced) fight.Commitment.Bounced = Choices.BounceRecovers;
                if (float.IsNaN(fight.GapTouched)) fight.GapTouched = Gap(agent, fight.StepsAt);
            }
            float before = fight.Commitment.For(now);
            Phase was = fight.Commitment.Phase;
            if (fight.Commitment.See(swing, now)) Changed(agent, fight, now, before);
            if (Choices.SwingsGo && was == Phase.WindUp && fight.Commitment.Phase == Phase.Free) { fight.BackAt = now; fight.Rests = Math.Max(fight.Rests, now + OneSwing.TakenBackRests); }
            if (was == Phase.WindUp && fight.Commitment.Phase != Phase.WindUp) Drawn(agent, fight, now, fight.Commitment.Phase == Phase.Release ? 0 : 1);
            if (Choices.SwingsGo && !agent.IsMainAgent && fight.Commitment.Phase == Phase.WindUp && !fight.Breaks && now < fight.WindUpEnds && SoldierGuards.Breaks(agent, now, out string why))
            {
                fight.Breaks = true;
                if (_told++ < 300) TestLog.Write(agent.Index + " takes his swing back after " + (now - fight.Began).ToString("0.00") + " s: " + why);
            }
            if (fight.Commitment.Phase == Phase.WindUp) DecideStep(agent, fight, now);
            if (fight.Held) KeepFacing(agent, fight);
            fight.TooNear = TooNear(agent, fight);
        }

        /// <summary>
        /// The step comes before the blow is let go, as late as the wind-up allows, and the blow waits for its end. In 0.10.0 it came with the
        /// release, and none of the seven blows with one touched anybody: the engine seems to lose a weapon whose owner we place anew.
        /// </summary>
        private static void DecideStep(Agent agent, Fight fight, float now)
        {
            if (fight.Decided || !fight.WantsOut || !StepIn.Decides(fight.WindUpEnds, now)) return;
            fight.Step = StepAttacks.Begin(agent, now, out Agent enemy);
            if (fight.Step > 0f)
            {
                fight.StepsAt = enemy;
                fight.StepBegan = now;
                fight.GapBefore = Gap(agent, enemy);
                fight.StepEnds = now + StepIn.Takes;
                fight.WindUpEnds = Math.Max(fight.WindUpEnds, fight.StepEnds);
            }
            fight.Decided = true;
        }

        private static readonly DrawTally Draws = new DrawTally();
        private static int _told, _toldDraws;

        /// <summary>His weapon was drawn and isn't any more. Each soldier's goes into the log.</summary>
        /// <param name="how">As in DrawTally.</param>
        private static void Drawn(Agent agent, Fight fight, float now, int how)
        {
            if (agent.IsMainAgent || !Choices.SwingsGo) return;
            float took = now - fight.Began, planned = Math.Max(fight.Planned, fight.WindUpEnds - fight.Began);
            Draws.Add(planned, took, how);
            if (_toldDraws++ < 1500) TestLog.Write("wind-up of " + agent.Index + ": " + took.ToString("0.00") + " s, planned " + planned.ToString("0.00") + ", " + (how == 0 ? "went" : how == 1 ? "TAKEN BACK" : "struck or let go")
                + (took - planned > DrawTally.Late ? ", HELD TOO LONG" : ""));
        }

        private static float Gap(Agent agent, Agent other) => other == null ? float.NaN : (other.Position.AsVec2 - agent.Position.AsVec2).Length;

        /// <summary>He was hit or changed his mind: a step under way ends with the blow it was for.</summary>
        private static void EndStep(Agent agent, Fight fight, float now)
        {
            if (Stepping(fight, now)) Lunge.Halt(agent.Index);
            fight.Step = 0f;
            fight.StepEnds = float.NegativeInfinity;
        }

        /// <summary>The blow is over: what came of it, and why it touched nobody.</summary>
        private static void TellStep(Agent agent, Fight fight, float now)
        {
            bool stepped = fight.Step > 0f;
            StepAttacks.Ended(stepped, fight.Landed);
            Agent enemy = fight.StepsAt;
            if (!stepped || enemy == null || !agent.IsMainAgent && !enemy.IsMainAgent) return;
            float gap = Gap(agent, enemy);
            Vec2 to = (enemy.Position.AsVec2 - agent.Position.AsVec2).Normalized();
            float facing = Vec2.DotProduct(agent.LookDirection.AsVec2.Normalized(), to);
            TestLog.Write("blow with a step, " + (agent.IsMainAgent ? "yours" : "his") + ": step begun " + (fight.LetGoAt - fight.StepBegan).ToString("0.00") + " s and planned to end "
                + (fight.LetGoAt - (fight.StepBegan + Tuning.StepInTime)).ToString("0.00") + " s before letting go; " + fight.GapBefore.ToString("0.00") + " m before it, "
                + fight.GapLetGo.ToString("0.00") + " at letting go, " + (fight.Landed ? fight.GapTouched.ToString("0.00") + " at the contact: TOUCHED"
                    : gap.ToString("0.00") + " at the end: nothing, " + StepIn.WhyNothing(gap, Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent)).LengthM, facing, fight.PlacedInBlow)));
        }

        /// <summary>A rider isn't held to his blow, but it costs him the same as everyone.</summary>
        private static void RiderPays(Agent rider, float now)
        {
            bool strikes = Fighter.HasMeleeInHand(rider) && Fighter.SwingOf(rider) == Swing.Release;
            if (!strikes) { RidersStriking.Remove(rider.Index); return; }
            if (RidersStriking.Add(rider.Index)) Men.Strikes(rider, Fighter.IsStab(rider, rider.GetCurrentActionDirection(Fighter.UpperBody)), now);
        }

        private static readonly HashSet<int> RidersStriking = new HashSet<int>();

        private static void Changed(Agent agent, Fight fight, float now, float before)
        {
            switch (fight.Commitment.Phase)
            {
                case Phase.WindUp:
                    LetGo(agent, fight);
                    Back(agent, fight, now);
                    fight.Began = now;
                    fight.PlacedInBlow = fight.KeptOff = false;
                    // A swing that goes by itself means to go from the start.
                    fight.WantsOut = Choices.SwingsGo;
                    fight.WantedAt = now;
                    Agent.UsageDirection from = agent.GetCurrentActionDirection(Fighter.UpperBody);
                    fight.Attack = FlagOf(from);
                    fight.Decided = !Features.Steps;
                    fight.Step = 0f;
                    fight.StepEnds = float.NegativeInfinity;
                    fight.StepsAt = null;
                    fight.GapTouched = float.NaN;
                    fight.WindUpEnds = now + WindUpFor(agent, Fighter.IsStab(agent, from), now);
                    fight.Planned = fight.WindUpEnds - now;
                    fight.Breaks = false;
                    TimedBlocks.GiveUp(agent, now);
                    if (!agent.IsMainAgent) SoldierGuards.Strikes(agent, now);
                    break;
                case Phase.Release:
                    fight.BackAt = float.NaN;
                    fight.Rests = float.NegativeInfinity;
                    fight.Stab = Fighter.IsStab(agent, agent.GetCurrentActionDirection(Fighter.UpperBody));
                    fight.Commitment.Recovery = RecoveryOf(agent, fight.Stab) * Exhaustion.Recovery(Men.TiredOf(agent)) * TimedBlocks.Recovery(agent, fight.Stab);
                    fight.Landed = fight.Bounced = false;
                    fight.Commitment.Bounced = 0f;
                    fight.Facing = agent.LookDirection;
                    fight.Body = agent.GetMovementDirection();
                    fight.Turned = 0f;
                    fight.Held = true;
                    agent.IsLookDirectionLocked = true;
                    // The player pays in PlayerControls.
                    if (!agent.IsMainAgent) Men.Strikes(agent, fight.Stab, now);
                    Blows.Released(agent, now);
                    StepAttacks.Released(agent);
                    fight.LetGoAt = now;
                    fight.GapLetGo = Gap(agent, fight.StepsAt);
                    // The engine didn't wait: rather a short step than a lost blow.
                    fight.PlacedInBlow = fight.Step > 0f && Lunge.Carries(agent.Index);
                    if (fight.PlacedInBlow) Lunge.Halt(agent.Index);
                    fight.Stepped = fight.Step > 0f;
                    fight.Commitment.Stretched = fight.Step * Tuning.StepInMiss;
                    float open = Tuning.ReleaseUsual / Men.SwingSpeedOf(agent) + fight.Commitment.RecoversIn(false);
                    fight.BusyUntil = now + open;
                    Men.Tell(agent.Index, open);
                    break;
                case Phase.Recover:
                    float left = fight.Commitment.RecoversIn(fight.Landed);
                    fight.BusyUntil = now + left;
                    TellStep(agent, fight, now);
                    // It met nothing: now is the moment.
                    if (!fight.Landed) { Men.Took(agent, before); Men.Tell(agent.Index, left); Blows.End(agent.Index, -1, BlowEnding.Missed); }
                    if (agent.IsMainAgent || ReferenceEquals(agent.GetTargetAgent(), Agent.Main)) Tell(agent, fight, before);
                    break;
                default:
                    EndStep(agent, fight, now);
                    LetGo(agent, fight);
                    break;
            }
        }

        private static void Tell(Agent agent, Fight fight, float took)
        {
            string line = (fight.Stab ? "stab" : "swing") + (fight.Bounced ? " came back off armour" : fight.Landed ? " landed" : " met nothing") + " (" + took.ToString("0.00") + " s from release to end), recovers for "
                + fight.Commitment.RecoversIn(fight.Landed).ToString("0.00") + " s; the engine turned his look by "
                + Degrees(fight.Turned) + " and his body by " + Degrees(Math.Abs(agent.GetMovementDirection().AngleBetween(fight.Body)));
            if (fight.Landed) TestLog.Write((agent.IsMainAgent ? "your " : "his ") + line);
            else TestLog.Show((agent.IsMainAgent ? "your " : "his ") + line);
        }

        private static string Degrees(float radians) => (radians * 57.29578f).ToString("0") + " degrees";

        /// <summary>The engine's lock may not hold everyone; then we put his look back ourselves.</summary>
        private static void KeepFacing(Agent agent, Fight fight)
        {
            float turned = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Vec3.DotProduct(agent.LookDirection, fight.Facing))));
            fight.Turned = Math.Max(fight.Turned, turned);
            if (turned < Tuning.FacingSlack) return;
            agent.LookDirection = fight.Facing;
            if (_saidTurned || agent.IsMainAgent) return;
            _saidTurned = true;
            TestLog.Write("commitment: the engine's lock doesn't hold a soldier's look; we put it back each tick");
        }

        private static void LetGo(Agent agent, Fight fight)
        {
            if (!fight.Held) return;
            fight.Held = false;
            agent.IsLookDirectionLocked = false;
        }

        /// <summary>The callback is only ever switched on: other modules may rely on it, and our part of it falls silent by itself.</summary>
        private static void Switch(Mission mission)
        {
            _on = Features.Commit;
            foreach (Agent agent in mission.Agents)
            {
                if (!agent.IsHuman || !agent.IsActive()) continue;
                if (_on) agent.SetHasOnAiInputSetCallback(true);
                else if (Fights.TryGetValue(agent.Index, out Fight fight)) LetGo(agent, fight);
            }
            if (!_on) { Fights.Clear(); TooFar.Clear(); Finishing.Clear(); RiderSwings.Reset(); }
        }

        public static float WindUpOf(Agent agent, bool stab) =>
            AttackSpeed.WindUp(Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent)), stab, Fighter.SkillOf(agent, Fighter.WeaponOf(agent))) * Men.DragOf(agent) * Hooks.SkillTimes(agent.Index, true, stab);

        /// <summary>After a hit: weapon, skill and how tired he is. A miss takes RecoverMiss times as long.</summary>
        public static float RecoveryOf(Agent agent, bool stab) =>
            AttackSpeed.Recovery(Fighter.Describe(agent.WieldedWeapon, Fighter.WeaponOf(agent)), stab, Fighter.SkillOf(agent, Fighter.WeaponOf(agent))) * Men.DragOf(agent) * Hooks.SkillTimes(agent.Index, false, stab);

        /// <summary>His wind-up as it is now: skill and weapon, how hurried he is, how close the enemy stands.</summary>
        public static float WindUpFor(Agent agent, bool stab, float now) => WindUpOf(agent, stab) * Men.WindUpTimes(agent, now) * TimedBlocks.Draw(agent, stab);

        public static void Forget(Agent agent)
        {
            Fights.TryRemove(agent.Index, out _);
            TooFar.TryRemove(agent.Index, out _);
            Finishing.TryRemove(agent.Index, out _);
            RiderSwings.Forget(agent.Index);
        }

        /// <summary>Our controls stopped, but the battle goes on: nobody may stay frozen.</summary>
        public static void Release(Agent player)
        {
            _openUntil = 0f;
            if (player != null && player.IsActive() && Fights.TryRemove(player.Index, out Fight fight)) LetGo(player, fight);
        }

        /// <summary>The battle is over.</summary>
        public static void Reset()
        {
            if (_keptOff + _keptOffYou > 0) TestLog.Write("swings with an axe or a mace in which he would have walked too close: you " + _keptOffYou + ", soldiers " + _keptOff);
            _keptOff = _keptOffYou = 0;
            if (_back + _backByPlayer > 0) TestLog.Write("swings taken back in the wind-up: by you " + _backByPlayer + ", by soldiers on foot " + _back);
            _back = _backByPlayer = 0;
            string draws = Draws.ToString();
            if (draws != "") TestLog.Write("soldiers on foot, " + draws);
            Draws.Clear();
            _told = _toldDraws = 0;
            RiderSwings.Reset();
            TooFar.Clear();
            Finishing.Clear();
            Fights.Clear();
            RidersStriking.Clear();
            _on = _asked = _saidAsked = _saidTurned = _lookedWhoIsLast = false;
            _openUntil = 0f;
        }

        // ---- What input is left ----

        /// <summary>Frozen: no guard, no new attack, no turning. In the swing he may still go forward, in the recovery he stands.</summary>
        public static void Hold(Phase phase, ref Events events, ref Flags flags, ref Vec2 move, bool stands = false)
        {
            if (phase != Phase.Release && phase != Phase.Recover) return;
            events &= ~(Events.Kick | Events.Jump);
            flags &= ~(Flags.AttackMask | Defends | Turns | Aside);
            move.x = 0f;
            stands |= phase == Phase.Recover;
            move.y = stands ? 0f : Math.Max(0f, move.y);
            if (stands) flags &= ~Flags.Forward;
        }

        /// <summary>An attack let go before it was pulled back far enough stays drawn. A soldier who guards instead has changed his mind.</summary>
        public static Flags WindUp(Flags flags, Flags attack, bool early) =>
            early && (flags & (Flags.AttackMask | Defends)) == 0 ? flags | attack : flags;

        /// <summary>
        /// The same when swings go by themselves: drawn until the wind-up is over, on the side it began with, and then it goes, whatever he would rather
        /// do. Until 0.16.4 the engine's wish to guard still took a soldier's swing back, which looked like a feint.
        /// </summary>
        /// <param name="back">We have a reason of our own to take it back. The guard he shows instead is added by whoever asks.</param>
        public static Flags GoesByItself(Flags flags, Flags attack, bool early, bool back = false)
        {
            early &= !back;
            flags &= ~(Flags.AttackMask | Defends);
            return early ? flags | attack : flags;
        }

        /// <summary>The input that asks for this attack.</summary>
        public static Flags FlagOf(Agent.UsageDirection from) => from == Agent.UsageDirection.AttackLeft ? Flags.AttackLeft : from == Agent.UsageDirection.AttackRight ? Flags.AttackRight
            : from == Agent.UsageDirection.AttackDown ? Flags.AttackDown : Flags.AttackUp;

        /// <summary>A guard on its way to another side gets there first.</summary>
        public static Flags GuardGoesOn(Flags flags, Side to)
        {
            Flags side = to == Side.Left ? Flags.DefendLeft : to == Side.Right ? Flags.DefendRight : to == Side.Up ? Flags.DefendUp : to == Side.Down ? Flags.DefendDown : Flags.None;
            return side == Flags.None ? flags : (flags & ~(Flags.AttackMask | Flags.DefendMask)) | side;
        }

        /// <summary>Holds an AI soldier in melee or shooting stance to the reduced combat pace without double-slowing Battle AI.</summary>
        public static void StancePace(bool inStance, ref Flags flags, ref Vec2 move)
        {
            if (!inStance) return;
            bool byFlags = move.Length < 0.1f && (flags & Steps) != 0;
            float x = byFlags ? ((flags & Flags.StrafeRight) != 0 ? 1f : 0f) - ((flags & Flags.StrafeLeft) != 0 ? 1f : 0f) : move.x;
            float y = byFlags ? ((flags & Flags.Forward) != 0 ? 1f : 0f) - ((flags & Flags.Backward) != 0 ? 1f : 0f) : move.y;
            if (Math.Abs(x) < 0.01f && Math.Abs(y) < 0.01f) return;
            float bx = x, by = y;
            GuardedPace.Clamp(ref x, ref y);
            if (x == bx && y == by) return;
            move = new Vec2(x, y);
            if ((flags & Steps) != 0)
                flags = (flags & ~Steps) | (y > 0.1f ? Flags.Forward : y < -0.1f ? Flags.Backward : 0) | (x > 0.1f ? Flags.StrafeRight : x < -0.1f ? Flags.StrafeLeft : 0);
        }

        /// <summary>The engine shows us what a soldier wants to do, before he does it. Perhaps from several threads.</summary>
        private static void Stops(ref Flags flags, ref Vec2 move)
        {
            flags &= ~Flags.Forward;
            if (move.y > 0f) move.y = 0f;
        }

        private sealed class Reins : AgentComponent
        {
            public Reins(Agent agent) : base(agent) { }

            public override void OnAIInputSet(ref Events eventFlag, ref Flags movementFlag, ref Vec2 inputVector)
            {
                if (Agent.IsMainAgent || Grappling.Hold(Agent.Index, ref eventFlag, ref movementFlag, ref inputVector) || RiderSeizing.Hold(Agent.Index, ref eventFlag, ref movementFlag, ref inputVector) || !Features.Commit && !Features.OwnBlock && !Features.Pace) return;
                try
                {
                    _asked = true;
                    float now = Mission.Current?.CurrentTime ?? 0f;
                    bool fights = Fights.TryGetValue(Agent.Index, out Fight fight);
                    Phase phase = fights ? fight.Commitment.Phase : Phase.Free;
                    // Like the player after a parry that met nothing.
                    if (phase == Phase.Free && Men.IsOpen(Agent.Index, now)) phase = Phase.Recover;
                    if (phase == Phase.Release || phase == Phase.Recover) { Hold(phase, ref eventFlag, ref movementFlag, ref inputVector, fights && fight.Stepped); if (fights && fight.TooNear) Stops(ref movementFlag, ref inputVector); return; }
                    // A sprinter cannot attack or block while sprinting.
                    if (Sprints.Is(Agent.Index))
                    {
                        movementFlag &= ~(Flags.AttackMask | Defends);
                        return;
                    }
                    if (SoldierGuards.NoKick(Agent.Index, now)) eventFlag &= ~Events.Kick;
                    bool goes = Features.Commit && Choices.SwingsGo;
                    if (goes && phase == Phase.Free && Fighter.HasMeleeInHand(Agent) && TooFar.ContainsKey(Agent.Index)) movementFlag &= ~Flags.AttackMask;
                    if (goes && phase == Phase.Free && (movementFlag & Flags.AttackMask) != 0 && Finishing.TryGetValue(Agent.Index, out Flags low)) movementFlag = (movementFlag & ~Flags.AttackMask) | low;
                    if (goes && Agent.MountAgent != null) movementFlag = RiderSwings.Input(Agent.Index, movementFlag, now);
                    movementFlag = StepAttacks.Input(Agent.Index, movementFlag, now);
                    if (phase == Phase.WindUp && fight.TooNear) Stops(ref movementFlag, ref inputVector);
                    if (phase == Phase.WindUp && goes && fight.Breaks) { movementFlag = GoesByItself(movementFlag, fight.Attack, true, true) | SoldierGuards.GuardOf(Agent.Index); return; }
                    if (goes && phase == Phase.Free && Rests(Agent.Index, now)) movementFlag &= ~Flags.AttackMask;
                    if (phase == Phase.WindUp)
                    {
                        if (goes) movementFlag = GoesByItself(movementFlag, fight.Attack, now < fight.WindUpEnds || !fight.Decided && now < fight.WantedAt + Tuning.StepInAnswer);
                        else if ((movementFlag & Flags.AttackMask) != 0) fight.Attack = movementFlag & Flags.AttackMask;
                        else if ((movementFlag & Defends) == 0 && !fight.WantsOut) { fight.WantedAt = now; fight.WantsOut = true; }
                        bool waits = !fight.Decided && fight.WantsOut && now < fight.WantedAt + Tuning.StepInAnswer;
                        if (!goes) movementFlag = WindUp(movementFlag, fight.Attack, now < fight.WindUpEnds || waits);
                        if (Stepping(fight, now)) { movementFlag &= ~(Flags.Forward | Aside); inputVector = Vec2.Zero; }
                    }
                    else if (!SoldierGuards.Input(Agent, ref movementFlag, now) && Features.Commit && GuardMoves.TryGet(Agent.Index, out GuardMove move) && move.Crossing(now)) movementFlag = GuardGoesOn(movementFlag, move.To);

                    bool meleeStance = Features.Pace && Features.Stance && Agent.MountAgent == null && !Agent.IsRunningAway && Fighter.HasMeleeInHand(Agent)
                        && (SoldierGuards.IsNearEnemy(Agent.Index) || (movementFlag & (Flags.AttackMask | Defends)) != 0);
                    bool rangedStance = Aiming.InShootingStance(Agent, movementFlag);
                    StancePace(meleeStance || rangedStance, ref movementFlag, ref inputVector);
                }
                catch (Exception e) { TestLog.Error(e); }
            }
        }
    }
}
