// Bursts: what a few quick blows cost the man who strikes them, and what they do to a guard that only holds.
using System;
using System.Linq;
using OverhaulCombat;

static class BurstTests
{
    static readonly Weapon Dagger = new Weapon(0.62f, 0.54f, 0.21f), Sword = new Weapon(1.50f, 1.01f, 0.38f), GreatAxe = new Weapon(1.50f, 1.14f, 0.75f, twoHanded: true),
        Hammer = new Weapon(2.07f, 1.03f, 0.56f, twoHanded: true), Spear = new Weapon(1.90f, 1.79f, 0.27f, twoHanded: true), Shield = new Weapon(4f, 0.8f, 0.5f, shield: true);

    /// <summary>One man strikes, the other holds his guard up and does nothing else. Both fresh, skill 150.</summary>
    /// <returns>The blow that breaks the guard, 0 when none of twelve does.</returns>
    static int Burst(Weapon attack, float speed, Weapon guard, float every, Action<int, float, float, float> each = null, float from = 100f)
    {
        Breath striker = new Breath(true, 100), holder = new Breath(true, 100);
        if (from < 100f) striker.Spend(100f - from, 0f);
        var wear = new GuardWear();
        for (int n = 1; n <= 12; n++)
        {
            float now = n * every;
            striker.Spend(Swings.Cost(attack, false), now);
            striker.Read(now, out float left, out _, out _);
            holder.Read(now, out _, out _, out float tired);
            float pace = Swings.Speed(Swings.InSteps(left)), strain = Blocking.Strain(attack, speed * Swings.Strength(Swings.InSteps(left)), false, guard, 150, Exhaustion.Guard(tired));
            bool breaks = strain > Tuning.GuardLimit || wear.Takes(1, strain, guard.Shield, now);
            each?.Invoke(n, left, pace, breaks ? 1f : wear.At(now));
            if (breaks) return n;
            holder.Met(Defence.Blocked, strain, now);
        }
        return 0;
    }

    public static void Run(Action<string, bool> check)
    {
        Console.WriteLine();
        Console.WriteLine("Blows in a row, one each 1.5 s, fresh: breath left / speed / wear of an equal man's guard");
        foreach (var (name, weapon, speed) in new[] { ("dagger", Dagger, 24.8f), ("sword", Sword, 25.3f), ("great axe", GreatAxe, 18.2f) })
        {
            Console.Write("  " + name.PadRight(10));
            Burst(weapon, speed, weapon, 1.5f, (n, left, pace, wear) => Console.Write($"{left,3:0} {pace:0.00} {(wear >= 1 ? "BROKEN" : wear.ToString("0.00"))} | "));
            Console.WriteLine();
        }
        foreach (var (name, weapon, stab) in new[] { ("dagger", Dagger, false), ("sword", Sword, false), ("great axe", GreatAxe, false), ("hammer", Hammer, false), ("spear stab", Spear, true) })
        {
            float cost = Swings.Cost(weapon, stab);
            Console.Write($"  {name,-10} costs {cost:0.0}, {Swings.Good(100, cost)} good blows; breath and speed after 1, 2, 3...:");
            for (int n = 1; n <= 8; n++) { float left = Math.Max(0, 100 - n * cost); Console.Write($"  {left:0} {Swings.Speed(Swings.InSteps(left)):0.00}"); }
            Console.WriteLine();
        }

        foreach (float every in new[] { 1.1f, 1.5f, 1.9f })
        {
            int equal = Burst(Sword, 25.3f, Sword, every);
            check($"sword on sword, a blow each {every} s: the guard breaks at blow {equal}", equal == 3 || equal == 4);
        }
        int axe = Burst(GreatAxe, 18.2f, GreatAxe, 1.5f), dagger = Burst(Dagger, 24.8f, Dagger, 1.5f), light = Burst(Dagger, 24.8f, Sword, 1.5f), heavy = Burst(GreatAxe, 18.2f, Sword, 1.5f), shield = Burst(Sword, 25.3f, Shield, 1.5f);
        check($"a great axe breaks an equal guard at {axe}, and a sword's at {heavy}", axe >= 3 && axe <= 4 && heavy <= 3);
        check($"daggers need more: {dagger} on a dagger, {light} on a sword", dagger > 3 && light > 4);
        check($"a hammer goes through a sword at once", Burst(Hammer, 23.7f, Sword, 1.5f) == 1);
        check($"a shield lasts clearly longer: {shield}", shield >= 7 || shield == 0);
        check("with a long pause between blows a guard never breaks", Burst(Sword, 25.3f, Sword, 5f) == 0);
        check("a tired man needs at least as many", Burst(Sword, 25.3f, Sword, 1.5f, from: 30f) >= Burst(Sword, 25.3f, Sword, 1.5f));

        // ---- The wear itself ----
        var w = new GuardWear();
        w.Takes(1, 0.8f, false, 0f); w.Takes(1, 0.8f, false, 1f);
        float worn = w.At(1f);
        check("it stays through a burst, then goes", w.At(1f + Choices.WearRests) == worn && w.At(1f + Choices.WearRests + 0.5f) < worn && w.At(1f + Choices.WearRests + 1f / Tuning.WearRecovers) == 0f);
        w.Parried(1.2f);
        check("a parry takes most of it away", Math.Abs(w.At(1.2f) - worn * Tuning.WearAfterParry) < 0.001f);
        check("a clock that starts again leaves no wear", w.At(0f) == 0f);
        var gives = new GuardWear();
        gives.Takes(1, 0.5f, false, 0f); gives.Takes(1, 0.5f, false, 1f);
        bool early = gives.AboutToBreak(1f);
        gives.Takes(1, 0.5f, false, 2f);
        check("he is warned before the blow that breaks it", !early && gives.AboutToBreak(2f) && gives.Takes(1, 0.5f, false, 3f));
        check("broken: for a moment nothing he holds up counts, then it is fresh", gives.Broken(3.1f) && !gives.Broken(3.1f + Choices.BrokenOpens) && gives.At(3.1f) == 0f && !gives.AboutToBreak(3.1f));
        int By(int men, float every)
        {
            var guard = new GuardWear();
            for (int n = 1; n <= 40; n++) if (guard.Takes(n % men, 0.84f, false, n * every / men)) return n;
            return 0;
        }
        float one = By(1, 1.5f) * 1.5f, two = By(2, 1.5f) * 0.75f, three = By(3, 1.5f) * 0.5f;
        check($"one man breaks it after {one:0.0} s, two who take turns after {two:0.0}, three after {three:0.0}", two >= one * 0.8f && three >= one * 0.5f);
        check("switched off, nothing wears", Off());
        int broke = 0;
        for (int round = 0; round < 200; round++)
        {
            var shared = new GuardWear();
            System.Threading.Tasks.Parallel.For(0, 4, _ => { if (shared.Takes(1, 0.84f, false, 1f)) System.Threading.Interlocked.Increment(ref broke); });
        }
        check($"of four blows landing at once one breaks it, whatever the thread: {broke}", broke == 200);

        // ---- Speed and breath ----
        bool falls = true;
        for (int left = 10; left <= 100; left += 10) falls &= Swings.Speed(left) > Swings.Speed(left - 10) && Swings.Force(left) > Swings.Force(left - 10);
        for (int left = 10; left <= 100; left += 10) falls &= Swings.Strength(left) > Swings.Strength(left - 10) && Swings.Drag(left) < Swings.Drag(left - 10);
        check("speed and force fall steadily with the breath", falls && Swings.Speed(100) == 1f && Swings.Force(100) == 1f && Math.Abs(Swings.Speed(0) - Choices.SwingTired) < 0.001f && Math.Abs(Swings.Force(0) - 0.5625f) < 0.001f);
        check("three or four good blows from fresh with a sword, more with a dagger, fewer with a hammer", Good(Sword) >= 3 && Good(Sword) <= 4 && Good(Dagger) > Good(Sword) && Good(Hammer) < Good(Sword) && Good(Hammer) >= 2);
        check("tiredness costs more before and after a swing than in it", Swings.Drag(0) - 1f > 2f * (1f - Swings.Speed(0)) && Swings.Drag(100) == 1f);
        check($"a fresh swing is 20 to 30% quicker, a light one more than a heavy one: sword {Swings.Quick(Sword, 150):0.00}, great axe {Swings.Quick(GreatAxe, 150):0.00}, hammer {Swings.Quick(Hammer, 150):0.00}",
            new[] { Dagger, Sword, GreatAxe, Hammer }.All(one => Swings.Quick(one, 150) >= 1.199f && Swings.Quick(one, 150) <= 1.301f) && Swings.Quick(Dagger, 150) > Swings.Quick(GreatAxe, 150));
        check("skill changes the swing itself only a little", Swings.Quick(Sword, 300) / Swings.Quick(Sword, 0) > 1.05f && Swings.Quick(Sword, 300) / Swings.Quick(Sword, 0) < 1.12f);
        check("a faster swing is no harder", Swings.Force(100) == 1f && Swings.Strength(100) == 1f);
        check("the better he is, the more blows he links: " + string.Join(", ", new[] { 0, 100, 200, 300 }.Select(s => Tempo.Links(s))), Tempo.Links(0) == 2 && Tempo.Links(100) == 3 && Tempo.Links(200) == 4 && Tempo.Links(300) == 5);
        foreach (var (what, held) in new[] { ("dagger", Dagger), ("sword", Sword), ("great axe", GreatAxe), ("hammer", Hammer) })
            foreach (int s in new[] { 0, 100, 200, 300 })
            {
                float draw = AttackSpeed.WindUp(held, false, s), run = Swings.Arrives(Swings.Quick(held, s)), after = AttackSpeed.Recovery(held, false, s), spent = draw * Swings.Drag(0) + Swings.Arrives(Swings.Quick(held, s) * Swings.Speed(0));
                Console.WriteLine($"INFO {what} at {s}: wind-up {draw:0.00}, swing to contact {run:0.00}, start to contact {draw + run:0.00} (spent {spent:0.00}), recovery after a hit {after:0.00}, a miss {after * Tuning.RecoverMiss:0.00}");
            }
        check("nobody spent has a good one left", Swings.Good(20, 20) == 0 && Swings.Good(0, 10) == 0);
        bool safe = true;
        foreach (Weapon weapon in new[] { Dagger, Sword, GreatAxe, Hammer })
            for (int from = 10; from <= 100; from += 5)
            {
                float cost = Swings.Cost(weapon, false); int good = Swings.Good(from, cost);
                var man = new Breath(true); man.Spend(100 - from, 0f); var tempo = new Tempo();
                for (int n = 0; n < good; n++) man.Spend(tempo.Strikes(cost, n), n);
                if (good > 0) man.Spend(tempo.Ends(BlowEnding.Missed), good);
                safe &= man.Cap == 100f && (good == 0 || man.Left > 0f);
            }
        check("so many blows never dig into the battle's stamina, also when the last one misses", safe);

        var rested = new Breath(true); for (int n = 0; n < 4; n++) rested.Spend(20f, 1.5f * n);
        rested.Read(4.5f + 5f, out float again, out _, out _);
        check($"five seconds of calm after a whole burst bring him back above 70 breath: {again:0}", again >= 70f);

        // ---- Armour throws it back ----
        check("Damage says armour stopped the edge: it comes back, whatever it hurt", Bounce.Is(new Landing(true, 9f), false, 9f, 1f));
        check("Damage says it didn't: no bounce, however weak a mace's blow", !Bounce.Is(new Landing(false, 1f), true, 1f, 1f) && !Bounce.Is(new Landing(false, 1f), false, 1f, 1f));
        check("nobody says: a cut worth 2 health comes back, a mace never", Bounce.Is(null, false, 2f, 1f) && !Bounce.Is(null, false, 3f, 1f) && !Bounce.Is(null, true, 0f, 1f));
        check("... judged before the difficulty setting: 1 health at a quarter was 4", !Bounce.Is(null, false, 1f, 0.25f) && Bounce.Is(null, false, 1f, 0.5f) && Bounce.Is(null, false, 0f, 0.25f));
        var thrown = new Commitment { Recovery = 0.3f, Bounced = Choices.BounceRecovers };
        check("... and it takes him longer to get over it, but not over a miss", Math.Abs(thrown.RecoversIn(true) - 0.3f - Choices.BounceRecovers) < 0.001f && Math.Abs(thrown.RecoversIn(false) - 0.3f * Tuning.RecoverMiss) < 0.001f);

        // ---- One after another ----
        var row = new Tempo { Skill = 200f };
        float first = row.Strikes(20f, 0f), missed = row.Ends(BlowEnding.Missed), twice = row.Ends(BlowEnding.Missed);
        check("a miss costs half as much again, and only once", first == 20f && Math.Abs(missed - 10f) < 0.001f && twice == 0f);
        row.Strikes(20f, 1f); float blocked = row.Ends(BlowEnding.Blocked); row.Strikes(20f, 2f); float parried = row.Ends(BlowEnding.Parried);
        check("a held guard costs nothing more, a parry as much again", blocked == 0f && Math.Abs(parried - 20f) < 0.001f);
        row.Strikes(20f, 3f); float hit = row.Ends(BlowEnding.Hit);
        check("a hit gives a little back", hit < 0f && hit > -10f);
        check("the fifth in a row costs more and is drawn back longer, and a pause ends that", row.Haste(4f) == 1 && row.Strikes(20f, 4f) > 20f && Tempo.WindUp(1) > 1f && row.Haste(4f + Choices.Pause + 0.1f) == 0);
        for (int n = 5; n < 30; n++) row.Strikes(20f, n);
        check("it doesn't grow without end", row.Haste(30f) == Tuning.HasteMost);
        check("a bow is untouched by melee burst slowdown, and slows when exhausted", Pace.For(false, 50, melee: false).Swing == 1f && Math.Abs(Pace.For(false, 0, melee: false).Swing - Tuning.WindedSwing) < 0.001f);
    }

    static int Good(Weapon weapon) => Swings.Good(100, Swings.Cost(weapon, false));

    static bool Off()
    {
        Choices.GuardWears = 0f;
        var w = new GuardWear(); bool broke = false;
        for (int n = 0; n < 50; n++) broke |= w.Takes(1, 1f, false, n);
        Choices.GuardWears = 1f;
        return !broke;
    }
}
