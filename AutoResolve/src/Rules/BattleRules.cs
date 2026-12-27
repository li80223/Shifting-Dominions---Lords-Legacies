using System;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>One round between two sides, unit against unit. Works out averages and changes nothing; the dice are the game's.</summary>
    public static class BattleRules
    {
        /// <summary>Both exchanges of a round must be worked out before any losses are taken off.</summary>
        public static Exchange Strike(Side strikers, Side struck, Situation at, IBlows blows)
        {
            int rows = strikers.Groups.Count, columns = struck.Groups.Count;
            var result = new Exchange(rows, columns);
            // By pair: harm from wounds (in men it would fell on average), the part of it that spares lives, and knock-outs.
            double[,] harm = new double[rows, columns], blunt = new double[rows, columns], knock = new double[rows, columns];
            var telling = new double[columns];
            for (int g = 0; g < columns; g++) result.Wounds[g] = struck.Groups[g].Wounds;
            double enemies = struck.Men;
            if (enemies <= 0 || strikers.Men <= 0 || at.Fleeing == strikers.Who && at.Fleeing != Who.Nobody) return result;

            int stage = (int)at.Stage;
            Terms ours = at.Of(strikers.Who), theirs = at.Of(struck.Who);
            double hands = 0, shooters = 0, handTargets = 0, shotTargets = 0;
            foreach (Group g in strikers.Groups)
            {
                hands += g.Men * Tuning.HandShare[stage, ArmOf(g, ours)];
                shooters += g.Men * Tuning.ShotShare[stage, ArmOf(g, ours)];
            }
            double unscreened = Unscreened(struck, theirs);
            foreach (Group g in struck.Groups)
            {
                handTargets += g.Men * HandExposure(ArmOf(g, theirs), unscreened);
                shotTargets += g.Men * Tuning.ShotExposure[ArmOf(g, theirs)];
            }
            double reach = hands > 0 ? Math.Min(Math.Min(Front(hands), Tuning.HandPerEnemy * enemies), Math.Max(0, ours.HandMost)) / hands : 0;
            double aim = shooters > 0 ? Math.Min(shooters, Tuning.ShotPerEnemy * enemies) / shooters : 0;

            bool early = at.Round < at.SurpriseRounds && at.Surprised != Who.Nobody;
            bool caught = early && at.Surprised == struck.Who;
            float ready = Math.Max(0f, Math.Min(1f, strikers.Who == Who.Attacker ? at.AttackerReady : at.DefenderReady));
            double strength = Math.Max(0f, strikers.Advantage) * Courage(strikers.Morale) * ready;

            for (int s = 0; s < rows; s++)
            {
                Group by = strikers.Groups[s];
                int arm = ArmOf(by, ours);
                double men = by.Men * strength * Tuning.GroundFactor[(int)at.Ground, arm] * Tuning.RoundSeconds;
                double swings = men * Tuning.HandShare[stage, arm] * reach * Math.Max(0f, ours.Hand) / Tuning.HandEvery;
                double shots = men * Tuning.ShotShare[stage, arm] * aim * Math.Max(0f, ours.Shots) * (1 - Math.Max(0f, Math.Min(1f, theirs.Cover))) / Tuning.ShotEvery;
                for (int g = 0; g < columns; g++)
                {
                    Group on = struck.Groups[g];
                    if (on.Men <= 0) continue;
                    int target = ArmOf(on, theirs);
                    double caughtUp = at.Fleeing == struck.Who ? Tuning.Caught[target] : 1;
                    if (swings > 0) Add(false, swings * caughtUp * ChargeFactor(at, by.Troop.Spear, arm, on.Troop.Spear, target) * on.Men * HandExposure(target, unscreened) / handTargets * PastGuard(by.Training, on.Training, caught));
                    if (shots > 0) Add(true, shots * caughtUp * on.Men * Tuning.ShotExposure[target] / shotTargets * ShotsThatHit(by.Training, on.Troop.Shield && !caught));

                    void Add(bool shot, double hits)
                    {
                        if (hits <= 0) return;
                        Blows b = blows.Of(by.Troop, on.Troop, shot);
                        double h = hits / b.ToFell;
                        harm[s, g] += h;
                        blunt[s, g] += h * b.Spared;
                        telling[g] += h * b.Telling;
                        knock[s, g] += hits * b.KnockOut;
                    }
                }
            }

            for (int g = 0; g < columns; g++)
            {
                Group on = struck.Groups[g];
                double wounds = 0, knocks = 0;
                for (int s = 0; s < rows; s++) { wounds += harm[s, g]; knocks += knock[s, g]; }
                if (wounds + knocks <= 0) continue;
                // Only the front is struck; the men behind step into the gaps unhurt.
                double front = on.Men * Front(enemies) / enemies;
                double fallen = Wound(on.Wounds, telling[g] / front, telling[g] > 0 ? wounds / telling[g] : 0, knocks / front, (on.Men - front) / front,
                    out result.Wounds[g], out double knockedOut) * front;
                double all = Math.Min(fallen, Tuning.MostLostPerRound * on.Men), byWounds = all * (1 - knockedOut), byKnocks = all * knockedOut;
                for (int s = 0; s < rows; s++)
                {
                    double w = wounds > 0 ? byWounds / wounds : 0, k = knocks > 0 ? knock[s, g] * byKnocks / knocks : 0;
                    result.Felled[s, g] = harm[s, g] * w + k;
                    result.Spared[s, g] = blunt[s, g] * w + k;
                }
            }
            return result;
        }

        /// <summary>
        /// Share of the front that falls when hits land on it at random. Men don't fall at the first hit: a fresh unit loses few at
        /// first, a battered one many. Without this the winner's losses come out far too high.
        /// </summary>
        /// <param name="before">Share of the men at each level of harm, the unhurt first; null when all are unhurt.</param>
        /// <param name="hits">Hits per man of the front.</param>
        /// <param name="harm">How much of what fells an average man one hit does.</param>
        /// <param name="knocks">Knock-outs per man of the front.</param>
        /// <param name="reserve">Men behind, for each man of the front.</param>
        /// <param name="knockedOut">Share of the fallen who were knocked out rather than felled by their wounds.</param>
        public static double Wound(double[] before, double hits, double harm, double knocks, double reserve, out double[] after, out double knockedOut)
        {
            int levels = Tuning.WoundLevels;
            after = new double[levels];
            double chance = Math.Exp(-hits), left = 1;
            for (int n = 0; left > 1e-6 && n < 50; n++)
            {
                // This share of the men takes n hits, and moves up by n times the harm; between two levels it is split.
                double move = n * harm * levels; int whole = (int)move; double part = move - whole;
                for (int i = 0; i < levels; i++)
                {
                    double men = (before != null ? before[i] : i == 0 ? 1 : 0) * chance;
                    if (men <= 0) continue;
                    if (i + whole < levels) after[i + whole] += men * (1 - part);
                    if (i + whole + 1 < levels) after[i + whole + 1] += men * part;
                }
                left -= chance;
                chance *= hits / (n + 1);
            }
            double standing = 0;
            foreach (double men in after) standing += men;
            double bled = Math.Max(0, 1 - standing), awake = Math.Exp(-knocks);
            knockedOut = bled + 1 - awake > 0 ? (1 - awake) / (bled + 1 - awake) : 0;
            for (int i = 0; i < levels; i++) after[i] *= awake;
            standing *= awake;
            double fallen = Math.Max(0, 1 - standing), fresh = Math.Min(fallen, reserve);
            after[0] += fresh;
            for (int i = 0; i < levels; i++) after[i] = standing + fresh > 0 ? after[i] / (standing + fresh) : i == 0 ? 1 : 0;
            return fallen;
        }

        /// <summary>Takes the average losses off, for forecasts and tests. In the game the men fall by the game's own dice.</summary>
        public static void Apply(Side struck, Exchange e)
        {
            for (int g = 0; g < struck.Groups.Count; g++)
            {
                struck.Groups[g].Men = Math.Max(0, struck.Groups[g].Men - e.LossesOf(g));
                struck.Groups[g].Wounds = e.Wounds[g];
            }
        }

        /// <summary>The Arm a group fights as: horsemen climb down on walls and ships.</summary>
        public static int ArmOf(Group g, Terms terms) => terms.OnFoot && g.Troop.Arm >= Arm.Horse ? (int)g.Troop.Arm - (int)Arm.Horse : (int)g.Troop.Arm;

        /// <summary>How open a side's shooters are to blows: 0 = others stand before all of them, 1 = nobody does.</summary>
        private static double Unscreened(Side side, Terms terms)
        {
            double line = 0, shooters = 0;
            foreach (Group g in side.Groups) if (ArmOf(g, terms) is (int)Arm.Shooter or (int)Arm.HorseShooter) shooters += g.Men; else line += g.Men;
            return shooters <= 0 ? 0 : Math.Max(0, 1 - line / (Tuning.ScreenPerShooter * shooters));
        }

        private static double HandExposure(int arm, double unscreened)
        {
            double behind = Tuning.HandExposure[arm];
            return arm is (int)Arm.Shooter or (int)Arm.HorseShooter ? behind + (1 - behind) * unscreened : behind;
        }

        /// <summary>What the first charge does to one pair: horsemen strike harder, less so into spears; spearmen strike them better.</summary>
        private static double ChargeFactor(Situation at, bool spear, int arm, bool againstSpear, int target)
        {
            if (!at.Charge || at.Stage != Stage.Main) return 1;
            double factor = 1;
            if (arm == (int)Arm.Horse)
            {
                double extra = Tuning.ChargeFactor[(int)at.Ground] - 1;
                factor += againstSpear && extra > 0 ? extra * Tuning.ChargeIntoSpears : extra;
            }
            if (spear && target == (int)Arm.Horse && arm != (int)Arm.Horse) factor *= Tuning.SpearsAgainstCharge;
            return factor;
        }

        /// <summary>How many of these men can reach the enemy at once.</summary>
        public static double Front(double men) => men <= Tuning.FrontMen ? men : Tuning.FrontMen * Math.Pow(men / Tuning.FrontMen, Tuning.FrontPower);

        public static double PastGuard(float striker, float struck, bool caught) => Math.Max(Tuning.LeastPast, Math.Min(Tuning.MostPast,
            Tuning.PastGuard + Tuning.TrainingWeight * (striker - struck) + (caught ? Tuning.SurprisedPast : 0f)));

        private static double ShotsThatHit(float training, bool shield) =>
            Math.Max(0f, Math.Min(1f, (Tuning.ShotHits + Tuning.ShotHitsTrained * training) * Tuning.ShotAccuracy)) * (shield ? 1f - Tuning.ShieldStops : 1f);

        /// <summary>
        /// The share of a side that is ready in this round. Nobody more joins until the last round of a surprise; from there on the rest
        /// join evenly until all are ready.
        /// </summary>
        /// <param name="round">Rounds already fought: 0 in the first.</param>
        /// <param name="readyAtStart">Above 0, up to 1. Anything else counts as all.</param>
        /// <param name="allReady">Rounds from the start until everyone is ready, fractions allowed. Null or negative when not known: when the surprise ends, or after the usual rounds without one.</param>
        public static float ReadyIn(int round, float readyAtStart, bool surprised, int surpriseRounds, float? allReady = null)
        {
            if (!(readyAtStart > 0f) || readyAtStart >= 1f) return 1f;
            int start = surprised ? Math.Max(0, surpriseRounds - 1) : 0;
            float all = allReady >= 0 && !float.IsInfinity(allReady.Value) ? allReady.Value : surprised && surpriseRounds > 0 ? surpriseRounds : Tuning.ReadyingRounds;
            if (round >= all) return 1f;
            return round <= start ? readyAtStart : readyAtStart + (1f - readyAtStart) * (round - start) / (all - start);
        }

        public static double Courage(float morale)
        {
            float steady = Math.Max(0f, Math.Min(1f, (morale - Tuning.LowMorale) / (Tuning.SteadyMorale - Tuning.LowMorale)));
            return Tuning.LowMoraleStrength + (1f - Tuning.LowMoraleStrength) * steady;
        }
    }
}
