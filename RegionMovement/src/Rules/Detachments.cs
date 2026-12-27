using System;
using System.Collections.Generic;

namespace RegionMovement
{
    public enum DetachmentTask
    {
        /// <summary>Go to a block and stay there: look, and keep bandits off friends around it.</summary>
        Watch,
        /// <summary>Stay with a party: the caller moves the goal to where it was last seen.</summary>
        Shadow,
        Return
    }

    /// <summary>Scouts sent off on their own. They are missing from the party's own screen until they are back.</summary>
    public sealed class Detachment
    {
        public string Id, HomeId, Culture;
        public int Men, Mounted, SentMen;
        public int Block, Goal;
        public DetachmentTask Task;
        public double HoursOut, HoursInBlock;
        public double Sight = 1;
        /// <summary>Hours already walked of the crossing under way, and the block it leads to (0 = standing).</summary>
        public double Walked;
        public int Next;
        /// <summary>Back with its party: the caller adds the men again and drops it.</summary>
        public bool Home;

        /// <summary>For everything in <see cref="ScoutingRules"/>, holding off bandits included: a small party that is all scouts.</summary>
        public PartyTraits Traits() => new PartyTraits { Men = Men, Mounted = Mounted, Scouts = Men, Stance = PartyStance.Screening, Sight = Sight, Culture = Culture };

        public FieldParty AsParty(PlanSettings s = null) => new FieldParty
            { Id = Id, Traits = Traits(), Block = Block, HoursInBlock = HoursInBlock, Speed = RegionMap.BaseSpeed * DetachmentRules.Pace(this, s), Moving = Next != 0 };
    }

    public struct ClashResult
    {
        public bool Clash, AWins;
        public int LostA, LostB;
        /// <summary>For how long the losers' scouts stay close to their own party.</summary>
        public double ScreenBrokenHours;
    }

    public static class DetachmentRules
    {
        public static double Pace(Detachment d, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return d.Men > 0 && d.Mounted >= d.Men ? s.DetachmentMounted : s.DetachmentFoot;
        }

        /// <summary>Sends scouts off. The caller takes them out of the party's scouts.</summary>
        public static Detachment Send(RegionMap map, FieldParty home, int men, int goal, DetachmentTask task, out string reason, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            reason = null;
            PartyTraits t = home.Traits;
            var d = new Detachment
            {
                Id = home.Id + "/scouts", HomeId = home.Id, Culture = t.Culture, Men = men, SentMen = men, Sight = t.Sight,
                Mounted = Math.Min(men, t.Mounted + t.SpareMounts), Block = home.Block, Goal = goal, Task = task
            };
            if (men < s.DetachmentMin) reason = "too few men";
            else if (men > t.Scouts) reason = "you don't have that many scouts";
            else if (WayHours(map, home.Block, goal) * 2 > s.DetachmentHours * Pace(d, s)) reason = "too far, or no way there on foot";
            return reason == null ? d : null;
        }

        /// <summary>Moves it on. Crossings can't be broken off, for scouts either. It turns back in time, or when it has lost too many.</summary>
        /// <param name="homeBlock">Where its party is now.</param>
        public static void Step(RegionMap map, Detachment d, int homeBlock, double hours, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (d.Home || d.Men <= 0) return;
            double pace = Pace(d, s);
            while (hours > 1e-9)
            {
                if (d.Next == 0)
                {
                    if (d.Task != DetachmentTask.Return && (d.Men <= d.SentMen * (1 - s.DetachmentBreaks)
                        || d.HoursOut + WayHours(map, d.Block, homeBlock) / pace >= s.DetachmentHours)) d.Task = DetachmentTask.Return;
                    int goal = d.Task == DetachmentTask.Return ? homeBlock : d.Goal;
                    if (d.Task == DetachmentTask.Return && d.Block == homeBlock) { d.Home = true; return; }
                    List<int> route = d.Block == goal ? null : RegionRoute.Find(map, d.Block, goal);
                    if (route == null || route.Count < 2)
                    {
                        // Standing: look again within the hour, so that it still leaves in time.
                        double wait = Math.Min(hours, 1);
                        d.HoursOut += wait; d.HoursInBlock += wait; hours -= wait;
                        continue;
                    }
                    d.Next = route[1]; d.Walked = 0;
                }
                double left = RegionRoute.StepHours(map.Regions[d.Block], map.Regions[d.Next]) / pace - d.Walked, walk = Math.Min(hours, left);
                d.Walked += walk; d.HoursOut += walk; d.HoursInBlock += walk; hours -= walk;
                if (walk >= left - 1e-9) { d.Block = d.Next; d.Next = 0; d.Walked = 0; d.HoursInBlock = 0; }
            }
        }

        /// <summary>March hours at base speed; infinity if there is no way on foot.</summary>
        public static double WayHours(RegionMap map, int from, int to)
        {
            if (from == to) return 0;
            List<int> route = RegionRoute.Find(map, from, to);
            if (route == null) return double.PositiveInfinity;
            double sum = 0;
            for (int i = 0; i + 1 < route.Count; i++) sum += RegionRoute.StepHours(map.Regions[route[i]], map.Regions[route[i + 1]]);
            return sum;
        }

        /// <summary>
        /// Scouts of two screens that touch (<see cref="ScoutingRules.ScreensTouch"/>) may run into each other. The bigger, better
        /// mounted and more alert side usually wins; the losers are thrown back on their own party for a while.
        /// </summary>
        public static ClashResult Clash(PartyTraits a, PartyTraits b, double hours, double rollClash, double rollWinner, double rollA, double rollB, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            var r = new ClashResult();
            double chance = ScoutingRules.ClashChance(new PartyConduct { Scouts = a.Scouts }, new PartyConduct { Scouts = b.Scouts }, hours);
            if (rollClash >= chance) return r;
            double wa = Weight(a, s), wb = Weight(b, s);
            r.Clash = true;
            r.AWins = rollWinner < wa / (wa + wb);
            r.LostA = Math.Min(a.Scouts, Dice.Whole(a.Scouts * (r.AWins ? s.ClashWinner : s.ClashLoser), rollA));
            r.LostB = Math.Min(b.Scouts, Dice.Whole(b.Scouts * (r.AWins ? s.ClashLoser : s.ClashWinner), rollB));
            r.ScreenBrokenHours = s.ClashScreenHours;
            return r;
        }

        private static double Weight(PartyTraits t, PlanSettings s) =>
            t.Scouts * ScoutingRules.StanceFactor(t.Stance) * (1 + s.ClashHorse * Math.Min(1, (t.Mounted + t.SpareMounts) / (double)Math.Max(1, t.Scouts)));
    }
}
