using System;
using System.Collections.Generic;

namespace OverhaulTechnology.Rules
{
    /// <summary>A change to a settlement that lasts a while and then ends by itself. "output" is a share: -0.2 is a fifth less.</summary>
    public sealed class Pressure
    {
        public readonly string Place, What, Reason;
        public readonly float PerDay;
        public int DaysLeft { get; internal set; }
        public Pressure(string place, string what, float perDay, int days, string reason)
        {
            Place = place; What = what; PerDay = perDay; DaysLeft = days; Reason = reason;
        }
    }

    /// <summary>All of them, from our own story and from the campaign manager. Main thread.</summary>
    public sealed class Pressures
    {
        public const string Loyalty = "loyalty", Prosperity = "prosperity", Output = "output";
        private readonly List<Pressure> _all = new List<Pressure>();
        public IReadOnlyList<Pressure> All => _all;

        /// <summary>False when refused: unknown kind, no reason to show, too strong, too long, or too many at one place.</summary>
        public bool Change(string place, string what, float perDay, int days, string reason)
        {
            if (string.IsNullOrEmpty(place) || string.IsNullOrWhiteSpace(reason) || days <= 0 || days > Tuning.PressureMaxDays) return false;
            float most = what == Loyalty ? Tuning.PressureLoyalty : what == Prosperity ? Tuning.PressureProsperity : what == Output ? Tuning.PressureOutput : 0f;
            if (!(Math.Abs(perDay) <= most) || perDay == 0f) return false; // also refuses "not a number"
            if (_all.FindAll(p => p.Place == place).Count >= Tuning.PressuresPerPlace) return false;
            _all.Add(new Pressure(place, what, perDay, days, reason));
            return true;
        }

        /// <summary>Together never more than one alone may be.</summary>
        public float Of(string place, string what)
        {
            float sum = 0f;
            foreach (Pressure p in _all) if (p.Place == place && p.What == what) sum += p.PerDay;
            float most = what == Loyalty ? Tuning.PressureLoyalty : what == Prosperity ? Tuning.PressureProsperity : Tuning.PressureOutput;
            return Math.Max(-most, Math.Min(most, sum));
        }

        public void Day()
        {
            foreach (Pressure p in _all) p.DaysLeft--;
            _all.RemoveAll(p => p.DaysLeft <= 0);
        }
    }
}
