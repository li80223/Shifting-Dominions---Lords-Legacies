using System;
using System.Linq;
using OverhaulDamage.Rules;

class Fighter
{
    public Func<Armoured> Armour;
    public Attack[] Attacks;
    public float Skill;
}

struct DuelStats
{
    public double MedianSeconds, MedianHitsTaken, CutShare, PierceShare, BluntShare, BledOut, KnockedOut, Unfinished, WithinTwoHits;
}

static class Duels
{
    /// <summary>Seconds between one man's attacks.</summary>
    public const float AttackEvery = 1.6f;
    const float Limit = 600f;
    /// <summary>Chance that the other's guard stops it. Stabs are hard to block (the user's rule); Combat decides the real figure.</summary>
    public static float SwingGuard = 0.5f, StabGuard = 0.25f;
    /// <summary>Share of the hits that meet a man who is open, or null: nobody knows, as without Combat.</summary>
    public static float? OpenShare;
    public static float GuardChance(Attack attack) => attack.Thrust ? StabGuard : SwingGuard;
    static readonly (BodyPart part, double share)[] Aim =
        { (BodyPart.Head, 0.15), (BodyPart.Neck, 0.03), (BodyPart.Chest, 0.27), (BodyPart.Abdomen, 0.15), (BodyPart.Shoulders, 0.13), (BodyPart.Arms, 0.14), (BodyPart.Legs, 0.13) };

    /// <summary>Two equal men trade blows. Guard chance is the same at every tier, so only gear and injuries change the pace.</summary>
    public static DuelStats Run(Fighter kind, int fights, int seed)
    {
        var random = new Random(seed);
        Func<float> roll = () => (float)random.NextDouble();
        var seconds = new double[fights]; var hits = new double[fights];
        var done = new double[3];
        int bled = 0, knocked = 0, unfinished = 0;
        for (int f = 0; f < fights; f++)
        {
            var body = new[] { new BodyState(), new BodyState() };
            var armour = new[] { kind.Armour(), kind.Armour() };
            var health = new[] { 100f, 100f };
            var ready = new[] { roll() * AttackEvery, roll() * AttackEvery };
            var taken = new int[2];
            float time = 0; bool over = false;
            while (!over && time < Limit)
            {
                const float step = 0.1f;
                time += step;
                for (int a = 0; a < 2 && !over; a++)
                {
                    health[a] -= body[a].Pass(step);
                    if (health[a] < 1f) { if (body[a].Collapse()) knocked++; else bled++; over = true; break; }
                    if (body[a].IsHelpless) { ready[a] = AttackEvery; continue; }
                    if ((ready[a] -= step * body[a].ArmStrength) > 0) continue;
                    ready[a] = AttackEvery * (0.8f + 0.4f * roll());
                    int v = 1 - a;
                    Attack attack = kind.Attacks[(int)(roll() * kind.Attacks.Length)];
                    if (!body[v].IsHelpless && roll() < GuardChance(attack) * body[v].ArmStrength) continue;
                    BodyPart part = Pick(roll());
                    Strike strike = attack.At(part, kind.Skill, (0.4f + 0.3f * kind.Skill) / Tuning.AverageResistance);
                    strike.EnergyJ *= 0.5f + 0.5f * roll();
                    if (OpenShare is float share) strike.GapSeek = HitRules.Opening(roll() < share ? 1f : 0f, body[v].IsHelpless);
                    strike.Shaken = body[v].Shaken;
                    HitResult hit = HitRules.Resolve(strike, armour[v][part], 1f, roll);
                    HitRules.Commit(hit);
                    taken[v]++; hits[f] = Math.Max(taken[0], taken[1]);
                    done[(int)strike.Kind] += hit.Damage;
                    body[v].Hit(hit, hit.Damage, hit.KnockDownPower >= 1f, hit.KnockDownSeconds);
                    health[v] -= hit.Damage;
                    if (health[v] < 1f) over = true;
                    else if (body[v].Phase == Phase.Unconscious) { knocked++; over = true; }
                }
            }
            if (!over) unfinished++;
            seconds[f] = time;
        }
        Array.Sort(seconds); Array.Sort(hits);
        double all = done.Sum();
        return new DuelStats
        {
            MedianSeconds = seconds[fights / 2], MedianHitsTaken = hits[fights / 2],
            CutShare = done[0] / all, PierceShare = done[1] / all, BluntShare = done[2] / all,
            BledOut = (double)bled / fights, KnockedOut = (double)knocked / fights, Unfinished = (double)unfinished / fights, WithinTwoHits = hits.Count(h => h <= 2) / (double)fights
        };
    }

    public static BodyPart Pick(double r)
    {
        foreach (var (part, share) in Aim) if ((r -= share) < 0) return part;
        return BodyPart.Chest;
    }
}
