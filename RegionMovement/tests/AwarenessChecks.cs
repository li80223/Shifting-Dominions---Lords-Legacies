using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RegionMovement;

/// <summary>Seeing, hiding, catching, the AI's distances, and steering around dangers.</summary>
static class AwarenessChecks
{
    private static int _failures;

    private static void Check(string what, bool ok)
    {
        if (!ok) _failures++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
    }

    public static int Run(RegionMap map, Region start, Region end)
    {
        Console.WriteLine();
        SeeingAndCatching(map, start, end);
        Distances(map);
        Dangers(map, start, end);
        return _failures;
    }

    private static PartyTraits Party(int men, int mounted = 0, int spare = 0, int beasts = 0, string culture = null, bool patrol = false, bool local = false) => new PartyTraits
    {
        Men = men, Mounted = mounted, SpareMounts = spare, Beasts = beasts, Culture = culture, Local = local || patrol,
        Scouts = ScoutingRules.DefaultScouts(men, patrol), Stance = patrol ? PartyStance.Screening : PartyStance.Marching
    };

    private static double Open(PartyTraits t) => ScoutingRules.Stealth(t, 0.1, 0);
    private static double Wood(PartyTraits t) => ScoutingRules.Stealth(t, 0.9, ScoutingRules.HomeTerrain(t.Culture) == 4 ? 1 : 0);
    private static double See(PartyTraits t, double hours, int apart = 0) => ScoutingRules.Detection(t, apart, hours, false);

    private static void SeeingAndCatching(RegionMap map, Region start, Region end)
    {
        PartyTraits army = Party(600, 150, 50, 120, "empire"), lord = Party(100, 30, 5, 20, "empire"), patrol = Party(30, 30, 0, 0, "empire", patrol: true),
                    looters = Party(20, culture: "looters"), forestBandits = Party(20, culture: "forest_bandits"), villagers = Party(30, 0, 0, 10, "empire", local: true),
                    alone = Party(1);
        foreach (var (name, t) in new[] { ("army of 600", army), ("lord, 100 men", lord), ("patrol, 30 riders", patrol), ("20 looters", looters),
                                          ("20 forest bandits", forestBandits), ("30 villagers", villagers), ("one man", alone) })
            Console.WriteLine($"  {name,-18} camouflage: open {Open(t),4:0.0}, forest {Wood(t),4:0.0} | lookout: on arrival {See(t, 0),4:0.0}, after 6 h {See(t, 6),4:0.0}, next block {See(t, 0, 1),4:0.0}");

        Check("an army is easier to see than a lord, a lord than bandits", Open(army) < Open(lord) && Open(lord) < Open(looters));
        Check("beasts of burden make a party easier to see", Open(Party(100, beasts: 60)) < Open(Party(100)));
        PartyTraits fewScouts = Party(100), manyScouts = Party(100);
        fewScouts.Scouts = 2; manyScouts.Scouts = 30;
        Check("more scouts make it harder to see, and see more", Open(manyScouts) > Open(fewScouts) && See(manyScouts, 0) > See(fewScouts, 0));
        Check("home terrain hides better", Wood(forestBandits) > Wood(looters));
        Check("forest bandits are invisible to a lord riding through", See(lord, 2) < Wood(forestBandits));
        Check("forest bandits are invisible to an army riding through", See(army, 2) < Wood(forestBandits));
        Check("a patrol that stays finds them", See(patrol, 0) < Wood(forestBandits) && See(patrol, 12) >= Wood(forestBandits));
        Check("staying longer always sees more", See(lord, 6) > See(lord, 2) && See(lord, 2) > See(lord, 0));
        Check("spare horses for the scouts speed up the search", See(Party(100, spare: 10), 3) > See(Party(100), 3));
        Check("lords, patrols, looters and villagers see an army in the next block", new[] { lord, patrol, looters, villagers }.All(t => See(t, 0, 1) >= Open(army)));
        Check("villagers see looters coming in the open", See(villagers, 0) >= Open(looters));

        // Speeds as the game makes them: size alone, with a little for horses.
        double Speed(int men, double horses) => 4.6 * Math.Pow(200.0 / (200 + men), 0.4) * (1 + horses);
        double looterSpeed = Speed(20, 0);
        Check("an army can't pin down looters", !ScoutingRules.CanCatch(Speed(600, 0.08), 600, looterSpeed, 20));
        Check("a lord with 100 men can't either", !ScoutingRules.CanCatch(Speed(100, 0.1), 100, looterSpeed, 20));
        Check("a mounted scouting party can", ScoutingRules.CanCatch(Speed(30, 0.3), 30, looterSpeed, 20));
        Check("looters can catch laden villagers", ScoutingRules.CanCatch(looterSpeed, 20, Speed(30, -0.05), 30));
        Check("an army can catch a slower army", ScoutingRules.CanCatch(Speed(500, 0.1), 500, Speed(600, 0), 600));

        double Holds(PartyTraits t, int apart) => ScoutingRules.BanditsHeldOff(t, apart);
        PartyTraits hidden = Party(100), camped = Party(100);
        hidden.Stance = PartyStance.Hiding; camped.Stance = PartyStance.Camped;
        Console.WriteLine($"  Bandits held off friends: patrol {Holds(patrol, 1):0}, lord {Holds(lord, 1):0}, army {Holds(army, 1):0}");
        Check("a patrol keeps 20 bandits off friends in its block and next door", Holds(patrol, 0) >= 20 && Holds(patrol, 1) >= 20);
        Check("scouts reach one block out, not two", Holds(patrol, 1) > 0 && Holds(patrol, 2) == 0 && Holds(patrol, -1) == 0);
        Check("a band of 40 is too many for one patrol, not for two", Holds(patrol, 1) < 40 && 2 * Holds(patrol, 1) >= 40);
        Check("one lord on the march holds off small bands only", Holds(lord, 1) >= 10 && Holds(lord, 1) < 20);
        Check("hiding parties guard no one, camped ones only their own block", Holds(hidden, 0) == 0 && Holds(camped, 0) > 0 && Holds(camped, 1) == 0);

        PartyConduct few = new PartyConduct { Scouts = 4 }, many = new PartyConduct { Scouts = 25 }, enemy = new PartyConduct { Scouts = 10 }, none = new PartyConduct();
        Check("more scouts clash more; none, never", ScoutingRules.ClashChance(many, enemy, 1) > ScoutingRules.ClashChance(few, enemy, 1) && ScoutingRules.ClashChance(none, enemy, 5) == 0);
        Region n1 = map.Regions[start.Links[0].To];
        Region n2 = map.Regions[n1.Links.First(l => l.To != start.Id && start.LinkTo(l.To) == null).To];
        Check("blocks apart: 0, 1, 2 and too far", ScoutingRules.BlocksApart(map, start.Id, start.Id) == 0 && ScoutingRules.BlocksApart(map, start.Id, n1.Id) == 1
              && ScoutingRules.BlocksApart(map, start.Id, n2.Id) == 2 && ScoutingRules.BlocksApart(map, start.Id, end.Id) == -1);
        Check("terrain shares add up on every land block", map.Regions.Where(r => r != null && r.IsLand).All(r =>
            Math.Abs(r.ForestShare + r.DesertShare + r.SteppeShare + r.PlainShare - 1) < 1e-6 && r.Cover >= 0.1 - 1e-9 && r.Cover <= 0.9 + 1e-9));
    }

    private static void Distances(RegionMap map)
    {
        var tables = new BlockDistances(map);
        var land = map.Regions.Where(r => r != null && r.IsLand && r.SpotFaces.Length > 0).ToList();
        // The block a settlement is entered from: towns and castles stand on ground of their own that nobody can walk on.
        var gates = map.Seats.Select(s => map.WalkableFaceNear(s.X, s.Y)).Where(f => f >= 0).Select(f => map.FaceRegion[f]).ToList();
        var pick = new Random(11);
        int same = 0, compared = 0;
        for (int i = 0; i < 200; i++)
        {
            int a = gates[pick.Next(gates.Count)], b = land[pick.Next(land.Count)].Id;
            if (a == b) continue;
            compared++;
            List<int> route = RegionRoute.Find(map, b, a);
            float h = tables.Hours(a, b);
            double walked = route == null ? double.PositiveInfinity
                : Enumerable.Range(0, route.Count - 1).Sum(k => RegionRoute.StepHours(map.Regions[route[k]], map.Regions[route[k + 1]]));
            if (route == null ? float.IsInfinity(h) : Math.Abs(walked - h) < 0.01) same++;
        }
        Check($"distance tables agree with the routes parties walk ({same} of {compared})", same == compared);
        var watch = Stopwatch.StartNew();
        foreach (int g in gates) tables.Hours(g, 1);
        Console.WriteLine($"Distance tables for all {gates.Count} settlements: {watch.ElapsedMilliseconds} ms");
    }

    private static void Dangers(RegionMap map, Region start, Region end)
    {
        List<int> plain = RegionRoute.Find(map, start.Id, end.Id);
        int threat = plain[plain.Count / 2];
        const double dt = 0.005;

        int Walk(IDangerSense sense, out bool entered, out bool arrived)
        {
            var s = new PartyMoveState();
            var p = new StraightPath();
            double x = start.AnchorX, y = start.AnchorY, h = 0, ex = end.AnchorX, ey = end.AnchorY;
            entered = arrived = false;
            while (h < 400 && !arrived)
            {
                p.X = x; p.Y = y;
                bool c = RegionMover.Step(map, s, 3, x, y, map.FaceAt(x, y), true, ex, ey, true, RegionMap.BaseSpeed * dt, p, out double m, sense);
                if (s.Transit?.To == threat) entered = true;
                double gx = c ? s.Transit.WX : ex, gy = c ? s.Transit.WY : ey, d = Math.Sqrt((gx - x) * (gx - x) + (gy - y) * (gy - y));
                if (d > 1e-9) { double st = Math.Min(m, d); x += (gx - x) / d * st; y += (gy - y) / d * st; }
                h += dt * RegionMap.HoursPerTickUnit;
                arrived = !c && Math.Abs(x - ex) < 0.01 && Math.Abs(y - ey) < 0.01;
            }
            return s.Hops;
        }

        int direct = Walk(null, out bool through, out _);
        int around = Walk(new SeenThreat(map, threat), out bool walkedIn, out bool gotThere);
        Console.WriteLine($"Danger in block {threat}: {direct} crossings straight through, {around} going around");
        Check("without danger the route goes through that block", through);
        Check("a seen danger is steered around, and the party still arrives", !walkedIn && gotThere);
        Check("the detour is short, not wandering", around <= direct + 8);
    }

    /// <summary>A danger sitting in one block, seen only from up to two blocks away.</summary>
    private sealed class SeenThreat : IDangerSense
    {
        private readonly RegionMap _map;
        private readonly int _block;
        public SeenThreat(RegionMap map, int block) { _map = map; _block = block; }
        public void Collect(int block, ICollection<int> dangerous)
        {
            if (ScoutingRules.BlocksApart(_map, block, _block) > 0) dangerous.Add(_block);
        }
    }
}
