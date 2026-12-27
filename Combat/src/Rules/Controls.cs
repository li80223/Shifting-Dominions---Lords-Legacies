namespace OverhaulCombat
{
    /// <summary>The attacks a player can choose. The engine's own "down" attack is the stab.</summary>
    public enum Attack { None, Left, Right, Top, Stab }

    /// <summary>What the engine's attack animation is doing.</summary>
    public enum Swing { None, Ready, Release }

    /// <summary>An attack that plays by itself after one press.</summary>
    public enum Move { None, Stab, Top, Bash }

    public struct ControlInput
    {
        public float Now;
        public bool Locked;
        /// <summary>The attack the game itself wants this tick, from the attack button and the mouse; Stab stands for the engine's "down".</summary>
        public Attack Wanted;
        /// <summary>Wheel up: a stab, or a bash for weapons without one.</summary>
        public bool StabPressed;
        /// <summary>The weapon has a thrust on the engine's "down" attack.</summary>
        public bool CanStab;
        /// <summary>He could bash: on foot, and with something that has a guard.</summary>
        public bool CanBash;
        /// <summary>He has a shield on his arm.</summary>
        public bool Shield;
        /// <summary>The engine shows his guard as up.</summary>
        public bool GuardUp;
        /// <summary>The parry button is down.</summary>
        public bool ParryHeld;
        /// <summary>A sprinter doesn't hold a guard.</summary>
        public bool Sprinting;
        /// <summary>In the middle of a quick step: no guard and no attack, but the attack button is remembered.</summary>
        public bool Stepping;
        public Swing Swing;
        /// <summary>Attacks are committed. Then an attack that was started runs through its wind-up.</summary>
        public bool Commit;
        /// <summary>One press gives one swing: it goes by itself at the end of its wind-up, whether the button is still down or not. Its side is fixed as the wind-up starts.</summary>
        public bool OneSwing;
        /// <summary>The attack button itself is down, whatever the game makes of it.</summary>
        public bool ButtonDown;
        /// <summary>Frozen in his own swing, its recovery, or a parry that missed.</summary>
        public bool Frozen;
        /// <summary>His guard is on its way to another side; it gets there before he attacks.</summary>
        public bool GuardMoving;
        /// <summary>He can't begin an attack yet: he has just taken one back, or had one stopped by a block in time. The button is remembered for a moment.</summary>
        public bool Rests;
        /// <summary>The shortest wind-up of his weapon, for a swing and for a stab.</summary>
        public float WindUp, WindUpStab;
        /// <summary>Our own block: the guard is up only while the parry button is held, locked on or not.</summary>
        public bool ByHand;
        /// <summary>Seconds until he can move again, while Frozen; 0 when that isn't known.</summary>
        public float FrozenFor;
        /// <summary>He steps with this blow, or we don't know yet whether he does: it stays drawn.</summary>
        public bool StepHolds;
        /// <summary>On foot outside the combat-ready stance: no attack, stab, bash or block is allowed.</summary>
        public bool Unready;
        /// <summary>Unready only for a moment longer: a button that stays down goes ahead after it.</summary>
        public bool GetsReady;
    }

    public struct ControlOutput
    {
        public Attack Attack;
        public bool Guard;
        /// <summary>For one tick: ask the engine for its bash. The guard is up in the same tick.</summary>
        public bool Bash;
        /// <summary>The blow goes as soon as it may: the button is up, or it plays by itself.</summary>
        public bool LettingGo;
    }

    /// <summary>
    /// Turns the player's buttons into one attack or a guard each tick:
    /// - the attack button gives left, right or top, never the stab;
    /// - wheel up stabs: it readies itself, then lets go. Without a stab it bashes: guard up first, then the bash;
    /// - the guard is up only while the parry button is held (ByHand); with the game's block, whenever locked on and no attack is under way;
    /// - the parry button cancels an attack that hasn't been let go yet;
    /// - committed, an attack lasts at least its wind-up, and once let go nothing else can be done until it is over;
    /// - one swing for one press (OneSwing): it goes at the end of the wind-up, and the button must come up before the next;
    /// - the attack button during a quick step gives the attack that suits the weapon as the step ends.
    /// </summary>
    public sealed class Controls
    {
        private Move _playing, _next;
        private bool _sawReady, _bashSent, _followStep, _waitForRelease;
        private float _started, _bashAt;
        private float _nextUntil = float.NegativeInfinity;
        private Attack _aim;
        private bool _aimShown;
        private float _aimAsked, _aimReady;

        /// <summary>An attack is playing by itself.</summary>
        public Move Playing => _playing;

        public void Reset()
        {
            _playing = _next = Move.None;
            _aim = Attack.None;
            _followStep = false;
            _nextUntil = float.NegativeInfinity;
        }

        /// <summary>The button was used for something else, such as a blow in a hold: it must come up before it means a swing.</summary>
        public void Used() { Reset(); _waitForRelease = true; }

        public ControlOutput Step(in ControlInput input)
        {
            if (input.Unready)
            {
                Reset();
                _waitForRelease = input.Wanted != Attack.None && !input.GetsReady;
                return default;
            }
            if (input.Wanted == Attack.None && !input.ButtonDown) _waitForRelease = false;
            Attack wanted = _waitForRelease ? Attack.None : input.Wanted;

            // Clicking on through his own blow must not line up the next one.
            bool early = Choices.FreshPress && input.Commit && input.Frozen && input.FrozenFor > Tuning.PressEarly;
            if (input.StabPressed && !early && (input.CanStab || input.CanBash)) Ask(input.CanStab ? Move.Stab : Move.Bash, input.Now);
            if (input.Stepping)
            {
                _playing = Move.None;
                if (wanted != Attack.None) _followStep = true;
                if (input.ParryHeld) Reset();
                else if (_next != Move.None) _nextUntil = input.Now + Tuning.StabBuffer;
                return default;
            }
            if (input.Commit && input.Frozen)
            {
                _playing = Move.None;
                _aimShown = false;
                if (early) { _aim = _next == Move.None || wanted != Attack.None ? Attack.None : _aim; _waitForRelease |= wanted != Attack.None; }
                else if (wanted != Attack.None) { _aim = wanted == Attack.Stab ? Attack.Top : wanted; _aimAsked = input.Now; }
                return default;
            }
            if (input.ParryHeld)
            {
                // He took a swing back: the button that is still down doesn't start it again.
                if (input.OneSwing && _aim != Attack.None) _waitForRelease = true;
                Reset();
                return new ControlOutput { Guard = input.Locked || input.ByHand };
            }
            if (_followStep)
            {
                _followStep = false;
                // The button is still down from the step; it must not start a second attack by itself.
                _waitForRelease = input.Wanted != Attack.None;
                wanted = Attack.None;
                Move follow = OverhaulCombat.Step.Follow(input.Shield, input.CanStab);
                if (_next == Move.None && (follow != Move.Bash || input.CanBash)) Ask(follow, input.Now);
            }

            if (_playing == Move.None && _next != Move.None && input.Now <= _nextUntil && input.Swing == Swing.None && !input.Rests && Possible(_next, input))
            {
                _playing = _next;
                _next = Move.None;
                _sawReady = _bashSent = false;
                _started = input.Now;
            }
            if (_playing == Move.Bash) return Bash(input);
            if (_playing != Move.None)
            {
                if (input.Swing == Swing.Ready && !_sawReady) { _sawReady = true; _aimReady = input.Now; }
                float held = input.Now - _started;
                bool pulledBack = !input.Commit && !input.OneSwing || (input.Now - _aimReady >= (_playing == Move.Stab ? input.WindUpStab : input.WindUp) && !input.StepHolds);
                if ((!_sawReady || !pulledBack || held < Tuning.StabHold) && held < Tuning.StabTimeout + (input.StepHolds ? StepIn.Takes : 0f) && Possible(_playing, input))
                    return new ControlOutput { Attack = _playing == Move.Stab ? Attack.Stab : Attack.Top, LettingGo = input.Commit && _sawReady };
                _playing = Move.None;
                return default;
            }

            Attack attack = wanted == Attack.Stab ? Attack.Top : wanted;
            if (input.Commit || input.OneSwing) attack = WindUp(attack, input);
            return new ControlOutput
            {
                Attack = attack,
                LettingGo = input.Commit && (wanted == Attack.None || input.OneSwing) && attack != Attack.None && _aimShown && input.Swing == Swing.Ready,
                Guard = input.Locked && !input.ByHand && !input.Sprinting && attack == Attack.None && input.Swing == Swing.None
            };
        }

        /// <summary>
        /// The attack button may be let go early: the attack still takes its wind-up. With OneSwing the button makes no difference once the
        /// wind-up began; without it the aim can move until the end. While the guard is on its way, the attack waits for it.
        /// </summary>
        private Attack WindUp(Attack wanted, in ControlInput input)
        {
            if (wanted != Attack.None && !(input.OneSwing && _aim != Attack.None && _aimShown))
            {
                if (_aim == Attack.None) _aimShown = false;
                _aim = wanted;
                _aimAsked = input.Now;
            }
            if (_aim == Attack.None) return Attack.None;
            if (input.Swing == Swing.None && (input.GuardMoving || input.Rests))
            {
                if (input.Now - _aimAsked > Tuning.AttackBuffer) _aim = Attack.None;
                return Attack.None;
            }
            if (input.Swing == Swing.Ready && !_aimShown) { _aimShown = true; _aimReady = input.Now; }
            bool over = _aimShown ? (input.Now - _aimReady >= input.WindUp && !input.StepHolds) || input.Swing != Swing.Ready : input.Now - _aimAsked > Tuning.AttackBuffer;
            Attack attack = _aim;
            if ((wanted == Attack.None || input.OneSwing) && over)
            {
                _aim = attack = Attack.None;
                _waitForRelease |= input.OneSwing;
            }
            return attack;
        }

        private ControlOutput Bash(in ControlInput input)
        {
            var output = new ControlOutput { Guard = true };
            if (!_bashSent)
            {
                if (input.GuardUp)
                {
                    _bashSent = output.Bash = true;
                    _bashAt = input.Now;
                }
                else if (input.Now - _started >= Tuning.BashTimeout || !input.CanBash) _playing = Move.None;
            }
            else if (input.Now - _bashAt >= Tuning.BashHold) _playing = Move.None;
            if (_playing == Move.None) output.Guard = input.Locked && !input.ByHand;
            return output;
        }

        private void Ask(Move move, float now)
        {
            _next = move;
            _nextUntil = now + Tuning.StabBuffer;
        }

        private static bool Possible(Move move, in ControlInput input) => move == Move.Stab ? input.CanStab : move != Move.Bash || input.CanBash;
    }
}
