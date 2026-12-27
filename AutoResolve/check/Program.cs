using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OverhaulAutoResolve.Rules;
using OverhaulDamage.Rules;
using D = OverhaulDamage.Rules.Tuning;
using T = OverhaulAutoResolve.Rules.Tuning;

/// <summary>
/// Does our model of units agree with battles fought man by man under Damage's rules? Two sides trade blows, first soldier by
/// soldier, then unit against unit, until the same number has fallen. Only the hits needed to fell a man are carried over from one to the other.
/// The man-by-man fight is itself a simplification (no movement, no formations, no shooting); only the game can show the rest.
/// </summary>
class Kind
{
    public string Name;
    public Func<Armoured> Armour;
    public Attack[] Attacks;
    public float Skill;
    public Troop Troop;
}

class Soldier
{
    public Armoured Armour;
    public BodyState Body = new BodyState();
    public float Health = 100, Ready;
    /// <summary>His wounds felled him, and the last blow was blunt: he lives for certain.</summary>
    public bool Spared;
    public bool Out => Health < 1f || Body.Phase == Phase.Unconscious;
}

static class ManByMan
{
    static readonly (BodyPart part, double share)[] Aim =
        { (BodyPart.Head, 0.15), (BodyPart.Neck, 0.03), (BodyPart.Chest, 0.27), (BodyPart.Abdomen, 0.15), (BodyPart.Shoulders, 0.13), (BodyPart.Arms, 0.14), (BodyPart.Legs, 0.13) };

    static BodyPart Pick(double r)
    {
        foreach (var (part, share) in Aim) if ((r -= share) < 0) return part;
        return BodyPart.Chest;
    }

    static Soldier New(Kind k, Func<float> roll) => new Soldier { Armour = k.Armour(), Ready = roll() * T.HandEvery };

    /// <summary>An open hit. True when it puts the man out of the fight.</summary>
    static void Hit(Kind by, Kind on, Soldier v, Func<float> roll)
    {
        BodyPart part = Pick(roll());
        Strike strike = by.Attacks[(int)(roll() * by.Attacks.Length)].At(part, by.Skill, (0.4f + 0.3f * on.Skill) / D.AverageResistance);
        strike.EnergyJ *= 0.5f + 0.5f * roll();
        strike.Shaken = v.Body.Shaken;
        HitResult hit = HitRules.Resolve(strike, v.Armour[part], 1f, roll);
        HitRules.Commit(hit);
        v.Body.Hit(hit, hit.Damage, hit.KnockDownPower >= 1f, hit.KnockDownSeconds);
        v.Health -= hit.Damage;
        v.Spared = v.Health < 1f && hit.Kind == DamageKind.Blunt;
    }

    /// <summary>
    /// What Damage would tell us through a contract, found by striking one man after another until he is out, for any reason: Damage counts so since
    /// 0.20.1. Only men knocked out count as spared here, not those a blunt blow felled, because the first table compares knock-outs.
    /// </summary>
    public static Blows Measure(Kind by, Kind on, int times = 3000)
    {
        var random = new Random(5); Func<float> roll = () => (float)random.NextDouble();
        double all = 0, squares = 0, knocked = 0;
        for (int i = 0; i < times; i++)
        {
            Soldier v = New(on, roll);
            bool faint = false; int n = 0;
            for (; !v.Out && n < 500; n++)
            {
                Hit(by, on, v, roll);
                for (float t = 0; !v.Out && t < T.HandEvery / (v.Body.IsHelpless ? 1f : T.PastGuard); t += 0.1f) { v.Health -= v.Body.Pass(0.1f); if (v.Health < 1f) faint = v.Body.Collapse(); }
            }
            all += n; squares += (double)n * n;
            if (faint || v.Health >= 1f) knocked++;
        }
        double mean = all / times;
        return new Blows((float)mean, (float)(Math.Sqrt(squares / times - mean * mean) / mean), 0f, (float)(knocked / times));
    }

    /// <summary>What Damage really publishes (ITroopBlows), from the same arms and armour.</summary>
    public static Blows Published(Kind by, Kind on)
    {
        TroopKit Kit(Kind k)
        {
            var kit = new TroopKit { Toughness = (0.4f + 0.3f * k.Skill) / D.AverageResistance };
            foreach (Attack a in k.Attacks) kit.Hand.Add(a.At(BodyPart.Chest, k.Skill, 1f));
            Armoured worn = k.Armour(); for (int i = 0; i < 7; i++) kit.Armour[i].AddRange(worn.Parts[i]);
            return kit;
        }
        return TroopRules.TryMeasure(new[] { Kit(by) }, new[] { Kit(on) }, false, out TroopFigures f) ? new Blows(f.ToFell, f.Spread, f.KnockOut, f.Spared)
            : throw new InvalidOperationException("Damage has no figures for a pair; without them this would only compare our fallback with itself");
    }

    /// <summary>
    /// Losses on both sides, and how many of all fallen were only knocked out, once this many have fallen. Only the front fights;
    /// the men behind step into the gaps.
    /// </summary>
    public static (double seconds, double lostA, double lostB, double knockedOut, double alive) Fight(Kind a, int menA, Kind b, int menB, int fallen, int times, int seed = 9)
    {
        var random = new Random(seed); Func<float> roll = () => (float)random.NextDouble();
        double seconds = 0, lostA = 0, lostB = 0, knocked = 0, blunt = 0;
        for (int f = 0; f < times; f++)
        {
            var kinds = new[] { a, b };
            var men = new[] { Enumerable.Range(0, menA).Select(_ => New(a, roll)).ToList(), Enumerable.Range(0, menB).Select(_ => New(b, roll)).ToList() };
            float time = 0;
            while (time < 2000 && menA + menB - men[0].Count - men[1].Count < fallen)
            {
                const float step = 0.1f; time += step;
                var front = new[] { (int)Math.Ceiling(BattleRules.Front(men[0].Count)), (int)Math.Ceiling(BattleRules.Front(men[1].Count)) };
                for (int s = 0; s < 2; s++)
                    for (int i = 0; i < men[s].Count; i++)
                    {
                        Soldier m = men[s][i];
                        if (m.Out) continue;
                        m.Health -= m.Body.Pass(step);
                        if (m.Health < 1f) { if (m.Body.Collapse()) knocked++; continue; }
                        if (m.Body.IsHelpless || i >= front[s]) { m.Ready = T.HandEvery; continue; }
                        if ((m.Ready -= step * m.Body.ArmStrength) > 0) continue;
                        m.Ready = T.HandEvery * (0.8f + 0.4f * roll());
                        List<Soldier> foes = men[1 - s];
                        // At most so many around one enemy: the others find no room.
                        if (roll() * front[s] > T.HandPerEnemy * foes.Count) continue;
                        Soldier v = foes[(int)(roll() * front[1 - s])];
                        if (v.Out || !v.Body.IsHelpless && roll() < 0.5f * v.Body.ArmStrength) continue;
                        Hit(kinds[s], kinds[1 - s], v, roll);
                        if (v.Out && v.Health >= 1f) knocked++; else if (v.Spared) blunt++;
                    }
                men[0].RemoveAll(m => m.Out); men[1].RemoveAll(m => m.Out);
            }
            seconds += time; lostA += menA - men[0].Count; lostB += menB - men[1].Count;
        }
        return (seconds / times, lostA / times, lostB / times, knocked / Math.Max(1, lostA + lostB), (knocked + blunt) / Math.Max(1, lostA + lostB));
    }
}

class Program
{
    static int _failed;
    static readonly ConcurrentDictionary<(string, string), Blows> Known = new ConcurrentDictionary<(string, string), Blows>(), Told = new ConcurrentDictionary<(string, string), Blows>();

    class Measured : IBlows { public ConcurrentDictionary<(string, string), Blows> From = Known; public Blows Of(Troop striker, Troop struck, bool shot) => From[(striker.Id, struck.Id)]; }

    static Kind Make(string name, Func<Armoured> armour, float skill, params Attack[] attacks) =>
        new Kind { Name = name, Armour = armour, Skill = skill / 300f, Attacks = attacks, Troop = new Troop { Id = name, Arm = Arm.Foot } };

    static void Main(string[] args)
    {
        Kind recruit = Make("recruits", Troops.Recruit, 20, Troops.Pitchfork),
            second = Make("tier 2 swords", Troops.Infantryman, 40, Troops.Cut2, Troops.Cut2, Troops.Stab2),
            fourth = Make("tier 4 swords", Troops.Swordsman, 100, Troops.Cut5, Troops.Cut5, Troops.Stab5),
            fifth = Make("tier 5 swords", Troops.Legionary, 130, Troops.Cut5, Troops.Cut5, Troops.Stab5),
            maces = Make("tier 5 maces", Troops.Sergeant, 130, Troops.Mace, Troops.Mace, Troops.Spear);
        var fights = new[] { (second, 20, second, 20), (fifth, 20, fifth, 20), (maces, 20, fifth, 20), (fourth, 20, second, 20), (fifth, 20, second, 20), (fifth, 20, recruit, 40), (second, 20, second, 30), (second, 150, second, 150), (fifth, 150, fourth, 250) };
        Console.WriteLine($"{"",-42}{"seconds",16}{"lost, first",16}{"lost, second",16}{"knocked out",16}");
        Console.WriteLine($"{"",-42}{"men    units",16}{"men    units",16}{"men    units",16}{"men    units",16}");
        T.RoundSeconds = 0.5f;
        var lines = new string[fights.Length]; var told = new string[fights.Length];
        var pairs = fights.SelectMany(f => new[] { f.Item1, f.Item3 }.SelectMany(x => new[] { f.Item1, f.Item3 }.Select(y => (x, y)))).Distinct().ToList();
        Parallel.ForEach(pairs, p => Known[(p.x.Name, p.y.Name)] = ManByMan.Measure(p.x, p.y));
        var clock = System.Diagnostics.Stopwatch.StartNew(); foreach (var p in pairs) Told[(p.x.Name, p.y.Name)] = ManByMan.Published(p.x, p.y);
        double each = clock.Elapsed.TotalMilliseconds / pairs.Count;
        if (args.Length > 0 && args[0] == "seeds") { Seeds(fights); return; }
        Parallel.For(0, fights.Length, i =>
        {
            var (a, menA, b, menB) = fights[i];
            int fallen = Math.Min(menA, menB) * 6 / 10;
            var real = ManByMan.Fight(a, menA, b, menB, fallen, menA > 100 ? 40 : 300);
            var ours = Units(a, menA, b, menB, fallen, Known); var second = Units(a, menA, b, menB, fallen, Told);
            bool ok = Gaps(real, real.knockedOut, ours, fallen).Max() <= 1, okToo = Gaps(real, real.alive, second, fallen).Max() <= 1;
            told[i] = $"{(okToo ? "ok" : "off"),-6}{$"{menA} {a.Name}, {menB} {b.Name}",-36}{real.seconds,8:0}{second.seconds,8:0}{real.lostA,8:0.0}{second.lostA,8:0.0}{real.lostB,8:0.0}{second.lostB,8:0.0}{real.alive,8:P0}{second.knockedOut,8:P0}";
            if (!ok) System.Threading.Interlocked.Increment(ref _failed);
            lines[i] = $"{(ok ? "ok" : "FAIL"),-6}{$"{menA} {a.Name}, {menB} {b.Name}",-36}{real.seconds,8:0}{ours.seconds,8:0}{real.lostA,8:0.0}{ours.lostA,8:0.0}{real.lostB,8:0.0}{ours.lostB,8:0.0}{real.knockedOut,8:P0}{ours.knockedOut,8:P0}";
        });
        foreach (string line in lines) Console.WriteLine(line);
        Console.WriteLine($"The same with the figures Damage publishes for a pair of troops ({each:0} ms a pair to work out). Last column: all who live for certain, knocked out or felled by a blunt blow");
        foreach (string line in told) Console.WriteLine(line);
        Console.WriteLine($"With Damage's published figures {told.Count(t => t.StartsWith("ok"))} of {told.Length} fights agree. This part is for information; the first decides the result:");
        Console.WriteLine(_failed == 0 ? "All fights agree." : $"{_failed} fights differ.");
        Environment.Exit(_failed == 0 ? 0 : 1);
    }

    /// <summary>How far apart they are, as shares of what is allowed; above 1 they don't agree. Losses: a tenth of the fallen. Time: 0.6 to 1.6 times as long. Knocked out: 6 points.</summary>
    static double[] Gaps((double seconds, double lostA, double lostB, double knockedOut, double alive) real, double out_, (double seconds, double lostA, double lostB, double knockedOut) ours, int fallen)
    {
        double longer = ours.seconds / real.seconds;
        return new[] { Math.Abs(real.lostA - ours.lostA) / (0.10 * fallen), longer > 1 ? (longer - 1) / 0.6 : (1 - longer) / 0.4, Math.Abs(out_ - ours.knockedOut) / 0.06 };
    }

    /// <summary>The same fights with other luck, to see how near each is to its limits. The ordinary run keeps its own seed and alone decides.</summary>
    static void Seeds((Kind, int, Kind, int)[] fights)
    {
        int[] seeds = { 9, 1, 2, 3, 4, 5, 6, 7, 8, 10 };
        Console.WriteLine("Gap as a share of the limit, average and worst of ten seeds, and how many disagree: losses, time, knocked out");
        var lines = new string[fights.Length * 2];
        Parallel.For(0, fights.Length, i =>
        {
            var (a, menA, b, menB) = fights[i]; int fallen = Math.Min(menA, menB) * 6 / 10;
            var ours = new[] { Units(a, menA, b, menB, fallen, Known), Units(a, menA, b, menB, fallen, Told) };
            var gaps = new[] { new List<double[]>(), new List<double[]>() };
            foreach (int seed in seeds)
            {
                var real = ManByMan.Fight(a, menA, b, menB, fallen, menA > 100 ? 40 : 300, seed);
                gaps[0].Add(Gaps(real, real.knockedOut, ours[0], fallen)); gaps[1].Add(Gaps(real, real.alive, ours[1], fallen));
            }
            for (int t = 0; t < 2; t++)
                lines[t * fights.Length + i] = $"{(t == 0 ? "ours" : "published"),-11}{$"{menA} {a.Name}, {menB} {b.Name}",-36}" + string.Join("", Enumerable.Range(0, 3).Select(k => $"{gaps[t].Average(g => g[k]),8:0.00} to {gaps[t].Max(g => g[k]):0.00}")) + $"{gaps[t].Count(g => g.Max() > 1),6} of {seeds.Length}";
        });
        foreach (string line in lines) Console.WriteLine(line);
    }

    static (double seconds, double lostA, double lostB, double knockedOut) Units(Kind a, int menA, Kind b, int menB, int fallen, ConcurrentDictionary<(string, string), Blows> from)
    {
        Side One(Kind k, int men, Who who) { var s = new Side { Who = who }; s.Groups.Add(new Group { Id = k.Name, PartyId = who.ToString(), Troop = k.Troop, Men = men }); return s; }
        Side x = One(a, menA, Who.Defender), y = One(b, menB, Who.Attacker);
        double seconds = 0, knocked = 0, lostA = 0, lostB = 0; var blows = new Measured { From = from };
        while (seconds < 2000 && menA + menB - x.Men - y.Men < fallen)
        {
            var at = new Situation();
            Exchange onY = BattleRules.Strike(x, y, at, blows), onX = BattleRules.Strike(y, x, at, blows);
            double menX = x.Men, menY = y.Men, before = menA + menB - menX - menY;
            BattleRules.Apply(y, onY); BattleRules.Apply(x, onX);
            // Man by man it ends with the last man who has to fall, so of our last round only the part until then counts.
            double fell = menX + menY - x.Men - y.Men, part = before + fell > fallen ? (fallen - before) / fell : 1;
            lostA += (menX - x.Men) * part; lostB += (menY - y.Men) * part;
            knocked += (onX.SparedOf(0) + onY.SparedOf(0)) * part; seconds += T.RoundSeconds * part;
        }
        return (seconds, lostA, lostB, knocked / Math.Max(1e-9, lostA + lostB));
    }
}
