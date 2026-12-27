using System;
using System.Collections.Generic;
using System.Reflection;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>Commits hits that really happened, and runs bleeding and helplessness while the battle goes on.</summary>
    public partial class InjuryLogic : MissionLogic
    {
        private readonly List<Soldier> _collapsed = new List<Soldier>();
        private readonly Dictionary<int, bool> _isFall = new Dictionary<int, bool>();
        private float _sinceBleed;

        public override void OnCreated() { base.OnCreated(); Soldiers.Clear(); Holds.Clear(); Once.Clear(); }

        /// <summary>The game can give a newcomer the number of a man who is gone.</summary>
        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            base.OnAgentBuild(agent, banner);
            if (agent != null) { Soldiers.Forget(agent); Holds.Forget(agent.Index); Once.Forget(agent.Index); Openings.Forget(agent.Index); }
        }

        /// <summary>Comes after the game has applied the hit, also when armour stopped all of it.</summary>
        public override void OnRegisterBlow(Agent attacker, Agent victim, WeakGameEntity realHitEntity, Blow b, ref AttackCollisionData collisionData, in MissionWeapon attackerWeapon)
        {
            try
            {
                HitLog.Landed(attacker, victim, b.InflictedDamage, (b.BlowFlag & BlowFlags.KnockDown) != 0, in collisionData);
                Saddle.Landed(attacker, victim, in b);
                if (victim == null || !victim.IsHuman || !victim.IsActive() || collisionData.AttackBlockedWithShield) return;
                if (AlreadyDealt(attacker, victim, in collisionData)) return;
                if (b.InflictedDamage <= 0 && attacker != null && IsBlow(in collisionData) && (Hooks.InHold?.Invoke(victim.Index) ?? false)) Once.Stopped(victim.Index, attacker.Index, Mission.Current?.CurrentTime ?? 0f);
                Soldier soldier = Soldiers.Of(victim);
                soldier.IsPinned();
                HitResult hit = soldier.Current(attacker);
                soldier.Pending = null;
                HitRules.Commit(hit);
                Injuries before = soldier.Body.Injuries;
                bool ours = hit != null && (hit.IsStrong || hit.Thrown);
                bool down = (b.BlowFlag & BlowFlags.KnockDown) != 0 || (ours && (b.BlowFlag & BlowFlags.CanDismount) != 0);
                float seconds = hit != null && hit.KnockDownPower > 0f ? hit.KnockDownSeconds : Tuning.GameKnockDownSeconds;
                // Falls don't finish a man who is already down.
                if (b.InflictedDamage > 0 && !collisionData.IsFallDamage && Soldiers.CanBeInjured(victim)) 
                {
                    if (down) soldier.AskChoices();
                    FallReason why = hit == null ? FallReason.Pushed : hit.Thrown || (b.BlowFlag & BlowFlags.CanDismount) != 0 ? FallReason.Thrown : FallReason.KnockedDown;
                    soldier.Body.Hit(hit, b.InflictedDamage, down, seconds, HitInput.PartOf(collisionData.VictimHitBodyPart), why);
                }
                if (hit != null && hit.Wound > 0f && attacker != null) soldier.LastWounder = (attacker.IsMount ? attacker.RiderAgent : attacker)?.Index ?? -1;
                if (soldier.Body.Phase == Phase.Unconscious) { soldier.Faint = true; _collapsed.Add(soldier); }
                Update(soldier, before);
            }
            catch (Exception e) { HitLog.Error(e); }
        }

        /// <summary>The game's last word on every melee contact, also on those that never reach our rules.</summary>
        public override void OnMeleeHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
        {
            try { HitLog.Met(attacker, victim, isCanceled, in collisionData); }
            catch (Exception e) { HitLog.Error(e); }
        }

        public override void OnMissionTick(float dt)
        {
            base.OnMissionTick(dt);
            try { Openings.Tick(Mission); }
            catch (Exception e) { HitLog.Error(e); }
            try
            {
                _sinceBleed += dt;
                bool bleed = _sinceBleed >= Tuning.BleedTickSeconds;
                foreach (KeyValuePair<int, Soldier> pair in Soldiers.Everyone)
                {
                    Soldier soldier = pair.Value;
                    if (soldier.Gone || !soldier.Agent.IsActive()) continue;
                    if (soldier.SincePush >= 0f) MakeSureHeFalls(soldier, dt);
                    Falls(soldier, dt);
                    // While nobody can be hurt (after the battle, in a conversation) nobody bleeds, but the fallen still get up.
                    if (!bleed || !Soldiers.CanBeInjured(soldier.Agent)) continue;
                    if (Bleed(soldier, _sinceBleed)) _collapsed.Add(soldier);
                }
                if (bleed) _sinceBleed = 0f;
                foreach (Soldier soldier in _collapsed) Collapse(soldier);
            }
            catch (Exception e) { HitLog.Error(e); }
            _collapsed.Clear();
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
            if (affectedAgent == null) return;
            Holds.Forget(affectedAgent.Index);
            Once.Forget(affectedAgent.Index);
            bool known = Soldiers.TryGet(affectedAgent.Index, out Soldier soldier) && ReferenceEquals(soldier.Agent, affectedAgent);
            if (affectedAgent.IsHuman) HitLog.Man(agentState.ToString().ToLowerInvariant(), affectorAgent, affectedAgent, !known ? null : soldier.Bled ? "bled" : soldier.Faint ? "knocked out" : null);
            if (!known) return;
            Injuries before = soldier.Body.Injuries;
            soldier.Gone = true;
            soldier.Body.Fall();
            try { soldier.TellWear(); } catch (Exception e) { HitLog.Error(e); }
            Soldiers.Report(soldier, before);
        }

        /// <summary>While every module still listens: once the behaviours are being removed, Gear's may be gone before ours.</summary>
        protected override void OnEndMission()
        {
            base.OnEndMission();
            TellAllWear();
        }

        private static void TellAllWear()
        {
            foreach (KeyValuePair<int, Soldier> pair in Soldiers.Everyone)
                try { pair.Value.TellWear(); } catch (Exception e) { HitLog.Error(e); }
        }

        public override void OnRemoveBehavior()
        {
            base.OnRemoveBehavior();
            TellAllWear(); // each man once, so this is only for a battle that ended some other way
            HitLog.Save();
            Soldiers.Clear();
            Holds.Clear();
            Once.Clear();
            (MissionGameModels.Current?.AgentStatCalculateModel as StatModel)?.ClearMissionState();
        }

        /// <summary>True when he has lost his last hit point.</summary>
        private bool Bleed(Soldier soldier, float seconds)
        {
            Injuries before = soldier.Body.Injuries;
            soldier.Owed += soldier.Body.Pass(seconds, false);
            // The game rounds health up to whole points, so smaller losses have to be saved up.
            int whole = (int)soldier.Owed;
            if (whole > 0)
            {
                soldier.Owed -= whole;
                if (soldier.Agent.Health - whole < 1f) return true;
                soldier.Agent.Health -= whole;
            }
            Update(soldier, before);
            return false;
        }

        private void Update(Soldier soldier, Injuries before)
        {
            Agent agent = soldier.Agent;
            Soldiers.Report(soldier, before);
            if (!agent.IsActive()) return;
            if (soldier.Body.IsHelpless != soldier.Held) SetHeld(agent, soldier, soldier.Body.IsHelpless);
            float arm = soldier.Body.ArmStrength, leg = soldier.Body.LegStrength;
            if (Math.Abs(arm - soldier.KnownArm) > 0.02f || Math.Abs(leg - soldier.KnownLeg) > 0.02f)
            {
                soldier.KnownArm = arm; soldier.KnownLeg = leg;
                agent.UpdateAgentStats();
            }
            if (agent.IsMainAgent) Tell(before, soldier.Body.Injuries, soldier.IsPinned());
        }

        /// <summary>He can neither attack nor defend, and hardly move, until he is let go.</summary>
        private void SetHeld(Agent agent, Soldier soldier, bool held)
        {
            soldier.Held = held;
            HitLog.Man(held ? "down" : "up", null, agent, held ? soldier.Body.Phase.ToString() : (soldier.Slowed ? "kept lying: " : "never lay still: ") + agent.GetCurrentAction(0).GetName());
            const AgentFlag fighting = AgentFlag.CanAttack | AgentFlag.CanDefend;
            if (held)
            {
                soldier.DownFor = 0f; soldier.Rising = false; soldier.FellBy = soldier.Body.Why; soldier.FellAt = agent.Position;
                soldier.TakenFlags = agent.GetAgentFlags() & fighting;
                agent.SetAgentFlags(agent.GetAgentFlags() & ~fighting);
                agent.SetMaximumSpeedLimit(0.1f, true);
            }
            else
            {
                agent.SetAgentFlags(agent.GetAgentFlags() | soldier.TakenFlags);
                agent.SetMaximumSpeedLimit(-1f, false);
                if (soldier.Slowed) agent.SetCurrentActionSpeed(0, 1f);
                soldier.Slowed = false;
                StartsToRise(agent, soldier);
            }
        }

        /// <summary>
        /// The game's fall and rise is one animation, so the way to keep a man down is to run it very slowly once he lies there.
        /// It worked in the test battle of 2026-12-26: 1.8 s after a throw.
        /// </summary>
        private void HoldDown(Agent agent, Soldier soldier)
        {
            if (soldier.Slowed || agent.GetCurrentActionProgress(0) < (IsFalling(agent) ? Tuning.LyingAt : soldier.Body.Choices && RiderLies(agent) ? Tuning.RiderLyingAt : float.PositiveInfinity)) return;
            agent.SetCurrentActionSpeed(0, Tuning.LyingSpeed);
            soldier.Slowed = true;
        }

        private bool IsFalling(Agent agent)
        {
            ActionIndexCache action = agent.GetCurrentAction(0);
            if (!_isFall.TryGetValue(action.Index, out bool fall))
                _isFall[action.Index] = fall = action.GetName()?.StartsWith("act_strike_fall_", StringComparison.Ordinal) == true;
            return fall;
        }

        // ---- Pushes from the Combat module ----

        private delegate void EngineBlow(Agent victim, ref Blow blow);
        /// <summary>
        /// The game's last step of a hit, which only moves the body. The steps before it take health and tell the battle about a
        /// hit; a push is neither. Null when a game update renamed it, and then we play the fall ourselves.
        /// </summary>
        private static readonly EngineBlow MoveBody = FindMoveBody();

        private static EngineBlow FindMoveBody()
        {
            MethodInfo method = typeof(Agent).GetMethod("HandleBlowAux", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Blow).MakeByRefType() }, null);
            return method == null ? null : (EngineBlow)Delegate.CreateDelegate(typeof(EngineBlow), method, false);
        }

        /// <summary>Makes a standing man fall without a wound. False, and nothing happens, when he can't fall now. Main thread only.</summary>
        public static bool TryKnockDown(int victimAgent, int byAgent, float seconds, FallReason why = FallReason.Pushed)
        {
            try
            {
                Mission mission = Mission.Current;
                // Without this behaviour nobody would let him up again.
                InjuryLogic logic = mission?.GetMissionBehavior<InjuryLogic>();
                if (logic == null) return false;
                Agent victim = mission.FindAgentWithIndex(victimAgent);
                if (victim == null || !victim.IsHuman || !victim.IsActive() || victim.MountAgent != null || victim.IsInWater() || !Soldiers.CanBeInjured(victim)) return false;
                Soldier soldier = Soldiers.Of(victim);
                Injuries before = soldier.Body.Injuries;
                if (soldier.Gone || soldier.Body.IsHelpless) return false;
                soldier.AskChoices();
                // A throw comes when the hold is over; a man who is still held is being taken to the ground.
                bool held = why == FallReason.Thrown && (Hooks.InHold?.Invoke(victimAgent) ?? false);
                if (!soldier.Body.Push(seconds, why, held)) return false;
                Agent by = byAgent >= 0 ? mission.FindAgentWithIndex(byAgent) : null;
                Topple(victim, by, soldier);
                logic.Update(soldier, before);
                logic.Show(soldier);
                return true;
            }
            catch (Exception e) { HitLog.Error(e); return false; }
        }

        private static void Topple(Agent victim, Agent by, Soldier soldier)
        {
            Vec3 facing = victim.LookDirection;
            facing.z = 0f;
            facing.Normalize();
            Vec3 push = by != null && by != victim ? victim.Position - by.Position : -facing;
            push.z = 0f;
            if (push.Normalize() < 0.01f) push = -facing;
            // The game names these after the side the push came from, except that a man pushed from the right falls to the left.
            float along = push.x * facing.x + push.y * facing.y, right = push.x * facing.y - push.y * facing.x;
            string side = Math.Abs(along) >= Math.Abs(right) ? (along < 0f ? "front" : "back") : right < 0f ? "left" : "right";
            soldier.PushedFall = "act_strike_fall_" + side + "_back_rise";
            soldier.SincePush = 0f;
            if (MoveBody == null) return;
            var blow = new Blow(by?.Index ?? -1)
            {
                DamageType = DamageTypes.Blunt,
                StrikeType = StrikeType.Swing,
                BoneIndex = victim.Monster.ThoraxLookDirectionBoneIndex,
                VictimBodyPart = BoneBodyPartType.Chest,
                GlobalPosition = victim.Position,
                BlowFlag = BlowFlags.KnockDown | BlowFlags.NoSound,
                // The engine normally never sees a hit without damage. Nobody takes this point off his health.
                InflictedDamage = 1,
                BaseMagnitude = 10f,
                Direction = push,
                SwingDirection = push,
                DamageCalculated = true
            };
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            MoveBody(victim, ref blow);
        }

        private void MakeSureHeFalls(Soldier soldier, float dt)
        {
            if (IsFalling(soldier.Agent)) { soldier.SincePush = -1f; return; }
            soldier.SincePush += dt;
            if (soldier.SincePush < Tuning.FallStartsWithin) return;
            soldier.SincePush = -1f;
            if (soldier.Body.IsHelpless) soldier.Agent.SetActionChannel(0, ActionIndexCache.Create(soldier.PushedFall), true);
        }

        // ---- Blows in a hold, from the Combat module ----

        /// <summary>The game takes the health and decides about death. Our check, which has no battle, puts something simpler here.</summary>
        public static Action<Agent, Blow, AttackCollisionData> Deliver = (victim, blow, data) => victim.RegisterBlow(blow, in data);

        private static readonly HoldCount Holds = new HoldCount();
        private static readonly HoldOnce Once = new HoldOnce();

        /// <summary>An attack of the engine's that we have already dealt in a hold a moment ago: it must do nothing more.</summary>
        internal static bool AlreadyDealt(Agent attacker, Agent victim, in AttackCollisionData hit) =>
            attacker != null && victim != null && IsBlow(in hit) && Mission.Current != null && Once.ComesLate(victim.Index, attacker.Index, Mission.Current.CurrentTime);

        /// <summary>A swing, stab or punch: no shot, kick, bash, horse or fall.</summary>
        private static bool IsBlow(in AttackCollisionData hit) => !hit.IsMissile && !hit.IsAlternativeAttack && !hit.IsHorseCharge && !hit.IsFallDamage;

        /// <summary>
        /// One blow against a man who is held, with the bare hand when that is empty. True also when his armour stopped it, or when the engine's own
        /// hit had come before and did no harm; false when nothing happened: switched off, no fitting weapon, or he can't be hurt. The engine sees only the result. Perks and the difficulty setting don't count in it yet.
        /// Main thread only. Not yet tried in the game.
        /// </summary>
        public static bool TryHoldHit(int victimAgent, int attackerAgent, BodyPart part, bool face, bool swing)
        {
            if (!Tuning.HoldHits) return false;
            try
            {
                Mission mission = Mission.Current;
                InjuryLogic logic = mission?.GetMissionBehavior<InjuryLogic>();
                Agent victim = logic == null ? null : mission.FindAgentWithIndex(victimAgent), attacker = logic == null ? null : mission.FindAgentWithIndex(attackerAgent);
                if (victim == null || attacker == null || victim == attacker || !victim.IsHuman || !victim.IsActive() || !attacker.IsHuman || !attacker.IsActive() || !Soldiers.CanBeInjured(victim)) return false;
                Soldier soldier = Soldiers.Of(victim);
                if (soldier.Gone) return false;
                MissionWeapon held = attacker.WieldedWeapon;
                Strike strike;
                if (held.IsEmpty) { if (!swing) return false; strike = Hold.Punch(part); }
                else if (!Blow(attacker, held, part, face, swing, victimAgent, (victim.Position - attacker.Position).AsVec2.Length, mission.CurrentTime, out strike)) return false;
                if (Once.WasStopped(victimAgent, attackerAgent, mission.CurrentTime)) return true;
                Once.Dealt(victimAgent, attackerAgent, mission.CurrentTime);
                strike.Toughness = HitInput.ToughnessOf(victim);
                strike.Shaken = soldier.Body.Shaken;
                // Combat settles it anew for each blow in a hold.
                strike.EnergyJ *= HitInput.BreathOf(attackerAgent);
                HitResult hit = HitInput.Roll(in strike, soldier.Armour[(int)part]);
                HitRules.Commit(hit);
                int damage = (int)Math.Round(hit.Damage);
                if (damage > 0) logic.Strike(soldier, attacker, hit, damage);
                return true;
            }
            catch (Exception e) { HitLog.Error(e); return false; }
        }

        /// <summary>The first way of using his weapon that can do this here.</summary>
        private static bool Blow(Agent attacker, MissionWeapon held, BodyPart part, bool face, bool swing, int victim, float gap, float time, out Strike strike)
        {
            for (int i = -1; i < held.WeaponsCount; i++)
            {
                int index = i < 0 ? held.CurrentUsageIndex : i;
                WeaponComponentData usage = held.GetWeaponComponentDataForUsage(index);
                if (usage == null || !usage.IsMeleeWeapon || !(swing ? Weapons.Swings(usage) : Weapons.Stabs(usage))) continue;
                Weapon weapon = Weapons.Of(held.Item, usage, index, attacker.Index, (int)attacker.GetPrimaryWieldedItemIndex());
                Workmanship made = Weapons.Made(held.ItemModifier);
                float skill = HitInput.SkillOf(attacker, usage), length = usage.GetRealWeaponLength();
                if (swing) return Hold.TrySwing(Weapons.Swing(weapon, usage, made, skill, Hold.SwingSpot(length, gap)), length, Weapons.EdgeFrom(held.Item, usage), part, out strike, gap);
                if (length > Hold.LongestStab(gap)) continue;
                return Hold.TryStab(Weapons.Stab(weapon, usage, made, skill), length, part, face, Holds.Next(victim, attacker.Index, time), out strike, gap);
            }
            strike = default;
            return false;
        }

        private void Strike(Soldier soldier, Agent attacker, HitResult hit, int damage)
        {
            Agent victim = soldier.Agent;
            Injuries before = soldier.Body.Injuries;
            bool down = !soldier.Body.IsSteady && (hit.KnockDownPower >= 1f || soldier.Body.RisesEarly && hit.Staggers), pinned = soldier.IsPinned();
            if (hit.Wound > 0f) soldier.LastWounder = attacker.Index;
            bool finishes = soldier.Body.WouldKnockOut(damage, hit.Part, hit.IsStrong);
            if (finishes) soldier.Faint = true;
            BoneBodyPartType part = hit.Part == BodyPart.Head ? BoneBodyPartType.Head : hit.Part == BodyPart.Neck ? BoneBodyPartType.Neck : hit.Part == BodyPart.Abdomen ? BoneBodyPartType.Abdomen
                : hit.Part == BodyPart.Arms ? BoneBodyPartType.ArmRight : BoneBodyPartType.Chest;
            Vec3 way = victim.Position - attacker.Position;
            if (way.Normalize() < 0.01f) way = attacker.LookDirection;
            var blow = new Blow(attacker.Index)
            {
                DamageType = (DamageTypes)(int)hit.Kind,
                StrikeType = StrikeType.Swing,
                BoneIndex = hit.Part == BodyPart.Head || hit.Part == BodyPart.Neck ? victim.Monster.HeadLookDirectionBoneIndex : victim.Monster.ThoraxLookDirectionBoneIndex,
                VictimBodyPart = part,
                GlobalPosition = victim.Position,
                BlowFlag = BlowFlags.NoSound | (down ? BlowFlags.KnockDown : pinned ? BlowFlags.ShrugOff : BlowFlags.None),
                InflictedDamage = finishes ? (int)Math.Ceiling(victim.Health) + 1 : damage,
                BaseMagnitude = 10f,
                Direction = way,
                SwingDirection = way,
                DamageCalculated = true
            };
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            AttackCollisionData data = Contact(victim, in blow, blow.BoneIndex, part);
            Deliver(victim, blow, data);
            // The game tells nobody about a blow that comes this way, so the injuries are ours to add.
            if (soldier.Gone || !victim.IsActive()) return;
            if (down) soldier.AskChoices();
            soldier.Body.Hit(hit, damage, down, hit.KnockDownSeconds);
            if (soldier.Body.Phase == Phase.Unconscious) { soldier.Faint = true; Collapse(soldier); }
            Update(soldier, before);
        }

        private static AttackCollisionData Contact(Agent agent, in Blow blow, sbyte bone, BoneBodyPartType part) =>
            AttackCollisionData.GetAttackCollisionDataForDebugPurpose(false, false, false, true, false, false, false, false, false, false, false, false,
                CombatCollisionResult.StrikeAgent, -1, (int)StrikeType.Swing, (int)blow.DamageType, bone, part, agent.Monster.MainHandItemBoneIndex,
                Agent.UsageDirection.AttackLeft, -1, CombatHitResultFlags.NormalHit, 0.5f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, Vec3.Up, blow.Direction, blow.GlobalPosition,
                Vec3.Zero, Vec3.Zero, agent.Velocity, Vec3.Up);

        private void Collapse(Soldier soldier)
        {
            Agent agent = soldier.Agent;
            if (soldier.Gone || !agent.IsActive()) return;
            // Already set when an injury knocked him out; otherwise he bled out.
            if (!soldier.Faint) { soldier.Faint = soldier.Body.Collapse(); soldier.Bled = true; }
            Agent wounder = soldier.LastWounder >= 0 ? Mission.FindAgentWithIndex(soldier.LastWounder) : null;
            sbyte bone = agent.Monster.HeadLookDirectionBoneIndex;
            var blow = new Blow(wounder?.Index ?? agent.Index)
            {
                DamageType = soldier.Faint ? DamageTypes.Blunt : DamageTypes.Cut,
                BoneIndex = bone,
                VictimBodyPart = BoneBodyPartType.Chest,
                GlobalPosition = agent.Position,
                BlowFlag = BlowFlags.NoSound,
                InflictedDamage = (int)Math.Ceiling(agent.Health) + 1,
                BaseMagnitude = 10f,
                Direction = agent.LookDirection,
                SwingDirection = agent.LookDirection,
                DamageCalculated = true
            };
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            AttackCollisionData data = Contact(agent, in blow, bone, BoneBodyPartType.Chest);
            agent.RegisterBlow(blow, in data);
        }

        private static void Tell(Injuries before, Injuries after, bool pinned)
        {
            Injuries gained = after & ~before;
            if (gained == 0) return;
            string text = (gained & Injuries.Unconscious) != 0 ? "You are knocked out" : (gained & Injuries.Internal) != 0 ? "You are hurt inside and can barely fight"
                : (gained & Injuries.KnockedDown) != 0 ? pinned ? "You are held down: a strong blow will knock you out" : "You are knocked down: another hit will knock you out" : (gained & Injuries.WeakArm) != 0 ? "Your arm is wounded"
                : (gained & Injuries.WeakLeg) != 0 ? "Your leg is wounded" : "You are bleeding";
            InformationManager.DisplayMessage(new InformationMessage(text, Color.FromUint(0xFFE08060)));
        }
    }
}
