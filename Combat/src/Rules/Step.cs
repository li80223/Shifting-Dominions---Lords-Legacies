using System;

namespace OverhaulCombat
{
    /// <summary>The numbers behind the quick step. How the body is moved is the game side's problem.</summary>
    public static class Step
    {
        /// <summary>
        /// Which way, in the player's own frame (x to the right, y forward). Without a direction he steps back, away from the
        /// man he is locked on to.
        /// </summary>
        public static void Direction(float right, float forward, out float x, out float y)
        {
            float length = (float)Math.Sqrt(right * right + forward * forward);
            if (!(length > 0.3f)) { x = 0f; y = -1f; return; }
            x = right / length;
            y = forward / length;
        }

        /// <summary>How far he may go: not into a wall, and not into the man he is locked on to.</summary>
        /// <param name="free">Metres of free ground in that direction.</param>
        /// <param name="toTarget">Metres to the target.</param>
        /// <param name="towards">1 = straight at the target, 0 = past him, -1 = away.</param>
        /// <returns>0 when there is no room for a step.</returns>
        public static float Distance(float free, float toTarget, float towards)
        {
            float distance = Math.Min(Tuning.StepDistance, free);
            if (towards > Tuning.StepTowards) distance = Math.Min(Math.Min(distance, Tuning.StepCloseDistance), toTarget - Tuning.StepStandOff);
            return distance >= Tuning.StepShortest ? distance : 0f;
        }

        /// <summary>Closing in is the dangerous direction, so it is shorter and costs more.</summary>
        public static float Cost(float towards) => towards > Tuning.StepTowards ? Tuning.StepCloseCost : Tuning.StepCost;

        /// <summary>Quick at first, slower towards the end; adds up to the distance.</summary>
        public static float SpeedAt(float elapsed, float distance)
        {
            if (elapsed < 0f || elapsed >= Tuning.StepTime) return 0f;
            return distance / Tuning.StepTime * (1.5f - elapsed / Tuning.StepTime);
        }

        /// <summary>Metres gone after so many seconds, quick at first.</summary>
        public static float Travel(float elapsed, float seconds, float distance)
        {
            float u = Blocking.Clamp01(elapsed / seconds);
            return distance * u * (1.5f - 0.5f * u);
        }

        /// <summary>A step would bring him into somebody. Getting away from a man he already touches is fine.</summary>
        public static bool Bumps(float before, float after, float least) => after < least && after < before - 0.001f;

        /// <summary>The push for one tick that brings his speed to the wanted one, within limits.</summary>
        public static float Acceleration(float wanted, float actual, float dt)
        {
            if (!(dt > 0f)) return 0f;
            float needed = (wanted - actual) / dt;
            return Math.Max(-Tuning.StepMostAcceleration, Math.Min(Tuning.StepMostAcceleration, needed));
        }

        /// <summary>The attack that follows when the attack button was pressed during the step.</summary>
        public static Move Follow(bool shield, bool canStab) => shield ? Move.Bash : canStab ? Move.Stab : Move.Top;
    }
}
