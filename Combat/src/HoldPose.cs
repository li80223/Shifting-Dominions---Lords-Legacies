using System;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// TEMPORARY, until the hold's animations can be loaded: the engine's own arm control, the one it uses for men at a machine, puts each man's
    /// free hand on the other's weapon wrist. The engine still poses the body, so weapons and gear should stay where they belong; writing the bones
    /// ourselves tore them off in Dodge Test. Whether it works on men who fight, only the game can show. Main thread only.
    /// </summary>
    internal sealed class HoldPose
    {
        /// <summary>Where his weapon hand was as the hold began, in his own directions: right, ahead, up.</summary>
        private Vec3 _own;
        private bool _begun, _on;
        public int Refused { get; private set; }
        public int Set { get; private set; }
        /// <summary>The furthest his free hand was from the wrist it should hold, once it had time to get there.</summary>
        public float FurthestOff { get; private set; }
        private float _since;

        /// <param name="strikes">His weapon arm belongs to the blow, so the engine gets both arms back for it.</param>
        /// <param name="track">Where he follows the other, see Dial: his arms lean that way.</param>
        public void Tick(Agent agent, Agent other, bool strikes, int track, float now)
        {
            if (strikes || agent.IsInBeingStruckAction || other.IsInBeingStruckAction) { Clear(agent); return; }
            if (!TryHand(agent, HumanBone.HandR, out MatrixFrame right) || !TryHand(agent, HumanBone.HandL, out MatrixFrame left) || !TryHand(other, HumanBone.HandR, out MatrixFrame his)
                || !TryHand(agent, HumanBone.UpperarmL, out MatrixFrame shoulder)) { Refused++; return; }
            Vec2 ahead2 = (other.Position - agent.Position).AsVec2;
            if (ahead2.Normalize() < 0.1f) return;
            Vec3 ahead = ahead2.ToVec3(), aside = ahead2.RightVec().ToVec3();
            if (!_begun)
            {
                Vec3 from = right.origin - agent.Position;
                _own = new Vec3(Vec3.DotProduct(from, aside), Vec3.DotProduct(from, ahead), from.z);
                _begun = true;
            }
            if (!_on) _since = now;
            float x = 0f, z = 0f;
            if (Dial.Has(track)) { x = (float)Math.Sin(track * Math.PI / 4) * Tuning.PoseLean; z = (float)Math.Cos(track * Math.PI / 4) * Tuning.PoseLean; }
            right.origin = agent.Position + aside * (_own.x + x) + ahead * _own.y + Vec3.Up * (_own.z + z);
            if (_on && now - _since > 0.4f) FurthestOff = Math.Max(FurthestOff, (left.origin - his.origin).Length);
            // Never further than his arm is long: the engine would stretch it.
            Vec3 reach = his.origin - shoulder.origin;
            float far = reach.Normalize();
            left.origin = shoulder.origin + reach * Math.Min(far, Tuning.PoseArm);
            if (agent.SetHandInverseKinematicsFrame(left, right)) Set++; else Refused++;
            _on = true;
        }

        public void Clear(Agent agent)
        {
            if (!_on) return;
            _on = false;
            if (agent.IsActive()) agent.ClearHandInverseKinematics();
        }

        private static bool TryHand(Agent agent, HumanBone bone, out MatrixFrame frame)
        {
            frame = MatrixFrame.Identity;
            MBAgentVisuals visuals = agent.AgentVisuals;
            if (visuals == null || !visuals.IsValid()) return false;
            sbyte index = visuals.GetRealBoneIndex(bone);
            if (index < 0) return false;
            frame = visuals.GetGlobalFrame().TransformToParent(visuals.GetBoneEntitialFrame(index, true));
            return true;
        }
    }
}
