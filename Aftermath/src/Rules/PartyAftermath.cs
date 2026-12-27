using System;

namespace OverhaulAftermath.Rules
{
    /// <summary>What a day cost a party. All zero with the suggested choices.</summary>
    public readonly struct DayLosses
    {
        /// <summary>Badly wounded men who died; badly wounded men who recovered but go home.</summary>
        public readonly int Died, Retired;
        /// <summary>Healthy men who fell ill, sick men who are well again, sick men who died.</summary>
        public readonly int FellIll, GotWell, SickDied;

        public DayLosses(int died, int retired, int fellIll, int gotWell, int sickDied)
        {
            Died = died; Retired = retired; FellIll = fellIll; GotWell = gotWell; SickDied = sickDied;
        }
    }

    /// <summary>
    /// What one party carries from day to day, all our rules in one chain. The game heals by our answer (MenPerDay) and tells us
    /// how many (Recovered). Once a day the rest follows (Day); whoever calls it changes the roster accordingly.
    /// </summary>
    public sealed class PartyAftermath
    {
        public readonly WoundedMen Wounded;
        public readonly Tiredness Tired = new Tiredness();
        public readonly Sickness Illness = new Sickness();
        private float _dying, _retiring;

        public PartyAftermath(WoundedMen wounded = null) => Wounded = wounded ?? new WoundedMen();

        public float MenPerDay(float gamePerDay, Place place) => Healing.MenPerDay(Wounded, gamePerDay, false, place, Tired.Level);

        /// <summary>The game has put this many men back on their feet.</summary>
        public void Recovered(int men)
        {
            float serious = Wounded.Recover(men);
            if (Choices.Now.UnfitRetire) _retiring += serious * Tuning.UnfitShare;
        }

        public Fate Battle(int light, int serious, int healthy, BattleEnd end)
        {
            Wounded.Add(light, serious);
            Tired.Battle();
            return AfterBattle.Settle(Wounded, healthy, end);
        }

        /// <param name="healthy">Men fit to fight, without the sick.</param>
        public DayLosses Day(float gamePerDay, Place place, int healthy)
        {
            float care = Healing.CareFor(Wounded.Total, gamePerDay, false, place, Tired.Level);
            int died = 0;
            if (Choices.Now.WoundedDieLater)
            {
                _dying += Wounded.Serious * Tuning.DeathsPerDay / Math.Max(Tuning.LeastCareForDeaths, care);
                died = Wounded.TakeSerious((int)_dying);
                _dying -= (int)_dying;
            }
            int retired = Math.Min(Math.Max(0, healthy), (int)_retiring);
            _retiring -= retired;
            Illness.Day(care, Math.Max(0, healthy - retired), out int fellIll, out int gotWell, out int sickDied);
            Tired.Day(place);
            return new DayLosses(died, retired, fellIll, gotWell, sickDied);
        }
    }

    /// <summary>How tired a party is. Counts only with Choices.PartiesTire.</summary>
    public sealed class Tiredness
    {
        /// <summary>0 = rested, 1 = worn out.</summary>
        public float Level { get; private set; }
        /// <summary>Strength left in battle, 1 = rested.</summary>
        public float Strength => Choices.Now.PartiesTire ? 1f - Tuning.TiredStrength * Level : 1f;

        public void Battle() => Add(Tuning.TiredByBattle);
        public void Day(Place place) => Add(place == Place.March ? Tuning.TiredByMarch : -Tuning.RestedPerDay);
        private void Add(float change) => Level = Choices.Now.PartiesTire ? Math.Max(0f, Math.Min(1f, Level + change)) : 0f;
    }

    /// <summary>
    /// A sickness in one party, beside its wounded. Campaign manager says when it starts and where it goes next; what it does to
    /// the men is decided here. It always burns out. Counts only with Choices.Sickness.
    /// </summary>
    public sealed class Sickness
    {
        /// <summary>0 = none, 1 = as bad as it gets.</summary>
        public float Severity { get; private set; }
        /// <summary>Men who are ill now. The game would show them as wounded, but they aren't on the list of wounded.</summary>
        public int Sick { get; private set; }
        private float _falling, _well, _dying;

        public bool Start(float severity)
        {
            if (!Choices.Now.Sickness || !(severity > 0f)) return false;
            Severity = Math.Min(1f, Math.Max(Severity, severity));
            return true;
        }

        internal void Day(float care, int healthy, out int fellIll, out int gotWell, out int died)
        {
            fellIll = gotWell = died = 0;
            if (!Choices.Now.Sickness || (Severity == 0f && Sick == 0)) return;
            _falling += healthy * Severity * Tuning.SickPerDay;
            fellIll = Math.Min(healthy, (int)_falling);
            _falling -= (int)_falling;

            _dying += Sick * Tuning.SickDeathsPerDay / Math.Max(Tuning.LeastCareForDeaths, care);
            died = Math.Min(Sick, (int)_dying);
            _dying -= (int)_dying;

            // Never fewer than half a man a day while someone is ill and looked after, so the last few get well too.
            if (Sick > 0 && care > 0f) _well += Math.Max(0.5f, Sick * Math.Min(1f, care / Tuning.SickDays));
            gotWell = Math.Min(Sick - died, (int)_well);
            _well -= (int)_well;

            Sick += fellIll - gotWell - died;
            Severity *= (float)Math.Pow(0.5, 1 / Tuning.SicknessHalfDays);
            if (Severity < 0.02f) { Severity = 0f; _falling = 0f; }
        }
    }
}
