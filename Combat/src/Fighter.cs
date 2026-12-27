using System;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>Reads what the rules need from a soldier in the game.</summary>
    public static class Fighter
    {
        /// <summary>The channel on which the engine plays swings and guards; the other one moves the legs.</summary>
        public const int UpperBody = 1;

        /// <summary>Null: nothing in his hand, or nobody there. The player's man is gone from one moment to the next when he dies.</summary>
        public static WeaponComponentData WeaponOf(Agent agent)
        {
            if (agent?.Equipment == null) return null;
            MissionWeapon weapon = agent.WieldedWeapon;
            return weapon.IsEmpty ? null : weapon.CurrentUsageItem;
        }

        /// <summary>Bare hands count as melee; nobody has no hands.</summary>
        public static bool HasMeleeInHand(Agent agent)
        {
            if (agent?.Equipment == null) return false;
            WeaponComponentData weapon = WeaponOf(agent);
            return weapon == null || weapon.IsMeleeWeapon;
        }

        public static bool HasRangedInHand(Agent agent)
        {
            WeaponComponentData weapon = WeaponOf(agent);
            return weapon != null && weapon.IsRangedWeapon;
        }

        public static Shot? ShotOf(WeaponComponentData usage)
        {
            if (usage == null || !usage.IsRangedWeapon) return null;
            if (usage.IsCrossBow || usage.WeaponClass == WeaponClass.Crossbow) return Shot.Crossbow;
            if (usage.IsBow || usage.WeaponClass == WeaponClass.Bow) return Shot.Bow;
            return Shot.Thrown;
        }

        /// <summary>An unloaded or currently reloading crossbow: reloading is allowed outside the shooting stance.</summary>
        public static bool CrossbowNeedsReload(Agent agent)
        {
            MissionWeapon held = agent.WieldedWeapon;
            WeaponComponentData usage = held.IsEmpty ? null : held.CurrentUsageItem;
            if (usage == null || !(usage.IsCrossBow || usage.WeaponClass == WeaponClass.Crossbow)) return false;
            return held.IsReloading || held.ReloadPhase < held.ReloadPhaseCount || agent.GetCurrentActionType(UpperBody) == Agent.ActionCodeType.Reload;
        }

        public static Swing SwingOf(Agent agent)
        {
            switch (agent.GetCurrentActionType(UpperBody))
            {
                case Agent.ActionCodeType.ReadyMelee: return Swing.Ready;
                case Agent.ActionCodeType.ReleaseMelee: return Swing.Release;
                default: return Swing.None;
            }
        }

        /// <summary>Asks the engine whether this weapon's "down" attack is a thrust. Axes, two-handed maces and fists have none.</summary>
        public static bool CanStab(Agent agent) => IsStab(agent, Agent.UsageDirection.AttackDown);

        /// <summary>Whether his attack from this side is a thrust. Weapons that only stab also do so from above.</summary>
        public static bool IsStab(Agent agent, Agent.UsageDirection attack)
        {
            WeaponComponentData weapon = WeaponOf(agent);
            if (weapon == null || string.IsNullOrEmpty(weapon.ItemUsage)) return false;
            MissionWeapon off = agent.WieldedOffhandWeapon;
            string offUsage = off.IsEmpty ? null : off.CurrentUsageItem?.ItemUsage;
            int offIndex = string.IsNullOrEmpty(offUsage) ? -1 : MBItem.GetItemUsageIndex(offUsage);
            return MBItem.GetItemUsageStrikeType(weapon.ItemUsage, (int)attack, agent.HasMount, offIndex,
                agent.GetIsLeftStance(), agent.IsLookDirectionLow) == (int)StrikeType.Thrust;
        }

        /// <summary>He could bash: on foot, with a weapon that can hold a guard. A dagger held backwards has no bash in the game's data.</summary>
        public static bool CanBash(Agent agent) => agent.MountAgent == null && WeaponOf(agent) != null && GuardOf(agent).HasGuard;

        public static bool Attacks(Agent agent)
        {
            Agent.ActionStage stage = agent.GetCurrentActionStage(UpperBody);
            return stage == Agent.ActionStage.AttackReady || stage == Agent.ActionStage.AttackQuickReady || stage == Agent.ActionStage.AttackRelease;
        }

        public static bool HasShield(Agent agent)
        {
            if (agent?.Equipment == null) return false;
            MissionWeapon off = agent.WieldedOffhandWeapon;
            return !off.IsEmpty && off.CurrentUsageItem != null && off.CurrentUsageItem.IsShield;
        }

        /// <summary>The part of his breath that comes back: less while he holds a shield up.</summary>
        public static float ShieldRest(Agent agent)
        {
            if (!Features.ShortBlocks || !HasShield(agent)) return 1f;
            Agent.ActionStage stage = agent.GetCurrentActionStage(UpperBody);
            return stage == Agent.ActionStage.Defend || stage == Agent.ActionStage.DefendParry ? Choices.ShieldRecovers : 1f;
        }

        /// <summary>Where the player wants to go, in his own frame: x to the right, y forward. The game may use either way to say it.</summary>
        public static Vec2 MoveInput(Agent agent)
        {
            Vec2 input = agent.MovementInputVector;
            if (input.Length > 0.1f) return input;
            Agent.MovementControlFlag flags = agent.MovementFlags;
            float Axis(Agent.MovementControlFlag plus, Agent.MovementControlFlag minus) => ((flags & plus) != 0 ? 1f : 0f) - ((flags & minus) != 0 ? 1f : 0f);
            return new Vec2(Axis(Agent.MovementControlFlag.StrafeRight, Agent.MovementControlFlag.StrafeLeft), Axis(Agent.MovementControlFlag.Forward, Agent.MovementControlFlag.Backward));
        }

        /// <summary>What an agent guards with: the shield when he has one, else the weapon in his main hand.</summary>
        public static Weapon GuardOf(Agent agent)
        {
            if (HasShield(agent)) return Describe(agent.WieldedOffhandWeapon, agent.WieldedOffhandWeapon.CurrentUsageItem);
            return Describe(agent.WieldedWeapon, WeaponOf(agent));
        }

        public static Weapon Describe(MissionWeapon item, WeaponComponentData usage)
        {
            if (item.IsEmpty || usage == null) return new Weapon(0.5f, 0.3f, 0f, hasGuard: false);
            float length = Math.Max(0.1f, usage.WeaponLength / 100f);
            bool guard = usage.IsShield || (usage.IsMeleeWeapon && (usage.WeaponFlags & WeaponFlags.HeldBackwards) == 0);
            // The centre of mass is in metres from the grip.
            // One piece: the game's own GetWeight counts a whole stack of javelins.
            return new Weapon(item.Item.Weight, length, Blocking.Clamp01(usage.CenterOfMass / length),
                twoHanded: usage.IsTwoHanded, shield: usage.IsShield, hasGuard: guard, head: !usage.IsShield && HeadAtEnd(item.Item, usage, length));
        }

        private static bool HeadAtEnd(ItemObject item, WeaponComponentData usage, float length)
        {
            WeaponDesignElement[] pieces = item.WeaponDesign?.UsedPieces;
            WeaponDesignElement blade = pieces != null && pieces.Length > (int)CraftingPiece.PieceTypes.Blade ? pieces[(int)CraftingPiece.PieceTypes.Blade] : null;
            float edgeFrom = blade != null && blade.IsValid && blade.ScaledBladeLength > 0f ? Math.Max(0f, length - blade.ScaledBladeLength) : float.NaN;
            return OneSwing.HeadAtEnd(length, edgeFrom, usage.CenterOfMass / length, usage.SwingDamageType != DamageTypes.Invalid);
        }

        /// <summary>A lance under the arm or a braced spear: it is held out and never swung.</summary>
        public static bool Couches(Agent agent)
        {
            if (agent.IsDoingPassiveAttack) return true;
            string usage = WeaponOf(agent)?.ItemUsage;
            return !string.IsNullOrEmpty(usage) && Passive.GetOrAdd(usage, u => MBItem.GetItemIsPassiveUsage(u));
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Passive = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();

        /// <summary>
        /// Speed on impact, m/s: the weapon's speed stats, how far the swing has come, where along the weapon it landed, and how fast
        /// the two are closing in. Unlike the engine, which counts any relative speed in full, stepping back makes the blow softer.
        /// </summary>
        /// <summary>
        /// The engine's figure for how fast he strikes, without what we make it faster by: swings that only take less time must not wear a guard down sooner. A tired man's blow
        /// loses its whole strength here, though his swing slows down less. What Damage takes off for a wounded arm stays in it.
        /// </summary>
        private static float Plain(Agent man, float engine) => !Exertion.TryGetPace(man.Index, out Pace pace) || !Hooks.DamageIsThere || !(pace.Swing > 0f) ? engine : engine / pace.Swing * Men.StrengthOf(man);

        public static float ImpactSpeed(Agent attacker, Agent defender, MissionWeapon item, WeaponComponentData usage, bool thrust, float progress, float contact)
        {
            Vec3 to = defender.Position - attacker.Position;
            to.Normalize();
            float closing = Vec3.DotProduct(attacker.Velocity - defender.Velocity, to);
            if (item.IsEmpty || usage == null) return Math.Max(0f, 5f * progress + closing);
            if (thrust)
                return Math.Max(0f, item.GetModifiedThrustSpeedForCurrentUsage() / Tuning.ThrustStatPerMetre
                    * attacker.AgentDrivenProperties.ThrustOrRangedReadySpeedMultiplier * progress + closing);
            float length = Math.Max(0.1f, usage.GetRealWeaponLength());
            float reach = Tuning.SwingArm + Math.Max(0f, Math.Min(length, Tuning.SwingContactOffset + contact));
            return Math.Max(0f, item.GetModifiedSwingSpeedForCurrentUsage() / Tuning.SwingStatPerRadian
                * Plain(attacker, attacker.AgentDrivenProperties.SwingSpeedMultiplier) * progress * reach + closing);
        }

        /// <summary>Speed of a full blow against a man who stands still, landing where weapons usually do.</summary>
        public static float UsualSpeed(Agent man, bool thrust)
        {
            MissionWeapon item = man.WieldedWeapon;
            WeaponComponentData usage = WeaponOf(man);
            if (item.IsEmpty || usage == null) return 5f;
            if (thrust) return item.GetModifiedThrustSpeedForCurrentUsage() / Tuning.ThrustStatPerMetre * Plain(man, man.AgentDrivenProperties.ThrustOrRangedReadySpeedMultiplier);
            return item.GetModifiedSwingSpeedForCurrentUsage() / Tuning.SwingStatPerRadian * Plain(man, man.AgentDrivenProperties.SwingSpeedMultiplier)
                * (Tuning.SwingArm + 0.78f * Math.Max(0.1f, usage.GetRealWeaponLength()));
        }

        public static float BlowCost(Agent man, bool stab) => Swings.Cost(Describe(man.WieldedWeapon, WeaponOf(man)), stab);

        public static float AthleticsOf(Agent agent) => MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkill(agent, DefaultSkills.Athletics);

        public static float RidingOf(Agent agent) => Blocking.Clamp01(MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkill(agent, DefaultSkills.Riding) / 300f);

        public static float SkillOf(Agent agent, WeaponComponentData usage) =>
            usage == null ? 0f : MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkillForWeapon(agent, usage);
    }
}
