using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Overhaul.Contracts;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>
/// The built Gear module in place of our stopgap: whose stats a hit uses, and that nothing about a hit changes with it. It is found by name,
/// so this check still builds without it. When Gear changes one of the names below, only this file needs work.
/// </summary>
static class RealGear
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>Passes every question on to Gear and writes it down.</summary>
    class Listener : IWeaponPhysics
    {
        public IWeaponPhysics Gear;
        public readonly List<string> Asked = new List<string>();
        public bool TryGet(string itemId, int usage, out WeaponPhysics stats) { bool known = Gear.TryGet(itemId, usage, out stats); Asked.Add($"{itemId}/{usage} {known}"); return known; }
        public bool TryGetCarried(int agent, int slot, int usage, out WeaponPhysics stats) { bool known = Gear.TryGetCarried(agent, slot, usage, out stats); Asked.Add($"{agent}:{slot}/{usage} {known}"); return known; }
    }

    public static void Run(string folder)
    {
        if (folder == null) { Console.WriteLine("      not tried with the real Gear module: add --gear <its build folder>"); return; }
        Assembly module = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulGear.dll"));
        MethodInfo gearConnects = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulGear.Contracts.dll")).GetType("OverhaulGear.Contracts.Bridge", true).GetMethod("Connect");
        MethodInfo weConnect = AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName("OverhaulDamage.Contracts")).GetType("OverhaulDamage.Contracts.Bridge", true).GetMethod("Connect");
        Console.WriteLine("      with the real Gear module, version " + module.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

        // Whoever comes first, Gear's answers count.
        IWeaponPhysics Now() { Services.TryGet(out IWeaponPhysics found); return found; }
        IWeaponPhysics ours = Now();
        gearConnects.Invoke(null, null);
        bool second = Now().GetType().Assembly.GetName().Name == "OverhaulGear.Contracts";
        Services.Unregister<IWeaponPhysics>(); gearConnects.Invoke(null, null); weConnect.Invoke(null, null);
        IWeaponPhysics gear = Now();
        Checks.Check(second && gear.GetType().Assembly.GetName().Name == "OverhaulGear.Contracts" && ours.GetType().Assembly.GetName().Name == "OverhaulDamage.Contracts", "Gear's stats replace our stopgap, whichever module starts first");

        // A bastard sword: use 0 in one hand, use 1 in both, with different lengths and balance.
        ItemObject item = Checks.Weapon(WeaponClass.OneHandedSword, 1.7f, 100, 0.13f, 0.3f, 3.6f, 3f, DamageTypes.Cut).Item;
        WeaponComponentData both = Checks.Weapon(WeaponClass.TwoHandedSword, 1.7f, 110, 0.13f, 0.44f, 3.7f, 3f, DamageTypes.Cut).CurrentUsageItem;
        Checks.Set(both, "WeaponFlags", WeaponFlags.MeleeWeapon | WeaponFlags.NotUsableWithOneHand);
        item.WeaponComponent.AddWeapon(both, null);
        Checks.Set(item, "TierfOverride", 7f); item.StringId = "check_bastard_sword";
        var objects = TaleWorlds.ObjectSystem.MBObjectManager.Instance; objects.RegisterPresumedObject(item);
        MissionWeapon Piece(ItemQuality? made, int usage)
        {
            ItemModifier modifier = null;
            if (made.HasValue) { modifier = new ItemModifier(); Checks.Set(modifier, "ItemQuality", made.Value); }
            return new MissionWeapon(item, modifier, null) { CurrentUsageIndex = usage };
        }

        Agent attacker = Checks.Person(21, new Equipment()), victim = Checks.Person(22, new Equipment());
        Type battle = module.GetType("OverhaulGear.BattleArms", true);
        object arms = battle.GetField("Arms", Any).GetValue(null);
        var slots = new MissionEquipment(); slots[1] = Piece(ItemQuality.Legendary, 0);
        battle.GetMethod("Follow", Any).Invoke(null, new object[] { 21, slots });

        bool Same(WeaponPhysics s, WeaponComponentData use) { Weapon w = Weapons.FromItem(item, use); return s.WeightKg == w.WeightKg && s.LengthM == w.LengthM && s.Balance == w.Balance && s.Condition == 1f; }
        bool knowsOne = gear.TryGetCarried(21, 1, 0, out WeaponPhysics one), knowsTwo = gear.TryGetCarried(21, 1, 1, out WeaponPhysics two);
        Checks.Check(knowsOne && Same(one, item.Weapons[0]) && knowsTwo && Same(two, both) && one.LengthM != two.LengthM && one.Balance != two.Balance, "it knows the sword in his hand, and each grip has its own length and balance");
        Checks.Check(gear.TryGet(item.StringId, 1, out WeaponPhysics plain) && Math.Abs(plain.Quality - 1f) < 0.001f && Math.Abs(two.Quality - 1.25f) < 0.001f, $"a legendary piece of the top tier goes above 1 ({two.Quality:0.00}), and that does no harm here");

        var ask = new Listener { Gear = gear }; Services.Register<IWeaponPhysics>(ask);
        void Hit(MissionWeapon with, StrikeType how, int slot, bool missile = false) =>
            Checks.Hit(victim, with, BoneBodyPartType.Chest, how, how == StrikeType.Thrust ? DamageTypes.Pierce : DamageTypes.Cut, 10f, 0, attacker: attacker, missile: missile, slot: slot);
        bool Asked(params string[] what) { bool same = ask.Asked.SequenceEqual(what); ask.Asked.Clear(); return same; }
        Hit(Piece(null, 0), StrikeType.Swing, 1); bool first = Asked("21:1/0 True");
        Hit(Piece(null, 1), StrikeType.Swing, 1);
        Checks.Check(first && Asked("21:1/1 True"), "a hit asks for his own piece, in the grip he hit with");
        Hit(Piece(null, 0), StrikeType.Thrust, 1, missile: true);
        Checks.Check(Asked("check_bastard_sword/0 True"), "a missile asks for a plain piece only");
        Hit(Piece(null, 0), StrikeType.Swing, 3);
        Checks.Check(Asked("21:3/0 False", "check_bastard_sword/0 True"), "for an empty slot it falls back on a plain piece");
        slots[1] = Piece(ItemQuality.Poor, 0); Hit(Piece(null, 0), StrikeType.Swing, 1); bool between = Asked("21:1/0 False", "check_bastard_sword/0 True");
        arms.GetType().GetMethod("Reread").Invoke(arms, null); Hit(Piece(null, 0), StrikeType.Swing, 1);
        Checks.Check(between && Asked("21:1/0 True"), "and so it does from a pick-up until the next step of the battle");

        // Exactly the same hits, with the same luck, with and without Gear.
        FieldInfo luck = typeof(OverhaulDamage.SubModule).Assembly.GetType("OverhaulDamage.HitInput", true).GetField("_random", Any), strike = luck.DeclaringType.GetField("_strike", Any);
        List<float> Fight(IWeaponPhysics stats, out Dictionary<ItemQuality, float> sharp)
        {
            Services.Register(stats); sharp = new Dictionary<ItemQuality, float>(); var results = new List<float>();
            foreach (ItemQuality made in Enum.GetValues<ItemQuality>())
                for (int usage = 0; usage < 2; usage++)
                    foreach (StrikeType how in new[] { StrikeType.Swing, StrikeType.Thrust })
                    {
                        slots[1] = Piece(made, usage); arms.GetType().GetMethod("Reread").Invoke(arms, null);
                        luck.SetValue(null, new Random(5));
                        for (int i = 0; i < 100; i++) { Hit(Piece(made, usage), how, 1); HitResult r = Checks.Pending(victim); results.Add(r.Wound); results.Add(r.Blow); }
                        if (usage == 0 && how == StrikeType.Swing) sharp[made] = ((Strike)strike.GetValue(null)).Sharpness;
                    }
            return results;
        }
        List<float> without = Fight(ours, out var alone), with = Fight(gear, out var beside);
        Checks.Check(with.Count == 4800 && with.All(x => x >= 0f) && with.Max() > 0f && with.SequenceEqual(without), $"{with.Count / 2} hits of every workmanship, grip and kind do exactly the same with Gear as without");
        float edge = 3.6f / Tuning.GoodEdgeFactor;
        Checks.Check(Enum.GetValues<ItemQuality>().All(q => Math.Abs(beside[q] - edge * (1f + Tuning.WorkmanshipEdge * Tuning.WorkmanshipStep[(int)q])) < 0.0001f && beside[q] == alone[q]), $"workmanship counts once: poor x {beside[ItemQuality.Poor]:0.00}, plain x {beside[ItemQuality.Common]:0.00}, legendary x {beside[ItemQuality.Legendary]:0.00}");
        Services.Register(gear);
        Materials();
        Bows();
        Armour(module);
    }

    /// <summary>How much armour takes, from Gear, and what was worn at the end of a battle, to Gear. From Gear 0.2.0 on.</summary>
    static void Armour(Assembly module)
    {
        Type battle = module.GetType("OverhaulGear.BattleArmour"), tally = module.GetType("OverhaulGear.WornTally");
        if (battle == null || tally == null) { Console.WriteLine("      this Gear has no armour toughness yet"); return; }
        EquipmentElement scale = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, body: 48); Checks.Set(scale.Item, "Weight", 17f); scale.Item.StringId = "check_scale";
        var worn = new Equipment(); worn[EquipmentIndex.Body] = scale;
        Agent man = Checks.Person(24, worn); WithCombat.Forget(man);
        MethodInfo follow = battle.GetMethod("Follow", Any); // newer ones may take more, and need none of it
        follow.Invoke(null, follow.GetParameters().Select((p, i) => i == 0 ? 24 : i == 1 ? worn : p.HasDefaultValue ? p.DefaultValue : null).ToArray());
        ArmourPiece chest = Soldiers.Of(man).Armour[(int)BodyPart.Chest].Single();
        OverhaulDamage.Rules.ArmourToughness plain = OverhaulDamage.Rules.ArmourToughness.Of(ArmourMaterial.Scale, 48f);
        bool Near(float a, float b) => Math.Abs(a - b) < 0.35f * b;
        Checks.Check(Near(chest.Toughness.Edge.TakesJ, plain.Edge.TakesJ) && Near(chest.Toughness.Blunt.TakesJ, plain.Blunt.TakesJ) && Near(chest.Toughness.Point.StartsAtJ, plain.Point.StartsAtJ), $"Gear's toughness of heavy scale is used and close to our own table: edge {chest.Toughness.Edge.TakesJ:0} against {plain.Edge.TakesJ:0} J, blunt {chest.Toughness.Blunt.TakesJ:0} against {plain.Blunt.TakesJ:0}");

        // The end of a battle, Gear first: it must have heard of everybody before it clears up.
        ((Action)module.GetType("OverhaulGear.GearLogic", true).GetField("BattleStarts", Any).GetValue(null))();
        tally.GetMethod("Clear", Any).Invoke(null, null);
        string Line() => (string)tally.GetMethod("Line", Any).Invoke(null, null);
        chest.Wear = 1f; var ours = new InjuryLogic();
        typeof(InjuryLogic).GetMethod("OnEndMissionInternal", Any).Invoke(ours, null);
        string heard = Line(); ours.OnRemoveBehavior(); string told = Line();
        WithCombat.Forget(man);
        Lasting(module, scale);
        Checks.Check(heard.StartsWith("armour worn: 1 spots on 1 men, 1 of them ruined") && told == heard, "Gear hears of a man still standing when the mission ends, before anything is removed, and once: " + heard);
    }

    /// <summary>Heroes who come with damaged armour, through Gear's own battle logic: from Gear 0.3.0 on. Lasting damage off and on.</summary>
    static void Lasting(Assembly module, EquipmentElement scale)
    {
        Type logic = module.GetType("OverhaulGear.GearLogic", true); FieldInfo begin = logic.GetField("Begin", Any), meet = logic.GetField("Meet", Any), keep = logic.GetField("Keep", Any);
        if (begin == null) { Console.WriteLine("      this Gear keeps no damage after a battle yet"); return; }
        var kept = new Dictionary<(int man, int spot), float>(); int reports = 0, asked = 0;
        float[][] Start() { var by = new float[5][]; by[(int)EquipmentIndex.Body - (int)EquipmentIndex.Head] = Enumerable.Repeat(0.6f, 7).ToArray(); return by; }
        void Keep(int man, IEnumerable<(int Slot, string ItemId, int Spot, float Condition)> spots) { reports++; foreach (var s in spots) kept[(man, s.Spot)] = s.Condition; }
        meet.SetValue(null, (Func<Agent, float[][]>)(a => a.Index == 26 ? null : Start())); keep.SetValue(null, (Action<int, IEnumerable<(int Slot, string ItemId, int Spot, float Condition)>>)Keep);
        var before = Hooks.Toughness; Hooks.Toughness = (a, b, c, d) => { if (a >= 0) asked++; return before(a, b, c, d); };
        const int chest = (int)BodyPart.Chest;
        foreach (bool on in new[] { false, true })
        {
            begin.SetValue(null, (Func<bool>)(() => on)); kept.Clear(); reports = asked = 0;
            var gear = (MissionLogic)Activator.CreateInstance(logic); var ours = new InjuryLogic();
            ours.OnCreated(); gear.OnCreated();
            var worn = new Equipment(); worn[EquipmentIndex.Body] = scale;
            Agent[] men = { Checks.Person(25, worn), Checks.Person(26, worn), Checks.Person(27, worn) }; // comes worn and is hit; comes whole and is hit; comes worn and isn't
            var props = new AgentDrivenProperties();
            foreach (Agent man in men) { ours.OnAgentBuild(man, null); MissionGameModels.Current.AgentStatCalculateModel.UpdateAgentStats(man, props); Soldiers.FitnessOf(man.Index); } // ours first, and the game asks for his stats
            bool early = asked > 0;
            foreach (Agent man in men) gear.OnAgentBuild(man, null);
            HitResult First(Agent man)
            {
                typeof(OverhaulDamage.SubModule).Assembly.GetType("OverhaulDamage.HitInput", true).GetField("_random", Any).SetValue(null, new Random(5));
                Checks.Hit(man, Checks.Weapon(WeaponClass.TwoHandedMace, 2.2f, 120, 0.4f, 0.96f, 3f, 0.5f, DamageTypes.Blunt), BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Blunt, 24f, 48, attacker: Checks.Person(28, new Equipment()));
                return Checks.Pending(man);
            }
            HitResult one = First(men[0]), two = First(men[1]);
            ArmourPiece his = Soldiers.Of(men[0]).Armour[chest].Single(), whole = Soldiers.Of(men[1]).Armour[chest].Single();
            float came = 1f - his.Wear; his.Wear += 0.2f; whole.Wear += 0.2f;
            typeof(InjuryLogic).GetMethod("OnEndMissionInternal", Any).Invoke(ours, null); gear.OnRemoveBehavior(); ours.OnRemoveBehavior();
            bool Is(int man, float value) => kept.TryGetValue((man, chest), out float c) && Math.Abs(c - value) < 0.001f;
            if (on) Checks.Check(!early && Math.Abs(came - 0.6f) < 0.001f && one.Damage > two.Damage && reports == 2 && Is(25, 0.4f) && Is(26, 0.8f) && !kept.Keys.Any(k => k.man == 27),
                $"lasting damage on: nobody's armour is asked about before Gear has met him; at 0.6 it protects as worn from the first hit ({one.Damage:0} damage against {two.Damage:0}), 0.2 more lost is reported as 0.4, and a man who came worn and wasn't hit isn't reported");
            else Checks.Check(!early && came == 1f && one.Damage == two.Damage && reports == 0, "lasting damage off: everyone's armour starts whole, and Gear keeps nothing");
        }
        Hooks.Toughness = before; foreach (FieldInfo f in new[] { begin, meet, keep }) f.SetValue(null, null);
    }

    /// <summary>Gear's own figures for bows and arrows, on a man's stats and in a hit.</summary>
    static void Bows()
    {
        if (!Services.TryGet(out IRangedPace pace) || !Services.TryGet(out IRangedWeapons ranged)) { Checks.Check(false, "Gear publishes its bows and their speeds"); return; }
        Action done = WithRanged.Skills();
        MissionWeapon heavy = WithRanged.Shooter("check_noble_bow", WeaponClass.Bow, WeaponClass.Arrow, 95), light = WithRanged.Shooter("check_hunting_bow", WeaponClass.Bow, WeaponClass.Arrow, 40), windlass = WithRanged.Shooter("check_windlass", WeaponClass.Crossbow, WeaponClass.Bolt, 105);
        MissionWeapon plain = WithRanged.Arrow("check_plain_arrows"), bodkin = WithRanged.Arrow("check_bodkin_arrows");
        var objects = TaleWorlds.ObjectSystem.MBObjectManager.Instance; foreach (MissionWeapon w in new[] { heavy, light, windlass, plain, bodkin }) { Checks.Set(w.Item, "TierfOverride", 4f); objects.RegisterPresumedObject(w.Item); }
        AgentStatCalculateModel model = MissionGameModels.Current.AgentStatCalculateModel;
        AgentDrivenProperties Stats(Agent man, int skill) { PlainStats.Skill = PlainStats.Everywhere = skill; var p = new AgentDrivenProperties(); model.UpdateAgentStats(man, p); return p; }
        Agent noble = RealCombat.Armed(41, heavy), hunter = RealCombat.Armed(42, light), arbalist = RealCombat.Armed(43, windlass);
        AgentDrivenProperties weak = Stats(noble, 100), able = Stats(noble, 330), easy = Stats(hunter, 100), slow = Stats(arbalist, 100);
        ranged.TryGetDraw("check_noble_bow", 0, 100f, 0f, out BowDraw draw);
        Checks.Check(weak.MissileSpeedMultiplier < 0.8f && weak.ThrustOrRangedReadySpeedMultiplier < 1f && Math.Abs(weak.MissileSpeedMultiplier * weak.MissileSpeedMultiplier - draw.Power) < 0.0001f, $"the strongest bow at skill 100: arrows x {weak.MissileSpeedMultiplier:0.00}, drawing x {weak.ThrustOrRangedReadySpeedMultiplier:0.00}, and the square of the first is Gear's Power, counted once");
        Checks.Check(able.MissileSpeedMultiplier == 1f && able.ThrustOrRangedReadySpeedMultiplier == 1f && easy.MissileSpeedMultiplier == 1f && easy.ThrustOrRangedReadySpeedMultiplier == 1f, "at skill 330, and with a hunting bow at 100, the game's speeds stay");
        Checks.Check(slow.MissileSpeedMultiplier == 1f && slow.ReloadSpeed < 0.6f, $"a heavy crossbow reloads at x {slow.ReloadSpeed:0.00}");
        Stats(noble, 100); float hit = WithRanged.Magnitude(noble, plain, 98f, weak.MissileSpeedMultiplier);
        Checks.Check(Math.Abs(hit - 98f * draw.Power) < 0.05f, $"the game's own hit then has {hit:0} instead of {98f * 1.11f:0} points");
        HitResult a = WithRanged.Shot(hunter, noble, plain, 60f), b = WithRanged.Shot(hunter, noble, bodkin, 60f);
        Checks.Check(ranged.TryGetArrow("check_bodkin_arrows", out float sharp, out float wound) && Math.Abs(b.Wound / a.Wound - wound * MathF.Pow(sharp, Tuning.PierceWoundPower)) < 0.0001f && a.Bruise == b.Bruise, $"bodkins: sharpness x {sharp:0.00}, wound x {wound:0.00}");
        foreach (Agent man in new[] { noble, hunter, arbalist }) WithCombat.Forget(man);
        PlainStats.Skill = 0; PlainStats.Everywhere = 100; done();
    }

    /// <summary>Gear's list of corrected armour, piece by piece: how the game files it, and what it should count as.</summary>
    static void Materials()
    {
        const ArmorComponent.ArmorMaterialTypes Cloth = ArmorComponent.ArmorMaterialTypes.Cloth, Leather = ArmorComponent.ArmorMaterialTypes.Leather, Mail = ArmorComponent.ArmorMaterialTypes.Chainmail, Plate = ArmorComponent.ArmorMaterialTypes.Plate;
        const EquipmentIndex Body = EquipmentIndex.Body, Cape = EquipmentIndex.Cape;
        var listed = new List<(string id, EquipmentIndex slot, ArmorComponent.ArmorMaterialTypes filed, ArmourMaterial real)>
        {
            ("battania_brass_plate_armor", Body, Plate, ArmourMaterial.Plate), ("studded_leather_over_aketon", Body, Leather, ArmourMaterial.Scale),
            ("northern_lamellar_armor", Body, Cloth, ArmourMaterial.Leather), ("chainmail_shoulder_armor_b", Cape, Plate, ArmourMaterial.Mail),
        };
        foreach (string id in new[] { "battania_warlord_pauldrons", "noble_pauldron", "noble_pauldron_with_cape", "noble_pauldron_with_scarf", "pauldron_with_cape", "a_pauldron_cape_b", "a_pauldron_cape_c", "studded_imperial_neckguard", "empire_plate_armor_shoulder_a", "empire_plate_armor_shoulder_b" })
            listed.Add((id, Cape, Plate, ArmourMaterial.Plate));
        string[] layered = { "battania_mercenary_armor", "aserai_scale_armor_on_chain", "brass_lamellar_over_mail", "coat_of_plates_over_mail" };
        ArmourMaterial Rule(EquipmentIndex slot, ArmorComponent.ArmorMaterialTypes filed) => filed == Plate ? ArmourMaterial.Scale : (ArmourMaterial)(int)filed;

        bool there = Services.TryGet(out IArmourMaterials list);
        string wrong = string.Join(", ", listed.Where(p => WithCombat.Worn(p.id, p.filed, p.slot) != p.real).Select(p => p.id));
        Checks.Check(there && listed.Count == 14 && wrong == "", "all 14 pieces on Gear's list count as what it says" + (wrong == "" ? "" : ", but not " + wrong));
        string[] own = Tuning.ScaleOverMailItems; Tuning.ScaleOverMailItems = new string[0];
        Checks.Check(layered.All(id => list.TryGet(id, out ArmourKind kind) && kind == ArmourKind.ScaleOverMail && WithCombat.Worn(id, Mail) == ArmourMaterial.ScaleOverMail), "Gear lists the four pieces of scale over mail as well, and ours isn't needed for them");
        Tuning.ScaleOverMailItems = own;
        Checks.Check(WithCombat.Worn("khuzait_leather_stitched", Leather) == ArmourMaterial.Leather && WithCombat.Worn("desert_lamellar", Plate) == ArmourMaterial.Scale, "pieces that aren't listed keep our rule");
        Services.Unregister<IArmourMaterials>();
        Checks.Check(listed.All(p => WithCombat.Worn(p.id, p.filed, p.slot) == Rule(p.slot, p.filed)), "without Gear's list, all 14 are what they were");
        if (there) Services.Register(list);
    }
}
