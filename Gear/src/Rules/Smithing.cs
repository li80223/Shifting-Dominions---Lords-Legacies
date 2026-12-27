using System;
using System.Linq;

namespace OverhaulGear.Rules
{
    public enum ForgeAnswer { Yes, NotForged, PlaceTooPoor, MetalTooPoor }

    /// <summary>
    /// What can be made at a forge and how well. The place sets the ceiling, the metal must be good enough, and the smith's skill decides the
    /// workmanship. Metal grades are the game's: 1 crude iron to 6 Thamaskene steel. Skill runs from 0 to about 330.
    /// </summary>
    public static class Smithing
    {
        /// <summary>The game has no smithing for bows, crossbows, slings and shields, and we leave it so.</summary>
        public static bool IsForged(ArmKind kind) => Tuning.MetalPerArm[(int)kind] > 0;

        /// <summary>The poorest grade the main part of a weapon of this tier can be made of.</summary>
        public static int LeastMetal(int tier) => ArmPile.Index(tier) + 1;

        public static ForgeAnswer CanMake(ArmKind kind, int tier, int metal, Source place) =>
            !IsForged(kind) ? ForgeAnswer.NotForged : tier > place.Tier ? ForgeAnswer.PlaceTooPoor : metal < LeastMetal(tier) ? ForgeAnswer.MetalTooPoor : ForgeAnswer.Yes;

        /// <summary>
        /// The chance of each workmanship, Poor to Legendary; together 1. It turns on how far the skill lies above what the tier asks. Better metal
        /// than needed helps a little. Even a master makes mostly good plain work: the last steps are never certain.
        /// </summary>
        public static float[] Chances(float skill, int tier, int metal)
        {
            float margin = (skill > 0f ? Math.Min(330f, skill) : 0f) - Tuning.ForgeSkill[ArmPile.Index(tier)] + Tuning.BetterMetalHelps * Math.Max(0, Math.Min(6, metal) - LeastMetal(tier));
            var chances = new float[Tuning.StepFrom.Length + 1];
            float atLeast = 1f;
            for (int step = 0; step < Tuning.StepFrom.Length; step++)
            {
                float better = Tuning.StepMost[step] / (1f + (float)Math.Exp((Tuning.StepFrom[step] - margin) / Tuning.StepWidth));
                chances[step] = atLeast - better;
                atLeast = better;
            }
            chances[chances.Length - 1] = atLeast;
            return chances;
        }

        /// <param name="roll">A random number from 0 to 1.</param>
        public static Workmanship Roll(float[] chances, float roll)
        {
            for (int i = 0; i < chances.Length - 1; i++) { if (roll < chances[i]) return (Workmanship)i; roll -= chances[i]; }
            return (Workmanship)(chances.Length - 1);
        }

        /// <summary>Average step in quality of what this smith makes; the same scale as WorkmanshipBonus.</summary>
        public static float AverageWork(float[] chances) => chances.Select((c, i) => c * Tuning.WorkmanshipBonus[i]).Sum();

        /// <summary>Share of the usual learning, after so many copies of the same design.</summary>
        public static float Learning(float copiesMade) => 1f / (1f + Tuning.CopiesTeachLess * Math.Max(0f, copiesMade));

        /// <summary>Share of the usual price a town pays after it has bought so many of the same kind.</summary>
        public static float SeriesPrice(float copiesSold) => Math.Max(Tuning.LeastSeriesPrice, (float)Math.Pow(Tuning.NextCopySells, Math.Max(0f, copiesSold)));

        /// <summary>How many of them the town still has in mind after some days.</summary>
        public static float Remembered(float copiesSold, float days) => Math.Max(0f, copiesSold) * (float)Math.Pow(0.5, Math.Max(0f, days) / Tuning.TownForgetsDays);

        /// <summary>
        /// Plain arms for a unit's stock, made in lots. How many a smith makes in some days with so much metal. A better smith is faster; the
        /// arms are plain whoever makes them.
        /// </summary>
        public static int Lot(ArmKind kind, int tier, int metal, int metalUnits, float skill, float days, Source place)
        {
            if (CanMake(kind, tier, metal, place) != ForgeAnswer.Yes || !(days > 0f)) return 0;
            float speed = Tuning.LotSlowest + (Tuning.LotFastest - Tuning.LotSlowest) * (skill > 0f ? Math.Min(300f, skill) / 300f : 0f);
            int made = (int)(days * speed * Tuning.LotPerDay[ArmPile.Index(tier)] / Tuning.MetalPerArm[(int)kind] + 0.0001f);
            return Math.Max(0, Math.Min(made, metalUnits / Tuning.MetalPerArm[(int)kind]));
        }

        /// <summary>Metal from melting arms down: part of it is lost, and the rest is one grade poorer.</summary>
        public static int Melt(ArmKind kind, int tier, int count, out int metal)
        {
            metal = Math.Max(1, LeastMetal(tier) - 1);
            return (int)(Math.Max(0, count) * Tuning.MetalPerArm[(int)kind] * Tuning.MeltGivesBack + 0.0001f);
        }
    }
}
