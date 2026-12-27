using System;

namespace OverhaulDodgeTest
{
    internal static class Tuning
    {
        public const string Right = "act_crouch_run_right_1h";
        public const string Left = "act_crouch_run_left_1h";
        public const string Forward = "act_crouch_run_forward_1h";
        public const string Back = "act_crouch_run_backward_1h";
        public const float Minimum = .46f, LandingRadius = .23f;
        public const float Duration = .80f;
        public const float BaseRange = 1.6f, AgileRange = 2f * BaseRange;
        public const float Launch = 3f;
        public const float Rate = (Pose.Frames - 1) / Duration;
        public const float Repeat = 1f, HeightLimit = .14f, Sample = .10f, Drift = .18f;
        public const float TakeoffTime = .18f, MaxCarry = .60f;
        public const float Clearance = .76f, Blend = .05f, MaxTick = .15f;
        // Rightward Travel bone, agile study frames 9..27, metres.
        internal static readonly float[] Path = {
            0f,.00426f,.02074f,.055f,.11149f,.19020f,.29f,.40847f,.53808f,.67f,
            .79659f,.91486f,1.023f,1.11795f,1.19170f,1.235f,1.25259f,1.25907f,1.26f
        };
    }

    // Own only the capability bits we actually cleared.
    internal sealed class CapabilityGate
    {
        private uint changed;

        public uint Suppress(uint flags, uint bit)
        {
            changed |= flags & bit;
            return flags & ~bit;
        }

        public uint Release(uint flags, uint bit)
        {
            uint result = flags | (changed & bit);
            changed &= ~bit;
            return result;
        }
    }

    internal sealed class FollowUp
    {
        private uint pending;
        public void Press(uint direction)
        {
            if (pending==0) pending=direction;
        }

        public uint Take(bool completed, bool attackHeld, bool defendHeld)
        {
            uint result = completed && !attackHeld && !defendHeld ? pending : 0;
            pending=0;
            return result;
        }
    }

    internal static class Dodge
    {
        public static float Duration => Tuning.Duration;
        public static float Range(bool agile) => agile ? Tuning.AgileRange : Tuning.BaseRange;

        // The first quarter of real time plays half the clip. Slow continuously to landing.
        public static float Phase(float time)
        {
            float u=Math.Max(0,Math.Min(1,time/Duration));
            return Tuning.Launch*u/(1+(Tuning.Launch-1)*u);
        }

        // Predict one tick of playback, correcting drift without seeking or restarting the action.
        public static float PlaybackRate(float time,float dt,float progress)
        {
            float step=Math.Max(.001f,Math.Min(dt,Duration-time));
            float phase=Phase(time);
            float rate=(Phase(time+step)-phase)/step;
            return Math.Max(.1f,Math.Min(Tuning.Launch/Duration,rate+6f*(phase-progress)));
        }

        private static float Travel(float time, bool side)
        {
            float[] path=side ? Pose.Wide.Travel : Tuning.Path;
            if (time <= 0) return 0;
            if (time >= Duration) return 1;
            float f = Phase(time) * (path.Length-1);
            int i = Math.Min((int)f, path.Length - 2);
            float sample=path[i] + (f - i) * (path[i+1] - path[i]);
            return sample / path[path.Length-1];
        }
        // Never take ownership of a controller another view already disabled.
        public static bool PauseController(bool dodging, bool pressed, bool disabled, bool ours) =>
            (dodging || pressed) && (!disabled || ours);

        public static bool CanStart(bool active, float sinceLast) => !active && sinceLast >= Tuning.Repeat;
        public static bool IsSide(float x,float y) => x!=0 && y==0;
        public static string Direction(bool w, bool a, bool s, bool d, out float x, out float y)
        {
            x = (d ? 1 : 0) - (a ? 1 : 0);
            y = (w ? 1 : 0) - (s ? 1 : 0);
            if (x == 0 && y == 0) y = -1;
            float length = (float)Math.Sqrt(x*x + y*y);
            x /= length;
            y /= length;
            if (x != 0) return x > 0 ? Tuning.Right : Tuning.Left;
            return y > 0 ? Tuning.Forward : Tuning.Back;
        }
        // Search from the far side of an obstruction back towards the player.
        public static float Landing(Func<float,bool> allowed, float range=Tuning.AgileRange)
        {
            for (int i=0; ; i++)
            {
                float candidate = range - i*Tuning.Sample;
                if (candidate <= Tuning.Minimum + .0001f)
                    return range >= Tuning.Minimum && allowed(Tuning.Minimum) ? Tuning.Minimum : 0;
                if (allowed(candidate)) return candidate;
            }
        }
        public static float Progress(float elapsed, float distance, bool crossing, bool side=false) =>
            crossing ? (Phase(elapsed) >= .5f ? distance : 0) : Travel(elapsed,side)*distance;
        public static bool SafeHeight(float change) => Math.Abs(change) <= Tuning.HeightLimit;
        // Residual running velocity may shift the start, but never extend a dodge
        // along its chosen direction or absorb an unlimited external push.
        public static float Carry(float elapsed,float speed,float spent,float offset)
        {
            if (elapsed<0 || elapsed>Tuning.TakeoffTime || speed<=0 || offset<=0) return 0;
            float allowance=Math.Min(Tuning.MaxCarry,speed*Tuning.TakeoffTime);
            return Math.Min(offset,Math.Max(0,allowance-spent));
        }

        public static bool OnPath(float forward, float sideways, float range=Tuning.AgileRange) =>
            Math.Abs(sideways) <= Tuning.Drift && forward >= -Tuning.Drift && forward <= range + Tuning.Drift;
        public static bool AcceptClip(bool playing, float elapsed, int observed) =>
            playing || (observed > 0 && elapsed >= Duration - Tuning.Blend);
    }
}
