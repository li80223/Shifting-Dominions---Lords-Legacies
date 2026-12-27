using System.Collections.Generic;

namespace OverhaulTechnology.Rules
{
    /// <summary>One line of a workshop's work, in goods per day.</summary>
    public readonly struct WorkLine
    {
        public readonly string Input, Output;
        public readonly float InputPerDay, OutputPerDay;
        /// <summary>The gear tier of what it makes; 0 for ordinary goods, which every town can make.</summary>
        public readonly int GearTier;

        public WorkLine(string input, float inputPerDay, string output, float outputPerDay, int gearTier)
        {
            Input = input; InputPerDay = inputPerDay; Output = output; OutputPerDay = outputPerDay; GearTier = gearTier;
        }
    }

    public static class Workshops
    {
        public static bool CanMake(SettlementState settlement, WorkLine line) => line.GearTier <= settlement.GearTier;

        /// <summary>
        /// The demand that sets the price of a good, in gold per day: what the people want plus what the workshops need.
        /// The normal game counts only the people. It must not be used for what the people consume, or they would eat the workshops' iron.
        /// </summary>
        public static float PriceDemand(float peoplesDemand, string good, float goodsValue, SettlementState settlement, IEnumerable<WorkLine> lines)
        {
            float needed = 0f;
            foreach (WorkLine line in lines)
                if (line.Input == good && CanMake(settlement, line)) needed += line.InputPerDay;
            return peoplesDemand + needed * goodsValue * (1f - settlement.Devastation);
        }
    }
}
