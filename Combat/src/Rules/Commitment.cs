using System;

namespace OverhaulCombat
{
    /// <summary>Where a man is in his own attack. He can turn and change his mind in the wind-up, and in nothing after it.</summary>
    public enum Phase { Free, WindUp, Release, Recover }

    /// <summary>
    /// One man's attack: a wind-up in which the aim can move, a release that freezes him into his swing or stab, and a short
    /// recovery. Missing takes longer to recover from than hitting.
    /// </summary>
    public sealed class Commitment
    {
        private float _since, _until;
        private bool _hit, _givenUp;

        public Phase Phase { get; private set; }

        /// <summary>He can't turn, guard, or start anything else.</summary>
        public bool Frozen => Phase == Phase.Release || Phase == Phase.Recover;

        /// <summary>Seconds of recovery after a hit. To be set when a release begins.</summary>
        public float Recovery;

        /// <summary>Seconds more when he meets nothing, for the step he took with it. To be set with Recovery.</summary>
        public float Stretched;

        /// <summary>Seconds more because his weapon came back off armour. Gone with the next release.</summary>
        public float Bounced;

        public float RecoversIn(bool hit) => hit ? Recovery + Bounced : Recovery * Tuning.RecoverMiss + Stretched;

        public void Reset() { Phase = Phase.Free; _hit = _givenUp = false; }

        /// <summary>His swing or stab reached somebody.</summary>
        public void Landed() => _hit = true;

        /// <returns>True when the phase changed.</returns>
        public bool See(Swing swing, float now)
        {
            Phase before = Phase;
            if (swing != Swing.Release) _givenUp = false;
            switch (Phase)
            {
                case Phase.Release when swing != Swing.Release:
                    Phase = Phase.Recover;
                    _until = now + RecoversIn(_hit);
                    break;
                // Whatever the engine is playing, nobody stays frozen for long.
                case Phase.Release when now - _since > Tuning.ReleaseMost:
                    Phase = Phase.Free;
                    _givenUp = true;
                    break;
                case Phase.Recover when now >= _until || now < _until - Tuning.ReleaseMost:
                    Phase = Phase.Free;
                    break;
            }
            if (!Frozen)
            {
                Phase = swing == Swing.Ready ? Phase.WindUp : swing == Swing.Release && !_givenUp ? Phase.Release : Phase.Free;
                if (Phase != before) _hit = false;
            }
            if (Phase != before) _since = now;
            return Phase != before;
        }

        /// <summary>Seconds in this phase.</summary>
        public float For(float now) => now - _since;
    }

    /// <summary>What Damage says about a blow that has just landed.</summary>
    public readonly struct Landing
    {
        /// <summary>Armour kept the edge or point from making any wound. Never for a blunt weapon.</summary>
        public readonly bool Stopped;
        /// <summary>Before the game's difficulty setting.</summary>
        public readonly float Damage;
        public Landing(bool stopped, float damage) { Stopped = stopped; Damage = damage; }
    }

    /// <summary>A blow that comes back off armour leaves the man who struck it open a little longer.</summary>
    public static class Bounce
    {
        /// <param name="told">What Damage says. It decides whenever it is there.</param>
        /// <param name="blunt">A mace, or the shaft: those never come back off anything.</param>
        /// <param name="health">What the victim lost.</param>
        /// <param name="setting">The part of the damage that the game's difficulty setting lets through for him.</param>
        public static bool Is(Landing? told, bool blunt, float health, float setting) =>
            told.HasValue ? told.Value.Stopped : !blunt && setting > 0f && health / setting <= Choices.BounceHealth;
    }

    /// <summary>How long a weapon's attack takes to start and to get over.</summary>
    public static class AttackSpeed
    {
        /// <summary>The shortest wind-up. A stab only has to be pulled back, so there the weight counts and not the length.</summary>
        public static float WindUp(in Weapon weapon, bool stab, float skill)
        {
            float man = Tuning.WindUpUnskilled - Tuning.WindUpSkill * Blocking.Clamp01(skill / 300f);
            return man * (stab
                ? Tuning.WindUpBase + Tuning.WindUpStabPerKg * weapon.WeightKg / (weapon.TwoHanded ? 1.3f : 1f)
                : Tuning.WindUpBase + Tuning.WindUpTurn * GuardSpeed.Turning(weapon));
        }

        /// <summary>After a hit; a miss takes longer. A long stab leaves him stretched out.</summary>
        public static float Recovery(in Weapon weapon, bool stab, float skill = 150f) => (Tuning.RecoverUnskilled - Tuning.RecoverSkill * Blocking.Clamp01(skill / 300f))
            * (stab ? Tuning.RecoverStab + Tuning.RecoverStabPerMetre * weapon.LengthM : Tuning.RecoverSwing + Tuning.RecoverTurn * GuardSpeed.Turning(weapon));
    }
}
