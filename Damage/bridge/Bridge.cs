using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace OverhaulDamage.Contracts
{
    /// <summary>The only code that touches the contracts library. Loaded by reflection when that library is there.</summary>
    public static class Bridge
    {
        public static void Connect()
        {
            Services.Register<IInjuries>(new PublishedInjuries());
            Services.Register<IKnockDowns>(new KnockDowns());
            Services.Register<ITroopBlows>(new PublishedBlows());
            // Both refuse everything when Tuning.HoldHits is off.
            Services.Register<IHoldHits>(new HeldBlows());
            Services.Register<IHoldSwings>(new HeldBlows());
            // Until the Gear module offers its own. If it already has, leave it.
            if (!Services.TryGet(out IWeaponPhysics _)) Services.Register<IWeaponPhysics>(new ItemPhysics());

            Hooks.Defence = (attacker, victim) =>
                Services.TryGet(out IHitDefence combat) && combat.TryGetDefence(attacker, victim, out HitDefence met) ? (Defence)(int)met : (Defence?)null;
            Hooks.Strain = (attacker, victim) =>
                Services.TryGet(out IHitDefence combat) && combat.TryGetStrain(attacker, victim, out float strain) ? strain : (float?)null;
            Hooks.Pace = agent =>
                Services.TryGet(out ICombatPace combat) && combat.TryGet(agent, out CombatPace pace) ? new Pace(pace.MoveSpeed, pace.SwingSpeed, pace.GuardSpeed) : (Pace?)null;
            Hooks.Aim = agent =>
                Services.TryGet(out IAim combat) && combat.TryGetSpread(agent, out float radians) ? radians : (float?)null;
            Hooks.Arrow = id =>
                id != null && Services.TryGet(out IRangedWeapons gear) && gear.TryGetArrow(id, out float sharpness, out float wound) ? new ArrowPoint(sharpness, wound) : (ArrowPoint?)null;
            Hooks.RangedPace = (agent, id, usage, skill) =>
                id != null && Services.TryGet(out IRangedPace gear) && gear.TryGetPace(id, usage, skill, StrengthOf(agent), out float arrow, out float draw, out float reload) ? new ShotSpeeds(arrow, draw, reload) : (ShotSpeeds?)null;
            // Our own numbers come from the exact way the weapon is being used, so only another module's are looked up.
            // The very piece he holds, or a plain one of its kind while nobody knows it (a missile, or he has just picked it up).
            Hooks.WeaponStats = (id, usage, agent, slot) =>
                Services.TryGet(out IWeaponPhysics gear) && !(gear is ItemPhysics)
                    && (agent >= 0 && slot >= 0 && gear.TryGetCarried(agent, slot, usage, out WeaponPhysics w) || gear.TryGet(id, usage, out w))
                    ? new Weapon(w.WeightKg, w.LengthM, w.Balance, w.Condition) : (Weapon?)null;
            // Only the pieces the game files wrongly are listed; for all others our own rule stands.
            Hooks.Material = id =>
                id != null && Services.TryGet(out IArmourMaterials list) && list.TryGet(id, out ArmourKind made) ? Named(made) : null;
            IfThere(ConnectBlowStrength);
            IfThere(ConnectOpenings);
            IfThere(PublishLandedBlows);
            IfThere(ConnectHolds);
            IfThere(ConnectToughness);
            IfThere(PublishWornArmour);
            IfThere(PublishFallen);
            IfThere(ConnectFallenChoices);
            IfThere(PublishHitsNeeded);
            IfThere(PublishRiderDrag);
        }

        /// <summary>
        /// For contracts newer than the library the game may have. Each stays in a method of its own that is only compiled when it is called: without
        /// its type that call fails here, its hook stays empty, and everything else is connected.
        /// </summary>
        private static void IfThere(Action connect)
        {
            try { connect(); }
            catch (TypeLoadException) { }
        }

        /// <summary>Since contracts 0.3.5.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConnectBlowStrength()
        {
            // Fails here, before the hook is set, when the library has no such contract.
            Services.TryGet(out IBlowStrength _);
            Hooks.BlowStrength = agent => Services.TryGet(out IBlowStrength combat) && combat.TryGet(agent, out float force) ? force : (float?)null;
        }

        /// <summary>
        /// His strength branch, 0 to 1; 0 without Skills and for a man it doesn't know, yet or at all. Never kept: he can be asked about before
        /// Skills has him. Gear's answer holds all that strength does for a bow, so Skills' Change for DrawWeight must not come on top.
        /// </summary>
        private static float StrengthOf(int agent) =>
            agent >= 0 && Services.TryGet(out IFighterSkills men) && men.OfAgent(agent, out FighterSkill man) ? man.Strength : 0f;

        /// <summary>By name: the two lists are in a different order. Null for a kind we don't know; one that is added later under our name just works.</summary>
        private static ArmourMaterial? Named(ArmourKind kind) =>
            Enum.IsDefined(typeof(ArmourKind), kind) && Enum.TryParse(kind.ToString(), out ArmourMaterial ours) && ours != ArmourMaterial.None ? ours : (ArmourMaterial?)null;

        /// <summary>
        /// Combat's seconds until he can answer: in his own swing, after a parry that went wrong, struck, or moving his guard. They are counted at its
        /// last tick, before this hit, and may be asked for on any thread.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConnectOpenings()
        {
            Services.TryGet(out IReadiness _);
            Hooks.Open = agent => Services.TryGet(out IReadiness combat) && combat.TryGet(agent, out Readiness state) ? HitRules.Openness(state.OpenSeconds) : (float?)null;
        }

        /// <summary>Combat ends every hold when one of the two goes down, except the mount: a man on the ground who still has a partner is held down.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConnectHolds()
        {
            Services.TryGet(out IGrapples _);
            Hooks.InHold = agent => Services.TryGet(out IGrapples combat) && combat.TryGetPartner(agent, out int _);
        }

        /// <summary>Since contracts 0.3.6.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PublishLandedBlows() => Services.Register<ILandedBlows>(new LandedBlows());

        private sealed class LandedBlows : ILandedBlows
        {
            public bool TryGetLast(int attackerAgent, int victimAgent, out bool stopped, out float damage) => Soldiers.TryGetLastBlow(attackerAgent, victimAgent, out stopped, out damage);
        }

        /// <summary>Since contracts 0.3.9. Gear's figures for a piece, or none: then it goes by its material.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConnectToughness()
        {
            Services.TryGet(out IArmourToughness _);
            Hooks.Toughness = (agent, slot, item, part) =>
                item != null && Services.TryGet(out IArmourToughness gear) && gear.TryGet(agent, slot, item, (ArmourSpot)(int)part, out Overhaul.Contracts.ArmourToughness t)
                    ? (new Rules.ArmourToughness(Same(t.Edge), Same(t.Point), Same(t.Blunt), (Rules.ArmourFailure)(int)t.Fails, t.Keeps), t.StartCondition) : ((Rules.ArmourToughness, float)?)null;
            Rules.ArmourLimit Same(Overhaul.Contracts.ArmourLimit limit) => new Rules.ArmourLimit(limit.StartsAtJ, limit.TakesJ);
        }

        /// <summary>Since contracts 0.3.13.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PublishRiderDrag() => Services.Register<IRiderDrag>(new Dragging());

        private sealed class Dragging : IRiderDrag
        {
            public Overhaul.Contracts.RiderPull Pull(int attackerAgent, int riderAgent, float seconds, float strength, out float progress) =>
                (Overhaul.Contracts.RiderPull)(int)Saddle.Drag(attackerAgent, riderAgent, seconds, strength, out progress);
            public Overhaul.Contracts.RiderPull Ask(int attackerAgent, int riderAgent, float strength, out float progress) =>
                (Overhaul.Contracts.RiderPull)(int)Saddle.Drag(attackerAgent, riderAgent, 0f, strength, out progress, true);
        }

        /// <summary>Since contracts 0.3.11.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PublishHitsNeeded() => Services.Register<IHitsNeeded>(new HitsBefore());

        private sealed class HitsBefore : IHitsNeeded
        {
            public Overhaul.Contracts.HitsAnswer TryGet(int attackerAgent, int victimAgent, out float hits) => (Overhaul.Contracts.HitsAnswer)(int)HitsNeeded.TryGet(attackerAgent, victimAgent, out hits);
        }

        /// <summary>Since contracts 0.3.10.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PublishFallen() => Services.Register<IFallen>(new FallenMen());

        private sealed class FallenMen : IFallen
        {
            public Fallen Of(int agent) { FallenNow now = InjuryLogic.FallenOf(agent); return new Fallen((Overhaul.Contracts.FallReason)(int)now.Reason, now.SecondsLeft, now.Rising, now.MayAct); }
            public bool TryBringDown(int victimAgent, int byAgent, Overhaul.Contracts.FallReason reason) => InjuryLogic.TryBringDown(victimAgent, byAgent, (Rules.FallReason)(int)reason);
            public bool TryRise(int agent) => InjuryLogic.TryRise(agent);
        }

        /// <summary>Without it, or while Combat says no, a man lies as long as before.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConnectFallenChoices()
        {
            Services.TryGet(out IFallenChoices _);
            Hooks.FallenChoices = agent => Services.TryGet(out IFallenChoices combat) && combat.Has(agent);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PublishWornArmour() => Services.Register<IArmourWorn>(new WornArmour());

        private sealed class WornArmour : IArmourWorn
        {
            public WornArmour() => Soldiers.Worn += (agent, spots) => Worn?.Invoke(agent, spots.Select(s => new ArmourCondition(s.Slot, s.Item, (ArmourSpot)(int)s.Part, s.Condition)).ToList());
            public event Action<int, IReadOnlyList<ArmourCondition>> Worn;
        }

        private sealed class PublishedInjuries : IInjuries
        {
            public PublishedInjuries() => Soldiers.Changed += (agent, before, after) => Changed?.Invoke(agent, (Injury)(int)before, (Injury)(int)after);
            public Injury Of(int agent) => (Injury)(int)Soldiers.InjuriesOf(agent);
            public float Fitness(int agent) => Soldiers.FitnessOf(agent);
            public event Action<int, Injury, Injury> Changed;
        }

        private sealed class KnockDowns : IKnockDowns
        {
            public bool TryKnockDown(int victimAgent, int byAgent, float seconds) => InjuryLogic.TryKnockDown(victimAgent, byAgent, seconds);
        }

        private sealed class HeldBlows : IHoldHits, IHoldSwings
        {
            public bool TryStab(int victimAgent, int attackerAgent, HoldTarget target) => Try(victimAgent, attackerAgent, target, false);
            public bool TrySwing(int victimAgent, int attackerAgent, HoldTarget target) => Try(victimAgent, attackerAgent, target, true);

            private static bool Try(int victim, int attacker, HoldTarget target, bool swing)
            {
                switch (target)
                {
                    case HoldTarget.Face: return InjuryLogic.TryHoldHit(victim, attacker, BodyPart.Head, true, swing);
                    case HoldTarget.Neck: return InjuryLogic.TryHoldHit(victim, attacker, BodyPart.Neck, false, swing);
                    case HoldTarget.Chest: return InjuryLogic.TryHoldHit(victim, attacker, BodyPart.Chest, false, swing);
                    case HoldTarget.Belly: return InjuryLogic.TryHoldHit(victim, attacker, BodyPart.Abdomen, false, swing);
                    case HoldTarget.Arm: return InjuryLogic.TryHoldHit(victim, attacker, BodyPart.Arms, false, swing);
                    default: return false;
                }
            }
        }

        private sealed class PublishedBlows : ITroopBlows
        {
            public bool TryGet(string striker, string struck, bool shot, out TroopBlows blows)
            {
                bool known = TroopBook.TryGet(striker, struck, shot, out TroopFigures f);
                blows = known ? new TroopBlows(f.ToFell, f.Spread, f.KnockOut, f.Spared) : default;
                return known;
            }
        }

        private sealed class ItemPhysics : IWeaponPhysics
        {
            public bool TryGet(string itemId, int usageIndex, out WeaponPhysics stats)
            {
                ItemObject item = itemId == null ? null : MBObjectManager.Instance?.GetObject<ItemObject>(itemId);
                if (item?.Weapons == null || usageIndex < 0 || usageIndex >= item.Weapons.Count) { stats = default; return false; }
                WeaponComponentData usage = item.Weapons[usageIndex];
                Weapon w = Weapons.FromItem(item, usage);
                // The game counts its six item tiers from 0.
                float quality = Math.Max(0f, Math.Min(1f, ((int)item.Tier + 1) / 6f));
                stats = new WeaponPhysics(w.WeightKg, w.LengthM, w.Balance, quality, 1f);
                return true;
            }

            /// <summary>Never: a man's slots may only be read on the main thread. Whoever asks takes the plain piece instead.</summary>
            public bool TryGetCarried(int agent, int slot, int usageIndex, out WeaponPhysics stats) { stats = default; return false; }
        }
    }
}
