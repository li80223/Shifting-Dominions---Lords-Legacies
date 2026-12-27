using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Everybody's breath and stamina for the battle, and when each man is open. The player's is among them, so he keeps it when he
    /// takes over another soldier. With stamina turned down this does nothing and says nothing.
    /// Breath is worked out when somebody asks. Beyond that each man is looked at about twice a second, spread over the ticks.
    /// </summary>
    public static class Men
    {
        private sealed class Man
        {
            public readonly Breath Breath = new Breath(true);
            public readonly GuardWear Wear = new GuardWear();
            public readonly BlockRow Blocks;
            public Man() { Blocks = new BlockRow(Wear); }
            /// <summary>A parry that met nothing, and what the engine does to him. The first one we enforce.</summary>
            public volatile float OpenUntil = float.NegativeInfinity, StaggersUntil = float.NegativeInfinity;
            /// <summary>After a block that failed: until when others are told that he is open. He may block and strike again sooner.</summary>
            public volatile float ShakenUntil = float.NegativeInfinity;
            public volatile float GuardSeconds;
            public volatile Times Times;
            /// <summary>How strong the blow is that he let go last, and until when that may still be asked.</summary>
            public volatile float Force = 1f, ForceUntil = float.NegativeInfinity;
            /// <summary>His weapon already touched as the blow began: no breath back for the hit.</summary>
            public volatile bool TooClose;
            // Main thread.
            public readonly Tempo Tempo = new Tempo();
            public float PaceAtRelease = 1f, EngineAtRelease;
            public WeaponComponentData Weapon, OffHand;
            public float Tier = -1f;
        }

        /// <summary>Never changed, only replaced, so that nobody reads half of it.</summary>
        private sealed class Times { public float WindUpSwing, WindUpStab, LockedSwing, LockedStab; }

        private readonly struct Opened
        {
            public readonly int Agent;
            public readonly float Seconds;
            public Opened(int agent, float seconds) { Agent = agent; Seconds = seconds; }
        }

        private static readonly ConcurrentDictionary<int, Man> All = new ConcurrentDictionary<int, Man>();
        private static readonly ConcurrentQueue<Opened> News = new ConcurrentQueue<Opened>();
        private static readonly Func<int, Man> New = _ => new Man();
        private static readonly Stopwatch Clock = new Stopwatch();
        private static Turns _turns;
        private static bool _on;
        private static int _ticks, _most;
        private static volatile float _now;
        private static readonly BlowTally Yours = new BlowTally(), Friends = new BlowTally(), Enemies = new BlowTally();
        private static int _told;

        /// <summary>A man opened himself: who, and for about how many seconds. Told on the main thread, in the tick after it happened.</summary>
        public static event Action<int, float> OpenedHimself
        {
            add { lock (News) _listeners = _listeners.Concat(new[] { value }).ToArray(); }
            remove
            {
                lock (News)
                {
                    var left = _listeners.ToList();
                    left.Remove(value);
                    _listeners = left.ToArray();
                }
            }
        }

        /// <summary>Kept apart, so that one who fails doesn't keep the news from the others. Never changed, only replaced.</summary>
        private static volatile Action<int, float>[] _listeners = new Action<int, float>[0];
        private static bool _saidDeaf;

        // ---- Safe on any thread ----

        /// <summary>0 = not exhausted, 1 = completely. Always 0 while this is switched off.</summary>
        public static float TiredOf(Agent agent)
        {
            if (!Features.Exhaustion || agent.IsMainAgent && !PlayerControls.On || !All.TryGetValue(agent.Index, out Man man)) return 0f;
            man.Breath.Read(_now, out _, out _, out float tired);
            return tired;
        }

        /// <summary>Breath and the battle's stamina, both 0 to 1 of a fresh man's, and how exhausted he is.</summary>
        public static bool TryGetStamina(int agent, out float breath, out float cap, out float tired)
        {
            breath = cap = 1f;
            tired = 0f;
            if (!Features.Exhaustion || !All.TryGetValue(agent, out Man man)) return false;
            man.Breath.Read(_now, out breath, out cap, out tired);
            breath /= Tuning.BreathFull;
            cap /= Tuning.BreathFull;
            return true;
        }

        /// <summary>Seconds until he can guard again, and what his weapon needs from one side to another.</summary>
        public static bool TryGetOpening(int agent, out float open, out float guard)
        {
            open = guard = 0f;
            if (!Features.Exhaustion || !All.TryGetValue(agent, out Man man)) return false;
            float now = _now, arrives = GuardMoves.TryGet(agent, out GuardMove move) && move.To != Side.None ? move.End : float.NegativeInfinity;
            float until = Agent.Main?.Index == agent ? Math.Max(man.OpenUntil, Committing.OpenUntil(now)) : man.OpenUntil;
            until = Math.Max(until, man.ShakenUntil);
            // Between two short blocks he can't guard either.
            ShortBlock block = Features.ShortBlocks ? man.Blocks.At(now) : null;
            if (block != null) { arrives = float.NegativeInfinity; if (now > block.Ends) until = Math.Max(until, block.FreeAt); }
            open = Opening.Seconds(Committing.BusyUntil(agent, now), until, man.StaggersUntil, arrives, now);
            guard = man.GuardSeconds;
            return true;
        }

        /// <summary>How strong the blow is that he has let go: a share of its energy, by the breath he had before it.</summary>
        public static bool TryGetStrength(int agent, out float force)
        {
            force = 1f;
            if (!Features.Exhaustion || !All.TryGetValue(agent, out Man man)) return false;
            // The engine may ask in the same tick, before our own clock moved.
            float now = Mission.Current?.CurrentTime ?? _now;
            if (!(now <= man.ForceUntil) || now < man.ForceUntil - Tuning.ForceLasts - 0.001f) return false;
            force = man.Force;
            return true;
        }

        /// <summary>The blow he let go began with his weapon already touching the other man.</summary>
        public static void WasTooClose(int agent) { if (Features.Exhaustion && All.TryGetValue(agent, out Man man)) man.TooClose = true; }

        public static bool TryGetTimes(int agent, out float windUpSwing, out float windUpStab, out float lockedSwing, out float lockedStab)
        {
            windUpSwing = windUpStab = lockedSwing = lockedStab = 0f;
            if (!Features.Exhaustion || !All.TryGetValue(agent, out Man man)) return false;
            Times times = man.Times;
            if (times == null) return false;
            windUpSwing = times.WindUpSwing; windUpStab = times.WindUpStab; lockedSwing = times.LockedSwing; lockedStab = times.LockedStab;
            return true;
        }

        /// <summary>He tried to parry and was wrong: he can do nothing for a moment.</summary>
        public static bool IsOpen(int agent, float now) => Features.Exhaustion && All.TryGetValue(agent, out Man man) && now < man.OpenUntil && man.OpenUntil - now <= Math.Max(Math.Max(Choices.MissedParryOpens, Tuning.GrabOpening), Math.Max(Math.Max(Choices.BrokenOpens, Choices.MissedBlockOpens), Choices.ParriedOpens)) + 0.001f;

        /// <summary>A soldier met an attack. The player's own is Exertion's business.</summary>
        public static void Met(int agent, Defence defence, float strain, bool mistimed, float now)
        {
            if (!Features.Exhaustion) return;
            Man man = Of(agent);
            man.Breath.Met(defence, strain, now);
            if (!mistimed) return;
            man.Breath.Spend(Tuning.MissedParryCost, now);
            man.OpenUntil = now + Choices.MissedParryOpens;
            Tell(agent, Choices.MissedParryOpens);
        }

        /// <summary>His grab met nothing, or his throw failed: he can do nothing for a moment.</summary>
        /// <param name="told">What others are told, when that is longer.</param>
        public static void Opens(int agent, float seconds, float now, float told = 0f)
        {
            if (!Features.Exhaustion) return;
            Man man = Of(agent);
            if (now + seconds > man.OpenUntil) man.OpenUntil = now + seconds;
            if (told > seconds) Shakes(agent, told, now);
            Tell(agent, Math.Max(seconds, told));
        }

        /// <summary>He was hit, or ran into a parry; the engine makes him stagger, we only tell others.</summary>
        public static void Staggers(int agent, float seconds, float now)
        {
            if (!Features.Exhaustion || !(seconds > 0f)) return;
            seconds = Math.Min(seconds, Tuning.OpenMost);
            Man man = Of(agent);
            man.Breath.Contact(now);
            if (now + seconds > man.StaggersUntil) man.StaggersUntil = now + seconds;
            Tell(agent, seconds);
        }

        /// <summary>He let go of an attack, or it met nothing.</summary>
        public static void Tell(int agent, float seconds)
        {
            // Nobody listens, nothing to keep.
            if (Features.Exhaustion && _listeners.Length > 0) News.Enqueue(new Opened(agent, seconds));
        }

        /// <summary>Until when the player can do nothing: his guard was broken, his block or grab missed, his blow met nothing. Not what others are told, which is longer.</summary>
        public static float HelplessUntil(Agent player, float now)
        {
            float until = Math.Max(Committing.OpenUntil(now), Committing.RecoversUntil(player.Index, now));
            return Features.Exhaustion && All.TryGetValue(player.Index, out Man man) ? Math.Max(until, Math.Max(man.OpenUntil, man.StaggersUntil)) : until;
        }

        public static GuardWear WearOf(Agent agent) => Of(agent.Index).Wear;

        public static BlockRow BlocksOf(Agent agent) => Of(agent.Index).Blocks;

        public static bool TryGetBlocks(int agent, out BlockRow row)
        {
            row = All.TryGetValue(agent, out Man man) ? man.Blocks : null;
            return row != null;
        }

        public static bool TryGetWear(int agent, out GuardWear wear)
        {
            wear = All.TryGetValue(agent, out Man man) ? man.Wear : null;
            return wear != null;
        }

        /// <summary>The time of the last tick.</summary>
        public static float Clocked => _now;

        /// <summary>He stands open: his guard was broken, or his blow parried. Riders don't; it would stop the horse.</summary>
        public static void OpenUp(Agent agent, float seconds, float now, float told = 0f)
        {
            if (!Features.Exhaustion || agent.HasMount) return;
            if (agent.IsMainAgent) { Committing.Open(now, seconds); Shakes(agent.Index, told, now); Tell(agent.Index, Math.Max(seconds, told)); }
            else Opens(agent.Index, seconds, now, told);
        }

        /// <summary>His block failed: he can do nothing for a moment, and others are told for longer that he is open.</summary>
        public static void MissedBlock(Agent agent, float now) => OpenUp(agent, Choices.MissedBlockOpens, now, Choices.MissedBlockTells);

        /// <summary>Only what others are told; it takes nothing from him.</summary>
        public static void Shakes(int agent, float seconds, float now)
        {
            if (!Features.Exhaustion || !(seconds > 0f)) return;
            Man man = Of(agent);
            if (now + seconds > man.ShakenUntil) man.ShakenUntil = now + seconds;
        }

        /// <summary>How fast a fresh man swings. 1 while committing or stamina is turned down, and without Damage, which gives our pace to the engine.</summary>
        public static float QuickOf(Agent agent)
        {
            WeaponComponentData usage = Hooks.DamageIsThere && Features.Exhaustion && Features.Commit && Fighter.HasMeleeInHand(agent) ? Fighter.WeaponOf(agent) : null;
            return usage == null ? 1f : Swings.Quick(Fighter.Describe(agent.WieldedWeapon, usage), Fighter.SkillOf(agent, usage));
        }

        private static float BreathLeft(int agent)
        {
            float left = Tuning.BreathFull;
            if (Features.Exhaustion && All.TryGetValue(agent, out Man man)) man.Breath.Read(_now, out left, out _, out _);
            return left;
        }

        /// <summary>How fast his next swing runs, 1 = the game's own.</summary>
        public static float SwingSpeedOf(Agent agent) => QuickOf(agent) * Swings.Speed(Swings.InSteps(BreathLeft(agent.Index)));

        /// <summary>His blow's strength for a guard; and how much longer a tired man takes to start and to recover.</summary>
        public static float StrengthOf(Agent agent) => Swings.Strength(Swings.InSteps(BreathLeft(agent.Index)));
        public static float DragOf(Agent agent) => Swings.Drag(BreathLeft(agent.Index));

        public static Pace PaceOf(Agent agent, bool sprinting)
        {
            float left = Tuning.BreathFull;
            if (Features.Exhaustion && All.TryGetValue(agent.Index, out Man man)) man.Breath.Read(_now, out left, out _, out _);
            return Pace.For(sprinting, left, Fighter.HasMeleeInHand(agent), QuickOf(agent));
        }

        // ---- Main thread ----

        public static void Spend(Agent agent, float amount, float now) { if (Features.Exhaustion) Of(agent.Index).Breath.Spend(amount, now); }

        /// <summary>He lets go of a blow: its force is what his breath allows before he pays for it, and stays that for this blow.</summary>
        public static void Strikes(Agent agent, bool stab, float now)
        {
            if (!Features.Exhaustion) return;
            Man man = Of(agent.Index);
            man.Breath.Read(now, out float left, out _, out _);
            HasForce(man, Swings.Force(left), now);
            man.TooClose = false;
            man.PaceAtRelease = Swings.Speed(left);
            man.EngineAtRelease = stab ? agent.AgentDrivenProperties.ThrustOrRangedReadySpeedMultiplier : agent.AgentDrivenProperties.SwingSpeedMultiplier;
            man.Tempo.Skill = Fighter.SkillOf(agent, Fighter.WeaponOf(agent));
            int haste = man.Tempo.Haste(now);
            float paid = man.Tempo.Strikes(Fighter.BlowCost(agent, stab), now);
            man.Breath.Spend(paid, now);
            SideOf(agent).Strikes(now, left, paid, haste);
            bool matters = agent.IsMainAgent || ReferenceEquals(agent.GetTargetAgent(), Agent.Main);
            if (matters && _told++ < 400)
                TestLog.Write((agent.IsMainAgent ? "you strike" : agent.Index + " strikes at you") + ": skill " + man.Tempo.Skill.ToString("0") + ", breath " + left.ToString("0") + ", pays " + paid.ToString("0") + (haste > 0 ? " (" + haste + " beyond a burst)" : "")
                    + ", speed " + (man.PaceAtRelease * QuickOf(agent)).ToString("0.00") + " (engine " + man.EngineAtRelease.ToString("0.00") + "), force " + man.Force.ToString("0.00"));
        }

        /// <summary>He drew his weapon back and thought better of it. That costs a part of the blow, so that it is no new way to hold one.</summary>
        public static void TakesBack(Agent agent, float now)
        {
            if (!Features.Exhaustion) return;
            float cost = Fighter.BlowCost(agent, Fighter.IsStab(agent, agent.GetCurrentActionDirection(Fighter.UpperBody))) * OneSwing.TakenBackCosts;
            Of(agent.Index).Breath.Spend(cost, now);
            if ((agent.IsMainAgent || ReferenceEquals(agent.GetTargetAgent(), Agent.Main)) && _told++ < 400)
                TestLog.Write((agent.IsMainAgent ? "you take" : agent.Index + " takes") + " a swing back: pays " + cost.ToString("0"));
        }

        /// <summary>A blow in a hold; the hold's own rules have paid for it.</summary>
        public static void StrikesInHold(Agent agent, float force, float now) { if (Features.Exhaustion) HasForce(Of(agent.Index), force, now); }

        private static void HasForce(Man man, float force, float now) { man.Force = force; man.ForceUntil = now + Tuning.ForceLasts; }

        /// <summary>How his blow ended, once for each blow: hitting nothing or a parry costs him more, a hit gives a little back.</summary>
        public static void Settle(int agent, BlowEnding how, float now)
        {
            if (!All.TryGetValue(agent, out Man man)) return;
            float extra = man.Tempo.Ends(how);
            if (extra < 0f && man.TooClose) extra = 0f;
            if (extra > 0f) man.Breath.Spend(extra, now); else man.Breath.Regain(-extra);
            Agent who = Mission.Current?.FindAgentWithIndex(agent);
            if (who != null) SideOf(who).Ends(how, extra);
        }

        /// <summary>A blow that met nothing ran its whole way: is a tired one really slower in the engine?</summary>
        public static void Took(Agent agent, float seconds)
        {
            if (Features.Exhaustion && All.TryGetValue(agent.Index, out Man man)) SideOf(agent).Took(seconds, man.PaceAtRelease, man.EngineAtRelease);
        }

        /// <summary>His next wind-up takes so many times longer, because he strikes without a pause.</summary>
        public static float WindUpTimes(Agent agent, float now) => Features.Exhaustion && All.TryGetValue(agent.Index, out Man man) ? Tempo.WindUp(man.Tempo.Haste(now)) : 1f;

        private static BlowTally SideOf(Agent agent) => agent.IsMainAgent ? Yours : Agent.Main != null && agent.IsEnemyOf(Agent.Main) ? Enemies : Friends;

        public static Breath BreathOf(Agent agent) => Of(agent.Index).Breath;

        private static Man Of(int agent) => All.GetOrAdd(agent, New);

        public static void Tick(Mission mission, float dt)
        {
            _now = mission.CurrentTime;
            if (_on != Features.Exhaustion) Switch(mission);
            if (!_on) return;
            Clock.Start();
            try
            {
                TellNews();
                var agents = mission.Agents;
                int count = agents.Count;
                for (int due = _turns.Due(count, dt, Tuning.LookEvery); due > 0; due--)
                {
                    Agent agent = agents[_turns.Next(count)];
                    if (!agent.IsHuman || !agent.IsActive() || Features.LeavesOut("exhaustion", agent.Index)) continue;
                    try { Look(agent); }
                    catch (Exception e) { Features.Skip("exhaustion", agent.Index, e); }
                }
                _ticks++;
                _most = Math.Max(_most, count);
            }
            catch (Exception e)
            {
                Features.TurnOff(ref Features.Stamina, "exhaustion", e);
                if (!Features.Exhaustion) Switch(mission);
            }
            finally { Clock.Stop(); }
        }

        /// <summary>Tells the listeners what happened since the last tick. An error of theirs is written down once a battle, and changes nothing here.</summary>
        public static void TellNews()
        {
            if (!Features.Exhaustion) return;
            // Only what is there now: a listener might cause more.
            for (int left = News.Count; left > 0 && News.TryDequeue(out Opened news); left--)
                foreach (Action<int, float> listener in _listeners)
                    try { listener(news.Agent, news.Seconds); }
                    catch (Exception e)
                    {
                        if (_saidDeaf) continue;
                        _saidDeaf = true;
                        TestLog.Write("another module failed when told that a man is open: " + e);
                    }
        }

        private static void Look(Agent agent)
        {
            Man man = Of(agent.Index);
            man.Breath.Rest(_now, 0f, Fighter.AthleticsOf(agent), (agent.MountAgent != null ? 1f : GuardedPace.Recovers(agent.Velocity.AsVec2.Length)) * Fighter.ShieldRest(agent));
            // His times change with his breath too, and Battle AI plans by them.
            float tier = Swings.InSteps(BreathLeft(agent.Index)) + Exhaustion.InSteps(TiredOf(agent));
            WeaponComponentData weapon = Fighter.WeaponOf(agent), off = agent.WieldedOffhandWeapon.IsEmpty ? null : agent.WieldedOffhandWeapon.CurrentUsageItem;
            bool changed = tier != man.Tier;
            if (changed || !ReferenceEquals(weapon, man.Weapon) || !ReferenceEquals(off, man.OffHand))
            {
                man.Weapon = weapon;
                man.OffHand = off;
                man.Tier = tier;
                man.GuardSeconds = GuardMoves.SecondsFor(agent);
                man.Times = TimesOf(agent, weapon, Exhaustion.InSteps(TiredOf(agent)));
            }
            // The player's pace also depends on his sprint. This does nothing when it stays the same.
            if (!agent.IsMainAgent) Exertion.UseFor(agent, PaceOf(agent, Sprints.Is(agent.Index)));
        }

        private static Times TimesOf(Agent agent, WeaponComponentData usage, float tired)
        {
            var times = new Times();
            if (usage != null && !usage.IsMeleeWeapon) return times;
            float slower = Tuning.RecoverMiss * Exhaustion.Recovery(tired);
            // Some weapons only stab, also from above.
            if (!Fighter.IsStab(agent, Agent.UsageDirection.AttackLeft))
            {
                times.WindUpSwing = Committing.WindUpOf(agent, false);
                times.LockedSwing = Committing.RecoveryOf(agent, false) * slower;
            }
            if (Fighter.CanStab(agent))
            {
                times.WindUpStab = Committing.WindUpOf(agent, true);
                times.LockedStab = Committing.RecoveryOf(agent, true) * slower;
            }
            return times;
        }

        /// <summary>Switched on or off: everyone starts fresh, and nobody stays slow.</summary>
        private static void Switch(Mission mission)
        {
            Say();
            _on = Features.Exhaustion;
            All.Clear();
            while (News.TryDequeue(out _)) { }
            foreach (Agent agent in mission.Agents)
                if (_on && agent.IsHuman && agent.IsActive()) Look(agent);
            if (_on) return;
            foreach (Agent agent in mission.Agents)
                if (agent.IsHuman && agent.IsActive() && !agent.IsMainAgent) Exertion.UseFor(agent, Pace.Normal);
        }

        public static void Forget(Agent agent)
        {
            All.TryRemove(agent.Index, out _);
            Exertion.Forget(agent.Index);
        }

        public static void Reset()
        {
            Say();
            All.Clear();
            while (News.TryDequeue(out _)) { }
            _on = _saidDeaf = false;
            _now = 0f;
            _turns = default;
        }

        private static void Say()
        {
            if (_ticks > 0)
                TestLog.Write("exhaustion: " + (Clock.Elapsed.TotalMilliseconds / _ticks).ToString("0.000") + " ms a tick on average, for up to " + _most + " men and horses");
            Clock.Reset();
            _ticks = _most = 0;
            foreach (string line in new[] { Yours.Tell("your blows"), Friends.Tell("your side's"), Enemies.Tell("the enemy's") }) if (line != "") TestLog.Write(line);
            Yours.Clear(); Friends.Clear(); Enemies.Clear();
            _told = 0;
        }
    }
}
