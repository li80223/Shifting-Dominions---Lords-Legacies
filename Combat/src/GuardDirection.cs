using System;
using System.Linq;
using HarmonyLib;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// While locked on, turns the guard towards the locked enemy's swings, and sweeps it across when the player flicks the mouse. The game has an automatic block direction, but it looks
    /// at every enemy; we switch it on while the player's controller runs and answer for the locked enemy alone. If the game never
    /// asks, and during a sweep, we set the direction ourselves.
    /// </summary>
    public static class GuardDirection
    {
        private const int Automatic = 2;
        private const int TicksWithoutQuestion = 10;

        private static readonly GuardTurn Turn = new GuardTurn();
        private static readonly GuardHold Holding = new GuardHold();
        private static Side _asked, _shown;
        private static float _askedAt;
        private static int _target = LockOn.None, _unasked;
        private static float _now, _seconds, _skill;
        private static int? _option;
        private static bool _said, _on;

        /// <summary>The player's option leaves the guard to the game; then its moves are not his own.</summary>
        public static bool GameTurns => BannerlordConfig.DefendDirectionControl == Automatic;

        public static void Apply(Harmony harmony)
        {
            var answer = new HarmonyMethod(typeof(GuardDirection), nameof(Answer));
            harmony.Patch(AccessTools.Method(typeof(CustomBattleAutoBlockModel), "GetBlockDirection") ?? throw new MissingMethodException("CustomBattleAutoBlockModel", "GetBlockDirection"), postfix: answer);
            // The campaign has its own copy, in a library that is only loaded with the campaign's module.
            Type campaign = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SandBox")?.GetType("SandBox.GameComponents.SandboxAutoBlockModel");
            var method = campaign == null ? null : AccessTools.DeclaredMethod(campaign, "GetBlockDirection");
            if (method != null) harmony.Patch(method, postfix: answer);
        }

        public static void Reset()
        {
            RestoreOption();
            Turn.Reset();
            Release();
            Holding.Reset();
            _unasked = 0;
            _said = false;
        }

        /// <summary>The side the player's guard is on, or would be raised to, and whether it is there now. For the mark at the dot.</summary>
        public static Side Shown(float now, out bool up)
        {
            if (_on && _short)
            {
                up = _block != null && _block.Covers(now);
                return _block != null && _block.Shows(now) ? _block.Side : _next;
            }
            up = _on && Turn.Move.Covers(now);
            return _on && Features.OwnBlock ? Turn.Side : Side.None;
        }

        public static Side Chosen => _short ? _next : Turn.Side;

        private static ShortBlock _block;
        private static bool _short;
        private static Side _next = Side.Right;

        /// <summary>Main thread, each tick: he has only short blocks, this is the one he is in, and the next goes to that side.</summary>
        public static void Short(bool only, ShortBlock block, Side next) { _short = only; _block = only ? block : null; _next = next; }

        private static bool Blocking(float now) => _short && _block != null && _block.Shows(now);

        /// <summary>The side the engine is to show.</summary>
        private static Side Asks() => Blocking(_now) ? _block.Side : Turn.ForEngine(_now, _skill);

        /// <summary>
        /// Before the game's controller runs. With our own block the guard is always his, locked on or not, and the game's option for the block
        /// direction is neither read nor touched. Otherwise no target means the game decides, as always.
        /// </summary>
        public static void Before(Agent player, Agent target, float now, bool own = false)
        {
            if (!Features.TurnGuard || target == null && !own) { Release(); return; }
            try
            {
                if (!own && target.Index != _target) Turn.Reset();
                if (own && !_on) Fresh();
                Turn.RunsItsCourse = Features.Commit;
                _on = true;
                _target = target?.Index ?? LockOn.None;
                _now = now;
                _seconds = Features.GuardSpeed ? GuardMoves.SecondsFor(player) : 0f;
                _skill = Fighter.SkillOf(player, Fighter.WeaponOf(player));
                Agent.UsageDirection attack = target?.GetCurrentActionDirection(Fighter.UpperBody) ?? Agent.UsageDirection.None;
                bool attacks = target != null && Fighter.Attacks(target) && ToSide(attack) != Side.None;
                Turn.See(attacks ? ToSide(attack) : Side.None, attacks && Fighter.IsStab(target, attack), now, _seconds, !Features.Stabs);
                if (!own && !GameTurns)
                {
                    _option = BannerlordConfig.DefendDirectionControl;
                    BannerlordConfig.DefendDirectionControl = Automatic;
                }
            }
            catch (Exception e) { TurnOff(e); }
        }

        /// <summary>He has his guard back in his hand, after a bow or a horse: it is down, on the side he used last.</summary>
        private static void Fresh() => Turn.Lower();

        /// <summary>The player moved the mouse to a side while he held right mouse.</summary>
        public static GuardChoice Choose(Side side) =>
            Features.TurnGuard && _on ? Turn.Choose(side, _now, _seconds, Features.Stabs) : GuardChoice.None;

        public static void KeepChoice() => Turn.KeepChoice(_now);

        /// <summary>The guard is let go this tick, so that the engine raises it on its new side.</summary>
        public static bool LetGo { get; private set; }

        /// <summary>Before the controller, once the side is known. In the game's block a shield covers the whole front on any side, so there it is never let go.</summary>
        public static void Hold(Agent player, bool up)
        {
            LetGo = false;
            if (!Features.TurnGuard || !_on || !Features.OwnBlock && Fighter.HasShield(player)) { Holding.Ask(false, Side.None, Side.None, _now); return; }
            Agent.ActionStage stage = player.GetCurrentActionStage(Fighter.UpperBody);
            _shown = stage == Agent.ActionStage.Defend || stage == Agent.ActionStage.DefendParry ? ToGuard(player.GetCurrentActionDirection(Fighter.UpperBody)) : Side.None;
            Side side = Asks();
            if (side != _asked) { _asked = side; _askedAt = _now; }
            float gap = Holding.Gap;
            LetGo = !Holding.Ask(up, side, _shown, _now) && up;
            if (Holding.Gap != gap) TestLog.Write("the engine kept the guard " + _shown + " instead of " + side + "; letting go for " + Holding.Gap.ToString("0.00") + " s now");
        }

        /// <summary>For the test log, when a blow got through.</summary>
        public static string State() => !_on ? "not our guard"
            : "guard asked for " + _asked + " since " + (_now - _askedAt).ToString("0.00") + " s, the engine held " + _shown + (LetGo ? ", let go to turn" : "") + ", " + (_short ? TimedBlocks.Timing(_block, _now) : Turn.Move.To == Side.None ? "down" : Turn.Move.Covers(_now) ? "up" : "on its way") + (_target == LockOn.None ? ", nobody watched" : ", enemy " + _target + " watched");

        /// <summary>After the controller: whether the guard is up this tick.</summary>
        public static void After(Agent player, bool up)
        {
            if (!Features.TurnGuard || !_on) return;
            if (_short) { GuardMoves.OwnShort(player, Blocking(_now) ? _block.Side : Side.None, _now); return; }
            Turn.Hold(up, _now, _seconds);
            GuardMoves.Own(player, Turn.Move);
        }

        /// <summary>The locked enemy is about to stab: the right mouse button then readies a sweep and is no parry.</summary>
        public static bool StabComes(Agent target)
        {
            if (!Features.Stabs || target == null || !Fighter.Attacks(target)) return false;
            return Fighter.IsStab(target, target.GetCurrentActionDirection(Fighter.UpperBody));
        }

        public static string Describe() => !_on ? "" : Turn.Side + (Turn.Move.Covers(_now) ? "" : " (on its way)");

        /// <summary>No longer locked on: the guard is the game's business again.</summary>
        public static void Release()
        {
            _target = LockOn.None;
            _on = LetGo = _short = false;
            _block = null;
            GuardMoves.Release();
        }

        /// <summary>After the controller, also after an error in it: the player's own option comes back.</summary>
        public static void RestoreOption()
        {
            if (!_option.HasValue) return;
            BannerlordConfig.DefendDirectionControl = _option.Value;
            _option = null;
        }

        /// <summary>The guard flags for the engine, corrected only when the game didn't ask us.</summary>
        public static Flags Turned(Flags flags)
        {
            if (!Features.TurnGuard || !_on) return flags;
            if (LetGo) return flags & ~(Flags.DefendMask | Flags.DefendBlock);
            // In a sweep every moment counts, so we don't leave it to the game.
            if (!Features.OwnBlock && !Turn.Sweeping(_now))
            {
                if (_unasked < TicksWithoutQuestion) { _unasked++; return flags; }
                Say("the game doesn't ask for a guard direction; we set it ourselves");
            }
            Side side = Asks();
            return (flags & ~Flags.DefendMask) | (side == Side.Left ? Flags.DefendLeft : side == Side.Right ? Flags.DefendRight : side == Side.Up ? Flags.DefendUp : Flags.DefendDown);
        }

        private static void Answer(ref Agent.UsageDirection __result)
        {
            if (!Features.TurnGuard || !_on) return;
            _unasked = 0;
            Say("the game asks for a guard direction, and gets ours");
            // The game wants to hear the attack, not the guard against it.
            Side attack = GuardTurn.Against(Asks());
            __result = attack == Side.Left ? Agent.UsageDirection.AttackLeft : attack == Side.Right ? Agent.UsageDirection.AttackRight
                : attack == Side.Up ? Agent.UsageDirection.AttackUp : Agent.UsageDirection.AttackDown;
        }

        private static void Say(string line)
        {
            if (_said) return;
            _said = true;
            TestLog.Write(line);
        }

        private static void TurnOff(Exception e)
        {
            Release();
            Features.TurnOff(ref Features.TurnGuard, "turning the guard", e);
        }

        internal static Side ToGuard(Agent.UsageDirection direction) =>
            direction == Agent.UsageDirection.DefendUp ? Side.Up : direction == Agent.UsageDirection.DefendDown ? Side.Down
            : direction == Agent.UsageDirection.DefendLeft ? Side.Left : direction == Agent.UsageDirection.DefendRight ? Side.Right : Side.None;

        internal static Side ToSide(Agent.UsageDirection direction) =>
            direction == Agent.UsageDirection.AttackUp ? Side.Up : direction == Agent.UsageDirection.AttackDown ? Side.Down
            : direction == Agent.UsageDirection.AttackLeft ? Side.Left : direction == Agent.UsageDirection.AttackRight ? Side.Right : Side.None;
    }
}
