using System;
using System.Linq;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>Applies the patches once the game's own modules are loaded, and adds the test log to each battle.</summary>
    public class SubModule : MBSubModuleBase
    {
        /// <summary>Also in SubModule.xml, both project files and DESIGN.md.</summary>
        public const string Version = "0.16.7";

        private bool _patched;
        private string _error;

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            if (_patched) return;
            _patched = true;
            var harmony = new Harmony("OverhaulCombat");
            try
            {
                KeyFilter.Apply(harmony);
                PlayerControls.Apply(harmony);
                Guards.Apply(harmony);
                GuardDirection.Apply(harmony);
            }
            catch (Exception e)
            {
                // Half a set of patches would leave odd controls, so take them all out again.
                harmony.UnpatchAll("OverhaulCombat");
                _error = e.Message;
                TestLog.SaveFile("patch-error.txt", e.ToString(), append: false);
            }
            if (_error == null)
            {
                try { ContractsLink.Connect(System.IO.Path.Combine(BasePath.Name, "Modules"), Utilities.GetModulesNames().Contains("OverhaulContracts")); }
                catch (Exception e) { TestLog.SaveFile("contracts-error.txt", e.ToString(), append: false); }
            }
            InformationManager.DisplayMessage(_error == null
                ? new InformationMessage("Combat prototype " + Version + " is on", Colors.Green)
                : new InformationMessage("Combat prototype is off, a patch failed: " + _error, Colors.Red));
        }

        private bool _claimed;

        protected override void OnApplicationTick(float dt)
        {
            try { Screens.Frame(); }
            catch (Exception e) { TestLog.Error(e); }
            // Once, when every module has registered what it offers.
            if (_claimed || !_patched) return;
            _claimed = true;
            try { Hooks.ClaimSkills?.Invoke(); }
            catch (Exception e) { TestLog.SaveFile("contracts-error.txt", "Skills could not be told what we apply: " + e, append: false); }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (_error != null || GameNetwork.IsSessionActive) return;
            // Every battle starts with everything, whatever was turned down in the last one.
            Features.Level = TestLevel.Everything;
            Features.Fresh();
            mission.AddMissionBehavior(new CombatBehavior());
            Screens.Begin();
        }

        private sealed class CombatBehavior : MissionLogic
        {
            private bool _saidClose, _noGuess;

            /// <summary>In this order, each on its own: whatever goes wrong in one, the others go on.</summary>
            private static readonly (string Name, Action<Mission, float> Tick)[] Parts =
            {
                ("guard speed", (m, dt) => GuardMoves.Tick(m)), ("soldiers' guards", (m, dt) => SoldierGuards.Tick(m)), ("exhaustion", (m, dt) => Men.Tick(m, dt)), ("archery", (m, dt) => Aiming.Tick(m, dt)),
                ("soldiers' sprints", (m, dt) => Sprints.Tick(m, dt)), ("blows asked for", (m, dt) => StepAttacks.Tick(m)), ("the initiative", (m, dt) => Initiatives.Tick(m)), ("getting up early", (m, dt) => Grounds.Tick(m)), ("blows", (m, dt) => Blows.Tick(m.CurrentTime)),
                ("committing to attacks", (m, dt) => Committing.Tick(m)), ("guards", (m, dt) => Guards.Tick(m)), ("the quick step", (m, dt) => QuickStep.Tick(m, dt)), ("pushing", (m, dt) => Pushing.Tick(m)),
                ("the guarded pace", (m, dt) => Pacing.Tick(m, dt)), ("grappling", (m, dt) => Grappling.Tick(m, dt)), ("pulling riders", (m, dt) => RiderSeizing.Tick(m, dt)), ("steps", (m, dt) => Lunge.Tick(m)), ("the displays", (m, dt) => Screens.Tick(m, dt))
            };

            public override void OnMissionTick(float dt)
            {
                foreach (var part in Parts)
                    try { part.Tick(Mission, dt); }
                    catch (Exception e) { Features.Skip(part.Name, -1, e); }
                TestLog.ShowMessages();
            }

            public override void OnAgentBuild(Agent agent, Banner banner)
            {
                try { Committing.Built(agent); }
                catch (Exception e) { TestLog.Error(e); }
            }

            public override void OnMeleeHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
            {
                try
                {
                    if (collisionData.IsAlternativeAttack) return;
                    if (attacker != null && victim != null) { Committing.Landed(attacker); if (!isCanceled && !Guards.Knows(attacker, victim)) Initiatives.Struck(victim.Index); }
                    if (attacker != null && victim != null && Began(collisionData))
                    {
                        // He pays for it in full. Damage lets such a blow do nothing.
                        Men.WasTooClose(attacker.Index);
                        if (attacker.IsMainAgent && !_saidClose) { _saidClose = true; TestLog.Show("too close: your weapon already touched him as the swing began, so it does nothing. Take a step back"); }
                    }
                    else if (Cuts(attacker, victim, collisionData, isCanceled) && Hooks.LastBlow?.Invoke(attacker.Index, victim.Index) is Landing told)
                    {
                        Grappling.Told(attacker, victim, told.Stopped);
                        if (Bounce.Is(told, false, 0f, 1f)) Committing.Bounced(attacker);
                    }
                    // A guard that stopped it has told already, and what follows from the same blow is left out.
                    if (attacker != null && victim != null && victim.IsHuman && !isCanceled && !Guards.Knows(attacker, victim)) Blows.End(attacker.Index, victim.Index, BlowEnding.Hit);
                    Guards.Landed(attacker, victim, (StrikeType)collisionData.StrikeType, collisionData.AttackDirection);
                }
                catch (Exception e) { TestLog.Error(e); }
            }

            /// <summary>His weapon already touched the other man when the attack began.</summary>
            private static bool Began(in AttackCollisionData hit) => (hit.CollisionHitResultFlags & CombatHitResultFlags.HitWithStartOfTheAnimation) != 0;

            /// <summary>A real blow by hand that reached a man's body: no shot, couched lance, kick, bash or horse, and no guard that held.</summary>
            private static bool Cuts(Agent attacker, Agent victim, in AttackCollisionData hit, bool canceled) =>
                !canceled && attacker != null && victim != null && attacker.IsHuman && victim.IsHuman && !hit.IsMissile && !hit.IsAlternativeAttack && !hit.IsHorseCharge && !hit.IsFallDamage
                && !hit.AttackBlockedWithShield && hit.CollisionResult == CombatCollisionResult.StrikeAgent && !attacker.IsDoingPassiveAttack && attacker.IsEnemyOf(victim)
                && (!Guards.TryGet(attacker.Index, victim.Index, out Defence met, out _) || Blocking.Passes(met));

            private void Guess(Agent victim, Agent attacker, in Blow blow)
            {
                try
                {
                    if (Hooks.LastBlow?.Invoke(attacker.Index, victim.Index) == null && Bounce.Is(null, blow.DamageType == DamageTypes.Blunt, blow.InflictedDamage,
                        MissionGameModels.Current.MissionDifficultyModel.GetDamageMultiplierOfCombatDifficulty(victim, attacker))) Committing.Bounced(attacker);
                }
                catch (Exception e) { _noGuess = true; TestLog.Write("whether armour stopped a blow can't be told: " + e); }
            }

            public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow, in AttackCollisionData attackCollisionData)
            {
                try
                {
                    // Only an estimate, for when Damage says nothing.
                    if (!_noGuess && Cuts(affectorAgent, affectedAgent, attackCollisionData, false) && !Began(attackCollisionData)) Guess(affectedAgent, affectorAgent, blow);
                    if (affectedAgent == null || !affectedAgent.IsHuman || blow.InflictedDamage <= 0) return;
                    // What he shows on screen is the engine's; here others are only told how long he can't answer.
                    bool stopped = affectorAgent != null && Hooks.LastBlow?.Invoke(affectorAgent.Index, affectedAgent.Index) is Landing told && told.Stopped;
                    Men.Staggers(affectedAgent.Index, stopped ? Choices.StoppedShakes : Tuning.StruckTime, Mission.CurrentTime);
                    Grappling.Hit(affectedAgent, affectorAgent);
                    RiderSeizing.Hit(affectedAgent);
                }
                catch (Exception e) { TestLog.Error(e); }
            }

            public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
            {
                if (affectedAgent == null) return;
                foreach (Action<Agent> forget in Forgets)
                    try { forget(affectedAgent); }
                    catch (Exception e) { Features.Skip("forgetting the dead", affectedAgent.Index, e); }
            }

            private static readonly Action<Agent>[] Forgets =
            {
                Guards.Forget, GuardMoves.Forget, Committing.Forget, Men.Forget, Aiming.Forget, Pushing.Forget, a => Sprints.Forget(a.Index), a => StepAttacks.Forget(a.Index), a => Blows.Forget(a.Index), a => Initiatives.Forget(a.Index),
                a => SoldierGuards.Forget(a.Index), Lunge.Stop, Grappling.Forget, RiderSeizing.Forget
            };

            protected override void OnEndMission()
            {
                string failures = Features.Failures();
                if (failures != "") TestLog.Write("ERRORS, left out and went on: " + failures);
                Screens.Reset();
                Initiatives.Reset();
                PlayerControls.Reset();
                Guards.Reset();
                SoldierGuards.Reset();
                GuardMoves.Reset();
                Committing.Reset();
                Men.Reset();
                Aiming.Reset();
                Pushing.Reset();
                Sprints.Reset();
                StepAttacks.Reset();
                Blows.Reset();
                Grappling.Reset();
                RiderSeizing.Reset();
                Lunge.Reset();
                Pacing.Reset();
                TestLog.Save();
            }
        }
    }
}
