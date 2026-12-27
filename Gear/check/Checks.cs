using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OverhaulGear;
using OverhaulGear.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

static class Checks
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int _passed, _failed;

    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static ItemModifier Made(ItemQuality quality)
    {
        var modifier = new ItemModifier();
        typeof(ItemModifier).GetProperty("ItemQuality", All).SetValue(modifier, quality);
        return modifier;
    }

    static MissionWeapon Piece(ItemObject item, ItemModifier modifier = null) => new MissionWeapon(item, modifier, null);

    public static int Run()
    {
        List<GameItem> items = GameFiles.Load(), weapons = items.Where(i => i.Uses.Any()).ToList();
        // Without a running game an item can't work out its tier, so it gets the one the list tool found, the way a file would set it.
        PropertyInfo tier = typeof(ItemObject).GetProperty("TierfOverride", All);
        foreach (GameItem i in weapons) tier.SetValue(i.Item, Math.Max(0f, i.Tierf) + 1f); // below 1 the game takes it as not set
        int uses = weapons.Sum(i => i.Uses.Count());

        Console.WriteLine($"1. Every use of every item ({weapons.Count} items, {uses} uses)");
        var wrong = new List<string>();
        foreach (GameItem i in weapons)
        {
            int usage = 0;
            foreach (WeaponComponentData use in i.Uses)
            {
                // Written out again here on purpose: this is what Damage's stopgap answers for the use of a hit.
                float length = use.GetRealWeaponLength(), balance = length > 0f ? Math.Clamp(use.CenterOfMass / length, 0f, 1f) : 0.5f;
                bool same = Items.TryPlain(i.Item, usage, out PieceStats s) && s.WeightKg == i.Item.Weight && s.LengthM == length && s.Balance == balance
                    && Math.Abs(s.Quality - i.Tier / 6f) < 1e-6f;
                if (!same) wrong.Add(i.Id + "/" + usage);
                usage++;
            }
            if (Items.TryPlain(i.Item, usage, out _) || Items.TryPlain(i.Item, -1, out _)) wrong.Add(i.Id + ": a use it doesn't have");
        }
        Check(uses > 0 && wrong.Count == 0, "weight, length, balance and quality are what Damage works out, ammunition included" + Some(wrong));
        Check(!Items.TryPlain((ItemObject)null, 0, out _) && !Items.TryPlain("", 0, out _) && !Items.TryPlain((string)null, 0, out _), "no item, no answer");

        Console.WriteLine("2. The game's own weapon slots");
        ItemModifier fine = Made(ItemQuality.Masterwork), poor = Made(ItemQuality.Poor);
        var step = new Dictionary<ItemQuality, float> { [ItemQuality.Poor] = -0.25f, [ItemQuality.Inferior] = -0.12f, [ItemQuality.Common] = 0f, [ItemQuality.Fine] = 0.08f, [ItemQuality.Masterwork] = 0.15f, [ItemQuality.Legendary] = 0.25f };
        // By reflection, so that a stat added later is compared too.
        FieldInfo[] others = typeof(PieceStats).GetFields(All).Where(f => f.Name != "Quality").ToArray();
        var changed = new List<string>();
        int compared = 0;
        wrong.Clear();
        for (int n = 0; n < weapons.Count; n++)
        {
            GameItem i = weapons[n];
            foreach (KeyValuePair<ItemQuality, float> made in step)
            {
                var slots = new MissionEquipment();
                slots[n % 5] = Piece(i.Item, Made(made.Key));
                BattleArms.Follow(1, slots);
                for (int usage = 0; usage < i.Uses.Count(); usage++)
                {
                    Items.TryPlain(i.Item, usage, out PieceStats plain);
                    compared++;
                    if (!BattleArms.Arms.TryGet(1, n % 5, usage, out PieceStats s) || Math.Abs(s.Quality - plain.Quality - made.Value) > 1e-6f) wrong.Add($"{i.Id}/{usage} {made.Key}");
                    foreach (FieldInfo f in others) if (!Equals(f.GetValue(s), f.GetValue(plain))) changed.Add($"{i.Id}/{usage} {made.Key} {f.Name}");
                }
            }
            if (BattleArms.Arms.TryGet(1, n % 5, i.Uses.Count(), out _) || BattleArms.Arms.TryGet(1, (n + 1) % 5, 0, out _)) wrong.Add(i.Id + ": answers for nothing");
        }
        Check(compared == uses * step.Count && wrong.Count == 0 && BattleArms.Arms.LastError == null, $"every item in every workmanship is known in its slot, and its quality differs from the plain one by exactly that ({compared} compared)" + Some(wrong));
        Check(others.Length >= 3 && changed.Count == 0, $"nothing else differs from the plain piece ({string.Join(", ", others.Select(f => f.Name))})" + Some(changed));

        ItemObject sword = weapons.First(i => i.Tier == 3 && i.Uses.First().WeaponClass == WeaponClass.OneHandedSword).Item;
        ItemObject spear = weapons.First(i => i.Tier == 3 && i.Uses.Count() > 1 && i.Uses.First().WeaponClass == WeaponClass.OneHandedPolearm).Item;
        float Quality(int slot, int usage = 0) => BattleArms.Arms.TryGet(1, slot, usage, out PieceStats s) ? (float)Math.Round(s.Quality, 3) : -1f;
        var man = new MissionEquipment();
        man[0] = Piece(sword, fine); man[1] = Piece(spear, poor); man[2] = Piece(sword);
        BattleArms.Follow(1, man);
        Check(Quality(0) == 0.65f && Quality(1) == 0.25f && Quality(1, 1) == 0.25f && Quality(2) == 0.5f, "a masterwork sword, a poor spear and a plain sword differ by their workmanship");

        man[0] = MissionWeapon.Invalid;
        Check(Quality(0) == -1f && Quality(2) == -1f, "the game empties a slot: unknown at once");
        BattleArms.Arms.Reread();
        Check(Quality(0) == -1f && Quality(2) == 0.5f, "after the next step only that slot is");
        man[0] = Piece(spear, fine);
        Check(Quality(0) == -1f, "the game fills a slot: unknown at once");
        BattleArms.Arms.Reread();
        Check(Quality(0) == 0.65f && Quality(0, 1) == 0.65f, "after the next step the new piece is known");
        man.SetUsageIndexOfSlot(EquipmentIndex.Weapon0, 1);
        Check(Quality(0) == 0.65f && Quality(0, 1) == 0.65f, "changing the grip changes nothing: every use is known already");
        BattleArms.Arms.Clear();

        Console.WriteLine($"3. Corrected armour materials ({ArmourTable.Entries.Length} lines)");
        var filed = new Dictionary<ArmorComponent.ArmorMaterialTypes, ArmourMade>
        {
            [ArmorComponent.ArmorMaterialTypes.Cloth] = ArmourMade.Cloth, [ArmorComponent.ArmorMaterialTypes.Leather] = ArmourMade.Leather,
            [ArmorComponent.ArmorMaterialTypes.Chainmail] = ArmourMade.Mail, [ArmorComponent.ArmorMaterialTypes.Plate] = ArmourMade.Plate,
        };
        wrong.Clear();
        foreach (ArmourCorrection e in ArmourTable.Entries)
        {
            GameItem found = items.FirstOrDefault(i => i.Id == e.ItemId);
            if (found == null) wrong.Add(e.ItemId + " isn't in the game");
            else if (found.Name.Trim() != e.Name) wrong.Add($"{e.ItemId} is called {found.Name.Trim()}");
            else if (!(found.Item.ItemComponent is ArmorComponent armour) || found.Item.Type != ItemObject.ItemTypeEnum.BodyArmor && found.Item.Type != ItemObject.ItemTypeEnum.Cape) wrong.Add(e.ItemId + " isn't worn on body or shoulders");
            else if (!filed.TryGetValue(armour.MaterialType, out ArmourMade game) || game != e.Game) wrong.Add($"{e.ItemId} is filed as {armour.MaterialType}");
        }
        Check(wrong.Count == 0, "every listed piece exists, for body or shoulders, with the name and material the table says" + Some(wrong));

        Published(weapons);
        Kinds(weapons);
        Toughness(items.Where(i => i.Item.ArmorComponent != null).ToList());
        Lasting(items.Where(i => i.Item.ItemType == ItemObject.ItemTypeEnum.BodyArmor).ToList());

        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    /// <summary>Bows, crossbows and arrows, asked by id through the contracts library.</summary>
    static void Published(List<GameItem> weapons)
    {
        Console.WriteLine("4. Ranged weapons through the contract");
        foreach (GameItem i in weapons) if (TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<ItemObject>(i.Id) == null) TaleWorlds.ObjectSystem.MBObjectManager.Instance.RegisterObject(i.Item);
        OverhaulGear.Contracts.Bridge.Connect();
        GearLogic.Wanted = false;
        Check(Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IRangedWeapons ranged), "Gear offers them");
        Check(Enum.GetNames<Spanning>().SequenceEqual(Enum.GetNames<Overhaul.Contracts.Spanning>()) && Enum.GetNames<ArmourMade>().SequenceEqual(Enum.GetNames<Overhaul.Contracts.ArmourKind>()), "our lists and those of the contracts have the same order");
        var wrong = new List<string>(); int bows = 0, arrows = 0;
        foreach (GameItem i in weapons)
        {
            WeaponComponentData use = i.Uses.First();
            bool bow = use.WeaponClass is WeaponClass.Bow or WeaponClass.Crossbow, arrow = use.WeaponClass is WeaponClass.Arrow or WeaponClass.Bolt;
            bool known = ranged.TryGet(i.Id, 0, out float draw, out var by, out _, out bool mounted), drawn = ranged.TryGetDraw(i.Id, 0, 100f, 0f, out var man), shot = ranged.TryGetArrow(i.Id, out float sharp, out float wound);
            if (known != bow || drawn != bow || shot != arrow) wrong.Add(i.Id + " is taken for something else");
            if (bow && (draw < 20f || draw > 400f || man.Power <= 0f || man.Power > 1f || man.ReadySeconds <= 0f || (by == Overhaul.Contracts.Spanning.None) != (use.WeaponClass == WeaponClass.Bow) || mounted && (use.WeaponFlags & WeaponFlags.CantReloadOnHorseback) != 0)) wrong.Add(i.Id);
            if (arrow && ArrowHead.KindOf(i.Id, i.Name) != ArrowHead.KindOf(i.Id, null)) wrong.Add(i.Id + ": id and name disagree");
            if (!arrow && (sharp != 1f || wound != 1f)) wrong.Add(i.Id + " isn't neutral");
            if (bow) bows++; if (arrow) arrows++;
        }
        Check(bows > 20 && arrows > 15 && wrong.Count == 0, $"{bows} bows and crossbows and {arrows} kinds of ammunition answer sensibly, nothing else does" + Some(wrong));
        Check(!ranged.TryGet("no_such_item", 0, out _, out _, out _, out _) && !ranged.TryGet(null, 0, out _, out _, out _, out _) && !ranged.TryGetDraw("hunting_bow", 7, 100f, 0f, out _) && ranged.TryGetDraw("hunting_bow", 0, float.NaN, -3f, out var odd) && odd.Power is > 0f and <= 1f, "unknown items and uses have no answer, and senseless skill does no harm");

        Check(Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IRangedPace paces), "Gear offers the factors on the game's speeds too");
        var off = new List<string>(); int slowed = 0;
        foreach (GameItem i in weapons)
        {
            WeaponClass kind = i.Uses.First().WeaponClass;
            bool bow = kind is WeaponClass.Bow or WeaponClass.Crossbow;
            foreach (float skill in new[] { 0f, 100f, 330f, float.NaN })
            {
                bool known = paces.TryGetPace(i.Id, 0, skill, 0f, out float arrow, out float draw, out float reload);
                if (known != bow || !bow && (arrow != 1f || draw != 1f || reload != 1f)) { off.Add(i.Id + " is taken for something else"); break; }
                if (!bow) continue;
                ranged.TryGetDraw(i.Id, 0, skill, 0f, out var man); ranged.TryGet(i.Id, 0, out _, out var by, out _, out _);
                // The hit goes with the square of the arrow's speed: that alone has to give Power.
                if (Math.Abs(arrow * arrow - man.Power) > 1e-4f || new[] { arrow, draw, reload }.Any(f => !(f > 0.1f && f <= 1f))) { off.Add(i.Id); break; }
                if (kind == WeaponClass.Bow ? reload != 1f || (man.Power == 1f) != (draw == 1f) : arrow != 1f || draw != 1f || (by == Overhaul.Contracts.Spanning.Hand) != (reload == 1f)) { off.Add(i.Id); break; }
                if (skill == 100f && (arrow < 1f || reload < 1f)) slowed++;
            }
        }
        Check(off.Count == 0 && slowed > 0, $"arrow speed holds Power exactly once, for every bow and crossbow; at skill 100 {slowed} of {bows} are slowed" + Some(off));
        Check(!paces.TryGetPace(null, 0, 100f, 0f, out float a, out float d, out float r) && a == 1f && d == 1f && r == 1f && !paces.TryGetPace("hunting_bow", 7, 100f, 0f, out _, out _, out _), "without an answer all three are 1");
    }

    static void Kinds(List<GameItem> weapons)
    {
        Console.WriteLine("5. Kinds of arms");
        var not = weapons.Where(i => !Items.TryArm(i.Item, out _)).ToList();
        Check(not.All(i => i.Uses.First().WeaponClass is WeaponClass.Arrow or WeaponClass.Bolt or WeaponClass.SlingStone or WeaponClass.Stone or WeaponClass.Boulder or WeaponClass.BallistaBoulder or WeaponClass.BallistaStone or WeaponClass.Banner), "every weapon has one, apart from ammunition and stones" + Some(not.Where(i => i.Uses.First().WeaponClass != WeaponClass.Arrow && i.Uses.First().WeaponClass != WeaponClass.Bolt).Select(i => i.Id).ToList()));
        var kinds = weapons.Except(not).GroupBy(i => { Items.TryArm(i.Item, out ArmKind k); return k; }).OrderBy(g => g.Key).ToList();
        Console.WriteLine("      " + string.Join(", ", kinds.Select(g => $"{g.Key} {g.Count()}")));
        Check(kinds.Count == Arms.All.Length, "and every kind has weapons" + Some(Arms.All.Except(kinds.Select(g => g.Key)).Select(k => k.ToString()).ToList()));
        Check(kinds.All(g => g.Key == ArmKind.Polearm || g.All(i => i.Uses.All(u => (u.WeaponFlags & WeaponFlags.NotUsableWithOneHand) != 0) == g.Key is ArmKind.GreatSword or ArmKind.GreatAxe or ArmKind.GreatHammer or ArmKind.LongSpear || g.Key is ArmKind.Bow or ArmKind.Crossbow or ArmKind.Sling)), "only what needs two hands counts as two-handed, and polearms that cut");
    }

    sealed class Reporter : Overhaul.Contracts.IArmourWorn
    {
        public event Action<int, IReadOnlyList<Overhaul.Contracts.ArmourCondition>> Worn;
        public void Say(params Overhaul.Contracts.ArmourCondition[] spots) => Worn?.Invoke(1, spots);
    }

    static void Toughness(List<GameItem> armours)
    {
        Console.WriteLine($"6. Armour toughness ({armours.Count} pieces)");
        Check(Enum.GetNames<BattleArmour.Spot>().SequenceEqual(Enum.GetNames<Overhaul.Contracts.ArmourSpot>()) && Enum.GetNames<ArmourFails>().SequenceEqual(Enum.GetNames<Overhaul.Contracts.ArmourFailure>()), "our spots and ways to fail are in the contracts' order");
        bool offered = Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IArmourToughness tough);
        Check(offered, "Gear offers it");
        if (!offered) return;
        var slots = new Dictionary<ItemObject.ItemTypeEnum, EquipmentIndex> { [ItemObject.ItemTypeEnum.HeadArmor] = EquipmentIndex.Head, [ItemObject.ItemTypeEnum.BodyArmor] = EquipmentIndex.Body, [ItemObject.ItemTypeEnum.LegArmor] = EquipmentIndex.Leg, [ItemObject.ItemTypeEnum.HandArmor] = EquipmentIndex.Gloves, [ItemObject.ItemTypeEnum.Cape] = EquipmentIndex.Cape };
        ItemModifier fine = Made(ItemQuality.Masterwork), poor = Made(ItemQuality.Poor);
        var wrong = new List<string>(); int spots = 0;
        bool Sound(Overhaul.Contracts.ArmourLimit l) => l.StartsAtJ >= 0f && l.TakesJ > 0f && !float.IsNaN(l.TakesJ) && !float.IsInfinity(l.StartsAtJ);
        foreach (GameItem a in armours)
        {
            if (!slots.TryGetValue(a.Item.ItemType, out EquipmentIndex slot)) continue;
            ArmorComponent c = a.Item.ArmorComponent;
            foreach (Overhaul.Contracts.ArmourSpot spot in Enum.GetValues<Overhaul.Contracts.ArmourSpot>())
            {
                float points = spot switch { Overhaul.Contracts.ArmourSpot.Head => c.HeadArmor, Overhaul.Contracts.ArmourSpot.Neck => slot == EquipmentIndex.Head ? c.HeadArmor : c.BodyArmor, Overhaul.Contracts.ArmourSpot.Arms => c.ArmArmor, Overhaul.Contracts.ArmourSpot.Legs => c.LegArmor, _ => c.BodyArmor };
                float Ask(ItemModifier made, out bool known, out Overhaul.Contracts.ArmourToughness t)
                {
                    var suit = new Equipment(); suit[slot] = new EquipmentElement(a.Item, made);
                    BattleArmour.Follow(1, suit);
                    known = tough.TryGet(1, (int)slot, a.Id, spot, out t);
                    return t.Edge.TakesJ;
                }
                float plain = Ask(null, out bool answers, out var toughness), good = Ask(fine, out _, out _), bad = Ask(poor, out _, out _);
                if (answers != points > 0f) { wrong.Add($"{a.Id}/{spot}"); continue; }
                if (!answers) continue;
                spots++;
                if (!Sound(toughness.Edge) || !Sound(toughness.Point) || !Sound(toughness.Blunt) || toughness.StartCondition != 1f || !(toughness.Keeps >= 0f && toughness.Keeps < 1f)
                    || Math.Abs(good / plain - 1.15f) > 1e-3f || Math.Abs(bad / plain - 0.75f) > 1e-3f) wrong.Add($"{a.Id}/{spot}");
            }
        }
        Check(spots > 500 && wrong.Count == 0, $"every spot with armour points answers sensibly, no other does, and workmanship counts once ({spots} spots)" + Some(wrong));
        ItemObject mail = armours.First(a => a.Item.ItemType == ItemObject.ItemTypeEnum.BodyArmor && a.Item.ArmorComponent.MaterialType == ArmorComponent.ArmorMaterialTypes.Chainmail && !ArmourTable.TryGet(a.Id, out _)).Item;
        const Overhaul.Contracts.ArmourSpot chest = Overhaul.Contracts.ArmourSpot.Chest;
        var worn = new Equipment(); worn[EquipmentIndex.Body] = new EquipmentElement(mail);
        BattleArmour.Follow(1, worn);
        Check(!tough.TryGet(1, (int)EquipmentIndex.Weapon0, mail.StringId, chest, out _) && !tough.TryGet(1, (int)EquipmentIndex.Body, null, chest, out _) && !tough.TryGet(1, 99, mail.StringId, chest, out _) && !tough.TryGet(1, -1, mail.StringId, chest, out _), "a weapon slot, no item and a senseless slot have no answer");
        Check(tough.TryGet(1, (int)EquipmentIndex.Body, mail.StringId, chest, out var rings) && rings.Fails == Overhaul.Contracts.ArmourFailure.RingsTorn, "mail tears");
        BattleArmour.Clear();

        var damage = new Reporter();
        Overhaul.Contracts.Services.Register<Overhaul.Contracts.IArmourWorn>(damage);
        WornTally.Clear();
        GearLogic.BattleStarts(); GearLogic.BattleStarts();
        damage.Say(new Overhaul.Contracts.ArmourCondition(6, "a", chest, 0f), new Overhaul.Contracts.ArmourCondition(6, "a", Overhaul.Contracts.ArmourSpot.Arms, 0.4f));
        Check(WornTally.Line() == "armour worn: 2 spots on 1 men, 1 of them ruined; most on a (2 spots, 80% lost on average, 1 ruined).", "Damage's report is heard once, also in the second battle");
        Overhaul.Contracts.Services.Unregister<Overhaul.Contracts.IArmourWorn>();
        GearLogic.BattleStarts();
        damage.Say(new Overhaul.Contracts.ArmourCondition(6, "a", chest, 0f));
        Check(WornTally.Line().StartsWith("armour worn: 2 spots"), "and no longer once Damage is gone");
        WornTally.Clear();
    }

    /// <summary>The game's way to hand a behaviour its saved data, for one behaviour.</summary>
    sealed class Store : TaleWorlds.CampaignSystem.IDataStore
    {
        public readonly Dictionary<string, object> Kept = new Dictionary<string, object>();
        public bool IsSaving { get; set; }
        public bool IsLoading => !IsSaving;
        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving) { Kept[key] = data; return true; }
            if (!Kept.TryGetValue(key, out object found)) return false;
            data = (T)found; return true;
        }
    }

    static void Lasting(List<GameItem> bodies)
    {
        Console.WriteLine("7. Armour that stays damaged");
        const int body = (int)EquipmentIndex.Body;
        ItemObject coat = bodies[0].Item, other = bodies[1].Item;
        Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IArmourToughness tough);
        float Start(int agent, ItemObject item, Overhaul.Contracts.ArmourSpot spot) => tough.TryGet(agent, body, item.StringId, spot, out var t) ? t.StartCondition : -1f;
        const Overhaul.Contracts.ArmourSpot chest = Overhaul.Contracts.ArmourSpot.Chest, belly = Overhaul.Contracts.ArmourSpot.Abdomen;

        var suit = new Equipment(); suit[body] = new EquipmentElement(coat);
        var lasting = new LastingArmour();
        // Through our bridge, the way Damage reports it; the campaign's part is played by the two rules it uses.
        var damage = new Reporter();
        Overhaul.Contracts.Services.Register<Overhaul.Contracts.IArmourWorn>(damage);
        GearLogic.BattleStarts();
        FieldInfo keeping = typeof(GearLogic).GetField("_keeping", BindingFlags.Static | BindingFlags.NonPublic);
        GearLogic.Keep = (agent, spots) => LastingArmour.Keep(lasting.Armour, "player", LastingArmour.WornBy("me", suit), spots);
        var report = new[] { new Overhaul.Contracts.ArmourCondition(body, coat.StringId, chest, 0.25f), new Overhaul.Contracts.ArmourCondition(body, other.StringId, belly, 0f), new Overhaul.Contracts.ArmourCondition(5, coat.StringId, belly, 0f) };
        keeping.SetValue(null, false); damage.Say(report);
        Check(lasting.Armour.Pieces.Count == 0, "a battle that isn't the campaign's keeps nothing");
        keeping.SetValue(null, true); damage.Say(report); keeping.SetValue(null, false);
        Check(lasting.Armour.Pieces.Count == 1 && lasting.Armour.Condition("me", body, coat.StringId, (int)chest) == 0.25f && lasting.Armour.Condition("me", body, coat.StringId, (int)belly) == 1f, "Damage's report stays with the hero's own piece; what he only borrowed is left out");
        var first = LastingArmour.Keep(lasting.Armour, "player", LastingArmour.WornBy("me", suit), new[] { (body, coat.StringId, 3, 0f), (body, coat.StringId, 2, 0.1f) });
        var second = LastingArmour.Keep(lasting.Armour, "player", LastingArmour.WornBy("me", suit), new[] { (body, coat.StringId, 3, 0f) });
        Check(first.Count == 1 && first[0] == (body, 3) && second.Count == 0, "a spot counts as ruined once, in the battle that did it");
        var unruined = new LastingArmour();
        LastingArmour.Keep(unruined.Armour, "player", LastingArmour.WornBy("me", suit), new[] { (body, coat.StringId, 2, 0f) });
        typeof(ItemObject).GetProperty("TierfOverride", All).SetValue(coat, 4f); // without a running game an item can't work out its tier or price
        typeof(ItemObject).GetProperty("Value", All).SetValue(coat, 10000);
        float[] guarded = BattleArmour.AllPoints(coat, EquipmentIndex.Body);
        var bill = new RepairBill(LastingArmour.Jobs(unruined.Armour, "me", "Anna", suit), 6);
        Check(guarded[0] == 0f && guarded[2] > 0f && bill.Lines.Count == 1 && bill.Total > 0 && bill.Total < 10000 * Tuning.ArmourRepairShare, $"a real coat gets a price ({bill.Total} for a ruined chest, if it were worth 10,000)");
        lasting = new LastingArmour(); LastingArmour.Keep(lasting.Armour, "player", LastingArmour.WornBy("me", suit), new[] { (body, coat.StringId, 2, 0.25f) });
        GearLogic.Keep = null; Overhaul.Contracts.Services.Unregister<Overhaul.Contracts.IArmourWorn>(); GearLogic.BattleStarts(); WornTally.Clear();

        var store = new Store { IsSaving = true };
        lasting.SyncData(store); store.IsSaving = false;
        var again = new LastingArmour(); again.SyncData(store);
        Check(store.Kept.Count == 1 && store.Kept["gear"] is List<string> && again.Armour.Condition("me", body, coat.StringId, (int)chest) == 0.25f, "the save gets one list of text, and it comes back the same");
        var fresh = new LastingArmour(); fresh.SyncData(new Store());
        Check(fresh.Armour.Pieces.Count == 0, "a campaign saved without it starts with whole armour");

        BattleArmour.Follow(3, suit, LastingArmour.Conditions(again.Armour, "me", LastingArmour.WornBy("me", suit)));
        BattleArmour.Follow(4, suit);
        Check(Start(3, coat, chest) == 0.25f && Start(3, coat, belly) == 1f && Start(4, coat, chest) == 1f && BattleArmour.Start(99, body, coat.StringId, BattleArmour.Spot.Chest) == 1f && BattleArmour.Start(3, body, other.StringId, BattleArmour.Spot.Chest) == 1f && BattleArmour.Start(3, 99, coat.StringId, BattleArmour.Spot.Chest) == 1f, "Damage is told how the piece starts the next battle, for this man, piece and spot only");
        BattleArmour.Follow(3, suit);
        Check(Start(3, coat, chest) == 1f, "a newcomer with the same number starts whole");
        var better = new Equipment(); better[body] = new EquipmentElement(other);
        Check(LastingArmour.Conditions(again.Armour, "me", LastingArmour.WornBy("me", better)) == null, "and so does another piece");
        BattleArmour.Clear();
        // Without settings.txt in the module's folder: the very method the game's start asks.
        var settings = (Switches)typeof(OverhaulGear.SubModule).GetMethod("Settings", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Check(!settings.LastingArmour, "without a settings.txt lasting armour is off");
        Check(GearLogic.Begin == null && GearLogic.Meet == null && GearLogic.Keep == null, "without a campaign that asks for it nothing is kept: custom battles start whole");
        Check(again.Begin() == false, "nothing runs before the campaign is up");
    }

    static string Some(List<string> wrong) => wrong.Count == 0 ? "" : $" ({wrong.Count} wrong: {string.Join(", ", wrong.Take(5))})";
}
