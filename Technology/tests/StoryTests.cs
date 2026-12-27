using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulTechnology.Rules;

static partial class Program
{
    static List<StoryPlace> Places(params int[] perRealm)
    {
        var all = new List<StoryPlace>();
        for (int r = 0; r < perRealm.Length; r++)
            for (int i = 0; i < perRealm[r]; i++)
                all.Add(new StoryPlace { State = SettlementState.AtStart("t" + r + "_" + i, SettlementKind.Town, 2000f + 100f * all.Count), Realm = "r" + r, Prosperity = 2000f + 100f * all.Count });
        return all;
    }

    static void Stories()
    {
        Console.WriteLine("23. Reading the map");
        Check(WorldStory.Choose(StoryTeller.Measure(Places(5, 1, 1, 1, 1, 1))) == Branch.Unification && WorldStory.Choose(StoryTeller.Measure(Places(3, 3, 3, 3))) == Branch.Contest
            && WorldStory.Choose(StoryTeller.Measure(Places(1, 1, 1, 1, 1, 1, 1, 1))) == Branch.Breakup, "one big realm, four equal ones and eight small ones lead down three roads");
        List<StoryPlace> burnt = Places(3, 3, 3, 3);
        foreach (StoryPlace p in burnt) p.State.Suffer(Blow.TakenDevastated);
        Check(WorldStory.Choose(StoryTeller.Measure(burnt)) == Branch.DarkAge, "a burnt land leads to the dark age");
        var almost = new WorldMeasure(0.38f, 0f, 0f);
        Check(WorldStory.Choose(almost, Branch.Unification) == Branch.Unification && WorldStory.Choose(almost, Branch.Contest) == Branch.Contest, "a road is only left when the map has clearly moved");
        Check(WorldStory.Choose(new WorldMeasure(0.38f, 0.5f, 0f), Branch.Unification) == Branch.DarkAge, "but ruin overrules it");
        Check(StoryTeller.Measure(new List<StoryPlace>()).LargestShare == 0f, "an empty map is no error");

        Console.WriteLine("24. The book");
        Check(StoryBook.All.Select(e => e.Id).Distinct().Count() == StoryBook.All.Length, "every event has its own id");
        Check(new[] { Branch.Contest, Branch.DarkAge, Branch.Unification, Branch.Breakup }.All(b => StoryBook.All.Count(e => e.Branch == b) >= 4), "each road has at least four events");
        Check(StoryBook.All.All(e => e.Choices.Count > 0 && e.Choices[0].Gold == 0 && e.Title.Length > 0 && e.Text.Length > 0), "each can be answered without gold, and has words");
        Check(StoryBook.All.SelectMany(e => e.Choices).SelectMany(c => c.Effects).Where(e => e.Days > 0).All(e => new Pressures().Change("x",
            e.Kind == EffectKind.LoyaltyPerDay ? Pressures.Loyalty : e.Kind == EffectKind.OutputShare ? Pressures.Output : Pressures.Prosperity, e.Amount, e.Days, "r")), "no event asks for more than is allowed");

        Console.WriteLine("25. Telling it");
        List<string> Tell(StoryTeller teller, int from, int to, List<Told> told)
        {
            List<StoryPlace> places = Places(4, 3, 3);
            var heard = new List<string>();
            for (int day = from; day < to; day++)
            {
                Told t = teller.Day(day, Branch.Contest, StoryTeller.Measure(places), places);
                if (t == null) continue;
                heard.Add(day + " " + t.Event.Id + " " + t.Place); told.Add(t);
            }
            return heard;
        }
        var all = new List<Told>();
        var first = new StoryTeller(); first.BranchChosen(84);
        List<string> once = Tell(first, 84, 600, all);
        var second = new StoryTeller(); second.BranchChosen(84);
        Check(once.Count == 5 && once.SequenceEqual(Tell(second, 84, 600, new List<Told>())), "the same world gets the same story, each event once");
        Check(all.Count(t => t.Request.HasValue) == 1 && all.Last().Request.Value.Kind == RequestKind.Claimant, "a claimant is only asked for: the campaign manager makes the realm");
        var half = new StoryTeller(); half.BranchChosen(84);
        List<string> part = Tell(half, 84, 250, new List<Told>());
        var pressures = new Pressures();
        pressures.Change("t0_1", Pressures.Loyalty, -1f, 40, "a; reason");
        half.Protect("t0_2", 900);
        List<string> save = StateSave.Write(new WorldStory(Branch.Contest, 1), new SettlementState[0], half, pressures);
        int bad = StateSave.Read(save, out _, out _, out StoryTeller loaded, out Pressures kept);
        part.AddRange(Tell(loaded, 250, 600, new List<Told>()));
        Check(bad == 0 && part.SequenceEqual(once), "a story saved in the middle goes on as if nothing had happened");
        Check(loaded.Protects("t0_2") && !loaded.Protects("t0_3") && !loaded.Protects(null), "and still protects the places it needs");
        Check(kept.All.Count == 1 && kept.All[0].PerDay == -1f && kept.All[0].DaysLeft == 40 && kept.All[0].Reason == "a, reason", "lasting changes are saved too");

        Told poached = all.First(t => t.Event.Id == "contest_poached");
        SettlementState lost = Town(), paid = Town();
        StoryTeller.Apply(poached, 0, lost, pressures); StoryTeller.Apply(poached, 1, paid, pressures);
        Check(lost.CraftOf(CraftField.Armour) < Town().Craft && Near(paid.CraftOf(CraftField.Armour), Town().Craft), "gold can keep what would be lost");

        Console.WriteLine("26. Changes that last a while");
        var book = new Pressures();
        Check(!book.Change("t", "militia", 1f, 10, "r") && !book.Change("t", Pressures.Loyalty, 1f, 10, " ") && !book.Change("t", Pressures.Loyalty, 99f, 10, "r")
            && !book.Change("t", Pressures.Loyalty, float.NaN, 10, "r") && !book.Change("t", Pressures.Loyalty, 1f, 9999, "r"), "refused: other kinds, no reason, too strong, too long");
        Check(book.Change("t", Pressures.Loyalty, -2f, 2, "plague") && book.Change("t", Pressures.Loyalty, -2f, 5, "rising") && book.Of("t", Pressures.Loyalty) == -3f, "together they stay within the limit");
        book.Day(); book.Day();
        Check(book.Of("t", Pressures.Loyalty) == -2f && book.Of("elsewhere", Pressures.Loyalty) == 0f, "and each ends by itself");
    }
}
