using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Overhaul.Contracts;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>What changes when a Combat module is there, with a stand-in for it. Attacker 3 against victim 1 is the hit it knows about.</summary>
static class WithCombat
{
    class Combat : IHitDefence, ICombatPace
    {
        public float? Strain;
        public HitDefence Met = HitDefence.Overpowered;
        public Dictionary<int, CombatPace> Paces = new Dictionary<int, CombatPace>();
        public bool TryGetDefence(int a, int v, out HitDefence met) { met = Met; return a == 3 && v == 1 && Strain.HasValue; }
        public bool TryGetStrain(int a, int v, out float strain) { strain = Strain ?? 0; return a == 3 && v == 1 && Strain.HasValue; }
        public bool TryGet(int agent, out CombatPace pace) => Paces.TryGetValue(agent, out pace);
    }

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run(MissionGameModels models)
    {
        var combat = new Combat();
        Services.Register<IHitDefence>(combat); Services.Register<ICombatPace>(combat);
        var helmet = new Equipment(); helmet[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 47);
        Agent victim = Checks.Person(1, helmet), attacker = Checks.Person(3, new Equipment()), other = Checks.Person(4, new Equipment());

        Stats(attacker);
        Materials();
        Guards(combat, victim, attacker, other);
        Paces(models, combat, victim, other);
        Aims(models);
        WithRanged.Run(models);
        Blows();
        Pushes(victim, attacker, other);
        TiredAndOpen.Tired();
        TiredAndOpen.Openings();
        TiredAndOpen.Afresh(); TiredAndOpen.Toughness();
        TiredAndOpen.LastBlows();
    }

    internal static void Forget(Agent who) => typeof(Soldiers).GetMethod("Forget", Any).Invoke(null, new object[] { who });

    /// <summary>A stand-in for Gear: slot 2 of soldier 3 holds a piece of 3 kg, a plain one weighs 1 kg, and it knows only the first two uses.</summary>
    class Arms : IWeaponPhysics
    {
        public readonly List<string> Asked = new List<string>();
        public bool TryGet(string itemId, int usage, out WeaponPhysics stats) { Asked.Add($"{itemId}/{usage}"); stats = new WeaponPhysics(1f, 1f, 0.5f, 0.5f, 1f); return usage < 2; }
        public bool TryGetCarried(int agent, int slot, int usage, out WeaponPhysics stats) { Asked.Add($"{agent}:{slot}/{usage}"); stats = new WeaponPhysics(3f, 1f, 0.5f, 1.2f, 1f); return agent == 3 && slot == 2 && usage < 2; }
    }

    /// <summary>A stand-in for Gear's list: it knows pieces named after a kind, and gives one answer that makes no sense.</summary>
    class Known : IArmourMaterials
    {
        public bool TryGet(string id, out ArmourKind made)
        {
            if (id == "wrong") { made = (ArmourKind)9; return true; }
            return Enum.TryParse(id, out made);
        }
    }

    /// <summary>What a soldier's piece of armour counts as, when the game files it like this.</summary>
    internal static ArmourMaterial Worn(string id, ArmorComponent.ArmorMaterialTypes filed, EquipmentIndex slot = EquipmentIndex.Body)
    {
        EquipmentElement piece = Checks.Piece(filed, body: 42); piece.Item.StringId = id;
        var worn = new Equipment(); worn[slot] = piece;
        Agent man = Checks.Person(5, worn); ArmourMaterial made = Soldiers.Of(man).Armour[(int)BodyPart.Shoulders].Single().Material; Forget(man);
        return made;
    }

    static void Materials()
    {
        const ArmorComponent.ArmorMaterialTypes Plate = ArmorComponent.ArmorMaterialTypes.Plate, Mail = ArmorComponent.ArmorMaterialTypes.Chainmail;
        Checks.Check(Worn("Plate", Plate) == ArmourMaterial.Scale && Worn("Scale", Mail) == ArmourMaterial.Mail, "without Gear's list, the game's own filing and our rule count");
        Checks.Check(Tuning.ScaleOverMailItems.Length == 4 && Tuning.ScaleOverMailItems.All(id => Worn(id, Mail) == ArmourMaterial.ScaleOverMail), "our own four pieces of scale over mail count as both layers");
        Services.Register<IArmourMaterials>(new Known());
        string[] own = Tuning.ScaleOverMailItems; Tuning.ScaleOverMailItems = new[] { "Cloth", "wrong" };
        Checks.Check(Worn("Cloth", Mail) == ArmourMaterial.Cloth, "Gear's answer wins over our own four");
        Tuning.ScaleOverMailItems = own;
        Checks.Check(Worn("Plate", Plate) == ArmourMaterial.Plate, "with it, a listed breastplate stays solid on the body");
        string[] kinds = Enum.GetNames<ArmourKind>();
        Checks.Check(kinds.Length >= 5 && kinds.All(k => Worn(k, Mail).ToString() == k && Worn(k, Plate).ToString() == k), "every kind it can name reaches us under the same name: " + string.Join(", ", kinds));
        Checks.Check(Worn("other", Plate) == ArmourMaterial.Scale && Worn("other", Mail) == ArmourMaterial.Mail && Worn("wrong", Mail) == ArmourMaterial.Mail && Worn("wrong", Plate) == ArmourMaterial.Scale, "a piece that isn't listed, or a senseless answer, leaves our rule in place");
        Services.Unregister<IArmourMaterials>();
        Checks.Check(Worn("Plate", Plate) == ArmourMaterial.Scale, "and so it is again when the list goes");
    }

    static void Stats(Agent attacker)
    {
        Services.TryGet(out IWeaponPhysics ours);
        MissionWeapon axe = Checks.Weapon(WeaponClass.OneHandedAxe, 2f, 70, 0.1f, 0.35f, 3f, 2f, DamageTypes.Cut), knife = Checks.Weapon(WeaponClass.ThrowingKnife, 0.3f, 30, 0.01f, 0.1f, 2f, 2f, DamageTypes.Cut);
        var objects = TaleWorlds.ObjectSystem.MBObjectManager.Instance ?? TaleWorlds.ObjectSystem.MBObjectManager.Init();
        objects.RegisterType<ItemObject>("Item", "Items", 4); axe.Item.StringId = "check_axe"; Checks.Set(axe.Item, "TierfOverride", 4f); objects.RegisterPresumedObject(axe.Item);
        Checks.Check(ours.TryGet("check_axe", 0, out WeaponPhysics plain) && plain.WeightKg == 2f && Math.Abs(plain.LengthM - 0.7f) < 0.001f && Math.Abs(plain.Balance - 0.5f) < 0.001f && Math.Abs(plain.Quality - 0.5f) < 0.001f && plain.Condition == 1f, "without Gear, a plain piece is worked out from the game's item, as before");
        Checks.Check(!ours.TryGet("check_axe", 1, out _) && !ours.TryGet("check_axe", -1, out _) && !ours.TryGet("nothing", 0, out _) && !ours.TryGet(null, 0, out _) && !ours.TryGetCarried(3, 0, 0, out _), "it knows no use the item doesn't have, and nobody's own piece");
        Checks.Check(Hooks.WeaponStats("check_axe", 0, 3, 2) == null, "and our own hits don't ask it");

        var gear = new Arms(); Services.Register<IWeaponPhysics>(gear);
        Agent victim = Checks.Person(2, new Equipment());
        float Kg(bool missile, int slot) { gear.Asked.Clear(); Checks.Hit(victim, missile ? knife : axe, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, 10f, 0, attacker: attacker, missile: missile, slot: slot); return Checks.Pending(victim).Blow; }
        // The blow gives away the mass behind the hit: joules x kg / (kg + 1.5) x 0.15.
        float Blow(float joules, float kg) => joules * kg / (kg + Tuning.BodyKg) * Tuning.BlowShare[(int)DamageKind.Pierce];
        float Stab(float kg) => Blow(10f / Tuning.ThrustMagnitudePerJoule * new Weapon(kg, 1f, 0.5f).StabShare(false), kg + Tuning.ArmKg);
        bool Near(float a, float b) => Math.Abs(a - b) < 0.01f * Math.Max(1f, b);
        Checks.Check(Near(Kg(false, 2), Stab(3f)) && gear.Asked.SequenceEqual(new[] { "3:2/0" }), "with Gear, a hit uses the very piece in his hand");
        Checks.Check(Near(Kg(false, 1), Stab(1f)) && gear.Asked.SequenceEqual(new[] { "3:1/0", "check_axe/0" }), "a piece Gear doesn't know yet counts as a plain one");
        float thrown = Kg(true, 2);
        Checks.Check(Near(thrown, Blow(10f * knife.CurrentUsageItem.ThrustDamageFactor * Tuning.JoulesPerMissileDamage, 1f)) && gear.Asked.SequenceEqual(new[] { knife.Item.StringId + "/0" }), "a missile never asks for a slot: its number means something else");
        Checks.Check(Hooks.WeaponStats("check_axe", 2, 3, 2) == null && Hooks.WeaponStats("check_axe", 1, -1, -1)?.WeightKg == 1f, "the use is passed on, and without any answer our own numbers count");
        Services.Register(ours);
        Forget(victim);
    }

    static void Guards(Combat combat, Agent victim, Agent attacker, Agent other)
    {
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt);
        // The game's own step, which asks our model.
        float Left(Agent by, bool crush) { float left = 0.8f; AttackCollisionData hit = default; MissionCombatMechanicsHelper.UpdateMomentumRemaining(ref left, default, in hit, by, victim, in mace, crush); return left / 0.8f; }
        // The game multiplies the hit's strength by what is left, then asks our rules.
        float Blow(float left) { Checks.Hit(victim, mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, 24f * left, 47, attacker: attacker); return Checks.Pending(victim).Blow; }
        bool Near(float a, float b) => Math.Abs(a - b) < 0.01f * Math.Max(1, b);

        Checks.Check(Near(Left(attacker, true), 0.3f), "a crushed guard Combat says nothing about leaves the game's 30%");
        float whole = Blow(1);
        combat.Strain = 2f;
        float left = Left(attacker, true);
        Checks.Check(Near(left, 0.5f), "at strain 2, half the force is left");
        Checks.Check(Near(Blow(left), whole / 2), $"and the blow that lands is half as strong, not a quarter ({whole:0} J, {Blow(left):0} J)");
        combat.Strain = 1.25f; float light = Left(attacker, true); combat.Strain = 3.2f; float heavy = Left(attacker, true);
        Checks.Check(Near(light, 0.2f) && Near(heavy, 0.6875f), "20% at strain 1.25, 69% at 3.2");
        Checks.Check(Near(Left(other, true), 0.3f) && Left(attacker, false) == 0f, "other attacks, and what is left after the hit itself, stay the game's");
        combat.Met = HitDefence.Open; combat.Strain = 5f;
        Checks.Check(Left(attacker, true) == 1f && Near(Blow(1f), whole), "an attack that went past the guard keeps all its force");
        combat.Met = HitDefence.Overpowered; combat.Strain = null;
    }

    static void Paces(MissionGameModels models, Combat combat, Agent hurt, Agent unhurt)
    {
        AgentDrivenProperties Stats(Agent who) { var p = new AgentDrivenProperties(); models.AgentStatCalculateModel.UpdateAgentStats(who, p); return p; }
        combat.Paces[4] = new CombatPace(1.3f, 0.8f, 0.6f);
        AgentDrivenProperties sprint = Stats(unhurt);
        Checks.Check(!Soldiers.TryGet(4, out _) && sprint.MaxSpeedMultiplier == 1.3f && sprint.CombatMaxSpeedMultiplier == 1.3f && sprint.SwingSpeedMultiplier == 0.8f
            && sprint.ThrustOrRangedReadySpeedMultiplier == 0.8f && sprint.HandlingMultiplier == 0.6f && sprint.ReloadSpeed == 1f, "sprint and breath reach a soldier nothing has happened to");
        BodyState body = Soldiers.Of(hurt).Body;
        body.Hit(new HitResult { Kind = DamageKind.Cut, Part = BodyPart.Legs, Wound = 20 }, 20, false, 0);
        float limping = Stats(hurt).MaxSpeedMultiplier;
        combat.Paces[1] = new CombatPace(1.3f, 1f, 1f);
        Checks.Check(limping == Tuning.WeakLegSpeed && Math.Abs(Stats(hurt).MaxSpeedMultiplier - 1.3f * limping) < 0.001f, "and come on top of a leg wound");
        MissionWeapon shield = Checks.Weapon(WeaponClass.LargeShield, 4f, 80, 0.2f, 0.4f, 0f, 0f, DamageTypes.Blunt);
        Checks.Set(shield.CurrentUsageItem, "WeaponFlags", WeaponFlags.HasHitPoints | WeaponFlags.CanBlockRanged);
        Agent bearer = RealCombat.Armed(5, Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut), shield: shield);
        combat.Paces[5] = new CombatPace(1f, 1f, 0.65f);
        AgentDrivenProperties guarded = Stats(bearer);
        Checks.Check(guarded.HandlingMultiplier == 1f && Math.Abs(guarded.OffhandWeaponDefendSpeedMultiplier - 0.65f) < 0.001f, "a slow shield slows the shield, not the sword");
        combat.Paces[4] = new CombatPace(float.NaN, 0f, -1f);
        AgentDrivenProperties nonsense = Stats(unhurt);
        Checks.Check(nonsense.MaxSpeedMultiplier == 1f && nonsense.SwingSpeedMultiplier == 1f && nonsense.HandlingMultiplier == 1f, "nonsensical speeds are left out");
        combat.Paces.Clear();
        Forget(hurt);
    }

    class Peasant : BasicCharacterObject
    {
        public Equipment[] Sets;
        public override IEnumerable<Equipment> BattleEquipments => Sets;
        public override int GetSkillValue(SkillObject skill) => 100;
    }

    static void Blows()
    {
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut), bow = Checks.Weapon(WeaponClass.Bow, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce), arrows = Checks.Weapon(WeaponClass.Arrow, 0.05f, 90, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce);
        Checks.Set(sword.CurrentUsageItem, "ThrustSpeed", 90); Checks.Set(sword.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon | WeaponFlags.NotUsableWithOneHand); Checks.Set(bow.CurrentUsageItem, "AmmoClass", WeaponClass.Arrow); Checks.Set(bow.CurrentUsageItem, "ThrustDamage", 50); Checks.Set(bow.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        Checks.Set(arrows.CurrentUsageItem, "WeaponFlags", WeaponFlags.Consumable); Checks.Set(arrows.CurrentUsageItem, "ThrustDamage", 3); Checks.Set(arrows.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        Equipment Set(EquipmentElement body, params MissionWeapon[] arms) { var e = new Equipment(); e[EquipmentIndex.Body] = body; for (int i = 0; i < arms.Length; i++) e[(EquipmentIndex)i] = new EquipmentElement(arms[i].Item); return e; }
        EquipmentElement mail = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Chainmail, body: 40, arms: 12, legs: 12), cloth = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Cloth, body: 8);

        TroopKit kit = TroopBook.Kit(Set(mail, bow, arrows, sword), _ => 100, 100);
        Checks.Check(kit.Hand.Count == 3 && kit.Hand.Count(s => s.Thrust) == 1 && kit.Hand.All(s => s.EnergyJ > 20f && s.EnergyJ < 500f), $"a sword cuts twice for each stab ({kit.Hand[0].EnergyJ:0} J, {kit.Hand[2].EnergyJ:0} J)");
        Checks.Check(kit.Shots.Count == 1 && Math.Abs(kit.Shots[0].EnergyJ - 53f * Tuning.JoulesPerMissileDamage) < 0.1f && kit.Shots[0].MassKg == 0.05f, $"bow and arrow count together ({kit.Shots[0].EnergyJ:0} J)");
        Checks.Check(TroopBook.Kit(Set(mail, bow, sword), _ => 100, 100).Shots.Count == 0, "a bow without arrows shoots nothing");
        Checks.Check(kit.Armour[(int)BodyPart.Chest].Single().Material == ArmourMaterial.Mail, "he wears what the game gives him");

        // The game's list of troops, with a stand-in for the running game, which knows the skills.
        FieldInfo running = typeof(Game).GetFields(Any).First(f => f.IsStatic && f.FieldType == typeof(Game)); object before = running.GetValue(null);
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game)); GC.SuppressFinalize(game); Checks.Set(game, "DefaultSkills", RuntimeHelpers.GetUninitializedObject(typeof(DefaultSkills))); running.SetValue(null, game);
        FieldInfo everything = typeof(TaleWorlds.ObjectSystem.MBObjectManager).GetFields(Any).First(f => f.IsStatic && f.FieldType == typeof(TaleWorlds.ObjectSystem.MBObjectManager)); object all = everything.GetValue(null);
        TaleWorlds.ObjectSystem.MBObjectManager.Init(); TaleWorlds.ObjectSystem.MBObjectManager troops = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
        troops.RegisterType<Peasant>("NPCCharacter", "NPCCharacters", 1u);
        troops.RegisterPresumedObject(new Peasant { StringId = "our_archer", Sets = new[] { Set(mail, bow, arrows, sword) } }); troops.RegisterPresumedObject(new Peasant { StringId = "our_farmer", Sets = new[] { Set(cloth, sword) } });
        Services.TryGet(out ITroopBlows blows);
        var asking = System.Diagnostics.Stopwatch.StartNew(); bool atOnce = blows.TryGet("our_archer", "our_farmer", false, out _); double held = asking.Elapsed.TotalMilliseconds;
        blows.TryGet("our_farmer", "our_archer", false, out _); blows.TryGet("our_archer", "our_farmer", true, out _); blows.TryGet("our_farmer", "our_archer", true, out _);
        for (int i = 0; i < 400 && !(blows.TryGet("our_archer", "our_farmer", true, out _) && blows.TryGet("our_farmer", "our_archer", false, out _)); i++) System.Threading.Thread.Sleep(5);
        Checks.Check(!atOnce, $"the first question gets no answer yet, and holds him up for {held:0.0} ms with reading the equipment");
        bool a = blows.TryGet("our_archer", "our_farmer", false, out TroopBlows onFarmer), b = blows.TryGet("our_farmer", "our_archer", false, out TroopBlows onArcher), c = blows.TryGet("our_archer", "our_farmer", true, out TroopBlows shots);
        Checks.Check(a && b && c && onFarmer.ToFell >= 1f && onArcher.ToFell > onFarmer.ToFell, $"by troop id, through the contract: {onFarmer.ToFell:0.0} hits fell the farmer in cloth, {onArcher.ToFell:0.0} the archer in mail, {shots.ToFell:0.0} arrows the farmer");
        Checks.Check(!blows.TryGet("our_farmer", "our_archer", true, out _) && !blows.TryGet("nobody", "our_archer", false, out _) && !blows.TryGet("our_archer", null, false, out _), "none for a farmer's bow, or for a troop nobody knows");
        var warm = new List<double>(); for (int i = 0; i < 40; i++) { string id = "copy" + i; troops.RegisterPresumedObject(new Peasant { StringId = id, Sets = Enumerable.Range(0, 6).Select(_ => Set(mail, bow, arrows, sword)).ToArray() }); var one = System.Diagnostics.Stopwatch.StartNew(); blows.TryGet(id, "our_farmer", false, out _); warm.Add(one.Elapsed.TotalMilliseconds); }
        warm.Sort(); Checks.Check(warm[20] < 5, $"once warmed up, a new pair holds the asker for {warm[20]:0.000} ms, {warm[38]:0.000} at worst, a troop with six sets of equipment included");
        var watch = System.Diagnostics.Stopwatch.StartNew(); bool same = true; for (int i = 0; i < 10000; i++) same &= blows.TryGet("our_archer", "our_farmer", false, out TroopBlows again) && again.Equals(onFarmer);
        Checks.Check(same && watch.ElapsedMilliseconds < 1000, "asked again, he looks it up");
        running.SetValue(null, before);
        everything.SetValue(null, all);
    }

    class Aim : IAim
    {
        public int Asked; public float Radians = 0.02f;
        public bool TryGetSpread(int agent, out float radians) { Asked++; radians = Radians; return agent == 6; }
    }

    static void Aims(MissionGameModels models)
    {
        AgentStatCalculateModel model = models.AgentStatCalculateModel;
        MissionWeapon bow = Checks.Weapon(WeaponClass.Bow, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce);
        Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon | WeaponFlags.NotUsableWithOneHand);
        Agent archer = RealCombat.Armed(6, bow), other = RealCombat.Armed(7, bow);
        AgentDrivenProperties Stats(Agent who) { var p = new AgentDrivenProperties { WeaponMaxUnsteadyAccuracyPenalty = 0.3f, WeaponMaxMovementAccuracyPenalty = 0.2f, WeaponRotationalAccuracyPenaltyInRadians = 0.1f }; model.UpdateAgentStats(who, p); return p; }
        var aim = new Aim(); Services.Register<IAim>(aim);
        Checks.Check(Tuning.CombatAims && Tuning.CombatAimsSoldiers, "archery is on by default, for the player and for soldiers");
        Tuning.CombatAims = false;
        AgentDrivenProperties game = Stats(archer);
        Checks.Check(aim.Asked == 0 && game.WeaponMaxUnsteadyAccuracyPenalty == 0.3f, "switched off: Combat's spread isn't even asked for");
        Tuning.CombatAims = true;
        AgentDrivenProperties now = Stats(archer);
        Checks.Check(Math.Abs(now.WeaponInaccuracy - 0.8f * Archery.InaccuracyFor(0.02f)) < 0.0001f && now.WeaponMaxUnsteadyAccuracyPenalty == 0f && now.WeaponRotationalAccuracyPenaltyInRadians == 0f && now.WeaponMaxMovementAccuracyPenalty == 0.2f, "switched on for soldiers too, one shoots with Combat's spread, with the game's perks on top");
        Checks.Check(Math.Abs(model.GetWeaponInaccuracy(archer, bow.CurrentUsageItem, 100) - Archery.InaccuracyFor(0.02f)) < 0.0001f, "and the engine's own question gets the same figure");
        Checks.Check(Stats(other).WeaponMaxUnsteadyAccuracyPenalty == 0.3f, "a man Combat has no figure for keeps the game's aim");
        aim.Radians = 0.03f; Soldiers.Of(archer).Body.Hit(new HitResult { Kind = DamageKind.Cut, Part = BodyPart.Arms, Wound = 20 }, 20, false, 0);
        AgentDrivenProperties hurt = Stats(archer);
        Checks.Check(Math.Abs(hurt.WeaponInaccuracy / now.WeaponInaccuracy - 1.5f) < 0.01f, "a wounded arm shoots by Combat's new figure, and the wound counts once");
        // We hear of a wound, a new weapon or exhaustion first and are asked for his stats at once; Combat has its new figure only at its next turn.
        aim.Radians = 0.04f; Checks.Check(Math.Abs(Stats(archer).WeaponInaccuracy / now.WeaponInaccuracy - 2f) < 0.01f, "a figure that comes later than the wound counts too");
        // The player's hidden spread is nothing while his aim itself sways. That must end with Combat's archery, in the middle of a battle too.
        FieldInfo current = typeof(Mission).GetField("_current", Any); object outside = current.GetValue(null);
        var battle = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(battle); current.SetValue(null, battle);
        Agent player = RealCombat.Armed(6, bow); Checks.Set(battle, "_mainAgent", player); Forget(archer);
        aim.Radians = 0f; AgentDrivenProperties sways = Stats(player); aim.Radians = float.NaN; AgentDrivenProperties ends = Stats(player); aim.Radians = 0f; AgentDrivenProperties again = Stats(player);
        current.SetValue(null, outside);
        Checks.Check(sways.WeaponInaccuracy == 0f && sways.WeaponMaxMovementAccuracyPenalty == 0f && ends.WeaponInaccuracy > 0f && ends.WeaponMaxMovementAccuracyPenalty == 0.2f && ends.WeaponMaxUnsteadyAccuracyPenalty == 0.3f && again.WeaponInaccuracy == 0f,
            "the player's arrows fly where he points only while Combat says so; switched off in a battle, the game's own aim is back at once");
        Services.Unregister<IAim>(); Forget(player); Forget(other);
    }

    static void Holds(Agent victim, Agent by)
    {
        Services.TryGet(out IHoldHits stabs); Services.TryGet(out IHoldSwings swings);
        float before = victim.Health;
        Tuning.HoldHits = false;
        Checks.Check(!stabs.TryStab(1, 3, HoldTarget.Chest) && !swings.TrySwing(1, 3, HoldTarget.Face) && victim.Health == before, "switched off, stabs and swings in a hold are refused, and nothing happens");
        Tuning.HoldHits = true;
        var deliver = InjuryLogic.Deliver; InjuryLogic.Deliver = (who, blow, _) => Checks.Set(who, "_health", who.Health - blow.InflictedDamage);
        Checks.Check(!stabs.TryStab(1, 1, HoldTarget.Chest) && !stabs.TryStab(1, 77, HoldTarget.Chest) && !stabs.TryStab(1, 3, (HoldTarget)9), "switched on, nobody stabs himself, and a stranger or an unknown target is refused");
        MissionWeapon dagger = Checks.Weapon(WeaponClass.Dagger, 0.62f, 54, 0.01f, 0.11f, 2.4f, 3.6f, DamageTypes.Cut), sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        foreach (MissionWeapon w in new[] { dagger, sword }) { Checks.Set(w.CurrentUsageItem, "ThrustSpeed", 98); Checks.Set(w.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce); }
        RealCombat.Armed(8, dagger); RealCombat.Armed(9, sword); Agent bare = RealCombat.Armed(10, dagger);
        Checks.Check(!stabs.TryStab(10, 9, HoldTarget.Chest) && bare.Health == 100f, "chest to chest a sword is too long to stab him with");
        bool hit = stabs.TryStab(10, 8, HoldTarget.Chest);
        Checks.Check(hit && bare.Health < 90f && bare.Health > 1f && (Soldiers.InjuriesOf(10) & Injuries.Bleeding) != 0, $"a dagger takes a bare man from 100 to {bare.Health:0}, and he bleeds");
        float left = bare.Health; bool cut = swings.TrySwing(10, 9, HoldTarget.Face);
        Checks.Check(cut && bare.Health < left, $"a short cut of the sword to his face takes {left - bare.Health:0} more");
        TiredAndOpen.InAHold(swings);
        Mount.Run(stabs, swings);
        CanHurt.Run();
        InjuryLogic.Deliver = deliver; Forget(bare);
    }

    sealed class Choices : IFallenChoices { public bool Yes; public bool Has(int agent) => Yes && agent == 1; }

    /// <summary>Lying, getting up early and standing again, through the contract. The engine's part is played by a stand-in.</summary>
    static void Fallen(Agent victim, Agent by, InjuryLogic logic, UIntPtr action)
    {
        Services.TryGet(out IFallen fallen); Services.TryGet(out IKnockDowns old); Services.TryGet(out IInjuries injuries);
        var says = new Choices { Yes = true }; Services.Register<IFallenChoices>(says);
        void Shows(int what) => Marshal.WriteInt32((IntPtr)(long)(ulong)action, what);
        void Go(float seconds) { for (int i = 0; i < (int)Math.Round(seconds * 20f); i++) logic.OnMissionTick(0.05f); }
        int Times(string what) => NoEngine.Asked.Count(x => x.name == what);
        void Clear() { NoEngine.Asked.Clear(); NoEngine.Answers["GetCurrentActionProgress"] = 0.2f; Shows(NoEngine.Falling); }
        NoEngine.Answers["GetActionAnimationDuration"] = 2f; NoEngine.Answers["GetAnimationContinueToAction"] = -1;
        var body = Soldiers.Of(victim).Body; Go(8f);

        Checks.Check(!fallen.Of(1).IsDown && !fallen.Of(999).IsDown && !fallen.TryRise(1) && !fallen.TryBringDown(1, 3, Overhaul.Contracts.FallReason.KnockedDown), "a man who stands isn't down, and only throws and pushes may be asked for");
        Clear(); bool thrown = fallen.TryBringDown(1, 3, Overhaul.Contracts.FallReason.Thrown); Fallen falls = fallen.Of(1); Go(0.2f); falls = fallen.Of(1); bool soon = fallen.TryRise(1);
        Checks.Check(thrown && falls.Reason == Overhaul.Contracts.FallReason.Thrown && !falls.MayAct && !falls.Rising && !soon && Math.Abs(falls.SecondsLeft - (Tuning.FallenSeconds - 0.2f)) < 0.06f, $"thrown: {falls.SecondsLeft:0.00} s to go, and while he still falls he can't get up");
        NoEngine.Answers["GetCurrentActionProgress"] = 0.4f; Go(0.3f); Fallen lies = fallen.Of(1); NoEngine.Asked.Clear(); bool rises = fallen.TryRise(1); Fallen up = fallen.Of(1);
        Checks.Check(lies.MayAct && rises && up.Rising && !up.MayAct && up.Reason == Overhaul.Contracts.FallReason.Thrown && Times("SetCurrentActionProgress") == 1 && Times("SetCurrentActionSpeed") == 1 && injuries.Of(1) == Injury.None, "once he lies there he can: the animation jumps on and runs at its own speed again");
        Checks.Check(body.RisesEarly && Math.Abs(up.SecondsLeft - 1.2f) < 0.01f && !fallen.TryRise(1), $"he is open while he rises, for {up.SecondsLeft:0.0} s by the animation, and can't ask twice");
        NoEngine.Answers["GetCurrentActionProgress"] = 0.9f; Go(0.05f); float nearly = fallen.Of(1).SecondsLeft; Shows(0); Go(0.05f);
        Checks.Check(Math.Abs(nearly - 0.2f) < 0.01f && !fallen.Of(1).IsDown && !body.RisesEarly && Times("SetActionChannel") == 0, "the time follows the animation, and when the game lets him go he stands");

        Clear(); fallen.TryBringDown(1, 3, Overhaul.Contracts.FallReason.Thrown); NoEngine.Answers["GetCurrentActionProgress"] = 0.4f; Go(0.3f); fallen.TryRise(1); Go(2.5f);
        Checks.Check(!fallen.Of(1).IsDown && Times("SetActionChannel") == 1 && Times("SetAgentFlags") == 2, "if the jump doesn't take and the animation hangs, we end it: he stands and can fight");
        Shows(0); bool steady = !fallen.TryBringDown(1, 3, Overhaul.Contracts.FallReason.Thrown) && !old.TryKnockDown(1, 3, 3f) && !fallen.Of(1).IsDown; Go(Tuning.SteadySeconds);
        Checks.Check(steady && fallen.TryBringDown(1, 3, Overhaul.Contracts.FallReason.Pushed) && Math.Abs(fallen.Of(1).SecondsLeft - Tuning.FallenPushSeconds) < 0.01f, "after two falls in a row he is steady for a moment; then a push brings him down, for less long");
        Clear(); NoEngine.Answers["GetCurrentActionProgress"] = 0.4f; Go(Tuning.FallenPushSeconds + 0.1f); Fallen natural = fallen.Of(1); Shows(0); Go(0.1f);
        Checks.Check(natural.Rising && !body.RisesEarly && !fallen.Of(1).IsDown, "left alone he gets up by himself, and isn't open for it");

        says.Yes = false; Go(8f); Clear(); old.TryKnockDown(1, 3, 3f); NoEngine.Answers["GetCurrentActionProgress"] = 0.4f; Go(0.5f); Fallen plain = fallen.Of(1); bool refused = !fallen.TryRise(1); Go(5f);
        Checks.Check(plain.IsDown && !plain.MayAct && Math.Abs(plain.SecondsLeft - 2.5f) < 0.06f && refused && !fallen.Of(1).IsDown && Times("SetActionChannel") == 0, "without the choice: the old time, no early way up, and nobody ends the animation");

        // What it costs to ask: often, and by many.
        long before = GC.GetAllocatedBytesForCurrentThread(); int downs = 0; for (int i = 0; i < 1000000; i++) if (fallen.Of(1).IsDown) downs++;
        Checks.Check(GC.GetAllocatedBytesForCurrentThread() - before < 1000 && downs == 0, "asking a million times makes no garbage");
        Shows(0); Go(8f); Services.Unregister<IFallenChoices>();
        foreach (string name in new[] { "GetCurrentActionProgress", "GetActionAnimationDuration", "GetAnimationContinueToAction" }) NoEngine.Answers.Remove(name);
    }

    static void Pushes(Agent victim, Agent by, Agent other)
    {
        Services.TryGet(out IKnockDowns knockDowns); Services.TryGet(out IInjuries injuries);
        NoEngine.Agents[1] = victim; NoEngine.Agents[3] = by; NoEngine.Agents[4] = other;
        foreach (Agent a in new[] { victim, by, other }) Checks.Set(a, "_health", 100f);
        int Times(string what) => NoEngine.Asked.Count(x => x.name == what);

        Checks.Check(!knockDowns.TryKnockDown(1, 3, 3f), "outside a battle, a push is refused");
        var mission = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(mission);
        var logic = new InjuryLogic();
        foreach (FieldInfo list in typeof(Mission).GetFields(Any).Where(f => f.FieldType == typeof(List<MissionBehavior>))) list.SetValue(mission, new List<MissionBehavior> { logic });
        typeof(Mission).GetField("_current", Any).SetValue(null, mission);

        var seen = new List<Injury>(); injuries.Changed += (agent, before, after) => { if (agent == 1) seen.Add(after); };
        NoEngine.Asked.Clear();
        Checks.Check(knockDowns.TryKnockDown(1, 3, 3f) && injuries.Of(1) == Injury.KnockedDown && seen.SequenceEqual(new[] { Injury.KnockedDown }), "a push knocks down, and the others are told");
        var blow = NoEngine.Asked.Where(x => x.name == "HandleBlowAux").Select(x => (Blow)x.args[1]).ToList();
        Checks.Check(blow.Count == 1 && (blow[0].BlowFlag & BlowFlags.KnockDown) != 0 && blow[0].OwnerId == 3, "the engine is asked to make him fall");
        Checks.Check(victim.Health == 100f && Times("SetAgentFlags") == 1, "he loses no health, and can't fight meanwhile");
        Checks.Check(!knockDowns.TryKnockDown(1, 3, 3f) && injuries.Of(1) == Injury.KnockedDown && victim.Health == 100f, "a second push is refused and doesn't knock him out");
        for (int i = 0; i < 10; i++) logic.OnMissionTick(0.1f);
        Checks.Check(Times("SetActionChannel") == 1, "if the engine doesn't make him fall, we play the fall once");
        for (int i = 0; i < 25; i++) logic.OnMissionTick(0.1f);
        Checks.Check(injuries.Of(1) == Injury.None && injuries.Fitness(1) == 1f && Times("SetAgentFlags") == 2, "after 3 s he is up, unhurt and fighting again");

        NoEngine.Asked.Clear();
        var action = (UIntPtr)typeof(Agent).GetField("_channel0CurrentActionPointer", Any).GetValue(victim);
        knockDowns.TryKnockDown(1, 3, 3f); Marshal.WriteInt32((IntPtr)(long)(ulong)action, NoEngine.Falling);
        for (int i = 0; i < 10; i++) logic.OnMissionTick(0.1f);
        List<float> Speeds() => NoEngine.Asked.Where(x => x.name == "SetCurrentActionSpeed").Select(x => (float)x.args[2]).ToList();
        Checks.Check(Times("SetActionChannel") == 0 && Speeds().SequenceEqual(new[] { Tuning.LyingSpeed }), "if the engine does, we leave the fall to it and hold him down once he lies there");
        for (int i = 0; i < 25; i++) logic.OnMissionTick(0.1f);
        Checks.Check(Speeds().SequenceEqual(new[] { Tuning.LyingSpeed, 1f }), "and let him rise when the time is up");

        Marshal.WriteInt32((IntPtr)(long)(ulong)action, 0);
        Fallen(victim, by, logic, action);
        Holds(victim, by);
        knockDowns.TryKnockDown(1, -1, 3f); mission.DisableDying = true;
        for (int i = 0; i < 40; i++) logic.OnMissionTick(0.1f);
        Checks.Check(injuries.Of(1) == Injury.None, "he also gets up when the battle ends meanwhile");
        Checks.Check(!knockDowns.TryKnockDown(1, 3, 3f), "where nobody can be hurt, a push is refused");
        mission.DisableDying = false;
        Checks.Set(other, "_cachedMountAgent", by);
        Checks.Check(!knockDowns.TryKnockDown(4, 3, 3f) && !knockDowns.TryKnockDown(77, 3, 3f), "so is one against a rider or someone who isn't there");
        Soldiers.Of(victim).Body.Fall();
        Checks.Check(!knockDowns.TryKnockDown(1, 3, 3f), "or out of the fight");
    }
}
