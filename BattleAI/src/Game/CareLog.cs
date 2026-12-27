using System;
using System.IO;
using System.Linq;
using System.Text;
using OverhaulBattleAI.Rules;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulBattleAI
{
    /// <summary>
    /// Sums for one battle, one column of them per way of fighting, written to Reports\care.txt when it ends. No line per soldier.
    /// </summary>
    internal sealed class CareLog
    {
        /// <summary>What was seen while one way was switched on.</summary>
        private sealed class Part
        {
            public string Name;
            public float Seconds;
            public readonly long[] Causes = new long[Enum.GetValues(typeof(Cause)).Length], Footings = new long[Enum.GetValues(typeof(Footing)).Length];
            public long Thoughts, Crowded, OneOnOne;
            public double Gaps;
            public int Most, LeftOut;
            public double WorkMs, WorkMostMs;
            public long Ticks;
            public int Fallen;
            /// <summary>Looks at an enemy on the ground, how near the nearest was, and blows let go at one and that got through.</summary>
            public long Downs, AtDown, HitDown;
            public float DownNearest = 99;
            public long Lone, LoneMen, LoneGoing;
            public int LoneMost;
            public double Breaths, Stamina;
            public float BreathLeast = 1;
            public readonly long[] SprintsAsked = new long[2], SprintsGiven = new long[2];
            /// <summary>Hurries that were asked for in a row with the same answer.</summary>
            public readonly System.Collections.Generic.List<Asked1> Hurries = new System.Collections.Generic.List<Asked1>();
            /// <summary>Breath near an enemy, by quarters of a minute; looks without a hint, by reason; blows, and those within 2 s of the last.</summary>
            public readonly System.Collections.Generic.SortedDictionary<int, (double Sum, int Looks)> ByTime = new System.Collections.Generic.SortedDictionary<int, (double, int)>();
            public readonly long[] Unhinted = new long[Enum.GetValues(typeof(Cause)).Length];
            public long Near, LetGo, SoonAgain;
            public readonly Run[] Runs = Enum.GetValues(typeof(Pace)).Cast<Pace>().Select(_ => new Run()).ToArray();
            public readonly long[] Turns = new long[7], Endings = new long[Enum.GetValues(typeof(Ending)).Length];
            public readonly long[] Hints = new long[4], Taken = new long[4]; public bool Heard;
            /// <summary>Swings by the hint they began under: let go, taken back, and knocked out of his hand by a hit; seconds of drawing back. And new hints.</summary>
            public readonly long[] DrewGo = new long[4], DrewBack = new long[4], DrewHit = new long[4]; public double DrewSum; public float DrewMost, BackMost; public long NewHints;
            public long Pauses, Quick, Bursting, Held, Told; public double PauseSum, Wear, Good; public float PauseLeast = 99;
            /// <summary>Changes of opponent by reason, how long men kept one, and looks without one; blows begun by hint, at someone else, and those that met someone else.</summary>
            public readonly long[] Changes = new long[Enum.GetValues(typeof(OpponentChange)).Length], Begun = new long[4];
            public long Kept, KeptShort, Without, WithoutFar, AtOther, MetOther;
            public double KeptSum;
            /// <summary>What pairing answered: looks by role, why bonds ended and began, and how often the game chose someone else after all.</summary>
            public readonly long[] Roles = new long[Enum.GetValues(typeof(PairRole)).Length], BondsEnded = new long[Enum.GetValues(typeof(PairCause)).Length], BondsBegan = new long[Enum.GetValues(typeof(PairCause)).Length];
            public long Overruled, PairTimes;
            public double PairMs, PairMostMs;
            public readonly Blows[] Swings = { new Blows(), new Blows() };
        }

        private sealed class Asked1 { public int Man, Times; public float From, To; public bool Given; }

        /// <summary>What men at one pace were told and what they did.</summary>
        private sealed class Run { public long Looks; public double Asked, Speed, Share; }

        /// <summary>From how far blows started.</summary>
        private sealed class Blows { public long All, Beyond, Far, WithStep, OutOfReach; public double Gaps, Reaches; public float Most; }

        private static readonly object Gate = new object();
        private static string _error;

        private readonly System.Collections.Generic.List<Part> _parts = new System.Collections.Generic.List<Part>();
        private long _frames;
        private double _own, _world;

        public bool Asked;

        private Part For(string mode)
        {
            Part p = _parts.FirstOrDefault(x => x.Name == mode);
            if (p == null) _parts.Add(p = new Part { Name = mode });
            return p;
        }

        public void Tick(string mode, float dt, int thinking, int leftOut, double ms)
        {
            Part p = For(mode);
            p.Seconds += dt; p.Ticks++; p.Most = Math.Max(p.Most, thinking); p.LeftOut = Math.Max(p.LeftOut, leftOut);
            p.WorkMs += ms; p.WorkMostMs = Math.Max(p.WorkMostMs, ms);
        }

        public void Thought(string mode, Cause why, Footing footing, float gap, float friendAhead, int friendsOnHim)
        {
            Part p = For(mode);
            p.Thoughts++; p.Causes[(int)why]++; p.Footings[(int)footing]++; p.Gaps += gap;
            if (friendAhead < 0.8f) p.Crowded++;
            if (friendsOnHim == 0) p.OneOnOne++;
        }

        /// <summary>How crowded it is around an enemy who stands alone against three or more.</summary>
        public void Around(string mode, int facing, int helpers, int going)
        {
            if (helpers > 0 || facing <= Tuning.AtMostGoing) return;
            Part p = For(mode);
            p.Lone++; p.LoneMen += facing; p.LoneGoing += going; p.LoneMost = Math.Max(p.LoneMost, going);
        }

        /// <summary>Only men who are on the move, or every pause would count as slow.</summary>
        public void Speed(string mode, Pace pace, Vec2 given, float speed, float top)
        {
            if (given.Length < 0.2f || top < 0.1f) return;
            Run r = For(mode).Runs[(int)pace];
            r.Looks++; r.Asked += given.Length; r.Speed += speed; r.Share += speed / top;
        }

        /// <param name="reach">Of his weapon alone; <paramref name="step"/> is what a quick step would add at that moment.</param>
        public void Swing(string mode, bool letsGo, float gap, float reach, float step)
        {
            Blows b = For(mode).Swings[letsGo ? 1 : 0];
            b.All++; b.Gaps += gap; b.Reaches += reach; b.Most = Math.Max(b.Most, gap - reach);
            if (gap > reach + 0.1f) b.Beyond++;
            if (gap > reach + 0.5f) b.Far++;
            if (step > 0) b.WithStep++;
            if (gap > reach + step + 0.1f) b.OutOfReach++;
        }

        /// <summary>A turn is over, after so many blows.</summary>
        public void Turn(string mode, int blows) => For(mode).Turns[Math.Min(blows, 6)]++;

        /// <summary>Seconds from one blow of a turn to the next.</summary>
        public void Between(string mode, float seconds)
        {
            Part p = For(mode);
            p.Pauses++; p.PauseSum += seconds; p.PauseLeast = Math.Min(p.PauseLeast, seconds);
            if (seconds <= Tuning.RowEnds) p.Quick++;
        }

        public void Hint(string mode, Guarding guard, bool? taken)
        {
            Part p = For(mode);
            p.Hints[(int)guard]++; p.Heard |= taken != null;
            if (taken == true) p.Taken[(int)guard]++;
        }

        public void Ended(string mode, Ending how, bool other) { Part p = For(mode); p.Endings[(int)how]++; if (other) p.MetOther++; }

        /// <param name="kept">Seconds he had the one before; null = he had none.</param>
        /// <param name="why">Null = pairing gave its reasons (<see cref="Paired"/>).</param>
        public void Changes(string mode, OpponentChange? why, float? kept)
        {
            Part p = For(mode);
            if (why != null) p.Changes[(int)why.Value]++;
            if (kept == null) return;
            p.Kept++; p.KeptSum += kept.Value;
            if (kept < 2) p.KeptShort++;
        }

        public void Paired(string mode, PairRole role, bool changed, PairCause ended, PairCause began)
        {
            Part p = For(mode);
            p.Roles[(int)role]++;
            if (!changed) return;
            if (ended != PairCause.None) p.BondsEnded[(int)ended]++;
            if (role != PairRole.Free) p.BondsBegan[(int)began]++;
        }

        public void Overruled(string mode) => For(mode).Overruled++;

        public void PairWork(string mode, double ms) { Part p = For(mode); p.PairTimes++; p.PairMs += ms; p.PairMostMs = Math.Max(p.PairMostMs, ms); }

        /// <summary>An enemy is near, but not the one he is after.</summary>
        public void NoOpponent(string mode, bool far) { Part p = For(mode); p.Without++; if (far) p.WithoutFar++; }

        /// <summary>He draws for a blow, under this hint, and maybe at someone other than the man we judge.</summary>
        public void Drew(string mode, float seconds, Guarding hint, bool letGo, bool struck)
        {
            Part p = For(mode);
            (letGo ? p.DrewGo : struck ? p.DrewHit : p.DrewBack)[(int)hint]++;
            if (letGo) { p.DrewSum += seconds; p.DrewMost = Math.Max(p.DrewMost, seconds); } else if (!struck) p.BackMost = Math.Max(p.BackMost, seconds);
        }

        public void NewHint(string mode) => For(mode).NewHints++;

        public void Begins(string mode, Guarding hint, bool other) { Part p = For(mode); p.Begun[(int)hint]++; if (other) p.AtOther++; }

        /// <summary>The guard a man in his turn has before him, and what Combat tells about it.</summary>
        public void Guard(string mode, float held, float wear, int? good, bool listens)
        {
            Part p = For(mode);
            p.Bursting++; p.Wear += wear;
            if (held >= Tuning.GuardHeldFor) p.Held++;
            if (good != null) { p.Told++; p.Good += good.Value; }
            Listens |= listens;
        }

        public bool Listens;

        public void Breath(string mode, float breath, float stamina, float now)
        {
            Part p = For(mode);
            p.ByTime.TryGetValue((int)(now / 15), out (double Sum, int Looks) t); p.ByTime[(int)(now / 15)] = (t.Sum + breath, t.Looks + 1);
            p.Breaths += breath; p.Stamina += stamina; p.BreathLeast = Math.Min(p.BreathLeast, breath);
        }

        /// <summary>Combat's log has the same clock, so its reasons for a refusal can be found by time and man.</summary>
        public void Sprint(string mode, bool flees, bool given, int man, float now)
        {
            Part p = For(mode); p.SprintsAsked[flees ? 1 : 0]++; if (given) p.SprintsGiven[flees ? 1 : 0]++;
            Asked1 last = p.Hurries.LastOrDefault(h => h.Man == man);
            if (last != null && last.Given == given && now - last.To < 1.5f) { last.To = now; last.Times++; }
            else if (p.Hurries.Count < HurriesKept) p.Hurries.Add(new Asked1 { Man = man, From = now, To = now, Times = 1, Given = given });
        }

        private const int HurriesKept = 40;

        /// <summary>A man near an enemy about whose guard we say nothing: Combat decides alone there.</summary>
        public void NoHint(string mode, Guarding guard, Cause why, float gap) { if (gap > Tuning.CareFromM) return; Part p = For(mode); p.Near++; if (guard == Guarding.None) p.Unhinted[(int)why]++; }

        /// <summary>Every blow that is let go, in his turn or not.</summary>
        public void Blow(string mode, float sinceLast) { Part p = For(mode); p.LetGo++; if (sinceLast <= 2) p.SoonAgain++; }

        public void Down(string mode, float gap) { Part p = For(mode); p.Downs++; p.DownNearest = Math.Min(p.DownNearest, gap); }
        public void AtDown(string mode, bool hit) { Part p = For(mode); if (hit) p.HitDown++; else p.AtDown++; }

        public void Fell(string mode) => For(mode).Fallen++;

        /// <summary>Is the input we get in the soldier's own frame, as for the player? His real movement tells: 1 = always that way, 0 = no relation.</summary>
        public void Frame(Vec2 wanted, Vec2 look, Vec2 moves)
        {
            if (wanted.Length < 0.5f || moves.Length < 1.5f || look.Normalize() < 0.01f) return;
            Steering.ToOwnFrame(moves.x, moves.y, look.x, look.y, out float right, out float forward);
            float size = wanted.Length * moves.Length;
            _frames++; _own += (wanted.x * right + wanted.y * forward) / size; _world += (wanted.x * moves.x + wanted.y * moves.y) / size;
        }

        /// <summary>Any thread. The first one is kept.</summary>
        public static void Error(Exception e) { lock (Gate) if (_error == null) _error = e.ToString(); }

        public static bool Failed { get { lock (Gate) return _error != null; } }

        public void Save()
        {
            string error;
            lock (Gate) { error = _error; _error = null; }
            if (_parts.Count == 0 && error == null) return;
            var t = new StringBuilder();
            t.AppendLine("Overhaul Battle AI " + SubModule.Version + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            t.AppendLine("the engine asks us about soldiers' steps: " + (Asked ? "yes" : "NO, so nothing was changed"));
            t.AppendLine(_frames == 0 ? "input frame: not measured" : "input frame over " + _frames + " looks: own " + (_own / _frames).ToString("0.00") + ", world " + (_world / _frames).ToString("0.00") + " (own should be near 1)");
            foreach (Part p in _parts)
            {
                double n = Math.Max(1, p.Thoughts);
                t.AppendLine("-- " + p.Name + ", " + p.Seconds.ToString("0") + " s, " + p.Fallen + " men on foot fell");
                t.AppendLine("   men near an enemy: " + p.Thoughts + " looks, most at once " + p.Most + ", most left out " + p.LeftOut);
                t.AppendLine("   average distance to the enemy " + (p.Gaps / n).ToString("0.00") + " m; closer than 0.8 m behind a friend " + Share(p.Crowded, n) + "; first at his enemy " + Share(p.OneOnOne, n));
                if (p.Lone > 0) t.AppendLine("   around an enemy alone against three or more: " + p.Lone + " looks, " + (p.LoneMen / (double)p.Lone).ToString("0.0") + " men facing him, " + (p.LoneGoing / (double)p.Lone).ToString("0.0") + " of them at him, at most " + p.LoneMost);
                t.AppendLine("   steps: " + string.Join(", ", p.Footings.Select((c, i) => (Footing)i + " " + Share(c, n))));
                t.AppendLine("   why: " + string.Join(", ", p.Causes.Select((c, i) => (c, i)).Where(x => x.c > 0).OrderByDescending(x => x.c).Select(x => (Cause)x.i + " " + Share(x.c, n))));
                for (int i = 0; i < p.Runs.Length; i++)
                    if (p.Runs[i].Looks > 0) { Run r = p.Runs[i]; double k = r.Looks; t.AppendLine("   pace " + (Pace)i + ": " + r.Looks + " looks at men on the move with room to, step asked for " + (r.Asked / k).ToString("0.00") + " of a full one, really " + (r.Speed / k).ToString("0.0") + " m/s, " + Share((long)(r.Share * 1000), k * 1000) + " of top speed"); }
                for (int i = 0; i < 2; i++)
                    if (p.Swings[i].All > 0) { Blows b = p.Swings[i]; double k = b.All; t.AppendLine("   blows " + (i == 0 ? "begun: " : "let go: ") + b.All + ", from " + (b.Gaps / k).ToString("0.00") + " m on average (reach " + (b.Reaches / k).ToString("0.00") + " m); more than 0.1 m outside reach " + Share(b.Beyond, k) + ", more than 0.5 m " + Share(b.Far, k) + ", farthest " + b.Most.ToString("0.00") + " m outside; with a quick step ready " + Share(b.WithStep, k)); }
                if (p.Downs > 0) t.AppendLine("   enemies on the ground: " + p.Downs + " looks at one, from " + p.DownNearest.ToString("0.00") + " m at the nearest; blows let go at one " + p.AtDown + ", got through " + p.HitDown);
                long turns = p.Turns.Sum();
                if (turns > 0) t.AppendLine("   turns: " + turns + ", " + (p.Turns.Select((c, i) => c * (double)i).Sum() / turns).ToString("0.0") + " blows each; " + string.Join(", ", p.Turns.Select((c, i) => i + (i == 6 ? " or more: " : ": ") + c)));
                if (p.Pauses > 0) t.AppendLine("   between two blows of a man in his turn: " + (p.PauseSum / p.Pauses).ToString("0.00") + " s on average, " + p.PauseLeast.ToString("0.00") + " s at least, " + Share(p.Quick, p.Pauses) + " within " + Tuning.RowEnds.ToString("0.0") + " s");
                if (p.Bursting > 0) t.AppendLine("   before him the enemy only held his guard " + Share(p.Held, p.Bursting) + " of the time, worn " + (100 * p.Wear / p.Bursting).ToString("0") + "% on average; good blows left " + (p.Told == 0 ? "not told" : (p.Good / p.Told).ToString("0.0")));
                if (p.Roles.Sum() > 0) t.AppendLine("   pairing: " + string.Join(", ", p.Roles.Select((c, i) => (PairRole)i + " " + Share(c, p.Roles.Sum()))) + "; began " + Reasons(p.BondsBegan) + "; ended " + Reasons(p.BondsEnded) + "; the game chose someone else " + p.Overruled + " times; " + (p.PairMs / Math.Max(1, p.PairTimes)).ToString("0.0") + " ms each, " + p.PairMostMs.ToString("0.0") + " at most");
                t.AppendLine("   opponents: " + (p.Changes.Sum() > 0 ? "the game changed them " + p.Changes.Sum() + " times (" + string.Join(", ", p.Changes.Select((c, i) => (OpponentChange)i + " " + c)) + "); " : "") + (p.Kept == 0 ? "none given up" : "kept for " + (p.KeptSum / p.Kept).ToString("0.0") + " s on average, " + Share(p.KeptShort, p.Kept) + " under 2 s") + "; near an enemy without one " + Share(p.Without, n) + " of the looks (after someone far away " + p.WithoutFar + ")");
                t.AppendLine("   blows begun by hint: " + string.Join(", ", p.Begun.Select((c, i) => (Guarding)i + " " + c)) + "; out of reach, step included " + p.Swings[0].OutOfReach + ", at someone else than his opponent " + p.AtOther + "; blows that met someone else " + p.MetOther);
                t.AppendLine("   guard hints: " + string.Join(", ", p.Hints.Select((c, i) => (c, i)).Where(x => x.i > 0).Select(x => (Guarding)x.i + " " + x.c + (p.Heard ? " (" + p.Taken[x.i] + " taken)" : ""))) + (p.Heard ? "" : "; nobody listens"));
                if (p.DrewGo.Sum() + p.DrewBack.Sum() > 0) t.AppendLine("   swings drawn back: let go " + p.DrewGo.Sum() + ", after " + (p.DrewSum / Math.Max(1, p.DrewGo.Sum())).ToString("0.00") + " s on average, " + p.DrewMost.ToString("0.00") + " s at most; taken back " + p.DrewBack.Sum() + " (" + string.Join(", ", p.DrewBack.Select((c, i) => (Guarding)i + " " + c)) + "), after " + p.BackMost.ToString("0.00") + " s at most; stopped by a hit " + p.DrewHit.Sum());
                if (p.Hints.Sum() > 0) t.AppendLine("   new guard hints: " + p.NewHints + ", " + (p.NewHints * 60 / Math.Max(1, p.Hints.Sum() * Tuning.ThinksEvery)).ToString("0.0") + " a minute for each man");
                t.AppendLine("   how blows ended: " + (Listens ? string.Join(", ", p.Endings.Select((c, i) => (Ending)i + " " + c)) : "not told by Combat"));
                t.AppendLine("   breath near an enemy " + Share((long)(p.Breaths * 1000), n * 1000) + " on average, " + (p.BreathLeast * 100).ToString("0") + "% at least; stamina for the battle " + Share((long)(p.Stamina * 1000), n * 1000) + " on average (all 100%: Combat had nothing to say)");
                if (p.LetGo > 0) t.AppendLine("   all blows let go near an enemy: " + p.LetGo + ", " + (p.LetGo * 60 / Math.Max(1, n * Tuning.ThinksEvery)).ToString("0") + " a minute for each man, " + Share(p.SoonAgain, p.LetGo) + " within 2 s of his last");
                t.AppendLine("   breath every 15 s: " + string.Join(", ", p.ByTime.Take(40).Select(b => b.Key * 15 + " s " + (100 * b.Value.Sum / b.Value.Looks).ToString("0") + "%")));
                if (p.Near > 0) t.AppendLine("   near an enemy without a hint for his guard: " + Share(p.Unhinted.Sum(), p.Near) + (p.Unhinted.Sum() > 0 ? " (" + string.Join(", ", p.Unhinted.Select((c, i) => (c, i)).Where(x => x.c > 0).Select(x => (Cause)x.i + " " + x.c)) + ")" : ""));
                if (p.Hurries.Count > 0) t.AppendLine("   sprints by time" + (p.Hurries.Count == HurriesKept ? " (the first " + HurriesKept + ")" : "") + ": " + string.Join("; ", p.Hurries.Select(h => h.From.ToString("0.0") + "-" + h.To.ToString("0.0") + " man " + h.Man + " " + (h.Given ? "given" : "refused") + " " + h.Times)));
                t.AppendLine("   sprints asked for and given: in a charge " + p.SprintsAsked[0] + " and " + p.SprintsGiven[0] + ", running away " + p.SprintsAsked[1] + " and " + p.SprintsGiven[1]);
                t.AppendLine("   time per tick: " + (p.WorkMs / Math.Max(1, p.Ticks)).ToString("0.000") + " ms on average, " + p.WorkMostMs.ToString("0.0") + " ms at most");
            }
            if (error != null) t.AppendLine("ERROR, careful soldiers were switched off: " + error);
            t.AppendLine();
            try
            {
                string folder = Path.Combine(Path.GetFullPath(Path.Combine(BasePath.Name, "Modules")), "OverhaulBattleAI", "Reports");
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "care.txt"), t.ToString(), Encoding.UTF8);
            }
            catch (Exception e) { TaleWorlds.Library.Debug.Print("OverhaulBattleAI: no report, " + e.Message); }
        }

        private static string Reasons(long[] counts) => counts.Sum() == 0 ? "none" : string.Join(", ", counts.Select((c, i) => (c, i)).Where(x => x.c > 0).Select(x => (PairCause)x.i + " " + x.c));

        private static string Share(long part, double of) => (100 * part / of).ToString("0") + "%";
    }
}
