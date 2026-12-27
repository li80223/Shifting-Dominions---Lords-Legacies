using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// The manager's memory as lines of text, like <see cref="HistoryText"/> and for the same reasons.
    /// The log isn't in it: it goes to the shared history. The setting, seed and way are the caller's options.
    /// </summary>
    public static class DirectorText
    {
        public const string Head = "OverhaulCampaignManager.state\t1";

        private static string N(float? x) => x == null ? "" : Text.Exact(x.Value);
        private static string L(params string[] fields) => string.Join("\t", fields);
        internal static string Line(WorldReading r) => L("world", N(r.Day), Text.Escape(r.Largest), N(r.LargestShare), N(r.EffectivePowers), N(r.ChangedHands));
        internal static string Line(PlayerReading r) => L("player", N(r.Day), N(r.FitMen), N(r.BestMen), N(r.Purse), r.HasLand ? "1" : "0", r.Captive ? "1" : "0");
        internal static string Line(RealmReading r) => L("realm", N(r.Day), Text.Escape(r.Id), N(r.Land), N(r.Strength), N(r.BestLand), N(r.BestStrength));

        public static List<string> Write(Director d)
        {
            var lines = new List<string> { Head };
            lines.AddRange(d.World.Select(Line));
            lines.AddRange(d.Player.Select(Line));
            lines.AddRange(d.Realms.Select(Line));
            lines.AddRange(d.Events.Select(e => L("event", e.Tool.ToString(), e.Plan.ToString(), e.Stage.ToString(), Text.Escape(e.Cause), Text.Escape(e.Place),
                N(e.SignDay), N(e.StartDay), N(e.EndDay), N(e.BeganDay), Text.Escape(e.Against), Text.Escape(e.For), Text.Escape(e.Leader), Text.Escape(e.Partner),
                Text.Escape(e.PeaceWith), Text.Escape(e.Sign), Text.Escape(e.Price), N(e.Men), N(e.NewMen), N(e.Severity), N(e.Cost), N(e.PowersBefore),
                e.Imagined ? "1" : "0", e.Judged ? "1" : "0")));
            return lines;
        }

        /// <summary>Adds what it can read to a fresh manager, and says how many lines it couldn't.</summary>
        public static int Read(IReadOnlyList<string> lines, Director d) => (lines ?? new string[0]).Skip(1).Count(line => !ReadLine(line, d));

        /// <summary>False when it can't be read; nothing is added then.</summary>
        internal static bool ReadLine(string line, Director d)
        {
            try
                {
                    string[] f = (line ?? "").Split('\t');
                    float N(int i) => Text.TryExact(f[i], out float x) ? x : throw new FormatException();
                    float? Maybe(int i) => f[i] == "" ? (float?)null : N(i);
                    string S(int i) => Text.Unescape(f[i]);
                    T E<T>(int i) where T : struct => Enum.TryParse(f[i], out T value) && Enum.IsDefined(typeof(T), value) ? value : throw new FormatException();
                    switch (f[0])
                    {
                        case "world": d.World.Add(new WorldReading(N(1), S(2), N(3), N(4), (int)N(5))); break;
                        case "player": d.Player.Add(new PlayerReading(N(1), (int)N(2), (int)N(3), N(4), f[5] == "1", f[6] == "1")); break;
                        case "realm": d.Realms.Add(new RealmReading(N(1), S(2), N(3), N(4), N(5), N(6))); break;
                        case "event":
                            d.Events.Add(new SteeringEvent(E<Tool>(1), S(4), S(5), N(6), N(7))
                            {
                                Plan = E<Plan>(2), Stage = E<Stage>(3), EndDay = Maybe(8), BeganDay = Maybe(9), Against = S(10), For = S(11), Leader = S(12),
                                Partner = S(13), PeaceWith = S(14), Sign = S(15), Price = S(16), Men = (int)N(17), NewMen = (int)N(18), Severity = N(19),
                                Cost = N(20), PowersBefore = N(21), Imagined = f[22] == "1", Judged = f[23] == "1"
                            });
                            break;
                        default: return false;
                    }
                return true;
            }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException) { return false; }
        }
    }
}
