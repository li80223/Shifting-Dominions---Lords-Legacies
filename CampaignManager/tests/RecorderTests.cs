using System.Collections.Generic;
using System.Linq;
using OverhaulCampaignManager.Rules;

static partial class Program
{
    static void TheRecorder()
    {
        // A scene in which "big" takes a town from "mid" on day 70.
        Snapshot At(float day)
        {
            Snapshot s = Scene(day);
            if (day >= 70) s.Place("mid1").Owner = "big";
            s.Player.Reading = new PlayerReading(day, day < 50 ? 100 : 5, 0, 0, false, false);
            return s;
        }
        var file = new List<string>(Recording.Head) { Recording.Start(0) };
        List<string> Week(Recording r, float day, out Diagnosis d) { List<string> lines = r.Look(At(day), 500, 3000.4f, out d); file.AddRange(lines); return lines; }

        var rec = new Recording(null, 0);
        Diagnosis wrong = null;
        for (int day = 7; day <= 105; day += 7) Week(rec, day, out wrong);
        List<string> taken = file.Where(l => l.StartsWith("taken")).ToList();
        Check(taken.Count == 1 && taken[0] == "taken\t70\tmid1\tmid\tbig", "the recorder notes who took what, once");
        Check(rec.World.Last().ChangedHands == 1 + 1, "and counts it, with the town the scene took lately");
        Check(wrong.State == WorldState.OneSided && wrong.PlayerRuined, "it judges like the manager, with the player's best strength from its own memory");
        int columns = Recording.Head.Last().Split('\t').Length;
        Check(file.Where(l => l.StartsWith("week")).All(l => l.Split('\t').Length == columns), "every week has as many fields as the heading");
        Check(!file.Any(l => l.StartsWith("event")), "it has no ideas and starts nothing");

        var early = new Recording(null, 63);
        early.Begin(At(63));
        Check(early.Look(At(70), 0, 1, out _).Any(l => l.StartsWith("taken")), "a conquest in the first week after loading is seen");

        // The report is the memory.
        var copy = new List<string>(file);
        var again = new Recording(copy, 106);
        Check(again.BadLines == 0 && again.World.Count == 15, "after loading, it reads its own report back");
        string Next(Recording r) => string.Join("|", r.Look(At(112), 500, 3000.4f, out _));
        Check(Next(again) == Next(rec), "and goes on as if nothing had happened");
        var earlier = new Recording(copy, 50);
        Check(earlier.World.Count == 7 && earlier.World.All(w => w.Day < 50), "an older save forgets what came later");
        copy.Add(Recording.Start(50)); copy.AddRange(earlier.Look(At(56), 500, 1, out _));
        Check(new Recording(copy, 200).World.Select(w => w.Day).SequenceEqual(new float[] { 7, 14, 21, 28, 35, 42, 49, 56 }), "and the abandoned line of play stays out for good");
        copy.Add("world\tcut o");
        Check(new Recording(copy, 200).BadLines == 1, "a line cut short is skipped");
        Check(Recording.Purse(0, 5, 100) == 0 && Recording.Purse(0, 80, 100) == 99 && Near(Recording.Purse((int)(45 * Tuning.GoldPerMan), 5, 100), 1), "the purse is gold against the cost of half the old strength");
    }
}
