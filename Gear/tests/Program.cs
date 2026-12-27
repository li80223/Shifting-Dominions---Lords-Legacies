using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OverhaulGear.Rules;

class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static WeaponStats Arm(WeaponFamily family, int tier, Workmanship made = Workmanship.Common) =>
        WeaponStats.From(new ItemFacts { Family = family, WeightKg = 1.5f, LengthM = 0.95f, CentreOfMassM = 0.4f, Tier = tier, Made = made });

    /// <summary>One soldier's share of a hard battle: about 24 contacts. Returns true when his weapon broke.</summary>
    static bool Battle(ref Condition c, WeaponStats w, Random random, float strain = 0.8f)
    {
        Condition now = c;
        bool broke = false;
        void Do(Use use, int times, float load) { for (int i = 0; i < times; i++) broke |= now.Suffer(use, load, w, (float)random.NextDouble()); }
        Do(Use.HitBody, 3, 1f); Do(Use.HitArmour, 6, 1f); Do(Use.HitShield, 4, 1f); Do(Use.HitWorld, 1, 1f);
        Do(Use.GuardHeld, 9, strain); Do(Use.GuardBeaten, 1, 1.4f);
        c = now;
        return broke;
    }

    /// <summary>Share of weapons broken after so many battles in a row, a few days apart.</summary>
    static double Broken(WeaponStats w, int battles, bool care, float strain = 0.8f, int men = 20000)
    {
        var random = new Random(7);
        int broken = 0;
        for (int man = 0; man < men; man++)
        {
            var c = new Condition(0f);
            for (int b = 0; b < battles && c.State != ConditionState.Broken; b++) { Battle(ref c, w, random, strain); c.Pass(4, care); }
            if (c.State == ConditionState.Broken) broken++;
        }
        return (double)broken / men;
    }

    static void Main()
    {
        // The user's PC may write decimals with a comma; saves must not care.
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        if (Environment.GetCommandLineArgs().Contains("--table")) { Table(); return; }

        Console.WriteLine("1. Stats from the game's items");
        {
            WeaponStats sword = Arm(WeaponFamily.Sword, 3);
            Check(sword.WeightKg == 1.5f && sword.LengthM == 0.95f && Math.Abs(sword.Balance - 0.421f) < 0.001f, "weight, length and balance are the item's own");
            Check(Math.Abs(sword.Quality - 0.5f) < 1e-6, "a plain tier 3 weapon has the quality Damage gives it today (0.5)");
            Check(Arm(WeaponFamily.Sword, 3, Workmanship.Masterwork).Quality > sword.Quality && Arm(WeaponFamily.Sword, 3, Workmanship.Poor).Quality < sword.Quality, "workmanship moves it up and down");
            Check(Enumerable.Range(0, 7).All(t => Arm(WeaponFamily.Axe, t).Quality is >= 0f and <= 1f), "the quality of plain work stays from 0 to 1 on every tier");
            bool All(Func<PieceStats, PieceStats, Workmanship, bool> holds) => Enumerable.Range(0, 7).All(t => Enum.GetValues<Workmanship>().All(m => holds(Arm(WeaponFamily.Axe, t, m).Piece, Arm(WeaponFamily.Axe, t).Piece, m)));
            Check(All((made, plain, m) => Math.Abs(made.Quality - plain.Quality - Tuning.WorkmanshipBonus[(int)m]) < 1e-6f), "workmanship counts in full on every tier, also below 0 and above 1");
            Check(All((made, plain, m) => made.WeightKg == plain.WeightKg && made.LengthM == plain.LengthM && made.Balance == plain.Balance), "and it changes nothing but quality");
            Check(WeaponStats.From(new ItemFacts { LengthM = 0f, CentreOfMassM = 1f }).Balance == 0.5f, "an item without a length gets a neutral balance");
        }

        Console.WriteLine("2. Wear, care and breaking");
        {
            WeaponStats sword = Arm(WeaponFamily.Sword, 3);
            var c = new Condition(0f);
            Check(c.State == ConditionState.Sound && c.Left == 1f, "new is sound");
            var seen = new List<ConditionState> { c.State };
            var luck = new Random(1);
            for (int i = 0; i < 5000 && c.State != ConditionState.Broken; i++) { c.Suffer(Use.HitArmour, 1f, sword, (float)luck.NextDouble()); if (seen.Last() != c.State) seen.Add(c.State); }
            Check(seen.SequenceEqual(Enum.GetValues<ConditionState>()), "use alone takes it through Sound, Worn, Damaged and Broken, in that order");
            Check(!c.Suffer(Use.HitWorld, 5f, sword, 0f) && c.Wear == 1f, "a broken weapon can't break again");

            var sound = new Condition(0f); Check(!sound.Suffer(Use.HitArmour, 1.9f, sword, 0f), "ordinary use never breaks a sound weapon, however bad the luck");
            var freak = new Condition(0f); Check(freak.Suffer(Use.GuardBeaten, 3f, sword, 0f), "a freak load can break a sound one");
            var lucky = new Condition(0f); Check(!lucky.Suffer(Use.GuardBeaten, 3f, sword, 0.5f), "but hardly ever does");
            var bad = new Condition(Tuning.DamagedFrom); Check(bad.Suffer(Use.HitArmour, 1f, sword, 0f), "a damaged one can break at any use");
            var worn = new Condition(0.45f); Check(!worn.Suffer(Use.HitArmour, 1f, sword, 0.002f) && new Condition(Tuning.DamagedFrom).Suffer(Use.HitArmour, 1f, sword, 0.002f), "a worn one needs far worse luck");

            var shield = new Condition(0f); shield.Suffer(Use.GuardHeld, 5f, Arm(WeaponFamily.Shield, 3), 0f);
            Check(shield.Wear == 0f, "shields are left to their own hit points");
            var odd = new Condition(float.NaN); odd.Suffer(Use.HitArmour, float.NaN, sword, 0f); odd.Suffer(Use.HitArmour, -3f, sword, 0f); odd.Suffer(Use.HitBody, float.PositiveInfinity, sword, 0.999f);
            Check(odd.Wear >= 0f && odd.Wear < 0.1f, "nonsense numbers do no harm");

            c = new Condition(0.5f); c.Pass(60, true); Check(c.Wear == 0f, "care in the field restores a worn weapon");
            c = new Condition(0.8f); c.Pass(30, true); Check(c.Wear == 0.8f, "but doesn't mend a damaged one");
            c = new Condition(0f); for (int i = 0; i < 5000; i++) c.Suffer(Use.HitWorld, 1f, sword, 0.999f);
            Check(c.State == ConditionState.Damaged, "wear alone doesn't decide when: with endless luck it holds");
            c = new Condition(0.5f); c.Pass(5000, false); Check(c.State == ConditionState.Damaged, "neglect ruins a weapon but never breaks it by itself");
            c = new Condition(0.8f); Check(c.Repair(3, 3) && c.Wear == 0f, "a smith of its tier makes it as new");
            c = new Condition(0.8f); Check(c.Repair(5, 2) && c.State == ConditionState.Worn, "a lesser smith leaves it worn");
            c = new Condition(0.1f); Check(c.Repair(5, 2) && c.Wear == 0.1f, "and never makes it worse");
            c = new Condition(1f); Check(!c.Repair(1, 6) && c.State == ConditionState.Broken, "nobody mends a broken one");
        }

        Console.WriteLine("3. How often, over campaigns of battles");
        {
            double careful = Broken(Arm(WeaponFamily.Sword, 3), 8, true), careless = Broken(Arm(WeaponFamily.Sword, 3), 8, false);
            Check(careful < 0.02, $"looked after, few tier 3 swords break in 8 hard battles ({careful:P1})");
            Check(careless > 0.1, $"neglected, a good share does ({careless:P0})");
            double cheap = Broken(Arm(WeaponFamily.Sword, 1), 8, false), fine = Broken(Arm(WeaponFamily.Sword, 6), 8, false);
            Check(cheap > 0.4 && fine < 0.02, $"in 8 battles without care, a tier 1 sword breaks {cheap:P0} of the time, a tier 6 one {fine:P1}");
            double abused = Broken(Arm(WeaponFamily.Sword, 3), 8, true, 2.2f);
            Check(abused > 5 * careful && abused > 0.05, $"guarding against hammers breaks swords even with care ({abused:P0})");
            Check(Broken(Arm(WeaponFamily.Mace, 3), 8, false) < careless / 3, "maces outlast swords");
        }

        Console.WriteLine("4. Generic arms of a unit");
        {
            var unit = new Stock();
            Rack swords = unit[ArmKind.Sword];
            swords.Needed = 40; swords.InUse[2] = 40;
            unit.AddSpares(ArmKind.Sword, 3, 3); unit.AddSpares(ArmKind.Sword, 1, 5); unit.AddSpares(ArmKind.Sword, 5, 9);
            Check(unit.Break(ArmKind.Sword, 3, 6) == 6 && unit.Missing(ArmGroup.Swords) == 6 && Math.Abs(unit.ShareArmed - 0.85f) < 1e-6, "broken arms leave men without");
            int before = swords.Total;
            Check(unit.Refill(3) == 6 && unit.Missing(ArmGroup.Swords) == 0 && swords.Total == before, "spares fill the gaps, and none appear or vanish");
            Check(swords.InUse[2] == 37 && swords.InUse[0] == 3 && swords.InUse[4] == 0, "their own tier first, then the nearest below, better ones last");
            Check(unit.AverageTier < 3f, $"poorer replacements lower the unit's gear (average tier {unit.AverageTier:0.00})");
            Check(unit.Refill(3) == 0, "nobody takes a second one");
            Check(unit.Break(ArmKind.Sword, 6, 5) == 0 && unit.Break(ArmKind.Axe, 1, 1) == 0, "what isn't there can't break");
            Check(new Stock().ShareArmed == 1f && new Stock().AverageTier == 0f, "an empty stock asks for nothing");

            var random = new Random(3); bool whole = true;
            for (int i = 0; i < 20000 && whole; i++)
            {
                int tier = random.Next(1, 7), n = random.Next(0, 12), total = swords.Total, gone = 0, added = 0;
                if (random.Next(3) == 0) gone = unit.Break(ArmKind.Sword, tier, n);
                else if (random.Next(2) == 0) unit.AddSpares(ArmKind.Sword, tier, added = n);
                else unit.Refill(tier);
                whole = swords.Total == total - gone + added && swords.InUse.Concat(swords.Spare).All(v => v >= 0) && swords.Armed <= swords.Needed;
            }
            Check(whole, "20,000 random changes neither create nor lose a sword");
        }

        Console.WriteLine("5. Supply without the Technology module");
        {
            Check(Supply.GearTier(Place.Village, 9999f) == 1 && Supply.GearTier(Place.Castle, 0f) == 3, "villages and castles have a fixed tier");
            Check(Supply.GearTier(Place.Town, 1700f) == 4 && Supply.GearTier(Place.Town, 3500f) == 5 && Supply.GearTier(Place.Town, 5600f) == 6, "the poorest town at the start makes tier 4, the middle one 5, the richest 6");
            Check(Supply.GearTier(Place.Town, 0f) == 2 && Supply.GearTier(Place.Town, 1000f) == 3, "a poor town falls to tier 3, a ruined one to 2");
        }

        Console.WriteLine("6. Saving");
        {
            var book = new GearBook();
            book.Heroes.Add(new Carried { HeroId = "lord;1 %", ItemId = "sword_a", Slot = 0, Condition = new Condition(0.123456f) });
            book.Heroes.Add(new Carried { HeroId = "main_hero", ItemId = "axe", Slot = 3, Condition = new Condition(0.99999994f) });
            var stock = new Stock(); stock[ArmKind.Spear].Needed = 12; stock[ArmKind.Spear].InUse[1] = 11; stock.AddSpares(ArmKind.Spear, 6, 4); stock[ArmKind.Bow].Needed = 2; stock.Arrows.Add(ArrowKind.Bodkin, 77); stock.Bolts.Add(ArrowKind.Plain, 5);
            book.Stocks["unit 7"] = stock;
            List<string> lines = GearSave.Write(book);
            var back = new GearBook();
            Check(GearSave.Read(back, lines) == 0 && GearSave.Write(back).SequenceEqual(lines), "write, read and write again gives the same lines");
            Check(back.Heroes[0].HeroId == "lord;1 %" && back.Heroes[0].Condition.Wear == 0.123456f && back.Stocks["unit 7"][ArmKind.Spear].Spare[5] == 4 && back.Stocks["unit 7"].Arrows[ArrowKind.Bodkin] == 77 && back.Stocks["unit 7"].Bolts.Total == 5, "with the same contents, odd ids included");
            Check(back.Heroes[1].Condition.State == ConditionState.Damaged, "a weapon close to breaking isn't broken by saving");
            var part = new GearBook();
            int bad = GearSave.Read(part, lines.Concat(new[] { "", "h;x", "h;x;0;y;zz", "s;u;Nonsense;1;0,0,0,0,0,0;0,0,0,0,0,0", "s;u;Sword;-1;0,0,0,0,0,0;0,0,0,0,0,0", "s;u;Sword;1;0,0;0,0", null }));
            Check(bad == 6 && part.Heroes.Count == 2 && part.Stocks.Count == 1, "damaged lines are skipped and counted, the rest is kept");
            Check(GearSave.Read(new GearBook(), lines.Skip(1).Select(l => l + ";later")) == 0, "lines with fields from a later version still load");
            Check(GearSave.Read(new GearBook(), null) == 0, "a save from before the module loads as empty");
        }

        Console.WriteLine("7. What each man carries");
        {
            PieceStats Piece(float kg, float quality = 0.5f) => new PieceStats(kg, 1f, 0.4f, quality);
            var arms = new CarriedArms();
            // Slot 0: a spear with two uses. Slot 1: empty. Slot 2: a sword.
            var slots = new[] { new[] { Piece(2f), Piece(2.1f) }, null, new[] { Piece(1.5f, 0.65f) } };
            CarriedArms.Man man = arms.Watch(7, () => (PieceStats[][])slots.Clone());
            bool Knows(int agent, int slot, int usage) => arms.TryGet(agent, slot, usage, out _);
            float Kg(int slot, int usage = 0) => arms.TryGet(7, slot, usage, out PieceStats s) ? s.WeightKg : -1f;

            Check(Kg(0, 0) == 2f && Kg(0, 1) == 2.1f && arms.TryGet(7, 2, 0, out PieceStats sword) && sword.Quality == 0.65f, "each slot and use has its own answer, with its workmanship");
            Check(!Knows(8, 0, 0) && !Knows(-1, 0, 0), "an unknown man has no answer");
            Check(!Knows(7, 1, 0) && !Knows(7, 3, 0) && !Knows(7, -1, 0), "nor an empty or impossible slot");
            Check(!Knows(7, 0, 2) && !Knows(7, 2, 1) && !Knows(7, 0, -1), "nor a use the piece doesn't have");
            arms.TryGet(8, 0, 0, out PieceStats none); Check(none.WeightKg == 0f && none.Quality == 0f, "and then the stats are empty");

            slots[2] = null; man.Changed();
            Check(!Knows(7, 2, 0) && !Knows(7, 0, 0), "just after he drops a weapon he is unknown");
            arms.Reread(); Check(!Knows(7, 2, 0) && Kg(0) == 2f, "at the next step the rest is known again, the dropped one gone");
            slots[2] = new[] { Piece(3f) }; man.Changed();
            Check(!Knows(7, 2, 0), "just after he picks one up he is unknown");
            arms.Reread(); Check(Kg(2) == 3f, "at the next step the new one is known");
            slots[2] = new[] { Piece(4f) }; man.Changed(); man.Changed(); slots[2] = new[] { Piece(5f) }; man.Changed(); arms.Reread();
            Check(Kg(2) == 5f, "several changes in one step end with the last");

            var newcomer = new[] { new[] { Piece(9f) } };
            CarriedArms.Man second = arms.Watch(7, () => newcomer);
            man.Changed(); arms.Reread();
            Check(Kg(0) == 9f && !Knows(7, 2, 0), "a newcomer with a dead man's number has only his own arms");
            arms.Forget(7); second.Changed(); arms.Reread();
            Check(!Knows(7, 0, 0), "a man who is gone stays unknown, whatever happens to his arms");

            // The slots change while they are being read: the half old answer must not be used.
            CarriedArms.Man busy = null; bool interrupt = false; float now = 1f;
            busy = arms.Watch(1, () => { float before = now; if (interrupt) { interrupt = false; now = 2f; busy.Changed(); } return new[] { new[] { Piece(before) } }; });
            interrupt = true; busy.Changed(); arms.Reread();
            Check(!Knows(1, 0, 0), "a change in the middle of reading leaves him unknown");
            arms.Reread(); Check(arms.TryGet(1, 0, 0, out PieceStats settled) && settled.WeightKg == 2f, "and the next step gets it right");

            bool fail = true;
            CarriedArms.Man odd = arms.Watch(2, () => fail ? throw new InvalidOperationException("test") : newcomer);
            Check(!Knows(2, 0, 0) && arms.LastError != null, "if his slots can't be read he is unknown, and nothing breaks");
            fail = false; odd.Changed(); arms.Reread(); Check(Knows(2, 0, 0), "until they can");
            arms.Clear(); Check(!Knows(1, 0, 0) && !Knows(2, 0, 0) && arms.LastError == null, "a new battle starts empty");

            // Weight and quality always belong together; the main thread swaps the weapon while others ask.
            float w = 1f; int mixed = 0, answers = 0; bool stop = false;
            CarriedArms.Man swapping = arms.Watch(3, () => new[] { new[] { Piece(w, w / 10f) } });
            Task[] askers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            {
                while (!Volatile.Read(ref stop))
                    if (arms.TryGet(3, 0, 0, out PieceStats s)) { Interlocked.Increment(ref answers); if (s.Quality != s.WeightKg / 10f) Interlocked.Increment(ref mixed); }
            })).ToArray();
            bool late = false;
            for (int i = 0; i < 50000; i++) { w = 1 + i % 9; swapping.Changed(); late |= arms.TryGet(3, 0, 0, out _); arms.Reread(); late |= !(arms.TryGet(3, 0, 0, out PieceStats s) && s.WeightKg == w); }
            SpinWait.SpinUntil(() => Volatile.Read(ref answers) > 0, 5000);
            Volatile.Write(ref stop, true); Task.WaitAll(askers);
            Check(!late && mixed == 0 && answers > 0, "50,000 swaps while four threads ask: never an old or a mixed answer");
        }

        Console.WriteLine("8. Corrected armour materials");
        {
            ArmourCorrection[] table = ArmourTable.Entries;
            Check(table.All(e => !string.IsNullOrWhiteSpace(e.ItemId) && e.ItemId == e.ItemId.Trim() && !string.IsNullOrWhiteSpace(e.Name) && !string.IsNullOrWhiteSpace(e.Why)), $"every line has an id, a name and a reason ({table.Length} lines)");
            Check(table.Select(e => e.ItemId).Distinct().Count() == table.Length, "no item is listed twice");
            // Damage already takes the game's plate for scale on body and shoulders, so that alone needs no line.
            Check(table.Count(e => e.Ours == ArmourMade.ScaleOverMail) == 4 && (int)ArmourMade.ScaleOverMail == Enum.GetValues<ArmourMade>().Length - 1, "four pieces are scale over mail, the last kind as in the contracts");
            Check(table.All(e => e.Game != ArmourMade.Scale && e.Game != ArmourMade.ScaleOverMail && e.Ours != (e.Game == ArmourMade.Plate ? ArmourMade.Scale : e.Game)), "every line changes something");
            Check(table.All(e => ArmourTable.TryGet(e.ItemId, out ArmourMade made) && made == e.Ours), "every listed piece gets our material");
            Check(!ArmourTable.TryGet("no_such_item", out _) && !ArmourTable.TryGet("", out _) && !ArmourTable.TryGet(null, out _), "any other keeps the game's");
            var two = ArmourTable.Index(new[] { new ArmourCorrection("a", "A", ArmourMade.Mail, ArmourMade.Scale, "x"), new ArmourCorrection("b", "B", ArmourMade.Plate, ArmourMade.Mail, "y") });
            Check(two.Count == 2 && two["a"] == ArmourMade.Scale && two["b"] == ArmourMade.Mail && !two.ContainsKey("A"), "looking up goes by the exact id");
        }

        ArmourTests.Run(Check);
        WornTests.Run(Check);
        RangedTests.Run(Check);
        ArmsTests.Run(Check);
        SupplyTests.Run(Check);
        ForgeAndLootTests.Run(Check);

        Console.WriteLine($"{_passed} passed, {_failed} failed");
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    /// <summary>For tuning: share of weapons broken, by kind, tier, care and number of battles.</summary>
    static void Table()
    {
        Console.WriteLine("Broken after hard battles in a row, 4 days apart".PadRight(52) + "3 battles   8 battles  15 battles");
        foreach (WeaponFamily family in new[] { WeaponFamily.Sword, WeaponFamily.Axe, WeaponFamily.Mace, WeaponFamily.Spear })
            foreach (int tier in new[] { 1, 3, 5 })
                foreach (bool care in new[] { true, false })
                    Console.WriteLine($"{family}, tier {tier}, {(care ? "looked after" : "neglected")}".PadRight(48) + string.Concat(new[] { 3, 8, 15 }.Select(n => $"{Broken(Arm(family, tier), n, care, 0.8f, 5000),12:P1}")));
    }
}
