using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

/// <summary>Riders, through the game's own damage code and our model. Whether the engine then throws them, only the game can show.</summary>
static class Riders
{
    static void Check(bool ok, string what) => Checks.Check(ok, what);

    public static void Run(MissionGameModels models)
    {
        var worn = new Equipment(); worn[EquipmentIndex.Body] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, body: 48);
        Agent rider = Checks.Person(61, worn), man = Checks.Person(62, new Equipment()), horse = Checks.Person(63, new Equipment());
        Checks.Set(rider, "_health", 100f); Checks.Set(rider, "_cachedMountAgent", horse);
        NoEngine.Agents[62] = man;
        MissionWeapon hammer = Checks.Weapon(WeaponClass.TwoHandedMace, 4f, 120, 0.4f, 0.96f, 3f, 0.5f, DamageTypes.Blunt), sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        AgentApplyDamageModel model = models.AgentApplyDamageModel;
        AttackCollisionData none = default;

        (bool shrugged, bool thrown, float share) Blow(MissionWeapon with, float joules, WeaponFlags flags = 0)
        {
            Checks.Hit(rider, with, BoneBodyPartType.Chest, StrikeType.Swing, with.CurrentUsageItem.SwingDamageType, joules * Tuning.SwingMagnitudePerJoule, 48, attacker: man);
            foreach (ArmourPiece piece in Soldiers.Of(rider).Armour[(int)BodyPart.Chest]) piece.Wear = 0;
            var blow = new Blow(62) { InflictedDamage = 5, StrikeType = StrikeType.Swing };
            blow.WeaponRecord.WeaponFlags = flags;
            bool shrugged = model.DecideAgentShrugOffBlow(rider, in none, in blow);
            return (shrugged, model.DecideAgentDismountedByBlow(man, rider, in none, with.CurrentUsageItem, in blow), Checks.Pending(rider).SeatShare);
        }

        var full = Blow(hammer, 1000f); var light = Blow(sword, 90f);
        Check(full.thrown && !full.shrugged && full.share >= 1f, $"a two-handed hammer throws a rider and isn't shrugged off ({full.share:0.00} of what it takes)");
        Check(!light.thrown && light.share > 0f && light.share < Tuning.SeatIgnores, $"a sword cut doesn't ({light.share:0.00})");
        var half = Blow(hammer, 250f);
        Check(!half.thrown && half.share >= 0.5f && !Blow(hammer, 250f).thrown, $"working a blow out twice shakes nobody ({half.share:0.00})");
        var landed = new Blow(62) { InflictedDamage = 5, StrikeType = StrikeType.Swing };
        Saddle.Landed(man, rider, in landed);
        Check(Blow(hammer, 250f).thrown, "once it has landed, the next one like it throws him");

        rider = Checks.Person(64, worn); Checks.Set(rider, "_health", 100f); Checks.Set(rider, "_cachedMountAgent", horse);
        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 0f); float still = Blow(hammer, 250f, WeaponFlags.CanHook).share;
        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 10f); float fast = Blow(hammer, 250f, WeaponFlags.CanHook).share;
        NoEngine.Answers.Remove("GetMovementVelocity");
        Check(still > fast + 0.3f && Math.Abs(fast - half.share) < 0.01f, $"a hook adds its pull on a halted horse only ({still:0.00} halted, {fast:0.00} at the gallop)");

        // What makes a standing man fall is no more than a push to a rider, except at the head.
        bool Falls(Agent who, BoneBodyPartType where, bool rides)
        {
            Checks.Set(who, "_cachedMountAgent", rides ? horse : null);
            Checks.Hit(who, hammer, where, StrikeType.Swing, DamageTypes.Blunt, 330f * Tuning.SwingMagnitudePerJoule, 48, attacker: man);
            var by = new Blow(62) { InflictedDamage = 5, StrikeType = StrikeType.Swing };
            return rides ? model.DecideAgentDismountedByBlow(man, who, in none, hammer.CurrentUsageItem, in by) : model.DecideAgentKnockedDownByBlow(man, who, in none, hammer.CurrentUsageItem, in by);
        }
        Agent battered = Checks.Person(67, worn); Checks.Set(battered, "_health", 100f);
        Soldiers.Of(battered).Body.Hit(new HitResult { Kind = DamageKind.Blunt, Part = BodyPart.Chest, Blow = 190f }, 5, false, 0f);
        bool standing = Falls(battered, BoneBodyPartType.Chest, false), chest = Falls(battered, BoneBodyPartType.Chest, true), head = Falls(battered, BoneBodyPartType.Head, true);
        Check(standing && !chest && head, "blows to the chest that would fell a standing man leave a rider in the saddle; one that stuns him at the head doesn't");
        Checks.Set(rider, "_cachedMountAgent", null);
        Check(!Blow(hammer, 1000f).thrown || Checks.Pending(rider).SeatShare == 0f, "a man on foot has no saddle to lose");
        Checks.Set(rider, "_cachedMountAgent", horse);
        Tuning.SeatRules = false; float off = Blow(hammer, 1000f).share; Tuning.SeatRules = true;
        Check(off == 0f, "switched off, the game's own rule stands");
        // A battle of our own, for what looks for one.
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo current = typeof(Mission).GetField("_current", any); object outside = current.GetValue(null);
        var mission = (Mission)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(mission);
        foreach (FieldInfo list in typeof(Mission).GetFields(any)) if (list.FieldType == typeof(System.Collections.Generic.List<MissionBehavior>)) list.SetValue(mission, new System.Collections.Generic.List<MissionBehavior> { new InjuryLogic() });
        current.SetValue(null, mission);
        // A throw without a blow takes the way of a push.
        Agent Fresh(int index) { Agent a = Checks.Person(index, worn); Checks.Set(a, "_health", 100f); Checks.Set(a, "_cachedMountAgent", horse); Checks.Set(horse, "_cachedRiderAgent", a); return a; }
        bool Told() => NoEngine.Asked.Exists(x => x.name == "HandleBlowAux" && (((Blow)x.args[1]).BlowFlag & BlowFlags.CanDismount) != 0);
        Marshal.WriteInt32((IntPtr)(long)(ulong)(UIntPtr)typeof(Agent).GetField("_flagsPointer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(horse), (int)AgentFlag.Mountable);
        rider = Fresh(65); NoEngine.Asked.Clear();
        var rear = new Blow(62) { InflictedDamage = 20, StrikeType = StrikeType.Thrust, BlowFlag = BlowFlags.MakesRear };
        Saddle.Landed(man, horse, in rear); bool once = Told();
        Saddle.Landed(man, horse, in rear); Saddle.Landed(man, horse, in rear);
        Check(horse.IsMount && !once && Told() && Soldiers.InjuriesOf(65) == Injuries.KnockedDown && rider.Health == 100f, "a horse that rears shakes its rider; once it is enough the engine is told to throw him, without a wound");
        NoEngine.Answers["GetMovementVelocity"] = Vec2.Zero;
        rider = Fresh(66); NoEngine.Asked.Clear(); int ticks = 0;
        RiderPull asked = Saddle.Drag(man, rider, 0f, 1f, out float none0, true), first = Saddle.Drag(man, rider, 0.05f, 1.6f, out float begins), last = first; float progress = begins, before = begins; bool grows = true;
        // The clock stands still here, so he doesn't settle meanwhile; the rule tests have that.
        while (ticks < 400 && last == RiderPull.HoldsOn) { last = Saddle.Drag(man, rider, 0.05f, 1.6f, out progress); grows &= progress > before; before = progress; ticks++; }
        Check(asked != RiderPull.Off && none0 == 0f && first == RiderPull.HoldsOn && begins > 0f && begins < 0.05f && grows && progress == 1f && last == RiderPull.Off && ticks > 25 && ticks < 200 && Told(), $"a strong man who drags at a halted rider brings him down after {ticks * 0.05f:0.0} s, and sees how near he is");
        RiderPull lies = Saddle.Drag(man, rider, 0.05f, 1f, out _);
        Agent helper = Checks.Person(68, new Equipment()); rider = Fresh(69);
        RiderPull alone = Saddle.Drag(man, rider, 0.05f, 0.6f, out float little), both = Saddle.Drag(helper, rider, 0.05f, 1.4f, out float more), then = Saddle.Drag(man, rider, 0.05f, 0.6f, out _);
        Check(alone == RiderPull.NeedsHelp && little > 0f && both == RiderPull.HoldsOn && then == RiderPull.HoldsOn && more > little, "a weak man alone is told that he needs help; with a second one both are enough");
        NoEngine.Answers["GetMovementVelocity"] = new Vec2(0f, 5f); RiderPull rides = Saddle.Drag(man, rider, 0.05f, 1.5f, out float stays); NoEngine.Answers["GetMovementVelocity"] = Vec2.Zero;
        Check(rides == RiderPull.TooFast && stays > 0f && lies == RiderPull.NotPossible && Saddle.Drag(man, rider, 0.05f, 0f, out _) == RiderPull.NotPossible && Saddle.Drag(man, rider, 0.05f, float.NaN, out _) == RiderPull.NotPossible, "a horse that moves on is another reason than a man who is no rider any more, or a hand without strength");
        Checks.Set(rider, "_cachedMountAgent", null); Check(Saddle.Drag(man, rider, 0.05f, 1f, out _) == RiderPull.NotPossible && Saddle.Drag(null, rider, 0.05f, 1f, out _) == RiderPull.NotPossible, "who sits on no horse can't be dragged off one");

        Thrown(mission, man, Fresh(70), Fresh(71));
        NoEngine.Answers.Remove("GetMovementVelocity");
        NoEngine.Agents.Remove(62); current.SetValue(null, outside);
    }

    /// <summary>Older libraries have no word for it.</summary>
    static bool Knows(string contract) => typeof(Overhaul.Contracts.Services).Assembly.GetType("Overhaul.Contracts." + contract) != null;

    /// <summary>One pull as Combat makes it: asking first, which changes nothing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static RiderPull Pulls(int by, int rider)
    {
        if (!Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IRiderDrag drag) || string.Join(",", Enum.GetNames<Overhaul.Contracts.RiderPull>()) != string.Join(",", Enum.GetNames<RiderPull>())) return RiderPull.NotPossible;
        Overhaul.Contracts.RiderPull may = drag.Ask(by, rider, 1.6f, out float before), came = drag.Pull(by, rider, 0.05f, 1.6f, out float after);
        return may == Overhaul.Contracts.RiderPull.HoldsOn && after > before && drag.Ask(by, 999, 1f, out float none) == Overhaul.Contracts.RiderPull.NotPossible && none == 0f ? (RiderPull)(int)came : RiderPull.NotPossible;
    }

    static bool Tells(int agent, bool mayAct) => !Knows("IFallen") || Hears(agent, mayAct);

    /// <summary>What Combat hears about him.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Hears(int agent, bool mayAct)
    {
        if (!Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IFallen fallen)) return false;
        Overhaul.Contracts.Fallen now = fallen.Of(agent);
        return now.Reason == Overhaul.Contracts.FallReason.Thrown && now.SecondsLeft > 0f && now.MayAct == mayAct && !now.Rising;
    }

    /// <summary>A thrown rider's fall has parts: he lies in the second, and getting up is the next.</summary>
    static void Thrown(Mission mission, Agent man, Agent light, Agent heavy)
    {
        var logic = mission.GetMissionBehavior<InjuryLogic>(); Func<int, bool> choices = Hooks.FallenChoices; Hooks.FallenChoices = _ => true;
        void Shows(Agent who, int what) => Marshal.WriteInt32((IntPtr)(long)(ulong)(UIntPtr)typeof(Agent).GetField("_channel0CurrentActionPointer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(who), what);
        void Go(float seconds) { for (int i = 0; i < (int)Math.Round(seconds * 20f); i++) logic.OnMissionTick(0.05f); }
        int Times(string what) => NoEngine.Asked.FindAll(x => x.name == what).Count;
        NoEngine.Answers["GetActionAnimationDuration"] = 1f; NoEngine.Answers["GetAnimationContinueToAction"] = -1;
        try
        {
            bool Throws(Agent who) { bool fell = (bool)typeof(InjuryLogic).GetMethod("TryThrow", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { who, man, "a test" }); Checks.Set(who, "_cachedMountAgent", null); return fell; }
            bool Drags(Agent who) { RiderPull came = RiderPull.HoldsOn; for (int i = 0; i < 400 && came == RiderPull.HoldsOn; i++) came = Knows("IRiderDrag") ? Pulls(man.Index, who.Index) : Saddle.Drag(man, who, 0.05f, 1.6f, out _); Checks.Set(who, "_cachedMountAgent", null); return came == RiderPull.Off; }
            NoEngine.Asked.Clear(); NoEngine.Agents[62] = man; NoEngine.Agents[70] = light; bool fell = Drags(light); FallenNow atOnce = InjuryLogic.FallenOf(70); fell &= atOnce.Reason == FallReason.Thrown && atOnce.SecondsLeft > 1f && !atOnce.MayAct && !atOnce.Rising && Tells(70, false); NoEngine.Answers["GetCurrentActionProgress"] = 0.3f; Shows(light, NoEngine.RiderLies); Go(0.3f); bool soon = InjuryLogic.TryRise(70);
            NoEngine.Answers["GetCurrentActionProgress"] = 0.8f; Go(0.1f); FallenNow lies = InjuryLogic.FallenOf(70); fell &= RealBattleAI.Sees(70) && lies.SecondsLeft > 0f && lies.SecondsLeft < atOnce.SecondsLeft && Tells(70, true); int slowed = Times("SetCurrentActionSpeed"); bool rises = InjuryLogic.TryRise(70); FallenNow up = InjuryLogic.FallenOf(70);
            Shows(light, NoEngine.RiderRises); NoEngine.Answers["GetCurrentActionProgress"] = 0.5f; Go(0.05f); FallenNow still = InjuryLogic.FallenOf(70); Shows(light, 0); Go(0.05f);
            Check(fell && !soon && lies.Reason == FallReason.Thrown && lies.MayAct && slowed == 1 && rises && up.Rising && Times("SetCurrentActionProgress") == 0 && Times("SetCurrentActionSpeed") == 2 && still.Rising && InjuryLogic.FallenOf(70).Reason == FallReason.None,
                "a rider who was dragged off is \"thrown\" at once, with his seconds; the pulling and this go through the contracts. He lies at the end of his fall's second part, may get up early from there, and needs no jump");
            NoEngine.Asked.Clear(); Throws(heavy); Shows(heavy, NoEngine.RiderHeavy); Go(1f); bool held = Times("SetCurrentActionSpeed") == 0 && !InjuryLogic.TryRise(71) && InjuryLogic.FallenOf(71).Reason == FallReason.Thrown; Shows(heavy, 0); Go(2f);
            Check(held && InjuryLogic.FallenOf(71).Reason == FallReason.None, "after a heavy fall nothing holds him, he can't choose, and he is up as before");
        }
        finally { NoEngine.Agents.Remove(70); Hooks.FallenChoices = choices; foreach (string name in new[] { "GetCurrentActionProgress", "GetActionAnimationDuration", "GetAnimationContinueToAction" }) NoEngine.Answers.Remove(name); }
    }
}
