// Archery: how far shots stray, the live arrow, breath, and tables of hits by skill, distance and number of archers.
using System;
using System.Linq;
using OverhaulCombat;

static class AimTests
{
    const float Dt = 1f / 60f;

    static Shooter Man(float skill, Shot shot = Shot.Bow, Footing footing = Footing.Standing, float riding = 0, float fitness = 1, float needed = 0, bool winded = false) =>
        new Shooter { Skill = skill, Shot = shot, Footing = footing, Riding = riding, Fitness = fitness, SkillNeeded = needed, Winded = winded };

    /// <summary>One random number after another, the same on every run.</summary>
    sealed class Dice
    {
        private uint _state = 12345;
        private double Next() { _state ^= _state << 13; _state ^= _state >> 17; _state ^= _state << 5; return (_state + 0.5) / 4294967296.0; }
        public float Gauss() => (float)(Math.Sqrt(-2 * Math.Log(Next())) * Math.Cos(2 * Math.PI * Next()));
    }

    /// <summary>
    /// Arrows one by one at ranks of men, not through the formula. Each man is a plate 0.5 m wide and 1.75 m tall; the arrow comes
    /// down flat enough to reach whoever stands in its way, rank after rank. Aimed at the chest of the middle man in front.
    /// </summary>
    static float Volley(Dice dice, float spread, float metres, int arrows, int files, int ranks, float fileSpacing, float rankSpacing, float fall)
    {
        int hits = 0;
        for (int n = 0; n < arrows; n++)
        {
            float right = dice.Gauss() * spread, up = dice.Gauss() * spread;
            for (int rank = 0; rank < ranks; rank++)
            {
                float behind = rank * rankSpacing, x = right * (metres + behind), y = 0.875f + up * metres - behind * fall;
                if (y < 0) break;
                if (y > 1.75f) continue;
                // Every second rank stands in the gaps of the one before.
                float shifted = x + (rank % 2) * fileSpacing * 0.5f + (files - 1) * 0.5f * fileSpacing;
                int file = (int)Math.Round(shifted / fileSpacing);
                if (file >= 0 && file < files && Math.Abs(shifted - file * fileSpacing) <= 0.25f) { hits++; break; }
            }
        }
        return (float)hits / arrows;
    }

    public static void Run(Action<string, bool> check)
    {
        Console.WriteLine();
        Console.WriteLine("Archery");
        void Near(string what, float actual, float expected, float by) => check($"{what}: {actual:0.000}, meant {expected:0.###}", Math.Abs(actual - expected) <= by);
        float One(float skill, float metres, Shot shot = Shot.Bow) => Shooting.HitChance(Aim.Base(shot, skill), Mark.Man, metres);
        const float Degrees = 180f / (float)Math.PI;

        // ---- The tables in DESIGN.md section 15 ----
        foreach (var (skill, metres, shake) in new[] { (30f, 15f, 1.4f), (100f, 25f, 0.83f), (200f, 45f, 0.46f), (300f, 70f, 0.30f) })
        {
            Near($"skill {skill} hits half the time at {metres} m", One(skill, metres), 0.5f, 0.01f);
            Near("... shaking by, in degrees", Aim.Base(Shot.Bow, skill) * Degrees, shake, 0.02f);
        }
        foreach (var (skill, at20, at50, at100, block) in new[] { (30f, 0.37f, 0.09f, 0.02f, 0.19f), (100f, 0.61f, 0.21f, 0.06f, 0.30f), (200f, 0.88f, 0.45f, 0.18f, 0.44f), (300f, 0.98f, 0.66f, 0.34f, 0.49f) })
        {
            Near($"skill {skill} at 20 m", One(skill, 20), at20, 0.012f);
            Near($"skill {skill} at 50 m", One(skill, 50), at50, 0.012f);
            Near($"skill {skill} at 100 m", One(skill, 100), at100, 0.012f);
            Near($"skill {skill} into a block at 100 m", Shooting.HitChance(Aim.Base(Shot.Bow, skill), Mark.Block, 100), block, 0.012f);
        }
        check("a crossbow is better in unskilled hands", One(100, 40, Shot.Crossbow) > One(100, 40) && One(150, 40, Shot.Crossbow) > One(150, 40));
        check("... and a bow in skilled ones", One(200, 40, Shot.Crossbow) < One(200, 40));
        check("thrown weapons have the shortest reach", One(100, 20, Shot.Thrown) < One(100, 20));

        // ---- What makes it worse ----
        float calm = Aim.Spread(Man(100));
        float Worse(Shooter s) => Aim.Spread(s) / calm;
        Near("walking", Worse(Man(100, footing: Footing.Walking)), 1.5f, 0.001f);
        Near("running", Worse(Man(100, footing: Footing.Running)), 2.5f, 0.001f);
        Near("out of breath", Worse(Man(100, winded: true)), 2f, 0.001f);
        Near("a wounded arm", Worse(Man(100, fitness: 0.5f)), 2f, 0.001f);
        Near("a bow far too heavy", Worse(Man(100, needed: 250)), 1.5f, 0.001f);
        Near("a bow he can manage", Worse(Man(100, needed: 80)), 1f, 0.001f);
        Near("at a gallop", Worse(Man(100, footing: Footing.HorseGallop)), 2.2f, 0.001f);
        Near("... for the best rider", Worse(Man(100, footing: Footing.HorseGallop, riding: 1)), 1.6f, 0.001f);
        check("everything at once stays within bounds", Aim.Spread(Man(0, footing: Footing.Running, fitness: 0, needed: 300, winded: true)) <= Tuning.AimWorst);
        check("throwing on the run is normal", Aim.Spread(Man(100, Shot.Thrown, Footing.Running)) == Aim.Spread(Man(100, Shot.Thrown, Footing.Walking)));
        check("a soldier's figure leaves walking to the game", Aim.SoldierSpread(Man(100, footing: Footing.Running)) == calm);
        check("... and doesn't change with the pace of his horse", Aim.SoldierSpread(Man(100, footing: Footing.HorseGallop)) == Aim.SoldierSpread(Man(100, footing: Footing.HorseStanding)));
        var tiredSoldier = Man(100); tiredSoldier.Tired = 1f;
        Near("... and worsens dynamically as an AI archer tires", Aim.SoldierSpread(tiredSoldier) / calm, 2f, 0.001f);

        // ---- The live arrow ----
        (float Right, float Up, int Turns) Sway(float skill)
        {
            // Many bows, each let go at one moment in the steady time.
            double right = 0, up = 0; int count = 0, turns = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var arrow = new LiveArrow(seed);
                float steady = 0.5f + LiveArrow.SettleTime(skill) + LiveArrow.SteadyTime(Man(skill)) * 0.9f, before = 0, way = 0;
                DrawOutput o = default;
                for (float t = Dt; t < steady; t += Dt)
                {
                    o = arrow.Step(Man(skill), true, false, 0.5f, null, t, Dt);
                    float moved = o.Right - before;
                    if (t < 1f && moved * way < 0) turns++;
                    if (moved != 0) way = moved;
                    before = o.Right;
                }
                right += o.Right * o.Right; up += o.Up * o.Up; count++;
            }
            float is1 = Aim.Base(Shot.Bow, skill);
            return ((float)Math.Sqrt(right / count) / is1, (float)Math.Sqrt(up / count) / is1, turns / 600);
        }
        var clumsy = Sway(30); var master = Sway(300);
        Near("the arrow strays as far as the table says, skill 30", clumsy.Right, 1f, 0.12f);
        Near("... up and down too", clumsy.Up, 1f, 0.12f);
        Near("... and at skill 300", master.Right, 1f, 0.12f);
        check($"a beginner's arrow is jerky, a master's slow ({clumsy.Turns} and {master.Turns} turns in the first second)", clumsy.Turns >= 4 && master.Turns <= 1);

        check("wild while he draws", LiveArrow.Wildness(Man(100), -0.1f) == 2.5f);
        check("steady once settled", LiveArrow.Wildness(Man(100), LiveArrow.SettleTime(100) + 0.1f) == 1f);
        check("wild again when held too long", LiveArrow.Wildness(Man(100), 9f) == 4f);
        check("a crossbow neither settles nor fades", LiveArrow.Wildness(Man(100, Shot.Crossbow), -1f) == 1f && LiveArrow.Wildness(Man(100, Shot.Crossbow), 30f) == 1f);
        check("a javelin doesn't fade", LiveArrow.Wildness(Man(100, Shot.Thrown), 9f) == 1f);

        DrawOutput Loose(float holds, bool early, out Breath breath, out LiveArrow arrow, bool cancel = false, Shot shot = Shot.Bow)
        {
            bool before = Choices.LooseEarly;
            Choices.LooseEarly = early;
            breath = new Breath(); arrow = new LiveArrow(3);
            DrawOutput o = default;
            for (float t = Dt; ; t += Dt)
            {
                o = arrow.Step(Man(100, shot), t < holds, cancel && t >= holds, 0.5f, breath, t, Dt);
                if (t >= holds) break;
            }
            Choices.LooseEarly = before;
            return o;
        }
        var shot1 = Loose(1.5f, false, out var spent, out _);
        check("let go at the full draw, it flies", shot1.Loosed && shot1.Power == 1f);
        Near("... for this much breath", 100 - spent.Left, 5 + 11 * 1f, 0.6f);
        check("let go too early, it comes off the string", !Loose(0.25f, false, out _, out var off).Loosed && off.Phase == DrawPhase.None);
        var weak = Loose(0.25f, true, out _, out _);
        check($"... or flies weakly, if that is chosen ({weak.Power:0.00})", weak.Loosed && weak.Power > 0.4f && weak.Power < 0.6f);
        check("right mouse takes it off the string, and the breath is gone", !Loose(1.5f, false, out var lost, out _, cancel: true).Loosed && lost.Left < 90f);
        Loose(3f, false, out var crossbow, out _, shot: Shot.Crossbow);
        check("holding a crossbow costs nothing", crossbow.Left == 100f);
        check("a heavy bow costs more breath", LiveArrow.HoldCost(Man(100, needed: 200)) > LiveArrow.HoldCost(Man(100)));

        int Row(float skill)
        {
            var breath = new Breath(); var arrow = new LiveArrow(5);
            int shots = 0; float t = 0;
            while (!breath.Winded && shots < 60)
            {
                float start = t, holds = 0.5f + LiveArrow.SettleTime(skill) + LiveArrow.SteadyTime(Man(skill)) * 0.5f;
                for (; t < start + holds; t += Dt) arrow.Step(Man(skill), true, false, 0.5f, breath, t, Dt);
                arrow.Step(Man(skill), false, false, 0.5f, breath, t, Dt);
                shots++;
                // The next arrow from the quiver.
                for (start = t; t < start + 1f; t += Dt) breath.Rest(t, Dt, 100);
            }
            return shots;
        }
        Console.WriteLine($"  Shots in a row until out of breath, let go in the steady moment: skill 30: {Row(30)}, 100: {Row(100)}, 200: {Row(200)}, 300: {Row(300)}");
        check("a beginner tires after a few shots", Row(30) >= 4 && Row(30) <= 7);
        check("a master shoots longer", Row(300) > Row(30));

        // ---- Hits by skill, distance and number ----
        float[] skills = { 30, 70, 100, 130, 160, 220, 300 }, distances = { 15, 25, 50, 75, 100, 150 };
        void Table(string title, Mark mark, Func<float, float> cell, int archers, string format)
        {
            Console.WriteLine("  " + title);
            Console.WriteLine("  skill   " + string.Concat(distances.Select(d => (d + " m").PadLeft(8))));
            foreach (float skill in skills)
                Console.WriteLine("  " + skill.ToString().PadRight(8) + string.Concat(distances.Select(d => cell(Shooting.Hits(Aim.Base(Shot.Bow, skill), mark, d, archers)).ToString(format).PadLeft(8))));
        }
        Table("One arrow at one standing man", Mark.Man, h => h, 1, "0%");
        Table("Hits from 10 archers at one man", Mark.Man, h => h, 10, "0.0");
        Table("Hits from 30 archers at one man", Mark.Man, h => h, 30, "0.0");
        Table("Hits from 100 archers at one man", Mark.Man, h => h, 100, "0.0");
        Table("Hits from 30 archers at a dense block, 10 m wide", Mark.Block, h => h, 30, "0.0");
        Console.WriteLine("  Worth shooting up to (full quiver / last arrows), at one man and at a block:");
        foreach (float skill in skills)
        {
            float s = Aim.Base(Shot.Bow, skill);
            Console.WriteLine($"  {skill,-8}{Shooting.WorthRange(s, Mark.Man, 1, 200),6:0} / {Shooting.WorthRange(s, Mark.Man, 0, 200):0} m {Shooting.WorthRange(s, Mark.Block, 1, 200),6:0} / {Shooting.WorthRange(s, Mark.Block, 0, 200):0} m");
        }

        float ordinary = Aim.Base(Shot.Bow, 100);
        check("one ordinary archer rarely hits a man at 50 m", Shooting.HitChance(ordinary, Mark.Man, 50) < 0.25f);
        check("thirty nearly always do", Shooting.AnyHit(ordinary, Mark.Man, 50, 30) > 0.99f);
        check("thirty poor ones beat one master", Shooting.Hits(Aim.Base(Shot.Bow, 30), Mark.Man, 50, 30) > Shooting.Hits(Aim.Base(Shot.Bow, 300), Mark.Man, 50, 1));
        check("a block is far easier to hit than a man", Shooting.HitChance(ordinary, Mark.Block, 100) > 4 * Shooting.HitChance(ordinary, Mark.Man, 100));
        check("skill counts in points, and above 300 changes nothing", Aim.Spread(Man(330)) == Aim.Spread(Man(300)) && Aim.Spread(Man(300)) < Aim.Spread(Man(299)));
        check("skill always helps", skills.Zip(skills.Skip(1), (a, b) => distances.All(d => One(b, d) >= One(a, d))).All(x => x));
        check("the last arrows are kept for better chances", Shooting.WorthRange(ordinary, Mark.Man, 0, 200) < Shooting.WorthRange(ordinary, Mark.Man, 1, 200));

        // ---- The formula against arrows shot one by one ----
        var dice = new Dice();
        foreach (var (skill, metres) in new[] { (30f, 25f), (100f, 50f), (200f, 50f), (300f, 100f) })
            Near($"20,000 arrows at one man, skill {skill}, {metres} m", Volley(dice, Aim.Base(Shot.Bow, skill), metres, 20000, 1, 1, 1f, 1f, 0f), One(skill, metres), 0.012f);
        Console.WriteLine("  Arrow by arrow into 10 files 1 m apart, 1.5 m between ranks, falling 1 m in 10 (share that hits someone):");
        foreach (float skill in new[] { 30f, 100f, 200f, 300f })
            Console.WriteLine($"  skill {skill,-6}" + string.Concat(new[] { 1, 2, 4 }.Select(ranks => $"  {ranks} rank(s): 50 m {Volley(dice, Aim.Base(Shot.Bow, skill), 50, 20000, 10, ranks, 1f, 1.5f, 0.1f):0%}, 100 m {Volley(dice, Aim.Base(Shot.Bow, skill), 100, 20000, 10, ranks, 1f, 1.5f, 0.1f):0%}")));
        check("a deeper formation catches more", Volley(dice, ordinary, 100, 20000, 10, 4, 1f, 1.5f, 0.1f) > Volley(dice, ordinary, 100, 20000, 10, 1, 1f, 1.5f, 0.1f));

        // ---- With Gear's figures for the bow ----
        // Its formulas as of 2026-12-24 (Gear/src/Rules/Ranged.cs), copied as numbers: a hunting bow (27 kg) and a noble long bow (72 kg).
        (string Name, float Skill, BowFeel Bow)[] bows =
        {
            ("skill 30, hunting bow", 30, Feel(27, 30)), ("skill 100, hunting bow", 100, Feel(27, 100)), ("skill 100, noble long bow", 100, Feel(72, 100)),
            ("skill 300, hunting bow", 300, Feel(27, 300)), ("skill 300, noble long bow", 300, Feel(72, 300)),
        };
        static BowFeel Feel(float drawKg, float skill)
        {
            float effort = drawKg / (24f + 0.17f * skill), pull = Math.Min(1f, effort), over = Math.Max(0f, effort - 1f);
            return new BowFeel(0.5f + 0.5f * pull * pull + over, 4f - 3.3f * pull, 4f * pull, 12f * pull * pull, 0.6f * effort);
        }
        float With(float skill, BowFeel bow, ShakeFrom from)
        {
            var before = Choices.Shake;
            Choices.Shake = from;
            var s = Man(skill); s.Bow = bow;
            float hits = Shooting.HitChance(Aim.Spread(s), Mark.Man, 50);
            Choices.Shake = before;
            return hits;
        }
        Console.WriteLine("  One arrow at one man at 50 m, by what the shake follows:   skill   skill and bow   bow alone");
        foreach (var b in bows)
            Console.WriteLine($"  {b.Name,-57}{With(b.Skill, b.Bow, ShakeFrom.Skill),6:0%}{With(b.Skill, b.Bow, ShakeFrom.SkillAndBow),16:0%}{With(b.Skill, b.Bow, ShakeFrom.Bow),12:0%}");
        check("with Gear, a master with a war bow still beats a beginner with a toy", With(300, bows[4].Bow, ShakeFrom.SkillAndBow) > 4 * With(30, bows[0].Bow, ShakeFrom.SkillAndBow));
        check("... which Gear's figure alone would turn round", With(300, bows[4].Bow, ShakeFrom.Bow) < With(30, bows[0].Bow, ShakeFrom.Bow));
        check("a bow too heavy for him makes him shoot worse", With(100, bows[2].Bow, ShakeFrom.SkillAndBow) < With(100, bows[1].Bow, ShakeFrom.SkillAndBow));
        var geared = Man(100); geared.Bow = bows[1].Bow; geared.SkillNeeded = 300;
        var plainMan = geared; plainMan.SkillNeeded = 0;
        check("the weight of a bow counts once", Aim.Spread(geared) == Aim.Spread(plainMan) && LiveArrow.HoldCost(geared) == bows[1].Bow.BreathHolding);
        check("Gear's steady time is used", LiveArrow.SteadyTime(geared) == bows[1].Bow.SteadySeconds && LiveArrow.Wildness(geared, LiveArrow.SettleTime(100) + bows[1].Bow.SteadySeconds - 0.01f) == 1f);
        // Shake after so many seconds past the steady moment, on Gear's scale.
        float Grown(BowFeel bow, float late)
        {
            var s = Man(100); s.Bow = bow;
            return Aim.Spread(s) / Aim.Base(Shot.Bow, 100) * LiveArrow.Wildness(s, LiveArrow.SettleTime(100) + bow.SteadySeconds + late);
        }
        Near("... and then it grows as in Gear, shake x (1 + growth x seconds)", Grown(new BowFeel(1.2f, 1, 4, 12, 0.6f), 2f), 1.2f * (1 + 0.6f * 2f), 0.001f);
        Near("... up to 5", Grown(new BowFeel(1.2f, 1, 4, 12, 0.6f), 60f), 5f, 0.001f);
        Near("our upper limit is for the steady moment only", Grown(new BowFeel(3f, 1, 4, 12, 0.6f), 2f), 1.5f * (1 + 0.6f * 2f), 0.001f);
        Near("... and so is the lower one", Grown(new BowFeel(0.5f, 1, 4, 12, 0.3f), 2f), 0.85f * (1 + 0.3f * 2f), 0.001f);
        var bolt = Man(100, Shot.Crossbow); float without = Aim.Spread(bolt); bolt.Bow = new BowFeel(0.45f, 30, 0, 0, 0);
        check("a crossbow's steadiness counts once", Aim.Spread(bolt) == without);

        // ---- Nonsense in, usable figures out ----
        var random = new Random(11);
        float Odd() => new[] { 0f, -5f, 1f, 1000f, float.NaN, (float)random.NextDouble() }[random.Next(6)];
        int bad = 0;
        for (int n = 0; n < 20000; n++)
        {
            var s = Man(Odd() * 100, (Shot)random.Next(3), (Footing)random.Next(6), Odd(), Odd(), Odd() * 100, random.Next(2) == 0);
            if (random.Next(2) == 0) s.Bow = new BowFeel(Odd(), Odd(), Odd(), Odd(), Odd());
            float spread = Aim.Spread(s), soldier = Aim.SoldierSpread(s);
            if (!(spread > 0f && spread <= Tuning.AimWorst && soldier > 0f && soldier <= Tuning.AimWorst)) bad++;
        }
        check($"20,000 odd soldiers all get a usable figure ({bad} didn't)", bad == 0);

        // ---- What Damage is told ----
        var book = new SpreadBook();
        check("nothing known, the game's own aim stays", !book.TryGet(1, out _));
        book.Soldier(1, Man(100, fitness: 0.5f));
        check("wounds are in a soldier's figure", book.TryGet(1, out float told) && Math.Abs(told - 2 * calm) < 1e-6f);
        book.Player(2, true);
        check("the player gets 0 while his arrow moves", book.TryGet(2, out told) && told == 0f);
        book.Player(2, false);
        check("... and the game's own aim when it doesn't", !book.TryGet(2, out _));
    }
}
