using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>One look at how the player stands.</summary>
    public sealed class PlayerReading
    {
        public readonly float Day;
        /// <summary>Men fit to fight in all the player's parties, now and at best in the past year.</summary>
        public readonly int FitMen, BestMen;
        /// <summary>Gold, against the cost of getting back to half the best strength. 1 = can just pay for it.</summary>
        public readonly float Purse;
        public readonly bool HasLand, Captive;

        public PlayerReading(float day, int fitMen, int bestMen, float purse, bool hasLand, bool captive)
        {
            Day = day; FitMen = fitMen; BestMen = bestMen; Purse = purse; HasLand = hasLand; Captive = captive;
        }

        /// <summary>Too weak to come back alone, if it stays like this.</summary>
        public bool IsStranded => !Captive && !HasLand && BestMen >= Tuning.OnceHadMen
            && FitMen < BestMen * Tuning.FewMenLeft && Purse < Tuning.LittleGoldLeft;

        public Look Look => Captive ? Look.Skip : IsStranded ? Look.Bad
            : HasLand || BestMen < Tuning.OnceHadMen || FitMen >= BestMen * Tuning.EnoughMen || Purse >= Tuning.EnoughGold ? Look.Good : Look.Between;
    }

    public static class Player
    {
        /// <summary>
        /// Whether the player has been stranded long enough to count as unable to recover. Oldest reading first.
        /// Time as a captive doesn't count, but doesn't start the count again either: the game itself lets captives out.
        /// Once so judged, it takes a clear recovery to end it, not one lucky week.
        /// </summary>
        public static bool CannotRecover(IReadOnlyList<PlayerReading> readings) =>
            readings.Count > 0 && !readings[readings.Count - 1].Captive
            && Latch.Holds(readings.Select(r => new KeyValuePair<float, Look>(r.Day, r.Look)), Tuning.DaysUntilRuined, Tuning.DaysUntilRecovered);
    }
}
