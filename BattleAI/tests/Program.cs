using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static int _failed, _passed;
    static readonly List<string> Failures = new List<string>();

    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else { _failed++; Failures.Add(what); }
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static int _next;

    static IEnumerable<Soldier> Men(int count, string party, string troop, string culture, int tier, Action<Soldier> gear = null) =>
        Enumerable.Range(0, count).Select(_ =>
        {
            var s = new Soldier { Agent = _next++, PartyId = party, TroopId = troop, CultureId = culture, Tier = tier };
            gear?.Invoke(s);
            return s;
        }).ToList();

    static T[] Every<T>() where T : struct, Enum => Enum.GetValues<T>();

    /// <summary>Without words: every group. With words, such as "morale volleys": only those groups.</summary>
    static void Main(string[] only)
    {
        var groups = new (string Name, Action Run)[] { ("first", First), ("conduct", ConductTests), ("plan", PlanTests), ("morale", MoraleTests), ("volleys", VolleyTests), ("grapple", GrappleTests), ("care", CareTests), ("pairing", PairingTests), ("timed", TimedTests), ("riders", RiderTests), ("battles", SimTests) };
        if (only.Length == 1 && only[0] == "table") { TimedTable(); return; }
        if (only.Length == 1 && only[0] == "skill") { SkillWhy(); return; }
        if (only.Length == 1 && only[0] == "why") { TimedWhy(); return; }
        foreach (string word in only.Where(w => groups.All(g => g.Name != w))) { Console.WriteLine($"No group {word}. There are: {string.Join(", ", groups.Select(g => g.Name))}"); Environment.ExitCode = 2; return; }
        foreach (var g in groups) if (only.Length == 0 || only.Contains(g.Name)) g.Run();
        foreach (string f in Failures) Console.WriteLine("FAILED  " + f);
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    static void First()
    {
        Console.WriteLine("1. Scale");
        Check(Scale.Of(12, 1) == Control.Men, "a dozen men fight as individuals");
        Check(Scale.Of(150, 6) == Control.Units, "150 men in 6 units fight as units");
        Check(Scale.Of(500, 20) == Control.Wings, "20 units don't fit in 8 formations, so they share");
        Check(Scale.Of(45, 2, Control.Men) == Control.Men && Scale.Of(35, 2, Control.Units) == Control.Units, "near the limit a side keeps what it had");
        Check(Scale.Of(50, 2, Control.Men) == Control.Units && Scale.Of(29, 2, Control.Units) == Control.Men, "well past it, it changes");

        Console.WriteLine("2. Units worked out from the soldiers");
        var army = Men(62, "a", "legionary", "empire", 5, s => s.Shield = true)
            .Concat(Men(9, "a", "archer", "empire", 3, s => s.Shoots = true))
            .Concat(Men(20, "b", "legionary", "empire", 5, s => s.Shield = true))
            .Concat(new[] { new Soldier { Agent = _next++, PartyId = "a", TroopId = "lord", CultureId = "empire", Hero = true } }).ToList();
        List<BattleUnit> units = BattleUnit.WorkOut(army);
        Check(units.Count == 4, "62 legionaries, 9 archers and another party's 20 make four units");
        Check(units.Take(2).All(u => u.Agents.Count == 31), "the 62 are split evenly, without a leftover handful");
        Check(units.SelectMany(u => u.Agents).OrderBy(a => a).SequenceEqual(army.Where(s => !s.Hero).Select(s => s.Agent)), "every man is in exactly one unit, heroes in none");
        Check(units.All(u => u.LastingId == null), "they are marked as existing in this battle only");
        Check(BattleUnit.WorkOut(army).Select(u => u.Agents.Count).SequenceEqual(units.Select(u => u.Agents.Count)), "asked again, the answer is the same");
        Check(BattleUnit.WorkOut(new List<Soldier>()).Count == 0, "no soldiers, no units");
        Check(units[0].Training > units[2].Training && Math.Abs(BattleUnit.TrainingOf(2) - 0.25f) < 1e-6, "training follows the tier, on the Units module's line");
        List<BattleUnit> mixed = BattleUnit.WorkOut(Men(12, "c", "x", "vlandia", 2, s => s.Shield = true).Concat(Men(8, "c", "x", "vlandia", 2, s => s.Polearm = true)));
        Check(mixed.Count == 1 && mixed[0].Kind == UnitKind.Line, "with mixed gear the most common kind counts");
        Check(new Soldier { Mounted = true, Armour = 0.7f }.Kind == UnitKind.HeavyCavalry && new Soldier { Mounted = true, Armour = 0.2f }.Kind == UnitKind.LightCavalry
            && new Soldier { Mounted = true, Shoots = true, Armour = 0.7f }.Kind == UnitKind.HorseArchers, "riders: heavy, light and archers");

        Console.WriteLine("3. Behaviour: the user's two examples");
        Doctrine steppe = Doctrine.For(UnitKind.HorseArchers, "khuzait"), lancers = Doctrine.For(UnitKind.LightCavalry, "khuzait");
        Doctrine cataphracts = Doctrine.For(UnitKind.HeavyCavalry, "empire");
        var steady = new Weakness { Loose = 0.2f };
        var exposed = new Weakness { TurnedAway = 1, Busy = 1, Loose = 0.5f, Outnumbered = 0.5f };
        Check(steppe.Habit == Habit.Evade && lancers.Habit == Habit.Evade, "steppe horsemen evade, with or without a bow");
        Check(!steady.Tempts(steppe) && !steady.Tempts(lancers), "they leave a steady enemy alone");
        Check(exposed.Tempts(steppe) && exposed.Tempts(lancers), "and strike one who is busy and turned away");
        Check(cataphracts.Jobs[0] == Job.Vanguard && cataphracts.Jobs[1] == Job.Hammer, "cataphracts are a vanguard or a hammer");
        Check(new Weakness { TurnedAway = 1 }.Tempts(cataphracts) && !new Weakness { TurnedAway = 1 }.Tempts(steppe), "cataphracts need far less of an opening");
        Check(Math.Abs(new Weakness { TurnedAway = 1, Busy = 1, Loose = 1, Shaken = 1, Outnumbered = 1 }.Sum - 1) < 1e-5, "all weaknesses together make 1");
        Check(Every<UnitKind>().All(k => new[] { "empire", "khuzait", "looters", "unknown", null }.All(c => Doctrine.For(k, c).Jobs.Count > 0)), "every kind of unit of any culture has a job");

        Console.WriteLine("4. Keeping to the plan");
        float raw = Obedience.Discipline(BattleUnit.TrainingOf(1), "vlandia", false), best = Obedience.Discipline(BattleUnit.TrainingOf(6), "vlandia", true);
        Check(Every<Temptation>().All(t => !Obedience.KeepsToPlan(raw, t)), "raw recruits fall for everything");
        Check(Every<Temptation>().All(t => Obedience.KeepsToPlan(best, t)), "the best trained, with their captain, for nothing");
        Check(Every<Temptation>().All(t => Enumerable.Range(0, 20).All(i =>
            !Obedience.KeepsToPlan(Obedience.Discipline(i / 20f, "empire", false), t) || Obedience.KeepsToPlan(Obedience.Discipline((i + 1) / 20f, "empire", false), t))),
            "more training never makes a unit less steady");
        Check(Obedience.Discipline(0.5f, "empire", true) > Obedience.Discipline(0.5f, "empire", false), "a captain steadies his men");
        Check(Obedience.Discipline(0.5f, "empire", false) > Obedience.Discipline(0.5f, "battania", false), "drilled cultures are steadier");

        Console.WriteLine("5. Careful soldiers: risk and opening");
        const float dagger = 0.54f, sword = 1.01f, longsword = 1.09f, spear = 1.79f;
        Facing At(float own, float his, float gap) => new Facing { OwnLength = own, HisLength = his, Gap = gap, Skill = 0.4f, HisSkill = 0.4f, Fitness = 1 };
        Facing With(Facing f, Func<Facing, Facing> change) => change(f);
        Facing man = At(sword, spear, 2.8f);
        float risk = Distance.Caution(man);
        Check(Distance.Choose(man, 0) == Step.Wait && Distance.StandsAt(man) > Distance.Reach(spear), "a swordsman waits out of reach of a ready spear");
        Check(Distance.Choose(man, 1) == Step.CloseIn, "and goes in when the spearman can't answer");
        Check(Distance.Caution(At(dagger, spear, 2.8f)) > risk && risk > Distance.Caution(At(sword, sword, 2.8f)), "the more he is outreached, the more careful he is");
        Check(Distance.Caution(With(man, f => { f.Shield = true; return f; })) < risk && Distance.Caution(With(man, f => { f.Armour = 0.8f; return f; })) < risk
            && Distance.Caution(With(man, f => { f.Friends = 2; return f; })) < risk && Distance.Caution(With(man, f => { f.Skill = 0.9f; return f; })) < risk,
            "shield, armour, friends and skill make him bolder");
        Check(Distance.Caution(With(man, f => { f.Fitness = 0.5f; return f; })) > risk && Distance.Caution(With(man, f => { f.Winded = 1; return f; })) > risk
            && Distance.Caution(With(man, f => { f.OtherFoes = 2; return f; })) > risk, "wounds, lack of breath and more enemies make him careful");
        Check(Distance.Choose(With(At(sword, dagger, 2.8f), f => { f.Shield = true; f.Armour = 1; f.Friends = 3; f.Skill = 1; return f; }), 0) == Step.Wait, "but nobody walks straight in without looking");
        var missed = new Exposure { OpenSeconds = 0.4f };
        Check(Distance.Opening(man, missed) > 0.8f && Distance.Opening(At(dagger, spear, 2.8f), missed) < Distance.Opening(man, missed), "a stab that misses is a chance, and a smaller one the farther he must go");
        Check(Distance.Opening(man, new Exposure()) == 0, "a ready enemy gives none");
        Check(Math.Abs(Distance.Believed(0.5f, 1, 1) - 0.5f) < 1e-6 && Distance.Believed(0.5f, 0, 1) > 0.75f, "raw men misjudge an opening, masters don't");

        Console.WriteLine("6. Careful soldiers: once inside");
        Check(Distance.Choose(At(dagger, spear, 1.1f), 0) == Step.StayInside && Distance.Choose(At(spear, dagger, 1.1f), 0) == Step.MakeRoom, "the dagger stays on the spearman, who wants room");
        Check(Distance.Choose(At(sword, spear, 1.1f), 0) == Step.StayInside, "a sword is short enough too");
        Check(Distance.Reach(dagger) >= 1.1f, "and from there the dagger still reaches");
        Check(Distance.Choose(At(sword, longsword, 0.8f), 0) == Step.Wait, "nearly equal weapons give nobody the inside");
        Check(Distance.StandsAt(At(spear, sword, 2)) < Distance.Reach(spear) + 0.01f && Distance.StandsAt(At(spear, sword, 2)) >= Distance.Reach(sword), "the spearman stands where only he can reach");

        Console.WriteLine("7. Nobody stares forever");
        var weapons = new[] { dagger, sword, longsword, spear };
        bool Starts(float own, float his, bool attacker, float after) =>
            Distance.Choose(With(At(own, his, 3), f => { f.Fitness = 0.5f; f.Winded = 1; f.OtherFoes = 3; f.Attacker = attacker; f.Waited = after; return f; }), 0) == Step.CloseIn;
        Check(weapons.All(o => weapons.All(h => Starts(o, h, false, Tuning.PatienceSeconds))), "even the most careful man goes in at last, whatever the weapons");
        Check(weapons.All(o => weapons.All(h => Starts(o, h, true, Tuning.PatienceAttacker) && !Starts(o, h, false, Tuning.PatienceAttacker))), "the side that wants the fight starts first");
        Check(Distance.Caution(With(man, f => { f.Charging = true; return f; })) == Distance.Caution(man), "an order to charge leaves the caution as it is");

        Console.WriteLine("8. Lines");
        Check(Line.Choose(At(sword, spear, 2.8f), 0, 0.7f) == LineStep.Hold, "a line of swords doesn't walk onto ready spears");
        Check(Line.Choose(At(sword, spear, 2.8f), 0.9f, 0.7f) == LineStep.Press && Line.Choose(At(sword, spear, 1.1f), 0, 0.7f) == LineStep.Press, "it goes in together, and keeps pressing once inside");
        Check(Line.Choose(At(spear, sword, 1.1f), 0, 0.7f) == LineStep.GiveGround && Line.Choose(At(spear, sword, 1.1f), 0, 0.3f) == LineStep.Hold, "drilled spearmen step back together, raw ones can't");

        Console.WriteLine("9. Committing to an attack");
        Facing Against(float own, float skill, float his) => With(At(own, sword, 1.6f), f => { f.Skill = skill; f.HisSkill = his; return f; });
        var both = new AttackTimes { WindUpSwing = 0.3f, WindUpStab = 0.3f, Stab = 0.7f, Swing = 0.7f };
        var onlyStab = new AttackTimes { WindUpSwing = 0.3f, WindUpStab = 0.3f, Stab = 0.7f };
        var ready = new Exposure();
        Check(Committing.Choose(Against(sword, 1, 0), ready, false, both) == Attack.Stab, "a master stabs at a raw man, who won't step aside");
        Check(Committing.Choose(Against(sword, 1, 1), ready, false, both) != Attack.Stab, "but not at another master who stands free");
        Check(Committing.Choose(Against(sword, 0, 1), ready, false, both) == Attack.Stab, "a raw man does, and overcommits");
        Check(Committing.Choose(Against(sword, 1, 1), ready, true, both) == Attack.Stab, "between his neighbours nobody steps aside, so lines stab");
        Check(Committing.Choose(Against(sword, 1, 1), new Exposure { OpenSeconds = 0.4f }, false, both) == Attack.Stab, "a man who is locked himself can be stabbed");
        Check(Committing.Choose(Against(sword, 1, 1), ready, false, onlyStab) == Attack.None, "with a weapon that only stabs, a master waits");
        Check(Committing.Choose(At(sword, sword, 2.5f), ready, false, both) == Attack.None && Committing.Choose(At(spear, sword, 1.1f), ready, false, onlyStab) == Attack.None, "nobody strikes at what he can't reach, or stabs at a man inside his spear");
        Check(Committing.Price(With(Against(sword, 1, 1), f => { f.OtherFoes = 2; return f; }), 0.7f) > Committing.Price(Against(sword, 1, 1), 0.7f)
            && Committing.Price(With(Against(sword, 1, 1), f => { f.Friends = 2; return f; }), 0.7f) < Committing.Price(Against(sword, 1, 1), 0.7f), "a miss costs more among enemies, less among friends");
        var skills = new[] { 0f, 0.5f, 1f };
        Check(skills.All(a => skills.All(b => new[] { both, onlyStab }.All(t => Committing.Choose(With(Against(sword, a, b), f => { f.OtherFoes = 3; f.Waited = Tuning.PatienceSeconds; return f; }), ready, false, t) != Attack.None))), "in the end everyone attacks, whatever the skill and weapon");

        Console.WriteLine("10. Punishing one who overcommitted");
        Check(Punishing.Choose(Against(sword, 1, 0.5f), 0.7f, 0.4f) == Punishment.Strike && Punishing.Choose(Against(sword, 0, 0.5f), 0.7f, 0.4f) == Punishment.Leave, "a master uses the moment, a raw man is too late");
        Facing outside = With(At(dagger, spear, 2.3f), f => { f.Skill = 1; return f; });
        Check(Punishing.Choose(outside, 0.6f, 0.4f) == Punishment.GoIn, "too far for a blow, the dagger still gets inside the spear");
        Check(Punishing.Choose(With(outside, f => { f.OtherFoes = 1; return f; }), 1.5f, 0.4f) == Punishment.Leave, "he doesn't chase it with a second enemy near");
        Check(Punishing.Choose(Against(sword, 1, 0.5f), 0, 0.4f) == Punishment.Leave, "without a mistake there is nothing to punish");

        Console.WriteLine("11. Taking hold");
        Grip Hold(float own, float his, Func<Grip, Grip> change = null)
        {
            var g = new Grip { Gap = 0.9f, GrabM = 1.2f, OwnLength = own, HisLength = his, ThrowOdds = 0.3f, HisArmour = 0.2f, HisSkill = 0.4f, Fitness = 1 };
            return change == null ? g : change(g);
        }
        bool Takes(Grip g) => Grappling.Starts(g, Grappling.Worth(g));
        Check(!Takes(Hold(sword, sword)) && !Takes(Hold(dagger, spear)), "nobody grabs a ready, fresh enemy without a reason");
        Check(Takes(Hold(dagger, spear, g => { g.HeIsLocked = true; return g; })), "a dagger does when the enemy is locked in his stab");
        Check(Takes(Hold(dagger, sword, g => { g.HisArmour = 0.9f; return g; })), "or wears armour that blades don't cut");
        Check(Takes(Hold(sword, sword, g => { g.ThrowOdds = 0.8f; return g; })), "a strong man does when the enemy is winded, whatever he carries");
        Check(Takes(Hold(dagger, sword, g => { g.Friends = 2; return g; })), "so does a man whose friends can use it");
        Grip dream = Hold(dagger, spear, g => { g.HeIsLocked = true; g.ThrowOdds = 1; g.HisArmour = 1; g.Friends = 2; return g; });
        var no = new Func<Grip, Grip>[] { g => { g.OtherFoes = 1; return g; }, g => { g.InLine = true; return g; }, g => { g.Mounted = true; return g; }, g => { g.Taken = true; return g; },
            g => { g.Winded = true; return g; }, g => { g.Fitness = 0.2f; return g; }, g => { g.Gap = 2; return g; } };
        Check(Takes(dream) && no.All(n => !Takes(n(dream)) && !Grappling.Starts(n(dream), 1)), "never with a second enemy near, in a tight line, mounted, winded, badly hurt, out of reach or as a second holder");

        Console.WriteLine("12. In a hold, and beside one");
        Check(Grappling.Next(Hold(dagger, sword)) == HoldMove.Attack && Grappling.Next(Hold(sword, sword, g => { g.ThrowOdds = 0.8f; return g; })) == HoldMove.Throw, "a dagger stabs, a strong man throws");
        Check(Grappling.Next(Hold(dagger, sword, g => { g.OtherFoes = 1; return g; })) == HoldMove.PushOff && Grappling.Next(Hold(spear, dagger)) == HoldMove.PushOff, "he gets out when a second enemy comes, or when his weapon is the longer one");
        Check(Grappling.Next(Hold(sword, sword, g => { g.Friends = 1; return g; })) == HoldMove.PullIn, "with a friend at hand he holds on");
        Check(Pairs.Choose(true, false, false, 0, 0, 2) == Beside.Strike && Pairs.Choose(true, false, false, 1, 0, 2) == Beside.Cover, "the first friend strikes, the next covers against those who come");
        Check(Pairs.Choose(true, false, false, 1, 0, 0) == Beside.Strike && Pairs.Choose(true, false, false, 2, 0, 0) == Beside.OwnFight, "nobody comes: a second one strikes too, a third doesn't");
        Check(Pairs.Choose(false, false, true, 0, 0, 0) == Beside.OwnFight && Pairs.Choose(true, true, false, 0, 0, 1) == Beside.OwnFight && Pairs.Choose(true, true, true, 0, 0, 1) == Beside.Strike,
            "a man with an enemy of his own stays with him, and in a line nobody leaves his place for it");
    }
}
