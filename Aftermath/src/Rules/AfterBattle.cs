using System;

namespace OverhaulAftermath.Rules
{
    public enum BattleEnd { Won, Retreated, Lost }

    /// <summary>What became of a party's soldiers at the end of a battle, besides those who are still with it.</summary>
    public readonly struct Fate
    {
        /// <summary>Taken by the enemy: still wounded, or healthy.</summary>
        public readonly int CapturedLight, CapturedSerious, CapturedHealthy;
        /// <summary>Got away on their own. Lost to the party, unless stragglers return.</summary>
        public readonly int Scattered;
        public int Lost => CapturedLight + CapturedSerious + CapturedHealthy + Scattered;

        public Fate(int capturedLight, int capturedSerious, int capturedHealthy, int scattered)
        {
            CapturedLight = capturedLight; CapturedSerious = capturedSerious; CapturedHealthy = capturedHealthy; Scattered = scattered;
        }
    }

    public static class AfterBattle
    {
        /// <summary>The game's own shares for a beaten party that didn't surrender: every wounded man is taken, and a quarter of the rest.</summary>
        public const float GameCapturesHealthy = 0.25f;

        /// <summary>
        /// Settles the wounded of one party, and takes those it loses off its list. The winner keeps all. After a defeat the
        /// game's own capture stands. On a retreat the lightly wounded walk, and the others have to be carried.
        /// </summary>
        /// <param name="healthy">Men who can still carry someone.</param>
        public static Fate Settle(WoundedMen wounded, int healthy, BattleEnd end)
        {
            healthy = Math.Max(0, healthy);
            if (end == BattleEnd.Lost)
            {
                int serious = wounded.TakeSerious(int.MaxValue), light = wounded.TakeLight(int.MaxValue);
                int taken = (int)Math.Round(healthy * GameCapturesHealthy);
                return new Fate(light, serious, taken, healthy - taken);
            }
            if (end != BattleEnd.Retreated || !Choices.Now.RetreatLeavesWounded) return default;
            int left = wounded.TakeSerious((int)Math.Round(wounded.Serious) - (int)(healthy / Tuning.BearersPerMan));
            int caught = (int)Math.Round(left * Tuning.CaughtShare);
            return new Fate(0, caught, 0, left - caught);
        }

        /// <summary>Of those who got away, how many find the party again after Tuning.StragglerDays. They come back badly wounded after a retreat.</summary>
        public static int Stragglers(Fate fate) => Choices.Now.StragglersReturn ? (int)Math.Round(fate.Scattered * Tuning.StragglerShare) : 0;
    }
}
