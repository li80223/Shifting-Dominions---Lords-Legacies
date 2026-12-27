using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// The watch-only recorder's memory and its report. It measures and writes down; it has no ideas and starts nothing.
    /// The report is also its memory: nothing goes into the save, so after loading it reads back what it wrote.
    /// One line per finding, fields separated by tabs, the first one says what the line is. New fields go at the end.
    /// </summary>
    public sealed class Recording
    {
        public static readonly string[] Head =
        {
            "# Campaign manager, recorder. Format 1. It only watches. Days count from the start of the campaign, in a year of 84.",
            "# start: recording began or a save was loaded; later days written above it belong to an abandoned line of play.",
            "# taken: day, place, old owner, new owner. world, realm and player: what the recorder needs to remember.",
            "# Not measured: men lost, rebels' age, supplies of the camp.",
            "week\tday\treal powers\tlargest\tits share\tstate\ttrend\tsnowball\tstandstill\tconcern\ttaken in 12 weeks\trealms\trebel clans\tdying\tfit men\tbest men\tpurse\tplayer ruined\tbandits\tprosperity"
        };

        private readonly Director _director = new Director(0, Setting.Watch);
        private readonly Dictionary<string, float> _taken = new Dictionary<string, float>();
        private Dictionary<string, string> _owners;
        /// <summary>Lines of an earlier report that couldn't be read.</summary>
        public readonly int BadLines;

        public IReadOnlyList<WorldReading> World => _director.World;

        /// <param name="report">The report so far, or null.</param>
        /// <param name="day">Today. What the report says of today and later never happened in this save.</param>
        public Recording(IEnumerable<string> report, float day)
        {
            foreach (string line in report ?? Enumerable.Empty<string>())
            {
                string[] f = (line ?? "").Split('\t');
                if (f[0] == "" || f[0][0] == '#' || f[0] == "week") continue;
                if (f[0] == "start" && f.Length > 1 && Text.TryExact(f[1], out float start)) Forget(start);
                else if (f[0] == "taken" && f.Length > 4 && Text.TryExact(f[1], out float when)) _taken[Text.Unescape(f[2]) ?? ""] = when;
                else if (f[0] == "event" || !DirectorText.ReadLine(line, _director)) BadLines++;
            }
            Forget(day);
        }

        private void Forget(float from)
        {
            _director.World.RemoveAll(r => r.Day >= from);
            _director.Player.RemoveAll(r => r.Day >= from);
            _director.Realms.RemoveAll(r => r.Day >= from);
            foreach (string place in _taken.Where(t => t.Value >= from).Select(t => t.Key).ToList()) _taken.Remove(place);
        }

        public static string Start(float day) => "start\t" + Text.Exact(day);

        /// <summary>One look. Fills in what only a memory can know, measures, and returns the lines to add to the report.</summary>
        /// <param name="gold">The player's.</param>
        /// <param name="prosperity">Of all towns and castles together, as the game counts it.</param>
        public List<string> Look(Snapshot now, int gold, float prosperity, out Diagnosis wrong)
        {
            var lines = new List<string>();
            if (_owners != null)
                foreach (Place p in now.Places.Where(p => _owners.TryGetValue(p.Id, out string before) && before != p.Owner))
                {
                    _taken[p.Id] = now.Day;
                    lines.Add(string.Join("\t", "taken", Text.Exact(now.Day), Text.Escape(p.Id), Text.Escape(_owners[p.Id]), Text.Escape(p.Owner)));
                }
            Begin(now);
            foreach (Place p in now.Places) if (_taken.TryGetValue(p.Id, out float since)) p.HeldDays = now.Day - since;

            PlayerReading seen = now.Player?.Reading;
            if (seen != null)
            {
                int best = _director.Player.Where(r => now.Day - r.Day <= Tuning.Year).Select(r => r.FitMen).DefaultIfEmpty(0).Max();
                best = Math.Max(best, seen.FitMen);
                now.Player.Reading = new PlayerReading(now.Day, seen.FitMen, best, Purse(gold, seen.FitMen, best), seen.HasLand, seen.Captive);
            }

            wrong = _director.Measure(now);
            WorldReading w = _director.World[_director.World.Count - 1];
            lines.Add(DirectorText.Line(w));
            if (seen != null) lines.Add(DirectorText.Line(now.Player.Reading));
            lines.AddRange(_director.Realms.Where(r => r.Day == now.Day).Select(DirectorText.Line));
            PlayerReading me = now.Player?.Reading;
            lines.Add(string.Join("\t", "week", Text.N(now.Day), Text.N(w.EffectivePowers), Text.Escape(w.Largest), Text.Percent(w.LargestShare), wrong.State,
                Text.Exact((float)Math.Round(wrong.Trend, 2)), Yes(wrong.Snowball), Yes(wrong.Standstill), Text.Exact((float)Math.Round(wrong.Concern, 2)), w.ChangedHands,
                now.Realms.Count(r => !r.FromRebellion), now.Realms.Count(r => r.FromRebellion), Text.Escape(string.Join(" ", wrong.Fading)),
                me?.FitMen ?? 0, me?.BestMen ?? 0, Text.N(me?.Purse ?? 0), Yes(wrong.PlayerRuined), now.MasterlessMen, Text.Exact((float)Math.Round(prosperity))));
            return lines;
        }

        /// <summary>Who holds what when recording begins, so that the first week's conquests are seen too.</summary>
        public void Begin(Snapshot now) => _owners = now.Places.ToDictionary(p => p.Id, p => p.Owner);

        private static string Yes(bool b) => b ? "yes" : "no";

        /// <summary>Gold against the cost of getting back to half the best strength. Never more than 99, which means "plenty".</summary>
        public static float Purse(int gold, int fit, int best)
        {
            float missing = best / 2f - fit;
            return missing <= 0 ? 99 : Math.Min(99, Math.Max(0, gold) / (missing * Tuning.GoldPerMan));
        }
    }
}
