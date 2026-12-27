using System;
using System.Collections.Concurrent;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// Ranged combat in the game: the player's live camera sway and ranged breath/stamina, AI archers' shooting-stance detection,
    /// per-shot/hold breath drain, and the thread-safe IAim spread figures that Damage reads.
    /// </summary>
    public static class Aiming
    {
        private const float BaseBowDrawTime = 0.45f, BaseThrowDrawTime = 0.30f;

        private sealed class ArcherState
        {
            public bool Drawing, Reloading;
            public float DrawnSince;
            public string ItemKey;
            public bool Mounted;
            public int ArmStep;
            public float TiredStep = -1f;
        }

        private static readonly SpreadBook Book = new SpreadBook();
        private static readonly ConcurrentDictionary<int, ArcherState> Archers = new ConcurrentDictionary<int, ArcherState>();
        private static readonly Action<MissionScreen, float> SetCameraElevation = BuildElevationSetter();
        private static LiveArrow _arrow = new LiveArrow(Environment.TickCount);
        private static bool _playerAimed, _playerReloading, _cancellingDraw, _on;
        private static int _playerIndex = -1, _playerShots, _aiShots;
        private static float _swayRight, _swayUp, _appliedRight, _appliedUp, _settledFor;

        /// <summary>The player exited shooting stance or sprinted while a shot was drawn: pulse defend to lower without loosing.</summary>
        public static bool CancellingDraw => _cancellingDraw;

        /// <summary>Read by Damage through IAim on any thread.</summary>
        public static bool TryGetSpread(int agent, out float radians)
        {
            if (Features.Aim) return Book.TryGet(agent, out radians);
            radians = 0f;
            return false;
        }

        /// <summary>An AI soldier on foot is actively drawing or aiming a loaded ranged weapon, so he adopts the reduced shooting-stance pace.</summary>
        public static bool InShootingStance(Agent agent, Flags movementFlag)
        {
            if (!Features.Pace || agent == null || agent.MountAgent != null || agent.IsRunningAway || !Fighter.HasRangedInHand(agent)) return false;
            Agent.ActionCodeType action = agent.GetCurrentActionType(Fighter.UpperBody);
            if (action == Agent.ActionCodeType.ReadyRanged) return true;
            return (movementFlag & Flags.AttackMask) != 0 && action != Agent.ActionCodeType.Reload && !Fighter.CrossbowNeedsReload(agent);
        }

        /// <summary>Before the player controller runs each tick.</summary>
        /// <returns>True when a drawn ranged weapon must be cancelled with Defend so it does not fire.</returns>
        public static bool PlayerTick(Agent player, bool canShoot, float now, float dt)
        {
            _cancellingDraw = false;
            if (!Features.Aim || player == null || !player.IsActive() || !PlayerControls.On || !Fighter.HasRangedInHand(player))
            {
                StopPlayer(player);
                return false;
            }
            try
            {
                WeaponComponentData usage = Fighter.WeaponOf(player);
                if (!(Fighter.ShotOf(usage) is Shot shot))
                {
                    StopPlayer(player);
                    return false;
                }
                if (!_playerAimed || _playerIndex != player.Index)
                {
                    if (_playerAimed && _playerIndex >= 0 && _playerIndex != player.Index) Book.Forget(_playerIndex);
                    _playerAimed = true;
                    _playerIndex = player.Index;
                    Book.Player(player.Index, true);
                    player.UpdateAgentProperties();
                }

                Agent.ActionCodeType action = player.GetCurrentActionType(Fighter.UpperBody);
                bool reloading = action == Agent.ActionCodeType.Reload;
                if (reloading && !_playerReloading && shot == Shot.Crossbow && IsHeavyCrossbow(player.WieldedWeapon))
                    Exertion.Spend(LiveArrow.SpanCost(true), now);
                _playerReloading = reloading;

                if (!canShoot && action == Agent.ActionCodeType.ReadyRanged)
                {
                    Shooter dummy = BuildShooter(player, usage, shot, dt, ref _settledFor);
                    _arrow.Step(in dummy, false, cancel: true, 0f, null, now, dt);
                    _swayRight = _swayUp = _appliedRight = _appliedUp = 0f;
                    _cancellingDraw = true;
                    return true;
                }

                bool drawing = canShoot && action == Agent.ActionCodeType.ReadyRanged;
                bool loosed = action == Agent.ActionCodeType.ReleaseRanged || action == Agent.ActionCodeType.ReleaseThrowing;
                bool cancel = !drawing && !loosed && _arrow.Phase != DrawPhase.None;
                Shooter shooter = BuildShooter(player, usage, shot, dt, ref _settledFor);
                float drawTime = DrawSeconds(player, shot);
                DrawOutput output = _arrow.Step(in shooter, drawing, cancel, drawTime, Exertion.ActiveBreath, now, dt);
                if (output.Loosed) _playerShots++;
                if (_arrow.Phase != DrawPhase.None)
                {
                    _swayRight = output.Right;
                    _swayUp = output.Up;
                }
                else _swayRight = _swayUp = _appliedRight = _appliedUp = 0f;
                return false;
            }
            catch (Exception e)
            {
                StopPlayer(player);
                Features.TurnOff(ref Features.Archery, "archery", e);
                return false;
            }
        }

        /// <summary>Before LookTick: nudges camera bearing and elevation by the live arrow's wave delta so camera, hands and arrow move as one.</summary>
        public static void ApplyCameraSway(MissionScreen screen)
        {
            if (!Features.Aim || screen == null || _arrow.Phase == DrawPhase.None) return;
            float dRight = _swayRight - _appliedRight, dUp = _swayUp - _appliedUp;
            _appliedRight = _swayRight;
            _appliedUp = _swayUp;
            if (Math.Abs(dRight) > 1e-6f) screen.CameraBearing -= dRight;
            if (Math.Abs(dUp) > 1e-6f) SetCameraElevation?.Invoke(screen, Math.Max(-1.2f, Math.Min(1.2f, screen.CameraElevation + dUp)));
        }

        private static Action<MissionScreen, float> BuildElevationSetter()
        {
            var setter = AccessTools.PropertySetter(typeof(MissionScreen), "CameraElevation");
            return setter == null ? null : AccessTools.MethodDelegate<Action<MissionScreen, float>>(setter);
        }

        /// <summary>Main thread: tracks AI archers' draw/hold/span breath and keeps their IAim spread updated as they tire or take wounds.</summary>
        public static void Tick(Mission mission, float dt)
        {
            if (_on != Features.Aim)
            {
                _on = Features.Aim;
                if (!_on)
                {
                    ClearAll(mission);
                    return;
                }
            }
            if (!_on) return;
            try
            {
                float now = mission.CurrentTime;
                foreach (Agent agent in mission.Agents)
                {
                    if (!agent.IsHuman || !agent.IsActive() || agent.IsMainAgent || Features.LeavesOut("archery", agent.Index)) continue;
                    try { Shoots(agent, now, dt); }
                    catch (Exception e) { Features.Skip("archery", agent.Index, e); }
                }
            }
            catch (Exception e)
            {
                Features.TurnOff(ref Features.Archery, "archery", e);
                if (!Features.Aim) ClearAll(mission);
            }
        }

        private static void Shoots(Agent agent, float now, float dt)
        {
                    if (!Fighter.HasRangedInHand(agent))
                    {
                        if (Archers.TryRemove(agent.Index, out _))
                        {
                            Book.Forget(agent.Index);
                            agent.UpdateAgentProperties();
                        }
                        return;
                    }
                    WeaponComponentData usage = Fighter.WeaponOf(agent);
                    if (!(Fighter.ShotOf(usage) is Shot shot)) return;
                    ArcherState state = Archers.GetOrAdd(agent.Index, _ => new ArcherState());
                    Shooter shooter = BuildSoldierShooter(agent, usage, shot);

                    Agent.ActionCodeType action = agent.GetCurrentActionType(Fighter.UpperBody);
                    bool reloading = action == Agent.ActionCodeType.Reload;
                    if (reloading && !state.Reloading && shot == Shot.Crossbow && IsHeavyCrossbow(agent.WieldedWeapon))
                        Men.Spend(agent, LiveArrow.SpanCost(true), now);
                    state.Reloading = reloading;

                    if (action == Agent.ActionCodeType.ReadyRanged)
                    {
                        if (!state.Drawing)
                        {
                            state.Drawing = true;
                            state.DrawnSince = now;
                            Men.Spend(agent, LiveArrow.DrawCost(in shooter), now);
                            _aiShots++;
                        }
                        else if (now - state.DrawnSince >= DrawSeconds(agent, shot))
                            Men.Spend(agent, LiveArrow.HoldCost(in shooter) * dt, now);
                    }
                    else state.Drawing = false;

                    MissionWeapon held = agent.WieldedWeapon;
                    string key = (held.Item?.StringId ?? "") + "/" + held.CurrentUsageIndex;
                    bool mounted = agent.MountAgent != null;
                    int armStep = (int)Math.Round(shooter.Fitness * 10f);
                    float tiredStep = Exhaustion.InSteps(shooter.Tired);
                    if (state.ItemKey != key || state.Mounted != mounted || state.ArmStep != armStep || state.TiredStep != tiredStep)
                    {
                        state.ItemKey = key;
                        state.Mounted = mounted;
                        state.ArmStep = armStep;
                        state.TiredStep = tiredStep;
                        Book.Soldier(agent.Index, in shooter);
                        agent.UpdateAgentProperties();
                    }
        }

        public static void StopPlayer(Agent player)
        {
            _cancellingDraw = _playerReloading = false;
            _swayRight = _swayUp = _appliedRight = _appliedUp = _settledFor = 0f;
            if (_arrow.Phase != DrawPhase.None)
            {
                Shooter none = default;
                _arrow.Step(in none, false, cancel: true, 0f, null, 0f, 0f);
            }
            if (!_playerAimed) return;
            int index = _playerIndex;
            _playerAimed = false;
            _playerIndex = -1;
            if (index >= 0) Book.Forget(index);
            if (player != null && player.IsActive()) player.UpdateAgentProperties();
        }

        public static void Forget(Agent agent)
        {
            if (agent == null) return;
            Archers.TryRemove(agent.Index, out _);
            Book.Forget(agent.Index);
            if (_playerIndex == agent.Index) { _playerAimed = false; _playerIndex = -1; }
        }

        public static void Reset()
        {
            if (_playerShots + _aiShots > 0)
                TestLog.Write("archery: player shots " + _playerShots + ", AI draws tracked " + _aiShots);
            Book.Clear();
            Archers.Clear();
            _arrow = new LiveArrow(Environment.TickCount);
            _playerAimed = _playerReloading = _cancellingDraw = _on = false;
            _playerIndex = -1;
            _playerShots = _aiShots = 0;
            _swayRight = _swayUp = _appliedRight = _appliedUp = _settledFor = 0f;
        }

        private static void ClearAll(Mission mission)
        {
            Book.Clear();
            Archers.Clear();
            _playerAimed = false;
            _playerIndex = -1;
            if (mission == null) return;
            foreach (Agent agent in mission.Agents)
                if (agent.IsHuman && agent.IsActive()) agent.UpdateAgentProperties();
        }

        private static Shooter BuildShooter(Agent agent, WeaponComponentData usage, Shot shot, float dt, ref float settledFor)
        {
            float speed = (agent.MountAgent ?? agent).Velocity.AsVec2.Length;
            if (agent.MountAgent == null && speed < 0.25f) settledFor += dt; else settledFor = 0f;
            float skill = Fighter.SkillOf(agent, usage);
            MissionWeapon held = agent.WieldedWeapon;
            BowFeel? bow = shot == Shot.Bow && !held.IsEmpty && held.Item != null ? Hooks.BowDraw?.Invoke(agent.Index, held.Item.StringId, held.CurrentUsageIndex, skill) : null;
            return new Shooter
            {
                Shot = shot,
                Skill = skill,
                Bow = bow,
                SkillNeeded = bow == null && !held.IsEmpty && held.Item != null ? held.Item.Difficulty : 0f,
                Footing = FootingOf(agent, speed),
                Riding = agent.MountAgent != null ? Fighter.RidingOf(agent) : 0f,
                Fitness = Hooks.FitnessOf(agent.Index),
                Winded = Exertion.Winded,
                Tired = Exertion.Tired,
                Settled = agent.MountAgent == null && (agent.CrouchMode || settledFor >= 1f)
            };
        }

        private static Shooter BuildSoldierShooter(Agent agent, WeaponComponentData usage, Shot shot)
        {
            float skill = Fighter.SkillOf(agent, usage);
            MissionWeapon held = agent.WieldedWeapon;
            BowFeel? bow = shot == Shot.Bow && !held.IsEmpty && held.Item != null ? Hooks.BowDraw?.Invoke(agent.Index, held.Item.StringId, held.CurrentUsageIndex, skill) : null;
            return new Shooter
            {
                Shot = shot,
                Skill = skill,
                Bow = bow,
                SkillNeeded = bow == null && !held.IsEmpty && held.Item != null ? held.Item.Difficulty : 0f,
                Footing = agent.MountAgent != null ? Footing.HorseTrot : Footing.Standing,
                Riding = agent.MountAgent != null ? Fighter.RidingOf(agent) : 0f,
                Fitness = Hooks.FitnessOf(agent.Index),
                Tired = Men.TiredOf(agent)
            };
        }

        private static Footing FootingOf(Agent agent, float speed)
        {
            if (agent.MountAgent != null)
                return speed < 0.8f ? Footing.HorseStanding : speed < 5.5f ? Footing.HorseTrot : Footing.HorseGallop;
            return speed < 0.25f ? Footing.Standing : speed < Tuning.RunsFrom ? Footing.Walking : Footing.Running;
        }

        private static float DrawSeconds(Agent agent, Shot shot)
        {
            if (shot == Shot.Crossbow) return 0f;
            float factor = Math.Max(0.25f, agent.AgentDrivenProperties?.ThrustOrRangedReadySpeedMultiplier ?? 1f);
            return (shot == Shot.Bow ? BaseBowDrawTime : BaseThrowDrawTime) / factor;
        }

        private static bool IsHeavyCrossbow(MissionWeapon held)
        {
            if (held.IsEmpty || held.Item == null || held.CurrentUsageItem == null) return false;
            if (Hooks.HeavyCrossbow?.Invoke(held.Item.StringId, held.CurrentUsageIndex) is bool told) return told;
            return held.Item.Difficulty >= 40 || held.CurrentUsageItem.ReloadPhaseCount > 1;
        }
    }
}
