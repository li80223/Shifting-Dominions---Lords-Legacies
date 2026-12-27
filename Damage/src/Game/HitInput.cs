using System;
using System.Collections.Generic;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>
    /// Turns the game's hit into a Strike. The game works a hit out in one go on one thread: adjusted armour first (which
    /// carries all the details), then the raw damage with that armour, then the raw damage without armour.
    /// </summary>
    internal static class HitInput
    {
        [ThreadStatic] private static Soldier _victim;
        [ThreadStatic] private static Strike _strike;
        [ThreadStatic] private static Contact? _contact;
        [ThreadStatic] private static float _joulesPerMagnitude, _strength, _boneFactor, _whole, _breath;
        [ThreadStatic] private static bool _shieldOnBack, _byHand;
        [ThreadStatic] private static Random _random;
        [ThreadStatic] private static HitRecord _record;

        private static float Roll() => (float)(_random ?? (_random = new Random(Environment.TickCount ^ System.Threading.Thread.CurrentThread.ManagedThreadId))).NextDouble();

        internal static void Forget() => _victim = null;

        /// <summary>Remembers the hit if our rules cover it: a weapon or missile that reaches a person's body.</summary>
        internal static void Begin(in AttackInformation attack, in AttackCollisionData hit, float baseArmour, float adjustedArmour, WeaponComponentData usage)
        {
            _victim = null;
            _record = null;
            Soldier victim = attack.IsVictimAgentHuman ? Soldiers.Of(attack.VictimAgent) : null;
            if (victim == null) { HitLog.ForgetForce(); return; }
            victim.Pending = null;
            victim.LastBlow = null;
            if (InjuryLogic.AlreadyDealt(attack.AttackerAgent, attack.VictimAgent, in hit))
            {
                // It did nothing, and armour didn't stop it either: Combat isn't to take it for a blow that bounced off.
                victim.LastBlow = new LandedBlow(attack.AttackerAgent.Index, Mission.Current?.CurrentTime ?? 0f, new HitResult());
                HitLog.ForgetForce();
                return;
            }
            // Kicks, bashes, fists, horse charges and falls keep the game's own damage.
            if (usage == null || attack.AttackerWeapon.IsEmpty || hit.IsAlternativeAttack || hit.IsHorseCharge || hit.IsFallDamage
                || hit.AttackBlockedWithShield || !TryPart(hit.VictimHitBodyPart, out BodyPart part)) { HitLog.ForgetForce(); return; }

            ItemObject item = attack.AttackerWeapon.Item;
            // A missile's "slot" is the number of the missile, and the man may hold something else by now.
            bool inHand = !hit.IsMissile && attack.AttackerAgent != null && hit.AffectorWeaponSlotOrMissileIndex >= 0;
            Weapon weapon = Weapons.Of(item, usage, attack.AttackerWeapon.CurrentUsageIndex, inHand ? attack.AttackerAgent.Index : -1, inHand ? hit.AffectorWeaponSlotOrMissileIndex : -1);
            var kind = (DamageKind)Math.Max(0, Math.Min(2, hit.DamageType));
            var strike = new Strike { Part = part, Kind = kind, Thrust = !hit.IsMissile && hit.StrikeType == (int)StrikeType.Thrust };

            float factor, stabShare = 1f;
            if (hit.IsMissile)
            {
                factor = Tuning.GoodPointFactor;
                _joulesPerMagnitude = Tuning.JoulesPerMissileDamage;
                strike.MassKg = weapon.WeightKg;
            }
            else if (strike.Thrust)
            {
                factor = usage.ThrustDamageFactor;
                _joulesPerMagnitude = 1f / (Math.Max(0.1f, factor) * Tuning.ThrustMagnitudePerJoule);
                strike.MassKg = weapon.WeightKg + (attack.IsAttackerAgentDoingPassiveAttack ? Tuning.CouchedKg : Tuning.ArmKg);
                if (!attack.IsAttackerAgentDoingPassiveAttack) _joulesPerMagnitude *= stabShare = weapon.StabShare(usage.IsTwoHanded);
            }
            else
            {
                factor = usage.SwingDamageFactor;
                _joulesPerMagnitude = 1f / (Math.Max(0.1f, factor) * Tuning.SwingMagnitudePerJoule);
                strike.MassKg = weapon.MassBehindSwing(Math.Max(0f, Math.Min(0.93f, Weapons.Impact(in attack, in hit, usage))));
            }
            // The game already adds a missile's workmanship to its damage; for a weapon in the hand it only changes the speed.
            strike.Sharpness = hit.IsMissile && kind != DamageKind.Blunt ? 0.5f + 0.5f * weapon.Condition : weapon.Sharpness(kind, factor, Weapons.Made(attack.AttackerWeapon.ItemModifier));
            // The game's hit names the arrow itself, not the bow it came from.
            if (hit.IsMissile && Hooks.Arrow?.Invoke(item.StringId) is ArrowPoint point) strike = strike.With(point);

            Agent attacker = attack.AttackerAgent;
            if (attacker != null && attacker.IsHuman) strike.Skill = SkillOf(attacker, usage);
            strike.Toughness = ToughnessOf(attack.VictimAgent);
            if (attacker != null) strike.Defence = Hooks.Defence?.Invoke(attacker.Index, attack.VictimAgent.Index) ?? Defence.Open;

            // Only blows by hand: the man's breath and the victim's readiness mean nothing to a missile or a couched lance.
            bool byHand = _byHand = !hit.IsMissile && !attack.IsAttackerAgentDoingPassiveAttack && attacker != null;
            _breath = byHand ? BreathOf(attacker.Index) : 1f;
            // The blow that beats a guard finds him already open by its own doing. The guard has turned it aside and taken its share, so it seeks gaps as
            // it always did; the opening is for the next one.
            float? open = byHand && Tuning.OpeningsDecide && strike.Defence != Defence.Overpowered ? Openings.Of(attack.VictimAgent.Index) : null;
            if (open != null) strike.GapSeek = HitRules.Opening(open, victim.Body.IsHelpless || victim.Body.RisesEarly || Behind(in attack));

            // Missiles need no room, and couched or braced lances are aimed beforehand.
            _contact = hit.IsMissile || attack.IsAttackerAgentDoingPassiveAttack ? (Contact?)null : Where(in attack, in hit, item, usage);

            // Perks of both sides reach us as armour that differs from what is worn.
            float worn = victim.PlainArmour[(int)part];
            _strength = Math.Max(0f, Math.Min(2f, (baseArmour > 0f ? adjustedArmour / baseArmour : 1f) * (worn > 0f && baseArmour > 0f ? baseArmour / worn : 1f)));
            _boneFactor = attack.DamageMultiplierOfBone > 0f ? attack.DamageMultiplierOfBone : 1f;
            _shieldOnBack = hit.CollidedWithShieldOnBack && attack.ShieldOnBack != null;
            _strike = strike;
            // Only an attack in the hand has a wind-up. Taken before the log clears the figures.
            _whole = Tuning.GameWindUpForce || hit.IsMissile || attack.IsAttackerAgentDoingPassiveAttack ? 0f : HitLog.Whole(attack.VictimAgent) * factor * SpotShare(in attack, in hit);
            _record = HitLog.Begin(in attack, in hit, _joulesPerMagnitude, hit.IsMissile ? 1f : factor, stabShare);
            if (_record != null) { _record.Force.Breath = _breath; _record.Open = open; }
            _victim = victim;
            victim.PendingAttacker = attacker?.Index ?? -1;
            victim.PendingTime = Mission.Current?.CurrentTime ?? 0f;
        }

        /// <summary>Damage for the hit begun on this thread, or null when the game should work it out.</summary>
        internal static float? Damage(DamageTypes type, float magnitude, Func<float> gameDamage)
        {
            Soldier victim = _victim;
            if (victim == null) return null;
            if (victim.Pending != null)
            {
                // Second question: what would it have done without armour? Only used to show how much was absorbed.
                _victim = null;
                return Math.Max(victim.Pending.Damage / _boneFactor, gameDamage());
            }
            Strike strike = _strike;
            // The game turns a hit with the shaft or the arm into a blunt one.
            strike.Kind = (DamageKind)(int)type;
            if (strike.Kind == DamageKind.Blunt) strike.Sharpness = 0f;
            strike.EnergyJ = Math.Max(0f, magnitude) * _joulesPerMagnitude;
            if (_whole > 0f)
            {
                float windUp = HitRules.WithoutWindUp(magnitude / _whole);
                strike.EnergyJ *= windUp;
                if (_record != null) _record.Force.WindUp = windUp;
            }
            // Once, on what reaches the body: a broken guard and the wind-up are already in the game's figure.
            strike.EnergyJ *= _breath;
            strike.Shaken = victim.Body.Shaken;
            if (strike.Thrust && _contact is Contact point) strike.ShortPoint = Reach.ShortPoint(point.LengthM);
            if (_contact is Contact contact) Reach.Settle(ref strike, in contact);
            IReadOnlyList<ArmourPiece> armour = victim.Armour[(int)strike.Part];
            if (_shieldOnBack)
            {
                var behindShield = new List<ArmourPiece> { new ArmourPiece(ArmourMaterial.Leather, Tuning.ShieldOnBack, 1f) };
                behindShield.AddRange(armour);
                armour = behindShield;
            }
            HitResult result = HitRules.Resolve(strike, armour, _strength, Roll);
            victim.Pending = result;
            if (_byHand) victim.LastBlow = new LandedBlow(victim.PendingAttacker, victim.PendingTime, result);
            HitLog.Add(_record, strike, result, _contact ?? default, _strength, victim.Armour[(int)strike.Part]);
            _record = null;
            // The game multiplies by the body part afterwards; our rules already did.
            return result.Damage / _boneFactor;
        }

        /// <summary>How strong the blow is that this man has let go, for the breath he had. 1: all of it, or nobody knows.</summary>
        internal static float BreathOf(int attacker) => HitRules.BlowStrength(Hooks.BlowStrength?.Invoke(attacker));

        private static bool Behind(in AttackInformation attack)
        {
            return Behind(attack.AttackerAgentPosition - attack.VictimAgentPosition, attack.VictimAgent);
        }

        /// <param name="toAttacker">From the victim to the man who strikes.</param>
        internal static bool Behind(Vec3 toAttacker, Agent victim)
        {
            Vec2 way = toAttacker.AsVec2, looks = victim.LookDirection.AsVec2;
            return way.Normalize() > 0.01f && looks.Normalize() > 0.01f && way.DotProduct(looks) < Tuning.BehindCosine;
        }

        /// <summary>The game's own factor for a hit with the arm or the shaft, chosen the way it does.</summary>
        private static float SpotShare(in AttackInformation attack, in AttackCollisionData hit)
        {
            bool stab = hit.StrikeType == (int)StrikeType.Thrust;
            if (MissionCombatMechanicsHelper.IsCollisionBoneDifferentThanWeaponAttachBone(in hit, attack.WeaponAttachBoneIndex))
                return ManagedParameters.Instance.GetManagedParameter(stab ? ManagedParametersEnum.ThrustHitWithArmDamageMultiplier : ManagedParametersEnum.SwingHitWithArmDamageMultiplier);
            return stab && !hit.ThrustTipHit ? ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.NonTipThrustHitDamageMultiplier) : 1f;
        }

        private static Contact Where(in AttackInformation attack, in AttackCollisionData hit, ItemObject item, WeaponComponentData usage)
        {
            float length = usage.GetRealWeaponLength();
            var where = new Contact { LengthM = length, AlongM = Weapons.Impact(in attack, in hit, usage) * length, EdgeFromM = Weapons.EdgeFrom(item, usage), Point = hit.ThrustTipHit, ReportedM = hit.CollisionDistanceOnWeapon };
            // From the saddle or up to it, height sets the angle more than distance does.
            if (!attack.DoesAttackerHaveMountAgent && !attack.DoesVictimHaveMountAgent)
            {
                where.ApartM = (attack.AttackerAgentPosition - attack.VictimAgentPosition).Length;
                where.RoomM = (hit.CollisionGlobalPosition - (attack.AttackerAgentPosition + Vec3.Up * Tuning.ShoulderM)).Length;
            }
            return where;
        }

        internal static float SkillOf(Agent agent, WeaponComponentData usage) =>
            Math.Max(0f, Math.Min(1f, MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkillForWeapon(agent, usage) / Tuning.FullSkill));
        internal static float ToughnessOf(Agent agent) =>
            Math.Max(Tuning.LeastToughness, Math.Min(Tuning.MostToughness, MissionGameModels.Current.AgentStatCalculateModel.GetKnockDownResistance(agent, StrikeType.Swing) / Tuning.AverageResistance));
        internal static HitResult Roll(in Strike strike, IReadOnlyList<ArmourPiece> armour) => HitRules.Resolve(strike, armour, 1f, Roll);

        /// <summary>The chest when the game names no part.</summary>
        internal static BodyPart PartOf(BoneBodyPartType bone) { TryPart(bone, out BodyPart part); return part; }

        internal static bool TryPart(BoneBodyPartType bone, out BodyPart part)
        {
            switch (bone)
            {
                case BoneBodyPartType.Head: part = BodyPart.Head; return true;
                case BoneBodyPartType.Neck: part = BodyPart.Neck; return true;
                case BoneBodyPartType.Chest: part = BodyPart.Chest; return true;
                case BoneBodyPartType.Abdomen: part = BodyPart.Abdomen; return true;
                case BoneBodyPartType.ShoulderLeft:
                case BoneBodyPartType.ShoulderRight: part = BodyPart.Shoulders; return true;
                case BoneBodyPartType.ArmLeft:
                case BoneBodyPartType.ArmRight: part = BodyPart.Arms; return true;
                case BoneBodyPartType.Legs: part = BodyPart.Legs; return true;
                default: part = BodyPart.Chest; return false;
            }
        }
    }

    /// <summary>A weapon's physical stats, worked out from the game's items until the Gear module provides them.</summary>
    public static class Weapons
    {
        public static Weapon Of(ItemObject item, WeaponComponentData usage, int usageIndex, int agent, int slot) =>
            Hooks.WeaponStats?.Invoke(item.StringId, usageIndex, agent, slot) ?? FromItem(item, usage);

        /// <summary>The workmanship of a piece, from the game's own modifier ("Fine", "Rusty"...). No modifier is a plain piece.</summary>
        public static Workmanship Made(ItemModifier modifier)
        {
            int made = (int)(modifier?.ItemQuality ?? ItemQuality.Common);
            return made >= (int)Workmanship.Poor && made <= (int)Workmanship.Legendary ? (Workmanship)made : Workmanship.Common;
        }

        public static bool Swings(WeaponComponentData usage) => usage.SwingDamageType != DamageTypes.Invalid && usage.SwingDamageFactor > 0f && usage.SwingSpeed > 0;
        public static bool Stabs(WeaponComponentData usage) => usage.ThrustDamageType != DamageTypes.Invalid && usage.ThrustDamageFactor > 0f && usage.ThrustSpeed > 0;

        /// <summary>A swing at full speed by a man who stands still, from the item alone.</summary>
        internal static Strike Swing(Weapon weapon, WeaponComponentData usage, Workmanship made, float skill, float at)
        {
            var kind = (DamageKind)(int)usage.SwingDamageType;
            float magnitude = CombatStatCalculator.CalculateStrikeMagnitudeForSwing(usage.SwingSpeed / 4.5454545f, at, weapon.WeightKg, weapon.LengthM, usage.TotalInertia, usage.CenterOfMass, 0f);
            return new Strike { Kind = kind, EnergyJ = magnitude / Tuning.SwingMagnitudePerJoule, MassKg = weapon.MassBehindSwing(at), Sharpness = weapon.Sharpness(kind, usage.SwingDamageFactor, made), Skill = skill, Toughness = 1f };
        }

        internal static Strike Stab(Weapon weapon, WeaponComponentData usage, Workmanship made, float skill)
        {
            var kind = (DamageKind)(int)usage.ThrustDamageType;
            float magnitude = CombatStatCalculator.CalculateStrikeMagnitudeForThrust(usage.ThrustSpeed / 11.764706f, weapon.WeightKg, 0f, false);
            return new Strike { Kind = kind, Thrust = true, EnergyJ = magnitude / Tuning.ThrustMagnitudePerJoule * weapon.StabShare(usage.IsTwoHanded), MassKg = weapon.WeightKg + Tuning.ArmKg, Sharpness = weapon.Sharpness(kind, usage.ThrustDamageFactor, made), Skill = skill, Toughness = 1f };
        }

        /// <summary>Where the hit landed, as a share of the weapon's length.</summary>
        internal static float Impact(in AttackInformation attack, in AttackCollisionData hit, WeaponComponentData usage)
        {
            float length = (usage?.GetRealWeaponLength() ?? 0f) + attack.AttackerAgentCurrentWeaponOffset.z;
            return length > 0.01f ? Math.Max(0f, Math.Min(length, Tuning.ContactOffsetM + hit.CollisionDistanceOnWeapon)) / length : 0.75f;
        }

        /// <summary>Metres from the grip to where the edge or head begins.</summary>
        public static float EdgeFrom(ItemObject item, WeaponComponentData usage)
        {
            float length = usage.GetRealWeaponLength();
            WeaponDesignElement head = item.WeaponDesign?.UsedPieces?[(int)CraftingPiece.PieceTypes.Blade];
            if (head != null && head.IsValid && head.ScaledBladeLength > 0f) return Math.Max(0f, length - head.ScaledBladeLength);
            bool blade = usage.WeaponClass == WeaponClass.Dagger || usage.WeaponClass == WeaponClass.OneHandedSword || usage.WeaponClass == WeaponClass.TwoHandedSword;
            return length * (blade ? Tuning.EdgeFromBlade : Tuning.EdgeFromShafted);
        }

        public static Weapon FromItem(ItemObject item, WeaponComponentData usage)
        {
            float length = usage.GetRealWeaponLength();
            float balance = length > 0f ? Math.Max(0f, Math.Min(1f, usage.CenterOfMass / length)) : 0.5f;
            return new Weapon(item.Weight, length, balance);
        }
    }
}
