using System;

namespace OverhaulCombat
{
    /// <summary>Multipliers on a soldier's stats; 1 = unchanged. The same three as the shared contract.</summary>
    public readonly struct Pace
    {
        public readonly float Move, Swing, Guard;
        public Pace(float move, float swing, float guard) { Move = move; Swing = swing; Guard = guard; }

        public static readonly Pace Normal = new Pace(1f, 1f, 1f);
        public bool IsNormal => Same(Normal);
        public bool Same(Pace other) => Move == other.Move && Swing == other.Swing && Guard == other.Guard;

        public static Pace Of(bool sprinting, bool winded) => new Pace(
            sprinting && !winded ? Tuning.SprintSpeed : 1f, winded ? Tuning.WindedSwing : 1f, winded ? Tuning.WindedGuardSpeed : 1f);

        /// <summary>With the battle's stamina: an exhausted man still sprints, but gains little by it, and his swings slow down long before.</summary>
        /// <param name="melee">With a bow in hand the same stat is how fast he draws: untouched by burst slowdown, slowed only by exhaustion.</param>
        /// <param name="quick">How fast he swings when fresh: Swings.Quick.</param>
        public static Pace For(bool sprinting, float left, bool melee = true, float quick = 1f)
        {
            float tired = Exhaustion.InSteps(Exhaustion.Of(left));
            return new Pace(sprinting ? Exhaustion.Sprint(tired) : 1f, melee ? quick * Swings.Speed(Swings.InSteps(left)) : Exhaustion.Draw(tired), Exhaustion.GuardSpeed(tired));
        }
    }

    /// <summary>
    /// What a man has left to spend. Safe on any thread: blocks are settled on several.
    /// A lasting one also keeps his stamina for the battle, the cap: breath never comes back above it. Effort costs breath alone, until he has
    /// none left; what is missing then comes out of the stamina. He may always act, it only does less. Its recovery is worked out when somebody asks, and
    /// comes out the same however rarely that is. One that isn't lasting has no cap, and a man without breath is winded for a while.
    /// </summary>
    public sealed class Breath
    {
        private readonly object _gate = new object();
        private readonly bool _lasting;
        private float _share = 1f, _left, _cap, _lowest, _athletics, _at, _lastSpent, _lastContact, _dug, _dugAt;
        private bool _winded;

        public Breath(bool lasting = false, float athletics = 100f)
        {
            _lasting = lasting;
            _athletics = athletics;
            Reset();
        }

        public float Left { get { lock (_gate) return _left; } }

        /// <summary>His stamina for the battle: as far as his breath can come back.</summary>
        public float Cap { get { lock (_gate) return _cap; } }

        /// <summary>From empty until enough has come back: a weak guard, slow swings, no sprint. Never with a lasting breath.</summary>
        public bool Winded { get { lock (_gate) return _winded; } }

        /// <summary>0 = not exhausted, 1 = completely. See <see cref="Exhaustion"/> for what it does to him.</summary>
        public float Tired { get { lock (_gate) return HowTired(); } }

        /// <summary>All three as they are now, from one moment.</summary>
        public void Read(float now, out float left, out float cap, out float tired)
        {
            lock (_gate) { Recover(now); left = _left; cap = _cap; tired = HowTired(); }
        }

        public void Reset()
        {
            lock (_gate)
            {
                _left = _cap = _lowest = Tuning.BreathFull;
                _at = float.NaN;
                _lastSpent = _lastContact = _dugAt = float.NegativeInfinity;
                _dug = 0f;
                _winded = false;
                _share = 1f;
            }
        }

        public void Spend(float amount, float now)
        {
            if (!(amount > 0f)) return;
            lock (_gate)
            {
                Recover(now);
                float missing = amount - _left;
                _left = Math.Max(0f, _left - amount);
                if (missing > 0f) Dig(missing, now);
                _lastSpent = _lastContact = now;
                if (_left <= 0f && !_lasting) _winded = true;
            }
        }

        public void Regain(float amount) { lock (_gate) Add(amount); }

        /// <summary>He was struck, or an enemy is at him: nothing of his stamina comes back for a while. Costs nothing.</summary>
        public void Contact(float now) { lock (_gate) { Recover(now); _lastContact = now; } }

        /// <summary>An attack was met with a guard, or got past it.</summary>
        public void Met(Defence defence, float strain, float now)
        {
            float cost = CostOf(defence, strain);
            if (cost > 0f) { Spend(cost, now); return; }
            lock (_gate)
            {
                Recover(now);
                _lastContact = now;
                if (cost == 0f) return;
                Add(-cost);
            }
        }

        /// <param name="share">How much of his breath comes back while he moves like this: see GuardedPace.Recovers.</param>
        public void Rest(float now, float dt, float athletics, float share = 1f)
        {
            lock (_gate)
            {
                // Up to now it was the pace of before.
                if (_lasting) Recover(now);
                _athletics = athletics;
                _share = share;
                if (_lasting) { }
                else if (now - _lastSpent >= Tuning.BreathDelay) Add(PerSecond * dt);
            }
        }

        private float PerSecond => (_lasting ? Tuning.LastingPerSecond : Tuning.BreathPerSecond) * (0.8f + 0.4f * Blocking.Clamp01(_athletics / 300f)) * _share;

        private float HowTired() => _lasting ? Exhaustion.Of(_left) : _winded ? 1f : 0f;

        /// <summary>Everything that came back since the last time somebody asked.</summary>
        private void Recover(float now)
        {
            if (!_lasting) return;
            float from = _at;
            _at = now;
            if (!(now > from)) return;
            if (Choices.StaminaReturns)
            {
                float calm = now - Math.Max(from, _lastContact + Tuning.CapCalm), most = _lowest + (Tuning.BreathFull - _lowest) * Tuning.CapReturns;
                if (calm > 0f) _cap = Math.Max(_cap, Math.Min(most, _cap + Tuning.CapPerSecond * calm));
            }
            float rests = _lastSpent + Tuning.LastingDelay;
            if (!float.IsInfinity(rests) && now > rests) Add(PerSecond * (Calmed(now - rests) - Calmed(Math.Max(0f, from - rests))));
        }

        /// <summary>Seconds of rest, counted for less at first and for more later.</summary>
        private static float Calmed(float seconds)
        {
            const float Full = (Tuning.CalmMost - Tuning.CalmFirst) / Tuning.CalmGrows;
            if (float.IsInfinity(seconds)) return seconds;
            float grows = Math.Min(seconds, Full);
            return Tuning.CalmFirst * grows + Tuning.CalmGrows * grows * grows / 2f + Tuning.CalmMost * (seconds - grows);
        }

        /// <summary>He had no breath left for it: the rest comes out of what he has for the battle.</summary>
        private void Dig(float missing, float now)
        {
            if (!_lasting) return;
            float before = _cap;
            _cap = Math.Max(Math.Min(_cap, Tuning.CapLeast), _cap - missing * Choices.DebtCosts);
            _lowest = Math.Min(_lowest, _cap);
            _left = Math.Min(_left, _cap);
            _dug += before - _cap;
            _dugAt = now;
        }

        /// <summary>When he last did something without the breath for it, and how much of his stamina that has cost him in this battle.</summary>
        public void Digs(out float at, out float lost) { lock (_gate) { at = _dugAt; lost = _dug; } }

        private void Add(float amount)
        {
            _left = Math.Min(_cap, _left + Math.Max(0f, amount));
            if (_left >= Tuning.BreathRecovered) _winded = false;
        }

        /// <summary>As full as it gets, and nothing was spent for a while: nobody needs to see the bar.</summary>
        public bool AtRest(float now) { lock (_gate) { Recover(now); return _left >= _cap && now - _lastSpent >= Tuning.BreathBarStays; } }

        /// <summary>What meeting an attack costs; negative gives breath back.</summary>
        public static float CostOf(Defence defence, float strain) =>
            defence == Defence.Blocked ? Tuning.BlockCost * Math.Min(strain, Tuning.GuardLimit)
            : defence == Defence.Overpowered ? Tuning.OverpoweredCost
            : defence == Defence.Parried ? -Tuning.ParryGain : 0f;
    }

    /// <summary>
    /// What exhaustion does: nothing is forbidden, everything is less. Takes 0 (not exhausted) to 1 (completely), and works the
    /// same for the player and for soldiers.
    /// </summary>
    public static class Exhaustion
    {
        /// <summary>For this much breath.</summary>
        public static float Of(float left) => Blocking.Clamp01(1f - left / Tuning.ExhaustedFrom);

        public static float Guard(float tired) => Down(tired, Tuning.WindedGuard);
        public static float GuardSpeed(float tired) => Down(tired, Tuning.WindedGuardSpeed);
        public static float Draw(float tired) => Down(tired, Tuning.WindedSwing);
        public static float Sprint(float tired) => 1f + (Tuning.SprintSpeed - 1f) * Down(tired, Tuning.TiredSprint);
        public static float Push(float tired) => Down(tired, Tuning.TiredPush);
        public static float Step(float tired) => Down(tired, Tuning.TiredStep);
        /// <summary>Every moment that has to be hit: a parry, a stab turned aside, slipping out of a hold.</summary>
        public static float Timing(float tired) => Down(tired, Tuning.TiredTiming);
        /// <summary>Times longer: recovering from an attack, and a blow in a hold.</summary>
        public static float Recovery(float tired) => Down(tired, Tuning.TiredRecovery);
        public static float Shake(float tired) => Down(tired, Tuning.AimWinded);

        /// <summary>In quarters, so that a man's stats in the game need not be worked out again for every breath.</summary>
        public static float InSteps(float tired) => (float)Math.Round(Blocking.Clamp01(tired) * 4f) / 4f;

        private static float Down(float tired, float atWorst) => 1f + (atWorst - 1f) * Blocking.Clamp01(tired);
    }
}
