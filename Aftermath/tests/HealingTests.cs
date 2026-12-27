using System;
using OverhaulAftermath.Rules;

static partial class Program
{
    /// <summary>Runs something with other choices, and puts ours back.</summary>
    static T With<T>(Choices choices, Func<T> what)
    {
        Choices before = Choices.Now;
        Choices.Now = choices;
        try { return what(); } finally { Choices.Now = before; }
    }

    static void HealingTests()
    {
        Console.WriteLine("6. Place, care and choices");
        var men = new WoundedMen(100, 50);
        float march = Healing.MenPerDay(men, 5), camp = Healing.MenPerDay(men, 5, false, Place.Camp), village = Healing.MenPerDay(men, 5, false, Place.Village),
            town = Healing.MenPerDay(men, 15, false, Place.Town);
        Check(march < camp && camp < village && village < town, $"a camp, a village and a town are each better than the last ({march:0} < {camp:0} < {village:0} < {town:0} men a day)");
        Check(Near(Healing.MenPerDay(men, 15, false, Place.Town), Healing.MenPerDay(men, 15)), "a town isn't counted twice");
        Check(Near(Healing.MenPerDay(men, 1, true, Place.Camp), Healing.MenPerDay(men, 1, true)), "resting does nothing for prisoners");
        Check(Healing.MenPerDay(men, -25, false, Place.Camp) == -25, "a starving party gains nothing from a camp");
        Check(With(new Choices { HealByNumber = false }, () => Healing.MenPerDay(men, 5, false, Place.Camp)) == 5, "with the main choice off, the game's number stands");
        Check(With(new Choices { RestHelps = false }, () => Healing.MenPerDay(men, 5, false, Place.Camp)) == march, "without the rest rule a camp is like the march");
        var many = new WoundedMen(600, 300);
        float free = Healing.MenPerDay(many, 60), limited = With(new Choices { SurgeonHasLimits = true }, () => Healing.MenPerDay(many, 60));
        Check(limited < free / 2, $"with a limit, one surgeon spreads thin over 600 men ({free:0} -> {limited:0} a day)");
        Check(With(new Choices { SurgeonHasLimits = true }, () => Healing.MenPerDay(new WoundedMen(30, 15), 60)) == Healing.MenPerDay(new WoundedMen(30, 15), 60), "but 30 men get all of it");
        Check(Near(With(new Choices { CareHasLimit = true }, () => Healing.CareFor(10, 60)), 4), "the limit on care holds");
        Check(Near(Healing.ShareFitPerDay(1, false), 1 / 3f) && Near(Healing.ShareFitPerDay(1, true), 1 / 12f) && Healing.ShareFitPerDay(99, true) == 1 && Healing.ShareFitPerDay(-1, true) == 0,
            "the share fit a day lies between nobody and everybody");
        Check(Healing.HeroCare(20, Place.Town, true) < Healing.HeroCare(11), "a captive hero is looked after worse than a free one, though the game heals him faster");

        Console.WriteLine("7. Taking men off the list");
        men = new WoundedMen(10, 4);
        Check(men.TakeSerious(6) == 4 && men.Total == 6 && men.Serious == 0, "never more badly wounded men than there are");
        Check(men.TakeLight(2) == 2 && men.Total == 4, "nor lightly wounded ones");
        men = new WoundedMen(20, 10);
        float serious = men.Recover(5);
        Check(men.Total == 15 && serious > 0 && serious < 2.5f && Near(men.Serious, 10 - serious), "the healed are mostly lightly wounded");
        Check(WoundedMen.IsSerious(Wounds.Internal | Wounds.Unconscious) && !WoundedMen.IsSerious(Wounds.KnockedDown | Wounds.Unconscious), "a man who was only knocked out counts as lightly wounded by Damage's report too");
    }
}
