// Pure game-free Battle AI rules for foot soldiers reacting to cavalry (BattleAI/DESIGN.md §4.10 cases 1-5).
using System;
using System.Collections.Generic;

namespace OverhaulBattleAI.Rules
{
    /// <summary>How a nearby mounted enemy is moving relative to a foot soldier.</summary>
    public enum RiderThreat { None, Halted, Passing, Charging }

    /// <summary>What a foot soldier should do about a nearby enemy rider.</summary>
    public enum FootVsRider { Ignore, Brace, SidestepLeft, SidestepRight, StrikePassing, Converge, Seize, WaitTurn }

    /// <summary>Provisional tuning numbers for foot-vs-cavalry tactics (DESIGN.md §4.10). All UNDECIDED until tested in battle.</summary>
    public static class RiderTuning
    {
        /// <summary>Horse speed (m/s) at or below which a rider counts as slow/halted; matches Damage's DragUpTo.</summary>
        public const float HaltedSpeedMax = 1.5f;
        /// <summary>Seconds a horse must stay slow before footmen treat the rider as halted.</summary>
        public const float HaltedForSeconds = 0.5f;
        /// <summary>Horse speed (m/s) from which a rider counts as charging or passing fast.</summary>
        public const float ChargeSpeedMin = 4.5f;
        /// <summary>Minimum cosine of horse velocity toward the footman to count as a charge rather than a pass.</summary>
        public const float ChargeAimCos = 0.75f;
        /// <summary>Seconds before impact when an unbraced footman sidesteps out of a charge's path.</summary>
        public const float SidestepLeadSeconds = 1.0f;
        /// <summary>Maximum distance (m) at which a footman sidesteps a charging horse.</summary>
        public const float SidestepRangeMax = 10.0f;
        /// <summary>Maximum footmen converging on one halted rider at once (so shakes add up before decaying).</summary>
        public const int ConvergeMaxMen = 4;
        /// <summary>Seconds the first man in holds the "together" strike window open for up to four allies.</summary>
        public const float TogetherWindowSeconds = 2.0f;
        /// <summary>Middle-to-middle metres within which a footman can seize a halted rider; matches Combat's StartReachM.</summary>
        public const float SeizeReachM = 2.0f;
    }

    /// <summary>Snapshot of one mounted enemy as seen by a foot soldier.</summary>
    public struct RiderView
    {
        public float Gap, HorseSpeed;
        /// <summary>Cosine of horse velocity toward this footman (-1..1).</summary>
        public float TowardCos;
        /// <summary>XY cross product of horse velocity v and footman position minus horse position d,
        /// computed as v.X * d.Y - v.Y * d.X. Facing the oncoming horse, step right for positive
        /// values, left for negative values, and right on a head-on tie.</summary>
        public float LateralCross;
        public float SlowForSeconds;
        public bool HeavyRider;
        public float OwnReachM;
        public bool HasBracingSpear, HasAntiRiderWeapon, InTightLine, CanSeize;
        public int AlliesOnRider;
        public float TogetherWindowLeft;
    }

    /// <summary>Stateless decision rules for foot soldiers facing charging, passing, or halted cavalry.</summary>
    public static class AntiCavalry
    {
        /// <summary>Classifies a rider as halted, charging, passing, or neither (case 1).</summary>
        public static RiderThreat Classify(float horseSpeed, float towardCos, float slowForSeconds)
        {
            if (horseSpeed <= RiderTuning.HaltedSpeedMax && slowForSeconds >= RiderTuning.HaltedForSeconds)
                return RiderThreat.Halted;
            if (horseSpeed >= RiderTuning.ChargeSpeedMin)
                return towardCos >= RiderTuning.ChargeAimCos ? RiderThreat.Charging : RiderThreat.Passing;
            return RiderThreat.None;
        }

        /// <summary>Chooses a foot soldier's response to a nearby mounted enemy (cases 2-5).</summary>
        public static FootVsRider Choose(in RiderView v)
        {
            RiderThreat threat = Classify(v.HorseSpeed, v.TowardCos, v.SlowForSeconds);
            switch (threat)
            {
                case RiderThreat.Charging:
                    // Case 2: spear that braces stands still and faces the horse.
                    if (v.HasBracingSpear) return FootVsRider.Brace;
                    // Case 3: sidestep perpendicularly out of the horse's line about a second before impact; tight lines hold.
                    if (!v.InTightLine && v.Gap <= RiderTuning.SidestepRangeMax && v.HorseSpeed > 0.1f
                        && (v.Gap / v.HorseSpeed) <= RiderTuning.SidestepLeadSeconds)
                        return v.LateralCross >= 0f ? FootVsRider.SidestepRight : FootVsRider.SidestepLeft;
                    return FootVsRider.Ignore;

                case RiderThreat.Passing:
                    // Case 5: nobody chases a passing rider; only someone already in reach takes one strike.
                    return v.Gap <= v.OwnReachM ? FootVsRider.StrikePassing : FootVsRider.Ignore;

                case RiderThreat.Halted:
                    // Case 4: up to four men converge within 2 s; nobody goes alone at a heavy rider except to seize him.
                    if (v.AlliesOnRider >= RiderTuning.ConvergeMaxMen) return FootVsRider.WaitTurn;
                    if (v.HeavyRider && v.AlliesOnRider == 0 && !v.HasAntiRiderWeapon)
                        return v.CanSeize && v.Gap <= RiderTuning.SeizeReachM ? FootVsRider.Seize : FootVsRider.WaitTurn;
                    if (v.CanSeize && v.Gap <= RiderTuning.SeizeReachM && !v.HasAntiRiderWeapon && (v.AlliesOnRider > 0 || v.HeavyRider))
                        return FootVsRider.Seize;
                    if (v.AlliesOnRider == 0 || v.TogetherWindowLeft > 0f || v.HasAntiRiderWeapon)
                        return FootVsRider.Converge;
                    return FootVsRider.WaitTurn;

                default:
                    return FootVsRider.Ignore;
            }
        }
    }

    /// <summary>
    /// Coordinates up to four footmen converging together on one halted rider so their shakes stack before decaying.
    /// The first man in opens a 2 s window. When it has closed and places are still free, the next man in opens a new one. Hooks and heavy anti-rider weapons can take priority over ordinary attackers.
    /// </summary>
    public sealed class HaltedRiderGroup
    {
        private readonly Dictionary<int, (float Seen, bool Priority)> _men = new Dictionary<int, (float, bool)>();
        private readonly List<int> _expired = new List<int>(RiderTuning.ConvergeMaxMen);
        private float _windowOpened = float.NegativeInfinity;

        public int Count => _men.Count;

        /// <summary>
        /// Seconds the next man has to go in (RiderView.TogetherWindowLeft). A closed window counts as a whole new one while places are free,
        /// so a man who stays on the rider never keeps the others out. 0 for an empty group, and for a full one whose window has closed.
        /// </summary>
        public float WindowLeft(float now)
        {
            if (float.IsNegativeInfinity(_windowOpened)) return 0f;
            if (now < _windowOpened) { Clear(); return 0f; }
            float left = RiderTuning.TogetherWindowSeconds - (now - _windowOpened);
            if (left > 0f) return left;
            return _men.Count < RiderTuning.ConvergeMaxMen ? RiderTuning.TogetherWindowSeconds : 0f;
        }

        /// <summary>Prunes men who stopped reporting and returns whether this man may join the group right now.</summary>
        public bool TryJoin(int man, bool priority, float now)
        {
            Prune(now);
            if (_men.ContainsKey(man))
            {
                _men[man] = (now, priority);
                return true;
            }
            if (_men.Count == 0)
            {
                _windowOpened = now;
                _men[man] = (now, priority);
                return true;
            }
            if (_men.Count < RiderTuning.ConvergeMaxMen)
            {
                if (now - _windowOpened >= RiderTuning.TogetherWindowSeconds) _windowOpened = now;
                _men[man] = (now, priority);
                return true;
            }
            if (WindowLeft(now) <= 0f) return false;
            // A hook or heavy anti-rider weapon may replace one non-priority man when full.
            if (priority)
            {
                int replace = -1;
                foreach (var entry in _men) if (!entry.Value.Priority) { replace = entry.Key; break; }
                if (replace >= 0)
                {
                    _men.Remove(replace);
                    _men[man] = (now, true);
                    return true;
                }
            }
            return false;
        }

        public void Leave(int man)
        {
            _men.Remove(man);
            if (_men.Count == 0) _windowOpened = float.NegativeInfinity;
        }

        public void Prune(float now)
        {
            if (_men.Count == 0) return;
            if (now < _windowOpened) { Clear(); return; }
            _expired.Clear();
            foreach (var entry in _men)
                if (now - entry.Value.Seen > RiderTuning.TogetherWindowSeconds) _expired.Add(entry.Key);
            for (int i = 0; i < _expired.Count; i++) _men.Remove(_expired[i]);
            if (_men.Count == 0) _windowOpened = float.NegativeInfinity;
        }

        public void Clear()
        {
            _men.Clear();
            _windowOpened = float.NegativeInfinity;
        }
    }
}
