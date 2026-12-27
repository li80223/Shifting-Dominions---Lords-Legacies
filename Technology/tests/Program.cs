using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OverhaulTechnology.Rules;

static partial class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static SettlementState Town(float prosperity = 3400f) => SettlementState.AtStart("town_A1", SettlementKind.Town, prosperity);
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;

    static readonly (string Name, Action Run)[] Groups =
    {
        ("basics", Basics), ("crafts", Crafts), ("supply", Supplies), ("economy", Economy), ("workshops", Shops), ("story", Stories), ("world", TenYears),
    };

    /// <summary>Runs every group, or only those named: dotnet run --project Technology\tests -- crafts</summary>
    static int Main(string[] only)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (only.Any(o => Groups.All(g => g.Name != o)))
        {
            Console.WriteLine("Groups: " + string.Join(", ", Groups.Select(g => g.Name)));
            return 2;
        }
        foreach ((string name, Action run) in Groups)
            if (only.Length == 0 || only.Contains(name)) { Tuning.Choice = new Options(); run(); }
        Console.WriteLine(_passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    static void Basics()
    {
        Console.WriteLine("1. The golden age");
        Check(Town(1700f).GearTier == 4, "the poorest town starts at gear tier 4");
        Check(Town().GearTier == 5, "the middle town starts at gear tier 5");
        Check(Town(5600f).GearTier == 6 && Town(9999f).GearTier == 6, "the richest towns start at gear tier 6, and no higher");
        Check(SettlementState.AtStart("c", SettlementKind.Castle, 420f).NobleTroops, "every castle can raise noble troops at the start");
        Check(SettlementState.AtStart("v", SettlementKind.Village, 300f).GearTier == 1, "a village makes only the simplest gear");

        Console.WriteLine("2. War");
        SettlementState mercy = Town(), pillaged = Town(), ruined = Town();
        mercy.Suffer(Blow.TakenMercy); pillaged.Suffer(Blow.TakenPillaged); ruined.Suffer(Blow.TakenDevastated);
        Check(mercy.GearTier > pillaged.GearTier && pillaged.GearTier > ruined.GearTier, "mercy costs less than pillage, and pillage less than devastation");
        Check(ruined.GearTier == 1 && ruined.RepairTier == 2, "a devastated town makes tier 1 and mends tier 2 at first");
        Check(!ruined.NobleTroops && ruined.TroopTier == 1, "and can raise only the simplest troops");
        SettlementState held = Town();
        float before = held.Craft;
        held.Suffer(Blow.Besieged); held.Suffer(Blow.VillageRaided);
        Check(held.Craft == before && held.Devastation > 0f, "a siege that fails and raids on its villages scar a town, but its craft lives on");
        SettlementState hell = Town();
        for (int i = 0; i < 50; i++) hell.Suffer(Blow.TakenDevastated);
        Check(hell.Craft == 0f && hell.Ceiling >= 0f && hell.Devastation <= 1f && hell.GearTier == 0 && hell.RepairTier == 0, "fifty sacks leave nothing, and no number leaves its range");

        Console.WriteLine("3. Recovery");
        SettlementState healing = Town();
        float start = healing.Craft;
        healing.Suffer(Blow.TakenDevastated);
        float afterSack = healing.Craft;
        for (int day = 0; day < 84; day++) healing.Recover(true, Branch.Contest);
        Check(healing.Devastation < 0.02f, "a year of peace clears nearly all the ruins");
        for (int day = 0; day < 840; day++) healing.Recover(true, Branch.Contest);
        Check(Near(healing.Craft, start - 0.6f) && healing.Craft > afterSack, "ten more years bring back half the lost craft, and never the rest");
        SettlementState front = Town();
        front.Suffer(Blow.TakenDevastated);
        float frontCraft = front.Craft;
        for (int day = 0; day < 84; day++) front.Recover(false, Branch.Contest);
        Check(front.Devastation > 0.4f && front.Craft == frontCraft, "near the war a town rebuilds slowly and learns nothing");
        healing.Rediscover(0.6f);
        for (int day = 0; day < 200; day++) healing.Recover(true, Branch.Unification);
        Check(Near(healing.Craft, start), "only the story can bring back what was lost for good");

        SettlementState castle = SettlementState.AtStart("c", SettlementKind.Castle, 420f), razed = SettlementState.AtStart("c", SettlementKind.Castle, 420f);
        castle.Suffer(Blow.TakenPillaged); razed.Suffer(Blow.TakenDevastated);
        bool atFirst = castle.NobleTroops;
        for (int day = 0; day < 840; day++) { castle.Recover(true, Branch.Contest); razed.Recover(true, Branch.Contest); }
        Check(!atFirst && castle.NobleTroops && !razed.NobleTroops, "a poor castle gets its noble troops back after a pillage, but not after being devastated");

        Console.WriteLine("4. The world as a whole");
        // Not measured in the game: each town falls about once in 2.5 years, half of the times pillaged, and loses a village a year.
        var random = new Random(11);
        List<SettlementState> world = Enumerable.Range(0, 57).Select(i => Town(1700f + 3900f * i / 56f)).ToList();
        float atStart = world.Average(s => s.Craft);
        var years = new List<float>();
        for (int year = 0; year < 10; year++)
        {
            foreach (SettlementState s in world)
                for (int day = 0; day < 84; day++)
                {
                    if (random.NextDouble() < 1 / (2.5 * 84)) s.Suffer(random.Next(4) switch { 0 => Blow.TakenDevastated, 1 => Blow.TakenMercy, _ => Blow.TakenPillaged });
                    if (random.NextDouble() < 1 / 84.0) s.Suffer(Blow.VillageRaided);
                    s.Recover(random.NextDouble() < 0.7, Branch.Contest);
                }
            years.Add(world.Average(s => s.Craft));
        }
        Console.WriteLine("      average craft of towns: start " + atStart.ToString("0.0", CultureInfo.InvariantCulture) + ", then per year "
            + string.Join("  ", years.Select(y => y.ToString("0.0", CultureInfo.InvariantCulture))));
        Check(years[4] < atStart - 0.3f && years[9] < years[4], "the world gets steadily poorer");
        Check(years[9] > 2f, "but isn't back in the stone age after ten years");

        Console.WriteLine("5. The story");
        var story = new WorldStory();
        var balance = new WorldMeasure(0.25f, 0.1f, 0.1f);
        Check(!story.Review(0.9f, balance) && story.Branch == Branch.GoldenAge, "the golden age lasts until the first review");
        Check(story.Review(1f, balance) && story.Branch == Branch.Contest, "with a balance of power the contest goes on");
        Check(!story.Review(2f, new WorldMeasure(0.9f, 0f, 0f)) && story.Branch == Branch.Contest, "between reviews the branch stays, whatever happens");
        Check(story.Review(3f, new WorldMeasure(0.5f, 0.1f, 0.1f)) && story.Branch == Branch.Unification, "one great realm means unification");
        Check(WorldStory.Choose(new WorldMeasure(0.1f, 0.1f, 0.1f)) == Branch.Breakup, "no great realm at all means breakup");
        Check(WorldStory.Choose(new WorldMeasure(0.5f, 0.4f, 0.1f)) == Branch.DarkAge && WorldStory.Choose(new WorldMeasure(0.5f, 0.1f, 0.5f)) == Branch.DarkAge, "a ruined world is a dark age whoever rules it");
        var late = new WorldStory();
        Check(late.Review(4f, balance) && late.Reviews == 2 && !late.Review(4.1f, balance), "added to a running campaign, missed reviews count as one");
        Check(story.Review(6f, balance) && !story.Review(60f, balance), "after the last review the story is settled");

        Check(Tuning.ExpectedPowers(Branch.Unification) < Tuning.ExpectedPowers(Branch.Contest) && Tuning.ExpectedPowers(Branch.Contest) < Tuning.ExpectedPowers(Branch.Breakup), "unification calls for fewer powers than a contest, and breakup for more");

        Console.WriteLine("6. Workshops");
        var fine = new WorkLine("iron", 0.1f, "melee_weapons_5", 0.1f, 5);
        var crude = new WorkLine("iron", 1f, "melee_weapons", 2f, 1);
        var beer = new WorkLine("grain", 3.5f, "beer", 7f, 0);
        SettlementState whole = Town();
        Check(Workshops.CanMake(whole, fine) && !Workshops.CanMake(ruined, fine) && Workshops.CanMake(ruined, crude), "a ruined town loses its fine work and keeps the crude");
        Check(Workshops.CanMake(hell, beer), "ordinary goods are never forbidden");
        Check(Near(Workshops.PriceDemand(100f, "iron", 50f, whole, new[] { fine, crude, beer }), 155f), "the workshops' need for iron counts in its price");
        Check(Workshops.PriceDemand(100f, "iron", 50f, ruined, new[] { fine, crude }) < 125f, "a ruined town's workshops need less");

        Console.WriteLine("7. Saving");
        CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // decimal comma
        List<string> saved = StateSave.Write(story, new[] { ruined, new SettlementState("castle_B2", SettlementKind.Castle, 2.5f, 3.25f, 0.125f) });
        int bad = StateSave.Read(saved, out WorldStory story2, out Dictionary<string, SettlementState> back);
        Check(bad == 0 && back.Count == 2 && story2.Branch == story.Branch && story2.Reviews == story.Reviews, "everything comes back, also with a decimal comma");
        Check(back["town_A1"].Craft == ruined.Craft && back["town_A1"].Ceiling == ruined.Ceiling && back["town_A1"].Devastation == ruined.Devastation, "to the last digit");
        saved.Add("s;town_X;Town;what;1;0"); saved.Add("s;town_Y;99;1;1;0"); saved.Add("rubbish"); saved.Add(null); saved.Add("s;town_Z;Town;1;2;0;a later field");
        bad = StateSave.Read(saved, out _, out back);
        Check(bad == 4 && back.Count == 3 && back.ContainsKey("town_Z"), "damaged lines are skipped, and fields from a later version don't matter");
        Check(StateSave.Read(null, out story2, out back) == 0 && back.Count == 0 && story2.Branch == Branch.GoldenAge, "a save from before the module starts afresh");
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }
}
