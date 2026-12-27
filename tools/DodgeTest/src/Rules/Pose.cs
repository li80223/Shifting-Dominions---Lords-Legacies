using System;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace OverhaulDodgeTest
{
    // All rotations are model-space changes from the first evaluated Blender pose.
    internal sealed class Pose
    {
        public const int Frames = 19, Bones = 15;
        public static readonly Pose Wide = new Pose();
        internal readonly float[] Travel = new float[Frames];
        internal readonly Vector3[] Hips = new Vector3[Frames];
        internal readonly Quaternion[,] Turn = new Quaternion[Frames,Bones];
        internal readonly Vector3[,] Axis = new Vector3[Frames,Bones];
        internal static bool Limb(int i) => i>=3 && (i-3)%3!=2;

        private Pose()
        {
            using var data = typeof(Pose).Assembly.GetManifestResourceStream("Agile.pose");
            using var reader = new StreamReader(data);
            if (reader.ReadLine() != "DODGE2 30 19 Hips Chest Head Thigh.L Shin.L Foot.L Thigh.R Shin.R Foot.R Arm.L Forearm.L Grip.L Arm.R Forearm.R Grip.R")
                throw new InvalidDataException("Unexpected pose tracks");
            float[] Row(int n)
            {
                var v = Array.ConvertAll(reader.ReadLine().Split(' '), t=>float.Parse(t,CultureInfo.InvariantCulture));
                if (v.Length!=n || Array.Exists(v,x=>float.IsNaN(x)||float.IsInfinity(x))) throw new InvalidDataException();
                return v;
            }
            for (int f=0; f<Frames; f++)
            {
                var r=Row(4);
                Hips[f]=new Vector3(r[0],r[1],r[2]);
                Travel[f]=r[3];
                if (Hips[f].Length()>.5f || (f>0 && Travel[f]<Travel[f-1])) throw new InvalidDataException();
                for (int i=0;i<Bones;i++)
                {
                    r=Row(7);
                    var q=new Quaternion(r[0],r[1],r[2],r[3]);
                    var axis=new Vector3(r[4],r[5],r[6]);
                    if (Math.Abs(q.Length()-1)>.001f || (Limb(i) && Math.Abs(axis.Length()-1)>.001f))
                        throw new InvalidDataException();
                    Turn[f,i]=Quaternion.Normalize(q);
                    Axis[f,i]=axis;
                }
            }
            if (Travel[0]!=0 || Travel[Frames-1]!=2 || reader.ReadLine()!=null) throw new InvalidDataException();
        }

        public static Quaternion Align(Vector3 from,Vector3 to)
        {
            from=Vector3.Normalize(from);
            to=Vector3.Normalize(to);
            float dot=Vector3.Dot(from,to);
            if (dot<-.9999f)
            {
                var axis=Vector3.Cross(from,Math.Abs(from.X)<.9f ? Vector3.UnitX : Vector3.UnitY);
                return new Quaternion(Vector3.Normalize(axis),0);
            }
            return Quaternion.Normalize(new Quaternion(Vector3.Cross(from,to),1+dot));
        }

        // Preserve the source twist while aligning the target joint-to-joint direction.
        public Quaternion ModelTurn(int frame,int bone,Quaternion basis,Vector3 readyAxis,bool left=false)
        {
            int source=left && bone>=3 ? bone+(((bone-3)/3)%2==0 ? 3 : -3) : bone;
            var q=Turn[frame,source];
            var v=Axis[frame,source];
            if (left) { q.Y=-q.Y; q.Z=-q.Z; v.X=-v.X; }
            var rotation=basis*q*Quaternion.Conjugate(basis);
            if (!Limb(bone)) return rotation;
            var mapped=Vector3.Transform(v,basis);
            return Quaternion.Normalize(Align(Vector3.Transform(readyAxis,rotation),mapped)*rotation);
        }

        public static Quaternion Local(Quaternion delta,Quaternion ancestorDelta,Quaternion parent,Quaternion local)
            => Quaternion.Normalize(Quaternion.Conjugate(parent)*Quaternion.Conjugate(ancestorDelta)*delta*parent*local);

        public static void Sample(float seconds,out int frame,out float part,out float weight)
        {
            float t=Math.Max(0,Math.Min(Frames-1,seconds*Tuning.Rate));
            frame=Math.Min(Frames-2,(int)t);
            part=t-frame;
            float u=Math.Min(1,Math.Min(t/2,(Frames-1-t)/3));
            weight=u*u*(3-2*u);
        }
    }
}
