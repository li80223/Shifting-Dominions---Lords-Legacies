using System;
using OverhaulDamage.Rules;

/// <summary>What throws a rider: a light one and a cataphract against the same blows.</summary>
static class UnhorseTests
{
    static void Check(bool ok, string what) => Program.Check(ok, what);

    /// <summary>The game's resistance at this riding skill, without perks.</summary>
    static float Riding(int skill) => 0.4f + skill * 0.001f;
    static readonly float Light = Unhorse.Hold(Riding(80), 8f), Cataphract = Unhorse.Hold(Riding(230), 30f);

    static float Push(Attack a, BodyPart part = BodyPart.Chest, bool winged = false, float closing = -1f)
    {
        var with = new Attack { Kind = a.Kind, Weapon = a.Weapon, Speed = a.Speed, Factor = a.Factor, Impact = a.Impact, Thrust = a.Thrust, TwoHands = a.TwoHands, Missile = a.Missile, Couched = a.Couched, Joules = a.Joules, Closing = closing >= 0f ? closing : a.Closing };
        Strike s = with.At(part);
        return Unhorse.Push(s.EnergyJ, s.MassKg, part, winged);
    }

    public static void Run()
    {
        Console.WriteLine("Riders: what throws them");
        Console.WriteLine($"      it takes {Light:0} to throw a light rider, {Cataphract:0} for a cataphract");
        foreach (Attack a in new[] { Troops.HeavyCrossbow, Troops.Cut2, Troops.Cut5, Troops.Mace, Troops.Spear, Troops.GreatAxe, Troops.Hammer, Troops.Lance })
            Console.WriteLine($"      {a.Name,-20} pushes {Push(a),4:0}: {Push(a) / Light,4:0.00} of what throws a light rider, {Push(a) / Cataphract:0.00} of a cataphract");

        Check(Push(Troops.Lance) > 1.5f * Cataphract, "a couched or braced lance at the gallop throws anybody, with plenty to spare");
        Check(Push(Troops.Lance, closing: 5f) >= Light && Push(Troops.Lance, closing: 5f) < Cataphract, "a rider who only trots into a braced spear: a light one falls, a cataphract keeps his seat");
        // How many blows, one man every 2.5 s or several men together, until he is off. 0 = never.
        int Blows(float push, float hold, float every) { var s = new Seat(); for (int i = 0; i < 40; i++) if (s.Shake(push / hold, i * every)) return i + 1; return 0; }
        float average = Unhorse.Hold(Riding(130), 18f);
        foreach (var (name, push) in new[] { ("sword cut", Push(Troops.Cut5)), ("mace", Push(Troops.Mace)), ("spear by hand", Push(Troops.Spear)), ("winged spear by hand", Push(Troops.Spear, winged: true)), ("two-handed axe", Push(Troops.GreatAxe)), ("two-handed hammer", Push(Troops.Hammer)), ("hook on a halted horse", Unhorse.Hook(0f) + 35f), ("winged spear, he gallops into it", Push(Troops.Spear, winged: true, closing: 10f)), ("couched or braced lance", Push(Troops.Lance)) })
        {
            string Row(float every) => string.Join(", ", System.Linq.Enumerable.Select(new[] { ("light", Light), ("mailed", average), ("cataphract", Cataphract) }, r => $"{r.Item1} {(Blows(push, r.Item2, every) is int n && n > 0 ? n.ToString() : "never")}"));
            Console.WriteLine($"      blows to throw, {name,-33} one man: {Row(2.5f)}; three men: {Row(0.8f)}");
        }
        float hammer = Push(Troops.Hammer);
        Check(hammer < Light && Blows(hammer, Light, 0.8f) == 2 && Blows(hammer, Light, 2.5f) == 3 && Blows(hammer, Cataphract, 2.5f) == 0, "one hammer blow doesn't throw even a light rider; two men at once do it with two, one man needs three without a pause; against a cataphract one man with a hammer never manages");
        Check(Blows(hammer, Cataphract, 0.8f) is int many && many >= 3 && many <= 5, "three men with hammers bring a cataphract down");
        var alone = new Seat(); bool fell = false;
        for (int i = 0; i < 5; i++) fell |= alone.Shake(Push(Troops.Mace) / Cataphract, i * 4f);
        Check(!fell, "one mace alone, a blow every four seconds, never does");
        Check(Blows(Push(Troops.Mace), Cataphract, 0.6f) is int maces && maces >= 4 && maces <= 8, $"several maces around him do, with {maces} blows in quick succession");

        var arrows = new Seat(); fell = false;
        for (int i = 0; i < 100; i++) fell |= arrows.Shake(Push(Troops.HeavyCrossbow) / Light, i * 0.05f) | arrows.Shake(Push(Troops.Cut2) / Light, i * 0.05f);
        Check(!fell && arrows.Shaken(5f) == 0f, "arrows, bolts and light cuts never do, however many");

        float gallop = Push(Troops.Spear, closing: 10f), winged = Push(Troops.Spear, winged: true, closing: 10f);
        Check(Push(Troops.Spear) < 0.7f * Light && winged >= Light && winged < Cataphract, $"a spear by hand hardly moves a standing rider; with wings, against a galloping one, it throws a light rider ({gallop:0} plain, {winged:0} winged)");
        Check(Push(Troops.Hammer, BodyPart.Legs) < 0.5f * Push(Troops.Hammer), "a blow to the leg pushes him less than one to the body");

        Check(Unhorse.Hook(0f) == Tuning.HookPull && Unhorse.Hook(4f) < 0.6f * Tuning.HookPull && Unhorse.Hook(8f) == 0f, "a hook pulls in full on a standing horse, less on a moving one, not at all at the gallop");
        float hook = Unhorse.Hook(0f) + 35f;
        var hooked = new Seat();
        Check(hook >= Light && hook < Cataphract && !hooked.Shake(hook / Cataphract, 0f) && hooked.Shake(hook / Cataphract, 1f), "one hook brings a halted light rider down, a cataphract takes two together");

        float Down(int men, float hold)
        {
            var s = new Seat();
            for (float t = 0f; t < 60f; t += 0.05f) if (s.Drag(men * Unhorse.Drag(0.05f, 0f) / hold, t)) return t;
            return float.PositiveInfinity;
        }
        Check(Down(1, Light) > 3f && Down(1, Light) < 10f && float.IsInfinity(Down(1, Cataphract)) && Down(2, Cataphract) < 8f, $"by hand, one man drags a halted light rider down in {Down(1, Light):0.0} s; a cataphract takes two men {Down(2, Cataphract):0.0} s, and one never manages");
        // What Suffices promises is what comes of it.
        bool agrees = true; int told = 0;
        foreach (float hold in new[] { Light, average, Cataphract })
            for (float strength = 0.3f; strength < 2f; strength += 0.1f)
            {
                var s = new Seat(); bool off = false; float most = 0f;
                for (float t = 0f; t < 90f && !off; t += 0.05f) { off = s.Drag(Unhorse.Drag(0.05f, 0f, strength) / hold, t); most = Math.Max(most, s.Shaken(t)); }
                bool says = Unhorse.Suffices(strength, hold); if (says) told++;
                // Right at the limit it takes for ever.
                agrees &= says == off || Math.Abs(Unhorse.Drag(1f, 0f, strength) * Tuning.SeatHalfLife / (float)Math.Log(2) / hold - 1f) < 0.02f;
            }
        Check(agrees && told > 10 && !Unhorse.Suffices(1f, Cataphract) && Unhorse.Suffices(1f, Light), "whether those who pull are enough is known at once, and is right");
        var held = new Seat(); float one = held.Hands(1, 1f, 0f, true), two = held.Hands(2, 0.8f, 0.1f, true), again = held.Hands(1, 1f, 0.2f, true), asks = held.Hands(3, 0.5f, 0.2f, false), later = held.Hands(1, 1f, 5f, true);
        Check(one == 1f && Math.Abs(two - 1.8f) < 0.001f && Math.Abs(again - 1.8f) < 0.001f && Math.Abs(asks - 2.3f) < 0.001f && later == 1f, "all who pull now count, who only asks isn't remembered, and who let go counts no more");
        Check(Unhorse.Drag(1f, 0f, 50f) == Unhorse.Drag(1f, 0f, Tuning.DragStrongest) && Unhorse.Drag(1f, 0f, -1f) == 0f, "nobody pulls harder than the strongest man");
        Check(Unhorse.Drag(1f, 3f) == 0f, "nobody drags a rider who is moving");

        var rested = new Seat(); rested.Shake(0.8f, 0f);
        Check(Math.Abs(rested.Shaken(Tuning.SeatHalfLife) - 0.4f) < 0.01f && !rested.Falls(0.5f, 6f) && rested.Falls(0.5f, 0.5f) && Math.Abs(rested.Shaken(0f) - 0.8f) < 0.001f, "a shaken rider settles again, and asking doesn't shake him");
        Check(Unhorse.Hold(Riding(200), 10f) > Unhorse.Hold(Riding(100), 10f) && Unhorse.Hold(Riding(100), 30f) > Unhorse.Hold(Riding(100), 10f), "riding and armour both hold him in the saddle");
        Check(Unhorse.Push(0f, 2f, BodyPart.Chest) == 0f && Unhorse.Push(100f, 0f, BodyPart.Chest) == 0f, "no force, no push");
    }
}
