using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;

/// <summary>Heroes' damaged armour between battles: who has it, mending, and saving.</summary>
static class WornTests
{
    const int Head = 5, Body = 6, Chest = 2, Arms = 5;
    static readonly PieceKind Mail = new PieceKind("mail", null), Fine = new PieceKind("mail", "fine"), Scale = new PieceKind("scale", null);

    /// <summary>The game's side: who wears what, and what lies about.</summary>
    sealed class World
    {
        public readonly ArmourBook Book = new ArmourBook();
        public readonly Dictionary<(string, int), PieceKind> On = new Dictionary<(string, int), PieceKind>();
        public readonly Dictionary<PieceKind, int> Loose = new Dictionary<PieceKind, int>();
        public World Wears(string hero, PieceKind kind, int slot = Body) { On[(hero, slot)] = kind; return this; }
        public World Hurt(string hero, float condition, int spot = Chest, int slot = Body) { Book.Set("player", new WornSlot(hero, slot, On[(hero, slot)]), spot, condition); return this; }
        public World TakesOff(string hero) { Give(On[(hero, Body)], 1); On.Remove((hero, Body)); return this; }
        public World PutsOn(string hero, PieceKind kind) { if (On.ContainsKey((hero, Body))) TakesOff(hero); Give(kind, -1); On[(hero, Body)] = kind; return this; }
        public World Give(PieceKind kind, int count) { Loose.TryGetValue(kind, out int n); Loose[kind] = n + count; return this; }
        public World Match() { Book.Match("player", On.Select(o => new WornSlot(o.Key.Item1, o.Key.Item2, o.Value)), k => Loose.TryGetValue(k, out int n) ? n : 0); return this; }
        public float Chested(string hero) => On.TryGetValue((hero, Body), out PieceKind k) ? Book.Condition(hero, Body, k.ItemId, Chest) : -1f;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("8c. Armour between battles");
        bool Near(float a, float b) => Math.Abs(a - b) < 1e-5f;

        var w = new World().Wears("me", Mail).Wears("me", Scale, Head).Hurt("me", 0.4f);
        check(Near(w.Book.Condition("me", Body, "mail", Chest), 0.4f) && w.Book.Condition("me", Body, "mail", Arms) == 1f && w.Book.Condition("me", Head, "scale", Chest) == 1f && w.Book.Condition("you", Body, "mail", Chest) == 1f, "damage stays on the hero, the piece and the spot that had it");
        check(w.Book.Condition("me", Body, "scale", Chest) == 1f && w.Book.Condition("me", Body, "mail", 9) == 1f && w.Book.Condition(null, Body, "mail", Chest) == 1f, "anything else counts as new");
        w.Hurt("me", 0.9f).Hurt("me", 0.4f); w.Hurt("me", float.NaN).Hurt("me", -3f, Arms);
        check(Near(w.Chested("me"), 0.4f) && w.Book.Condition("me", Body, "mail", Arms) == 0f && w.Book.Pieces.Count == 1, "a battle never mends, the same report twice changes nothing, senseless numbers do no harm");
        check(new World().Wears("me", Mail).Hurt("me", 1f).Book.Pieces.Count == 0, "whole armour leaves no record");

        w = new World().Wears("me", Mail).Hurt("me", 0.4f).Match().Give(Scale, 1).PutsOn("me", Scale).Match();
        check(w.Chested("me") == 1f && w.Book.Pieces.Single().HeroId == null, "another piece is whole; the torn one lies in the baggage, still torn");
        check(Near(w.PutsOn("me", Mail).Match().Chested("me"), 0.4f), "taking it off and on again mends nothing");
        check(Near(w.PutsOn("me", Scale).Match().Wears("friend", Mail).Give(Mail, -1).Match().Chested("friend"), 0.4f), "a companion who puts it on gets it torn");
        w = new World().Wears("me", Mail).Hurt("me", 0.4f).Give(Fine, 1).PutsOn("me", Fine).Match();
        check(w.Chested("me") == 1f && w.Book.Pieces.Single().Kind.Equals(Mail), "the same item in better make is another piece");
        w = new World().Wears("me", Mail).Hurt("me", 0.4f).Give(Fine, 1).PutsOn("me", Fine); w.Hurt("me", 0.8f).Match();
        check(Near(w.Chested("me"), 0.8f) && w.Book.Pieces.Count == 2, "also when a battle comes before we could compare");

        w = new World().Wears("me", Mail).Hurt("me", 0.4f).TakesOff("me").Match().Give(Mail, -1).Match();
        check(w.Book.Pieces.Count == 0, "sold, lost or given away: forgotten");
        check(w.Give(Mail, 1).PutsOn("me", Mail).Match().Chested("me") == 1f, "and one bought later is whole");

        w = new World().Wears("me", Mail).Hurt("me", 0.4f).Give(Mail, 1).Match();
        check(w.Chested("me") == 1f && w.Book.Pieces.Single().HeroId == null, "two equal pieces, one torn: he wears the whole one");
        w.Hurt("me", 0.7f).Match();
        check(Near(w.Chested("me"), 0.7f) && w.Book.Pieces.Count == 2, "both torn: he wears the better one");
        w.Give(Mail, -1).Match();
        check(Near(w.Chested("me"), 0.7f) && w.Book.Pieces.Count == 1, "of two torn ones the worse is the one that was sold");
        w = new World().Wears("a", Mail).Wears("b", Mail).Hurt("a", 0.2f).Hurt("b", 0.6f).Match().Match();
        check(Near(w.Chested("a"), 0.2f) && Near(w.Chested("b"), 0.6f), "two men in equal pieces keep their own");
        w.Give(Mail, 1).Match();
        check(w.Chested("a") == 1f && Near(w.Chested("b"), 0.6f), "a whole one goes to whoever has the worst");

        w = new World().Wears("me", Mail).Hurt("me", 0.4f);
        w.Book.Set("lord", new WornSlot("lord", Body, Mail), Chest, 0.1f);
        w.Match();
        check(w.Book.Pieces.Count == 2 && Near(w.Book.Condition("lord", Body, "mail", Chest), 0.1f), "one household's baggage says nothing about another's");
        w.Book.Match("lord", new[] { new WornSlot("lord", Body, Scale) }, _ => 0);
        check(w.Book.Pieces.Count == 1 && w.Book.Condition("lord", Body, "scale", Chest) == 1f, "a lord the game gave new armour starts whole, and the old piece is gone");
        w.Book.Set("lord", new WornSlot("lord", Body, Scale), Chest, 0.5f);
        w.Wears("lord", Scale).Match();
        check(Near(w.Chested("lord"), 0.5f) && w.Book.On("lord", Body).Household == "player", "a lord who joins us brings his torn armour along");
        w.Book.Forget("lord");
        check(w.Book.On("lord", Body) == null && w.Book.On("me", Body) != null, "a dead man's armour is forgotten");

        var random = new Random(3); bool sound = true;
        w = new World().Give(Mail, 2).Give(Scale, 1).Give(Fine, 1);
        for (int i = 0; i < 20000 && sound; i++)
        {
            string hero = "h" + random.Next(3); PieceKind kind = new[] { Mail, Fine, Scale }[random.Next(3)];
            int Copies(PieceKind k) => w.On.Count(o => o.Value.Equals(k)) + (w.Loose.TryGetValue(k, out int n) ? n : 0);
            float worst = w.Book.Pieces.Select(p => p.Total).DefaultIfEmpty(0f).Max();
            switch (random.Next(6))
            {
                case 0: if (w.Loose.TryGetValue(kind, out int n) && n > 0) w.PutsOn(hero, kind); break;
                case 1: if (w.On.ContainsKey((hero, Body))) w.TakesOff(hero); break;
                case 2: if (w.On.ContainsKey((hero, Body))) w.Hurt(hero, (float)random.NextDouble(), random.Next(7)); break;
                case 3: if (Copies(kind) < 3) w.Give(kind, 1); break;
                case 4: if (w.Loose.TryGetValue(kind, out int m) && m > 0) w.Give(kind, -1); break;
                default: w.Match(); break;
            }
            w.Match();
            foreach (var p in w.Book.Pieces) sound &= !p.Whole && (p.HeroId == null || w.On.TryGetValue((p.HeroId, p.Slot), out PieceKind on) && on.Equals(p.Kind));
            foreach (PieceKind k in new[] { Mail, Fine, Scale }) sound &= w.Book.Pieces.Count(p => p.Kind.Equals(k)) <= Copies(k);
            sound &= w.Book.Pieces.Where(p => p.HeroId != null).GroupBy(p => (p.HeroId, p.Slot)).All(g => g.Count() == 1);
        }
        check(sound, "20,000 random swaps, sales and battles: never more torn pieces than pieces, never one on the wrong item");

        // Mending
        WornPiece One(ArmourBook b) => b.Pieces.Single();
        ArmourBook Torn(float chest, float arms) { var b = new ArmourBook(); var s = new WornSlot("me", Body, Mail); b.Set("player", s, Chest, 1f - chest); b.Set("player", s, Arms, 1f - arms); return b; }
        var book = Torn(0.8f, 0.2f);
        book.MendInField(One(book), ArmourMade.Mail, 3f);
        check(Near(One(book).Wear[Chest], 0.8f) && Near(One(book).Wear[Arms], 0.08f), "in the field light damage goes, heavy damage stays");
        book.MendInField(One(book), ArmourMade.Mail, float.NaN); book.MendInField(One(book), ArmourMade.Mail, -5f);
        check(Near(One(book).Wear[Arms], 0.08f), "no days, no mending");
        book = Torn(0.25f, 0.1f); int days = 0; while (book.Pieces.Count > 0 && days < 99) { book.MendInField(One(book), ArmourMade.Mail, 1f); days++; }
        check(days == 7, $"light damage to mail is gone in a week ({days} days)");
        check(Tuning.FieldMendPerDay.Length == Enum.GetValues<ArmourMade>().Length, "every material has a pace");

        float[] points = { 0f, 30f, 30f, 30f, 30f, 10f, 10f };
        book = Torn(1f, 0f); WornPiece chestGone = One(book);
        int chestPrice = Mending.Offer(chestGone, 10000, points, 4, 4), sleeves = Mending.Offer(One(Torn(0f, 1f)), 10000, points, 4, 4);
        check(chestPrice > 2 * sleeves && sleeves > 0 && chestPrice < 10000 * Tuning.ArmourRepairShare, $"a ruined chest costs more than ruined sleeves ({chestPrice} and {sleeves} for a piece of 10,000)");
        check(2 * chestPrice - Mending.Offer(chestGone, 20000, points, 4, 4) is >= 0 and <= 1 /* rounded up */ && Mending.Offer(One(Torn(0.5f, 0f)), 10000, points, 4, 4) * 2 - chestPrice is >= 0 and <= 1, "the price goes with the piece's price and the damage");
        check(Mending.Offer(chestGone, 10000, points, 5, 3) < chestPrice && Mending.Offer(One(Torn(0.2f, 0f)), 10000, points, 5, 3) == 0 && Mending.Offer(chestGone, 10000, points, 4, 0) == 0, "a lesser smith does less and takes less; no smith, no price");
        check(Mending.Offer(chestGone, 0, points, 4, 4) == 1 && Mending.Offer(chestGone, 10000, new float[7], 4, 4) == 0, "never free, unless there is nothing to mend");
        book.Mend(chestGone, 5, 3);
        check(Near(chestGone.Wear[Chest], Tuning.PoorArmourRepairLeaves), "after a lesser smith it is light damage, which the field can finish");
        book.Mend(chestGone, 5, 5);
        check(book.Pieces.Count == 0, "a good smith makes it whole");

        // The bill in the menu
        ArmourBook Two() { ArmourBook b = Torn(1f, 0.2f); b.Set("player", new WornSlot("friend", 5, new PieceKind("helmet", "")), 0, 0.5f); return b; }
        RepairJob Job(WornPiece p, int tier) => new RepairJob { Piece = p, Wearer = "Anna", Name = "Coat", Price = 10000, Tier = tier, Points = p.Slot == 5 ? new[] { 30f, 30f, 0, 0, 0, 0, 0 } : points };
        RepairBill BillOf(ArmourBook b, int smith, int tier = 4) => new RepairBill(b.Pieces.Select(p => Job(p, tier)).ToList(), smith);
        int paid = 0, payments = 0; void Pay(int g) { paid += g; payments++; }
        book = Two(); RepairBill bill = BillOf(book, 4), stale = bill;
        int asked = bill.Total;
        check(bill.Lines.Count == 2 && asked == bill.Lines.Sum(l => l.Cost) && !bill.InPart, "one price for every piece of the party");
        check(bill.Settle(book, bill, asked - 1, Pay) == Settled.TooPoor && payments == 0 && book.Pieces.Count == 2, "who can't pay all of it pays nothing and gets nothing");
        check(bill.Tooltip(asked - 1).StartsWith("You can't pay") && !bill.Tooltip(asked).Contains("can't pay") && bill.Tooltip(asked).Contains("chest ruined, arms worn"), "the tooltip says why, and lists the damage");
        check(bill.Settle(book, null, 99999, Pay) == Settled.PriceChanged && payments == 0 && book.Pieces.Count == 2, "a click without a price shown does nothing");
        check(bill.Settle(book, bill, asked, Pay) == Settled.Done && paid == asked && payments == 1 && book.Pieces.Count == 0, "with just enough gold all is mended, for the price shown");
        check(BillOf(book, 4).Settle(book, stale, 99999, Pay) == Settled.NothingToMend && payments == 1, "a second click finds nothing to mend and takes nothing");
        book = Two(); bill = BillOf(book, 4); book.Set("player", new WornSlot("friend", 5, new PieceKind("helmet", "")), 0, 0f);
        check(BillOf(book, 4).Settle(book, bill, 99999, Pay) == Settled.PriceChanged && payments == 1 && book.Pieces.Count == 2, "when the damage has changed since, nothing is paid or mended");
        check(BillOf(book, 3).Settle(book, BillOf(book, 4), 99999, Pay) == Settled.PriceChanged && payments == 1, "nor for another smith's price");
        book = Two(); bill = BillOf(book, 2);
        check(bill.InPart && bill.Total < asked && bill.Tooltip(99999).Contains("only in part") && !BillOf(Two(), 4).Tooltip(99999).Contains("in part"), "a lesser smith says beforehand that he can only do part, and asks less");
        paid = 0;
        check(bill.Settle(book, bill, 99999, Pay) == Settled.Done && paid == bill.Lines.Sum(l => l.Cost) && book.Pieces.All(p => p.Wear.All(w => w <= Tuning.FieldMendsUpTo)) && BillOf(book, 2).Lines.Count == 0, "he leaves light damage only, and can't be paid again for it");
        book = Two(); bill = BillOf(book, 4); bool threw = false;
        try { bill.Settle(book, bill, 99999, g => throw new InvalidOperationException()); } catch (InvalidOperationException) { threw = true; }
        check(threw && book.Pieces.Count == 0, "if paying fails, the armour is already mended: never gold without mending");

        var set = Switches.Parse(new[] { "# note", "", " Lasting_Armour = ON ", "nonsense", "lasting_armour = maybe" }, out List<string> bad);
        check(set.LastingArmour && bad.Count == 2 && !Switches.Parse(null, out _).LastingArmour && !Switches.Parse(new[] { "lasting_armour = off" }, out _).LastingArmour, "keeping damage is off unless the settings say on, and odd lines switch nothing on");

        // Saving
        var save = new GearBook();
        save.Armour.Set("player", new WornSlot("lord;1 %", Body, new PieceKind("mail;x", "fine")), Chest, 0.123456f);
        save.Armour.Set("lord 2", new WornSlot("lord 2", Head, Scale), 0, 0f);
        save.Armour.Set("player", new WornSlot("me", Body, Mail), Arms, 0.5f);
        save.Armour.Match("player", new[] { new WornSlot("lord;1 %", Body, new PieceKind("mail;x", "fine")) }, k => k.Equals(Mail) ? 1 : 0);
        save.Heroes.Add(new Carried { HeroId = "me", ItemId = "sword", Slot = 0, Condition = new Condition(0.2f) });
        List<string> lines = GearSave.Write(save);
        var back = new GearBook();
        check(GearSave.Read(back, lines) == 0 && GearSave.Write(back).SequenceEqual(lines) && back.Armour.Pieces.Count == 3, "write, read and write again gives the same lines");
        check(back.Armour.Condition("lord;1 %", Body, "mail;x", Chest) == save.Armour.Condition("lord;1 %", Body, "mail;x", Chest) && back.Armour.On("lord;1 %", Body).Kind.Modifier == "fine" && back.Armour.Condition("lord 2", Head, "scale", 0) == 0f
            && back.Armour.Pieces.Single(p => p.HeroId == null) is var lying && lying.Household == "player" && lying.Kind.Equals(Mail), "with the same contents: odd ids, a ruined spot and a piece in the baggage");
        back = new GearBook();
        check(GearSave.Read(back, lines.Where(l => !l.StartsWith("w;"))) == 0 && back.Armour.Pieces.Count == 0 && back.Heroes.Count == 1, "a save from before this loads with whole armour");
        back = new GearBook();
        check(GearSave.Read(back, new[] { "w", "w;p;me;6;mail;", "w;p;me;x;mail;;0;0;1;0;0;0;0", "w;p;me;6;;;0;0;1;0;0;0;0", "w;p;me;6;mail;;0;0;NaN;0;0;0;0", "w;p;me;6;mail;;0;0;7;0;0;0;-2", "w;p;me;6;scale;;0;0;1;0;0;0;0", "w;p;me;5;scale;;0;0;0;0;0;0;0" }) == 6
            && back.Armour.Pieces.Count == 1 && back.Armour.On("me", Body).Wear[Chest] == 1f && back.Armour.On("me", Body).Wear[6] == 0f, "damaged lines are skipped and counted, wild numbers are limited, a slot is never filled twice");
        check(GearSave.Read(new GearBook(), lines.Skip(1).Select(l => l + ";later")) == 0, "lines with fields from a later version still load");
        back = new GearBook(); GearSave.Read(back, lines);
        check(back.Armour.DropUnknown(id => id != "scale") == 1 && back.Armour.Pieces.Count == 2, "items the game no longer knows are dropped, the rest stays");
    }
}
