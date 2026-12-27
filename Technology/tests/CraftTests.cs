using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulTechnology.Rules;

static partial class Program
{
    static readonly CraftField[] AllCrafts = (CraftField[])Enum.GetValues(typeof(CraftField));

    static void Crafts()
    {
        Console.WriteLine("8. Five crafts");
        Check(AllCrafts.Length == SettlementState.Fields, "every craft has its number");
        foreach (Blow blow in Enum.GetValues(typeof(Blow)))
            Check(Near(AllCrafts.Average(f => Tuning.Share(blow, f)), 1f), blow + ": the crafts share the loss, no more and no less");
        SettlementState smiths = SettlementState.AtStart("town_S", SettlementKind.Town, 3400f, CraftField.Smithing);
        Check(smiths.CraftOf(CraftField.Smithing) > smiths.CraftOf(CraftField.Bows), "a town of smiths is better at smithing");
        SettlementState village = SettlementState.AtStart("v", SettlementKind.Village, 800f);
        village.Suffer(Blow.Raided);
        Check(village.CraftOf(CraftField.Horses) < village.CraftOf(CraftField.Armour), "raiders take the horses first");
        SettlementState oneSided = SettlementState.AtStart("t", SettlementKind.Town, 3400f);
        oneSided.Forget(CraftField.Armour, 3f);
        Check(oneSided.TroopTier == 2 && !oneSided.NobleTroops && oneSided.MakeTier(CraftField.Smithing) == 5, "a town without armourers equips no knights, however good its smiths");
        Tuning.Choice.SplitCrafts = false;
        SettlementState single = SettlementState.AtStart("t", SettlementKind.Town, 3400f, CraftField.Bows);
        single.Suffer(Blow.TakenDevastated);
        Check(AllCrafts.All(f => single.CraftOf(f) == single.CraftOf(0)), "option: with one craft, all stay equal");
        Tuning.Choice = new Options();

        Console.WriteLine("9. Hunger, ruins and lost trade");
        SettlementState fed = Town(), hungry = Town(), lonely = Town(), ruins = Town();
        ruins.Devastate(0.9f);
        for (int day = 0; day < 60; day++)
        {
            fed.Live(new DayOfLife(true), Branch.Contest);
            hungry.Live(new DayOfLife(true, true), Branch.Contest);
            lonely.Live(new DayOfLife(true, false, 0.1f), Branch.Contest);
            ruins.Live(new DayOfLife(false), Branch.Contest);
        }
        Check(Near(fed.Craft, Town().Craft), "a fed town that trades loses nothing");
        Check(hungry.Craft < fed.Craft - 0.2f && hungry.Devastation > 0f, "sixty days of hunger cost craft, and leave scars");
        Check(lonely.Craft < fed.Craft - 0.05f && lonely.Craft > hungry.Craft, "being cut off costs less than hunger");
        Check(ruins.Craft < fed.Craft - 0.1f, "people leave a town that stays in ruins");

        SettlementState hermits = Town();
        for (int day = 0; day < 5000; day++) hermits.Live(new DayOfLife(false, true, 0f), Branch.DarkAge);
        Check(Near(hermits.Craft, Tuning.SlowLossFloor), "but hunger alone never empties a place of all craft");

        Console.WriteLine("10. Peace");
        SettlementState restless = Town(), calm = Town();
        restless.Suffer(Blow.TakenMercy); calm.Suffer(Blow.TakenMercy);
        float low = calm.Craft;
        for (int day = 0; day < 84; day++) { restless.Live(new DayOfLife(day % 10 != 9), Branch.Contest); calm.Live(new DayOfLife(true), Branch.Contest); }
        Check(restless.Craft == low && calm.Craft > low, "nobody takes on apprentices when the war passes by every ten days");
        foreach (float forGood in new[] { 0f, 0.5f, 1f })
        {
            Tuning.Choice.LostForGood = forGood;
            SettlementState s = Town();
            s.Suffer(Blow.TakenDevastated);
            for (int day = 0; day < 1000; day++) s.Live(new DayOfLife(true), Branch.Contest);
            Check(Math.Abs(s.Craft - (Town().Craft - 1.2f * forGood)) < 0.05f, "option: with " + forGood.ToString("0%") + " lost for good, about the rest returns");
        }
        Tuning.Choice = new Options();

        Console.WriteLine("11. Knowledge that travels");
        SettlementState great = Town(5600f), fallen = Town(), poor = Town(1500f);
        for (int i = 0; i < 4; i++) fallen.Suffer(Blow.TakenDevastated);
        float was = fallen.Ceiling, poorWas = poor.Ceiling;
        for (int day = 0; day < 840; day++) { Knowledge.Trade(great, fallen, 1f); Knowledge.Trade(great, poor, 1f); }
        Check(fallen.Ceiling > was + 0.3f && fallen.Ceiling < was + 0.7f, "ten years on a busy road bring back about half a tier");
        Check(poor.Ceiling == poorWas, "but trade teaches nobody more than they once knew");
        Check(Near(great.Craft, Town(5600f).Craft), "and the teacher loses nothing");
        for (int day = 0; day < 100000; day++) Knowledge.Trade(great, fallen, 1f);
        Check(fallen.Ceiling <= Math.Min(fallen.Origin, great.Craft - Tuning.TradeTeachesBelow) + 0.001f, "nor does it ever close the gap to the teacher");
        Tuning.Choice.TradeTeaches = false;
        SettlementState shut = Town(); shut.Suffer(Blow.TakenDevastated); was = shut.Ceiling;
        Knowledge.Trade(great, shut, 1f);
        Check(shut.Ceiling == was, "option: without teaching trade nothing travels");
        Tuning.Choice = new Options();

        SettlementState pupil = Town(1500f);
        Check(Knowledge.AskMaster(great, pupil, CraftField.Smithing, 1e6f, out int price) == Knowledge.MasterRefusal.None && price == 25312, "a master who teaches tier 4.5 asks 25,312");
        Check(!Knowledge.HireMaster(great, pupil, CraftField.Smithing, price - 1, out _) && Near(pupil.Craft, 4f), "he doesn't come for less");
        Check(Knowledge.HireMaster(great, pupil, CraftField.Smithing, price, out _) && Near(pupil.CeilingOf(CraftField.Smithing), 4.5f) && Near(pupil.CraftOf(CraftField.Smithing), 4.2f), "he teaches part at once, and the rest takes time");
        Check(Near(pupil.CeilingOf(CraftField.Armour), 4f), "and only his own craft");
        Check(Knowledge.AskMaster(pupil, great, CraftField.Smithing, 1e6f, out _) == Knowledge.MasterRefusal.NothingToLearn
            && Knowledge.AskMaster(pupil, Town(), CraftField.Bows, 1e6f, out _) == Knowledge.MasterRefusal.KnowsTooLittle, "nobody learns from those who know less");
        pupil.Devastate(0.5f);
        Check(Knowledge.AskMaster(great, pupil, CraftField.Bows, 1e6f, out _) == Knowledge.MasterRefusal.TooRuined, "and no master moves into ruins");

        Console.WriteLine("12. Saves of both versions");
        int bad = StateSave.Read(new List<string> { "technology;1", "w;Contest;1", "s;town_O;Town;4.5;5;0.25" }, out WorldStory story, out Dictionary<string, SettlementState> old);
        Check(bad == 0 && story.Branch == Branch.Contest && AllCrafts.All(f => old["town_O"].CraftOf(f) == 4.5f && old["town_O"].CeilingOf(f) == 5f), "a save of version 1 gives every craft the old number");
        hungry.Forget(CraftField.Bows, 1f);
        List<string> lines = StateSave.Write(story, new[] { hungry });
        StateSave.Read(lines, out _, out Dictionary<string, SettlementState> back);
        SettlementState h = back[hungry.Id];
        Check(lines[0] == "technology;2" && AllCrafts.All(f => h.CraftOf(f) == hungry.CraftOf(f) && h.CeilingOf(f) == hungry.CeilingOf(f) && h.OriginOf(f) == hungry.OriginOf(f)) && h.PeaceDays == hungry.PeaceDays, "version 2 brings every craft back to the last digit");
        Check(StateSave.Read(new List<string> { lines[2].Replace(hungry.OriginOf(0).ToString("R"), "x") }, out _, out back) == 0 && Math.Abs(back[hungry.Id].Craft - hungry.Craft) < 0.001f, "when only the new fields are damaged the old ones still count");
    }
}
