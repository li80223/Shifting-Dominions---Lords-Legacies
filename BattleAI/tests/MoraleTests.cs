using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void MoraleTests()
    {
        Console.WriteLine("25. Shocks");
        var fight = new Strain { InContact = true, EnemyGap = 1 };
        var alone = new Strain { EnemyGap = 200 };
        float After(float training, params Shock[] shocks) { var m = new UnitMorale(training, false); foreach (Shock s in shocks) m.Suffer(s); return m.Level; }
        Check(Every<Shock>().All(s => { float raw = new UnitMorale(0.15f, false).Level - After(0.15f, s), best = new UnitMorale(0.65f, false).Level - After(0.65f, s); return raw <= 0 || raw > best; }), "training softens every shock");
        Check(After(0.35f, Shock.HitInBack) < After(0.35f, Shock.HitInSide), "a blow in the back is worse than one in the side");
        Check(new UnitMorale(0.65f, true).Level > new UnitMorale(0.15f, false).Level, "trained men with their captain start higher");
        Check(new UnitMorale(0.35f, false).Level - After(0.35f, Shock.HitInSide, Shock.HitInSide) < 2 * (new UnitMorale(0.35f, false).Level - After(0.35f, Shock.HitInSide)), "the same shock right again counts less");
        int BreaksAfter(int tier, params Shock[] extra) { var m = new UnitMorale(BattleUnit.TrainingOf(tier), false); foreach (Shock s in extra) m.Suffer(s); for (int lost = 0; lost < 100; lost++) { m.Losses(1 - lost / 100f); m.Next(fight, 1); if (m.Broken) return lost; } return 100; }
        int recruits = BreaksAfter(1), veterans = BreaksAfter(6);
        Console.WriteLine($"      in melee, losing one in a hundred each second: tier 1 breaks at {recruits}% lost, tier 3 at {BreaksAfter(3)}%, tier 6 at {veterans}%; hit in the back first: {BreaksAfter(1, Shock.HitInBack)}%, {BreaksAfter(3, Shock.HitInBack)}%, {BreaksAfter(6, Shock.HitInBack)}%");
        Check(recruits >= 25 && recruits <= 55 && veterans > recruits + 15 && veterans < 100, "recruits break after a third to a half, veterans much later, nobody fights to the last man");
        Check(BreaksAfter(3, Shock.HitInBack) < BreaksAfter(3) - 5, "a hammer in the back brings that forward");
        Check(Every<Shock>().All(s => { var m = new UnitMorale(0.15f, false); m.Suffer(s); return !m.Broken; }), "no single shock breaks a fresh unit");
        Check(!new UnitMorale(0.05f, false, 100).Broken && new UnitMorale(0.35f, false, 20).Level < new UnitMorale(0.35f, false).Level, "a surprise lowers the start, but breaks nobody by itself");

        Console.WriteLine("26. Breaking and rallying");
        UnitMorale Broken(float training, float left) { var m = new UnitMorale(training, false); m.Losses(left); for (int i = 0; i < 2000 && !m.Broken; i++) m.Next(new Strain { InContact = true, Outnumbered = true, EnemyGap = 1 }, 1); return m; }
        int Back(UnitMorale m, bool captain) { for (int i = 1; i < 300; i++) if (m.Next(new Strain { EnemyGap = 200, Captain = captain }, 1) != Nerve.Broken) return i; return -1; }
        Check(Back(Broken(0.35f, 0.8f), false) > (int)Tuning.RalliesAfter && Back(Broken(0.35f, 0.8f), true) < Back(Broken(0.35f, 0.8f), false), "left alone they come back, with a captain sooner");
        UnitMorale hunted = Broken(0.35f, 0.8f); for (int i = 0; i < 300; i++) hunted.Next(new Strain { EnemyGap = 20 }, 1);
        Check(hunted.Broken, "never with the enemy at their heels");
        Check(Back(Broken(0.35f, 0.2f), true) < 0, "nor when too few are left");
        int Times(float training) { var m = new UnitMorale(training, true); int n = 0; for (int r = 0; r < 6; r++) { for (int i = 0; i < 2000 && !m.Broken; i++) m.Next(new Strain { InContact = true, Outnumbered = true, EnemyGap = 1 }, 1); if (Back(m, true) < 0) break; n++; } return n; }
        Check(Times(0.25f) == 1 && Times(0.65f) == 2, "ordinary units rally once, the best twice, then it is over");
        var calm = new UnitMorale(0.35f, false); float start = calm.Level; calm.Losses(0.5f); for (int i = 0; i < 500; i++) calm.Next(alone, 1);
        Check(calm.Level < start && !calm.Broken, "rest helps, but the dead stay dead");
        Choices.Rallying = false; Check(Back(Broken(0.35f, 0.8f), true) < 0, "option: units that broke never return"); Choices.Rallying = true;

        Console.WriteLine("27. Fear spreads, and stops");
        // Ten units in a row, 20 m apart. The first breaks; each one that breaks shakes those near it once.
        int Chain(List<UnitMorale> row) { var told = new HashSet<int>(); row[0].Losses(0); for (bool more = true; more;) { more = false; for (int i = 0; i < row.Count; i++) if (row[i].Broken && told.Add(i)) { more = true; for (int j = 0; j < row.Count; j++) if (j != i && UnitMorale.Spreads(20 * Math.Abs(i - j))) row[j].Suffer(Shock.FriendsBreak); } } return row.Count(m => m.Broken); }
        Check(Chain(Enumerable.Range(0, 10).Select(_ => new UnitMorale(0.15f, false)).ToList()) == 1, "one unit that breaks doesn't sweep a fresh army away, not even recruits");
        List<UnitMorale> Worn(float training) => Enumerable.Range(0, 10).Select(_ => { var m = new UnitMorale(training, false); for (int i = 0; i < 9999 && m.Level > 0.26f; i++) m.Next(fight, 1); return m; }).ToList();
        Check(Chain(Worn(0.15f)) == 10 && Chain(Worn(0.65f)) < 10, "a worn army of recruits goes all at once, a trained one holds");
        Check(new UnitMorale(0.35f, false).Looks == 0 && Broken(0.35f, 0.8f).Looks == 1, "an enemy can see how shaken they are");
    }
}
