using System.Collections.Generic;
using System.Linq;
using OverhaulCampaignManager.Rules;

static partial class Program
{
    /// <summary>A reading a week, one for each pair of effective powers and largest share.</summary>
    static List<WorldReading> Weeks(params (float powers, float share)[] weeks) =>
        weeks.Select((w, i) => new WorldReading(i * 7, "k0", w.share, w.powers, 5)).ToList();
    static Diagnosis Judge(List<WorldReading> weeks, float expected = 5) => Diagnosis.Of(weeks, null, null, expected);
    static (float, float)[] Many(int n, float powers, float share) => Enumerable.Repeat((powers, share), n).ToArray();

    static void TheReadings()
    {
        (float, float) good = (6, 0.2f), bad = (2, 0.6f), edge = (2.6f, 0.49f);
        Check(Judge(Weeks(good, good, bad, good)).State == WorldState.Open, "one bad week raises no alarm");
        Check(Judge(Weeks(good, bad, bad, bad, bad)).State == WorldState.OneSided, "three weeks of it do");
        Check(Judge(Weeks(bad, bad, bad, bad, good)).State == WorldState.OneSided, "one good week doesn't end it");
        Check(Judge(Weeks(bad, bad, bad, bad, edge, edge, edge, edge, edge, edge)).State == WorldState.OneSided, "just past the limit doesn't end it either");
        Check(Judge(Weeks(bad, bad, bad, bad, good, good, good, good, good)).State == WorldState.Open, "four good weeks do");
        Check(Judge(Weeks(Many(6, 1.2f, 0.9f)), 1).Concern == 0, "a story of unification is no concern");

        Diagnosis fall = Judge(Weeks(Many(1, 7, 0.2f).Concat(Many(12, 5.4f, 0.3f)).ToArray()));
        Check(fall.Snowball && Near(fall.Trend, 5.4f / 7) && fall.Concern > 0, "a fast loss of powers is a snowball before the limit is reached");
        Check(!Judge(Weeks(Many(1, 12, 0.1f).Concat(Many(12, 9, 0.15f)).ToArray())).Snowball, "but not while there are plenty");
        var still = Enumerable.Range(0, 40).Select(i => new WorldReading(i * 7, "k0", 0.2f, 6, 0)).ToList();
        Check(Judge(still).Standstill && !Judge(still.Take(20).ToList()).Standstill, "many powers and no change is a standstill, but only after a long time");
        Check(Judge(new List<WorldReading>()).Concern == 0, "no readings, no concern");

        List<RealmReading> Realm(params float[] land) => land.Select((l, i) => new RealmReading(i * 7, "b", l, l * 100, 10, 1000)).ToList();
        bool Fades(List<RealmReading> r) => Diagnosis.Of(r.Select(x => new WorldReading(x.Day, "k", 0.2f, 6, 5)).ToList(), null, r, 5).Fading.Contains("b");
        Check(Fades(Realm(10, 2, 2, 2, 2)) && !Fades(Realm(10, 10, 10, 2, 2)), "a realm with a fifth left is dying after three weeks, not one");
        Check(Fades(Realm(2, 2, 2, 2, 3, 3, 3, 3, 3)) && !Fades(Realm(2, 2, 2, 2, 5, 5, 5, 5, 5)), "a little land back doesn't save it, half does");

        PlayerReading P(float day, int men) => new PlayerReading(day, men, 100, 0.1f, false, false);
        Check(Player.CannotRecover(new[] { P(0, 5), P(7, 5), P(14, 5), P(21, 25), P(28, 25) }), "a ruined player with a few more men is still ruined");
        Check(!Player.CannotRecover(new[] { P(0, 5), P(7, 5), P(14, 5), P(21, 40), P(28, 40) }), "and no longer with enough of them");
        Check(Near(Calendar.ToGame(84, 24), 24) && Near(Calendar.ToRules(12, 24), 42), "fast mode: a year is a year");
        Check(Calendar.Warning(84) == Tuning.Warning && Near(Calendar.ToGame(Calendar.Warning(24), 24), 3), "and a warning still lasts three real days");
        Check(Roll.Of(1, 7, "x") == Roll.Of(1, 7, "x") && Roll.Of(1, 7, "x") != Roll.Of(1, 14, "x"), "a roll is the same when asked again");
        float mean = Enumerable.Range(0, 4000).Average(i => Roll.Of(5, i, "pick"));
        Check(mean > 0.47f && mean < 0.53f, "rolls are spread evenly");
    }
}
