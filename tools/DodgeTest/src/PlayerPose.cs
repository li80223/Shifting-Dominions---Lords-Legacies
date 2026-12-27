using System;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Q = System.Numerics.Quaternion;
using V = System.Numerics.Vector3;
using M = System.Numerics.Matrix4x4;

namespace OverhaulDodgeTest
{
    // Only the legs overlay the live sidestep. Native owns the root, hands and equipment.
    internal sealed class PlayerPose
    {
        private static readonly HumanBone[] Map = {
            HumanBone.Abdomen, HumanBone.Thorax, HumanBone.Head,
            HumanBone.ThighL, HumanBone.CalfL, HumanBone.FootL,
            HumanBone.ThighR, HumanBone.CalfR, HumanBone.FootR,
            HumanBone.UpperarmL, HumanBone.ForearmL, HumanBone.HandL,
            HumanBone.UpperarmR, HumanBone.ForearmR, HumanBone.HandR
        };
        private const int FirstLeg=3, LastLeg=8;
        private readonly MatrixFrame[] native=new MatrixFrame[Pose.Bones];
        private readonly Skeleton rig;
        private readonly sbyte[] index = new sbyte[Pose.Bones];
        private readonly MatrixFrame[] ready = new MatrixFrame[Pose.Bones];
        private readonly MatrixFrame[] output = new MatrixFrame[Pose.Bones];
        private readonly Q[,] local = new Q[Pose.Frames,Pose.Bones];
        private bool wrote;
        public int Writes { get; private set; }
        private static V Vec(Vec3 p) => new V(p.x,p.y,p.z);
        private static Vec3 Game(V p) => new Vec3(p.X,p.Y,p.Z);
        private static Q Rotation(Mat3 r)
        {
            r.Orthonormalize();
            return Q.Normalize(Q.CreateFromRotationMatrix(new M(
                r.s.x,r.s.y,r.s.z,0,r.f.x,r.f.y,r.f.z,0,r.u.x,r.u.y,r.u.z,0,0,0,0,1)));
        }
        private static Mat3 Matrix(Q q,Mat3 scale) => new Mat3(
            Game(V.Transform(V.UnitX,q)*scale.s.Length),
            Game(V.Transform(V.UnitY,q)*scale.f.Length),
            Game(V.Transform(V.UnitZ,q)*scale.u.Length));

        // Exercised by the packaging script with the installed math assembly.
        public static bool CheckCoordinates()
        {
            var r=Mat3.Identity;
            r.RotateAboutForward(.43f);
            r.RotateAboutUp(-.37f);
            var q=Rotation(r);
            var roundTrip=Matrix(q,r);
            var v=new Vec3(.2f,-.41f,.65f);
            var parent=new MatrixFrame(r,v);
            var child=new MatrixFrame(roundTrip,Vec3.Up);
            var composed=parent.TransformToParent(child);
            var recovered=parent.TransformToLocalNonOrthogonal(composed);
            return (roundTrip.s-r.s).Length<.0001f && (roundTrip.f-r.f).Length<.0001f &&
                (roundTrip.u-r.u).Length<.0001f && (recovered.origin-child.origin).Length<.0001f &&
                (recovered.rotation.u-child.rotation.u).Length<.0001f &&
                V.Distance(V.Transform(Vec(v),q),Vec(r.TransformToParent(v)))<.0001f &&
                Pose.Wide.Travel[Pose.Frames-1]==2;
        }

        public PlayerPose(Agent a,bool left)
        {
            var visual = a.AgentVisuals;
            if (visual == null || !visual.IsValid()) throw new InvalidOperationException("visual unavailable");
            rig = visual.GetSkeleton();
            if (rig == null || !rig.IsValid || rig.IsFrozen()) throw new InvalidOperationException("skeleton unavailable");
            int count = rig.GetBoneCount();
            var parent = new Q[Pose.Bones];
            var ancestor = new int[Pose.Bones];
            var position = new V[Pose.Bones];
            for (int i=0;i<Map.Length;i++)
            {
                var id = visual.GetRealBoneIndex(Map[i]);
                if (id<0 || id>=count || Array.IndexOf(index,id,0,i)>=0)
                    throw new InvalidOperationException("bone "+Map[i]);
                index[i]=id;
                var frame=rig.GetBoneEntitialFrame(id);
                position[i]=Vec(frame.origin);
                sbyte up=rig.GetParentBoneIndex(id);
                if (i==0 && up==id) up=-1;
                if (up>=count || up==id) throw new InvalidOperationException("parent "+Map[i]);
                var baseFrame=up<0 ? MatrixFrame.Identity : rig.GetBoneEntitialFrame(up);
                ready[i]=baseFrame.TransformToLocalNonOrthogonal(frame);
                parent[i]=Rotation(baseFrame.rotation);
                ancestor[i]=-1;
                for (int depth=0;up>=0 && depth<count;depth++)
                {
                    if (up>=count) throw new InvalidOperationException("invalid parent");
                    int previous=Array.IndexOf(index,up,0,i);
                    if (previous>=0) { ancestor[i]=previous; break; }
                    up=rig.GetParentBoneIndex(up);
                }
                if (i!=0 && ancestor[i]<0) throw new InvalidOperationException("hierarchy "+Map[i]);
            }

            V Rest(int i) => Vec(rig.GetBoneEntitialRestFrame(index[i],false).origin);
            V hips=(Rest(3)+Rest(6))*.5f;
            V right=V.Normalize(Rest(6)-Rest(3));
            V forward=V.Normalize(V.Cross(Rest(2)-hips,right));
            V upAxis=V.Normalize(V.Cross(right,forward));
            Q basis=Rotation(new Mat3(Game(right),Game(forward),Game(upAxis)));
            var change=new Q[Pose.Bones];
            change[0]=Q.Identity;
            var source=Pose.Wide;
            for (int f=0;f<Pose.Frames;f++)
            {
                for (int i=FirstLeg;i<=LastLeg;i++)
                {
                    V axis=Pose.Limb(i) ? position[i+1]-position[i] : V.Zero;
                    change[i]=source.ModelTurn(f,i,basis,axis,left);
                    local[f,i]=Pose.Local(change[i],ancestor[i]<0 ? Q.Identity : change[ancestor[i]],
                        parent[i],Rotation(ready[i].rotation));
                    if (!(Math.Abs(local[f,i].LengthSquared()-1)<.001f))
                        throw new InvalidOperationException("bad rotation "+Map[i]);
                }
            }
        }

        private bool Same(Agent a)
        {
            var visual=a.AgentVisuals;
            if (visual==null || !visual.IsValid() || !rig.IsValid) return false;
            var now=visual.GetSkeleton();
            return now!=null && now.IsValid && now.Pointer==rig.Pointer;
        }

        public void Apply(Agent a,float time)
        {
            if (!Same(a)) throw new InvalidOperationException("changed skeleton");
            Pose.Sample(time,out int f,out float t,out float weight);
            for (int i=FirstLeg;i<=LastLeg;i++)
            {
                var current=ReadLocal(i);
                if (!wrote || !current.NearlyEquals(output[i],.0001f)) native[i]=current;
                output[i]=native[i];
                var q=Q.Slerp(local[f,i],local[f+1,i],t);
                q=Q.Slerp(Rotation(native[i].rotation),q,weight);
                output[i].rotation=Matrix(q,native[i].rotation);
            }
            wrote=true;
            for (int i=FirstLeg;i<=LastLeg;i++) rig.SetBoneLocalFrame(index[i],output[i]);
            rig.UpdateEntitialFramesFromLocalFrames();
            Writes++;
        }

        private MatrixFrame ReadLocal(int i)
        {
            var parent=rig.GetParentBoneIndex(index[i]);
            return rig.GetBoneEntitialFrame(parent).TransformToLocalNonOrthogonal(rig.GetBoneEntitialFrame(index[i]));
        }

        public void Release(Agent a)
        {
            if (!wrote || !a.IsActive() || a.IsInBeingStruckAction || !Same(a)) return;
            // Check children before modifying their parents.
            for (int i=LastLeg;i>=FirstLeg;i--)
                if (ReadLocal(i).NearlyEquals(output[i],.0001f)) rig.SetBoneLocalFrame(index[i],native[i]);
            rig.UpdateEntitialFramesFromLocalFrames();
            wrote=false;
        }

        public static bool CheckLegMask() =>
            LastLeg-FirstLeg==5 && Map[FirstLeg]==HumanBone.ThighL && Map[FirstLeg+1]==HumanBone.CalfL &&
            Map[FirstLeg+2]==HumanBone.FootL && Map[FirstLeg+3]==HumanBone.ThighR &&
            Map[FirstLeg+4]==HumanBone.CalfR && Map[LastLeg]==HumanBone.FootR;
    }
}
