using System;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>Riders and what throws them: reads the push from the game's hit; the rules are in Rules/Unhorse.cs. For everyone alike, player and soldiers.</summary>
    public static class Saddle
    {
        private static float Now => Mission.Current?.CurrentTime ?? 0f;

        /// <summary>
        /// Whether this blow throws him, or null when the game decides: our rules didn't work the hit out, he isn't on a horse, or he is
        /// already helpless. The answer is kept on the hit; nothing is shaken before the hit has really happened.
        /// </summary>
        /// <param name="perks">What perks add to throwing riders, as the game counts it: 0.1 = 10% more push.</param>
        internal static bool? Throws(Agent attacker, Agent victim, HitResult hit, in Blow blow, float perks)
        {
            if (!Tuning.SeatRules || hit == null || victim?.MountAgent == null) return null;
            Soldier rider = Soldiers.Of(victim);
            if (rider.Body.IsHelpless) return null;
            WeaponFlags flags = blow.WeaponRecord.WeaponFlags;
            bool stab = blow.StrikeType == StrikeType.Thrust && !blow.IsMissile, swing = blow.StrikeType == StrikeType.Swing && !blow.IsMissile;
            float push = Unhorse.Push(hit.EnergyJ, hit.MassKg, hit.Part, stab && flags.HasAnyFlag(WeaponFlags.CanDismount));
            if (swing && flags.HasAnyFlag(WeaponFlags.CanHook) && attacker != null && attacker.MountAgent == null && hit.Part != BodyPart.Legs)
                push += Unhorse.Hook(victim.MountAgent.MovementVelocity.Length);
            // The game asks twice for one hit, once without the weapon and so without perks: the higher answer stands.
            hit.SeatShare = Math.Max(hit.SeatShare, push * (1f + Math.Max(0f, perks)) / HoldOf(victim));
            return hit.Thrown = rider.Seat.Falls(hit.SeatShare, Now);
        }

        /// <summary>The game counts a hook as 0.25 in the same figure; ours is in the push already.</summary>
        internal static float Perks(float penetration, in Blow blow) =>
            penetration - (blow.StrikeType == StrikeType.Swing && blow.WeaponRecord.WeaponFlags.HasAnyFlag(WeaponFlags.CanHook) ? Tuning.GameHookBonus : 0f);

        /// <summary>How firmly a rider sits, 1 = an average one; null when our rules don't decide about him.</summary>
        internal static float? Firmness(Agent victim)
        {
            try { return Tuning.SeatRules && victim?.MountAgent != null && !Soldiers.Of(victim).Body.IsHelpless ? HoldOf(victim) / Tuning.SeatHold : (float?)null; }
            catch (Exception e) { HitLog.Error(e); return null; }
        }

        internal static float HoldOf(Agent rider) =>
            Unhorse.Hold(MissionGameModels.Current.AgentStatCalculateModel.GetDismountResistance(rider), rider.SpawnEquipment?.GetTotalWeightOfArmor(true) ?? 0f);

        /// <summary>A hit has happened: it shakes the rider it met, or the rider of a horse it made rear.</summary>
        public static void Landed(Agent attacker, Agent victim, in Blow blow)
        {
            if (!Tuning.SeatRules || victim == null) return;
            if (victim.IsMount)
            {
                Agent up = (blow.BlowFlag & BlowFlags.MakesRear) != 0 ? victim.RiderAgent : null;
                if (up != null && up.IsActive() && Soldiers.Of(up).Seat.Shake(Tuning.RearPush / HoldOf(up), Now)) InjuryLogic.TryThrow(up, attacker, "his horse reared");
                return;
            }
            if (!Soldiers.TryGet(victim.Index, out Soldier rider) || !(rider.Current(attacker) is HitResult hit) || hit.SeatShare <= 0f) return;
            bool thrown = rider.Seat.Shake(hit.SeatShare, Now);
            if (thrown) HitLog.Man("unhorsed", attacker, victim, "by a blow");
        }

        /// <summary>The same by the game's numbers for the two men, for another module.</summary>
        public static RiderPull Drag(int by, int rider, float seconds, float strength, out float progress, bool ask = false)
        {
            progress = 0f;
            Mission mission = Mission.Current;
            return mission == null ? RiderPull.NotPossible : Drag(mission.FindAgentWithIndex(by), mission.FindAgentWithIndex(rider), seconds, strength, out progress, ask);
        }

        /// <summary>
        /// A man on foot drags at a rider with his hands: call it every tick while he holds on, with the seconds since the last call. Several men add up.
        /// Whoever is hit or tired stops or pulls less: that is the caller's; wounds count here. Main thread only. Not yet tried in the game.
        /// </summary>
        /// <param name="strength">1 = an average man with all his breath.</param>
        /// <param name="progress">How near the rider is to falling, 0 to 1.</param>
        /// <param name="ask">Only asks: nothing is pulled.</param>
        public static RiderPull Drag(Agent by, Agent rider, float seconds, float strength, out float progress, bool ask = false)
        {
            progress = 0f;
            try
            {
                if (!Tuning.SeatRules || rider?.MountAgent == null || by == null || ReferenceEquals(by, rider) || by.MountAgent != null || !rider.IsActive() || !by.IsActive()
                    || !Soldiers.CanBeInjured(rider) || !InjuryLogic.CanThrow) return RiderPull.NotPossible;
                Soldier sits = Soldiers.Of(rider);
                float now = Now, hold = HoldOf(rider), pulls = (strength > 0f ? Math.Min(Tuning.DragStrongest, strength) : 0f) * Soldiers.FitnessOf(by.Index);
                if (sits.Gone || sits.Body.IsHelpless || !(pulls > 0f)) return RiderPull.NotPossible;
                progress = Math.Min(1f, sits.Seat.Shaken(now));
                float speed = rider.MountAgent.MovementVelocity.Length;
                if (speed > Tuning.DragUpTo) return RiderPull.TooFast;
                bool enough = Unhorse.Suffices(sits.Seat.Hands(by.Index, pulls, now, !ask), hold);
                if (!ask)
                {
                    float push = Unhorse.Drag(Math.Max(0f, Math.Min(Tuning.DragLongest, seconds)), speed, pulls);
                    if (sits.Seat.Drag(push / hold, now))
                    {
                        progress = 1f;
                        return InjuryLogic.TryThrow(rider, by, "dragged down") ? RiderPull.Off : RiderPull.NotPossible;
                    }
                    progress = sits.Seat.Shaken(now);
                }
                return enough ? RiderPull.HoldsOn : RiderPull.NeedsHelp;
            }
            catch (Exception e) { HitLog.Error(e); return RiderPull.NotPossible; }
        }
    }

    public partial class InjuryLogic
    {
        /// <summary>The engine can be told to throw a man, and there is a battle.</summary>
        internal static bool CanThrow => MoveBody != null && Mission.Current?.GetMissionBehavior<InjuryLogic>() != null;

        /// <summary>
        /// Throws a rider without a wound, by the way pushes take: the engine is only told to move the body. He is then on the ground like a man
        /// who was pushed over. False, and nothing happens, when it can't be done now. Main thread only. Not yet tried in the game.
        /// </summary>
        internal static bool TryThrow(Agent rider, Agent by, string why)
        {
            try
            {
                if (MoveBody == null || !(Mission.Current?.GetMissionBehavior<InjuryLogic>() is InjuryLogic logic) || rider.MountAgent == null || !Soldiers.CanBeInjured(rider)) return false;
                Soldier soldier = Soldiers.Of(rider);
                Injuries before = soldier.Body.Injuries;
                if (soldier.Gone || soldier.Body.IsHelpless) return false;
                soldier.AskChoices();
                if (!soldier.Body.Push(Tuning.GameKnockDownSeconds, FallReason.Thrown, true)) return false;
                Vec3 way = by != null ? rider.Position - by.Position : -rider.LookDirection;
                way.z = 0f;
                if (way.Normalize() < 0.01f) way = Vec3.Forward;
                var blow = new Blow(by?.Index ?? -1)
                {
                    DamageType = DamageTypes.Blunt, StrikeType = StrikeType.Swing, BoneIndex = rider.Monster.ThoraxLookDirectionBoneIndex, VictimBodyPart = BoneBodyPartType.Chest,
                    GlobalPosition = rider.Position, BlowFlag = BlowFlags.CanDismount | BlowFlags.NoSound, InflictedDamage = 1, BaseMagnitude = 10f, Direction = way, SwingDirection = way, DamageCalculated = true
                };
                blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
                MoveBody(rider, ref blow);
                HitLog.Man("unhorsed", by, rider, why);
                logic.Update(soldier, before);
                logic.Show(soldier);
                return true;
            }
            catch (Exception e) { HitLog.Error(e); return false; }
        }
    }
}
