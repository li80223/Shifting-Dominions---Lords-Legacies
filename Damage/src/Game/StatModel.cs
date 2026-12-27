using System;
using System.Collections.Concurrent;
using System.Reflection;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>Puts injuries, then sprint and breath, on a soldier's speed and weapon handling; everything else stays with the model that was active before.</summary>
    public class StatModel : AgentStatCalculateModel
    {
        private static readonly FieldInfo AiLevel = typeof(AgentStatCalculateModel).GetField("_AILevelMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);

        public override void UpdateAgentStats(Agent agent, AgentDrivenProperties agentDrivenProperties)
        {
            PassOnAiLevel();
            BaseModel.UpdateAgentStats(agent, agentDrivenProperties);
            if (agent == null || !agent.IsHuman) return;
            if (Soldiers.TryGet(agent.Index, out Soldier soldier) && ReferenceEquals(soldier.Agent, agent)) Weaken(soldier.Body, agentDrivenProperties);
            try { Shoot(agent, agentDrivenProperties); }
            catch (Exception e) { HitLog.Error(e); }
            if (Tuning.CombatAims)
            {
                try { Aim(agent, agentDrivenProperties, soldier != null && ReferenceEquals(soldier.Agent, agent) ? soldier.Body.ArmStrength : 1f); }
                catch (Exception e) { HitLog.Error(e); }
            }
            try { if (Hooks.Pace?.Invoke(agent.Index) is Pace pace) Quicken(agent, pace, agentDrivenProperties); }
            catch (Exception e) { HitLog.Error(e); }
        }

        private static void Weaken(BodyState body, AgentDrivenProperties agentDrivenProperties)
        {
            float arm = body.ArmStrength, leg = body.LegStrength;
            if (arm < 1f)
            {
                agentDrivenProperties.SwingSpeedMultiplier *= arm;
                agentDrivenProperties.ThrustOrRangedReadySpeedMultiplier *= arm;
                agentDrivenProperties.HandlingMultiplier *= arm;
                agentDrivenProperties.ReloadSpeed *= arm;
                agentDrivenProperties.WeaponInaccuracy /= arm;
            }
            if (leg < 1f)
            {
                agentDrivenProperties.MaxSpeedMultiplier *= leg;
                agentDrivenProperties.CombatMaxSpeedMultiplier *= leg;
            }
        }

        /// <summary>
        /// A bow too strong for him, a crossbow that is slow to span. The model below sets these speeds anew each time, so nothing adds up. The
        /// engine uses the arrow's speed for thrown weapons as well, hence only with a bow or crossbow in hand.
        /// </summary>
        private void Shoot(Agent agent, AgentDrivenProperties stats)
        {
            if (Hooks.RangedPace == null || agent.Equipment == null) return;
            MissionWeapon held = agent.WieldedWeapon;
            WeaponComponentData usage = held.IsEmpty ? null : held.CurrentUsageItem;
            if (usage == null || usage.WeaponClass != WeaponClass.Bow && usage.WeaponClass != WeaponClass.Crossbow) return;
            ShotSpeeds? told = Hooks.RangedPace(agent.Index, held.Item.StringId, held.CurrentUsageIndex, BaseModel.GetEffectiveSkillForWeapon(agent, usage));
            if (usage.WeaponClass == WeaponClass.Bow)
            {
                if (told.HasValue) Paced[agent.Index] = agent; else Paced.TryRemove(agent.Index, out _);
            }
            if (!(told is ShotSpeeds speeds)) return;
            stats.MissileSpeedMultiplier *= speeds.Arrow;
            stats.ThrustOrRangedReadySpeedMultiplier *= speeds.Draw;
            stats.ReloadSpeed *= speeds.Reload;
        }

        /// <summary>
        /// Archers whose last bow has a speed from Gear. A hit names the arrow, not the bow, and by then he may hold his sword or be dead, so this
        /// is kept until the battle ends.
        /// </summary>
        private static readonly ConcurrentDictionary<int, Agent> Paced = new ConcurrentDictionary<int, Agent>();

        /// <summary>
        /// Without the game's flat rise of damage with skill: skill already gives better angles, gaps and timing. By the weapon's own skill, so it
        /// is right with and without the Skills module. Perks and everything else in the game's factor stay.
        /// </summary>
        public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon)
        {
            float game = BaseModel.GetWeaponDamageMultiplier(agent, weapon), ours = WithoutSkill(game, agent, weapon);
            HitLog.Factor(game, ours);
            return ours;
        }

        private static float WithoutSkill(float game, Agent agent, WeaponComponentData weapon)
        {
            if (agent == null || weapon == null) return game;
            try
            {
                SkillObject skill = weapon.RelevantSkill;
                float perPoint = SkillForce(agent, skill);
                return perPoint == 0f ? game : HitRules.WithoutSkillBonus(game, perPoint, MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkill(agent, skill));
            }
            catch (Exception e) { HitLog.Error(e); return game; }
        }

        /// <summary>What the game adds for each point of this skill and we take out; 0 = nothing. Crossbows have no such rise.</summary>
        private static float SkillForce(Agent agent, SkillObject skill)
        {
            if (skill == null) return 0f;
            // A bow's goes when the arrow's speed already says what he makes of it, and only then.
            if (skill == DefaultSkills.Bow) return Paced.TryGetValue(agent.Index, out Agent archer) && ReferenceEquals(archer, agent) ? Tuning.GameBowPerSkill : 0f;
            if (Tuning.GameSkillForce) return 0f;
            return skill == DefaultSkills.OneHanded ? Tuning.GameOneHandedPerSkill : skill == DefaultSkills.TwoHanded ? Tuning.GameTwoHandedPerSkill
                : skill == DefaultSkills.Polearm ? Tuning.GamePolearmPerSkill : skill == DefaultSkills.Throwing ? Tuning.GameThrowingPerSkill : 0f;
        }

        internal static void ForgetAll() => Paced.Clear();

        /// <summary>Combat's spread for the bow, crossbow or thrown weapon in his hand, or null when the game's own aim stands.</summary>
        private static float? Spread(Agent agent, out WeaponComponentData usage)
        {
            usage = null;
            if (Hooks.Aim == null || agent.Equipment == null || !Tuning.CombatAimsSoldiers && !Soldiers.IsPlayer(agent)) return null;
            MissionWeapon held = agent.WieldedWeapon;
            if (held.IsEmpty || held.CurrentUsageItem == null || !held.CurrentUsageItem.IsRangedWeapon) return null;
            usage = held.CurrentUsageItem;
            return Archery.Believed(Hooks.Aim(agent.Index));
        }

        private void Aim(Agent agent, AgentDrivenProperties stats, float arm)
        {
            if (!(Spread(agent, out WeaponComponentData usage) is float spread)) return;
            // Our own rise for a weak arm is in there; Combat's figure has the wound already.
            float withExtras = stats.WeaponInaccuracy * arm, plain = BaseModel.GetWeaponInaccuracy(agent, usage, BaseModel.GetEffectiveSkillForWeapon(agent, usage));
            var game = new AimStats { Inaccuracy = withExtras, MovingPenalty = stats.WeaponMaxMovementAccuracyPenalty, UnsteadyPenalty = stats.WeaponMaxUnsteadyAccuracyPenalty, TurningPenalty = stats.WeaponRotationalAccuracyPenaltyInRadians };
            AimStats now = Archery.Settle(in game, spread, Archery.Extras(plain, withExtras), Soldiers.IsPlayer(agent) && spread == 0f);
            stats.WeaponInaccuracy = now.Inaccuracy;
            stats.WeaponMaxMovementAccuracyPenalty = now.MovingPenalty;
            stats.WeaponMaxUnsteadyAccuracyPenalty = now.UnsteadyPenalty;
            stats.WeaponRotationalAccuracyPenaltyInRadians = now.TurningPenalty;
        }

        /// <summary>The engine also asks for the plain figure by itself.</summary>
        public override float GetWeaponInaccuracy(Agent agent, WeaponComponentData weapon, int weaponSkill)
        {
            try { if (Tuning.CombatAims && agent != null && Spread(agent, out WeaponComponentData held) is float spread && ReferenceEquals(held, weapon)) return Archery.InaccuracyFor(spread); }
            catch (Exception e) { HitLog.Error(e); }
            return BaseModel.GetWeaponInaccuracy(agent, weapon, weaponSkill);
        }

        private static void Quicken(Agent agent, Pace pace, AgentDrivenProperties agentDrivenProperties)
        {
            agentDrivenProperties.MaxSpeedMultiplier *= pace.Move;
            agentDrivenProperties.CombatMaxSpeedMultiplier *= pace.Move;
            agentDrivenProperties.SwingSpeedMultiplier *= pace.Swing;
            agentDrivenProperties.ThrustOrRangedReadySpeedMultiplier *= pace.Swing;
            if (pace.Guard == 1f) return;
            // Combat gives the speed of what he guards with: a shield has a stat of its own, and his sword must not slow down with it.
            if (HasShield(agent)) agentDrivenProperties.OffhandWeaponDefendSpeedMultiplier *= pace.Guard;
            else agentDrivenProperties.HandlingMultiplier *= pace.Guard;
        }

        private static bool HasShield(Agent agent)
        {
            // While a soldier is being made he has no weapons yet.
            if (agent.Equipment == null) return false;
            MissionWeapon off = agent.WieldedOffhandWeapon;
            return !off.IsEmpty && off.CurrentUsageItem != null && off.CurrentUsageItem.IsShield;
        }

        public override void InitializeAgentStats(Agent agent, Equipment spawnEquipment, AgentDrivenProperties agentDrivenProperties, AgentBuildData agentBuildData)
        {
            PassOnAiLevel();
            BaseModel.InitializeAgentStats(agent, spawnEquipment, agentDrivenProperties, agentBuildData);
        }

        /// <summary>The game sets the AI level on the active model only, but the models below do the work.</summary>
        private void PassOnAiLevel()
        {
            if (AiLevel == null) return;
            float level = (float)AiLevel.GetValue(this);
            for (AgentStatCalculateModel model = BaseModel; model != null; model = Next(model)) model.SetAILevelMultiplier(level);
        }

        /// <summary>War Sails clears its model after a mission only when it is the active one, so we pass that on too.</summary>
        internal void ClearMissionState()
        {
            for (AgentStatCalculateModel model = BaseModel; model != null; model = Next(model))
                model.GetType().GetMethod("ClearMissionState", Type.EmptyTypes)?.Invoke(model, null);
        }

        private static readonly MethodInfo Below = typeof(MBGameModel<AgentStatCalculateModel>).GetProperty("BaseModel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
        private static AgentStatCalculateModel Next(AgentStatCalculateModel model) => Below?.Invoke(model, null) as AgentStatCalculateModel;

        // ---- Unchanged from here on ----

        public override void InitializeMissionEquipment(Agent agent) => BaseModel.InitializeMissionEquipment(agent);
        public override void InitializeAgentStatsAfterDeploymentFinished(Agent agent) => BaseModel.InitializeAgentStatsAfterDeploymentFinished(agent);
        public override void InitializeMissionEquipmentAfterDeploymentFinished(Agent agent) => BaseModel.InitializeMissionEquipmentAfterDeploymentFinished(agent);
        public override float GetDifficultyModifier() => BaseModel.GetDifficultyModifier();
        public override bool CanAgentRideMount(Agent agent, Agent targetMount) => BaseModel.CanAgentRideMount(agent, targetMount);
        public override bool HasHeavyArmor(Agent agent) => BaseModel.HasHeavyArmor(agent);
        public override float GetEffectiveArmorEncumbrance(Agent agent, Equipment equipment) => BaseModel.GetEffectiveArmorEncumbrance(agent, equipment);
        public override float GetEffectiveMaxHealth(Agent agent) => BaseModel.GetEffectiveMaxHealth(agent);
        public override float GetEnvironmentSpeedFactor(Agent agent) => BaseModel.GetEnvironmentSpeedFactor(agent);
        public override float GetDetachmentCostMultiplierOfAgent(Agent agent, IDetachment detachment) => BaseModel.GetDetachmentCostMultiplierOfAgent(agent, detachment);
        public override float GetInteractionDistance(Agent agent) => BaseModel.GetInteractionDistance(agent);
        public override float GetMaxCameraZoom(Agent agent) => BaseModel.GetMaxCameraZoom(agent);
        public override int GetEffectiveSkill(Agent agent, SkillObject skill) => BaseModel.GetEffectiveSkill(agent, skill);
        public override int GetEffectiveSkillForWeapon(Agent agent, WeaponComponentData weapon) => BaseModel.GetEffectiveSkillForWeapon(agent, weapon);
        public override float GetEquipmentStealthBonus(Agent agent) => BaseModel.GetEquipmentStealthBonus(agent);
        public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon) => BaseModel.GetSneakAttackMultiplier(agent, weapon);
        public override float GetKnockBackResistance(Agent agent) => BaseModel.GetKnockBackResistance(agent);
        public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid) => BaseModel.GetKnockDownResistance(agent, strikeType);
        public override float GetDismountResistance(Agent agent) => BaseModel.GetDismountResistance(agent);
        public override float GetBreatheHoldMaxDuration(Agent agent, float baseBreatheHoldMaxDuration) => BaseModel.GetBreatheHoldMaxDuration(agent, baseBreatheHoldMaxDuration);
        public override string GetMissionDebugInfoForAgent(Agent agent) => BaseModel.GetMissionDebugInfoForAgent(agent);
    }
}
