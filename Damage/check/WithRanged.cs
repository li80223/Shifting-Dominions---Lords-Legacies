using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using MathF = System.MathF;
using TaleWorlds.MountAndBlade;

/// <summary>What Gear says about bows and arrows, with a stand-in for Gear, through the game's own hit and stat code.</summary>
static class WithRanged
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    class Heads : IRangedWeapons
    {
        public readonly List<string> Asked = new List<string>();
        public bool TryGet(string itemId, int usage, out float drawKg, out Spanning spanning, out bool reloadWalking, out bool reloadMounted) { drawKg = 0; spanning = default; reloadWalking = reloadMounted = false; return false; }
        public bool TryGetDraw(string itemId, int usage, float skill, float strength, out BowDraw draw) { draw = default; return false; }
        public bool TryGetArrow(string itemId, out float sharpness, out float wound)
        {
            Asked.Add(itemId); sharpness = 1f; wound = 1f;
            if (itemId == "check_broad") { sharpness = 0.7f; wound = 1.3f; return true; }
            return itemId == "check_plain";
        }
    }

    internal static MissionWeapon Arrow(string id, WeaponClass type = WeaponClass.Arrow)
    {
        MissionWeapon arrow = Checks.Weapon(type, 0.05f, 90, 0.1f, 0.5f, 0f, 1f, DamageTypes.Pierce);
        arrow.Item.StringId = id; Checks.Set(arrow.CurrentUsageItem, "WeaponFlags", WeaponFlags.Consumable);
        Checks.Set(arrow.CurrentUsageItem, "ThrustDamage", 3); Checks.Set(arrow.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        return arrow;
    }

    /// <summary>A missile hit of 60 of the game's damage on a bare chest, always with the same luck.</summary>
    internal static HitResult Shot(Agent victim, Agent by, MissionWeapon arrow, float damage = 60f, DamageTypes type = DamageTypes.Pierce, bool missile = true)
    {
        typeof(OverhaulDamage.SubModule).Assembly.GetType("OverhaulDamage.HitInput", true).GetField("_random", Any).SetValue(null, new Random(5));
        Checks.Hit(victim, arrow, BoneBodyPartType.Chest, StrikeType.Thrust, type, damage, 0, attacker: by, missile: missile, slot: 17);
        return Checks.Pending(victim);
    }

    public static void Run(MissionGameModels models)
    {
        Agent victim = Checks.Person(31, new Equipment()), archer = Checks.Person(32, new Equipment());
        MissionWeapon plain = Arrow("check_plain"), broad = Arrow("check_broad"), axe = Arrow("check_unknown", WeaponClass.Javelin);
        HitResult before = Shot(victim, archer, broad);
        var gear = new Heads(); Services.Register<IRangedWeapons>(gear);
        HitResult now = Shot(victim, archer, broad), same = Shot(victim, archer, plain), thrown = Shot(victim, archer, axe);
        Checks.Check(gear.Asked.SequenceEqual(new[] { "check_broad", "check_plain", "check_unknown" }), "a missile hit asks Gear once, by the arrow's own id");
        Checks.Check(Math.Abs(now.Wound / before.Wound - 1.3f * MathF.Pow(0.7f, Tuning.PierceWoundPower)) < 0.0001f && now.Bruise == before.Bruise, $"a broad head: sharpness x 0.7, wound x 1.3, each once ({before.Wound:0.0} to {now.Wound:0.0}), and the same bruise");
        Checks.Check(same.Wound == before.Wound && thrown.Wound == before.Wound, "a plain arrow, and a javelin Gear has no answer for, hit as without Gear");
        gear.Asked.Clear(); HitResult blunt = Shot(victim, archer, broad, type: DamageTypes.Blunt); Shot(victim, archer, broad, missile: false);
        Checks.Check(blunt.Wound == 0f && gear.Asked.Count == 1, "a blunt hit stays blunt, and an arrow used in the hand is no shot");

        MissionWeapon bow = Checks.Weapon(WeaponClass.Bow, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce);
        Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon | WeaponFlags.NotUsableWithOneHand); Checks.Set(bow.CurrentUsageItem, "AmmoClass", WeaponClass.Arrow); Checks.Set(bow.CurrentUsageItem, "ThrustDamage", 50); Checks.Set(bow.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        Strike Troop(MissionWeapon arrow) { var e = new Equipment(); e[EquipmentIndex.Weapon0] = new EquipmentElement(bow.Item); e[EquipmentIndex.Weapon1] = new EquipmentElement(arrow.Item); return TroopBook.Kit(e, _ => 100, 100).Shots.Single(); }
        Strike a = Troop(plain), b = Troop(broad);
        Checks.Check(Math.Abs(b.Sharpness / a.Sharpness - 0.7f) < 0.0001f && Math.Abs(b.ExtraWound - 0.3f) < 0.0001f && a.ExtraWound == 0f && a.EnergyJ == b.EnergyJ, "the figures for Auto-resolve count the arrow the same way");
        Services.Unregister<IRangedWeapons>();
        Checks.Check(Shot(victim, archer, broad).Wound == before.Wound && Troop(broad).Sharpness == a.Sharpness, "without Gear everything is as before");
        foreach (Agent man in new[] { victim, archer }) WithCombat.Forget(man);
        Speeds(models);
    }

    /// <summary>A stand-in for Skills: one man, whom it may not know yet.</summary>
    class Men : IFighterSkills
    {
        public bool Known; public float Strength; public int Changes, Asked; public readonly HashSet<int> Who = new HashSet<int>();
        public bool OfAgent(int agent, out FighterSkill skill) { Asked++; Who.Add(agent); skill = new FighterSkill(SkillGroup.Bow, 1f, Strength, 0.9f, 0.9f, 0.9f, Knack.None); return Known; }
        public bool OfTroop(string characterId, out FighterSkill skill) { skill = default; return false; }
        public SkillGroup OfItem(string itemId) => SkillGroup.None;
        public float Change(int agent, SkillEffect effect, SkillMoment moment) { Changes++; return 0.5f; }
        public void Claim(SkillEffect effects) => Changes++;
    }

    /// <summary>Draws a bow fully from skill 200 on, with full strength from 160, and below that gets half the energy. A slow crossbow.</summary>
    internal class Pull : IRangedPace
    {
        public float Strength = -1f;
        public bool TryGetPace(string itemId, int usage, float skill, float strength, out float arrowSpeed, out float drawSpeed, out float reloadSpeed)
        {
            Strength = strength; arrowSpeed = drawSpeed = reloadSpeed = 1f;
            // The javelin gets an answer too: we must not use it.
            if (itemId == "check_crossbow") reloadSpeed = 0.5f; else if (itemId == "check_odd") { arrowSpeed = 0f; drawSpeed = float.NaN; reloadSpeed = -1f; }
            else if (skill < 200f - 40f * strength) { arrowSpeed = MathF.Sqrt(0.5f); drawSpeed = 0.8f; }
            return itemId != "check_unknown_bow";
        }
    }

    internal static MissionWeapon Shooter(string id, WeaponClass type, WeaponClass ammo, int damage = 50)
    {
        MissionWeapon bow = Checks.Weapon(type, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce); bow.Item.StringId = id;
        Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon | (type == WeaponClass.Javelin ? WeaponFlags.Consumable : WeaponFlags.NotUsableWithOneHand)); Checks.Set(bow.CurrentUsageItem, "AmmoClass", ammo);
        Checks.Set(bow.CurrentUsageItem, "ThrustDamage", damage); Checks.Set(bow.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce); Checks.Set(bow.CurrentUsageItem, "ThrustSpeed", 90);
        return bow;
    }

    /// <summary>The game's list of skills, which only a running game has. The answer puts back what was there.</summary>
    internal static Action Skills()
    {
        FieldInfo running = typeof(Game).GetFields(Any).First(f => f.IsStatic && f.FieldType == typeof(Game)); object before = running.GetValue(null);
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game)); GC.SuppressFinalize(game);
        var skills = RuntimeHelpers.GetUninitializedObject(typeof(DefaultSkills));
        foreach (FieldInfo f in typeof(DefaultSkills).GetFields(Any).Where(f => f.FieldType == typeof(SkillObject))) f.SetValue(skills, new SkillObject(f.Name));
        Checks.Set(game, "DefaultSkills", skills); running.SetValue(null, game);
        return () => running.SetValue(null, before);
    }

    /// <summary>What the game's own code makes of a missile: the magnitude our rules are given.</summary>
    internal static float Magnitude(Agent by, MissionWeapon arrow, float damage, float atSpeed)
    {
        object hit = Checks.Landing(arrow, BoneBodyPartType.Chest, StrikeType.Thrust, DamageTypes.Pierce, false, 0.75f, true, 1.3f, missile: true, slot: 17);
        Checks.Set(hit, "MissileTotalDamage", damage); Checks.Set(hit, "MissileStartingBaseSpeed", 80f); Checks.Set(hit, "MissileVelocity", new Vec3(0f, 80f * atSpeed, 0f));
        object[] call = { Checks.Attack(by, arrow, BoneBodyPartType.Chest, DamageTypes.Pierce, 0f, by), hit, 1f, Vec2.Zero, 0f, 0f };
        typeof(MissionCombatMechanicsHelper).GetMethod("ComputeBlowMagnitudeMissile", Any).Invoke(null, call);
        return (float)call[4];
    }

    static void Speeds(MissionGameModels models)
    {
        Action done = Skills();
        AgentStatCalculateModel model = models.AgentStatCalculateModel;
        bool Near(float a, float b) => Math.Abs(a - b) < 0.0002f * Math.Max(1f, b);
        MissionWeapon bow = Shooter("check_bow", WeaponClass.Bow, WeaponClass.Arrow), odd = Shooter("check_odd", WeaponClass.Bow, WeaponClass.Arrow), unknown = Shooter("check_unknown_bow", WeaponClass.Bow, WeaponClass.Arrow);
        MissionWeapon crossbow = Shooter("check_crossbow", WeaponClass.Crossbow, WeaponClass.Bolt), javelin = Shooter("check_javelin", WeaponClass.Javelin, WeaponClass.Undefined), arrow = Arrow("check_plain"), bolt = Arrow("check_bolt", WeaponClass.Bolt);
        AgentDrivenProperties Stats(Agent man, int skill, AgentDrivenProperties p = null) { PlainStats.Skill = PlainStats.Everywhere = skill; p ??= new AgentDrivenProperties(); model.UpdateAgentStats(man, p); return p; }
        (float, float, float) Of(AgentDrivenProperties p) => (p.MissileSpeedMultiplier, p.ThrustOrRangedReadySpeedMultiplier, p.ReloadSpeed);
        bool Is(AgentDrivenProperties p, float fly, float draw, float reload) => Near(p.MissileSpeedMultiplier, fly) && Near(p.ThrustOrRangedReadySpeedMultiplier, draw) && Near(p.ReloadSpeed, reload);
        Agent archer = RealCombat.Armed(33, bow), arbalist = RealCombat.Armed(34, crossbow), thrower = RealCombat.Armed(35, javelin), other = RealCombat.Armed(36, unknown), strange = RealCombat.Armed(37, odd);
        float half = MathF.Sqrt(0.5f);

        // Nobody supplies it: the game as it is.
        Checks.Check(Is(Stats(archer, 100), 1f, 1f, 1f) && Near(model.GetWeaponDamageMultiplier(archer, arrow.CurrentUsageItem), 1.11f), "without Gear, a bow keeps the game's speeds and its rise of damage with skill (x 1.11 at 100)");
        float gameHit = Magnitude(archer, arrow, 60f, 1f), slowHit = Magnitude(archer, arrow, 60f, 0.8f);
        Checks.Check(Near(gameHit, 60f * 1.11f) && Near(slowHit / gameHit, 0.64f), $"the game's own hit goes with the square of the arrow's speed: at 80% of it, {slowHit / gameHit:P0} is left");

        var gear = new Pull(); Services.Register<IRangedPace>(gear);
        AgentDrivenProperties weak = Stats(archer, 100); float weakFactor = model.GetWeaponDamageMultiplier(archer, arrow.CurrentUsageItem), weakHit = Magnitude(archer, arrow, 60f, weak.MissileSpeedMultiplier);
        Checks.Check(Is(weak, half, 0.8f, 1f) && gear.Strength == 0f, "a man too weak for his bow draws it slower and shoots slower arrows; his strength is 0 until Skills says");
        Checks.Check(weakFactor == 1f && Near(weakHit, 30f), $"the slower arrow alone halves the hit ({60f * 1.11f:0} to {weakHit:0}), and the game's rise with skill is gone");
        HitResult full = Shot(archer, archer, arrow, 60f), halved = Shot(archer, archer, arrow, weakHit);
        Checks.Check(Near(halved.Blow / full.Blow, 0.5f), "our joules follow: half the speed's square is half the energy");
        AgentDrivenProperties strong = Stats(archer, 300);
        Checks.Check(Is(strong, 1f, 1f, 1f) && Near(model.GetWeaponDamageMultiplier(archer, arrow.CurrentUsageItem), 1f), "a strong archer has the game's speeds, and no flat rise either: his gain is the full draw");
        var again = Stats(archer, 100); for (int i = 0; i < 20; i++) Stats(archer, 100, again);
        Checks.Check(Of(again).Equals(Of(weak)), "twenty updates in a row multiply once");
        Checks.Check(Is(Stats(arbalist, 100), 1f, 1f, 0.5f) && model.GetWeaponDamageMultiplier(arbalist, bolt.CurrentUsageItem) == 1f, "a slow crossbow only reloads slower; the game never gave crossbows damage for skill");
        Checks.Check(Is(Stats(thrower, 100), 1f, 1f, 1f) && Near(model.GetWeaponDamageMultiplier(thrower, javelin.CurrentUsageItem), 1f), "a javelin keeps its speed, even if Gear has an answer for it");
        Checks.Check(Is(Stats(other, 100), 1f, 1f, 1f) && Near(model.GetWeaponDamageMultiplier(other, arrow.CurrentUsageItem), 1.11f), "a bow Gear doesn't know is the game's, skill included");
        Checks.Check(Is(Stats(strange, 100), 1f, 1f, 1f), "senseless factors count as 1");

        // Strength, from a stand-in for Skills.
        var men = new Men { Strength = 1f }; Services.Register<IFighterSkills>(men);
        AgentDrivenProperties early = Stats(archer, 170); bool notYet = Is(early, half, 0.8f, 1f) && gear.Strength == 0f;
        men.Known = true; AgentDrivenProperties listed = Stats(archer, 170);
        Checks.Check(notYet && Is(listed, 1f, 1f, 1f) && gear.Strength == 1f, "a man Skills doesn't know yet has strength 0; once it does, his next update has it, and he draws his bow fully");
        men.Strength = 0.57f; Stats(archer, 170); bool newer = gear.Strength == 0.57f; int asked = men.Asked; Stats(archer, 170); Stats(archer, 170);
        Checks.Check(newer && men.Asked == asked + 2, "it is asked anew at every update, so nothing old is kept");
        men.Strength = 0f; AgentDrivenProperties hero = Stats(archer, 170);
        Checks.Check(Is(hero, half, 0.8f, 1f) && gear.Strength == 0f, "a hero, for whom Skills says 0, is as before");
        men.Strength = 1f; Stats(arbalist, 100); Stats(thrower, 100);
        men.Known = false; Stats(archer, 170); bool forgotten = gear.Strength == 0f; men.Known = true;
        var kit = new Equipment(); kit[EquipmentIndex.Weapon0] = new EquipmentElement(bow.Item); kit[EquipmentIndex.Weapon1] = new EquipmentElement(arrow.Item); TroopBook.Kit(kit, _ => 170, 100);
        Checks.Check(forgotten && gear.Strength == 0f && men.Changes == 0 && men.Who.SetEquals(new[] { 33, 34 }), "0 again when he is gone; a troop's figures ask about no man; and Change is never asked, so strength counts once");
        Services.Unregister<IFighterSkills>(); Stats(archer, 170); Checks.Check(gear.Strength == 0f, "without Skills it is 0");

        // The arrow is still in the air when he draws his sword or drops his bow for a javelin.
        var slots = (MissionWeapon[])typeof(MissionEquipment).GetField("_weaponSlots", Any).GetValue(archer.Equipment);
        slots[0] = javelin; AgentDrivenProperties swapped = Stats(archer, 100, again); float inFlight = model.GetWeaponDamageMultiplier(archer, arrow.CurrentUsageItem);
        Checks.Check(Is(swapped, 1f, 1f, 1f) && inFlight == 1f && Near(model.GetWeaponDamageMultiplier(archer, javelin.CurrentUsageItem), 1f), "when he changes to a javelin the speeds go back, while an arrow still flying keeps what it was shot with");
        slots[0] = bow;
        Soldiers.Of(archer).Body.Hit(new HitResult { Kind = DamageKind.Cut, Part = BodyPart.Arms, Wound = 20 }, 20, false, 0);
        float arm = Soldiers.Of(archer).Body.ArmStrength; AgentDrivenProperties hurt = Stats(archer, 100);
        Checks.Check(arm < 1f && Is(hurt, half, 0.8f * arm, arm), "a wounded arm slows drawing and reloading on top, each once, and leaves the arrow's speed");

        // The figures for Auto-resolve.
        Strike Troop(int skill) { var e = new Equipment(); e[EquipmentIndex.Weapon0] = new EquipmentElement(bow.Item); e[EquipmentIndex.Weapon1] = new EquipmentElement(arrow.Item); return TroopBook.Kit(e, _ => skill, 100).Shots.Single(); }
        Strike thrown; { var e = new Equipment(); e[EquipmentIndex.Weapon0] = new EquipmentElement(javelin.Item); thrown = TroopBook.Kit(e, _ => 100, 100).Shots.Single(); }
        Checks.Check(Near(Troop(100).EnergyJ, 26.5f * Tuning.JoulesPerMissileDamage) && Near(Troop(200).EnergyJ, 53f * Tuning.JoulesPerMissileDamage) && Near(thrown.EnergyJ, 50f * Tuning.JoulesPerMissileDamage), $"Auto-resolve's figures follow: {Troop(100).EnergyJ:0} J for the weak archer, {Troop(200).EnergyJ:0} J for the strong one, a javelin as before");

        // The game's own models under ours: they get as far as these speeds, then stop at something only the engine knows.
        FieldInfo current = typeof(Mission).GetField("_current", Any); object before = current.GetValue(null);
        var battle = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(battle); current.SetValue(null, battle);
        Checks.Set(archer, "_controllerTypePointer", typeof(Agent).GetField("_statePointer", Any).GetValue(archer));
        bool Anew(AgentStatCalculateModel game)
        {
            var p = new AgentDrivenProperties { MissileSpeedMultiplier = 7f, ThrustOrRangedReadySpeedMultiplier = 7f, ReloadSpeed = 7f };
            try { game.UpdateAgentStats(archer, p); } catch (NullReferenceException) { }
            return p.MissileSpeedMultiplier == 1f && p.ThrustOrRangedReadySpeedMultiplier <= 1f && p.ReloadSpeed <= 1f;
        }
        PlainStats.Real = true; bool custom = Anew(new PlainStats()); PlainStats.Real = false;
        Checks.Check(custom && Anew((AgentStatCalculateModel)Activator.CreateInstance(Assembly.Load("SandBox").GetType("SandBox.GameComponents.SandboxAgentStatCalculateModel", true))), "the game's own models, custom battle and campaign, set these three speeds anew at every update");
        current.SetValue(null, before);

        Services.Unregister<IRangedPace>();
        Checks.Check(Is(Stats(RealCombat.Armed(38, bow), 100), 1f, 1f, 1f) && Near(Magnitude(NoEngine.Agents[38], arrow, 60f, 1f), gameHit) && Near(Troop(100).EnergyJ, 53f * Tuning.JoulesPerMissileDamage), "and without Gear everything is the game's again");
        foreach (Agent man in new[] { archer, arbalist, thrower, other, strange, NoEngine.Agents[38] }) WithCombat.Forget(man);
        PlainStats.Skill = 0; PlainStats.Everywhere = 100; done();
    }
}
