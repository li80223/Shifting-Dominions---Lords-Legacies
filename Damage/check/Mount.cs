using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

/// <summary>A man held down on the ground, and that a blow in a hold counts once, through the game's own steps for a hit.</summary>
static class Mount
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>What the game ends up taking from him for a hit, with its last word on damage.</summary>
    internal static float Final(Agent victim, Agent by, MissionWeapon with, float magnitude, BoneBodyPartType part = BoneBodyPartType.Head)
    {
        int damage = Checks.Hit(victim, with, part, StrikeType.Swing, with.CurrentUsageItem.SwingDamageType, magnitude, 0, attacker: by).damage;
        AttackCollisionData hit = Checks.Landing(with, part, StrikeType.Swing, with.CurrentUsageItem.SwingDamageType, false, 0.75f, true, 1.3f);
        var attack = (AttackInformation)Checks.Attack(victim, with, part, with.CurrentUsageItem.SwingDamageType, 0, by);
        return MissionGameModels.Current.AgentApplyDamageModel.ApplyGeneralDamageModifiers(in attack, in hit, damage);
    }

    /// <summary>In place of the engine: takes the health, and he is gone when none is left.</summary>
    internal static void Deal(Agent victim, Blow blow, AttackCollisionData data)
    {
        Checks.Set(victim, "_health", victim.Health - blow.InflictedDamage);
        State(victim, victim.Health <= 0f ? AgentState.Unconscious : AgentState.Active);
    }

    internal static void State(Agent man, AgentState state) => System.Runtime.InteropServices.Marshal.WriteInt32((IntPtr)(long)(ulong)(UIntPtr)typeof(Agent).GetField("_statePointer", Any).GetValue(man), (int)state);

    /// <summary>The game reports a hit it has applied.</summary>
    static void Landed(Agent victim, Agent by, MissionWeapon with, int damage)
    {
        AttackCollisionData hit = Checks.Landing(with, BoneBodyPartType.Head, StrikeType.Swing, with.CurrentUsageItem.SwingDamageType, false, 0.75f, true, 1.3f);
        var logic = (InjuryLogic)Mission.Current.MissionBehaviors.First(b => b is InjuryLogic);
        logic.OnRegisterBlow(by, victim, default, new Blow(by.Index) { InflictedDamage = damage }, ref hit, in with);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run(IHoldHits stabs, IHoldSwings swings)
    {
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt), sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        Checks.Set(sword.CurrentUsageItem, "ThrustSpeed", 98); Checks.Set(sword.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        Agent top = RealCombat.Armed(91, mace), below = RealCombat.Armed(92, sword), fist = RealCombat.Armed(93, default);
        // This mace is quick: as set, its short swing already knocks a bareheaded man down.
        float usual = Tuning.HoldSwingForce; Tuning.HoldSwingForce = 0.2f;
        var deal = InjuryLogic.Deliver; InjuryLogic.Deliver = Deal;
        Func<int, bool> before = Hooks.InHold; bool holds = true; Hooks.InHold = agent => holds;
        void Afresh() { WithCombat.Forget(below); Checks.Set(below, "_health", 100f); State(below, AgentState.Active); }
        bool Finished(Agent by, MissionWeapon with, float magnitude) => Final(below, by, with, magnitude) >= 100f;

        InjuryLogic.TryKnockDown(92, 91, 9f);
        float light = Final(below, top, mace, 6f); bool strong = Finished(top, mace, 40f);
        Checks.Check(light > 0f && light < 50f && strong, $"a light blow from the mount costs him {light:0} health, a strong one knocks him out");
        AttackCollisionData none = Checks.Landing(mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, false, 0.75f, true, 1.3f); var small = new Blow(91) { InflictedDamage = 3 };
        bool lies = MissionGameModels.Current.AgentApplyDamageModel.DecideAgentShrugOffBlow(below, in none, in small);
        holds = false; bool other = Finished(top, mace, 6f); holds = true;
        Checks.Check(lies && other, "he goes on lying there after a light one; once nobody holds him it knocks him out like any man on the ground");

        // The same with the blows we deal.
        Afresh(); InjuryLogic.TryKnockDown(92, 91, 9f);
        bool hit = swings.TrySwing(92, 93, HoldTarget.Face); float punch = 100f - below.Health;
        Checks.Check(hit && punch > 0f && punch < 15f && Soldiers.InjuriesOf(92) == Injuries.KnockedDown, $"a punch costs him {punch:0} health and doesn't knock him out");
        Checks.Check(!stabs.TryStab(92, 93, HoldTarget.Face), "nobody stabs with an empty hand");
        Tuning.HoldSwingForce = 1f; swings.TrySwing(92, 91, HoldTarget.Face); Tuning.HoldSwingForce = 0.2f;
        Checks.Check(below.Health <= 0f, "a strong blow of ours knocks him out");

        // Each blow once.
        Afresh(); ClearOnce(); swings.TrySwing(92, 91, HoldTarget.Face); float ours = below.Health;
        float late = Final(below, top, mace, 40f); Landed(below, top, mace, 0); bool falls = MissionGameModels.Current.AgentApplyDamageModel.DecideAgentKnockedDownByBlow(top, below, in none, mace.CurrentUsageItem, in small);
        bool told = Soldiers.TryGetLastBlow(91, 92, out bool stopped, out float did);
        Checks.Check(ours < 100f && late == 0f && !falls && told && !stopped && did == 0f, "the engine's hit that comes after ours does nothing, and Combat isn't told that armour stopped it");
        ClearOnce(); swings.TrySwing(92, 91, HoldTarget.Face);
        Checks.Check(Final(below, fist, mace, 6f) > 0f, "but somebody else's does");
        float now = below.Health; bool next = swings.TrySwing(92, 91, HoldTarget.Face); Checks.Check(next && below.Health < now, "our next blow counts again");
        Afresh(); ClearOnce(); Landed(below, top, mace, 0); bool stands = swings.TrySwing(92, 91, HoldTarget.Face) && below.Health == 100f; swings.TrySwing(92, 91, HoldTarget.Face);
        Checks.Check(stands && below.Health < 100f, "an engine hit that armour stopped stands for the blow Combat then asks for, and only for that one");
        Afresh(); ClearOnce(); Landed(below, top, mace, 5); swings.TrySwing(92, 91, HoldTarget.Face);
        Checks.Check(below.Health < 100f, "one that did harm doesn't: Combat has seen it, so it asks for another blow");
        InjuryLogic.Deliver = deal; Hooks.InHold = before; Tuning.HoldSwingForce = usual; ClearOnce(); WithCombat.Forget(below); WithCombat.Forget(top); WithCombat.Forget(fist);
    }

    static void ClearOnce() => ((HoldOnce)typeof(InjuryLogic).GetField("Once", Any).GetValue(null)).Clear();
}
