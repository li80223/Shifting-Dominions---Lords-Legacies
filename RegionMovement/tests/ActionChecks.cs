using System;
using System.Linq;
using RegionMovement;

/// <summary>Shared by the checks of the planned rules (src/Rules).</summary>
static class Plan
{
    public static int Failures;

    public static void Check(string what, bool ok)
    {
        if (!ok) Failures++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
    }

    public static FieldParty Party(string id, int men, Region at, double hours = 0, PartyStance stance = PartyStance.Marching,
                                   int mounted = 0, int scouts = -1, double speed = 4.6, string culture = null, int beasts = 0) => new FieldParty
    {
        Id = id, Block = at.Id, HoursInBlock = hours, Speed = speed,
        Traits = new PartyTraits { Men = men, Mounted = mounted, Beasts = beasts, Culture = culture, Stance = stance, Scouts = scouts >= 0 ? scouts : ScoutingRules.DefaultScouts(men, false) }
    };

    public static int Run(RegionMap map, Region start, Region end)
    {
        Failures = 0;
        ActionChecks.Run(map);
        ScoutChecks.Run(map, start, end);
        BattleChecks.Run(map, start);
        return Failures;
    }
}

/// <summary>Stances, ambush, attack and harass.</summary>
static class ActionChecks
{
    public static void Run(RegionMap map)
    {
        Console.WriteLine();
        Console.WriteLine("-- Planned: stances and actions --");
        Stances();
        Region forest = map.Regions.First(r => r != null && r.IsLand && r.SpotFaces.Length > 0 && r.Cover > 0.85);
        Region open = map.Regions.First(r => r != null && r.IsLand && r.SpotFaces.Length > 0 && r.Cover < 0.15
                                             && r.Links.Any(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand && map.Regions[l.To].Cover < 0.15));
        Region next = map.Regions[open.Links.First(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand && map.Regions[l.To].Cover < 0.15).To];
        Ambush(map, forest, open);
        Attack(map, open, next);
        Harass(map, open, next);
        Choice(map, forest, open);
    }

    private static void Stances()
    {
        var st = new StanceState();
        Plan.Check("camp can't be pitched during a crossing", !st.Order(PartyStance.Camped, 0, true, out string why) && why != null && st.At(5) == PartyStance.Marching);
        st.Order(PartyStance.Hiding, 10, true, out _);
        Plan.Check("hiding counts only after an hour", st.At(10.5) == PartyStance.Marching && st.At(11) == PartyStance.Hiding);
        st.Order(PartyStance.Camped, 12, false, out _);
        Plan.Check("a party pitching camp is already as exposed as in camp", st.At(12.1) == PartyStance.Camped);
        st.Order(PartyStance.Screening, 20, false, out _);
        Plan.Check("striking camp takes longer than changing on the march", st.At(21.4) == PartyStance.Camped && st.At(21.5) == PartyStance.Screening);
        st.Order(PartyStance.Hiding, 30, false, out _);
        st.Order(PartyStance.Screening, 30.2, false, out _);
        Plan.Check("an order taken back before it counts costs nothing", st.At(30.2) == PartyStance.Screening && !st.Changing(30.2));
        var slow = new StanceState();
        slow.Order(PartyStance.Hiding, 0, false, out _, slowness: 2);
        Plan.Check("a big army takes longer over it", slow.At(1.5) == PartyStance.Marching && slow.At(2) == PartyStance.Hiding);
        Plan.Check("hiding is slow, camping rests best and is easiest to surprise",
            StanceRules.Speed(PartyStance.Hiding) < StanceRules.Speed(PartyStance.Marching) && StanceRules.Rest(PartyStance.Camped) > 1
            && StanceRules.Alert(PartyStance.Camped) < StanceRules.Alert(PartyStance.Marching));

        Plan.Check("AI: patrols screen, bandits hide in woods, the hunted hide only if they can't outrun it",
            StanceRules.Suggest(new StanceNeeds { Patrol = true, Night = true, Men = 30 }) == PartyStance.Screening
            && StanceRules.Suggest(new StanceNeeds { Bandit = true, Cover = 0.9, Men = 20 }) == PartyStance.Hiding
            && StanceRules.Suggest(new StanceNeeds { Bandit = true, Cover = 0.1, Men = 20 }) == PartyStance.Marching
            && StanceRules.Suggest(new StanceNeeds { StrongerEnemySeen = true, Cover = 0.9, Men = 80 }) == PartyStance.Hiding
            && StanceRules.Suggest(new StanceNeeds { StrongerEnemySeen = true, CanOutrun = true, Cover = 0.9, Men = 80 }) == PartyStance.Marching);
        Plan.Check("AI: camps at night or with many wounded, unless it is in a hurry",
            StanceRules.Suggest(new StanceNeeds { Night = true, Men = 100 }) == PartyStance.Camped
            && StanceRules.Suggest(new StanceNeeds { WoundedShare = 0.4, Men = 100 }) == PartyStance.Camped
            && StanceRules.Suggest(new StanceNeeds { Night = true, Urgent = true, EnemyLand = true, Men = 100 }) == PartyStance.Screening);
    }

    private static void Ambush(RegionMap map, Region forest, Region open)
    {
        FieldParty Bandits(Region at) => Plan.Party("bandits", 30, at, 6, PartyStance.Hiding, culture: "forest_bandits");
        FieldParty Lord(Region at, PartyStance p = PartyStance.Marching) => Plan.Party("lord", 100, at, 0, p, 30, speed: 4.4);
        FieldParty b = Bandits(forest), lord = Lord(forest);
        Plan.Check("hidden forest bandits can ambush a passing lord", FieldActions.CanAmbush(map, b, lord, false, out _));
        Plan.Check("the lord can't ambush what he hasn't found", !FieldActions.CanAmbush(map, lord, b, false, out string w1) && w1 == "you haven't found them");
        FieldActions.CanAmbush(map, Bandits(open), Lord(open), false, out string w2);
        Plan.Check("no ambush in the open (" + w2 + ")", w2 != null);

        // A raider that has just landed: disorganised, no cover needed. The defender still has to be unseen.
        FieldParty landed = Plan.Party("raiders", 200, open, 0); landed.Disorganised = true;
        FieldParty few = Plan.Party("watch", 10, open, 8, PartyStance.Hiding, culture: "empire");
        bool unseen = !landed.Sees(map, few, true);
        Plan.Check("raiders on a beach at night can be ambushed without cover", unseen && FieldActions.CanAmbush(map, few, landed, true, out _));
        landed.Disorganised = false;
        Plan.Check("once they have formed up, they can't", !FieldActions.CanAmbush(map, few, landed, true, out string w3) && w3 == "not enough cover here");

        double march = FieldActions.SurpriseChance(map, b, lord, false), screen = FieldActions.SurpriseChance(map, b, Lord(forest, PartyStance.Screening), false),
               camp = FieldActions.SurpriseChance(map, b, Lord(forest, PartyStance.Camped), false);
        Console.WriteLine($"  Full surprise by 30 hidden bandits on a lord with 100: screening {screen:P0}, marching {march:P0}, camped {camp:P0}");
        Plan.Check("screening guards against surprise, camping invites it", screen < march && march <= camp);
        FieldParty hasty = Bandits(forest); hasty.HoursInBlock = 0;
        Plan.Check("lying in wait helps", FieldActions.SurpriseChance(map, hasty, lord, false) < march);

        var levels = Enumerable.Range(0, 1000).Select(i => FieldActions.Ambush(map, b, lord, false, i / 1000.0).Level).ToList();
        double full = levels.Count(l => l == SurpriseLevel.Full) / 1000.0;
        Plan.Check("over all rolls the outcomes match the chance", Math.Abs(full - march) < 0.002 && levels.Contains(SurpriseLevel.Half) && levels.Contains(SurpriseLevel.None));
        Surprise f = FieldActions.Effect(SurpriseLevel.Full), h = FieldActions.Effect(SurpriseLevel.Half), n = FieldActions.Effect(SurpriseLevel.None);
        Plan.Check("full surprise is worse than half, and none does nothing", f.Rounds > h.Rounds && f.Ready < h.Ready && n.Ready == 1 && n.Rounds == 0 && n.MoraleLoss == 0);

        PlanSettings strict = PlanSettings.Current.Copy();
        strict.AmbushNeedsHiding = true; strict.AmbushWithoutDice = true;
        FieldParty marching = Bandits(forest); marching.Traits.Stance = PartyStance.Marching;
        Plan.Check("variant: only parties lying in wait may ambush", !FieldActions.CanAmbush(map, marching, lord, false, out _, strict) && FieldActions.CanAmbush(map, b, lord, false, out _, strict));
        Plan.Check("variant: without dice the roll doesn't matter", FieldActions.Ambush(map, b, lord, false, 0, strict).Level == FieldActions.Ambush(map, b, lord, false, 0.999, strict).Level);
        Plan.Check("changing a copy leaves the settings alone", !PlanSettings.Current.AmbushNeedsHiding);
    }

    private static void Attack(RegionMap map, Region here, Region next)
    {
        FieldParty riders = Plan.Party("riders", 60, here, 2, PartyStance.Screening, 60, 20, 6), foot = Plan.Party("foot", 50, next, 2, speed: 4.4);
        Plan.Check("a screening party can attack the next block", FieldActions.CanAttack(map, riders, foot, false, out _));
        AttackPlan plan = FieldActions.PlanAttack(map, riders, foot, false);
        Console.WriteLine($"  Attack on the next block: contact in {plan.Hours:0.0} h, target warned: {plan.Warned}");
        PlanSettings near = PlanSettings.Current.Copy();
        near.ScreeningAttackReach = 0;
        Plan.Check("variant: attacks only within the block", !FieldActions.CanAttack(map, riders, foot, false, out _, near));
        Plan.Check("it takes the crossing's time", plan.Hours > 0.3 && plan.Hours < 6);
        riders.Traits.Stance = PartyStance.Marching;
        Plan.Check("a marching one can't", !FieldActions.CanAttack(map, riders, foot, false, out _));
        riders.Block = next.Id;
        Plan.Check("in the same block it can, at once", FieldActions.CanAttack(map, riders, foot, false, out _) && FieldActions.PlanAttack(map, riders, foot, false).Hours == 0);
        FieldParty army = Plan.Party("army", 600, next, 2, mounted: 100, speed: 3.4);
        Plan.Check("a weaker, faster party that sees an army coming slips away", !FieldActions.CanAttack(map, army, foot, false, out string why) && why == "they slip away");
        Plan.Check("labels: ambush, pursuit, attack, meeting",
            FieldActions.Label(SurpriseLevel.Half, true, false, false) == EncounterKind.Ambush && FieldActions.Label(SurpriseLevel.None, true, true, true) == EncounterKind.Pursuit
            && FieldActions.Label(SurpriseLevel.None, true, true, false) == EncounterKind.Attack && FieldActions.Label(SurpriseLevel.None, false, false, false) == EncounterKind.Meeting);
    }

    private static void Harass(RegionMap map, Region here, Region next)
    {
        FieldParty raiders = Plan.Party("raiders", 60, here, 2, PartyStance.Screening, 60, 20, 6);
        FieldParty footArmy = Plan.Party("foot army", 300, next, 2, speed: 3.8, scouts: 5), guarded = Plan.Party("guarded", 300, next, 2, PartyStance.Screening, 120, 40, 3.9);
        Plan.Check("a screening party can harass the next block", FieldActions.CanHarass(map, raiders, footArmy, false, out _));
        Plan.Check("without scouts or horses it can't", !FieldActions.CanHarass(map, Plan.Party("levy", 60, next, 2, scouts: 0), footArmy, false, out _));

        // Eight hours, one at a time, with every hour's dice spread evenly.
        (double lost, double paid, double speed, int pinned) Day(FieldParty target, bool driveOff)
        {
            var rnd = new Random(3);
            double lost = 0, paid = 0, speed = 0; int pinned = 0;
            for (int run = 0; run < 500; run++)
                for (int h = 0; h < 8; h++)
                {
                    HarassResult r = FieldActions.Harass(raiders, target, 1, driveOff, rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble());
                    lost += r.TargetLosses / 500.0; paid += r.RaiderLosses / 500.0; speed += r.TargetSpeed / 4000; if (r.Pinned) pinned++;
                }
            return (lost, paid, speed, pinned);
        }
        var soft = Day(footArmy, false); var hard = Day(guarded, false); var driven = Day(footArmy, true);
        Console.WriteLine($"  30-raider day against 300 men: few guards {soft.lost:0.0} lost for {soft.paid:0.0}, speed {soft.speed:P0} | screened {hard.lost:0.0} for {hard.paid:0.0}, speed {hard.speed:P0} | driving them off {driven.lost:0.0} for {driven.paid:0.0}");
        Plan.Check("harassing an unscreened army pays, and slows it", soft.lost > 2 * soft.paid && soft.speed < 0.8);
        Plan.Check("a good screen turns it around", hard.lost < hard.paid && hard.speed > soft.speed && hard.pinned > soft.pinned);
        Plan.Check("driving raiders off costs them more, but the army stands still", driven.paid > soft.paid && driven.speed == 0);
        Plan.Check("it never decides a war by itself: under 5% of the men in a day", soft.lost < 15);
    }

    private static void Choice(RegionMap map, Region forest, Region open)
    {
        FieldParty b = Plan.Party("bandits", 80, forest, 6, PartyStance.Hiding, culture: "forest_bandits"), lord = Plan.Party("lord", 100, forest, 0);
        Plan.Check("AI: ambushes a stronger party from hiding", FieldActions.Choose(map, b, lord, false) == FieldAction.Ambush);
        FieldParty strong = Plan.Party("strong", 200, open, 3, mounted: 100, speed: 5), weak = Plan.Party("weak", 100, open, 3, speed: 4);
        Plan.Check("AI: attacks when clearly stronger", FieldActions.Choose(map, strong, weak, false) == FieldAction.Attack);
        FieldParty riders = Plan.Party("riders", 40, open, 3, PartyStance.Screening, 40, 20, 6);
        Plan.Check("AI: fast riders harass what they can't beat", FieldActions.Choose(map, riders, weak, false) == FieldAction.Harass);
        Plan.Check("AI: slow weak parties do nothing, and neither does a peaceful one",
            FieldActions.Choose(map, weak, strong, false) == FieldAction.None && FieldActions.Choose(map, strong, weak, false, 0) == FieldAction.None);
    }
}
