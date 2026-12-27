using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulUnits
{
    /// <summary>What decides whether men come to a party by themselves.</summary>
    public sealed class PartyNow
    {
        public int ClanTier;
        /// <summary>Culture of the land the party is in.</summary>
        public string LandCulture = "";
        /// <summary>Men the party may still take.</summary>
        public int Room;
        /// <summary>Whole days in a row that the hired men were paid, or, when negative, were not.</summary>
        public int PaidDays;
    }

    public enum HiredMood { Serving, Grumbling, Leaving }

    /// <summary>How warbands and hired companies fill up without depots. Only works out who comes; the caller takes them into roster and store.</summary>
    public static class Regroup
    {
        /// <summary>The men who turn up today. Call it once a day, with the units of one party.</summary>
        public static List<Arrival> Daily(IEnumerable<Unit> units, ITroops troops, PartyNow now, double day)
        {
            var come = new List<Arrival>();
            int room = now.Room;
            foreach (Unit u in units.Where(u => u.Men > 0).OrderBy(u => u.Men / (double)u.FullStrength).ThenBy(u => u.Number))
            {
                UnitStyle style = UnitRules.StyleOf(u.CultureId, troops.Find(u.TroopId)?.Hired ?? false);
                int n = style == UnitStyle.Warband ? Stragglers(u.Men, u.Peak, day - u.SinceDay, now.ClanTier, now.LandCulture == u.CultureId)
                    : style == UnitStyle.Hired ? Math.Min(u.Missing, NewHands(now.PaidDays)) : 0;
                n = Math.Min(n, Math.Min(room, u.Missing));
                if (n <= 0) continue;
                room -= n;
                // Scattered men are old hands; a company's new men are not.
                come.Add(new Arrival { Unit = u.Number, TroopId = u.TroopId, Men = n, Why = style == UnitStyle.Warband ? "regrouped" : "hired",
                    Training = style == UnitStyle.Warband ? u.Training : UnitRules.StartTraining(troops.Find(u.TroopId)?.Tier ?? 1) });
            }
            return come;
        }

        /// <summary>Scattered men who find their way back today to a unit that has lost most of its men.</summary>
        public static int Stragglers(int men, int peak, double quietDays, int clanTier, bool homeland)
        {
            int most = (int)Math.Floor(peak * UnitRules.RegroupTo), day = (int)Math.Floor(quietDays) - UnitRules.RegroupRest;
            if (men <= 0 || men >= most || day <= 0) return 0;
            return Math.Min(most - men, Step(UnitRules.RegroupPerDay(clanTier, homeland), day));
        }

        public static int NewHands(int paidDays) => paidDays <= 0 ? 0 : Step(1 / UnitRules.HiredDaysPerMan, paidDays);

        public static HiredMood Mood(double unpaidDays) =>
            unpaidDays > UnitRules.HiredLeave ? HiredMood.Leaving : unpaidDays > UnitRules.HiredGrumble ? HiredMood.Grumbling : HiredMood.Serving;

        /// <summary>Men who join weak warband units after a victory. weight is 0 for no fight to 1 for a hard one.</summary>
        public static List<Arrival> AfterVictory(IEnumerable<Unit> units, ITroops troops, PartyNow now, int enemiesFallen, double weight)
        {
            List<Unit> weak = units.Where(u => u.Men > 0 && u.Missing > 0 && (troops.Find(u.TroopId)?.Tier ?? 99) <= UnitRules.DriftTier
                && UnitRules.StyleOf(u.CultureId, troops.Find(u.TroopId).Hired) == UnitStyle.Warband).ToList();
            int n = (int)Math.Floor(enemiesFallen * UnitRules.DriftPerFallen(now.ClanTier) * Math.Max(0, Math.Min(1, weight)));
            int[] share = UnitStore.Share(Math.Min(n, now.Room), weak.Select(u => u.Missing).ToArray());
            return weak.Select((u, i) => new Arrival { Unit = u.Number, TroopId = u.TroopId, Men = share[i], Why = "victory",
                Training = UnitRules.StartTraining(troops.Find(u.TroopId).Tier) }).Where(a => a.Men > 0).ToList();
        }

        /// <summary>Whole men on this day at a steady rate, so that half a man a day is one every second day.</summary>
        internal static int Step(double perDay, int day) => (int)Math.Floor(perDay * day + 1e-9) - (int)Math.Floor(perDay * (day - 1) + 1e-9);
    }
}
