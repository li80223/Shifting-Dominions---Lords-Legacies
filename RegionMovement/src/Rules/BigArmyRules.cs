using System;

namespace RegionMovement
{
    /// <summary>
    /// What makes a big army clumsy, beyond <see cref="ScoutingRules.CanCatch"/>. The game's party speed already falls with size and
    /// baggage, so nothing here slows an ordinary march: it costs time to give orders, form up and squeeze through.
    /// </summary>
    public static class BigArmyRules
    {
        public static double Bulk(PartyTraits t) => t.Men + 2.0 * t.Beasts + 0.5 * (t.Mounted + t.SpareMounts);

        /// <summary>Hours between the head and the tail of the column passing one point.</summary>
        public static double TailHours(PartyTraits t, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return Math.Max(0, Bulk(t) - s.ColumnFree) / s.ColumnPerHour;
        }

        /// <summary>Share of the men ready to fight, this many hours after contact (or after seeing it coming). A party that stands still is ready.</summary>
        public static double Ready(PartyTraits t, bool moving, double hours, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (!moving) return 1;
            return Dice.Clamp((s.FormUpHours + Math.Max(0, hours)) / (s.FormUpHours + TailHours(t, s)), 0.1, 1);
        }

        /// <summary>How many times longer a change of stance or of goal takes than for a party of 100.</summary>
        public static double OrderSlowness(int men, int parties = 1, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return 1 + s.OrdersPerDoubling * Math.Max(0, Math.Log(Math.Max(1, men) / 100.0, 2)) + s.OrdersPerParty * Math.Max(0, parties - 1);
        }

        /// <summary>Hours lost queueing at a narrow crossing. Added to that crossing only.</summary>
        /// <param name="width">Length of the walkable edge, map units (<see cref="Link.CrossEdge"/>).</param>
        public static double CrossingDelay(PartyTraits t, double width, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (width <= 0) return 0;
            return Dice.Clamp(Bulk(t) / (s.CrossingPerHour * width) - s.CrossingFree, 0, s.CrossingMost);
        }

        /// <summary>Days a party can live off a block before it is bare.</summary>
        public static double ForageDays(Region r, int men, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            double land = r.PlainShare + r.ForestShare * s.ForageForest + r.DesertShare * s.ForageDesert + r.SteppeShare * s.ForageSteppe;
            return s.ForagePlain * land * (r.Villages.Count > 0 ? s.ForageVillage : 1) / Math.Max(1, men);
        }

        /// <summary>One of several equal columns of an army that marches divided: quicker to form up and harder to see, but alone if attacked.</summary>
        public static PartyTraits Column(PartyTraits t, int columns)
        {
            int n = Math.Max(1, columns);
            return new PartyTraits
            {
                Men = Share(t.Men, n), Mounted = Share(t.Mounted, n), SpareMounts = Share(t.SpareMounts, n), Beasts = Share(t.Beasts, n),
                Scouts = Share(t.Scouts, n), Stance = t.Stance, Sight = t.Sight, Local = t.Local, Culture = t.Culture
            };
        }

        private static int Share(int whole, int n) => (whole + n - 1) / n;
    }
}
