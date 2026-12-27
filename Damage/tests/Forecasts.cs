using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulDamage.Rules;

/// <summary>The guess how many clean hits a man still takes, against the same hits really thrown with dice.</summary>
static class Forecasts
{
    static readonly Forecast Guess = new Forecast();
    static readonly BodyPart[] Parts = Enum.GetValues<BodyPart>();

    static List<ArmourPiece>[] Wear(Func<Armoured> armour, float worn = 0f)
    {
        Armoured on = armour();
        return Parts.Select(p => on[p].Select(piece => { ArmourPiece copy = piece.AsNew(); copy.Wear = copy.WornBefore = worn; return copy; }).ToList()).ToArray();
    }

    static Strike Full(Attack a, float apart, float seek)
    {
        var reach = new Reaching { LengthM = a.Weapon.LengthM, EdgeFromM = a.EdgeFrom, ApartM = apart };
        Strike s = a.Thrust ? a.At(BodyPart.Chest, 130 / 300f) : a.At(BodyPart.Chest, 130 / 300f, impact: reach.SwingSpot());
        s.GapSeek = seek;
        return reach.At(s);
    }

    public static float Hits(Attack a, Func<Armoured> armour, float apart = 0f, float seek = 0f, float health = 100f, float worn = 0f, BodyState body = null) =>
        Guess.Hits(Full(a, apart, seek), Wear(armour, worn), health, body ?? new BodyState());

    /// <summary>Average of the same with dice, up to the forecast's limit.</summary>
    static double Thrown(Attack a, Func<Armoured> armour, float apart, float seek, float health, float worn)
    {
        var random = new Random(4); Func<float> roll = () => (float)random.NextDouble(); double sum = 0; const int Men = 800;
        Strike full = Full(a, apart, seek);
        for (int i = 0; i < Men; i++)
        {
            List<ArmourPiece>[] on = Wear(armour, worn); var body = new BodyState(); float left = health; int n = 0;
            while (n < Forecast.Most && left >= 1f && body.Phase == Phase.Standing)
            {
                n++; Strike s = full; s.Part = Duels.Pick(roll()); s.Shaken = body.Shaken;
                HitResult r = HitRules.Resolve(s, on[(int)s.Part], 1f, roll); HitRules.Commit(r); body.Hit(r, r.Damage, r.KnockDownPower >= 1f, r.KnockDownSeconds); left -= r.Damage;
                if (body.Phase == Phase.Standing) body.Rest(Tuning.ForecastEvery);
            }
            sum += n;
        }
        return sum / Men;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("How many clean hits he still takes: the guess, and with dice in brackets");
        var weapons = new[] { Troops.Cut5, Troops.Stab5, Troops.DaggerStab, Troops.Spear, Troops.Axe, Troops.GreatAxe, Troops.Mace, Troops.Hammer };
        double worst = 1; string where = ""; var all = new List<double>();
        foreach (var (name, armour, seek, apart, health, worn) in new (string, Func<Armoured>, float, float, float, float)[] {
            ("cloth 15", Troops.Infantryman, 0f, 0f, 100f, 0f), ("mail 25", Troops.Swordsman, 0f, 0f, 100f, 0f), ("mail 34 and scale cape", Troops.Sergeant, 0f, 0f, 100f, 0f),
            ("scale 48, ready", Troops.Legionary, Tuning.ReadyGapSeek, 0f, 100f, 0f), ("scale 48, open", Troops.Legionary, Tuning.OpenGapSeek, 0f, 100f, 0f),
            ("scale 48, ready, half dead", Troops.Legionary, Tuning.ReadyGapSeek, 0f, 50f, 0f), ("scale 48, ready, worn 60%", Troops.Legionary, Tuning.ReadyGapSeek, 0f, 100f, 0.6f),
            ("cloth 15 at 1.15 m", Troops.Infantryman, 0f, 1.15f, 100f, 0f), ("mail 25 at 1.15 m", Troops.Swordsman, 0f, 1.15f, 100f, 0f), ("scale 48, ready, 1.15 m", Troops.Legionary, Tuning.ReadyGapSeek, 1.15f, 100f, 0f) })
        {
            string line = $"      {name,-28}";
            foreach (Attack a in weapons)
            {
                float guess = Hits(a, armour, apart, seek, health, worn); double thrown = Thrown(a, armour, apart, seek, health, worn);
                line += $" {a.Name.Replace("tier 5 ", "").Replace("two-handed", "2h").Replace("one-handed", "1h").Replace("sergeant's ", "")} {guess:0.0} ({thrown:0.0}),";
                double off = Math.Max(guess / thrown, thrown / guess); all.Add(off);
                if (off > worst) { worst = off; where = $"{a.Name} on {name}"; }
            }
            Console.WriteLine(line.TrimEnd(','));
        }
        all.Sort();
        Console.WriteLine($"      off by a factor of {all[all.Count / 2]:0.00} in the middle, {all[all.Count * 9 / 10]:0.00} for nine of ten, {worst:0.00} at worst ({where})");
        check(all[all.Count / 2] < 1.15 && all[all.Count * 9 / 10] < 1.35 && worst < 1.7, "the guess agrees with the dice");

        List<ArmourPiece>[] on = Wear(Troops.Legionary, 0.2f); Strike axe = Full(Troops.GreatAxe, 0f, Tuning.ReadyGapSeek); var fresh = new BodyState();
        float first = Guess.Hits(in axe, on, 100f, fresh), second = Guess.Hits(in axe, on, 100f, fresh);
        check(first == second && on.All(p => p.All(x => x.Wear == 0.2f)) && fresh.Phase == Phase.Standing && fresh.Shaken == 0f, "asking changes nothing, and the same question has the same answer");
        BodyState down = new BodyState(); down.Hit(new HitResult { Part = BodyPart.Head, Kind = DamageKind.Blunt, Blow = 70f }, 5f, true, 5f);
        check(Hits(Troops.Cut5, Troops.Infantryman, body: down) < 1.3f, "a man on the ground takes one more");
        BodyState shaken = new BodyState(); shaken.Hit(new HitResult { Part = BodyPart.Chest, Kind = DamageKind.Blunt, Blow = 150f }, 1f, false, 0f);
        check(Hits(Troops.Mace, Troops.Legionary, body: shaken) < 0.8f * Hits(Troops.Mace, Troops.Legionary), "one who is still shaken by blows takes fewer from a mace");
        check(Hits(Troops.GreatAxe, Troops.Swordsman, 1.15f) > 4f * Hits(Troops.GreatAxe, Troops.Swordsman, 1.6f), "close in, a great axe needs many more");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Guess.Hits(in axe, on, 100f, fresh);
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        check(made == 0, $"no garbage ({made} bytes in 1,000 questions)");
        foreach (var (name, a, armour) in new (string, Attack, Func<Armoured>)[] { ("sword on scale", Troops.Cut5, Troops.Legionary), ("sword on mail and scale cape", Troops.Cut5, Troops.Sergeant), ("mace on scale", Troops.Mace, Troops.Legionary), ("sword on cloth", Troops.Cut5, Troops.Infantryman) })
        {
            on = Wear(armour); Strike s = Full(a, 0f, Tuning.ReadyGapSeek);
            var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5000; i++) Guess.Hits(in s, on, 100f, fresh);
            Console.WriteLine($"      {name}: {clock.Elapsed.TotalMilliseconds / 5:0.0} microseconds");
        }
    }
}
