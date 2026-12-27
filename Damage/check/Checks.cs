using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

/// <summary>The custom battle's stats, without the skills that only a running game has.</summary>
class PlainStats : CustomBattleAgentStatCalculateModel
{
    /// <summary>With a weapon in hand; everywhere else he has 100.</summary>
    public static int Skill, Everywhere = 100;
    /// <summary>What a perk adds to the game's damage factor.</summary>
    public static float Perk;
    public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon) => base.GetWeaponDamageMultiplier(agent, weapon) + Perk;
    /// <summary>Let the game's own model set everything, as in a custom battle.</summary>
    public static bool Real;
    public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid) => 0.5f;
    public override float GetDismountResistance(Agent agent) => 0.5f;
    public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon) => 1f;
    public override int GetEffectiveSkillForWeapon(Agent agent, WeaponComponentData weapon) => Skill;
    public override int GetEffectiveSkill(Agent agent, SkillObject skill) => Everywhere;
    // The game asks its list of skills for this, which only a running game has.
    public override float GetWeaponInaccuracy(Agent agent, WeaponComponentData weapon, int weaponSkill) => 0.5f;
    public override void UpdateAgentStats(Agent agent, AgentDrivenProperties p)
    {
        if (Real) { base.UpdateAgentStats(agent, p); return; }
        p.WeaponInaccuracy = 0.4f; p.MissileSpeedMultiplier = 1f;
        p.MaxSpeedMultiplier = p.CombatMaxSpeedMultiplier = p.SwingSpeedMultiplier = p.ThrustOrRangedReadySpeedMultiplier = p.HandlingMultiplier = p.OffhandWeaponDefendSpeedMultiplier = p.ReloadSpeed = 1f;
    }
}

/// <summary>Stands in for a campaign model with a perk that takes 30% off armour.</summary>
class PerkStrikes : DefaultStrikeMagnitudeModel
{
    public static float Factor = 1f;
    public override float CalculateAdjustedArmorForBlow(in AttackInformation a, in AttackCollisionData c, float baseArmor, BasicCharacterObject w, BasicCharacterObject x, BasicCharacterObject y, BasicCharacterObject z, WeaponComponentData weapon) => baseArmor * Factor;
}

/// <summary>Stands in for a part of the native engine: every question gets an empty answer, and it remembers what was asked.</summary>
public class NoEngine : DispatchProxy
{
    public static readonly List<(string name, object[] args)> Asked = new List<(string, object[])>();
    public const int Falling = 7, RiderLies = 8, RiderRises = 9, RiderHeavy = 10;
    public static readonly Dictionary<int, Agent> Agents = new Dictionary<int, Agent>();

    protected override object Invoke(MethodInfo method, object[] args)
    {
        Asked.Add((method.Name, args));
        if (method.Name == "GetRotationFrame") args[1] = MatrixFrame.Identity;
        return Answer(method, args);
    }

    /// <summary>Answers a check has set, by the name of the question.</summary>
    public static readonly Dictionary<string, object> Answers = new Dictionary<string, object>();

    static object Answer(MethodInfo method, object[] args) =>
        Answers.TryGetValue(method.Name, out object set) ? set :
        method.Name == "FindAgentWithIndex" ? Agents.TryGetValue((int)args[1], out Agent found) ? found : null :
        method.Name == "GetLookDirection" ? Vec3.Forward :
        method.Name == "GetActionNameWithCode" ? ((int)args[0] switch { Falling => "act_strike_fall_front_back_rise", RiderLies => "act_rider_only_fall_left_back_continue", RiderRises => "act_rider_only_fall_left_back_get_up", RiderHeavy => "act_rider_only_fall_left_back_heavy_continue", _ => "act_idle" }) :
        method.Name == "GetCurrentActionProgress" ? 0.4f :
        method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
}

static class Checks
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static bool _ok = true;
    internal static void Check(bool ok, string what) { _ok &= ok; Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); }

    public static bool Run(string[] folders, string combat, string gear, string skills, bool oldContracts, string level = null, string battleAI = null)
    {
        Complete(typeof(StrikeModel), typeof(StrikeMagnitudeCalculationModel));
        Complete(typeof(DamageModel), typeof(AgentApplyDamageModel));
        Complete(typeof(KnockOutModel), typeof(AgentDecideKilledOrUnconsciousModel));
        Complete(typeof(StatModel), typeof(AgentStatCalculateModel));

        var starter = new BasicGameStarter();
        Check(!SubModule.Install(starter), "without the game's own models nothing is installed");
        var strikes = new PerkStrikes(); var stats = new PlainStats();
        IGameStarter adding = starter;
        adding.AddModel(strikes); adding.AddModel(new CustomAgentApplyDamageModel()); adding.AddModel(new DefaultAgentDecideKilledOrUnconsciousModel()); adding.AddModel(stats);
        Check(SubModule.Install(starter), "installs on top of the custom battle's models");
        var models = new MissionGameModels(adding.Models);
        Check(models.StrikeMagnitudeModel is StrikeModel && models.AgentApplyDamageModel is DamageModel && models.AgentDecideKilledOrUnconsciousModel is KnockOutModel && models.AgentStatCalculateModel is StatModel, "the game picks ours for all four");
        Check(ReferenceEquals(Below(models.StrikeMagnitudeModel), strikes) && ReferenceEquals(Below(models.AgentStatCalculateModel), stats), "each keeps the model that was active before");
        Check(ReferenceEquals(MissionGameModels.Current, models), "they are the current models");

        // Agents look up their animations in the engine as soon as the first one is made.
        foreach (string part in new[] { "IMBAnimation", "IMBAgent", "IMBMission" })
        {
            FieldInfo engine = typeof(Agent).Assembly.GetType("TaleWorlds.MountAndBlade.MBAPI", true).GetField(part, Any);
            engine.SetValue(null, typeof(DispatchProxy).GetMethods().First(m => m.Name == "Create" && m.GetGenericArguments().Length == 2).MakeGenericMethod(engine.FieldType, typeof(NoEngine)).Invoke(null, null));
        }

        if (oldContracts) { OldContracts.Run(models, (gear, "OverhaulGear"), (skills, "OverhaulSkills")); return _ok; }
        War(folders);
        Hits(models, strikes);
        SkillForce.Run(models);
        BattleLog.Run(models);
        Contracts();
        SoldierAims.Run("without Combat", alone: true);
        SoldierAims.Run("with a spread for everyone");
        WithCombat.Run(models);
        RealGear.Run(gear);
        RealCombat.Run(combat, level);
        RealBattleAI.Run(battleAI);
        Riders.Run(models);
        RealSkills.Run(skills);
        CanHurt.Cost();
        return _ok;
    }

    internal static object Below(object model) => model.GetType().BaseType.GetProperty("BaseModel", Any | BindingFlags.FlattenHierarchy)?.GetGetMethod(true).Invoke(model, null);

    /// <summary>A method we forget to pass on would silently lose the campaign's perks.</summary>
    static void Complete(Type ours, Type game)
    {
        var missing = game.GetMethods(Any).Where(m => m.IsVirtual && !m.IsFinal && m.DeclaringType == game)
            .Where(m => ours.GetMethod(m.Name, Any, null, m.GetParameters().Select(p => p.ParameterType).ToArray(), null)?.DeclaringType != ours).Select(m => m.Name).ToList();
        Check(missing.Count == 0, $"{ours.Name} passes on every method of {game.Name}" + (missing.Count > 0 ? ": missing " + string.Join(", ", missing) : ""));
    }

    static void War(string[] folders)
    {
        string path = Path.Combine(folders[1], "NavalDLC.dll");
        if (!File.Exists(path)) { Console.WriteLine("      War Sails isn't installed: skipped"); return; }
        Assembly naval = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        var starter = new BasicGameStarter(); IGameStarter adding = starter;
        adding.AddModel(new DefaultStrikeMagnitudeModel()); adding.AddModel(new CustomAgentApplyDamageModel()); adding.AddModel(new DefaultAgentDecideKilledOrUnconsciousModel()); adding.AddModel(new PlainStats());
        object Naval(string name) => Activator.CreateInstance(naval.GetType("NavalDLC.GameComponents." + name, true));
        adding.AddModel((MBGameModel<StrikeMagnitudeCalculationModel>)Naval("NavalStrikeMagnitudeModel"));
        adding.AddModel((MBGameModel<AgentApplyDamageModel>)Naval("NavalAgentApplyDamageModel"));
        var navalStats = (MBGameModel<AgentStatCalculateModel>)Naval("NavalAgentStatCalculateModel"); adding.AddModel(navalStats);
        SubModule.Install(starter);
        var top = (StatModel)starter.GetModel<AgentStatCalculateModel>();
        Check(ReferenceEquals(Below(top), navalStats) && starter.GetModel<StrikeMagnitudeCalculationModel>() is StrikeModel, "also sits on top of the War Sails models");
        var agents = (System.Collections.IDictionary)navalStats.GetType().GetField("_agentFigureHeadSpawnMap", Any).GetValue(navalStats);
        agents.Add(RuntimeHelpers.GetUninitializedObject(typeof(Agent)), null);
        typeof(StatModel).GetMethod("ClearMissionState", Any).Invoke(top, null);
        Check(agents.Count == 0, "and still clears the War Sails model after a battle");
        top.SetAILevelMultiplier(0.7f);
        typeof(StatModel).GetMethod("PassOnAiLevel", Any).Invoke(top, null);
        FieldInfo level = typeof(AgentStatCalculateModel).GetField("_AILevelMultiplier", Any);
        Check((float)level.GetValue(navalStats) == 0.7f && (float)level.GetValue(Below(navalStats)) == 0.7f, "the AI level reaches the models below");
    }

    // ---- Hits, through the game's own ComputeBlowDamage ----

    internal static void Set(object target, string name, object value)
    {
        for (Type t = target.GetType(); t != null; t = t.BaseType)
        {
            FieldInfo f = t.GetField($"<{name}>k__BackingField", Any) ?? t.GetField(name, Any);
            if (f != null) { f.SetValue(target, value); return; }
        }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    internal static Agent Person(int index, Equipment worn)
    {
        var agent = (Agent)RuntimeHelpers.GetUninitializedObject(typeof(Agent));
        GC.SuppressFinalize(agent);
        Set(agent, "Index", index); Set(agent, "SpawnEquipment", worn);
        // Without a skeleton nothing says where his hand is.
        Set(agent, "_visualsWeakRef", new WeakReference<MBAgentVisuals>(null));
        // The flags and state live in the engine's memory; give the agent a small piece of ours.
        IntPtr memory = Marshal.AllocHGlobal(64);
        for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(memory, i, 0);
        Marshal.WriteInt32(memory, 0, (int)(AgentFlag.IsHumanoid | AgentFlag.CanAttack | AgentFlag.CanDefend)); Marshal.WriteInt32(memory, 32, (int)AgentState.Active);
        Set(agent, "_movementModePointer", (UIntPtr)(ulong)(memory + 48).ToInt64()); Set(agent, "Monster", new Monster()); Set(agent, "_positionPointer", (UIntPtr)(ulong)(memory + 4).ToInt64());
        Set(agent, "_channel0CurrentActionPointer", (UIntPtr)(ulong)(memory + 40).ToInt64());
        Set(agent, "_flagsPointer", (UIntPtr)(ulong)memory.ToInt64()); Set(agent, "_statePointer", (UIntPtr)(ulong)(memory + 32).ToInt64());
        return agent;
    }

    internal static EquipmentElement Piece(ArmorComponent.ArmorMaterialTypes material, int head = 0, int body = 0, int arms = 0, int legs = 0)
    {
        var item = new ItemObject("piece"); var armour = new ArmorComponent(item);
        Set(armour, "HeadArmor", head); Set(armour, "BodyArmor", body); Set(armour, "ArmArmor", arms); Set(armour, "LegArmor", legs); Set(armour, "MaterialType", material);
        Set(item, "ItemComponent", armour);
        return new EquipmentElement(item);
    }

    internal static MissionWeapon Weapon(WeaponClass type, float kg, int cm, float inertia, float centre, float swing, float thrust, DamageTypes swingType)
    {
        var item = new ItemObject("weapon"); Set(item, "Weight", kg);
        var usage = new WeaponComponentData(item, type, WeaponFlags.MeleeWeapon);
        Set(usage, "WeaponLength", cm); Set(usage, "SwingSpeed", 92); Set(usage, "TotalInertia", inertia); Set(usage, "CenterOfMass", centre); Set(usage, "SwingDamageFactor", swing); Set(usage, "ThrustDamageFactor", thrust);
        Set(usage, "SwingDamageType", swingType); Set(usage, "Frame", MatrixFrame.Identity);
        var part = new WeaponComponent(item); part.AddWeapon(usage, null); Set(item, "ItemComponent", part);
        object weapon = default(MissionWeapon);
        Set(weapon, "Item", item); Set(weapon, "_weapons", new List<WeaponComponentData> { usage });
        return (MissionWeapon)weapon;
    }

    internal static (int damage, int absorbed) Hit(Agent victim, MissionWeapon weapon, BoneBodyPartType part, StrikeType strike, DamageTypes type, float baseMagnitude, float armour, bool kick = false, Agent attacker = null, float contact = 0.75f, bool point = true, float room = 1.3f, bool missile = false, int slot = 0)
    {
        AttackCollisionData hit = Landing(weapon, part, strike, type, kick, contact, point, room, missile: missile, slot: slot);
        object boxed = Attack(victim, weapon, part, type, armour, attacker);
        WeaponComponentData usage = weapon.CurrentUsageItem;
        float magnitude = Math.Min(500f, baseMagnitude * (strike == StrikeType.Thrust ? usage.ThrustDamageFactor : usage.SwingDamageFactor));
        object[] call = { boxed, hit, usage, type, magnitude, 0, false, 0, 0, false };
        typeof(MissionCombatMechanicsHelper).GetMethod("ComputeBlowDamage", Any).Invoke(null, call);
        return ((int)call[7], (int)call[8]);
    }

    /// <summary>Where a hit lands: its share of the weapon's length, and the metres between the attacker's shoulder and the spot.</summary>
    internal static AttackCollisionData Landing(MissionWeapon weapon, BoneBodyPartType part, StrikeType strike, DamageTypes type, bool kick, float contact, bool point, float room, bool shield = false, bool missile = false, int slot = 0) =>
        AttackCollisionData.GetAttackCollisionDataForDebugPurpose(shield, false, kick, true, false, missile, false, false, false, point && strike == StrikeType.Thrust, false, false,
            CombatCollisionResult.StrikeAgent, slot, (int)strike, (int)type, 0, part, 0, Agent.UsageDirection.AttackLeft, -1, CombatHitResultFlags.NormalHit, 0.6f, weapon.CurrentUsageItem.WeaponLength * 0.01f * contact - Tuning.ContactOffsetM,
            0f, 0f, 0f, 0f, 0f, 0f, Vec3.Up, Vec3.Forward, new Vec3(0f, room, Tuning.ShoulderM), Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Up);

    /// <summary>Set for a moment by a check: the attacker holds a couched or braced lance.</summary>
    internal static bool Couched;
    /// <summary>The share of a hit that the game's difficulty setting leaves for this victim.</summary>
    internal static float Difficulty = 1f;
    /// <summary>Metres to the attacker as seen from the victim. Not a Vec3: that would be loaded before the game's folders are known.</summary>
    internal static float FromX, FromY;

    internal static object Attack(Agent victim, MissionWeapon weapon, BoneBodyPartType part, DamageTypes type, float armour, Agent attacker)
    {
        object boxed = default(AttackInformation);
        Set(boxed, "IsAttackerAgentDoingPassiveAttack", Couched); Set(boxed, "AttackerAgentPosition", new Vec3(FromX, FromY));
        Set(boxed, "VictimAgent", victim); Set(boxed, "AttackerAgent", attacker); Set(boxed, "IsVictimAgentHuman", true); Set(boxed, "AttackerWeapon", weapon); Set(boxed, "ArmorAmountFloat", armour);
        Set(boxed, "VictimAgentAbsorbedDamageRatio", 1f); Set(boxed, "CombatDifficultyMultiplier", Difficulty); Set(boxed, "VictimAgentHealth", 100f);
        Set(boxed, "DamageMultiplierOfBone", MissionGameModels.Current.AgentApplyDamageModel.GetDamageMultiplierForBodyPart(part, type, true, false));
        return boxed;
    }

    static void Close(MissionGameModels models, PerkStrikes game, Agent victim, MissionWeapon sword, float swing, float thrust)
    {
        // Through the game's own step, which tries spots up to 0.4 m beyond the figure the engine reports.
        float Force(bool onPerson, float contact, bool shield = false)
        {
            object boxed = Attack(victim, sword, BoneBodyPartType.Chest, DamageTypes.Cut, 0, null); Set(boxed, "IsVictimAgentHuman", onPerson);
            AttackCollisionData hit = Landing(sword, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Cut, false, contact, true, 1.3f, shield);
            return MissionCombatMechanicsHelper.CalculateBaseMeleeBlowMagnitude((AttackInformation)boxed, in hit, StrikeType.Swing, 1f, contact - Tuning.ContactOffsetM, 0f);
        }
        float speed = sword.GetModifiedSwingSpeedForCurrentUsage() / 4.5454545f;
        float There(float contact) => CombatStatCalculator.CalculateStrikeMagnitudeForSwing(speed, contact, 1.5f, 1f, 0.12f, 0.3f, 0f);
        bool Near(float a, float b) => Math.Abs(a - b) < 0.01f * Math.Max(1, b);
        Check(speed > 0 && Near(Force(true, 0.05f), There(0.05f)) && Force(true, 0.05f) < 0.7f * Force(false, 0.05f), $"a swing that lands at the grip has the force of that spot: {Force(true, 0.05f):0.0}; the game counts {Force(false, 0.05f):0.0}");
        Check(Near(Force(true, 0.05f, shield: true), Force(false, 0.05f)), "shields and objects keep the game's own force");

        HitResult Last(float contact, bool point, float room, StrikeType strike)
        {
            Hit(victim, sword, BoneBodyPartType.Chest, strike, strike == StrikeType.Thrust ? DamageTypes.Pierce : DamageTypes.Cut, strike == StrikeType.Thrust ? thrust : swing, 5, contact: contact, point: point, room: room);
            foreach (ArmourPiece piece in Soldiers.Of(victim).Armour[(int)BodyPart.Chest]) piece.Wear = 0;
            return Pending(victim);
        }
        double Wound(float contact, bool point, float room, StrikeType strike) => Enumerable.Range(0, 300).Average(i => (double)Last(contact, point, room, strike).Wound);
        double cut = Wound(0.75f, true, 1.3f, StrikeType.Swing), hilt = Wound(0.2f, true, 1.3f, StrikeType.Swing), cramped = Wound(0.75f, true, 0.6f, StrikeType.Swing);
        Check(hilt < 0.7 * cut && cramped < 0.7 * cut, $"the same cut wounds {cut:0} at a good distance, {hilt:0} near the hilt, {cramped:0} without room");
        double stab = Wound(1f, true, 1.3f, StrikeType.Thrust), slant = Wound(1f, true, 0.7f, StrikeType.Thrust);
        Check(slant < 0.5 * stab, $"a stab wounds {stab:0} with room for the point, {slant:0} at a slant");
        HitResult flat = Last(0.5f, false, 0.4f, StrikeType.Thrust);
        Check(flat.Kind == DamageKind.Blunt && flat.Wound == 0, "a stab that misses with the point is a blunt bump");
        Check(Weapons.EdgeFrom(sword.Item, sword.CurrentUsageItem) == Tuning.EdgeFromBlade, "where a sword's edge begins is known without its pieces");
    }

    static void Hits(MissionGameModels models, PerkStrikes strikes)
    {
        float plain = models.StrikeMagnitudeModel.ComputeRawDamage(DamageTypes.Cut, 40f, 25f, 1f);
        Check(plain == strikes.ComputeRawDamage(DamageTypes.Cut, 40f, 25f, 1f) && plain > 0, "damage asked for without a hit (shields, objects) is the game's own");

        var legionary = new Equipment();
        legionary[EquipmentIndex.Head] = Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 47);
        legionary[EquipmentIndex.Body] = Piece(ArmorComponent.ArmorMaterialTypes.Plate, body: 48, arms: 14, legs: 24);
        var recruit = new Equipment();
        recruit[EquipmentIndex.Body] = Piece(ArmorComponent.ArmorMaterialTypes.Cloth, body: 5, arms: 2, legs: 2);
        Agent heavy = Person(1, legionary), light = Person(2, recruit);
        Check(heavy.IsHuman && heavy.IsActive() && Soldiers.Of(heavy).Armour[(int)BodyPart.Chest].Count == 1 && Soldiers.Of(heavy).PlainArmour[(int)BodyPart.Chest] == 48, "a soldier's armour is read from his equipment");

        MissionWeapon sword = Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut), mace = Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt);
        // The game's own swing formula at this weapon's speed.
        float swordSwing = CombatStatCalculator.CalculateStrikeMagnitudeForSwing(92 / 4.5454545f, 0.75f, 1.5f, 1f, 0.12f, 0.3f, 0f), maceSwing = CombatStatCalculator.CalculateStrikeMagnitudeForSwing(82 / 4.5454545f, 0.85f, 2.1f, 0.72f, 0.10f, 0.52f, 0f);
        float swordThrust = CombatStatCalculator.CalculateStrikeMagnitudeForThrust(90 / 11.764706f, 1.5f, 0f, false);
        Console.WriteLine($"      energy from the game's formulas: sword cut {swordSwing / Tuning.SwingMagnitudePerJoule:0} J, stab {swordThrust / Tuning.ThrustMagnitudePerJoule:0} J, mace {maceSwing / Tuning.SwingMagnitudePerJoule:0} J");

        double Average(Func<int> hit) { double sum = 0; for (int i = 0; i < 2000; i++) sum += hit(); return sum / 2000; }
        int Cut(Agent who, float armour) { int d = Hit(who, sword, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Cut, swordSwing, armour).damage; foreach (var p in Soldiers.Of(who).Armour) foreach (var a in p) a.Wear = 0; return d; }
        double onHeavy = Average(() => Cut(heavy, 48)), onLight = Average(() => Cut(light, 5));
        Check(onLight > 35 && onLight < 80 && onHeavy < 0.15 * onLight, $"a sword cut through the game's damage code: {onLight:0} on a recruit, {onHeavy:0.0} on a legionary");
        var (stab, saved) = Hit(light, sword, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, swordThrust, 5);
        Check(stab > 20 && saved >= 0 && Pending(light).Kind == DamageKind.Pierce, $"a stab does {stab}, and the absorbed damage it shows isn't negative ({saved})");

        var (blow, _) = Hit(heavy, mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, maceSwing, 47);
        HitResult down = Pending(heavy);
        Check(down.KnockDownPower >= 1 && blow == (int)Math.Ceiling(down.Damage / 1.2f * 1.2f), $"a mace to the helmet knocks down ({blow} damage, {down.Blow:0} J of blow left; the game's head bonus isn't added twice)");
        var record = new Blow(-1) { InflictedDamage = blow }; AttackCollisionData none = default;
        Check(!models.AgentApplyDamageModel.DecideAgentShrugOffBlow(WithHealth(heavy, 100), in none, in record), "it isn't shrugged off");
        Check(models.AgentApplyDamageModel.DecideAgentKnockedDownByBlow(null, heavy, in none, null, in record), "and the game is told to knock him down");

        PerkStrikes.Factor = 0.3f;
        double pierced = Average(() => { int d = Hit(heavy, sword, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, swordThrust, 48).damage; foreach (var a in Soldiers.Of(heavy).Armour[(int)BodyPart.Chest]) a.Wear = 0; return d; });
        PerkStrikes.Factor = 1f;
        double stopped = Average(() => { int d = Hit(heavy, sword, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, swordThrust, 48).damage; foreach (var a in Soldiers.Of(heavy).Armour[(int)BodyPart.Chest]) a.Wear = 0; return d; });
        Check(pierced > 1.5 * stopped, $"armour-piercing perks still count: {stopped:0.0} damage without, {pierced:0.0} with");

        Close(models, strikes, light, sword, swordSwing, swordThrust);
        Pieces(heavy, light, sword, swordSwing, swordThrust);

        int kick = Hit(heavy, sword, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Blunt, 3f, 48, kick: true).damage;
        Check(kick == (int)Math.Ceiling(strikes.ComputeRawDamage(DamageTypes.Blunt, 3f * 3.6f, 48f, 1f)) && Pending(heavy) == null, "kicks and bashes keep the game's own damage");

        Soldier s = Soldiers.Of(heavy);
        var faint = typeof(Soldier).GetField("Faint", Any);
        bool diesBefore = models.AgentDecideKilledOrUnconsciousModel.GetAgentStateProbability(null, heavy, DamageTypes.Cut, 0, out _) > 0;
        faint.SetValue(s, true);
        Check(diesBefore && models.AgentDecideKilledOrUnconsciousModel.GetAgentStateProbability(null, heavy, DamageTypes.Cut, 0, out _) == 0, "a man knocked out by our rules survives");
    }

    /// <summary>What the armour and the weapon are: scale, the arm behind a stab, and workmanship, all read from the game's own hit.</summary>
    static void Pieces(Agent heavy, Agent light, MissionWeapon sword, float swing, float thrust)
    {
        Check(Soldiers.Of(heavy).Armour[(int)BodyPart.Chest][0].Material == ArmourMaterial.Scale && Soldiers.Of(heavy).Armour[(int)BodyPart.Head][0].Material == ArmourMaterial.Plate, "a soldier's plate body armour counts as scale, his helmet as plate");

        // The blow shows the energy: nothing in it is left to chance.
        float Blow(MissionWeapon with) { Hit(light, with, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, thrust, 5); HitResult r = Pending(light); Soldiers.Of(light).Armour[(int)BodyPart.Chest][0].Wear = 0; return r.Blow; }
        MissionWeapon Spear(float kg, bool two)
        {
            MissionWeapon w = Weapon(two ? WeaponClass.TwoHandedPolearm : WeaponClass.OneHandedPolearm, kg, 200, 0.5f, 0.5f, 0.5f, 2.5f, DamageTypes.Blunt);
            if (two) Set(w.CurrentUsageItem, "WeaponFlags", WeaponFlags.MeleeWeapon | WeaponFlags.NotUsableWithOneHand);
            return w;
        }
        bool Near(float a, float b) => Math.Abs(a - b) < 0.01f * Math.Max(1, Math.Abs(b));
        float Expect(float kg, float share, float behind) => thrust / Tuning.ThrustMagnitudePerJoule * share * (kg + behind) / (kg + behind + Tuning.BodyKg) * Tuning.BlowShare[(int)DamageKind.Pierce] * (1f - Soldiers.Of(light).Armour[(int)BodyPart.Chest][0].Absorb(1f));
        float one = Blow(Spear(2f, false)), both = Blow(Spear(2f, true));
        Check(Near(one, Expect(2f, 2f / 2.6f * 1.4f, Tuning.ArmKg)) && Near(both, one * 1.25f), $"a stab has the energy its weight and the hands on it give ({one:0.0} and {both:0.0} J of blow)");
        Couched = true; float couched = Blow(Spear(2f, true)); Couched = false;
        Check(Near(couched, Expect(2f, 1f, Tuning.CouchedKg)), "a couched or braced lance keeps the game's own energy");

        double Cut(ItemQuality? made)
        {
            object with = sword;
            if (made.HasValue) { var modifier = new ItemModifier(); Set(modifier, "ItemQuality", made.Value); Set(with, "ItemModifier", modifier); }
            double sum = 0;
            for (int i = 0; i < 1500; i++) { Hit(light, (MissionWeapon)with, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Cut, swing, 5); sum += Pending(light).Wound; Soldiers.Of(light).Armour[(int)BodyPart.Chest][0].Wear = 0; }
            return sum / 1500;
        }
        double poor = Cut(ItemQuality.Poor), plain = Cut(null), best = Cut(ItemQuality.Legendary);
        Check(poor < 0.95 * plain && best > 1.04 * plain, $"workmanship is read from the piece in his hand, without Gear: {poor:0} poor, {plain:0} plain, {best:0} legendary");
    }

    internal static HitResult Pending(Agent who) => (HitResult)typeof(Soldier).GetField("Pending", Any).GetValue(Soldiers.Of(who));

    static Agent WithHealth(Agent agent, float health) { Set(agent, "_health", health); return agent; }

    // ---- The contracts, in their own library ----

    static void Contracts()
    {
        Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Overhaul.Contracts") && !typeof(SubModule).Assembly.GetReferencedAssemblies().Any(a => a.Name.Contains("Contracts")), "all of the above ran without the contracts library");
        AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName("OverhaulDamage.Contracts")).GetType("OverhaulDamage.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
        Assembly contracts = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Overhaul.Contracts");
        object Service(string type) { object[] found = { null }; contracts.GetType("Overhaul.Contracts.Services").GetMethod("TryGet").MakeGenericMethod(contracts.GetType("Overhaul.Contracts." + type)).Invoke(null, found); return found[0]; }
        Check(Service("IInjuries") != null && Service("IWeaponPhysics") != null && Service("IKnockDowns") != null, "with it, injuries, knock-downs and weapon physics are published");
        bool Same(string theirs, Type ours) => Enum.GetValues(ours).Cast<object>().All(v => (int)Enum.Parse(contracts.GetType("Overhaul.Contracts." + theirs), v.ToString()) == (int)v) && Enum.GetValues(ours).Length == Enum.GetValues(contracts.GetType("Overhaul.Contracts." + theirs)).Length;
        Check(Same("Injury", typeof(Injuries)) && Same("HitDefence", typeof(Defence)), "injuries and defences mean the same on both sides");
        bool SameGame(Type ours, Type game, params string[] renamed) => Enum.GetValues(ours).Cast<object>().Select((v, i) => Convert.ToInt32(v) == Convert.ToInt32(Enum.Parse(game, renamed.Length > 0 ? renamed[i] : v.ToString()))).All(x => x);
        Check(Enum.GetValues<ArmorComponent.ArmorMaterialTypes>().Select((v, i) => (int)v == i && v.ToString() == new[] { "None", "Cloth", "Leather", "Chainmail", "Plate" }[i]).All(x => x) && (int)ArmourMaterial.Plate == 4 && (int)ArmourMaterial.Scale == 5 && SameGame(typeof(DamageKind), typeof(DamageTypes)), "armour materials and damage types match the game's; scale is ours and comes after them");
        Check(SameGame(typeof(Workmanship), typeof(ItemQuality)), "workmanship means the same as the game's item quality");
        Check(Hooks.Defence(1, 2) == null && Hooks.Strain(1, 2) == null && Hooks.Pace(1) == null, "without the Combat module, hits count as open and nobody sprints");
        Check(Hooks.Material("piece") == null, "without a list of armour materials, our own rule stands");
        object injuries = Service("IInjuries"); int of = (int)injuries.GetType().GetMethod("Of").Invoke(injuries, new object[] { 1 }); float fit = (float)injuries.GetType().GetMethod("Fitness").Invoke(injuries, new object[] { 99 });
        Check(of == 0 && fit == 1f, "an unhurt or unknown soldier is reported as fit");
    }
}
