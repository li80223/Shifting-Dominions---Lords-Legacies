using System;

namespace OverhaulCombat
{
    /// <summary>A side of the body, seen by the man himself. The game's "down" attack is the stab.</summary>
    public enum Side { None, Up, Down, Left, Right }

    /// <summary>What moving the mouse did to the guard.</summary>
    public enum GuardChoice { None, Moved, Swept }

    /// <summary>
    /// The guard of a player who is locked on. It has three sides, like the swings: left, right and up. It turns by itself towards
    /// the locked enemy's swings, and only his, and the player can put it on a side himself; Choices.Guard says who may. Between
    /// attacks it stays where it was, so it doesn't twitch and a second man on another side still gets through. No side stops a
    /// stab: the player has to sweep the guard across. "Down" is only where the engine meets a stab.
    /// </summary>
    public sealed class GuardTurn
    {
        /// <summary>A guard that has started to move finishes, whatever the enemy does next.</summary>
        public bool RunsItsCourse;

        private Side _side = Side.Up, _through = Side.Down, _attack = Side.None;
        private bool _stab;
        private float _choiceEnds = float.NegativeInfinity;

        public GuardMove Move { get; private set; } = GuardMove.Standing(Side.Up);

        /// <summary>The side it is on, or goes to. Kept while the guard is down.</summary>
        public Side Side => _side;

        public void Reset()
        {
            _side = Side.Up;
            _through = Side.Down;
            _attack = Side.None;
            _stab = false;
            _choiceEnds = float.NegativeInfinity;
            Move = GuardMove.Standing(Side.Up);
        }

        /// <summary>The guard is down; its side is kept.</summary>
        public void Lower() => Move = GuardMove.Standing(Side.None);

        public bool Sweeping(float now) => Move.ByHand && now < Move.End;

        /// <summary>The player's own side counts, and the guard doesn't turn by itself.</summary>
        public bool Chosen(float now) => Choices.Guard == GuardTurns.Player || (Choices.Guard == GuardTurns.ByItselfOrPlayer && now < _choiceEnds);

        /// <summary>Right mouse is still held after choosing a side: the side stays.</summary>
        public void KeepChoice(float now)
        {
            if (now < _choiceEnds) _choiceEnds = now + Tuning.GuardChoiceHolds;
        }

        /// <param name="attack">What the locked enemy is doing now; None when he isn't attacking.</param>
        /// <param name="followStabs">Before the rule for stabs is switched on, the guard meets them by itself, whoever turns it: no side of the three would.</param>
        public void See(Side attack, bool stab, float now, float seconds, bool followStabs)
        {
            _attack = attack;
            _stab = stab;
            if (attack == Side.None)
            {
                // Down isn't a side of ours: after a stab it goes back up.
                if (_side == Side.Down) Go(Side.Up, now, seconds, false);
                return;
            }
            // The engine stops a stab only with the guard of its own side, so that is where a sweep passes through.
            _through = stab ? attack : Side.Down;
            if ((stab ? !followStabs : Chosen(now)) || Sweeping(now) || (RunsItsCourse && Move.Crossing(now))) return;
            Go(Against(attack), now, seconds, false);
        }

        /// <summary>The player moved the mouse to a side: the guard goes there. If a stab may come, that is a sweep, and from the side it is on already it goes across.</summary>
        /// <param name="sweeps">The rule for stabs is on.</param>
        public GuardChoice Choose(Side side, float now, float seconds, bool sweeps)
        {
            if (Move.To == Side.None || Sweeping(now)) return GuardChoice.None;
            bool swing = _attack != Side.None && !_stab, sweep = sweeps && !swing && side != Side.Up;
            if (sweep)
            {
                if (_side == side && _stab) side = side == Side.Left ? Side.Right : Side.Left;
                if (_side == side) return Keep(now);
                _choiceEnds = now + Tuning.GuardChoiceHolds;
                Go(side, now, seconds, true);
                return GuardChoice.Swept;
            }
            if (Choices.Guard == GuardTurns.ByItself) return GuardChoice.None;
            if (_side == side) return Keep(now);
            if (RunsItsCourse && Move.Crossing(now)) return GuardChoice.None;
            Go(side, now, seconds, false);
            return Keep(now);
        }

        private GuardChoice Keep(float now)
        {
            if (Choices.Guard == GuardTurns.ByItself) return GuardChoice.None;
            _choiceEnds = now + Tuning.GuardChoiceHolds;
            return GuardChoice.Moved;
        }

        /// <summary>His own attack, a sprint or a step lowers the guard; after it, it has to come up again.</summary>
        public void Hold(bool up, float now, float seconds) => Move = Move.Next(up ? _side : Side.None, now, seconds, false);

        /// <summary>What the engine should show and use: in a sweep first the side that meets the stab, then the far side.</summary>
        public Side ForEngine(float now, float skill) =>
            Move.IsSweep && Sweeping(now) && (_attack == Side.None || _stab) && Move.SincePassing(now) <= GuardMove.Window(skill) * 0.5f ? _through : _side;

        private void Go(Side side, float now, float seconds, bool byHand)
        {
            _side = side;
            if (Move.To != Side.None) Move = Move.Next(side, now, seconds, byHand);
        }

        /// <summary>Two men face each other, so what comes from his left arrives on my right.</summary>
        public static Side Against(Side attack) => attack == Side.Left ? Side.Right : attack == Side.Right ? Side.Left : attack;
    }

    /// <summary>
    /// Makes the engine turn a guard. It takes the side only at the moment the guard is raised: one that is held stays where it is,
    /// whatever side we ask for, even through a hit. So to turn it we let go for a moment and raise it again.
    /// </summary>
    public sealed class GuardHold
    {
        private Side _raised;
        private float _raisedAt, _downUntil;

        public GuardHold() => Reset();

        /// <summary>How long it lets go. Grows when the engine still kept the old side.</summary>
        public float Gap { get; private set; }

        public void Reset()
        {
            Gap = Tuning.GuardGap;
            _raised = Side.None;
            _raisedAt = _downUntil = float.NegativeInfinity;
        }

        /// <param name="up">The guard should be up.</param>
        /// <param name="side">Where it should be.</param>
        /// <param name="shown">Where the engine holds it; None while it holds none.</param>
        /// <returns>Whether to hold the guard this tick.</returns>
        public bool Ask(bool up, Side side, Side shown, float now)
        {
            if (!up) { _raised = Side.None; return false; }
            if (_raised != Side.None)
            {
                bool stuck = side == _raised && shown != Side.None && shown != side && now - _raisedAt >= Tuning.GuardSettles;
                if (side == _raised && !stuck) return true;
                if (stuck) Gap = Math.Min(Gap * 2f, Tuning.GuardGapMost);
                _raised = Side.None;
                _downUntil = now + Gap;
            }
            if (now < _downUntil) return false;
            _raised = side;
            _raisedAt = now;
            return true;
        }
    }

    /// <summary>
    /// A quick movement of the mouse to one side. Slow drifting doesn't count, and one flick counts once, in the tick in which it has gone far enough. To change the side it must go
    /// further than to confirm it, and clearly more one way than the other.
    /// </summary>
    public sealed class Flick
    {
        private float _across, _up;
        private Side _spent;

        public void Reset() { _across = _up = 0f; _spent = Side.None; }

        /// <param name="up">Above 0: up.</param>
        /// <param name="kept">The side he has now; None: any will do.</param>
        /// <param name="least">How far for a change; 0: as set.</param>
        /// <returns>None: no flick.</returns>
        public Side Update(float across, float up, float dt, Side kept, float least = 0f)
        {
            if (float.IsNaN(across + up) || float.IsInfinity(across + up)) return Side.None;
            float stays = Math.Max(0f, 1f - dt / Tuning.FlickTime);
            _across = _across * stays + across;
            _up = _up * stays + up;
            float x = Math.Abs(_across), y = Math.Abs(_up), far = Math.Max(x, y), border = Math.Max(1f, Choices.SideBorder);
            if (far < Tuning.FlickDistance * 0.5f) _spent = Side.None;
            Side side = x >= y * border ? (_across > 0f ? Side.Right : Side.Left) : y >= x * border ? (_up > 0f ? Side.Up : Side.Down) : Side.None;
            if (side == Side.None || side == _spent || far < (least > 0f ? least : kept == Side.None || side == kept ? Tuning.FlickDistance : Choices.SideTurns)) return Side.None;
            _spent = side;
            return side;
        }
    }

    /// <summary>
    /// The side of the player's next swing. The game picks it from the last movement of the mouse, however small; here the last side stays until a clear one.
    /// Which way of the mouse means which side is the game's own setting, so its answer is taken, but only just after a clear movement.
    /// </summary>
    public sealed class SwingSide
    {
        /// <summary>Seconds after a clear movement in which the game's answer counts.</summary>
        public const float Follows = 0.15f;

        private Attack _kept, _shown;
        private float _movedAt = float.NegativeInfinity;
        private bool _moved;

        /// <summary>The game tells the side only while the button is down. Then a clear movement counts until the next swing.</summary>
        public bool OnlyWhenPressed { get; private set; }

        public void Reset() { _kept = _shown = Attack.None; _moved = false; _movedAt = float.NegativeInfinity; OnlyWhenPressed = false; }

        /// <summary>Each tick, before the button is looked at.</summary>
        /// <param name="shown">The side the game would take now; None: it doesn't say.</param>
        /// <param name="clear">A clear movement came to its end in this tick.</param>
        public void See(Attack shown, bool clear, float now)
        {
            if (clear) { _moved = true; _movedAt = now; }
            else if (!OnlyWhenPressed && shown != Attack.None && now - _movedAt > Follows) _moved = false;
            if (shown != Attack.None && (_moved || _kept == Attack.None)) _kept = shown;
            _shown = shown;
        }

        /// <param name="wanted">What the game asks for with the button down.</param>
        public Attack Of(Attack wanted)
        {
            if (wanted == Attack.None) return wanted;
            // It said something else a moment ago: what it says without the button is worth nothing.
            if (_shown != wanted) OnlyWhenPressed = true;
            if (_kept == Attack.None || _moved || _shown == Attack.None && !OnlyWhenPressed) _kept = wanted;
            return _kept;
        }

        /// <summary>The swing has begun; the next side needs a new movement.</summary>
        public void Begun() => _moved = false;
    }
}
