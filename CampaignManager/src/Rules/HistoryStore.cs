using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// The history the manager keeps. Answers like ICampaignHistory in the contracts, which the bridge will publish from it.
    /// </summary>
    public sealed class HistoryStore
    {
        /// <summary>A season's sum of ordinary events of one kind at one place. Its amount is their sum, its day the last one's.</summary>
        public const string Folded = ".sum";
        private readonly List<LoggedEvent> _events;

        public HistoryStore(IEnumerable<LoggedEvent> saved = null) =>
            _events = (saved ?? Enumerable.Empty<LoggedEvent>()).OrderBy(e => e.Day).ToList();

        public IReadOnlyList<LoggedEvent> All => _events;

        /// <summary>False when it says too little to be kept.</summary>
        public bool Add(LoggedEvent e)
        {
            if (string.IsNullOrEmpty(e?.Module) || string.IsNullOrEmpty(e.Kind) || float.IsNaN(e.Amount) || float.IsInfinity(e.Amount)) return false;
            int at = _events.Count;
            while (at > 0 && _events[at - 1].Day > e.Day) at--;
            _events.Insert(at, e);
            return true;
        }

        /// <summary>From this day on, newest last. Null = all kinds. Sums have a kind of their own, ending in <see cref="Folded"/>.</summary>
        public List<LoggedEvent> Since(float day, string kind = null) =>
            _events.Where(e => e.Day >= day && (kind == null || e.Kind == kind)).ToList();

        /// <summary>Call now and then. Ordinary events of past seasons become sums; landmarks stay. Over the limit, the oldest sums go first.</summary>
        public void Trim(float today)
        {
            // Whole seasons only, so that a sum is never added to twice.
            int Season(LoggedEvent e) => (int)Math.Floor(e.Day / Tuning.Season);
            int open = (int)Math.Floor((today - Tuning.KeepOrdinaryEvents) / Tuning.Season);
            bool Old(LoggedEvent e) => !e.Landmark && !e.Kind.EndsWith(Folded, StringComparison.Ordinal) && Season(e) < open;
            List<LoggedEvent> sums = _events.Where(Old).GroupBy(e => new { Season = Season(e), e.Module, e.Kind, e.Place }).Select(g => new LoggedEvent
            {
                Day = g.Max(e => e.Day), Module = g.Key.Module, Kind = g.Key.Kind + Folded, Place = g.Key.Place, Amount = g.Sum(e => e.Amount),
                Details = g.Count() + " events"
            }).ToList();
            _events.RemoveAll(Old);
            _events.AddRange(sums);
            List<LoggedEvent> sorted = _events.OrderBy(e => e.Day).ToList();
            _events.Clear();
            int over = Math.Max(0, sorted.Count - Tuning.MostEvents);
            foreach (LoggedEvent e in sorted)
                if (over > 0 && !e.Landmark) over--; else _events.Add(e);
        }
    }
}
