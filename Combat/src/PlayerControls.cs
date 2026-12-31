using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TaleWorlds.MountAndBlade.View.Screens;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// Sits around the game's player controller. Before it runs: read the keys and decide. After it ran: correct the attack
    /// and defend flags it gave the player's agent. The game still plays every swing and block itself.
    /// </summary>
    public static class PlayerControls
    {
        /// <summary>Ways to keep looking at the target; the prototype tries them out because only the game can tell which works.</summary>
        public enum LookMode { GameLock, LookDirection, Camera, Off }

        private const Flags Defends = Flags.DefendMask | Flags.DefendBlock;
        private const InputKey LockKey = InputKey.Q;
        internal const InputKey GrappleKey = InputKey.C;
        private const InputKey ModeKey = InputKey.F10;
        private const InputKey LevelKey = InputKey.F11;
        private const InputKey SprintKey = InputKey.LeftShift;

        private static readonly LockOn Lock = new LockOn();
        private static readonly HoldKey LockPress = new HoldKey();
        private static readonly Readying Readying = new Readying();
        private static bool _middle;
        private static readonly Controls Moves = new Controls();
        private static readonly Flick Flick = new Flick(), HoldFlick = new Flick(), SwingFlick = new Flick();
        private static readonly SwingSide NextSide = new SwingSide();
        private static bool _saidSides;
        private static readonly HoldKeys Space = new HoldKeys();
        private static Side _blowSide = Side.Right, _holdGuard;
        private static float _holdGuardEnds;
        private static bool _spaceDead, _holdSideKept;
        private static readonly List<TargetView> Views = new List<TargetView>();

        private static MethodInfo _setLockedAgent;
        private static FieldInfo _lockEnabled;
        private static bool _gameLockWasEnabled, _gameLockTouched;
        private static LookMode _mode = LookMode.GameLock;
        private static Mission _mission;
        private static bool _stabPressed, _parryHeld, _sprintOverride, _failed;
        private static volatile bool _byHand;
        private static float _lastTick, _mouse, _mouseUp, _wished, _stanceHintAt = float.NegativeInfinity;
        private static Side _wish = Side.None, _blockSide = Side.Right;
        private static bool _short;
        private static Swing _lastSwing;

        /// <summary>The player's right clicks while locked on.</summary>
        public static readonly Parry Parry = new Parry();

        /// <summary>The player's own click decides about parries; otherwise he blocks as in the normal game.</summary>
        public static bool TimedParry => (Lock.Ready || Lock.Locked || _byHand) && On;

        /// <summary>Our own block: his guard is in his hand alone, when ready to fight on foot with a melee weapon.</summary>
        public static bool ByHand => _byHand && On;

        /// <summary>The player is in the combat-ready or shooting stance.</summary>
        public static bool InStance => Lock.Ready && On;

        /// <summary>Left Shift sprint temporarily overrides the reduced stance speed (dropping guard and attacks).</summary>
        public static bool SprintOverridesStance => Exertion.Sprinting || _sprintOverride;

        /// <summary>The man he fights: locked on, or the nearest in front of him. Looked up once a tick.</summary>
        public static Agent Facing { get; private set; }

        /// <summary>Whom the player is locked on to, or null.</summary>
        public static Agent LockedOn => Lock.Locked ? Find(Lock.Target) : null;

        /// <summary>Our controls are at work, and not the game's own.</summary>
        public static bool On => !Idle && !_failed;

        /// <summary>The game's own controls: by F10, or with everything turned down by F11.</summary>
        private static bool Idle => _mode == LookMode.Off || Features.Level == TestLevel.Off;

        public static void Apply(Harmony harmony)
        {
            Type t = typeof(MissionMainAgentController);
            _setLockedAgent = AccessTools.PropertySetter(t, "LockedAgent") ?? throw new MissingMemberException(t.Name, "LockedAgent");
            _lockEnabled = AccessTools.Field(t, "_isTargetLockEnabled") ?? throw new MissingFieldException(t.Name, "_isTargetLockEnabled");
            harmony.Patch(Required(t, "ControlTick"),
                prefix: new HarmonyMethod(typeof(PlayerControls), nameof(BeforeControls)),
                postfix: new HarmonyMethod(typeof(PlayerControls), nameof(AfterControls)),
                finalizer: new HarmonyMethod(typeof(PlayerControls), nameof(ControlsDone)));
            harmony.Patch(Required(t, "LookTick"),
                prefix: new HarmonyMethod(typeof(PlayerControls), nameof(BeforeLook)),
                postfix: new HarmonyMethod(typeof(PlayerControls), nameof(AfterLook)));
        }

        private static MethodInfo Required(Type t, string name) => AccessTools.Method(t, name) ?? throw new MissingMethodException(t.Name, name);

        public static void Reset()
        {
            Lock.Release();
            LockPress.Reset();
            Moves.Reset();
            Parry.Reset();
            Exertion.Reset();
            GuardDirection.Reset();
            QuickStep.Reset();
            RiderSeizing.Reset();
            KeyFilter.Clear();
            Flick.Reset();
            SwingFlick.Reset();
            NextSide.Reset();
            _saidSides = false;
            _wish = Side.None;
            _mouse = _mouseUp = 0f;
            HoldFlick.Reset();
            _blowSide = Side.Right;
            _holdGuard = Side.None;
            _byHand = false;
            _sprintOverride = false;
            _stanceHintAt = float.NegativeInfinity;
            Facing = null;
            _holdGuardEnds = 0f;
            _spaceDead = false;
            _lastSwing = Swing.None;
            _mission = null;
            _failed = false;
            _gameLockTouched = false;
            Readying.Reset();
            _middle = false;
            Aiming.StopPlayer(null);
        }

        // ---- Around the game's controller ----

        private static void BeforeControls(MissionMainAgentController __instance)
        {
            KeyFilter.Clear();
            if (_failed || GameNetwork.IsSessionActive) return;
            try
            {
                Mission mission = __instance.Mission;
                Agent player = Agent.Main;
                if (mission == null || player == null || !player.IsActive())
                {
                    ReleaseLock(__instance, null);
                    _byHand = _sprintOverride = false;
                    Facing = null;
                    Exertion.Stop(null);
                    Aiming.StopPlayer(null);
                    return;
                }
                if (!ReferenceEquals(mission, _mission))
                {
                    Reset();
                    _mission = mission;
                    _lastTick = mission.CurrentTime;
                    TestLog.Show(Features.Describe() + ". F11: the new grappling, then things are turned off one by one");
                }
                float dt = Math.Max(0f, mission.CurrentTime - _lastTick);
                _lastTick = mission.CurrentTime;

                IInputContext input = __instance.Input;
                if (input.IsKeyPressed(ModeKey))
                {
                    ReleaseLock(__instance, null);
                    _mode = _mode == LookMode.Off ? LookMode.GameLock : _mode + 1;
                    Committing.Release(player);
                    TestLog.Show("test mode: " + (_mode == LookMode.Off ? "off, the game's own controls" : "looking with " + _mode));
                }
                if (input.IsKeyPressed(LevelKey))
                {
                    bool over = Features.Next();
                    Guards.Clear();
                    if (Features.Level == TestLevel.Off) { ReleaseLock(__instance, player); Committing.Release(player); }
                    TestLog.Show("F11: " + (over ? "started over, " : "") + Features.Describe());
                }
                if (Idle) { _byHand = _sprintOverride = false; Facing = null; Exertion.Stop(player); Aiming.StopPlayer(player); RiderSeizing.Release(player.Index, mission.CurrentTime); return; }

                bool mounted = player.MountAgent != null;
                // On the ground the jump key gets him up, and does nothing else until it was let go.
                _lies = !mounted && Grounds.Lies(player);
                if (_lies && input.IsGameKeyPressed(CombatHotKeyCategory.Jump)) Grounds.Press(player, mission.CurrentTime);
                bool melee = Fighter.HasMeleeInHand(player), ranged = !melee && Fighter.HasRangedInHand(player);
                if (mounted && Features.Stance && Lock.Ready) ReleaseLock(__instance, player);
                bool qDown = input.IsKeyDown(LockKey), middleDown = input.IsGameKeyDown(CombatHotKeyCategory.LockTarget);
                KeyEvent lockKey = LockPress.Update(qDown || middleDown, dt);
                // A tap is told as the key comes up, so remember which one it was.
                if (qDown || middleDown) _middle = middleDown && !qDown;
                // In the newer hold middle mouse is the takedown, and the camera stays on the man he holds.
                bool contest = Grappling.InContest(player.Index);
                if (contest && Grappling.TryGetPartner(player.Index, out int partner)) Lock.On(partner);
                bool getsReady = GetsReady(input, player, melee, contest, qDown || middleDown, mission.CurrentTime);
                UpdateLock(__instance, mission, player, contest || Readying.KeySpent ? KeyEvent.None : lockKey, dt, melee && !mounted, getsReady);

                // With a bow in hand nothing plays by itself; a bash begun before must not keep the guard key down.
                if (!melee) Moves.Reset();
                float now = mission.CurrentTime;
                bool inStance = !Features.Stance || mounted || Lock.Ready;
                // Alt with the wheel still changes weapon: by default the only other keys for that are on the numpad.
                bool changeWeapon = input.IsKeyDown(InputKey.LeftAlt);
                bool rawWheelUp = !changeWeapon && input.IsKeyPressed(InputKey.MouseScrollUp);
                Committing.See(player, now);
                bool busy = Committing.Busy(player, now);
                Swing swing = Fighter.SwingOf(player);

                if (melee) NextSide.See(SideOf(player.PlayerAttackDirection()), SwingFlick.Update(input.GetMouseMoveX(), -input.GetMouseMoveY(), dt, Side.None, Choices.SideTurns) != Side.None, now);
                bool attackDown = input.IsGameKeyDown(CombatHotKeyCategory.Attack), defendDown = input.IsGameKeyDown(CombatHotKeyCategory.Defend);
                _attackDown = attackDown;
                bool shift = Features.Sprint && !mounted && (melee || ranged) && input.IsKeyDown(SprintKey) && Fighter.MoveInput(player).y > 0.3f;
                bool wantsSprint = shift && !busy && swing == Swing.None && Moves.Playing == Move.None && !QuickStep.Active
                    && (!inStance || !attackDown && (!melee || !defendDown && !rawWheelUp));
                _sprintOverride = Features.Stance && Lock.Ready && wantsSprint;
                bool canFight = inStance && !SprintOverridesStance && !Readying.Waiting;

                _stabPressed = melee && canFight && rawWheelUp;
                float skill = Fighter.SkillOf(player, Fighter.WeaponOf(player));
                _byHand = Features.OwnBlock && melee && !mounted && canFight;
                Facing = Find(Lock.Target) ?? ((_byHand || Lock.Ready && melee) ? StepAttacks.Ahead(player) : null);
                if (Grapples(input, mission, player, melee, canFight, dt, now)) return;

                bool parryHeld = (Lock.Locked || Lock.Ready || _byHand) && melee && canFight && defendDown;
                _short = TimedBlocks.For(player);
                if (_short) parryHeld = ShortBlocks(input, player, canFight && defendDown && (!_defendDown || Readying.GoesAhead), !busy && swing != Swing.Release && !QuickStep.Active, dt, now);
                _defendDown = defendDown;
                if (!_short && parryHeld && !_parryHeld)
                {
                    bool parries = !busy && !(Features.Commit && !Fighter.HasShield(player) && GuardDirection.StabComes(Facing));
                    if (parries) Parry.Press(now);
                    TestLog.Write(parries ? "parry pressed" : busy ? "parry pressed, but he is still busy" : "ready to sweep");
                }
                if (!canFight || _short) Parry.Cancel();
                _parryHeld = parryHeld;
                // Held on, it was meant as a guard.
                if (canFight && !_short && Parry.Missed(now, skill, Exhaustion.Timing(Exertion.Tired)) && !(_byHand && (parryHeld || !Choices.TapMissOpens)))
                {
                    Exertion.Spend(Tuning.MissedParryCost, now);
                    Committing.Open(now);
                    Men.Tell(player.Index, Choices.MissedParryOpens);
                    busy = Committing.Busy(player, now);
                    if (busy) TestLog.Show("the parry met nothing; you are open");
                }

                if (swing == Swing.Release && _lastSwing != Swing.Release && melee)
                {
                    bool stab = Fighter.IsStab(player, player.GetCurrentActionDirection(Fighter.UpperBody));
                    if (Features.Exhaustion) Men.Strikes(player, stab, now); else Exertion.Spend(Fighter.BlowCost(player, stab), now);
                }
                _lastSwing = swing;
                Exertion.Tick(player, wantsSprint && !_stabPressed, now, dt);
                KeyFilter.HideZoom = shift && (!ranged || wantsSprint);

                // Space steps while in ready stance with a melee weapon on foot; otherwise the game jumps as always.
                bool steps = Features.Step && (Features.Stance ? Lock.Ready : Lock.Locked) && melee && !mounted && !SprintOverridesStance;
                KeyFilter.HideJump = steps || busy || _spaceDead || _lies;
                if (steps && !busy && !_spaceDead && !_lies && input.IsGameKeyPressed(CombatHotKeyCategory.Jump)) QuickStep.Start(mission, player, Find(Lock.Target) ?? Facing);

                KeyFilter.HideLockTarget = true;
                KeyFilter.HideWheelUp = melee && !changeWeapon && KeyFilter.WheelUpChangesWeapon();

                if (ranged)
                {
                    GuardDirection.Before(player, null, now, false);
                    MoveGuard(input, false, dt, now);
                    bool cancelDraw = Aiming.PlayerTick(player, canFight, now, dt);
                    bool allowReload = !canFight && !SprintOverridesStance && Fighter.CrossbowNeedsReload(player);
                    KeyFilter.HideAttack = !canFight && !allowReload;
                    KeyFilter.HideKick = !canFight;
                    if (cancelDraw) KeyFilter.Defend = true;
                    if (!inStance && !allowReload && input.IsGameKeyPressed(CombatHotKeyCategory.Attack))
                        HintStance(now, "press Q for shooting stance");
                    KeyFilter.Active = true;
                    return;
                }

                Aiming.StopPlayer(player);
                // While he gets ready the game may see the button, so that a blow can go ahead afterwards; its flags are taken away below.
                KeyFilter.HideAttack = melee && !canFight && !Readying.Waiting;
                KeyFilter.HideKick = melee && !canFight;
                if (melee && !inStance && (input.IsGameKeyPressed(CombatHotKeyCategory.Attack) || input.IsGameKeyPressed(CombatHotKeyCategory.Defend) || rawWheelUp))
                    HintStance(now, "press Q for combat stance");

                if (!canFight || QuickStep.Active || busy) KeyFilter.Defend = false;
                else if (Moves.Playing == Move.Bash) KeyFilter.Defend = true;
                else if (_byHand) KeyFilter.Defend = parryHeld;
                else if ((Lock.Locked || Lock.Ready) && melee)
                    KeyFilter.Defend = parryHeld || (Choices.Block == BlockBy.Game && !Exertion.Sprinting && !attackDown && Moves.Playing == Move.None && !_stabPressed && swing == Swing.None);
                GuardDirection.Before(player, melee && canFight ? _byHand ? Facing : Features.OwnBlock ? null : Find(Lock.Target) : null, now, _byHand);
                GuardDirection.Short(_short, _short ? TimedBlocks.Of(player, now) : null, _blockSide);
                if (!_short) MoveGuard(input, parryHeld && !busy, dt, now);
                // A bash needs the guard where it is.
                if (Moves.Playing != Move.Bash) GuardDirection.Hold(player, KeyFilter.Defend == true);
                if (GuardDirection.LetGo) KeyFilter.Defend = false;
                KeyFilter.Active = true;
            }
            catch (Exception e) { Fail(e); }
        }

        /// <summary>The attack button itself, as last seen.</summary>
        private static bool _attackDown;

        private static void AfterControls()
        {
            KeyFilter.Active = false;
            Agent player = Agent.Main;
            if (_failed || Idle || _mission == null || player == null || !player.IsActive()) return;
            try
            {
                bool mounted = player.MountAgent != null;
                bool inStance = !Features.Stance || mounted || Lock.Ready;
                bool canFight = inStance && !SprintOverridesStance && !Readying.Waiting;
                if (RiderSeizing.IsPulling(player.Index)) { if (Choices.SwingsGo) Moves.Used(); RiderSeizing.HoldPlayer(player); return; }
                if (!Fighter.HasMeleeInHand(player))
                {
                    if (Fighter.HasRangedInHand(player) && !canFight)
                    {
                        bool allowReload = !SprintOverridesStance && Fighter.CrossbowNeedsReload(player);
                        Flags flags = player.MovementFlags, gated = allowReload ? flags : flags & ~Flags.AttackMask;
                        if (Aiming.CancellingDraw) gated = (gated & ~Flags.AttackMask) | Flags.DefendBlock | Flags.DefendUp;
                        if (gated != flags) player.MovementFlags = gated;
                        player.EventControlFlags &= ~Agent.EventControlFlag.Kick;
                    }
                    return;
                }
                if (Grappling.Binds(player.Index)) { if (Choices.SwingsGo) Moves.Used(); Grappling.HoldPlayer(player); return; }
                Flags before = player.MovementFlags;
                Swing swing = Fighter.SwingOf(player);
                bool canStab = Fighter.CanStab(player), canBash = Features.Bash && Fighter.CanBash(player);
                Agent.ActionStage stage = player.GetCurrentActionStage(Fighter.UpperBody);
                ControlOutput output = Moves.Step(new ControlInput
                {
                    Now = _mission.CurrentTime,
                    Locked = Lock.Locked || (Features.Stance && !mounted && Lock.Ready),
                    Unready = !canFight,
                    GetsReady = Readying.Waiting,
                    Wanted = SideNow(Read(before), swing),
                    StabPressed = _stabPressed,
                    CanStab = canStab,
                    CanBash = canBash,
                    Shield = Fighter.HasShield(player),
                    GuardUp = stage == Agent.ActionStage.Defend || stage == Agent.ActionStage.DefendParry,
                    Stepping = QuickStep.Active,
                    ParryHeld = _parryHeld,
                    ByHand = _byHand || Features.OwnBlock,
                    Sprinting = SprintOverridesStance,
                    Commit = Features.Commit && !mounted,
                    OneSwing = Features.Commit && Choices.SwingsGo && !Fighter.Couches(player),
                    ButtonDown = _attackDown,
                    Frozen = Committing.Busy(player, _mission.CurrentTime),
                    FrozenFor = Math.Max(0f, Committing.BusyUntil(player.Index, _mission.CurrentTime) - _mission.CurrentTime),
                    GuardMoving = !_short && GuardMoves.TryGet(player.Index, out GuardMove guard) && guard.Crossing(_mission.CurrentTime),
                    WindUp = Features.Commit ? Committing.WindUpFor(player, false, _mission.CurrentTime) : 0f,
                    WindUpStab = Features.Commit ? Committing.WindUpFor(player, true, _mission.CurrentTime) : 0f,
                    Rests = Committing.Rests(player.Index, _mission.CurrentTime),
                    StepHolds = Committing.StepHolds(player, _mission.CurrentTime),
                    Swing = swing
                });
                if (_stabPressed && !canStab && !canBash) TestLog.Show("no stab and no bash with this");
                _stabPressed = false;
                if (output.LettingGo) Committing.LetsGo(player, _mission.CurrentTime);

                Flags after = before & ~Flags.AttackMask;
                bool ownGuard = false;
                if (!canFight) after &= ~Defends;
                else if (output.Attack != Attack.None) after = (after & ~Defends) | Write(output.Attack);
                else if (output.Guard && (before & Flags.DefendMask) == 0 && !GuardDirection.LetGo)
                {
                    // The controller didn't raise the guard although it saw the defend key down.
                    after |= player.GetDefendMovementFlag();
                    ownGuard = true;
                }
                else if (QuickStep.Active || ((Lock.Locked || Lock.Ready || _byHand) && !output.Guard) || Committing.Busy(player, _mission.CurrentTime)) after &= ~Defends;
                GuardDirection.After(player, canFight && output.Guard);
                if (canFight && output.Guard && (Lock.Locked || Lock.Ready || _byHand)) after = GuardDirection.Turned(after);
                if (after != before) player.MovementFlags = after;
                if (!canFight) player.EventControlFlags &= ~Agent.EventControlFlag.Kick;
                else if (output.Bash)
                {
                    // The game's kick; with the guard up the engine turns it into the weapon's bash.
                    player.EventControlFlags |= Agent.EventControlFlag.Kick;
                    Exertion.Spend(Tuning.BashCost, _mission.CurrentTime);
                    TestLog.Write("bash asked for");
                }
                Committing.HoldPlayer(player);
                TestLog.Player(player, before, after, output, ownGuard);
            }
            catch (Exception e) { Fail(e); }
        }

        /// <summary>The grapple key, and everything else while he holds someone, is held, or reaches out.</summary>
        /// <returns>True when nothing else of ours may use his keys in this tick.</returns>
        private static bool Grapples(IInputContext input, Mission mission, Agent player, bool melee, bool canFight, float dt, float now)
        {
            bool space = input.IsGameKeyDown(CombatHotKeyCategory.Jump), held = Features.Grapple && Grappling.InHold(player.Index);
            _spaceDead = Space.SpaceMeans(held || _lies, false, space) == HoldKeys.Space.Nothing && space;

            bool riderHandled = false;
            if (player.MountAgent == null && (canFight || RiderSeizing.IsPulling(player.Index)))
            {
                riderHandled = RiderSeizing.Player(mission, player, Find(Lock.Target), input.IsKeyDown(GrappleKey), input.IsKeyPressed(GrappleKey), now);
                if (RiderSeizing.IsPulling(player.Index))
                {
                    Moves.Reset();
                    Parry.Cancel();
                    TimedBlocks.Stop(player);
                    _defendDown = input.IsGameKeyDown(CombatHotKeyCategory.Defend);
                    GuardDirection.Before(player, null, now);
                    Exertion.Tick(player, false, now, dt);
                    _stabPressed = false;
                    _parryHeld = false;
                    _lastSwing = Fighter.SwingOf(player);
                    KeyFilter.HideAttack = KeyFilter.HideKick = KeyFilter.HideJump = KeyFilter.HideWheelUp = KeyFilter.HideLockTarget = true;
                    KeyFilter.Defend = false;
                    KeyFilter.Active = true;
                    return true;
                }
            }
            else RiderSeizing.Release(player.Index, now);

            if (!Features.Grapple || !melee || !canFight && !held && !Grappling.Binds(player.Index)) return false;

            float across = input.GetMouseMoveX(), up = -input.GetMouseMoveY();
            bool guards = input.IsGameKeyDown(CombatHotKeyCategory.Defend);
            Side side = HoldFlick.Update(across, up, dt, guards ? _holdGuard : _blowSide);
            if (side == Side.Down) side = Side.None;
            // With right mouse held the mouse moves his guard, otherwise his next swing.
            if (side != Side.None && !guards) _blowSide = side;
            if (_holdGuard == Side.None) _holdGuard = GuardDirection.Chosen;
            if (side != Side.None && guards) { _holdGuard = side; _holdGuardEnds = now + Tuning.GuardChoiceHolds; }
            else if (guards && now < _holdGuardEnds) _holdGuardEnds = now + Tuning.GuardChoiceHolds;

            float ahead = input.GetGameKeyAxis(GenericGameKeyContext.MovementAxisY), aside = input.GetGameKeyAxis(GenericGameKeyContext.MovementAxisX);
            bool wheel = !input.IsKeyDown(InputKey.LeftAlt) && input.IsKeyPressed(InputKey.MouseScrollUp);
            bool bound = Grappling.Player(mission, player, Find(Lock.Target), new HoldInput
            {
                Grapple = !riderHandled && input.IsKeyPressed(GrappleKey), Space = space, Forward = ahead > 0.3f, Back = ahead < -0.3f,
                Blow = _stabPressed || input.IsGameKeyDown(CombatHotKeyCategory.Attack), Parry = input.IsGameKeyPressed(CombatHotKeyCategory.Defend),
                X = aside, Y = ahead, MouseX = across, MouseY = up, Stab = wheel, Takedown = input.IsKeyPressed(InputKey.MiddleMouseButton),
                BlowSide = _blowSide, GuardSide = Choices.Guard == GuardTurns.Player || Choices.Guard != GuardTurns.ByItself && now < _holdGuardEnds ? _holdGuard : Side.None
            });
            if (!bound)
            {
                if (_holdSideKept) { _holdSideKept = false; _holdGuard = Side.None; }
                return false;
            }

            Moves.Reset();
            Parry.Cancel();
            TimedBlocks.Stop(player);
            _defendDown = input.IsGameKeyDown(CombatHotKeyCategory.Defend);
            GuardDirection.Before(player, null, now);
            _holdSideKept = true;
            Exertion.Tick(player, false, now, dt);
            _stabPressed = false;
            _parryHeld = guards;
            _lastSwing = Fighter.SwingOf(player);
            KeyFilter.Defend = false;
            KeyFilter.HideJump = KeyFilter.HideWheelUp = KeyFilter.HideLockTarget = true;
            KeyFilter.Active = true;
            return true;
        }

        private static bool _defendDown, _lies;

        /// <summary>
        /// Without a shield: each press of right mouse is one short block, to the side the mouse moved last. A movement just after the press still turns it.
        /// Holding the button does nothing more.
        /// </summary>
        /// <returns>True while his weapon is up.</returns>
        private static bool ShortBlocks(IInputContext input, Agent player, bool pressed, bool can, float dt, float now)
        {
            float across = input.GetMouseMoveX(), up = -input.GetMouseMoveY();
            Side moved = Flick.Update(across, up, dt, _blockSide);
            if (moved != Side.None && moved != Side.Down)
            {
                _blockSide = moved;
                if (Men.TryGetBlocks(player.Index, out BlockRow row) && row.Turn(moved, now)) TestLog.Write("block turned to " + moved);
            }
            // Out of the stance the press only gets him ready; the block, and its short time, begin when he can act.
            if (pressed)
            {
                bool begun = can && TimedBlocks.Press(player, _blockSide, now);
                TestLog.Write(begun ? "block " + _blockSide + ", counts for " + (TimedBlocks.Of(player, now).Ends - TimedBlocks.Of(player, now).Up).ToString("0.00") + " s"
                    : can ? "block pressed too soon after the last one" : "block pressed, but he is still busy");
            }
            return TimedBlocks.Of(player, now) is ShortBlock b && b.Shows(now);
        }

        /// <summary>
        /// Right mouse held and the mouse moved left, right or up: the guard goes to that side. When the locked enemy stabs, or may,
        /// the same movement sideways is a sweep and turns the stab aside if it passes in time.
        /// </summary>
        private static void MoveGuard(IInputContext input, bool held, float dt, float now)
        {
            if (!held)
            {
                if (_mouse != 0f || _mouseUp != 0f)
                    TestLog.Write("right mouse let go; quickest mouse movement in one tick: sideways " + _mouse.ToString("0.0") + ", up (below 0: down) " + _mouseUp.ToString("0.0"));
                _mouse = _mouseUp = 0f;
                _wish = Side.None;
                Flick.Reset();
                return;
            }
            GuardDirection.KeepChoice();
            // Screens count downwards, so up is below zero. A guess until the test log shows it.
            float across = input.GetMouseMoveX(), up = -input.GetMouseMoveY();
            if (Math.Abs(across) > Math.Abs(_mouse)) _mouse = across;
            if (Math.Abs(up) > Math.Abs(_mouseUp)) _mouseUp = up;
            Side moved = Flick.Update(across, up, dt, GuardDirection.Chosen);
            if (moved != Side.None && moved != Side.Down)
            {
                _wish = moved;
                _wished = now;
            }
            if (_wish == Side.None) return;
            GuardChoice choice = now - _wished > Tuning.FlickKeeps ? GuardChoice.None : GuardDirection.Choose(_wish);
            if (choice == GuardChoice.None)
            {
                if (now - _wished > Tuning.FlickKeeps) _wish = Side.None;
                return;
            }
            // With the guard in his hand every change looks like a sweep; only against a stab is it one.
            if (choice == GuardChoice.Swept && (!_byHand || GuardDirection.StabComes(Facing)))
            {
                // The press was the start of a sweep, not a parry.
                Parry.Cancel();
                Exertion.Spend(Tuning.SweepCost, now);
            }
            else Parry.Forgive();
            TestLog.Write((choice == GuardChoice.Swept ? "sweep, mouse to " : "guard moved by hand to ") + _wish);
            _wish = Side.None;
        }

        /// <summary>Runs even after an error in the game's controller.</summary>
        private static void ControlsDone()
        {
            KeyFilter.Active = false;
            GuardDirection.RestoreOption();
        }

        private static void BeforeLook(MissionMainAgentController __instance)
        {
            if (_failed || _mode == LookMode.Off) return;
            try { Aiming.ApplyCameraSway(__instance?.MissionScreen); }
            catch (Exception e) { Fail(e); }
        }

        private static void AfterLook(MissionMainAgentController __instance)
        {
            if (_failed) return;
            try
            {
                Agent player = Agent.Main;
                if (player != null && player.IsActive() && Committing.Frozen(player, out Vec3 facing))
                {
                    // Neither the mouse nor the lock-on turns him now; the camera may go on.
                    player.LookDirection = facing;
                    return;
                }
                if (!Lock.Locked || (_mode != LookMode.Camera && _mode != LookMode.LookDirection)) return;
                Agent target = Find(Lock.Target);
                if (player == null || target == null) return;
                Vec3 direction = target.GetChestGlobalPosition() - player.GetEyeGlobalPosition();
                direction.Normalize();
                if (_mode == LookMode.LookDirection)
                {
                    __instance.CustomLookDir = direction;
                    return;
                }
                player.LookDirection = direction;
                if (__instance.MissionScreen != null) __instance.MissionScreen.CameraBearing = direction.RotationZ;
            }
            catch (Exception e) { Fail(e); }
        }

        // ---- Lock-on and ready stance ----

        private static void HintStance(float now, string text)
        {
            if (now - _stanceHintAt < 2.5f) return;
            _stanceHintAt = now;
            TestLog.Show(text);
        }

        /// <summary>Attack or block on foot, out of the stance: he takes it and locks on. With a bow in hand, on a horse, in a hold or in a blow nothing happens.</summary>
        private static bool GetsReady(IInputContext input, Agent player, bool melee, bool contest, bool lockKey, float now)
        {
            bool wheel = !input.IsKeyDown(InputKey.LeftAlt) && input.IsKeyPressed(InputKey.MouseScrollUp);
            bool down = wheel || input.IsGameKeyDown(CombatHotKeyCategory.Attack) || input.IsGameKeyDown(CombatHotKeyCategory.Defend);
            bool may = Features.Stance && Choices.ButtonsReady && melee && player.MountAgent == null && !contest && !Grappling.Binds(player.Index) && !QuickStep.Active
                && !player.IsInBeingStruckAction && Fighter.SwingOf(player) == Swing.None && !Committing.Busy(player, now);
            bool waited = Readying.Waiting, takes = Readying.Step(Lock.Ready, may, down, lockKey, now);
            if (takes) TestLog.Write("ready by " + (wheel ? "the wheel" : input.IsGameKeyDown(CombatHotKeyCategory.Attack) ? "attack" : "block") + "; can act in " + Choices.ReadyTakes.ToString("0.00") + " s");
            else if (waited && !Readying.Waiting && Lock.Ready) TestLog.Write("ready now: " + (down ? "the button is still down and goes ahead" : "it was only a tap"));
            return takes;
        }

        private static void UpdateLock(MissionMainAgentController controller, Mission mission, Agent player, KeyEvent key, float dt, bool canLockTarget, bool getsReady)
        {
            int before = Lock.Target;
            bool wasReady = Lock.Ready;
            if (!canLockTarget && Lock.Locked) Lock.DropTarget();
            if (Lock.Locked)
            {
                Agent target = Find(Lock.Target);
                bool dead = target == null || !target.IsActive();
                TargetView? view = dead ? (TargetView?)null : See(mission, player, target);
                if (!Lock.Keep(view, dt, keepStance: Features.Stance) && dead && canLockTarget)
                {
                    Collect(mission, player);
                    Lock.Acquire(Views); // the target fell: go on with the next one, if any; else stay in ready stance
                }
            }
            if (getsReady)
            {
                // Like holding Q: the enemy under the dot, else the best one around, else nobody.
                SeeFrom(controller.MissionScreen, player);
                Collect(mission, player);
                Lock.Hold(Views);
            }
            else if (key != KeyEvent.None)
            {
                SeeFrom(controller.MissionScreen, player);
                if (canLockTarget) Collect(mission, player); else Views.Clear();
                bool hold = key == KeyEvent.Hold, wide = hold || !DotView.Shown;
                if (Features.Stance)
                {
                    if (hold)
                    {
                        if (!Lock.Hold(Views, canLockTarget) && canLockTarget && wasReady)
                            TestLog.Show(Lock.Locked ? "nobody else in reach" : "nobody in reach to lock on to");
                    }
                    else if (_middle && Lock.Ready && canLockTarget) { if (!Lock.TapLock(Views, wide)) TestLog.Show(wide ? "nobody to lock on to" : "nobody under the dot"); }
                    else Lock.Toggle(Views, wide, canLockTarget);
                }
                else if (!(hold && Lock.Locked ? Lock.Switch(Views) : Lock.Tap(Views, wide)))
                    TestLog.Show(Lock.Locked ? "nobody else in reach" : wide ? "nobody to lock on to" : "nobody under the dot");
            }

            if (Lock.Target != before || Lock.Ready != wasReady)
            {
                Agent now = Find(Lock.Target);
                if (!Lock.Ready) { TestLog.Show(Features.Stance ? "stance off" : "lock released"); ReleaseLock(controller, player); return; }
                if (now != null) TestLog.Show("locked on to " + now.Name);
                else if (!wasReady) TestLog.Show(canLockTarget ? "combat stance" : "shooting stance");
                else if (before != LockOn.None) { DropGameLock(controller); TestLog.Show(canLockTarget ? "combat stance (free look)" : "shooting stance"); }
            }
            if (Lock.Locked && _mode == LookMode.GameLock) SetGameLock(controller, Find(Lock.Target));
            else if (!Lock.Locked) DropGameLock(controller);
        }

        private static void DropGameLock(MissionMainAgentController controller)
        {
            if (_gameLockTouched) SetGameLock(controller, null);
            _gameLockTouched = false;
            if (_mode == LookMode.LookDirection) controller.CustomLookDir = Vec3.Zero;
        }

        private static void SetGameLock(MissionMainAgentController controller, Agent target)
        {
            if (!_gameLockTouched)
            {
                _gameLockWasEnabled = (bool)_lockEnabled.GetValue(controller);
                _gameLockTouched = true;
                TestLog.Write("the game's own lock-on was " + (_gameLockWasEnabled ? "on" : "off") + " in the options");
            }
            _lockEnabled.SetValue(controller, target != null || _gameLockWasEnabled);
            if (!ReferenceEquals(controller.LockedAgent, target)) _setLockedAgent.Invoke(controller, new object[] { target });
        }

        private static void ReleaseLock(MissionMainAgentController controller, Agent player)
        {
            Lock.Release();
            Moves.Reset();
            GuardDirection.Release();
            if (_gameLockTouched) SetGameLock(controller, null);
            _gameLockTouched = false;
            if (_mode == LookMode.LookDirection) controller.CustomLookDir = Vec3.Zero;
        }

        private static Agent Find(int index) => index == LockOn.None || _mission == null ? null : _mission.FindAgentWithIndex(index);

        /// <param name="dotOnly">Only those near the dot, for the many looks between two presses of the key.</param>
        private static void Collect(Mission mission, Agent player, bool dotOnly = false)
        {
            Views.Clear();
            foreach (Agent other in mission.Agents)
                if (other.IsHuman && other.IsActive() && other.IsEnemyOf(player)
                    && (other.Index == Lock.Target || other.Position.DistanceSquared(player.Position) <= Tuning.LockRange * Tuning.LockRange)
                    && (!dotOnly || FromDot(other) <= Choices.DotAngle))
                    Views.Add(See(mission, player, other));
        }

        // ---- The dot ----

        private static Vec3 _eye, _right, _up, _ahead;
        private static float _dotLooked = float.NegativeInfinity;
        private static DotSign _dot;

        /// <summary>The middle of the screen is where the camera looks, which is not quite where the player looks.</summary>
        private static void SeeFrom(MissionScreen screen, Agent player)
        {
            Camera camera = screen?.CombatCamera;
            if (camera != null)
            {
                MatrixFrame frame = camera.Frame;
                _eye = frame.origin; _right = frame.rotation.s; _up = frame.rotation.f; _ahead = -frame.rotation.u;
                return;
            }
            _eye = player.GetEyeGlobalPosition();
            _ahead = player.LookDirection;
            _right = Vec3.CrossProduct(_ahead, Vec3.Up);
            _right.Normalize();
            _up = Vec3.CrossProduct(_right, _ahead);
        }

        private static float FromDot(Agent other)
        {
            Vec3 feet = other.Position - _eye, head = other.GetEyeGlobalPosition() - _eye;
            return DotSight.Off(Vec3.DotProduct(feet, _right), Vec3.DotProduct(feet, _up), Vec3.DotProduct(feet, _ahead), Vec3.DotProduct(head, _up), Vec3.DotProduct(head, _ahead));
        }

        /// <summary>For the dot's look: what a tap on Q would do now. Changes nothing about the lock.</summary>
        public static DotSign SignFor(MissionScreen screen, Mission mission, Agent player)
        {
            if (!On || player.MountAgent != null || !Fighter.HasMeleeInHand(player)) return DotSign.Hidden;
            float now = mission.CurrentTime;
            if (now >= _dotLooked && now - _dotLooked < Tuning.DotEvery && (_dot == DotSign.Locked) == Lock.Locked) return _dot;
            _dotLooked = now;
            SeeFrom(screen, player);
            Collect(mission, player, dotOnly: true);
            return _dot = DotSight.Sign(Lock.Target, LockOn.UnderDot(Views, Lock.Target));
        }

        private static TargetView See(Mission mission, Agent player, Agent other)
        {
            Vec3 eye = player.GetEyeGlobalPosition(), chest = other.GetChestGlobalPosition();
            Vec3 to = chest - eye;
            float distance = to.Normalize();
            float angle = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Vec3.DotProduct(to, player.LookDirection))));
            bool hidden = mission.Scene.RayCastForClosestEntityOrTerrain(eye, chest, out float hit) && hit < distance - 0.5f;
            return new TargetView(other.Index, distance, angle, !hidden, ReferenceEquals(other.GetTargetAgent(), player), FromDot(other));
        }

        // ---- Engine flags ----

        private static Attack Read(Flags flags) =>
            (flags & Flags.AttackLeft) != 0 ? Attack.Left
            : (flags & Flags.AttackRight) != 0 ? Attack.Right
            : (flags & Flags.AttackUp) != 0 ? Attack.Top
            : (flags & Flags.AttackDown) != 0 ? Attack.Stab : Attack.None;

        private static Attack SideOf(Agent.UsageDirection side) => side == Agent.UsageDirection.AttackLeft ? Attack.Left : side == Agent.UsageDirection.AttackRight ? Attack.Right
            : side == Agent.UsageDirection.AttackUp ? Attack.Top : side == Agent.UsageDirection.AttackDown ? Attack.Stab : Attack.None;

        /// <summary>With the movement keys choosing the side (the game's third way) the mouse has no say.</summary>
        private static Attack SideNow(Attack wanted, Swing swing)
        {
            if (Choices.SideTurns <= 0f || BannerlordConfig.AttackDirectionControl == 2) return wanted;
            Attack side = NextSide.Of(wanted);
            if (side != wanted && _toldSides++ < 100) TestLog.Write("the mouse moved too little for another side: the game says " + wanted + ", the swing stays " + side);
            if (NextSide.OnlyWhenPressed && !_saidSides) { _saidSides = true; TestLog.Write("the game tells the side of a swing only with the button down"); }
            if (swing == Swing.Ready) NextSide.Begun();
            return side;
        }

        private static int _toldSides;

        private static Flags Write(Attack attack) =>
            attack == Attack.Left ? Flags.AttackLeft
            : attack == Attack.Right ? Flags.AttackRight
            : attack == Attack.Top ? Flags.AttackUp
            : attack == Attack.Stab ? Flags.AttackDown : Flags.None;

        /// <summary>After an error this moment goes to the game's own controls; after many, the rest of the battle.</summary>
        private static void Fail(Exception e)
        {
            _failed = Features.Fails("your controls", e);
            _sprintOverride = false;
            KeyFilter.Clear();
            GuardDirection.Reset();
            QuickStep.Reset();
            try
            {
                Agent player = Agent.Main;
                if (player != null) RiderSeizing.Release(player.Index, _mission?.CurrentTime ?? _lastTick);
                Exertion.Stop(player);
                Committing.Release(player);
                Aiming.StopPlayer(player);
            }
            catch (Exception again) { TestLog.Write(again.ToString()); }
            if (!_failed) return;
            TestLog.Show("errors kept happening; back to the game's own controls (see Reports\\combat-test.txt)");
            TestLog.Write(e.ToString());
        }
    }
}
