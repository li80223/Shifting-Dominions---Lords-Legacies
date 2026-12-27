using System;

namespace OverhaulCombat
{
    /// <summary>How fast a man moves who has his guard up near an enemy.</summary>
    public static class GuardedPace
    {
        /// <summary>The part of his breath that comes back at this speed. Running costs nothing, but he recovers less than at a walk.</summary>
        public static float Recovers(float metresPerSecond) => metresPerSecond > Tuning.RunsFrom ? Choices.RunRecovers : 1f;

        /// <summary>Near enough to be careful. A little more room before he is free again, so it doesn't flicker.</summary>
        public static bool Near(float gap, bool was) => gap <= Choices.GuardedWithin + (was ? Tuning.GuardedSlack : 0f);

        /// <summary>Share of the full pace for the way he moves, x to his right and y ahead. Diagonals lie between.</summary>
        public static float Share(float right, float forward)
        {
            float length = (float)Math.Sqrt(right * right + forward * forward);
            if (!(length > 0.05f)) return Choices.GuardedForward;
            float x = Choices.GuardedSideways * right / length, y = (forward < 0f ? Choices.GuardedBack : Choices.GuardedForward) * forward / length;
            return Math.Max(0.1f, Math.Min(1f, (float)Math.Sqrt(x * x + y * y)));
        }

        /// <summary>Holds a soldier's step to the ready-stance ellipse without double-slowing one Battle AI already shortened.</summary>
        public static void Clamp(ref float right, ref float forward)
        {
            float side = right / Math.Max(0.1f, Choices.GuardedSideways);
            float along = forward / Math.Max(0.1f, forward < 0f ? Choices.GuardedBack : Choices.GuardedForward);
            float over = (float)Math.Sqrt(side * side + along * along);
            if (over > 1f) { right /= over; forward /= over; }
        }
    }
}
