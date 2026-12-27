using System;
using System.Collections.Generic;

namespace OverhaulBattleAI.Rules
{
    public enum Shock { HitInSide, HitInBack, HeavyCharge, Volley, CaptainFalls, CommanderFalls, FriendsBreak, EnemyBreaks, EnemyCommanderFalls }

    public enum Nerve { Steady, Shaken, Wavering, Broken }

    /// <summary>What a unit goes through besides single shocks.</summary>
    public struct Strain
    {
        public bool InContact, UnderArrowsWithoutAnswer;
        /// <summary>More than two enemies for each of its men on the spot.</summary>
        public bool Outnumbered;
        /// <summary>Metres to the nearest enemy who doesn't run.</summary>
        public float EnemyGap;
        public bool Captain;
    }

    /// <summary>
    /// The nerve of one unit, from 0 to 1. It breaks and rallies as a whole. Everything goes through training: it raises where men start
    /// and softens each shock.
    /// </summary>
    public sealed class UnitMorale
    {
        private readonly float _training, _start;
        private readonly Dictionary<Shock, float> _last = new Dictionary<Shock, float>();
        private float _clock, _left = 1, _safe;
        private int _rallies;

        public float Level { get; private set; }
        public bool Broken { get; private set; }
        /// <summary>It will not come back in this battle.</summary>
        public bool Gone { get; private set; }

        /// <param name="surprise">Party morale lost to a surprise, 0 to 100, taken off once.</param>
        public UnitMorale(float training, bool captain, float surprise = 0)
        {
            _training = Num.Clamp01(training);
            _start = Num.Clamp01(Tuning.NerveBase + Tuning.NerveFromTraining * _training + (captain ? Tuning.NerveCaptain : 0));
            // Surprise alone never breaks a unit before the first blow.
            Level = Math.Max(Tuning.BreaksAt + 0.05f, _start - surprise / 100f);
        }

        public Nerve Nerve => Broken ? Nerve.Broken : Level < Tuning.WaversBelow ? Nerve.Wavering : Level < Tuning.ShakenBelow ? Nerve.Shaken : Nerve.Steady;

        /// <summary>How shaken it looks to an enemy (<see cref="Weakness.Shaken"/>).</summary>
        public float Looks => Broken ? 1 : Num.Clamp01((Tuning.ShakenBelow - Level) / (Tuning.ShakenBelow - Tuning.BreaksAt));

        /// <summary>As high as it can get again: the dead don't come back.</summary>
        private float Ceiling => _start * (Tuning.CeilingLeast + (1 - Tuning.CeilingLeast) * _left);

        /// <param name="left">Share of the men it began with who still stand.</param>
        public void Losses(float left)
        {
            float lost = Math.Max(0, _left - left);
            _left = Math.Min(_left, Num.Clamp01(left));
            // The same men weigh more once the unit is half gone.
            Take(lost * Tuning.NervePerLoss * (_left < 0.5f ? Tuning.NerveHalfGone : 1));
        }

        public void Suffer(Shock shock)
        {
            float size = Size(shock);
            // The second blow of the same kind right after the first is no longer a surprise.
            if (_last.TryGetValue(shock, out float when) && _clock - when < Tuning.ShockAgain) size *= Tuning.ShockRepeated;
            _last[shock] = _clock;
            if (size < 0) { if (!Broken) Level = Math.Min(Ceiling, Level - size); }
            else Take(size);
        }

        public Nerve Next(in Strain s, float seconds)
        {
            _clock += seconds;
            float worn = (s.InContact ? Tuning.WornContact : 0) + (s.Outnumbered ? Tuning.WornOutnumbered : 0) + (s.UnderArrowsWithoutAnswer ? Tuning.WornArrows : 0);
            if (Broken)
            {
                _safe = s.EnemyGap >= Tuning.RalliesBeyondM && !s.InContact ? _safe + seconds : 0;
                if (_safe > 0) Level = Math.Min(Ceiling, Level + Tuning.NerveBackRunning * (s.Captain ? Tuning.CaptainRallies : 1) * seconds);
                if (!Gone && _safe >= Tuning.RalliesAfter && Level >= Tuning.RalliesAt) { Broken = false; _rallies++; }
                return Nerve;
            }
            if (worn > 0) Take(worn * seconds);
            else Level = Math.Max(Level, Math.Min(Ceiling, Level + Tuning.NerveBack * (s.Captain ? Tuning.CaptainRallies : 1) * seconds));
            return Nerve;
        }

        private void Take(float size)
        {
            Level = Math.Max(0, Level - size * (1 - Tuning.NerveTrained * _training));
            if (Broken || Level > Tuning.BreaksAt) return;
            Broken = true; _safe = 0;
            Gone = !Choices.Rallying || _left < Tuning.RalliesFromLeft || _rallies >= (_training >= Tuning.RalliesTwiceFrom ? 2 : 1);
        }

        private static float Size(Shock shock)
        {
            switch (shock)
            {
                case Shock.HitInSide: return 0.12f;
                case Shock.HitInBack: return 0.22f;
                case Shock.HeavyCharge: return 0.12f;
                case Shock.Volley: return 0.05f;
                case Shock.CaptainFalls: return 0.15f;
                case Shock.CommanderFalls: return 0.2f;
                case Shock.FriendsBreak: return 0.12f;
                case Shock.EnemyBreaks: return -0.12f;
                case Shock.EnemyCommanderFalls: return -0.15f;
                default: throw new ArgumentOutOfRangeException(nameof(shock));
            }
        }

        /// <summary>Whether a unit that breaks shakes this one: near enough, and only its own side.</summary>
        public static bool Spreads(float metres) => metres <= Tuning.FearSpreadsM;
    }
}
