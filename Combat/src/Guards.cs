using System;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Decides whether a guard holds, for every soldier, and remembers the answer for Damage while the attack lasts. With F11
    /// at Off it changes and tells nothing; it only shows the player what our rules would have decided.
    /// The engine calls this from several threads at once.
    /// </summary>
    public static class Guards
    {
        private static readonly HitLedger Ledger = new HitLedger();

        /// <summary>The engine's own answer to "how fast is the weapon at this point of the swing", from 0 to 1.</summary>
        private static Func<float, StrikeType, Agent.UsageDirection, float> _speedAt;
        private static AccessTools.StructFieldRef<AttackCollisionData, int> _result;
        private static readonly BlockCount Count = new BlockCount();
        private static int _failed;

        public static void Apply(Harmony harmony)
        {
            var method = AccessTools.Method(typeof(MissionCombatMechanicsHelper), "GetDefendCollisionResults")
                ?? throw new MissingMethodException("MissionCombatMechanicsHelper", "GetDefendCollisionResults");
            var speedAt = AccessTools.Method(typeof(MissionCombatMechanicsHelper), "SpeedGraphFunction")
                ?? throw new MissingMethodException("MissionCombatMechanicsHelper", "SpeedGraphFunction");
            _speedAt = AccessTools.MethodDelegate<Func<float, StrikeType, Agent.UsageDirection, float>>(speedAt);
            _result = AccessTools.StructFieldRefAccess<AttackCollisionData, int>("_collisionResult");
            var hit = AccessTools.Method(typeof(Mission), "MeleeHitCallback") ?? throw new MissingMethodException("Mission", "MeleeHitCallback");
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(Guards), nameof(AfterDefend)));
            harmony.Patch(hit, prefix: new HarmonyMethod(typeof(Guards), nameof(BeforeHit)));
        }

        // ---- For other modules ----

        /// <summary>How the attack now landing was met. False when we left it to the game. Safe on any thread.</summary>
        public static bool TryGet(int attacker, int victim, out Defence defence, out float strain)
        {
            if (Features.Blocks) return Ledger.TryGet(attacker, victim, Now, out defence, out strain);
            defence = Defence.Open;
            strain = 0f;
            return false;
        }

        /// <summary>His wounds and his exhaustion, as far as his guard feels them.</summary>
        public static float FitnessOf(Agent agent) => Hooks.FitnessOf(agent.Index) * (agent.IsMainAgent ? Exertion.GuardFactor : Exhaustion.Guard(Men.TiredOf(agent)));

        // ---- Housekeeping, main thread ----

        public static void Tick(Mission mission) => Ledger.Sweep(mission.CurrentTime, index =>
        {
            Agent attacker = mission.FindAgentWithIndex(index);
            return attacker != null && attacker.IsActive() && attacker.GetCurrentActionStage(Fighter.UpperBody) == Agent.ActionStage.AttackRelease;
        });

        /// <summary>
        /// A stab reached the player's body. If he swept in time, the engine never saw his guard, and our rule had no say:
        /// that would mean a sweep needs another way.
        /// </summary>
        public static void Landed(Agent attacker, Agent victim, StrikeType strikeType, Agent.UsageDirection direction)
        {
            if (attacker != null && victim != null && victim.IsMainAgent && PlayerControls.TimedParry && !Ledger.TryGet(attacker.Index, victim.Index, Now, out _, out _))
                TestLog.Write("a blow reached you: " + strikeType + " " + direction + " by " + attacker.Index + "; " + GuardDirection.State());
            if (!Features.Stabs || strikeType != StrikeType.Thrust || victim != null && TimedBlocks.For(victim) || attacker == null || victim == null || !victim.IsMainAgent) return;
            float now = Now;
            if (Ledger.TryGet(attacker.Index, victim.Index, now, out _, out _) || !GuardMoves.TryGet(victim.Index, out GuardMove move) || Fighter.HasShield(victim)) return;
            float skill = Fighter.SkillOf(victim, Fighter.WeaponOf(victim));
            TestLog.Show("a stab hit you: " + GuardMoves.Timing(move, now, skill) + (move.TurnsStab(now, skill) ? ", BUT THE ENGINE SAW NO GUARD" : ""));
        }

        /// <summary>We have already said how this blow was met.</summary>
        public static bool Knows(Agent attacker, Agent victim) => Ledger.TryGet(attacker.Index, victim.Index, Now, out _, out _);

        public static void Forget(Agent agent) => Ledger.Forget(agent.Index);

        /// <summary>Also when F11 changes something: what was only watched must not be told as if we had decided it.</summary>
        public static void Clear() => Ledger.Clear();

        /// <summary>The battle is over.</summary>
        public static void Reset()
        {
            string count = Count.ToString();
            if (count != "") TestLog.Write(count);
            Count.Clear();
            _failed = 0;
            Clear();
        }

        private static float Now => Mission.Current?.CurrentTime ?? 0f;

        // ---- The decision ----

        /// <summary>Runs after the game and Damage's model have answered, so ours is the last word.</summary>
        private static void AfterDefend(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult, int attackerWeaponSlotIndex, StrikeType strikeType,
            Agent.UsageDirection attackDirection, float collisionDistanceOnWeapon, float attackProgress, bool attackIsParried, bool isAlternativeAttack, bool isPassiveUsageHit,
            float defenderStunPeriod, float attackerStunPeriod, ref bool crushedThrough, bool chamber)
        {
            try
            {
                if (GameNetwork.IsSessionActive || attackerAgent == null || defenderAgent == null || !attackerAgent.IsHuman || !defenderAgent.IsHuman) return;
                // The guard ended his attack: that is no miss.
                Committing.Landed(attackerAgent);
                // Kicks, bashes and couched or braced lances stay the game's business.
                if (isAlternativeAttack || isPassiveUsageHit) return;
                bool player = attackerAgent.IsMainAgent || defenderAgent.IsMainAgent;
                if (!Features.Blocks && !player) return;
                if (collisionResult != CombatCollisionResult.Blocked && collisionResult != CombatCollisionResult.Parried && collisionResult != CombatCollisionResult.ChamberBlocked) return;

                if (!Ledger.TryGet(attackerAgent.Index, defenderAgent.Index, Now, out Defence ours, out _))
                    ours = Judge(attackerAgent, defenderAgent, collisionResult, attackerWeaponSlotIndex, strikeType, attackDirection, collisionDistanceOnWeapon, attackProgress, attackerStunPeriod,
                        crushedThrough, ", engine parry " + attackIsParried + ", chamber " + chamber + ", stun attacker " + attackerStunPeriod.ToString("0.00") + " defender " + defenderStunPeriod.ToString("0.00"));
                if (Features.Blocks) crushedThrough = Blocking.Passes(ours);
            }
            catch (Exception e) { Fell(e); }
        }

        /// <summary>
        /// The other way in: the engine saw no guard and is about to hurt him. If he guards by our rules, this is a block after all: no damage, and
        /// the attacker's weapon is thrown back. The engine then plays no parry for the defender; his guard is up already.
        /// </summary>
        private static void BeforeHit(ref AttackCollisionData collisionData, Agent attacker, Agent victim)
        {
            try
            {
                if (!Features.OwnBlock || collisionData.CollisionResult != CombatCollisionResult.StrikeAgent || GameNetwork.IsSessionActive || attacker == null || victim == null
                    || !attacker.IsHuman || !victim.IsHuman || collisionData.IsAlternativeAttack || collisionData.IsMissile || collisionData.CollidedWithShieldOnBack
                    || attacker.MountAgent != null || victim.MountAgent != null || attacker.IsDoingPassiveAttack || !attacker.IsEnemyOf(victim) || !Fighter.HasMeleeInHand(victim)) return;
                // His guard is down: nothing to say.
                bool brief = TimedBlocks.For(victim);
                if (brief ? TimedBlocks.Of(victim, Now) == null : !GuardMoves.TryGet(victim.Index, out GuardMove move) || move.To == Side.None) return;
                if (Ledger.TryGet(attacker.Index, victim.Index, Now, out _, out _) || Helpless(victim)) return;
                Defence ours = Judge(attacker, victim, CombatCollisionResult.StrikeAgent, collisionData.AffectorWeaponSlotOrMissileIndex, (StrikeType)collisionData.StrikeType, collisionData.AttackDirection,
                    collisionData.CollisionDistanceOnWeapon, collisionData.AttackProgress, Tuning.StunByOurBlock, false, "");
                if (Blocking.Passes(ours)) return;
                Committing.Landed(attacker);
                _result(ref collisionData) = (int)(ours == Defence.Parried ? CombatCollisionResult.Parried : CombatCollisionResult.Blocked);
            }
            catch (Exception e) { Fell(e); }
        }

        /// <summary>Our rule failed: this blow goes as the game says. Nobody is left without a block.</summary>
        private static void Fell(Exception e)
        {
            if (System.Threading.Interlocked.Exchange(ref _failed, 1) == 0) TestLog.Error(new Exception("our block failed; for such blows the game's own block decides", e));
        }

        /// <summary>He is in the middle of his own blow, or being struck.</summary>
        private static bool Helpless(Agent man) => man.IsInBeingStruckAction || Fighter.SwingOf(man) == Swing.Release;

        /// <summary>What follows for a man with short blocks. The block was read before the verdict, so a second blow at the same moment changes nothing.</summary>
        private static void Settle(BlockRow row, ShortBlock block, Agent man, Defence met, float strain, bool broke, bool nearly, float now)
        {
            if (met == Defence.Parried) row.Parried(now);
            else if (met == Defence.Blocked)
            {
                Breath breath = man.IsMainAgent ? Exertion.ActiveBreath : Features.Exhaustion ? Men.BreathOf(man) : null;
                breath?.Contact(now);
                breath?.Regain(row.Stopped(strain, now, nearly));
            }
            else
            {
                // He tried, and it was too early, too late, too weak or the wrong side. Whoever didn't try is only struck.
                row.Stop();
                if (block != null && !block.GivenUp && !broke) Men.MissedBlock(man, now);
            }
        }

        /// <summary>Translates a contact into our rules, asks them, and does what follows. The only place where a blow meets a guard.</summary>
        private static Defence Judge(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult, int attackerWeaponSlotIndex, StrikeType strikeType,
            Agent.UsageDirection attackDirection, float collisionDistanceOnWeapon, float attackProgress, float attackerStunPeriod, bool gameCrushed, string engine)
        {
                float now = Now;
                bool player = attackerAgent.IsMainAgent || defenderAgent.IsMainAgent, gameStops = collisionResult != CombatCollisionResult.StrikeAgent && !gameCrushed;
                // The weapon that struck, which need not be the one in his main hand.
                MissionWeapon item = attackerWeaponSlotIndex >= 0 ? attackerAgent.Equipment[attackerWeaponSlotIndex] : MissionWeapon.Invalid;
                WeaponComponentData usage = item.IsEmpty ? null : item.CurrentUsageItem;
                bool thrust = strikeType == StrikeType.Thrust;
                Weapon attack = Fighter.Describe(item, usage), guard = Fighter.GuardOf(defenderAgent);
                float progress = _speedAt(attackProgress, strikeType, attackDirection);
                float speed = Fighter.ImpactSpeed(attackerAgent, defenderAgent, item, usage, thrust, progress, collisionDistanceOnWeapon);
                float skill = Fighter.SkillOf(defenderAgent, Fighter.WeaponOf(defenderAgent));
                // The same rules for everyone: with stamina turned down soldiers simply never tire.
                float tired = defenderAgent.IsMainAgent ? Exertion.Tired : Men.TiredOf(defenderAgent), timing = Exhaustion.Timing(tired);
                float fitness = FitnessOf(defenderAgent);
                float strain = Blocking.Strain(attack, speed, thrust, guard, skill, fitness);

                // Unknown to us means he has stood like that for a while.
                bool moves = GuardMoves.TryGet(defenderAgent.Index, out GuardMove move);
                // The player needs our controls for a guard of his own.
                // Against a rider a soldier's guard stays the engine's.
                bool nearly = false;
                bool brief = TimedBlocks.For(defenderAgent) && (attackerAgent.MountAgent == null || defenderAgent.IsMainAgent);
                BlockRow row = brief ? Men.BlocksOf(defenderAgent) : null;
                ShortBlock block = row?.At(now);
                float share = brief ? CloseQuarters.Block(guard, (attackerAgent.Position - defenderAgent.Position).Length) : 1f;
                bool own = brief || Features.OwnBlock && moves && attackerAgent.MountAgent == null && defenderAgent.MountAgent == null && (!defenderAgent.IsMainAgent || PlayerControls.ByHand);
                Vec2 to = (attackerAgent.Position.AsVec2 - defenderAgent.Position.AsVec2).Normalized();
                Side from = GuardDirection.ToSide(attackDirection);
                var meeting = new Meeting
                {
                    SideRule = own, RightSide = own && from != Side.None && (brief ? block?.Side ?? Side.None : move.To) == GuardTurn.Against(from), Helpless = own && Helpless(defenderAgent),
                    Facing = Vec2.DotProduct(defenderAgent.LookDirection.AsVec2.Normalized(), to),
                    Thrust = thrust, Shield = guard.Shield, Strain = strain, TurnRule = brief || Features.GuardSpeed && moves, StabRule = Features.Stabs,
                    Covers = brief ? block != null && block.Covers(now, share) : guard.Shield ? move.IsUp(now) : move.Covers(now),
                    Halfway = brief ? block != null && block.Parries(now, share) : guard.Shield ? move.IsUp(now) : move.Halfway(now), Chambered = collisionResult == CombatCollisionResult.ChamberBlocked
                };
                if (brief && defenderAgent.IsMainAgent && block != null && !thrust && block.Nearly(now, share, Choices.BlockRoom)) meeting.Covers = nearly = true;
                if (brief) meeting.TurnsStab = thrust && block != null && (block.Side == Side.Left || block.Side == Side.Right) && block.Parries(now, share * Choices.BlockStabs);
                else if (thrust && Features.Stabs)
                    meeting.TurnsStab = defenderAgent.IsMainAgent ? guard.HasGuard && move.TurnsStab(now, skill, timing)
                        : GuardSpeed.Roll(attackerAgent.Index, defenderAgent.Index, now) < GuardSpeed.StabChance(guard, skill, fitness) * timing;
                // Locked on, the player's own click decides. Otherwise the engine knows whether a block was a parry.
                // A click is used up only when it could have done something.
                float sincePress = PlayerControls.Parry.Since(now);
                bool clickCounts = !(meeting.StabRule && thrust && !guard.Shield) && (!own || meeting.RightSide || thrust) && (!meeting.TurnRule || meeting.Halfway);
                // A soldier has no click: with our timed parries his skill says whether he timed it.
                bool timed = !brief && Features.TimedParries && Choices.Parries == SoldierParry.Timed && !defenderAgent.IsMainAgent;
                ParryTry tries = timed && clickCounts && guard.HasGuard
                    ? SoldierGuard.Try(GuardSpeed.Roll(defenderAgent.Index, attackerAgent.Index, now), skill, tired, Committing.SeenFor(attackerAgent.Index, now)) : ParryTry.None;
                meeting.Parried = brief ? meeting.Halfway && (meeting.RightSide || thrust) : timed ? tries == ParryTry.Parries : defenderAgent.IsMainAgent && PlayerControls.TimedParry
                    ? clickCounts && PlayerControls.Parry.Take(now, skill, timing)
                    : collisionResult == CombatCollisionResult.Parried || collisionResult != CombatCollisionResult.StrikeAgent && defenderAgent.GetCurrentActionStage(Fighter.UpperBody) == Agent.ActionStage.DefendParry;
                GuardWear wear = Features.Exhaustion ? Men.WearOf(defenderAgent) : null;
                meeting.Broken = wear != null && wear.Broken(now);
                Defence ours = Blocking.Meet(meeting, out string why);
                if (brief && why == Blocking.NotThere) why = ShortBlock.Why(block, now);
                strain = Blocking.StrainOf(meeting);
                if (brief && !meeting.Chambered && !Blocking.Passes(ours) && !row.Take()) { ours = Defence.Open; why = "that block has already met a blow"; }
                bool broke = false;
                if (wear != null)
                {
                    if (ours == Defence.Parried) { wear.Parried(now); Men.OpenUp(attackerAgent, Choices.ParriedOpens, now); }
                    else if (ours == Defence.Blocked && wear.Takes(attackerAgent.Index, strain, guard.Shield, now, brief ? Choices.BlockedWears : 1f))
                    {
                        broke = true;
                        ours = Defence.Overpowered;
                        // From the blow itself, not from the worn guard: a light tap that breaks it must not land like a hammer.
                        strain = Math.Max(strain, Choices.BreaksWithStrain);
                        Men.OpenUp(defenderAgent, Choices.BrokenOpens, now);
                    }
                    Blows.End(attackerAgent.Index, defenderAgent.Index, Blows.From(ours));
                    if (defenderAgent.IsMainAgent && ours == Defence.Blocked && wear.AboutToBreak(now)) TestLog.Show("your guard is about to break");
                }
                if (ours == Defence.Parried || brief && ours == Defence.Blocked) Initiatives.Stopped(attackerAgent, defenderAgent, strain, nearly, ours == Defence.Parried, now);
                else if (Blocking.Passes(ours)) Initiatives.Struck(defenderAgent.Index);
                if (brief) Settle(row, block, defenderAgent, ours, strain, broke, nearly, now);
                if (defenderAgent.IsMainAgent && Features.Blocks) StatusView.Told(Display.Of(ours, broke, brief, block, share, thrust, meeting.RightSide, meeting.Covers, now), now);
                // Past the guard means it met nothing: the highest strain, as for no guard at all.
                if (ours == Defence.Open) strain = Tuning.MostStrain;
                Ledger.Record(attackerAgent.Index, defenderAgent.Index, ours, strain, now);
                if (broke) why = "worn down"; else if (ours == Defence.Overpowered) why = "too strong for it";
                bool differ = Count.Add(gameStops, ours, why);
                // A short block is paid for when it begins.
                if (brief && ours == Defence.Blocked) { }
                else if (defenderAgent.IsMainAgent) Exertion.Met(ours, strain, now);
                else Men.Met(defenderAgent.Index, ours, strain, tries == ParryTry.Mistimed && !defenderAgent.HasMount, now);
                if (ours == Defence.Parried) Men.Staggers(attackerAgent.Index, attackerStunPeriod, now);
                if (!player) return ours;

                TestLog.Show((defenderAgent.IsMainAgent ? "you" : "he") + (Features.Blocks ? ": " : " would have: ") + (ours == Defence.Open ? "past the guard" : ours.ToString())
                    + (thrust && Features.Stabs && !guard.Shield ? " (stab" + (brief ? ", " + TimedBlocks.Timing(block, now) : defenderAgent.IsMainAgent ? ", " + GuardMoves.Timing(move, now, skill) : "") + ")"
                        : broke ? " (worn down: THE GUARD BROKE)" : ours == Defence.Open ? " (" + why + (brief ? ", " + TimedBlocks.Timing(block, now) + (share < 1f ? ", too close for this weapon" : "") : "") + ")" : " (strain " + strain.ToString("0.00") + (nearly ? ", ONLY JUST: " + TimedBlocks.Timing(block, now) : "") + ")") + "; the game said "
                    + (gameCrushed ? "crushed through" : collisionResult == CombatCollisionResult.StrikeAgent ? "a hit" : collisionResult.ToString()) + (differ ? ", OURS COUNTS" : ""));
                TestLog.Write("  " + (attackerAgent.IsMainAgent ? "player attacks" : "player defends") + ", " + strikeType + " " + attackDirection
                    + engine + ", crushed by the game " + gameCrushed + ", facing " + meeting.Facing.ToString("0.00")
                    + ", our speed " + speed.ToString("0.0") + " m/s (swing at " + attackProgress.ToString("0.00") + ", contact " + collisionDistanceOnWeapon.ToString("0.00") + " m), fitness "
                    + fitness.ToString("0.00")
                    + (moves ? ", guard " + move.From + " to " + move.To + " in " + move.Duration.ToString("0.00") + " s, begun " + (now - move.Start).ToString("0.00") + " s ago" + (move.ByHand ? " by hand" : "") : "")
                    + ", defender stage " + defenderAgent.GetCurrentActionStage(Fighter.UpperBody)
                    + (defenderAgent.IsMainAgent ? ", since parry press " + sincePress.ToString("0.000") + ", guard " + defenderAgent.CurrentGuardMode : ""));
                TestLog.Weapon(usage, attack);
                return ours;
        }
    }
}
