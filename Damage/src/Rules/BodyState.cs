using System;

namespace OverhaulDamage.Rules
{
    public enum Phase { Standing, KnockedDown, Disabled, Unconscious }

    /// <summary>Why a man is on the ground. Same order as in the contract.</summary>
    public enum FallReason { None, Pushed, Thrown, KnockedDown, Helpless }

    /// <summary>One soldier's injuries during a battle: a state machine, plus bleeding and lasting weaknesses.</summary>
    public sealed class BodyState
    {
        public Phase Phase { get; private set; }
        /// <summary>Hit points lost to bleeding so far.</summary>
        public float BloodLost { get; private set; }
        public bool Internal { get; private set; }
        /// <summary>Joules of blows to the head and trunk that he hasn't got over yet. Enough of them bring him down.</summary>
        public float Shaken { get; private set; }
        private float _helplessFor, _cutBleed, _pierceBleed;
        private bool _weakArm, _weakLeg, _onlyPushed;
        /// <summary>The player himself; see Tuning.Player.</summary>
        public bool IsPlayer;
        /// <summary>Held down on the ground by another man (Combat's mount) at this moment. Whoever asks about a hit sets it first.</summary>
        public bool Pinned;

        /// <summary>He may choose how he gets up, so the rules for that hold: shorter times, open while he rises early, steady after two falls in a row.</summary>
        public bool Choices;
        private FallReason _why;
        private int _falls;
        private float _sinceStood = float.PositiveInfinity, _steadyFor, _earlyFor;

        /// <summary>Starts another independent troop trial with the same state as a new body.</summary>
        internal void ResetForTroopTrial()
        {
            Phase = Phase.Standing;
            BloodLost = Shaken = _helplessFor = _cutBleed = _pierceBleed = _steadyFor = _earlyFor = 0f;
            Internal = _weakArm = _weakLeg = _onlyPushed = IsPlayer = Pinned = Choices = false;
            _why = FallReason.None;
            _falls = 0;
            _sinceStood = float.PositiveInfinity;
        }
        /// <summary>None while he isn't down.</summary>
        public FallReason Why => !IsHelpless ? FallReason.None : Pinned || Phase == Phase.Disabled ? FallReason.Helpless : _why;
        /// <summary>Seconds until he starts to get up by himself.</summary>
        public float LiesFor => IsHelpless ? Math.Max(0f, _helplessFor) : 0f;
        /// <summary>He got up before his time and doesn't stand yet: wide open, and a clean blow puts him down again.</summary>
        public bool RisesEarly => Phase == Phase.Standing && _earlyFor > 0f;
        /// <summary>Two falls in a row: for a moment nothing knocks him down.</summary>
        public bool IsSteady => Choices && Phase == Phase.Standing && _steadyFor > 0f;

        /// <summary>He gets up now, before his time. False when he can't.</summary>
        public bool RiseEarly()
        {
            if (!Choices || Phase != Phase.KnockedDown || Pinned) return false;
            Up();
            _earlyFor = Tuning.EarlyRiseMost;
            return true;
        }

        /// <summary>He is on his feet again.</summary>
        public void Stands() => _earlyFor = 0f;

        private void Up()
        {
            Phase = Phase.Standing;
            _sinceStood = 0f;
            if (_falls >= Tuning.FallsInARow) { _steadyFor = Tuning.SteadySeconds; _falls = 0; }
        }

        private void Down(FallReason why, float seconds)
        {
            if (Phase == Phase.Standing) _falls = _sinceStood <= Tuning.FallAgainWithin ? _falls + 1 : 1;
            Phase = Phase.KnockedDown;
            _why = why;
            _earlyFor = 0f;
            _helplessFor = Choices ? why == FallReason.Pushed ? Tuning.FallenPushSeconds : Tuning.FallenSeconds : Helpless(seconds);
        }

        /// <summary>On the ground or disabled: another hit knocks him out.</summary>
        public bool IsHelpless => Phase == Phase.KnockedDown || Phase == Phase.Disabled;
        public float OpenBleed => Math.Min(Tuning.MostBleedPerSecond, _cutBleed + _pierceBleed);
        public float BleedPerSecond => OpenBleed + (Internal ? Tuning.InternalBleedPerSecond : 0f);

        public Injuries Injuries =>
            (IsHelpless ? Injuries.KnockedDown : 0) | (BleedPerSecond > 0f ? Injuries.Bleeding : 0) | (_weakArm ? Injuries.WeakArm : 0)
            | (_weakLeg ? Injuries.WeakLeg : 0) | (Internal ? Injuries.Internal : 0) | (Phase == Phase.Unconscious ? Injuries.Unconscious : 0);

        /// <summary>Strength left for swinging, blocking, drawing and aiming.</summary>
        public float ArmStrength => Strength(_weakArm ? Tuning.WeakArmStrength : 1f);
        /// <summary>Speed left for moving.</summary>
        public float LegStrength => Strength(_weakLeg ? Tuning.WeakLegSpeed : 1f);
        /// <summary>1 = unhurt, 0 = can't fight.</summary>
        public float Fitness => Phase != Phase.Standing ? 0f : Math.Min(ArmStrength, LegStrength);

        private float Strength(float limb) => Math.Max(Tuning.LeastStrength,
            limb * (Internal ? Tuning.InternalStrength : 1f) * (1f - Tuning.BloodLossWeakness * Math.Min(1f, BloodLost / 100f)));

        /// <summary>Whether this hit is the one that finishes a helpless man.</summary>
        /// <param name="strong">It would knock a standing man down or injure him inside.</param>
        public bool WouldKnockOut(float damage, BodyPart part, bool strong = false) =>
            IsHelpless && damage >= Tuning.FinishingDamage && !(IsPlayer && Tuning.Player == PlayerRule.NotFinished)
            && (MountRule ? strong : !_onlyPushed || Tuning.Pushed == PushedRule.AnyHit || (Tuning.Pushed == PushedRule.HeadOnly && part == BodyPart.Head));

        private bool MountRule => Pinned && Tuning.Mounted == MountedRule.StrongBlow;

        private float Helpless(float seconds) => IsPlayer && Tuning.Player != PlayerRule.Same ? seconds * Tuning.PlayerHelplessShare : seconds;

        /// <param name="damage">What the victim really lost, after perks and difficulty.</param>
        /// <param name="knockedDown">Whether this hit put him on the ground, by our rules or the game's.</param>
        /// <param name="seconds">How long he stays there.</param>
        /// <param name="part">Where, for a hit our rules didn't work out (a kick, a bash).</param>
        /// <param name="why">What kind of fall it is, if he falls.</param>
        public void Hit(HitResult hit, float damage, bool knockedDown, float seconds, BodyPart part = BodyPart.Chest, FallReason why = FallReason.KnockedDown)
        {
            if (Phase == Phase.Unconscious) return;
            if (IsSteady) knockedDown = false;
            if (WouldKnockOut(damage, hit?.Part ?? part, hit?.IsStrong ?? false)) { Phase = Phase.Unconscious; return; }
            if (hit != null)
            {
                if (hit.Blow >= Tuning.ShakesFrom && hit.Part != BodyPart.Arms && hit.Part != BodyPart.Legs) Shaken += hit.Blow;
                // Perks and difficulty change the damage; the wound bleeds in proportion.
                float wound = hit.Damage > 0f ? hit.Wound * damage / hit.Damage : 0f;
                float bleed = wound * Tuning.BleedByPart[(int)hit.Part];
                if (hit.Kind == DamageKind.Cut) _cutBleed += bleed * Tuning.CutBleed;
                else if (hit.Kind == DamageKind.Pierce) _pierceBleed += bleed * Tuning.PierceBleed;
                if (damage >= Tuning.WeakLimbDamage)
                {
                    if (hit.Part == BodyPart.Arms) _weakArm = true;
                    if (hit.Part == BodyPart.Legs) _weakLeg = true;
                }
                if (hit.Internal)
                {
                    // A second internal injury is more than anyone can take.
                    if (Internal || Tuning.InternalInjury == InternalRule.KnockedOut) { Internal = true; Phase = Phase.Unconscious; return; }
                    Internal = true;
                    Shaken = 0f;
                    Phase = Phase.Disabled;
                    _onlyPushed = false;
                    _helplessFor = Tuning.InternalInjury == InternalRule.StaysDown ? float.PositiveInfinity : Helpless(Tuning.DisabledSeconds);
                    return;
                }
            }
            if (knockedDown) Shaken = 0f;
            // A man who is disabled stays that until his time is up, however often he is knocked over.
            // Nor does a light blow change how long a man lies who is held down.
            if (knockedDown && Phase != Phase.Disabled && !(MountRule && Phase == Phase.KnockedDown)) { Down(why, seconds); _onlyPushed = false; }
        }

        /// <summary>Pushed over, without a wound. False when he isn't standing: a push never knocks anyone out.</summary>
        /// <param name="held">The man who holds him brings him down with him: being steady doesn't help against that.</param>
        public bool Push(float seconds, FallReason why = FallReason.Pushed, bool held = false)
        {
            if (Phase != Phase.Standing || IsSteady && !held) return false;
            Down(why, seconds >= Tuning.PushLeastSeconds ? Math.Min(Tuning.KnockDownMostSeconds, seconds) : Tuning.PushLeastSeconds);
            _onlyPushed = true;
            return true;
        }

        /// <summary>Time on the ground runs out, without any bleeding.</summary>
        public void Rest(float seconds)
        {
            Settle(seconds);
            Lie(seconds);
        }

        private void Settle(float seconds) => Shaken = Shaken < 1f ? 0f : Shaken * (float)Math.Pow(0.5, seconds / Tuning.ShakenHalfLife);

        /// <summary>Only the time on the ground and after it: the game counts it at every tick, the rest once a second.</summary>
        public void Lie(float seconds)
        {
            _steadyFor = Math.Max(0f, _steadyFor - seconds);
            _earlyFor = Math.Max(0f, _earlyFor - seconds);
            if (IsHelpless)
            {
                _helplessFor -= seconds;
                // Nobody gets up from under another man; once he is let go he needs a moment.
                if (Pinned) _helplessFor = Math.Max(_helplessFor, Tuning.PinnedLeast);
                if (_helplessFor <= 0f) Up();
            }
            else _sinceStood += seconds;
        }

        /// <summary>Moves time on and returns the hit points lost to bleeding.</summary>
        /// <param name="lies">Off when Lie has already counted this time.</param>
        public float Pass(float seconds, bool lies = true)
        {
            if (Phase == Phase.Unconscious) return 0f;
            Settle(seconds);
            if (lies) Lie(seconds);
            float lost = BleedPerSecond * seconds;
            BloodLost += lost;
            _cutBleed = Fade(_cutBleed, seconds, Tuning.CutBleedHalfLife);
            _pierceBleed = Fade(_pierceBleed, seconds, Tuning.PierceBleedHalfLife);
            return lost;
        }

        /// <summary>Out of the fight for any other reason, death included.</summary>
        public void Fall() => Phase = Phase.Unconscious;

        /// <summary>Bleeding took the last hit point. True: he faints; false: he bleeds to death.</summary>
        public bool Collapse()
        {
            bool faints = Internal && Tuning.InternalBleedPerSecond >= OpenBleed;
            Phase = Phase.Unconscious;
            return faints;
        }

        private static float Fade(float rate, float seconds, float halfLife)
        {
            rate *= (float)Math.Pow(0.5, seconds / halfLife);
            return rate < Tuning.ClosedBelow ? 0f : rate;
        }
    }
}
