using System;
using System.Linq;
using OverhaulAutoResolve.Rules;

partial class Program
{
    static void Special()
    {
        Console.WriteLine("Optional and off: sieges, raids, sea battles");
        Check(Scope.Ours(BattleType.Field) && !Scope.Ours(BattleType.Siege) && !Scope.Ours(BattleType.Raid) && !Scope.Ours(BattleType.Sea), "only battles in the field are ours unless a switch says otherwise");
        BattleResult Run(Side d, Side a, ISpecialBattle s, int? seed = null) => FieldBattle.Fight(d, a, null, new BattlePlan { Special = s }, seed);
        Side Garrison() => Defender(Unit(Sword, 60), Unit(Bow, 60)); Side Host(int men = 200) => Attacker(Unit(Sword, men), Unit(Bow, men / 3), Unit(Lancer, men / 10));

        BattleResult ladders = Run(Garrison(), Host(), new SiegeAssault(2)), open = FieldBattle.Fight(Garrison(), Host());
        double[] levels = { 1, 2, 3 }; double[] byLevel = levels.Select(l => Run(Garrison(), Host(), new SiegeAssault((int)l)).LostShare(Who.Attacker)).ToArray(); double fair = open.LostShare(Who.Attacker);
        Check(byLevel[0] > fair + 0.1 && byLevel[0] <= byLevel[1] && byLevel[1] <= byLevel[2], $"walls cost the attackers men: {fair:P0} of them fall in the open, {byLevel[0]:P0}, {byLevel[1]:P0}, {byLevel[2]:P0} by wall level");
        double all = Margin(Run(Garrison(), Host(), new SiegeAssault(2, true, 2, 1, 4)));
        Check(all < Margin(ladders), $"ram, towers, a breach and engines help the attackers ({Margin(ladders):0.00} to {all:0.00})");
        BattleResult storm = Run(Garrison(), Host(900), new SiegeAssault(1, true, 2, 2, 4));
        Check(storm.Winner == Who.Attacker && storm.Ending == Ending.WipedOut, $"a great host with everything takes the town, whose garrison can't run: {storm.Ending}, {storm.LostShare(Who.Defender):P0} of the garrison and {storm.LostShare(Who.Attacker):P0} of the host fell");

        Side Village() => Defender(Unit(Levy, 40, 0.1f));
        Check(Margin(Run(Village(), Attacker(Unit(Levy, 40, 0.1f)), new VillageRaid())) > 0 && !VillageRaid.Resists(Village(), Attacker(Unit(Elite, 100)), null) && VillageRaid.Resists(Village(), Attacker(Unit(Levy, 30, 0.1f)), null) && !VillageRaid.Resists(null, Host(), null), "villagers fight better at home, but give in to a strong party");

        ShipState[] Fleet(int n, int engines = 0, bool ram = false) => Enumerable.Range(0, n).Select(_ => new ShipState { Engines = engines, Ram = ram }).ToArray();
        Side Crew(Who who) => Of(who, Unit(Sword, 90), Unit(Bow, 30));
        Check(Math.Abs(Margin(Run(Crew(Who.Defender), Crew(Who.Attacker), new SeaBattle(Fleet(4), Fleet(4))))) < 1e-9, "equal fleets are even");
        Check(Margin(Run(Crew(Who.Defender), Crew(Who.Attacker), new SeaBattle(Fleet(4, 2, true), Fleet(4)))) > 0.02, "engines and rams help");
        Check(Run(Of(Who.Defender, Unit(Lancer, 60)), Of(Who.Attacker, Unit(Lancer, 60)), new SeaBattle(null, null)).Rounds > 0, "riders fight on foot; without ships each side has one");
        var random = new Random(5); bool adds = true, ends = true;
        for (int i = 0; i < 150; i++)
        {
            ISpecialBattle One() => i % 3 == 0 ? new SiegeAssault(i % 5, i % 2 == 0, i % 4 - 1, i % 3, i % 6) : i % 3 == 1 ? new VillageRaid() : new SeaBattle(Fleet(i % 5, i % 4, true), Fleet(i % 7, i % 3));
            Side d = Random(random, Who.Defender), a = Random(random, Who.Attacker); BattleResult x = Run(d, a, One()), y = Run(d, a, One(), i), z = Run(d, a, One(), i);
            adds &= AddsUp(x) && AddsUp(y) && Print(y) == Print(z); ends &= x.Ending != Ending.TimeRanOut;
        }
        Check(adds, "150 random ones add up, and a seed repeats them");
        Check(ends, "all of them come to an end");
    }
}
