using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OverhaulAftermath.Rules;

static partial class Program
{
    static void SaveTests()
    {
        Console.WriteLine("12. Saving");
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var hero = new HeroInjuries();
            hero.Hurt(InjuryKind.Arm); hero.Pass(15, 1, () => 0f); hero.Hurt(InjuryKind.Arm); hero.Hurt(InjuryKind.Leg); hero.Pass(3.5f, 1, () => 1f);
            var parties = new Dictionary<string, WoundedMen> { ["lord_1"] = new WoundedMen(40, 12.75f), ["empty"] = new WoundedMen() };
            var heroes = new Dictionary<string, HeroInjuries> { ["hero_1"] = hero };
            List<string> lines = AftermathSave.Write(parties, heroes);
            var p = new Dictionary<string, WoundedMen>(); var h = new Dictionary<string, HeroInjuries>();
            Check(AftermathSave.Read(lines, p, h) == 0 && p.Count == 1 && p["lord_1"].Total == 40 && p["lord_1"].Serious == 12.75f, "a party's wounded come back as they were, in any language");
            Check(h["hero_1"].All.Count == 2 && h["hero_1"].Arms == hero.Arms && h["hero_1"].All[1].DaysLeft == hero.All[1].DaysLeft, "so do a hero's injuries");
            h["hero_1"].Pass(100, 1, () => 1f);
            Check(h["hero_1"].All.Single().Stage == InjuryStage.OldWound, "an old wound that was hurt again still heals back into an old wound");
            Check(lines.SequenceEqual(AftermathSave.Write(p, new Dictionary<string, HeroInjuries> { ["hero_1"] = hero })), "saving twice gives the same lines");
            string[] broken = { null, "", "party\tx", "party\tx\tmany\t1", "party\tx\t5\tNaN", "hero\ty\tNose\tHealing\t1\t1\t0", "hero\ty\tArm\t7\t1\t1\t0", "party\tz\t5\t900" };
            Check(AftermathSave.Read(broken, p, h) == 7 && p.Count == 1 && p["z"].Serious == 5 && h.Count == 0, "broken lines are counted and skipped, impossible numbers brought into bounds");
            Check(AftermathSave.Read(null, p, h) == 0 && p.Count == 0, "a save without us reads as nothing");
        }
        finally { CultureInfo.CurrentCulture = before; }
    }
}
