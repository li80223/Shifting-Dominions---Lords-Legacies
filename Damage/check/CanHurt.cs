using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

/// <summary>The question before a blow, asked about the game's own soldiers and items: how many clean hits this man would need.</summary>
static class CanHurt
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static void Stand(Agent man, float x, float y = 0f)
    {
        var at = (IntPtr)(long)(ulong)(UIntPtr)typeof(Agent).GetField("_positionPointer", Any).GetValue(man);
        Marshal.StructureToPtr(new Vec3(x, y), at, false);
    }

    static Equipment Scale()
    {
        var worn = new Equipment();
        worn[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, head: 47); worn[EquipmentIndex.Cape] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, body: 6, arms: 11);
        worn[EquipmentIndex.Body] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, body: 48, arms: 14, legs: 24); worn[EquipmentIndex.Gloves] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, arms: 22);
        worn[EquipmentIndex.Leg] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Plate, legs: 22);
        return worn;
    }

    static MissionWeapon Sword()
    {
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.8f, 2.8f, DamageTypes.Cut);
        Checks.Set(sword.CurrentUsageItem, "ThrustSpeed", 90); Checks.Set(sword.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        return sword;
    }

    /// <summary>Runs in a battle of its own, whatever the checks before it have left.</summary>
    static void InBattle(Action what)
    {
        FieldInfo current = typeof(Mission).GetField("_current", Any); object outside = current.GetValue(null);
        var battle = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(battle); current.SetValue(null, battle);
        try { what(); } finally { current.SetValue(null, outside); }
    }

    public static void Run() => InBattle(() =>
    {
        MissionWeapon sword = Sword(), hammer = Checks.Weapon(WeaponClass.TwoHandedMace, 2.2f, 100, 0.35f, 0.58f, 3f, 0.5f, DamageTypes.Blunt), bow = Checks.Weapon(WeaponClass.Bow, 1f, 90, 0.1f, 0.4f, 0f, 0f, DamageTypes.Invalid);
        Checks.Set(hammer.CurrentUsageItem, "SwingSpeed", 65); Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon);
        Agent swordsman = RealCombat.Armed(111, sword), smith = RealCombat.Armed(112, hammer), archer = RealCombat.Armed(113, bow), fists = RealCombat.Armed(114, default), heavy = RealCombat.Armed(115, sword, Scale()), bare = RealCombat.Armed(116, sword);
        foreach (Agent a in new[] { swordsman, smith, archer, fists }) Stand(a, 1.8f);
        float Hits(Agent by, Agent on) => HitsNeeded.TryGet(by, on, out float n) == HitsAnswer.Known ? n : float.NaN;
        Func<int, float?> was = Hooks.Open; float? open = 0f; Hooks.Open = _ => open;

        float ready = Hits(swordsman, heavy), naked = Hits(swordsman, bare), blunt = Hits(smith, heavy); open = 1f; float caught = Hits(swordsman, heavy); open = null; float unknown = Hits(swordsman, heavy); open = 0f;
        Checks.Check(naked < 3f && ready > 8f && blunt < 5f && caught < 0.5f * ready && unknown < ready && unknown > caught,
            $"clean hits a sword needs: {naked:0.0} on a bare man, {ready:0.0} on the heaviest scale while he is ready, {caught:0.0} once he is open, {unknown:0.0} when nobody knows; a hammer {blunt:0.0}");
        Checks.Check(HitsNeeded.TryGet(fists, heavy, out float none) == HitsAnswer.NoWeapon && none == 0f && HitsNeeded.TryGet(archer, heavy, out _) == HitsAnswer.NoWeapon, "an empty hand and a bow are \"no weapon\"");
        Agent horse = Checks.Person(117, new Equipment()), gone = RealCombat.Armed(118, sword); Mount.State(gone, AgentState.Killed); Agent rider = RealCombat.Armed(119, sword); Checks.Set(rider, "_cachedMountAgent", horse);
        Checks.Check(new[] { (null, heavy), (swordsman, null), (heavy, heavy), (gone, heavy), (swordsman, gone), (rider, heavy) }.All(p => HitsNeeded.TryGet(p.Item1, p.Item2, out float n) == HitsAnswer.CannotSay && n == 0f),
            "nobody, himself, the dead and a man who strikes from the saddle are \"can't say\"");
        Stand(swordsman, 1.15f); Stand(smith, 1.15f); float close = Hits(swordsman, heavy), closeHammer = Hits(smith, heavy); Stand(swordsman, 1.8f); Stand(smith, 1.8f);
        Checks.Check(close > 1.3f * ready && closeHammer > 2f * blunt, $"chest to chest they need more: {close:0.0} and {closeHammer:0.0}");

        Soldier man = Soldiers.Of(heavy); ArmourPiece[] pieces = man.Armour.SelectMany(p => p).ToArray();
        foreach (ArmourPiece p in pieces) p.Wear = 0.7f; float broken = Hits(swordsman, heavy); bool kept = pieces.All(p => p.Wear == 0.7f); foreach (ArmourPiece p in pieces) p.Wear = 0f;
        Checks.Set(heavy, "_health", 30f); float weak = Hits(swordsman, heavy); Checks.Set(heavy, "_health", 100f);
        man.Body.Hit(new HitResult { Part = BodyPart.Head, Kind = DamageKind.Blunt, Blow = 70f }, 1f, true, 5f); float down = Hits(swordsman, bare), lying = Hits(smith, heavy);
        Checks.Check(kept && broken < 0.6f * ready && weak < 0.7f * ready && Hits(swordsman, heavy) == Hits(swordsman, heavy) && lying < blunt,
            $"broken armour ({broken:0.0}), little health ({weak:0.0}) and lying on the ground (hammer {lying:0.0}) count, and asking changes nothing");
        WithCombat.Forget(heavy); Hooks.Open = was;
        foreach (int i in Enumerable.Range(111, 9)) { if (NoEngine.Agents.Remove(i, out Agent a)) WithCombat.Forget(a); }
    });

    /// <summary>As Combat and Battle AI hear it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Told(float same)
    {
        bool there = Overhaul.Contracts.Services.TryGet(out Overhaul.Contracts.IHitsNeeded ask); float hits = 0f, none = 1f;
        Checks.Check(there && ask.TryGet(121, 122, out hits) == Overhaul.Contracts.HitsAnswer.Known && hits == same && ask.TryGet(121, 999, out none) == Overhaul.Contracts.HitsAnswer.CannotSay && none == 0f
            && Enum.GetNames<HitsAnswer>().SequenceEqual(Enum.GetNames<Overhaul.Contracts.HitsAnswer>()), $"through the contract the answer is the same ({hits:0.0})");
    }

    /// <summary>With every module connected that this run has. The engine itself is a stand-in, so its own few questions aren't in here.</summary>
    public static void Cost() => InBattle(() =>
    {
        Agent by = RealCombat.Armed(121, Sword()), on = RealCombat.Armed(122, Sword(), Scale()); Stand(by, 1.8f);
        Func<int, float?> was = Hooks.Open; Hooks.Open = null;
        for (int i = 0; i < 3000; i++) HitsNeeded.TryGet(by, on, out _);
        long before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 1000; i++) HitsNeeded.TryGet(by, on, out _); long made = GC.GetAllocatedBytesForCurrentThread() - before;
        var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5000; i++) HitsNeeded.TryGet(by, on, out _); double each = clock.Elapsed.TotalMilliseconds / 5;
        HitsAnswer said = HitsNeeded.TryGet(by, on, out float n); Told(n); Hooks.Open = was;
        Checks.Check(said == HitsAnswer.Known && made == 0 && each < 200, $"one question about a man in the heaviest armour ({n:0.0} hits) takes {each:0} microseconds and leaves {made} bytes in a thousand; 400 men who ask twice a second: {each * 800 / 60000:0.00} ms of each frame at 60 a second");
        WithCombat.Forget(by); WithCombat.Forget(on); NoEngine.Agents.Remove(121); NoEngine.Agents.Remove(122);
    });
}
