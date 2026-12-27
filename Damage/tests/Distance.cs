using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulDamage.Rules;

/// <summary>A man with one weapon, for fights in which distance counts.</summary>
class Armed
{
    public string Name;
    public Attack[] Attacks;
    /// <summary>Metres between the two men at which he likes to fight.</summary>
    public float Likes;
}

/// <summary>
/// A simple picture of distance: how far apart the two men stand decides where a swing lands and whether a stab has room.
/// Real contact points come from the game's animations; these figures only serve to compare weapons.
/// </summary>
static class Distance
{
    /// <summary>The swinging hand is this far in front of the attacker and to his side; how far a stab carries the hand; the victim's chest is this far in front of his middle.</summary>
    const float SwingHand = 0.5f, SwingSide = 0.35f, StabHand = 0.6f, Chest = 0.2f;
    /// <summary>As close as two enemies get in the game: in 209 logged hits never nearer than 1.11 m, middle to middle.</summary>
    public const float Touching = 1.11f;
    /// <summary>Nearer than the engine lets enemies come: only to see that the rule itself goes on.</summary>
    public const float Hold = 0.5f;
    public const float Inside = 1.15f, Normal = 1.5f, Far = 2.2f;

    static readonly Random Dice = new Random(5);

    // Medians of the game's weapons (Combat's figures), with edges and damage factors from the crafting pieces.
    static Weapon W(float kg, float m, float balance) => new Weapon(kg, m, balance);
    static Attack Cut(Weapon w, float speed, float factor, float edge, float joules) => new Attack { Kind = DamageKind.Cut, Weapon = w, Speed = speed, Factor = factor, EdgeFrom = w.LengthM - edge, Joules = joules };
    static Attack Hit(Weapon w, float speed, float factor, float head, float joules) => new Attack { Kind = DamageKind.Blunt, Weapon = w, Speed = speed, Factor = factor, EdgeFrom = w.LengthM - head, Joules = joules };
    static Attack Stab(Weapon w, float speed, float factor, bool twoHands = false) => new Attack { Kind = DamageKind.Pierce, Thrust = true, TwoHands = twoHands, Weapon = w, Speed = speed, Factor = factor };
    static Armed Man(string name, params Attack[] attacks)
    {
        var man = new Armed { Name = name, Attacks = attacks };
        man.Likes = Enumerable.Range(0, 55).Select(i => Touching + i * 0.05f).OrderByDescending(d => Worth(man, d, Troops.Infantryman) + 0.3f * d).First();
        return man;
    }
    static readonly Weapon DaggerW = W(0.62f, 0.54f, 0.21f), SwordW = W(1.5f, 1.01f, 0.38f), AxeW = W(1.06f, 0.66f, 0.85f), MaceW = W(1.87f, 0.66f, 0.57f),
        LongswordW = W(1.63f, 1.09f, 0.39f), GreatAxeW = W(1.5f, 1.14f, 0.75f), SpearW = W(1.9f, 1.79f, 0.27f), LanceW = W(2.2f, 2.8f, 0.45f);
    public static readonly Armed Dagger = Man("dagger", Cut(DaggerW, 122, 2.4f, 0.44f, 105), Stab(DaggerW, 98, 3.6f));
    public static readonly Armed Sword = Man("sword", Cut(SwordW, 89, 3.8f, 0.91f, 250), Stab(SwordW, 90, 2.7f));
    public static readonly Armed Axe = Man("axe", Cut(AxeW, 94, 3.5f, 0.12f, 235));
    public static readonly Armed Mace = Man("mace", Hit(MaceW, 88, 2.97f, 0.17f, 300));
    public static readonly Armed Longsword = Man("longsword", Cut(LongswordW, 85, 3.85f, 0.93f, 402), Stab(LongswordW, 90, 2.75f, true));
    public static readonly Armed GreatAxe = Man("great axe", Cut(GreatAxeW, 60, 3.3f, 0.23f, 430));
    // In one hand, with room for a shield. In both it hits a quarter harder.
    public static readonly Armed Spear = Man("spear", Stab(SpearW, 84, 2.4f)), LongSpear = Man("spear in both hands", Stab(SpearW, 84, 2.4f, true));
    public static readonly Armed Lance = Man("lance", Stab(LanceW, 80, 2.4f, true));
    public static readonly Armed[] All = { Dagger, Sword, Axe, Mace, Longsword, GreatAxe, Spear, Lance };

    /// <summary>The hit this attack makes with the two men this far apart; null when it can't reach.</summary>
    public static Strike? At(Attack a, float metres, BodyPart part, float skill = 0.3f)
    {
        float room = metres - Chest;
        var where = new Contact { LengthM = a.Weapon.LengthM, EdgeFromM = a.EdgeFrom, RoomM = room, ApartM = metres };
        Strike s;
        if (a.Thrust)
        {
            if (room > a.Weapon.LengthM + StabHand) return null;
            s = a.At(part, skill);
            where.AlongM = a.Weapon.LengthM; where.Point = Reach.Near(metres) == 0f || Reach.ThrustBite(room, a.Weapon.LengthM) > Tuning.ThrustLeastBite;
            if (!where.Point) s.EnergyJ *= 0.15f;   // the game's NonTipThrustHitDamageMultiplier
        }
        else
        {
            where.AlongM = (float)Math.Sqrt(Math.Pow(Math.Max(0f, room - SwingHand), 2) + SwingSide * SwingSide);
            if (where.AlongM > a.Weapon.LengthM) return null;
            s = a.At(part, skill, impact: Math.Min(0.93f, where.AlongM / a.Weapon.LengthM));
        }
        Reach.Settle(ref s, in where);
        return s;
    }

    /// <summary>Average damage of his best attack to the chest at this distance.</summary>
    public static float Worth(Armed man, float metres, Func<Armoured> armour) => man.Attacks.Max(a => Average(a, metres, armour));

    public static float Average(Attack a, float metres, Func<Armoured> armour)
    {
        if (!(At(a, metres, BodyPart.Chest) is Strike s)) return 0f;
        float sum = 0;
        for (int i = 0; i < 300; i++) sum += HitRules.Resolve(s, armour()[BodyPart.Chest], 1f, () => (float)Dice.NextDouble()).Damage;
        return sum / 300;
    }

    // ---- Two men who move ----

    /// <summary>Metres per second forwards and backwards, and how far a hit throws a man's advance back.</summary>
    public const float Easy = 1.6f, Hard = 1.2f;
    const float Back = 1.0f, Checked = 0.4f;

    /// <summary>
    /// Share of fights the first man wins. Each tries to stand where his own weapon does best. With <paramref name="fixedAt"/> they
    /// stay that far apart instead.
    /// </summary>
    public static (double wins, double seconds) Fight(Armed first, Armed second, Func<Armoured> armour, int fights = 1500, float? fixedAt = null, float forward = Easy, float skill = 0.3f, int seed = 3)
    {
        var random = new Random(seed);
        Func<float> roll = () => (float)random.NextDouble();
        var men = new[] { first, second };
        // His best attack at each 5 cm, worked out once.
        var best = men.Select(m => Enumerable.Range(0, 80).Select(i => m.Attacks.OrderByDescending(a => Average(a, i * 0.05f, armour)).First()).ToArray()).ToArray();
        double won = 0; var lengths = new List<double>();
        for (int f = 0; f < fights; f++)
        {
            var body = new[] { new BodyState(), new BodyState() }; var worn = new[] { armour(), armour() };
            var health = new[] { 100f, 100f }; var ready = new[] { roll() * Duels.AttackEvery, roll() * Duels.AttackEvery };
            float apart = fixedAt ?? 3.5f, time = 0; int loser = -1;
            while (loser < 0 && time < 600)
            {
                const float step = 0.1f; time += step;
                if (fixedAt == null)
                    for (int a = 0; a < 2; a++)
                    {
                        if (body[a].IsHelpless) continue;
                        float want = men[a].Likes - apart;
                        apart += Math.Max(-forward * step, Math.Min(Back * step, want)) * body[a].LegStrength;
                        apart = Math.Max(Touching, apart);
                    }
                for (int a = 0; a < 2 && loser < 0; a++)
                {
                    health[a] -= body[a].Pass(step);
                    if (health[a] < 1f) { loser = a; break; }
                    if (body[a].IsHelpless) { ready[a] = Duels.AttackEvery; continue; }
                    if ((ready[a] -= step * body[a].ArmStrength) > 0) continue;
                    Attack attack = best[a][Math.Min(79, (int)Math.Round(apart / 0.05f))];
                    BodyPart part = Duels.Pick(roll());
                    if (!(At(attack, apart, part, skill) is Strike strike)) continue;   // waits until he can reach
                    ready[a] = Duels.AttackEvery * (0.8f + 0.4f * roll());
                    int v = 1 - a;
                    if (!body[v].IsHelpless && roll() < Duels.GuardChance(attack) * body[v].ArmStrength) continue;
                    strike.EnergyJ *= 0.5f + 0.5f * roll();
                    strike.Shaken = body[v].Shaken;
                    HitResult hit = HitRules.Resolve(strike, worn[v][part], 1f, roll);
                    HitRules.Commit(hit);
                    body[v].Hit(hit, hit.Damage, hit.KnockDownPower >= 1f, hit.KnockDownSeconds);
                    health[v] -= hit.Damage;
                    if (hit.Staggers && fixedAt == null) apart = Math.Min(Math.Max(apart, men[a].Likes), apart + Checked);
                    if (health[v] < 1f || body[v].Phase == Phase.Unconscious) loser = v;
                }
            }
            if (loser == 1) won++; else if (loser < 0) won += 0.5;
            lengths.Add(time);
        }
        lengths.Sort();
        return (won / fights, lengths[fights / 2]);
    }

    public static void Tables()
    {
        foreach (var (armour, name) in new (Func<Armoured>, string)[] { (Troops.Recruit, "a recruit"), (Troops.Swordsman, "tier 4 mail"), (Troops.Legionary, "tier 5 plate") })
        {
            float[] at = { Touching, Inside, 1.2f, 1.3f, 1.4f, Normal, 1.8f, Far, 2.6f };
            Console.WriteLine($"\nBest attack to the chest of {name}, by metres between the two men\n{"",-12}" + string.Concat(at.Select(d => d.ToString("0.00").PadLeft(9))) + "   likes");
            foreach (Armed m in All) Console.WriteLine($"{m.Name,-12}" + string.Concat(at.Select(d => (m.Attacks.Any(a => At(a, d, BodyPart.Chest) != null) ? Worth(m, d, armour).ToString("0") : "-").PadLeft(9))) + $"   {m.Likes:0.00}");
        }
        foreach (var (d, forward) in new (float?, float)[] { (Inside, 0), (Normal, 0), (Far, 0), (null, Easy), (null, Hard) })
        {
            Console.WriteLine("\nShare of fights won by the row against the column, tier 2 armour, " + (d == null ? $"free to move, closing in at {forward} m/s against 1.0 backwards" : $"held at {d:0.00} m") + $"\n{"",-12}" + string.Concat(All.Select(m => m.Name.PadLeft(11))));
            foreach (Armed a in All) Console.WriteLine($"{a.Name,-12}" + string.Concat(All.Select(b => (a == b ? "" : Reaches(a, d) || Reaches(b, d) ? Fight(a, b, Troops.Infantryman, 600, d, forward).wins.ToString("P0") : "-").PadLeft(11))));
        }
        bool Reaches(Armed m, float? d) => d == null || m.Attacks.Any(a => At(a, d.Value, BodyPart.Chest) != null);
    }
}
