using System;

namespace OverhaulCombat
{
    public enum PushResult { Nothing, Nudge, Stagger, KnockDown }

    public enum PushSide { Front, Side, Back }

    /// <summary>What happens when a man moves into an opponent.</summary>
    public static class Push
    {
        /// <param name="closingSpeed">How fast they approach each other along the line between them, m/s.</param>
        /// <param name="pusherMass">Body and gear, kg.</param>
        /// <param name="victimPoints">He holds a stab ready or is stabbing: nobody runs onto a point without slowing down.</param>
        public static float Ratio(float closingSpeed, float pusherMass, float pusherAthletics,
            float victimMass, float victimAthletics, PushSide side, bool victimBraced, bool victimPoints = false)
        {
            if (closingSpeed <= 0f || victimMass <= 0f) return 0f;
            float stand = Tuning.PushBalanceSpeed * victimMass * Fitness(victimAthletics)
                * (side == PushSide.Front ? 1f : side == PushSide.Side ? Tuning.PushSide : Tuning.PushBack)
                * (side != PushSide.Front ? 1f : victimPoints ? Tuning.PushPoint : victimBraced ? Tuning.PushBraced : 1f);
            return closingSpeed * pusherMass * Fitness(pusherAthletics) / stand;
        }

        /// <summary>Only a sprinter knocks people down. A sprinter who fails stumbles himself.</summary>
        public static PushResult Settle(float ratio, bool sprinting, out bool pusherStumbles)
        {
            pusherStumbles = sprinting && ratio > 0f && ratio < Tuning.PushSprinterStumbles;
            if (sprinting && ratio >= Tuning.PushKnockDown) return PushResult.KnockDown;
            if (ratio >= Tuning.PushStagger) return PushResult.Stagger;
            return ratio >= Tuning.PushNudge ? PushResult.Nudge : PushResult.Nothing;
        }

        /// <summary>Which side of him is hit, from the push direction against the way he faces (cosine).</summary>
        public static PushSide SideOf(float alongFacing) => alongFacing < -0.7f ? PushSide.Front : alongFacing > 0.7f ? PushSide.Back : PushSide.Side;

        /// <summary>Making a man fall is Damage's work. When it is missing or he can't fall now, he staggers instead.</summary>
        public static PushResult Carry(PushResult wanted, Func<bool> knockDown) =>
            wanted == PushResult.KnockDown && (knockDown == null || !knockDown()) ? PushResult.Stagger : wanted;

        private static float Fitness(float athletics) => 0.7f + 0.6f * Blocking.Clamp01(athletics / 300f);
    }
}
