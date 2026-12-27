using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// One thing that happened, in the shape proposed for the shared campaign log (DESIGN.md, section 8).
    /// Ids are the game's own, never names, which change and are translated.
    /// </summary>
    public sealed class LoggedEvent
    {
        /// <summary>Added by whoever keeps the history; the reporter doesn't give it.</summary>
        public float Day;
        public string Module, Kind;
        public string Place, Actor, Target;
        public float Amount;
        /// <summary>Remembered for good.</summary>
        public bool Landmark;
        /// <summary>For people only. No rule reads it.</summary>
        public string Details;
    }

    /// <summary>
    /// The history as lines of text: the game saves lists of strings for itself, so a save holds no types of ours.
    /// New fields go at the end of a line, so older saves still load.
    /// </summary>
    public static class HistoryText
    {
        public const string Head = "OverhaulCampaignManager\t1";
        private const int Fields = 9;

        public static List<string> Write(IEnumerable<LoggedEvent> events)
        {
            var lines = new List<string> { Head };
            lines.AddRange(events.Select(e => string.Join("\t", Text.Exact(e.Day), Text.Escape(e.Module), Text.Escape(e.Kind), Text.Escape(e.Place),
                Text.Escape(e.Actor), Text.Escape(e.Target), Text.Exact(e.Amount), e.Landmark ? "1" : "0", Text.Escape(e.Details))));
            return lines;
        }

        /// <summary>Skips lines it can't read and says how many there were.</summary>
        public static List<LoggedEvent> Read(IReadOnlyList<string> lines, out int bad)
        {
            var events = new List<LoggedEvent>();
            bad = 0;
            if (lines == null) return events;
            foreach (string line in lines.Skip(1))
            {
                string[] f = (line ?? "").Split('\t');
                if (f.Length < Fields || !Text.TryExact(f[0], out float day) || !Text.TryExact(f[6], out float amount) || f[1] == "" || f[2] == "") { bad++; continue; }
                events.Add(new LoggedEvent
                {
                    Day = day, Module = Text.Unescape(f[1]), Kind = Text.Unescape(f[2]), Place = Text.Unescape(f[3]), Actor = Text.Unescape(f[4]),
                    Target = Text.Unescape(f[5]), Amount = amount, Landmark = f[7] == "1", Details = Text.Unescape(f[8])
                });
            }
            return events;
        }
    }
}
