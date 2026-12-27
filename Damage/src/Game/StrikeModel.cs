using System;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace OverhaulDamage
{
    /// <summary>Replaces the raw damage of weapon hits on people; everything else goes to the model that was active before.</summary>
    public class StrikeModel : StrikeMagnitudeCalculationModel
    {
        public override float CalculateAdjustedArmorForBlow(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseArmor, BasicCharacterObject attackerCharacter, BasicCharacterObject attackerCaptainCharacter, BasicCharacterObject victimCharacter, BasicCharacterObject victimCaptainCharacter, WeaponComponentData weaponComponent)
        {
            float adjusted = BaseModel.CalculateAdjustedArmorForBlow(in attackInformation, in collisionData, baseArmor, attackerCharacter, attackerCaptainCharacter, victimCharacter, victimCaptainCharacter, weaponComponent);
            try { HitInput.Begin(in attackInformation, in collisionData, baseArmor, adjusted, weaponComponent); }
            catch (Exception e) { HitInput.Forget(); HitLog.Error(e); }
            return adjusted;
        }

        public override float ComputeRawDamage(DamageTypes damageType, float magnitude, float armorEffectiveness, float absorbedDamageRatio)
        {
            try
            {
                float? damage = HitInput.Damage(damageType, magnitude, () => BaseModel.ComputeRawDamage(damageType, magnitude, armorEffectiveness, 1f));
                if (damage.HasValue) return damage.Value * absorbedDamageRatio;
            }
            catch (Exception e) { HitInput.Forget(); HitLog.Error(e); }
            return BaseModel.ComputeRawDamage(damageType, magnitude, armorEffectiveness, absorbedDamageRatio);
        }

        /// <summary>The game works a swing out for this many spots before it takes the strongest.</summary>
        private const int SpotsTried = 5;

        /// <summary>We leave these as they are; the report shows them.</summary>
        private static float Noted(in AttackInformation attack, in AttackCollisionData hit, float magnitude)
        {
            if (attack.IsVictimAgentHuman) HitLog.Magnitude(in attack, in hit, magnitude, magnitude, 1);
            return magnitude;
        }

        public override float CalculateStrikeMagnitudeForMissile(in AttackInformation attackInformation, in AttackCollisionData collisionData, in MissionWeapon weapon, float missileSpeed) =>
            Noted(in attackInformation, in collisionData, BaseModel.CalculateStrikeMagnitudeForMissile(in attackInformation, in collisionData, in weapon, missileSpeed));

        public override float CalculateStrikeMagnitudeForSwing(in AttackInformation attackInformation, in AttackCollisionData collisionData, in MissionWeapon weapon, float swingSpeed, float impactPointAsPercent, float extraLinearSpeed)
        {
            // The game tries spots over 0.4 m of the weapon around the one that hit and keeps the strongest, which hides nearly all of
            // the loss close to the grip. For hits on a person we hold it to the spot that hit.
            if (attackInformation.IsVictimAgentHuman && collisionData.IsColliderAgent && !collisionData.AttackBlockedWithShield)
            {
                float spot = Weapons.Impact(in attackInformation, in collisionData, weapon.CurrentUsageItem);
                float held = BaseModel.CalculateStrikeMagnitudeForSwing(in attackInformation, in collisionData, in weapon, swingSpeed, Math.Min(impactPointAsPercent, spot), extraLinearSpeed);
                HitLog.Magnitude(in attackInformation, in collisionData, Tuning.LogHits && spot < impactPointAsPercent
                    ? BaseModel.CalculateStrikeMagnitudeForSwing(in attackInformation, in collisionData, in weapon, swingSpeed, impactPointAsPercent, extraLinearSpeed) : held, held, SpotsTried);
                return held;
            }
            return BaseModel.CalculateStrikeMagnitudeForSwing(in attackInformation, in collisionData, in weapon, swingSpeed, impactPointAsPercent, extraLinearSpeed);
        }

        public override float CalculateStrikeMagnitudeForThrust(in AttackInformation attackInformation, in AttackCollisionData collisionData, in MissionWeapon weapon, float thrustSpeed, float extraLinearSpeed, bool isThrown = false) =>
            Noted(in attackInformation, in collisionData, BaseModel.CalculateStrikeMagnitudeForThrust(in attackInformation, in collisionData, in weapon, thrustSpeed, extraLinearSpeed, isThrown));

        public override float CalculateBaseBlowMagnitudeForPassiveUsage(in AttackInformation attackInformation, in AttackCollisionData collisionData, float extraLinearSpeed) =>
            Noted(in attackInformation, in collisionData, BaseModel.CalculateBaseBlowMagnitudeForPassiveUsage(in attackInformation, in collisionData, extraLinearSpeed));

        public override float CalculateStrikeMagnitudeForUnarmedAttack(in AttackInformation attackInformation, in AttackCollisionData collisionData, float progressEffect, float momentumRemaining) =>
            BaseModel.CalculateStrikeMagnitudeForUnarmedAttack(in attackInformation, in collisionData, progressEffect, momentumRemaining);

        public override float GetBluntDamageFactorByDamageType(DamageTypes damageType) => BaseModel.GetBluntDamageFactorByDamageType(damageType);

        public override float CalculateHorseArcheryFactor(BasicCharacterObject characterObject) => BaseModel.CalculateHorseArcheryFactor(characterObject);
    }
}
