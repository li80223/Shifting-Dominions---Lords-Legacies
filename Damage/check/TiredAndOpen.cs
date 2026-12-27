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
using TaleWorlds.MountAndBlade;

/// <summary>Tired blows and openings through the game's own steps for a hit, with stand-ins for Combat.</summary>
static class TiredAndOpen
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>Attacker 71 lets go of blows with this share of their force. Asked: about whom.</summary>
    class Breath : IBlowStrength
    {
        public float Share = 0.56f;
        public readonly List<int> Asked = new List<int>();
        public bool TryGet(int agent, out float force) { Asked.Add(agent); force = Share; return agent == 71; }
    }

    static MissionWeapon Mace => Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt);
    static MissionWeapon Sword
    {
        get
        {
            MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
            Checks.Set(sword.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
            return sword;
        }
    }
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.005f * Math.Max(1f, Math.Abs(b));

    /// <summary>The blow of one hit in joules: nothing in it is left to chance.</summary>
    static float Blow(Agent victim, Agent by, MissionWeapon with, StrikeType strike, DamageTypes type, float magnitude = 24f, bool missile = false)
    {
        Checks.Hit(victim, with, BoneBodyPartType.Head, strike, type, magnitude, 47, attacker: by, missile: missile);
        foreach (ArmourPiece piece in Soldiers.Of(victim).Armour[(int)BodyPart.Head]) piece.Wear = 0f;
        return Checks.Pending(victim).Blow;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Tired()
    {
        var helmet = new Equipment(); helmet[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 47);
        Agent victim = Checks.Person(70, helmet), by = Checks.Person(71, new Equipment()), other = Checks.Person(72, new Equipment());
        MissionWeapon mace = Mace, sword = Sword, knife = Checks.Weapon(WeaponClass.ThrowingKnife, 0.3f, 30, 0.01f, 0.1f, 2f, 2f, DamageTypes.Pierce);
        float Swing(Agent man, float left = 1f) => Blow(victim, man, mace, StrikeType.Swing, DamageTypes.Blunt, 24f * left);
        float Stab(Agent man) => Blow(victim, man, sword, StrikeType.Thrust, DamageTypes.Pierce);
        float Throw(Agent man) => Blow(victim, man, knife, StrikeType.Thrust, DamageTypes.Pierce, missile: true);
        float Couched(Agent man) { Checks.Couched = true; float blow = Stab(man); Checks.Couched = false; return blow; }
        float swing = Swing(by), stab = Stab(by), thrown = Throw(by), lance = Couched(by);

        var breath = new Breath(); Services.Register<IBlowStrength>(breath);
        Checks.Check(Near(Swing(by), 0.56f * swing) && Near(Stab(by), 0.56f * stab), $"a tired man's swing and stab have Combat's share of their force ({swing:0.0} to {Swing(by):0.0} J, {stab:0.0} to {Stab(by):0.0} J)");
        Checks.Check(Near(Swing(by, 0.5f), 0.28f * swing) && Near(Swing(by, 1.15f), 1.15f * 0.56f * swing), "once, also behind a broken guard and after a full wind-up");
        breath.Asked.Clear();
        Checks.Check(Throw(by) == thrown && Couched(by) == lance && breath.Asked.Count == 0, "a thrown knife and a couched lance keep theirs, and Combat isn't asked");
        Checks.Check(Swing(other) == swing, "a man Combat doesn't know strikes with all of it");
        int Kick() => Checks.Hit(victim, mace, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Blunt, 6f, 0, kick: true, attacker: by).damage;
        breath.Asked.Clear(); int kick = Kick(); bool quiet = breath.Asked.Count == 0; Services.Unregister<IBlowStrength>();
        Checks.Check(quiet && kick > 0 && kick == Kick(), "a kick stays the game's");
        Services.Register<IBlowStrength>(breath); Tuning.TiredBlows = false; float off = Swing(by); Tuning.TiredBlows = true;
        Checks.Check(off == swing, "switched off, nothing changes");
        breath.Share = float.NaN; float odd = Swing(by); Services.Unregister<IBlowStrength>();
        Checks.Check(odd == swing && Swing(by) == swing, "nor with a senseless answer, nor without Combat");
        WithCombat.Forget(victim);
    }

    /// <summary>A blow in a hold that Damage deals itself. A mace leaves nothing to chance.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void InAHold(IHoldSwings swings)
    {
        RealCombat.Armed(71, Mace); Agent held = RealCombat.Armed(80, Sword);
        float Takes() { Checks.Set(held, "_health", 100f); bool hit = swings.TrySwing(80, 71, HoldTarget.Face); float took = 100f - held.Health; WithCombat.Forget(held); return hit ? took : -1f; }
        float whole = Takes(), usual = Tuning.HoldSwingForce; Tuning.HoldSwingForce = usual * 0.56f; float less = Takes(); Tuning.HoldSwingForce = usual;
        Services.Register<IBlowStrength>(new Breath()); float tired = Takes(); Services.Unregister<IBlowStrength>();
        Checks.Check(tired == less && less < whole && less > 0f, $"a tired man's blow in a hold has Combat's share of its force, once ({whole:0} to {tired:0} health)");
    }

    /// <summary>Combat says how many seconds he can't answer, and how his guard met the blow.</summary>
    class Ready : IReadiness, IHitDefence
    {
        public float Seconds;
        public bool Broken;
        public event Action<int, float> Opened { add { } remove { } }
        public bool TryGet(int agent, out Readiness state) { state = new Readiness(Seconds, 0.3f, 1f); return agent == 73; }
        public bool TryGetDefence(int attacker, int victim, out HitDefence met) { met = HitDefence.Overpowered; return Broken; }
        public bool TryGetStrain(int attacker, int victim, out float strain) { strain = 2f; return Broken; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Openings()
    {
        var mail = new Equipment(); mail[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Chainmail, head: 40);
        Agent victim = Checks.Person(73, mail), by = Checks.Person(74, new Equipment());
        MissionWeapon sword = Sword, mace = Mace, knife = Checks.Weapon(WeaponClass.ThrowingAxe, 0.5f, 40, 0.01f, 0.1f, 3f, 2f, DamageTypes.Cut);
        float Seek(MissionWeapon with, StrikeType strike, DamageTypes type, bool missile = false)
        {
            Blow(victim, by, with, strike, type, missile: missile);
            return ((Strike)typeof(StrikeModel).Assembly.GetType("OverhaulDamage.HitInput", true).GetField("_strike", Any).GetValue(null)).GapSeek;
        }
        Func<int, float?> before = Hooks.Open; var asked = new List<int>(); float? says = null;
        Hooks.Open = agent => { asked.Add(agent); return says; };
        Checks.Check(Seek(sword, StrikeType.Swing, DamageTypes.Cut) == 0f && asked.SequenceEqual(new[] { 73 }), "the victim is asked about, and an unknown one is met as before");
        says = 0f; float ready = Seek(sword, StrikeType.Swing, DamageTypes.Cut); says = 1f; float open = Seek(sword, StrikeType.Thrust, DamageTypes.Pierce); says = 0.5f; float half = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        Checks.Check(ready == Tuning.ReadyGapSeek && open == Tuning.OpenGapSeek && Math.Abs(half - (ready + open) / 2f) < 0.001f, $"his readiness decides how a cut or stab seeks a gap ({ready:0.0}, {half:0.0}, {open:0.0})");
        says = 0f;
        // Everybody looks along y here.
        Checks.FromY = -1.5f; float behind = Seek(sword, StrikeType.Swing, DamageTypes.Cut); Checks.FromY = 1.5f; float front = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        (Checks.FromX, Checks.FromY) = (1.5f, 0f); float side = Seek(sword, StrikeType.Swing, DamageTypes.Cut); Checks.FromX = 0f;
        Checks.Check(behind == Tuning.OpenGapSeek && front == Tuning.ReadyGapSeek && side == Tuning.ReadyGapSeek, "a ready man is open from behind, not from the front or the side");
        Soldiers.Of(victim).Body.Push(3f); float down = Seek(sword, StrikeType.Swing, DamageTypes.Cut); says = null; float unknown = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        Checks.Check(down == Tuning.OpenGapSeek && unknown == 0f, "and when he is down; but not when Combat knows nothing");
        WithCombat.Forget(victim); says = 1f; asked.Clear();
        bool shot = Seek(knife, StrikeType.Swing, DamageTypes.Cut, missile: true) == 0f; Checks.Couched = true; bool lance = Seek(sword, StrikeType.Thrust, DamageTypes.Pierce) == 0f; Checks.Couched = false;
        Checks.Check(shot && lance && asked.Count == 0, "missiles and couched lances don't ask");
        float Crush(float? now) { says = now; return Blow(victim, by, mace, StrikeType.Swing, DamageTypes.Blunt); }
        Checks.Check(Crush(0f) == Crush(1f) && Crush(null) == Crush(1f), "a mace strikes the same on all of them");
        says = 1f; Tuning.OpeningsDecide = false; bool off = Seek(sword, StrikeType.Swing, DamageTypes.Cut) == 0f; Tuning.OpeningsDecide = true;
        Checks.Check(off, "switched off, nothing changes");
        Hooks.Open = before;

        // Through the contract itself, and the blow that beats his guard.
        bool had = Services.TryGet(out IHitDefence guards);
        var ready_ = new Ready(); Services.Register<IReadiness>(ready_); Services.Register<IHitDefence>(ready_);
        float still = Seek(sword, StrikeType.Swing, DamageTypes.Cut); ready_.Seconds = 0.25f; float partly = Seek(sword, StrikeType.Swing, DamageTypes.Cut); ready_.Seconds = 2f; float wholly = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        Checks.Check(still == Tuning.ReadyGapSeek && Math.Abs(partly - (Tuning.ReadyGapSeek + Tuning.OpenGapSeek) / 2f) < 0.001f && wholly == Tuning.OpenGapSeek, "Combat's seconds reach the hit: none, a quarter and two");
        FieldInfo last = typeof(StrikeModel).Assembly.GetType("OverhaulDamage.Openings", true).GetField("_last", Any); var men = new float[80]; last.SetValue(null, men);
        ready_.Seconds = 1f; float opening = Seek(sword, StrikeType.Swing, DamageTypes.Cut); men[73] = 1f; float after = Seek(sword, StrikeType.Swing, DamageTypes.Cut); men[73] = float.NaN; float unseen = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        last.SetValue(null, null); ready_.Seconds = 2f;
        Checks.Check(opening == Tuning.ReadyGapSeek && after == Tuning.OpenGapSeek && unseen == Tuning.ReadyGapSeek, "a blow that opens him by getting past a badly timed block doesn't find him open itself; the next one does");
        ready_.Broken = true; float beating = Seek(sword, StrikeType.Swing, DamageTypes.Cut); ready_.Broken = false; float next = Seek(sword, StrikeType.Swing, DamageTypes.Cut);
        Checks.Check(beating == 0f && next == Tuning.OpenGapSeek, "the blow that beats his guard gets nothing for the opening it makes; the next one does");
        Services.Unregister<IReadiness>(); if (had) Services.Register(guards); else Services.Unregister<IHitDefence>();
        Checks.Check(Seek(sword, StrikeType.Swing, DamageTypes.Cut) == 0f, "and without Combat all is as it was");
        WithCombat.Forget(victim);
    }

    /// <summary>What a blow did can be asked about at its own moment only.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LastBlows()
    {
        var plate = new Equipment(); plate[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 60);
        Agent hard = Checks.Person(76, plate), bare = Checks.Person(77, new Equipment()), by = Checks.Person(78, new Equipment()), other = Checks.Person(79, new Equipment());
        MissionWeapon sword = Sword, mace = Mace, knife = Checks.Weapon(WeaponClass.ThrowingAxe, 0.5f, 40, 0.01f, 0.1f, 3f, 2f, DamageTypes.Cut);
        Checks.Check(Services.TryGet(out ILandedBlows blows), "what a blow did is published");
        (bool known, bool stopped, float damage) Ask(Agent attacker, Agent victim) { bool known = blows.TryGetLast(attacker.Index, victim.Index, out bool stopped, out float damage); return (known, stopped, damage); }
        Checks.Check(!Ask(by, hard).known, "before any blow there is no answer");
        bool stoppedOnce = false; float bruise = 0f;
        for (int i = 0; i < 200 && !stoppedOnce; i++) { Blow(hard, by, sword, StrikeType.Swing, DamageTypes.Cut, 6f); var now = Ask(by, hard); HitResult hit = Checks.Pending(hard); if (now.stopped && now.damage == hit.Damage && hit.Wound == 0f) { stoppedOnce = true; bruise = now.damage; } }
        Checks.Check(stoppedOnce && !Ask(other, hard).known, $"a cut that a helmet stops says so ({bruise:0.0} health), and only for the man who struck it");
        Blow(bare, by, sword, StrikeType.Swing, DamageTypes.Cut); var wound = Ask(by, bare); Blow(hard, by, mace, StrikeType.Swing, DamageTypes.Blunt); var blunt = Ask(by, hard);
        Checks.Check(wound.known && !wound.stopped && wound.damage > 1f && blunt.known && !blunt.stopped, "one that wounds doesn't, nor does a mace");
        Blow(bare, other, sword, StrikeType.Swing, DamageTypes.Cut);
        Checks.Check(Ask(other, bare).known && !Ask(by, bare).known, "the next man's blow takes its place");
        Checks.Hit(bare, sword, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, 3f, 0, kick: true, attacker: other); bool kick = Ask(other, bare).known;
        Blow(bare, by, knife, StrikeType.Swing, DamageTypes.Cut, missile: true); bool thrown = Ask(by, bare).known;
        Checks.Check(!kick && !thrown, "a kick or a thrown axe leaves none, not even the one before");
        Blow(bare, by, sword, StrikeType.Swing, DamageTypes.Cut); bool now_ = Ask(by, bare).known, elsewhere = System.Threading.Tasks.Task.Run(() => Ask(by, bare).known).Result;
        // The game's hits after ours read the same clock; a tick later it has moved on.
        object last = typeof(Soldier).GetField("LastBlow", Any).GetValue(Soldiers.Of(bare)); Checks.Set(last, "Time", -1f);
        Checks.Check(now_ && elsewhere && !Ask(by, bare).known, "it can be asked on another thread, and once its moment is over there is no answer");
        WithCombat.Forget(hard); WithCombat.Forget(bare);
    }

    class Tough : IArmourToughness
    {
        public int Asked;
        public bool TryGet(int agent, int slot, string itemId, ArmourSpot spot, out Overhaul.Contracts.ArmourToughness toughness)
        {
            Asked++;
            var limit = new Overhaul.Contracts.ArmourLimit(10f, 1000f);
            toughness = new Overhaul.Contracts.ArmourToughness(limit, limit, limit, Overhaul.Contracts.ArmourFailure.RingsTorn, 0.25f, 0.8f);
            return agent == 76 && spot == ArmourSpot.Head;
        }
    }

    /// <summary>Gear says what a piece can take, and hears once what it lost.</summary>
    public static void Toughness()
    {
        var gear = new Tough(); Services.Register<IArmourToughness>(gear);
        Equipment Mail() { var worn = new Equipment(); worn[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Chainmail, head: 40); return worn; }
        Agent known = Checks.Person(76, Mail()), other = Checks.Person(77, Mail());
        ArmourPiece Head(Agent man) => Soldiers.Of(man).Armour[(int)BodyPart.Head].Single();
        Checks.Check(Head(known).Toughness.Edge.TakesJ == 1000f && Head(known).Toughness.Keeps == 0.25f && Math.Abs(Head(known).Wear - 0.2f) < 0.001f && (int)Head(known).Toughness.Fails == 1, "Gear's toughness and starting condition reach the piece");
        Checks.Check(Head(other).Toughness.Edge.TakesJ == Tuning.EdgeTakes[(int)ArmourMaterial.Mail] * 40 && Head(other).Wear == 0f, "a piece it doesn't know goes by its material, as new");
        int asked = gear.Asked; Head(known); Head(other); Checks.Check(gear.Asked == asked, "it is asked once per man");
        bool there = Services.TryGet(out IArmourWorn told); int times = 0; System.Collections.Generic.IReadOnlyList<ArmourCondition> heard = null; int who = -1;
        void Hear(int agent, System.Collections.Generic.IReadOnlyList<ArmourCondition> spots) { times++; who = agent; heard = spots; }
        if (there) told.Worn += Hear;
        Head(known).Wear = 0.5f;
        var logic = new InjuryLogic(); logic.OnRemoveBehavior();
        Checks.Check(there && times == 1 && who == 76 && heard.Count == 1 && heard[0].Spot == ArmourSpot.Head && heard[0].Slot == (int)EquipmentIndex.Head && Math.Abs(heard[0].Condition - 0.5f) < 0.001f, "when the battle ends it hears of the one spot that lost something, and nothing of men who lost none");
        logic.OnRemoveBehavior(); Checks.Check(times == 1, "and only once");
        if (there) told.Worn -= Hear;
        Services.Unregister<IArmourToughness>(); WithCombat.Forget(known); WithCombat.Forget(other);
    }

    /// <summary>Worn armour belongs to one battle: the next one finds everybody dressed as new.</summary>
    public static void Afresh()
    {
        var mail = new Equipment(); mail[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Chainmail, head: 40);
        Agent man = Checks.Person(75, mail);
        ArmourPiece Worn() => Soldiers.Of(man).Armour[(int)BodyPart.Head].Single();
        Worn().Wear = 0.5f; bool stays = Worn().Wear == 0.5f;
        var logic = new InjuryLogic(); logic.OnRemoveBehavior(); bool ended = Worn().Wear == 0f;
        Worn().Wear = 0.5f; logic.OnCreated(); bool began = Worn().Wear == 0f;
        Worn().Wear = 0.5f; logic.OnAgentBuild(man, null); bool joined = Worn().Wear == 0f;
        Checks.Check(stays && ended && began && joined, "wear stays through a battle and is gone after it, at the start of the next, and for a newcomer with the same number");
        WithCombat.Forget(man);
    }
}
