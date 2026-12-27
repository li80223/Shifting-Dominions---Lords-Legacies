// Breath and the stamina for a battle: what effort costs, what comes back, and how a few minutes of fighting go.
using System;
using OverhaulCombat;

static class ExhaustionTests
{
    /// <summary>Rounds of fighting with a pause after each.</summary>
    /// <param name="swing">Seconds from one attack to the next.</param>
    /// <param name="block">Seconds from one blocked blow to the next.</param>
    static (Breath Breath, float[] Left, float[] Cap, float Exhausted) Fight(float fights, float pauses, float swing, float block, float minutes = 4, float athletics = 100)
    {
        var breath = new Breath(true, athletics);
        int seconds = (int)(minutes * 60), n = seconds / 30;
        float[] left = new float[n], cap = new float[n];
        float nextSwing = 0, nextBlock = 1, tiredFor = 0, sum = 0; int ticks = 0;
        for (int i = 1; i <= seconds * 20; i++)
        {
            float now = i / 20f, round = now % (fights + pauses);
            if (round < fights)
            {
                if (now >= nextSwing) { breath.Spend(20f, now); nextSwing = now + swing; }
                if (now >= nextBlock) { breath.Met(Defence.Blocked, 1f, now); nextBlock = now + block; }
            }
            breath.Read(now, out float l, out float c, out float t);
            sum += l; ticks++;
            if (t > 0.5f) tiredFor += 0.05f;
            if (i % 600 == 0) { left[i / 600 - 1] = sum / ticks; cap[i / 600 - 1] = c; sum = 0; ticks = 0; }
        }
        return (breath, left, cap, tiredFor / seconds);
    }

    public static void Run(Action<string, bool> check)
    {
        Console.WriteLine();
        Console.WriteLine("Exhaustion: average breath / battle stamina at the end of each half minute");
        void Near(string what, float got, float wanted, float by) => check($"{what}: {got:0.00}, about {wanted:0.00}", Math.Abs(got - wanted) <= by);

        var hard = Fight(12, 2, 1.2f, 2.5f);
        var normal = Fight(4, 5, 1.5f, 3.5f);
        var careful = Fight(3, 6, 1.8f, 3.5f);
        void Row(string name, (Breath, float[] Left, float[] Cap, float Exhausted) f)
        {
            Console.Write("  " + name.PadRight(9));
            for (int i = 0; i < f.Left.Length; i++) Console.Write($"{f.Left[i],5:0}/{f.Cap[i]:0}".PadRight(9));
            Console.WriteLine($"  badly exhausted {f.Exhausted:0%} of the time");
        }
        Row("hard", hard); Row("normal", normal); Row("careful", careful);
        check("a hard fighter is exhausted within a minute, and has used up his battle", hard.Left[1] < Tuning.ExhaustedFrom && hard.Cap[1] == Tuning.CapLeast);
        check("one who strikes bursts and rests in between keeps his battle", normal.Cap[7] == 100 && normal.Exhausted < 0.25f);
        check("so does a careful one, and he is never badly exhausted", careful.Cap[7] == 100 && careful.Exhausted == 0);

        // ---- The two pools ----
        var fresh = new Breath(true); fresh.Spend(20, 0);
        check("an effort costs its own amount of breath, not the wear as well", fresh.Left == 80);
        fresh.Spend(80, 0);
        fresh.Digs(out _, out float dug);
        check("effort that he has the breath for costs nothing of the battle, down to the last bit", fresh.Left == 0 && fresh.Cap == 100 && dug == 0);
        var short5 = new Breath(true); short5.Spend(95, 0); short5.Spend(20, 1);
        short5.Digs(out float when, out dug);
        Near("a swing of 20 with 5 left takes the 15 that were missing", Tuning.BreathFull - short5.Cap, 15 * Choices.DebtCosts, 0.001f);
        check("... and it is known when and how much", when == 1 && Math.Abs(dug - 15 * Choices.DebtCosts) < 0.001f);
        var spent = new Breath(true); spent.Spend(100, 0); float before = spent.Cap; spent.Spend(20, 0);
        Near("without any breath all of it comes out of the battle", before - spent.Cap, 20 * Choices.DebtCosts, 0.001f);
        check("nothing is refused: he is empty, not winded", spent.Left == 0 && !spent.Winded && spent.Tired == 1);
        spent.Read(30, out float back, out float cap, out _);
        check("breath comes back only as far as the battle's stamina", back == cap && cap < 100);
        var worn = new Breath(true); for (int i = 0; i < 200; i++) worn.Spend(20, i * 0.1f);
        Near("stamina has a floor", worn.Cap, Tuning.CapLeast, 0.001f);
        worn.Read(28, out _, out _, out float after);
        check("... from which a rest still clears him", after == 0);
        worn.Read(3000, out _, out cap, out _);
        Near("out of the fighting half of the loss comes back, and no more", cap, Tuning.CapLeast + (100 - Tuning.CapLeast) * Tuning.CapReturns, 0.001f);
        var pressed = new Breath(true); pressed.Spend(130, 0); before = pressed.Cap;
        for (int i = 1; i <= 60; i++) pressed.Contact(i);
        check("not while an enemy is at him", pressed.Cap == before);
        Choices.StaminaReturns = false;
        pressed.Read(600, out _, out cap, out _);
        check("not at all when that is switched off", cap == before);
        Choices.StaminaReturns = true;
        var parries = new Breath(true); parries.Spend(100, 0); before = parries.Cap; parries.Met(Defence.Parried, 0, 0.1f);
        check("a parry gives breath and costs nothing, also when he has none", parries.Left == Tuning.ParryGain && parries.Cap == before);
        var held = new Breath(true); held.Spend(97, 0); held.Met(Defence.Blocked, 1f, 0);
        Near("a block without the breath for it digs in the same way", 100 - held.Cap, (Tuning.BlockCost - 3) * Choices.DebtCosts, 0.001f);

        // ---- Asked rarely or often, the same comes out ----
        Breath a = new Breath(true, 150), b = new Breath(true, 150);
        var chance = new Random(3); float now = 0, most = 0; bool sound = true;
        for (int n = 0; n < 3000; n++)
        {
            float next = now + (float)chance.NextDouble() * (n % 50 == 0 ? 40 : 2);
            for (float t = now; t < next; t += 0.1f) a.Read(t, out _, out _, out _);
            now = next;
            float effort = chance.Next(30);
            a.Spend(effort, now); b.Spend(effort, now);
            a.Read(now, out float al, out float ac, out float at); b.Read(now, out float bl, out float bc, out _);
            most = Math.Max(most, Math.Max(Math.Abs(al - bl), Math.Abs(ac - bc)));
            sound &= al >= 0 && al <= ac && ac >= Tuning.CapLeast - 0.001f && ac <= 100 && at >= 0 && at <= 1;
        }
        check($"recovery doesn't depend on how often it is asked for (at most {most:0.000} apart)", most < 0.1f);
        check("breath stays between nothing and the stamina, whatever happens", sound);
        var odd = new Breath(true); odd.Spend(float.NaN, 1); odd.Spend(10, 5); odd.Spend(10, 2); odd.Read(3, out float l, out _, out _);
        check("odd numbers and a clock that jumps back do no harm", l > 70 && l <= 100);

        // ---- What it does ----
        check("not exhausted: nothing changes", Pace.For(false, 100).IsNormal && Pace.For(false, 70).Guard == 1 && Exhaustion.Guard(0) == 1 && Exhaustion.Timing(0) == 1 && Exhaustion.Recovery(0) == 1 && Exhaustion.Shake(0) == 1);
        check("exhausted: slower and weaker as when winded", Pace.For(false, 0).Same(new Pace(1, Choices.SwingTired, Tuning.WindedGuardSpeed)) && Math.Abs(Exhaustion.Guard(1) - Tuning.WindedGuard) < 1e-6);
        check("he still sprints, a little faster than he runs", Pace.For(true, 0).Move > 1.05f && Pace.For(true, 0).Move < 1.15f);
        bool smooth = true;
        for (float x = 100; x > 0; x -= 0.5f) smooth &= Exhaustion.Of(x - 0.5f) >= Exhaustion.Of(x) && Exhaustion.Of(x - 0.5f) - Exhaustion.Of(x) < 0.02f;
        check("it comes on bit by bit", smooth && Exhaustion.Of(Tuning.ExhaustedFrom) == 0 && Exhaustion.Of(0) == 1);
        check("a man's pace changes in quarters", Exhaustion.InSteps(0.1f) == 0 && Exhaustion.InSteps(0.4f) == 0.5f && Exhaustion.InSteps(1) == 1);
        var archer = new Shooter { Skill = 150, Fitness = 1 }; float calm = Aim.Spread(archer); archer.Tired = 0.5f;
        Near("half exhausted, a bowman shakes this much more", Aim.Spread(archer) / calm, 1.5f, 0.01f);
        var press = new Parry(); press.Press(1);
        check("an exhausted man has less time to parry", press.Covers(1.18f, 0) && !press.Take(1.18f, 0, Exhaustion.Timing(1)) && press.Missed(1.18f, 0, Exhaustion.Timing(1)));

        Soldiers(check, Near);
    }

    static void Soldiers(Action<string, bool> check, Action<string, float, float, float> near)
    {
        Console.WriteLine();
        Console.WriteLine("Soldiers' parries: chance / mistimed / seconds to react, fresh and exhausted");
        foreach (int skill in new[] { 0, 50, 100, 150, 200, 300 })
        {
            string Of(float tired) => $"{SoldierGuard.ParryChance(skill, tired):0%} / {SoldierGuard.MistimeChance(skill, tired):0%} / {SoldierGuard.Reaction(skill, tired):0.00}";
            Console.WriteLine($"  skill {skill,3}   {Of(0),-22} {Of(1)}");
        }
        (float Parries, float Mistimed) Count(float skill, float tired, float seen)
        {
            int parried = 0, mistimed = 0; const int N = 20000;
            for (int i = 0; i < N; i++)
            {
                ParryTry got = SoldierGuard.Try(GuardSpeed.Roll(i % 97, i % 89 + 200, i * 0.37f), skill, tired, seen);
                if (got == ParryTry.Parries) parried++; else if (got == ParryTry.Mistimed) mistimed++;
            }
            return (parried / (float)N, mistimed / (float)N);
        }
        near("a recruit parries this often", Count(30, 0, 1).Parries, 0.10f, 0.01f);
        near("a master", Count(300, 0, 1).Parries, 0.55f, 0.01f);
        near("... and exhausted", Count(300, 1, 1).Parries, 0.385f, 0.01f);
        check("a recruit is wrong more often than a master", Count(30, 0, 1).Mistimed > Count(300, 0, 1).Mistimed * 2);
        check("nobody parries what he had no time to see", Count(300, 0, 0.15f) == (0, 0) && Count(0, 0, 0.3f) == (0, 0) && Count(300, 0, 0.3f).Parries > 0.5f);
        check("an odd time is no time", SoldierGuard.Try(0, 300, 0, float.NaN) == ParryTry.None && SoldierGuard.Try(0, 300, 0, float.PositiveInfinity) == ParryTry.Parries);

        const float Never = float.NegativeInfinity;
        check("a man who does nothing isn't open", Opening.Seconds(Never, Never, Never, Never, 5) == 0);
        near("the longest of what holds him counts", Opening.Seconds(5.2f, 5.35f, 5.1f, 5.3f, 5), 0.35f, 0.001f);
        check("never for longer than the limit", Opening.Seconds(500, Never, Never, Never, 5) == Tuning.OpenMost);

        var turns = new Turns(); var seen = new int[600]; int least = 999, most = 0;
        for (int tick = 0; tick < 600; tick++)
        {
            int due = turns.Due(600, 1 / 60f, Tuning.LookEvery);
            if (tick > 0) { least = Math.Min(least, due); most = Math.Max(most, due); }
            while (due-- > 0) seen[turns.Next(600)]++;
        }
        Array.Sort(seen);
        check($"600 men are each looked at about 20 times in 10 s, {least} to {most} in a tick", seen[0] >= 19 && seen[599] <= 21 && most <= 21);
        check("a long pause doesn't look at anyone twice", turns.Due(600, 60, Tuning.LookEvery) == 600 && turns.Due(0, 1, 0.5f) == 0);
        for (int i = 0; i < 700; i++) turns.Next(600);
        check("nor does it go wrong when men fall", turns.Next(3) < 3);
    }
}
