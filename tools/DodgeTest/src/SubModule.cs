using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Controller = TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController;
using ActionType = TaleWorlds.MountAndBlade.Agent.ActionCodeType;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulDodgeTest
{
    public sealed class SubModule : MBSubModuleBase
    {
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (dt > 0) Mission.Current?.GetMissionBehavior<Trial>()?.GuardControls();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (GameNetwork.IsSessionActive ||
                Game.Current?.GameType?.GetType().FullName != "TaleWorlds.MountAndBlade.CustomBattle.CustomGame") return;
            if (Utilities.GetModulesNames().Contains("OverhaulCombat"))
            {
                Trial.Say("Disabled while Overhaul Combat is enabled.");
                return;
            }
            mission.AddMissionBehavior(new Trial());
        }
    }

    internal sealed class Trial : MissionLogic
    {
        private Agent actor;
        private Vec2 start, direction;
        private float distance;
        private bool crossing, crossed;
        private string label;
        private ActionIndexCache clip;
        private PlayerPose pose;
        private float range;
        private bool side;
        private float clipSeconds;
        private float began = float.NegativeInfinity;
        private bool failed, announced;
        private int observed, ticks;
        private readonly MBList<Agent> nearby = new MBList<Agent>();
        internal static void Say(string text) =>
            InformationManager.DisplayMessage(new InformationMessage("Dodge Test | " + text));

        // Locomotion is allowed regardless of which channel carries the stride.
        private static bool ForcedAction(ActionType type) =>
            type == ActionType.Fall || (type >= ActionType.JumpAllBegin && type < ActionType.JumpAllEnd) ||
            (type >= ActionType.StrikeBegin && type <= ActionType.MountStrike) ||
            type == ActionType.Mount || type == ActionType.Dismount ||
            type == ActionType.Sit || type == ActionType.SitOnTheFloor || type == ActionType.SitOnAThrone ||
            type == ActionType.LadderRaise || type == ActionType.LadderRaiseEnd;

        private static bool Committed(ActionType type) =>
            (type >= ActionType.ReadyRanged && type < ActionType.CombatAllEnd) ||
            (type >= ActionType.Kick && type <= ActionType.WeaponBash) ||
            type == ActionType.EquipUnequip || type == ActionType.SwitchAlternative || type == ActionType.HitObject;

        private static string Blocked(Agent a, bool starting)
        {
            if (a==null || !a.IsActive() || !a.IsPlayerControlled) return "No player control";
            if (a.MountAgent!=null) return "Dismount first";
            if (a.IsUsingGameObject) return "Using an object";
            if (a.IsInBeingStruckAction) return "Hit reaction";
            if (!a.IsOnLand()) return "Not on land";
            if (!Equipped(a)) return "Equip a one-handed melee weapon and empty the off hand";
            if (starting && a.CrouchMode) return "Stand up first";
            for (int channel=0;channel<2;channel++)
            {
                var type=a.GetCurrentActionType(channel);
                if (ForcedAction(type) || (starting && Committed(type)))
                    return (channel==0 ? "Legs: " : "Arms: ")+type;
            }
            return null;
        }

        private bool Live => Mission.Mode == MissionMode.Battle && Mission.IsFieldBattle &&
                            !Mission.IsNavalBattle && !Mission.IsMissionEnding;

        private static bool Equipped(Agent a) => a != null && a.IsActive() && a.IsPlayerControlled &&
            a.MountAgent == null && !a.IsUsingGameObject && a.WieldedOffhandWeapon.IsEmpty &&
            !a.WieldedWeapon.IsEmpty && a.WieldedWeapon.CurrentUsageItem?.IsMeleeWeapon == true &&
            a.WieldedWeapon.CurrentUsageItem.IsOneHanded;

        private Controller paused;
        private int guardedTicks;

        private void ResumeControls()
        {
            var previous = paused;
            paused = null;
            if (previous != null) previous.IsDisabled = false;
        }

        // The view can read a different input context from Mission.InputManager.
        // Gate the press even when equipment or cooldown prevents a dodge.
        internal void GuardControls()
        {
            if (failed) return;
            try
            {
                var player = Live ? Agent.Main : null;
                var controller = Mission.GetMissionBehavior<Controller>();
                if (controller == null || player == null || !player.IsActive() ||
                    !player.IsPlayerControlled || player.MountAgent != null)
                {
                    ResumeControls();
                    return;
                }
                if (paused != null && paused != controller) ResumeControls();
                var view = controller.Input;
                var raw = jumpFilter?.Source ?? Mission.InputManager;
                bool pressed = view?.IsGameKeyPressed(CombatHotKeyCategory.Jump) == true ||
                               raw?.IsKeyPressed(InputKey.Space) == true;
                if (!Dodge.PauseController(actor == player, pressed, controller.IsDisabled, paused != null))
                {
                    ResumeControls();
                    return;
                }
                paused = controller;
                controller.IsDisabled = true;
            }
            catch (Exception e) { Disable(e); }
        }

        private JumpFilter jumpFilter;
        private Agent jumpOwner;
        private readonly CapabilityGate jumps = new CapabilityGate();
        private readonly CapabilityGate combat = new CapabilityGate();
        private readonly FollowUp follow = new FollowUp();
        private const AgentFlag Locked = AgentFlag.CanAttack | AgentFlag.CanDefend | AgentFlag.CanKick;
        private float speedAtStart, carry;
        private bool couldAttack;

        private void LockActions(Agent a)
        {
            var input=Mission.InputManager;
            if (couldAttack && input!=null && input.IsGameKeyPressed(CombatHotKeyCategory.Attack))
            {
                var attack=a.MovementFlags & Flags.AttackMask;
                if (attack==Flags.None)
                {
                    var direction=a.PlayerAttackDirection();
                    attack=direction==Agent.UsageDirection.AttackLeft ? Flags.AttackLeft :
                        direction==Agent.UsageDirection.AttackRight ? Flags.AttackRight :
                        direction==Agent.UsageDirection.AttackDown ? Flags.AttackDown : Flags.AttackUp;
                }
                follow.Press((uint)attack);
            }
            var flags=a.GetAgentFlags();
            var limited=(AgentFlag)combat.Suppress((uint)flags,(uint)Locked);
            if (limited!=flags) a.SetAgentFlags(limited);
            a.MovementFlags &= ~(Flags.MoveMask | Flags.AttackMask | Flags.DefendMask | Flags.DefendBlock);
            a.EventControlFlags &= ~(Agent.EventControlFlag.Kick | Agent.EventControlFlag.Crouch);
            a.MovementInputVector=Vec2.Zero;
        }

        private void UnlockActions(Agent a)
        {
            if (a==null || !a.IsActive()) { combat.Release(0,(uint)Locked); return; }
            var flags=a.GetAgentFlags();
            var restored=(AgentFlag)combat.Release((uint)flags,(uint)Locked);
            if (flags!=restored) a.SetAgentFlags(restored);
        }

        private void RestoreJump()
        {
            ResumeControls();
            if (jumpFilter != null && ReferenceEquals(Mission.InputManager, jumpFilter))
                Mission.InputManager = jumpFilter.Source;
            jumpFilter = null;
            var previous = jumpOwner;
            jumpOwner = null;
            if (previous == null || !previous.IsActive())
            {
                jumps.Release(0, (uint)AgentFlag.CanJump);
                return;
            }
            var flags = previous.GetAgentFlags();
            var restored = (AgentFlag)jumps.Release((uint)flags, (uint)AgentFlag.CanJump);
            if (flags != restored) previous.SetAgentFlags(restored);
        }

        private void ConsumeJump(Agent a)
        {
            if (a == null || !a.IsActive() || !a.IsPlayerControlled || a.MountAgent != null)
            {
                if (jumpOwner != null) RestoreJump();
                return;
            }
            if (jumpOwner != a)
            {
                if (jumpOwner != null) RestoreJump();
                jumpOwner = a;
            }
            var current = Mission.InputManager;
            if (current != null && !ReferenceEquals(current, jumpFilter))
            {
                jumpFilter = new JumpFilter(current);
                Mission.InputManager = jumpFilter;
            }
            var flags = a.GetAgentFlags();
            var suppressed = (AgentFlag)jumps.Suppress((uint)flags, (uint)AgentFlag.CanJump);
            if (suppressed != flags) a.SetAgentFlags(suppressed);
            var events = a.EventControlFlags;
            if ((events & Agent.EventControlFlag.Jump) != 0)
                a.EventControlFlags = events & ~Agent.EventControlFlag.Jump;
            if (actor == a) LockActions(a);
        }

        public override void OnPreMissionTick(float dt)
        {
            if (failed || dt <= 0) return;
            GuardControls();
            if (failed) return;
            try { ConsumeJump(Live ? Agent.Main : null); }
            catch (Exception e) { Disable(e); }
        }

        public override void OnMissionTick(float dt)
        {
            if (failed || dt <= 0) return;
            try
            {
                Agent a = Agent.Main;
                bool live = Live;
                ConsumeJump(live ? a : null);
                if (actor != null)
                {
                    if (!live || a != actor || dt > Tuning.MaxTick) { Finish("Interrupted"); return; }
                    var stop=Blocked(a,false);
                    if (stop!=null) { Finish(stop); return; }
                    Advance(a,dt);
                    return;
                }
                if (!live || jumpFilter == null || Mission.InputManager == null) return;
                if (!announced) { Say("0.3.9 | Space: agile 3.2 m. Left Shift + Space: base 1.6 m."); announced = true; }
                var input = jumpFilter.Source;
                if (!input.IsKeyPressed(InputKey.Space)) return;
                var reason=Blocked(a,true);
                if (reason!=null) { Say(reason); return; }
                if (!Dodge.CanStart(false, Mission.CurrentTime - began)) { Say("Dodge cooling down"); return; }
                string action = Dodge.Direction(input.IsKeyDown(InputKey.W),input.IsKeyDown(InputKey.A),
                    input.IsKeyDown(InputKey.S),input.IsKeyDown(InputKey.D),out float x,out float y);
                Begin(a,action,x,y,!input.IsKeyDown(InputKey.LeftShift),dt);
            }
            catch (Exception error) { Disable(error); }
        }

        protected override void OnEndMission()
        {
            Finish("Trial ended");
            RestoreJump();
            base.OnEndMission();
        }

        public override void OnRemoveBehavior()
        {
            Finish("Trial ended");
            RestoreJump();
            base.OnRemoveBehavior();
        }

        private void Disable(Exception error)
        {
            failed = true;
            RestoreJump();
            try { Finish("Stopped"); } catch { actor = null; }
            Say("Disabled for this battle: " + error.GetType().Name);
        }

        private void Begin(Agent a, string action, float x, float y, bool agile, float dt)
        {
            speedAtStart = a.Velocity.AsVec2.Length;
            carry = 0;
            start = a.Position.AsVec2;
            Vec2 ahead = a.LookDirection.AsVec2;
            if (ahead.Normalize() < .01f) return;
            direction = ahead.RightVec()*x + ahead*y;
            label = (y > 0 ? "forward" : y < 0 ? "back" : "") +
                    (x != 0 && y != 0 ? "-" : "") + (x > 0 ? "right" : x < 0 ? "left" : "");
            label=(agile ? "agile " : "base ")+label;
            side = Dodge.IsSide(x,y);
            range = Dodge.Range(agile);
            distance = Dodge.Landing(d => Landing(a,start+direction*d,out _),range);
            if (distance <= 0) { Say("No clear landing " + label); return; }
            Vec2 goal = start + direction*distance;
            crossing = !Clear(a,goal,out _);
            crossed = false;
            pose=null;
            if (side)
            {
                try { pose=new PlayerPose(a,x<0); }
                catch (Exception e)
                {
                    Say("Native fallback | "+e.Message);
                }
            }
            if (!StartNative(a,action,dt)) { pose=null; return; }
            couldAttack = (a.GetAgentFlags() & AgentFlag.CanAttack)!=0;
            actor = a;
            guardedTicks = 0;
            GuardControls();
            if (failed) return;
            ConsumeJump(a);
            began = Mission.CurrentTime;
            observed = ticks = 0;
        }

        private bool StartNative(Agent a,string action,float dt)
        {
            clip = ActionIndexCache.Create(action);
            if (clip.Index < 0 || !a.ActionSet.IsValid || !MBActionSet.CheckActionAnimationClipExists(a.ActionSet,clip))
            { Say("No matching one-handed sidestep clip."); return false; }
            clipSeconds = MBActionSet.GetActionAnimationDuration(a.ActionSet,clip);
            if (!(clipSeconds > 0 && clipSeconds < 10) || !a.SetActionChannel(0,clip,actionSpeed:clipSeconds*Dodge.PlaybackRate(0,dt,0),blendInPeriod:Tuning.Blend))
            { Say("Animation refused. No movement."); return false; }
            return true;
        }

        public override void OnPreDisplayMissionTick(float dt)
        {
            if (failed || pose==null || actor==null) return;
            try
            {
                if (Live && actor==Agent.Main && Blocked(actor,false)==null && actor.GetCurrentAction(0)==clip)
                    pose.Apply(actor,Dodge.Phase(Mission.CurrentTime-began)*Dodge.Duration);
            }
            catch (Exception error)
            {
                pose=null;
                Say("Continuing Native sidestep | "+error.GetType().Name);
            }
        }

        // A crossing may skip scenery, never a soldier or the battle boundary.
        private bool Landing(Agent a, Vec2 goal, out Vec3 target)
        {
            target = goal.ToVec3(a.Position.z);
            Vec2 here = a.Position.AsVec2;
            nearby.Clear();
            Mission.GetNearbyAgents(here,(goal-here).Length+Tuning.Clearance,nearby);
            int count = Math.Max(1,(int)Math.Ceiling((goal-here).Length/Tuning.Sample));
            for (int i=1; i<=count; i++)
            {
                Vec2 point = here + (goal-here)*(i/(float)count);
                if (!Mission.IsPositionInsideBoundaries(point)) return false;
                foreach (var other in nearby)
                    if (other != a && other.IsActive() && (other.Position.AsVec2-point).Length < Tuning.Clearance)
                        return false;
            }
            for (int i=0; i<=4; i++)
            {
                Vec2 axis = i < 3 ? direction : direction.RightVec();
                Vec2 point = i==0 ? goal : goal + axis*(i%2==0 ? Tuning.LandingRadius : -Tuning.LandingRadius);
                if (!Mission.IsPositionInsideBoundaries(point) || Mission.IsPositionInsideAnyBlockerNavMeshFace2D(point))
                    return false;
                Vec3 probe = point.ToVec3(a.Position.z);
                probe.z = Mission.Scene.GetGroundHeightAtPosition(probe + Vec3.Up*Tuning.HeightLimit);
                if (!Dodge.SafeHeight(probe.z-a.Position.z)) return false;
                var face = PathFaceRecord.NullFaceRecord;
                Mission.Scene.GetNavMeshFaceIndex(ref face,probe,true);
                if (!face.IsValid()) return false;
                if (i==0) target = probe;
            }
            return true;
        }

        // Check intermediate points too, including on slow frames.
        private bool Clear(Agent a, Vec2 goal, out Vec3 target)
        {
            target = a.Position;
            Vec2 here = target.AsVec2;
            nearby.Clear();
            Mission.GetNearbyAgents(here,(goal-here).Length+Tuning.Clearance,nearby);
            int count = Math.Max(1,(int)Math.Ceiling((goal-here).Length/Tuning.Sample));
            for (int i=1; i<=count; i++)
            {
                Vec2 point = here + (goal-here) * (i/(float)count);
                foreach (var other in nearby)
                    if (other != a && other.IsActive() && (other.Position.AsVec2-point).Length < Tuning.Clearance)
                        return false;
                if (!Mission.IsPositionInsideBoundaries(point) || !a.CanMoveDirectlyToPosition(point)) return false;
                target = point.ToVec3(a.Position.z);
                float ground = Mission.Scene.GetGroundHeightAtPosition(target + Vec3.Up*Tuning.HeightLimit);
                if (!Dodge.SafeHeight(ground-a.Position.z)) return false;
                target.z = ground;
            }
            return true;
        }

        private void Advance(Agent a,float dt)
        {
            float elapsed = Mission.CurrentTime - began;
            ticks++;
            if (paused != null && paused.IsDisabled) guardedTicks++;
            bool playing = a.GetCurrentAction(0) == clip;
            if (!Dodge.AcceptClip(playing,elapsed,observed)) { Finish("Engine replaced animation"); return; }
            if (playing)
            {
                observed++;
                if (elapsed < Dodge.Duration)
                    a.SetCurrentActionSpeed(0,clipSeconds*Dodge.PlaybackRate(elapsed,dt,a.GetCurrentActionProgress(0)));
            }
            Vec2 shift = a.Position.AsVec2-start;
            float along = Vec2.DotProduct(shift,direction);
            Vec2 drift=shift-direction*Math.Max(0,along);
            float offset=drift.Length;
            float adjustment=Dodge.Carry(elapsed,speedAtStart,carry,offset);
            if (adjustment>0)
            {
                start+=drift*(adjustment/offset);
                carry+=adjustment;
                shift=a.Position.AsVec2-start;
                along=Vec2.DotProduct(shift,direction);
            }
            if (!Dodge.OnPath(along,(shift-direction*along).Length,range))
            { Finish("Moved off path"); return; }
            float wanted = Dodge.Progress(elapsed,distance,crossing,side);
            if (!crossing && wanted > along)
            {
                Vec2 end = a.Position.AsVec2 + direction*(wanted-along);
                if (Clear(a,end,out Vec3 target)) a.TeleportToPosition(target);
                else crossing = true;
            }
            if (crossing && !crossed && Dodge.Progress(elapsed,distance,true) > 0)
            {
                if (!Landing(a,start+direction*distance,out Vec3 target)) { Finish("Landing blocked"); return; }
                a.TeleportToPosition(target);
                crossed = true;
            }
            if (elapsed >= Dodge.Duration) Finish("Finished",true);
        }

        private void Finish(string reason,bool completed=false)
        {
            Agent a = actor;
            actor = null;
            ResumeControls();
            PlayerPose custom=pose;
            pose=null;
            UnlockActions(a);
            var input=completed ? Mission.InputManager : null;
            var queued=(Flags)follow.Take(completed && input!=null,
                input!=null && input.IsGameKeyDown(CombatHotKeyCategory.Attack),
                input!=null && input.IsGameKeyDown(CombatHotKeyCategory.Defend));
            if (a == null || !a.IsActive()) return;
            if (custom!=null) custom.Release(a);
            if (a != Agent.Main) return;
            if (a.GetCurrentAction(0) == clip) a.SetActionChannel(0,ActionIndexCache.act_none);
            if (queued!=Flags.None && (a.GetAgentFlags() & AgentFlag.CanAttack)!=0)
            {
                a.MovementFlags=(a.MovementFlags & ~Flags.AttackMask) | queued;
                reason+=" + attack queued";
            }
            float actual = Vec2.DotProduct(a.Position.AsVec2-start,direction);
            string mode = crossed ? "pass-through" : distance < range ? "short" : "normal";
            string result=$"Native {observed}/{ticks}" + (custom==null ? "" : $" + legs {custom.Writes}");
            Say($"{reason} | {actual:F2}/{distance:F2} m {label} | {mode} | guard {guardedTicks}/{ticks} | {result}");
        }
    }
}
