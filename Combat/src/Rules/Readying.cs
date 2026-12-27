namespace OverhaulCombat
{
    /// <summary>
    /// The user, 2026-12-26: "have block or attack engage lock on if you're on foot". Whoever isn't ready and presses either gets ready first, which takes a
    /// moment. Q does it early. If the button is still down when he is ready, the blow or the guard goes ahead; a tap only gets him ready.
    /// </summary>
    public sealed class Readying
    {
        private float _until = float.NegativeInfinity;
        private bool _wasDown, _keySpent;

        /// <summary>He is getting ready, and can't strike or guard yet.</summary>
        public bool Waiting { get; private set; }

        /// <summary>This tick he became able to act, and the button is still down: what he asked for goes ahead.</summary>
        public bool GoesAhead { get; private set; }

        /// <summary>Each tick, before the lock key is looked at.</summary>
        /// <param name="ready">He is in the stance, however he came there.</param>
        /// <param name="may">On foot with a weapon for close combat, in no hold, no blow and not being struck.</param>
        /// <param name="down">The attack or block button is down, or the wheel stabs.</param>
        /// <param name="lockKey">Q or the lock-on key is down.</param>
        /// <returns>True: now he takes the stance and locks on.</returns>
        public bool Step(bool ready, bool may, bool down, bool lockKey, float now)
        {
            bool pressed = down && !_wasDown;
            _wasDown = down;
            if (!lockKey && !_letGo) _letGo = true; else if (!lockKey) _keySpent = false;
            if (lockKey) _letGo = false;
            GoesAhead = Waiting && ready && down && now >= _until;
            // He left the stance meanwhile, also by getting on a horse.
            if (Waiting && (!ready || now >= _until || now < _until - Choices.ReadyTakes - 0.01f)) Waiting = false;
            if (!pressed || ready || !may) return false;
            _until = now + Choices.ReadyTakes;
            Waiting = Choices.ReadyTakes > 0f;
            _keySpent = lockKey;
            return true;
        }

        /// <summary>The lock key was already down when a button got him ready: that same press of it must not take the stance away again.</summary>
        public bool KeySpent => _keySpent;

        private bool _letGo = true;

        public void Reset() { Waiting = GoesAhead = _wasDown = _keySpent = false; _letGo = true; _until = float.NegativeInfinity; }
    }
}
