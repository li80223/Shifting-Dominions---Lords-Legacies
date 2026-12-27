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

/// <summary>
/// The built Combat module in place of the stand-in: its decision about a guard, its ledger, its sprint and its push, against our models. It is found
/// by name, so this check still builds without it. When Combat changes one of the names below, only this file needs work.
/// </summary>
static class RealCombat
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static Assembly _combat;
    /// <summary>Set by --level: Combat's level for everything it is on for, by its own name.</summary>
    static string _top;
    static Type Its(string name) => _combat.GetType("OverhaulCombat." + name, true);
    /// <summary>What a newer Combat asks for besides is left as it is when nobody says anything.</summary>
    static object Call(string type, string method, params object[] with)
    {
        MethodInfo found = Its(type).GetMethods(Any).Where(m => m.Name == method).OrderBy(m => m.GetParameters().Length == with.Length ? 0 : 1).First();
        return found.Invoke(null, with.Concat(found.GetParameters().Skip(with.Length).Select(p => p.DefaultValue)).ToArray());
    }
    static float Number(string name) => Convert.ToSingle(Its("Tuning").GetField(name, Any).GetValue(null));
    /// <summary>By the names up to Combat 0.12; since 0.14 there are only a few named settings.</summary>
    static void Level(string name)
    {
        Type levels = Its("TestLevel");
        if (!Enum.IsDefined(levels, name)) name = name == "Watch" ? "Off" : name == "Blocks" || name == "Stabs" ? "BlockOnly" : _top ?? (name == "Grapple" ? "Everything" : "NoGrapples");
        Its("Features").GetField("Level", Any).SetValue(null, Enum.Parse(levels, name));
    }
    static bool Knows(string level) => Enum.IsDefined(Its("TestLevel"), level) || Enum.IsDefined(Its("TestLevel"), "BlockOnly");

    public static void Run(string folder, string level)
    {
        _top = level;
        if (folder == null) { Console.WriteLine("      not tried with the real Combat module: add --combat <its build folder>"); return; }
        _combat = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulCombat.dll"));
        Console.WriteLine("      with the real Combat module, version " + _combat.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        // Its bridge replaces the stand-in.
        AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulCombat.Bridge.dll")).GetType("OverhaulCombat.Bridge", true).GetMethod("Connect").Invoke(null, null);
        World();
        RangedWithDamage();
        // Switch Combat to progressive test levels for the level-by-level contract checks below.
        Its("Choices").GetField("Stance", Any)?.SetValue(null, false);
        FieldInfo blockChoice = Its("Choices").GetField("Block", Any);
        blockChoice?.SetValue(null, Enum.Parse(blockChoice.FieldType, "Game"));
        Guards();
        Openings();
        OnceEach();
        Sprint();
        SoldiersSprint();
        Pushes();
        MountIt();
        NoErrors();
    }

    /// <summary>Combat catches its own errors and writes them down; here they must show.</summary>
    static void NoErrors()
    {
        var lines = (List<string>)Its("TestLog").GetField("Lines", Any).GetValue(null);
        string error = lines.FirstOrDefault(l => l.Contains("Exception"));
        Checks.Check(error == null, "Combat reported no error" + (error == null ? "" : ": " + error));
    }

    /// <summary>What the rules ask the game for: skills, and how fast a weapon is at each point of a swing.</summary>
    static void World()
    {
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game)); GC.SuppressFinalize(game);
        Checks.Set(game, "DefaultSkills", RuntimeHelpers.GetUninitializedObject(typeof(DefaultSkills)));
        typeof(Game).GetField("_current", Any).SetValue(null, game);
        foreach (var (name, value) in new[] { (ManagedParametersEnum.SwingCombatSpeedGraphZeroProgressValue, 0.3f), (ManagedParametersEnum.SwingCombatSpeedGraphFirstMaximumPoint, 0.15f),
            (ManagedParametersEnum.SwingCombatSpeedGraphSecondMaximumPoint, 0.54f), (ManagedParametersEnum.SwingCombatSpeedGraphOneProgressValue, 0f), (ManagedParametersEnum.StunPeriodMax, 0.8f) })
            ManagedParameters.SetParameter(name, value);
    }

    internal static Agent Armed(int index, MissionWeapon weapon, Equipment worn = null, MissionWeapon? shield = null)
    {
        Agent agent = Checks.Person(index, worn ?? new Equipment());
        var held = new MissionEquipment(); var slots = (MissionWeapon[])typeof(MissionEquipment).GetField("_weaponSlots", Any).GetValue(held); slots[0] = weapon; if (shield.HasValue) slots[1] = shield.Value;
        IntPtr hands = Marshal.AllocHGlobal(16); for (int i = 0; i < 16; i += 4) Marshal.WriteInt32(hands, i, 0);
        Marshal.WriteInt32(hands, 4, shield.HasValue ? 1 : (int)EquipmentIndex.None);
        Checks.Set(agent, "Equipment", held); Checks.Set(agent, "AgentDrivenProperties", new AgentDrivenProperties()); Checks.Set(agent, "_health", 100f);
        Checks.Set(agent, "_primaryWieldedItemIndexPointer", (UIntPtr)(ulong)hands.ToInt64()); Checks.Set(agent, "_offHandWieldedItemIndexPointer", (UIntPtr)(ulong)(hands + 4).ToInt64());
        Checks.Set(agent, "_movementDirectionPointer", (UIntPtr)(ulong)(hands + 8).ToInt64());
        agent.UpdateAgentProperties();
        return NoEngine.Agents[index] = agent;
    }

    static void Guards()
    {
        FieldInfo speedAt = Its("Guards").GetField("_speedAt", Any);
        speedAt.SetValue(null, typeof(MissionCombatMechanicsHelper).GetMethod("SpeedGraphFunction", Any).CreateDelegate(speedAt.FieldType));
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt), sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut), dagger = Checks.Weapon(WeaponClass.Dagger, 0.35f, 35, 0.005f, 0.08f, 3f, 3f, DamageTypes.Cut);
        var helmet = new Equipment(); helmet[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 47);
        Agent strong = Armed(13, mace), weak = Armed(11, sword, helmet), light = Armed(12, dagger);

        // The game's own step for a weapon that meets a guard, then Combat's, which has the last word. Called one after the other:
        // Harmony can't patch in the .NET this check runs on. That the patch fits is for tools\patch-check.ps1.
        MethodInfo meets = typeof(MissionCombatMechanicsHelper).GetMethod("GetDefendCollisionResults", Any);
        bool Broken(Agent by, Agent on, StrikeType strike = StrikeType.Swing)
        {
            var given = new Dictionary<string, object> { ["attackerAgent"] = by, ["defenderAgent"] = on, ["collisionResult"] = CombatCollisionResult.Blocked, ["attackerWeaponSlotIndex"] = 0,
                ["strikeType"] = strike, ["attackDirection"] = Agent.UsageDirection.AttackLeft, ["collisionDistanceOnWeapon"] = 0.5f, ["attackProgress"] = 0.3f };
            foreach (MethodInfo step in new[] { meets, Its("Guards").GetMethod("AfterDefend", Any) })
            {
                ParameterInfo[] asks = step.GetParameters();
                object[] with = asks.Select(p => given.TryGetValue(p.Name, out object v) ? v : Activator.CreateInstance(p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType)).ToArray();
                step.Invoke(null, with);
                for (int i = 0; i < asks.Length; i++) given[asks[i].Name] = with[i];
            }
            return (bool)given["crushedThrough"];
        }
        float Left(Agent by, Agent on) { float left = 1f; AttackCollisionData hit = default; MissionCombatMechanicsHelper.UpdateMomentumRemaining(ref left, default, in hit, by, on, in mace, true); return left; }
        float Blow(float left) { Checks.Hit(weak, mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, 24f * left, 47, attacker: strong); return Checks.Pending(weak).Blow; }

        // Combat 0.12 has its own block in every level.
        FieldInfo block = Its("Choices").GetField("Block", Any); object blockWas = block?.GetValue(null);
        if (Enum.IsDefined(Its("TestLevel"), "Watch")) block?.SetValue(null, Enum.Parse(block.FieldType, "Game"));
        Level("Watch");
        Broken(strong, weak);
        Checks.Check(Hooks.Strain(13, 11) == null && Math.Abs(Left(strong, weak) - 0.3f) < 0.001f, "while Combat only watches, a crushed guard leaves the game's 30%");
        block?.SetValue(null, blockWas);
        Call("Guards", "Clear"); Level("Blocks");
        bool broken = Broken(strong, weak); NoErrors(); float? strain = Hooks.Strain(13, 11);
        Checks.Check(broken && Hooks.Defence(13, 11) == Defence.Overpowered && strain > Number("GuardLimit"), $"a mace breaks a sword's guard, and we hear the strain ({strain:0.00})");
        float left = Left(strong, weak);
        Checks.Check(Math.Abs(left - (1f - 1f / strain.Value)) < 0.001f, $"{left:P0} of the force is left, by the strain Combat worked out");
        float whole = Blow(1f), part = Blow(left);
        Checks.Check(Math.Abs(part - whole * left) < 0.02f * whole, $"and it is taken off the blow once ({whole:0} J, {part:0} J)");
        Checks.Check(!Broken(light, strong) && Hooks.Defence(12, 13) == Defence.Blocked, "a dagger doesn't break the mace's guard");
        Call("Guards", "Clear");

        if (Knows("Stabs"))
        {
            Level("Stabs");
            bool past = Broken(light, weak, StrikeType.Thrust);
            Checks.Check(past && Hooks.Defence(12, 11) == Defence.Open && Left(light, weak) == 1f, "a stab goes past a guard that is only held up, with all its force");
            Call("Guards", "Clear"); Level("Blocks");
        }

        Soldiers.Of(weak).Body.Hit(new HitResult { Kind = DamageKind.Cut, Part = BodyPart.Arms, Wound = 20 }, 20, false, 0);
        Broken(strong, weak);
        Checks.Check(Soldiers.FitnessOf(11) < 1f && Hooks.Strain(13, 11) > strain, $"a wounded arm makes his guard weaker (strain {Hooks.Strain(13, 11):0.00})");
        Call("Guards", "Clear");
        Checks.Check(Hooks.Defence(13, 11) == null, "when the attack is over, we hear nothing more");
    }

    /// <summary>What Combat says about a man who can't answer is there while the hit is worked out, also from another thread.</summary>
    static void Openings()
    {
        Level("Sprint"); Agent man = Armed(15, Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut));
        FieldInfo clock = Its("Men").GetField("_now", Any); object was = clock.GetValue(null); clock.SetValue(null, 10f);
        Checks.Check(Hooks.Open(15) == null, "Combat says nothing about a man it hasn't met yet");
        Call("Men", "Spend", man, 0f, 10f); float? ready = Hooks.Open(15);
        Call("Men", "Opens", 15, 0.35f, 10f); float? open = Hooks.Open(15), other = System.Threading.Tasks.Task.Run(() => Hooks.Open(15)).Result;
        clock.SetValue(null, 10.25f); float? later = Hooks.Open(15); clock.SetValue(null, 10.5f); float? over = Hooks.Open(15);
        Checks.Check(ready == 0f && Math.Abs(open.Value - 0.7f) < 0.01f && other == open && Math.Abs(later.Value - 0.2f) < 0.01f && over == 0f, $"it says how open he is, less as time passes ({ready:0.0}, {open:0.0}, {later:0.0}, {over:0.0})");
        // His own swing, as Combat notes it when he lets go.
        Type fights = Its("Committing"); object all = fights.GetField("Fights", Any).GetValue(null), fight = Activator.CreateInstance(fights.GetNestedType("Fight", Any), true);
        fight.GetType().GetField("BusyUntil", Any).SetValue(fight, 11.1f); all.GetType().GetMethod("TryAdd").Invoke(all, new[] { 15, fight });
        float? windsUp = Hooks.Open(15); fight.GetType().GetField("Held", Any).SetValue(fight, true); float? swings = Hooks.Open(15);
        Checks.Check(windsUp == 0f && swings == 1f, "in his own swing he is open, while he draws back he isn't");
        Call("Men", "Staggers", 15, 0.5f, 12f); all.GetType().GetMethod("Clear").Invoke(all, null); clock.SetValue(null, 12f);
        Checks.Check(Math.Abs(Hooks.Open(15).Value - 1f) < 0.01f, "so is one who has just been struck");
        // A block at the wrong moment: Combat opens him while that very blow is landing. It counts from our next tick on.
        Type ours = typeof(StrikeModel).Assembly.GetType("OverhaulDamage.Openings", true);
        var field = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(field);
        typeof(Mission).GetField("_activeAgents", Any).SetValue(field, new TaleWorlds.MountAndBlade.Missions.AgentList(new List<Agent> { man }));
        float? Before() => (float?)ours.GetMethod("Of", Any).Invoke(null, new object[] { 15 });
        void Tick() => ours.GetMethod("Tick", Any).Invoke(null, new object[] { field });
        clock.SetValue(null, 20f); Tick(); float? calm = Before(); Call("Men", "OpenUp", man, 1f, 20f); float? itself = Before(), told = Hooks.Open(15); Tick(); float? next = Before();
        clock.SetValue(null, 20.75f); float? fading = Before(); ours.GetMethod("Clear", Any).Invoke(null, null);
        Checks.Check(calm == 0f && told == 1f && itself == 0f && next == 1f && Math.Abs(fading.Value - 0.5f) < 0.01f, $"the blow that opens him finds him ready, the next one open ({itself:0.0}, {next:0.0}), less as time passes ({fading:0.0})");
        // Since 0.16.2 others see him open for longer than he is held up himself.
        if (Its("Men").GetMethod("MissedBlock", Any) != null)
        {
            clock.SetValue(null, 30f); Tick(); Call("Men", "MissedBlock", man, 30f); float? first = Before(); Tick(); clock.SetValue(null, 31.2f); Tick(); float? still = Before(); clock.SetValue(null, 31.8f); Tick(); float? closed = Before(); ours.GetMethod("Clear", Any).Invoke(null, null);
            Checks.Check(first == 0f && still == 1f && closed == 0f, $"a block that failed: not for that blow ({first:0.0}), still wholly open 1.2 s later ({still:0.0}), over after 1.8 s ({closed:0.0})");
        }
        clock.SetValue(null, was); Call("Men", "Reset"); Checks.Check(Hooks.Open(15) == null, "and after the battle it knows nobody");
    }

    /// <summary>
    /// Breath, a beaten guard, an opening and a stopped blow, each settled by one of the two modules and counted once. The contracts are only named inside,
    /// as an older Combat doesn't publish them.
    /// </summary>
    static void OnceEach()
    {
        if (Hooks.BlowStrength == null || _combat.GetType("OverhaulCombat.Bounce") == null) { Console.WriteLine("      this Combat tells nothing about tired blows"); return; }
        Level("Grapple");
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt), sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        var plate = new Equipment(); plate[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 60);
        Agent by = Armed(25, mace), on = Armed(26, sword, plate), cuts = Armed(27, sword);
        FieldInfo clock = Its("Men").GetField("_now", Any); object was = clock.GetValue(null);
        float now = Mission.Current.CurrentTime; clock.SetValue(null, now);
        float Joules(float magnitude) { Checks.Hit(on, mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, magnitude, 60, attacker: by); foreach (ArmourPiece p in Soldiers.Of(on).Armour[(int)BodyPart.Head]) p.Wear = 0f; return Checks.Pending(on).Blow; }
        void Look(Agent who) => Call("Men", "Look", who);

        // Fresh, then without any breath.
        Look(by); Call("Men", "Strikes", by, false, now);
        float? freshForce = Hooks.BlowStrength(25); float fresh = Joules(24f), freshSwing = by.AgentDrivenProperties.SwingSpeedMultiplier;
        float Game() { AttackCollisionData hit = Checks.Landing(mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, false, 0.75f, true, 1.3f); var attack = (AttackInformation)Checks.Attack(on, mace, BoneBodyPartType.Head, DamageTypes.Blunt, 60, by); return MissionCombatMechanicsHelper.CalculateBaseMeleeBlowMagnitude(in attack, in hit, StrikeType.Swing, 1f, 0.75f, 0f); }
        float gameFresh = Game();
        Call("Men", "Spend", by, 200f, now); Call("Men", "Strikes", by, false, now); Look(by);
        float? tiredForce = Hooks.BlowStrength(25); float tired = Joules(24f), slow = by.AgentDrivenProperties.SwingSpeedMultiplier / freshSwing, zero = Convert.ToSingle(Its("Choices").GetField("SwingAtZero", Any).GetValue(null));
        // Until Combat 0.16.4 speed and strength fell together; since 0.16.5 a man without breath loses less of his speed.
        float slows = Its("Choices").GetField("SwingTired", Any) is FieldInfo swingTired ? Convert.ToSingle(swingTired.GetValue(null)) : zero;
        Checks.Check(freshForce == 1f && Math.Abs(tiredForce.Value - zero * zero) < 0.001f && Math.Abs(tired / fresh - zero * zero) < 0.005f, $"without breath a blow has {tired / fresh:P0} of its force, the square of its strength, once");
        Checks.Check(Math.Abs(slow - slows) < 0.001f && Game() == gameFresh, $"his swings are slower, {slow:0.00} times, and the game's own figure for the hit doesn't notice, so the speed isn't counted a second time");
        float set = by.AgentDrivenProperties.SwingSpeedMultiplier; bool same = true; foreach (float faster in new[] { 1.15f, 1.3f, 1.5f }) { by.AgentDrivenProperties.SwingSpeedMultiplier = faster; same &= Game() == gameFresh; }
        by.AgentDrivenProperties.SwingSpeedMultiplier = set; int stat = mace.CurrentUsageItem.SwingSpeed; Checks.Set(mace.CurrentUsageItem, "SwingSpeed", (int)(stat * 1.3f)); float heavier = Game() / gameFresh; Checks.Set(mace.CurrentUsageItem, "SwingSpeed", stat);
        Checks.Check(same && heavier > 1.6f && Game() == gameFresh, $"nor does a faster man hit harder by himself; only a weapon with 30% more speed of its own does, {heavier:0.00} times");

        // A blow in a hold: Combat says it anew.
        Call("Men", "StrikesInHold", by, 0.8f, now);
        Checks.Check(Math.Abs(Joules(24f) / fresh - 0.8f) < 0.005f, "a blow in a hold has the force Combat gives for it, not that of the last one before");

        // A worn guard breaks: the share that goes through, and the breath, each once.
        Call("Guards", "Clear"); Call("Men", "Strikes", by, false, now);
        float through = 0.5f;
        Checks.Check(Math.Abs(Joules(24f * through) / fresh - through * zero * zero) < 0.005f, "half of a tired blow that breaks a worn guard is half of its force, no less");

        // An opening of the player's own.
        Call("Men", "Spend", on, 0f, now); Agent main = Mission.Current.MainAgent; Checks.Set(Mission.Current, "_mainAgent", on);
        float? ready = Hooks.Open(26); Call("Committing", "Open", now, 0.8f); float? open = Hooks.Open(26); Its("Committing").GetField("_openUntil", Any).SetValue(null, 0f);
        Checks.Set(Mission.Current, "_mainAgent", main);
        Checks.Check(ready == 0f && open == 1f, "the player's broken guard or missed parry counts as an opening");

        // A cut that a helmet stops: Combat hears it from us in its own step for a hit, and holds him longer.
        Type fights = Its("Committing"); object all = fights.GetField("Fights", Any).GetValue(null), fight = Activator.CreateInstance(fights.GetNestedType("Fight", Any), true);
        FieldInfo Of(string name) => fight.GetType().GetField(name, Any);
        Of("Held").SetValue(fight, true); all.GetType().GetMethod("TryAdd").Invoke(all, new[] { 27, fight });
        object logic = RuntimeHelpers.GetUninitializedObject(_combat.GetTypes().First(t => t.Name == "CombatBehavior"));
        NoEngine.Answers["IsEnemy"] = true;
        bool Told(MissionWeapon with, DamageTypes type, bool stopped)
        {
            for (int i = 0; i < 300; i++)
            {
                Of("Bounced").SetValue(fight, false); Of("Landed").SetValue(fight, false);
                AttackCollisionData hit = Checks.Landing(with, BoneBodyPartType.Head, StrikeType.Swing, type, false, 0.75f, true, 1.3f);
                Checks.Hit(on, with, BoneBodyPartType.Head, StrikeType.Swing, type, type == DamageTypes.Cut && stopped ? 6f : 24f, 60, attacker: cuts);
                HitResult result = Checks.Pending(on); foreach (ArmourPiece p in Soldiers.Of(on).Armour[(int)BodyPart.Head]) p.Wear = 0f;
                logic.GetType().GetMethod("OnMeleeHit", Any).Invoke(logic, new object[] { cuts, on, false, hit });
                if (!(bool)Of("Landed").GetValue(fight)) return false;
                if (result.Stopped != stopped) continue;
                return (bool)Of("Bounced").GetValue(fight) == stopped;
            }
            return false;
        }
        Checks.Check(Told(sword, DamageTypes.Cut, true) && Told(mace, DamageTypes.Blunt, false), "Combat hears in its own step for the hit that a helmet stopped a cut, and that it never stops a mace");
        NoEngine.Answers.Clear(); all.GetType().GetMethod("Clear").Invoke(all, null); Call("Men", "Reset"); clock.SetValue(null, was); Call("Guards", "Clear");
        foreach (Agent a in new[] { by, on, cuts }) WithCombat.Forget(a);
    }

    static void Sprint()
    {
        Agent player = Armed(14, Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut));
        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 4f); NoEngine.Answers["GetTotalMass"] = 90f;
        Level("Sprint"); Call("Exertion", "Reset");
        float walk = player.AgentDrivenProperties.MaxSpeedMultiplier;
        void Tick(bool wants, float now, float dt) => Call("Exertion", "Tick", player, wants, now, dt);
        Tick(true, 1f, 0.1f);
        float quick = player.AgentDrivenProperties.SwingSpeedMultiplier;
        bool sprinting = (bool)Its("Exertion").GetProperty("Sprinting", Any).GetValue(null);
        Checks.Check(sprinting && Math.Abs(player.AgentDrivenProperties.MaxSpeedMultiplier - walk * Number("SprintSpeed")) < 0.001f, $"holding sprint makes him {player.AgentDrivenProperties.MaxSpeedMultiplier / walk:0.0} times as fast, so Combat's own test finds that we are there");
        float fresh = player.AgentDrivenProperties.MaxSpeedMultiplier;
        Tick(true, 2f, 1000f); Tick(true, 2.1f, 0.1f);
        // Up to Combat 0.8 he stopped sprinting; since 0.9 he may go on and gains less.
        float slowSwing = (Its("Choices").GetField("SwingTired", Any) ?? Its("Choices").GetField("SwingAtZero", Any)) is FieldInfo swingAtZero ? Convert.ToSingle(swingAtZero.GetValue(null)) : Number("WindedSwing");
        Checks.Check(player.AgentDrivenProperties.MaxSpeedMultiplier >= walk && player.AgentDrivenProperties.MaxSpeedMultiplier < fresh && Math.Abs(player.AgentDrivenProperties.SwingSpeedMultiplier / quick - slowSwing) < 0.001f
            && Math.Abs(player.AgentDrivenProperties.HandlingMultiplier - Number("WindedGuardSpeed")) < 0.001f, $"out of breath, he is hardly faster than at a run ({player.AgentDrivenProperties.MaxSpeedMultiplier / walk:0.00} times) and his weapon is slower");
        Call("Exertion", "Stop", player);
        Checks.Check(player.AgentDrivenProperties.SwingSpeedMultiplier == 1f, "and stopping puts everything back");
    }

    /// <summary>Battle AI asks for a soldier's sprint through the contract; Combat runs it, and Damage makes him faster.</summary>
    static void SoldiersSprint()
    {
        if (_combat.GetType("OverhaulCombat.Sprints") == null) { Console.WriteLine("      this Combat has no sprint for soldiers"); return; }
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        Agent soldier = Armed(17, sword), enemy = Armed(18, sword);
        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 4f);
        Marshal.WriteInt32((IntPtr)(long)(ulong)(UIntPtr)typeof(Agent).GetField("_movementModePointer", Any).GetValue(soldier), (int)AgentMovementMode.Land);
        Level("Sprint");
        float Pace() => soldier.AgentDrivenProperties.MaxSpeedMultiplier;
        void Tick(float dt) => Call("Sprints", "Tick", Mission.Current, dt);
        bool Ask() => Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.ISprint sprint) && sprint.TryStart(17, 0.5f);
        float walk = Pace(); bool started = Ask(); float fast = Pace();
        Checks.Check(started && Math.Abs(fast - walk * Number("SprintSpeed")) < 0.001f, $"a soldier's sprint, asked for through the contract, makes him {fast / walk:0.0} times as fast, like the player");
        Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.ISprint running); running.Stop(17);
        Checks.Check(Pace() == walk, "and he slows down when it stops");
        // Speed towards the enemy is force, by the game's own formula; ours must pass it on whoever strikes.
        AttackCollisionData hit = Checks.Landing(sword, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Cut, false, 0.75f, true, 1.3f);
        var attack = (AttackInformation)Checks.Attack(enemy, sword, BoneBodyPartType.Chest, DamageTypes.Cut, 0, soldier);
        float Force(float speed) => MissionCombatMechanicsHelper.CalculateBaseMeleeBlowMagnitude(in attack, in hit, StrikeType.Swing, 1f, 0.75f, speed);
        Checks.Check(Force(6f) > Force(4f) && Force(4f) > Force(0f), $"a soldier's cut out of a sprint is harder: {Force(4f) / Force(0f):0.00} times at 4 m/s, {Force(6f) / Force(0f):0.00} at 6");
        Ask(); var logic = (InjuryLogic)Mission.Current.MissionBehaviors.First(b => b is InjuryLogic);
        Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IKnockDowns downs); bool fell = downs.TryKnockDown(17, 18, 1f); Tick(0.1f);
        Checks.Check(fell && Soldiers.FitnessOf(17) == 0f && !(bool)Call("Sprints", "Is", 17) && !Ask(), "knocked down out of a sprint he sprints no more, and can't start again while he lies there");
        for (float t = 0f; t < Tuning.FallenPushSeconds + 0.5f; t += 0.1f) logic.OnMissionTick(0.1f); // that long when Combat lets him choose, else 1 s
        Checks.Check(Soldiers.InjuriesOf(17) == Injuries.None && Ask(), "once he is up he can");
        running.Stop(17); Level("Watch");
    }

    /// <summary>Combat's own steps for the mount and for a blow in a hold, with two men it believes to be in one.</summary>
    static void MountIt()
    {
        if (_combat.GetType("OverhaulCombat.Contest") == null) { Console.WriteLine("      this Combat has no mount"); return; }
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt);
        Agent a = Armed(94, mace), b = Armed(95, mace);
        Type grappling = Its("Grappling"); object New(string name) => Activator.CreateInstance(grappling.GetNestedType(name, Any), true);
        object pair = New("Pair"), top = New("Man"), below = New("Man"), rules = RuntimeHelpers.GetUninitializedObject(Its("Grapple"));
        Checks.Set(rules, "Phase", Enum.Parse(Its("GrapplePhase"), "Hold"));
        Checks.Set(top, "Agent", a); Checks.Set(top, "Seizer", true); Checks.Set(below, "Agent", b);
        Checks.Set(pair, "Seizer", top); Checks.Set(pair, "Held", below); Checks.Set(pair, "Rules", rules);
        var pairs = (System.Collections.IList)grappling.GetField("Pairs", Any).GetValue(null);
        var logic = (InjuryLogic)Mission.Current.MissionBehaviors.First(x => x is InjuryLogic);
        var deliver = InjuryLogic.Deliver; InjuryLogic.Deliver = Mount.Deal;
        int Count(string what) => (int)pair.GetType().GetField(what, Any).GetValue(pair);
        void Keep() => Call("Grappling", "KeepDown", pair, top, below, 0f);
        NoEngine.Answers["GetMovementVelocity"] = Vec2.Zero; Level("Grapple"); pairs.Add(pair);

        Keep(); bool down = Soldiers.InjuriesOf(95) == Injuries.KnockedDown; Keep(); Keep();
        Checks.Check(down && Count("Falls") == 1 && Hooks.InHold(95), "Combat brings him down through our module; while he lies it is refused, and we know that he is held");
        float light = Mount.Final(b, a, mace, 6f);
        Checks.Check(light > 0f && light < 50f && Mount.Final(b, a, mace, 40f) >= 100f, $"with Combat's own word for the mount, a light blow to the head costs {light:0} and a strong one knocks him out");
        float usual = Tuning.HoldSwingForce; Tuning.HoldSwingForce = 0.2f; Call("Grappling", "Deliver", pair, top, true); Tuning.HoldSwingForce = usual;
        Checks.Check(Count("OtherHits") == 1 && b.Health < 100f && b.Health > 0f && Count("Lost") == 0, $"a blow the engine didn't carry out is dealt by us, once ({100f - b.Health:0} health)");
        ((HoldOnce)typeof(InjuryLogic).GetField("Once", Any).GetValue(null)).Clear();
        // As Combat does it: it asks again every quarter of a second, for as long as the hold lasts.
        bool lies = true; for (int i = 0; i < 300; i++) { logic.OnMissionTick(0.1f); if (i % 3 == 0) Keep(); lies &= Soldiers.InjuriesOf(95).HasFlag(Injuries.KnockedDown); }
        Checks.Check(lies && Count("Falls") == 1 && InjuryLogic.FallenOf(95).Reason == FallReason.Helpless && !InjuryLogic.TryRise(95), "for the 30 s of the hold he stays down after that one fall, and can't get up");
        pairs.Remove(pair); bool free = !Hooks.InHold(95); bool ends = Mount.Final(b, a, mace, 6f) >= 100f;
        Checks.Check(free && ends, "when the mount is over, the rule for other men on the ground holds again");
        for (int i = 0; i < 12; i++) logic.OnMissionTick(0.1f);
        Checks.Check(Soldiers.InjuriesOf(95) == Injuries.None, $"and {Tuning.PinnedLeast} s after it he is up");
        if (_combat.GetType("OverhaulCombat.Grounds") != null) EarlyUp(pairs, pair, logic, a, b, Keep);
        InjuryLogic.Deliver = deliver; NoEngine.Answers.Clear(); Level("Watch"); WithCombat.Forget(b);
    }

    /// <summary>Combat 0.16.4 and newer: it asks for the fall by its reason, and its own code gets men up early.</summary>
    static void EarlyUp(System.Collections.IList pairs, object pair, InjuryLogic logic, Agent a, Agent b, Action keep)
    {
        WithCombat.Forget(b); Level("Everything");
        var action = (UIntPtr)typeof(Agent).GetField("_channel0CurrentActionPointer", Any).GetValue(b);
        void Shows(int what) => System.Runtime.InteropServices.Marshal.WriteInt32((IntPtr)(long)(ulong)action, what);
        void Go(float seconds) { for (int i = 0; i < (int)Math.Round(seconds * 20f); i++) logic.OnMissionTick(0.05f); }
        object hooks(string name) => Its("Hooks").GetField(name, Any).GetValue(null);
        bool Falls(bool thrown) => (bool)((Delegate)hooks("KnockDown")).DynamicInvoke(95, 94, 2f, thrown);
        object State() => ((Delegate)hooks("Fallen")).DynamicInvoke(95);
        object Of(string field) => State().GetType().GetField(field, Any).GetValue(State());
        NoEngine.Answers["GetActionAnimationDuration"] = 2f; NoEngine.Answers["GetAnimationContinueToAction"] = -1; NoEngine.Answers["GetCurrentActionProgress"] = 0.4f;
        Shows(NoEngine.Falling);

        bool may = (bool)Call("Grounds", "May", 95), fell = Falls(true); float thrownFor = (float)Of("Seconds"); Go(0.3f);
        bool can = (bool)Call("Grounds", "CanRise", b), rises = (bool)Call("Grounds", "Rise", b, 5f), rising = (bool)Of("Rising"); float left = (float)Of("Seconds");
        Checks.Check(may && fell && Math.Abs(thrownFor - Tuning.FallenSeconds) < 0.01f && can && rises && rising && left > 0.5f && left < 2f, $"with Combat's own code: thrown for {thrownFor:0.0} s, he gets up early and can act {left:0.0} s later");
        Shows(0); Go(0.1f); bool stood = !(bool)Of("Down");
        Shows(NoEngine.Falling); bool pushed = Falls(false); float pushedFor = (float)Of("Seconds"); Go(Tuning.FallenPushSeconds + 0.1f); Shows(0); Go(0.1f);
        bool steady = !Falls(true) && !Falls(false);
        Checks.Check(stood && pushed && Math.Abs(pushedFor - Tuning.FallenPushSeconds) < 0.01f && steady, $"pushed for {pushedFor:0.0} s, and after these two falls neither a throw nor a push brings him down");

        // The mount of such a steady man.
        Shows(NoEngine.Falling); pairs.Add(pair); keep(); bool under = (bool)Of("Down"), stays = true;
        for (int i = 0; i < 80; i++) { Go(0.25f); keep(); stays &= (bool)Of("Down") && (bool)Of("Helpless") && !(bool)Of("MayAct") && !(bool)Of("Rising") && !(bool)Call("Grounds", "CanRise", b); }
        pairs.Remove(pair); Go(0.05f); bool loose = !(bool)Of("Helpless") && (bool)Of("MayAct") && (bool)Call("Grounds", "Rise", b, 30f); Shows(0); Go(0.1f);
        Checks.Check(under && stays && loose && !(bool)Of("Down"), "in the newer hold such a man goes down all the same and is helpless for all of 20 s; let go, he can get up early");
        foreach (string name in new[] { "GetCurrentActionProgress", "GetActionAnimationDuration", "GetAnimationContinueToAction" }) NoEngine.Answers.Remove(name);
    }

    static void Pushes()
    {
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        Agent player = Armed(15, sword), victim = Armed(16, sword);
        var logic = (InjuryLogic)Mission.Current.MissionBehaviors.First(b => b is InjuryLogic);
        void Push(float speed) => Call("Pushing", "Push", player, victim, new Vec2(0f, 1f), new Vec2(0f, speed), 5f);
        NoEngine.Answers["GetMovementVelocity"] = Vec2.Zero;
        Level("Push");
        Push(6f);
        Checks.Check(Soldiers.InjuriesOf(16) == Injuries.None && victim.Health == 100f, "running into someone without sprinting knocks nobody down");

        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 6f); Call("Exertion", "Reset"); Call("Exertion", "Tick", player, true, 6f, 0.1f); NoEngine.Answers["GetMovementVelocity"] = Vec2.Zero;
        Push(9f);
        Checks.Check(Soldiers.InjuriesOf(16) == Injuries.KnockedDown && victim.Health == 100f, "a sprinter's push knocks him down through our module, and costs no health");
        for (float t = 0f; t < Number("PushDownTime") + 0.5f; t += 0.1f) logic.OnMissionTick(0.1f);
        Checks.Check(Soldiers.InjuriesOf(16) == Injuries.None && Soldiers.FitnessOf(16) == 1f, $"after Combat's {Number("PushDownTime"):0.0} s he is up again");
        Call("Exertion", "Stop", player); Level("Watch");
        NoEngine.Answers.Clear();
    }

    static void RangedWithDamage()
    {
        if (_combat.GetType("OverhaulCombat.Aiming") == null) return;
        object book = Its("Aiming").GetField("Book", Any).GetValue(null);
        book.GetType().GetMethod("Player").Invoke(book, new object[] { 21, true });
        foreach (WeaponClass type in new[] { WeaponClass.Bow, WeaponClass.Crossbow, WeaponClass.Javelin, WeaponClass.ThrowingAxe, WeaponClass.ThrowingKnife })
        {
        MissionWeapon bow = Checks.Weapon(type, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce);
        Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon);
        Agent playerArcher = Armed(21, bow);
        Agent beforeMain = Mission.Current.MainAgent;
        Checks.Set(Mission.Current, "_mainAgent", playerArcher);
        var props = new AgentDrivenProperties { WeaponInaccuracy = 0.4f, WeaponMaxMovementAccuracyPenalty = 0.2f, WeaponMaxUnsteadyAccuracyPenalty = 0.3f, WeaponRotationalAccuracyPenaltyInRadians = 0.1f };
        MissionGameModels.Current.AgentStatCalculateModel.UpdateAgentStats(playerArcher, props);
        Checks.Set(Mission.Current, "_mainAgent", beforeMain);
        Checks.Check(Tuning.CombatAims && props.WeaponInaccuracy == 0f && props.WeaponMaxMovementAccuracyPenalty == 0f && props.WeaponMaxUnsteadyAccuracyPenalty == 0f && props.WeaponRotationalAccuracyPenaltyInRadians == 0f,
            $"Combat's IAim zeroes all hidden inaccuracy for the player in Damage from the start: {type}");
        }
        // His soldiers' figures, made by its own rule.
        MethodInfo soldier = book.GetType().GetMethod("Soldier"); object shooter = Activator.CreateInstance(Its("Shooter"));
        SoldierAims.Run("with the real Combat", man => soldier.Invoke(book, new[] { man, shooter }));
        book.GetType().GetMethod("Clear").Invoke(book, null);
        typeof(StatModel).GetMethod("ForgetAll", Any)?.Invoke(null, null);
    }
}
