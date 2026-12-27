using System;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace OverhaulDamage
{
    /// <summary>
    /// Decides staggers, knock-downs and knock-outs from our rules, on top of the model that was active before. Perks,
    /// difficulty, shields, horses and ships stay with that model.
    /// </summary>
    public class DamageModel : AgentApplyDamageModel
    {
        /// <summary>The game's last word on damage, after perks: a helpless man is knocked out by any further hit.</summary>
        public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        {
            float damage = BaseModel.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage);
            try
            {
                if (attackInformation.IsVictimAgentHuman && InjuryLogic.AlreadyDealt(attackInformation.AttackerAgent, attackInformation.VictimAgent, in collisionData)) return 0f;
                if (attackInformation.IsVictimAgentHuman && attackInformation.VictimAgent != null && !collisionData.IsFallDamage && !collisionData.AttackBlockedWithShield
                    && Soldiers.TryGet(attackInformation.VictimAgent.Index, out Soldier victim) && Finishes(victim, attackInformation.AttackerAgent, damage, in collisionData)
                    && Soldiers.CanBeInjured(attackInformation.VictimAgent) && damage < attackInformation.VictimAgentHealth)
                {
                    victim.Faint = true;
                    return attackInformation.VictimAgentHealth + 1f;
                }
            }
            catch (Exception e) { HitLog.Error(e); }
            return damage;
        }

        private static bool Finishes(Soldier victim, Agent attacker, float damage, in AttackCollisionData hit)
        {
            victim.IsPinned();
            return victim.Body.WouldKnockOut(damage, HitInput.PartOf(hit.VictimHitBodyPart), victim.Current(attacker)?.IsStrong ?? false);
        }

        public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
        {
            bool shrugs = BaseModel.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow);
            try
            {
                // A light blow must not shake a man who is held down out of lying there.
                if (victimAgent != null && Soldiers.TryGet(victimAgent.Index, out Soldier soldier) && soldier.IsPinned() && victimAgent.Health - collisionData.InflictedDamage >= 1f) return true;
            }
            catch (Exception e) { HitLog.Error(e); }
            HitResult hit = Handled(victimAgent, blow.OwnerId);
            if (hit == null || victimAgent.Health - collisionData.InflictedDamage < 1f) return shrugs;
            if (victimAgent.MountAgent != null && Unseats(Mission.Current?.FindAgentWithIndex(blow.OwnerId), victimAgent, hit, null, in blow, in collisionData) == true) return false;
            return !hit.Staggers || (shrugs && hit.Blow < Tuning.StaggerBlow);
        }

        public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        {
            if (InjuryLogic.AlreadyDealt(attackerAgent, victimAgent, in collisionData)) return false;
            if (victimAgent != null && Soldiers.TryGet(victimAgent.Index, out Soldier soldier))
            {
                HitResult hit = Handled(victimAgent, attackerAgent?.Index ?? -1);
                if (soldier.Body.IsSteady && hit?.Internal != true) return false;
                // He is getting up too early: a clean blow is enough.
                if (soldier.Body.RisesEarly && hit?.Staggers == true) return true;
            }
            if (KnockedDown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)) return true;
            return BaseModel.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
        }

        public override bool DecideAgentDismountedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
        {
            if (KnockedDown(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow, Saddle.Firmness(victimAgent))) return true;
            return Unseats(attackerAgent, victimAgent, Handled(victimAgent, attackerAgent?.Index ?? -1), attackerWeapon, in blow, in collisionData)
                ?? BaseModel.DecideAgentDismountedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
        }

        /// <summary>
        /// Force left after a guard was overpowered. This is the only place that reduces it: the game multiplies the hit by the
        /// answer before our rules see it. Without the Combat module the share is the game's own.
        /// An attack that went past the guard (Combat says "open": a stab, or a guard still on its way) met nothing and loses nothing.
        /// </summary>
        public override float CalculateRemainingMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough)
        {
            // The bonus for a full wind-up goes before a guard or a body takes its share, so the next one doesn't get it either.
            float left = Remaining(originalMomentum * HitRules.WithoutWindUp(originalMomentum), in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough);
            HitLog.Share(originalMomentum, left, isCrushThrough);
            return left;
        }

        private float Remaining(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough)
        {
            if (isCrushThrough && attacker != null && victim != null)
            {
                try
                {
                    if (Hooks.Defence?.Invoke(attacker.Index, victim.Index) == Defence.Open) return originalMomentum;
                    float? strain = Hooks.Strain?.Invoke(attacker.Index, victim.Index);
                    if (strain.HasValue) return originalMomentum * HitRules.ShareThroughGuard(strain.Value);
                }
                catch (Exception e) { HitLog.Error(e); }
            }
            return BaseModel.CalculateRemainingMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough);
        }

        /// <summary>Whether the push of a blow throws a rider; null leaves it to the game.</summary>
        private bool? Unseats(Agent attacker, Agent victim, HitResult hit, WeaponComponentData weapon, in Blow blow, in AttackCollisionData collision)
        {
            try { return Saddle.Throws(attacker, victim, hit, in blow, weapon != null && attacker != null ? Saddle.Perks(BaseModel.GetDismountPenetration(attacker, weapon, in blow, in collision), in blow) : 0f); }
            catch (Exception e) { HitLog.Error(e); return null; }
        }

        /// <param name="saddle">How firmly a rider sits, 1 = an average one. Null: he stands. What makes a standing man fall doesn't throw a rider:
        /// only a blow that stuns him at the head or hurts him inside does, everything else is a matter of its push.</param>
        private bool KnockedDown(Agent attacker, Agent victim, in AttackCollisionData hit, WeaponComponentData weapon, in Blow blow, float? saddle = null)
        {
            HitResult result = Handled(victim, attacker?.Index ?? -1);
            if (result == null) return false;
            if (result.Internal) return true;
            if (result.KnockDownPower <= 0f || saddle.HasValue && result.Part != BodyPart.Head && result.Part != BodyPart.Neck) return false;
            // Knock-down perks arrive as penetration; the part every head hit gets is already in our numbers.
            float perks = weapon != null && attacker != null ? BaseModel.GetKnockDownPenetration(attacker, weapon, in blow, in hit) - Tuning.GameHeadKnockDownBonus : 0f;
            return result.KnockDownPower * (1f + Math.Max(0f, perks)) >= (saddle ?? 1f);
        }

        private static HitResult Handled(Agent victim, int attacker)
        {
            if (victim == null || !Soldiers.TryGet(victim.Index, out Soldier soldier) || soldier.PendingAttacker != attacker) return null;
            return soldier.PendingTime == (Mission.Current?.CurrentTime ?? 0f) ? soldier.Pending : null;
        }

        // ---- Unchanged from here on ----

        public override bool IsDamageIgnored(in AttackInformation attackInformation, in AttackCollisionData collisionData) => BaseModel.IsDamageIgnored(in attackInformation, in collisionData);
        public override float ApplyDamageAmplifications(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) => BaseModel.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage);
        public override float ApplyDamageScaling(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) => BaseModel.ApplyDamageScaling(in attackInformation, in collisionData, baseDamage);
        public override float ApplyDamageReductions(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) => BaseModel.ApplyDamageReductions(in attackInformation, in collisionData, baseDamage);
        public override void DecideMissileWeaponFlags(Agent attackerAgent, in MissionWeapon missileWeapon, ref WeaponFlags missileWeaponFlags) => BaseModel.DecideMissileWeaponFlags(attackerAgent, in missileWeapon, ref missileWeaponFlags);
        public override void CalculateDefendedBlowStunMultipliers(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult, WeaponComponentData attackerWeapon, WeaponComponentData defenderWeapon, ref float attackerStunPeriod, ref float defenderStunPeriod) => BaseModel.CalculateDefendedBlowStunMultipliers(attackerAgent, defenderAgent, collisionResult, attackerWeapon, defenderWeapon, ref attackerStunPeriod, ref defenderStunPeriod);
        public override float CalculateStaggerThresholdDamage(Agent defenderAgent, in Blow blow) => BaseModel.CalculateStaggerThresholdDamage(defenderAgent, in blow);
        public override float CalculateAlternativeAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, WeaponComponentData weapon) => BaseModel.CalculateAlternativeAttackDamage(in attackInformation, in collisionData, weapon);
        public override float CalculatePassiveAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) => BaseModel.CalculatePassiveAttackDamage(in attackInformation, in collisionData, baseDamage);
        public override MeleeCollisionReaction DecidePassiveAttackCollisionReaction(Agent attacker, Agent defender, bool isFatalHit) => BaseModel.DecidePassiveAttackCollisionReaction(attacker, defender, isFatalHit);
        public override void DecideWeaponCollisionReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker, Agent defender, in MissionWeapon attackerWeapon, bool isFatalHit, bool isShruggedOff, float momentumRemaining, out MeleeCollisionReaction colReaction) => BaseModel.DecideWeaponCollisionReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, isFatalHit, isShruggedOff, momentumRemaining, out colReaction);
        public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage) => BaseModel.CalculateShieldDamage(in attackInformation, baseDamage);
        public override float CalculateSailFireDamage(Agent attackerAgent, IShipOrigin shipOrigin, float baseDamage, bool damageFromShipMachine) => BaseModel.CalculateSailFireDamage(attackerAgent, shipOrigin, baseDamage, damageFromShipMachine);
        public override float CalculateHullFireDamage(float baseFireDamage, IShipOrigin shipOrigin) => BaseModel.CalculateHullFireDamage(baseFireDamage, shipOrigin);
        public override float GetDamageMultiplierForBodyPart(BoneBodyPartType bodyPart, DamageTypes type, bool isHuman, bool isMissile) => BaseModel.GetDamageMultiplierForBodyPart(bodyPart, type, isHuman, isMissile);
        public override bool CanWeaponIgnoreFriendlyFireChecks(WeaponComponentData weapon) => BaseModel.CanWeaponIgnoreFriendlyFireChecks(weapon);
        public override bool CanWeaponDealSneakAttack(in AttackInformation attackInformation, WeaponComponentData weapon) => BaseModel.CanWeaponDealSneakAttack(in attackInformation, weapon);
        public override bool CanWeaponDismount(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.CanWeaponDismount(attackerAgent, attackerWeapon, in blow, in collisionData);
        public override bool CanWeaponKnockback(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData);
        public override bool CanWeaponKnockDown(Agent attackerAgent, Agent victimAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.CanWeaponKnockDown(attackerAgent, victimAgent, attackerWeapon, in blow, in collisionData);
        public override bool DecideCrushedThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit) => BaseModel.DecideCrushedThrough(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem, isPassiveUsageHit);
        public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) => BaseModel.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
        public override bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) => BaseModel.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
        public override bool ShouldMissilePassThroughAfterShieldBreak(Agent attackerAgent, WeaponComponentData attackerWeapon) => BaseModel.ShouldMissilePassThroughAfterShieldBreak(attackerAgent, attackerWeapon);
        public override float GetDismountPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.GetDismountPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);
        public override float GetKnockBackPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);
        public override float GetKnockDownPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) => BaseModel.GetKnockDownPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);
        public override float GetHorseChargePenetration() => BaseModel.GetHorseChargePenetration();
    }

    /// <summary>A man knocked out by our rules is unconscious, never dead.</summary>
    public class KnockOutModel : AgentDecideKilledOrUnconsciousModel
    {
        public override float GetAgentStateProbability(Agent affectorAgent, Agent effectedAgent, DamageTypes damageType, WeaponFlags weaponFlags, out float useSurgeryProbability)
        {
            float killed = BaseModel.GetAgentStateProbability(affectorAgent, effectedAgent, damageType, weaponFlags, out useSurgeryProbability);
            return effectedAgent != null && Soldiers.TryGet(effectedAgent.Index, out Soldier soldier) && soldier.Faint ? 0f : killed;
        }
    }
}
