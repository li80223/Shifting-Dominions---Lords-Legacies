using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    public enum Tool { RebelKingdom, SaviourArmy, CampSickness, Epidemic, Raiders, RealmHelp, Unrest }

    /// <summary>How a tool is used. Never renamed: saves name them.</summary>
    public enum Plan { None, FoundKingdom, RestoreKingdom, OwnLevies, AllyAid, Truce }

    public enum Stage { Sign, Event, Aftermath, Over, Averted }

    /// <summary>The player's switch. Off and Watch change nothing in the game; Watch still keeps records.</summary>
    public enum Setting { Off, Watch, Gentle, Harsh }

    /// <summary>Something the manager brought about, or is about to.</summary>
    public sealed class SteeringEvent
    {
        public readonly Tool Tool;
        /// <summary>What in the world led to it. Shown to the player, so it is always true.</summary>
        public readonly string Cause;
        /// <summary>The settlement it is about, by the game's id.</summary>
        public readonly string Place;
        /// <summary>When the first sign appears, when it happens, and when it was over (null while it lasts).</summary>
        public readonly float SignDay, StartDay;
        public float? EndDay;

        public Plan Plan;
        public Stage Stage;
        /// <summary>The realm it weakens, the realm (or "player") it helps, and who leads or gives it.</summary>
        public string Against, For, Leader;
        /// <summary>A second place that joins, and an enemy that makes peace. Both may be null.</summary>
        public string Partner, PeaceWith;
        /// <summary>What the player is told beforehand, and what the help costs.</summary>
        public string Sign, Price;
        public int Men;
        /// <summary>Of Men, those that come out of nowhere in the game's books. They count against the season's limit.</summary>
        public int NewMen;
        /// <summary>0 to 1.</summary>
        public float Severity;
        public float Cost;
        /// <summary>Only thought of, under Watch. It never touches the game and never holds back a real event.</summary>
        public bool Imagined;
        public float? BeganDay;
        /// <summary>The number of real powers when the first sign appeared.</summary>
        public float PowersBefore;
        /// <summary>Its result was compared with the start, a season later.</summary>
        public bool Judged;

        public SteeringEvent(Tool tool, string cause, string place, float signDay, float startDay)
        {
            Tool = tool; Cause = cause; Place = place; SignDay = signDay; StartDay = startDay;
        }
    }

    /// <summary>What the manager may not do, however bad things look.</summary>
    public static class Limits
    {
        public static bool IsLarge(Tool tool) => tool == Tool.RebelKingdom || tool == Tool.Epidemic || tool == Tool.Raiders;

        /// <summary>Why this may not begin now, or null when it may. "Begin" means its first sign.</summary>
        /// <param name="day">Days since the campaign started.</param>
        public static string WhyNot(Tool tool, string cause, float day, Setting setting, IReadOnlyCollection<SteeringEvent> past)
        {
            if (setting == Setting.Off || setting == Setting.Watch) return "switched off";
            if (string.IsNullOrWhiteSpace(cause)) return "no cause";
            if (day < Tuning.QuietStart && tool != Tool.SaviourArmy) return "too early in the campaign";
            float pauses = setting == Setting.Harsh ? Tuning.HarshPauses : 1;
            if (past.Any(e => e.Tool == tool && day - e.SignDay < Tuning.BetweenSame * pauses)) return "the same thing happened lately";
            if (!IsLarge(tool)) return null;
            if (past.Any(e => IsLarge(e.Tool) && e.EndDay == null)) return "something large is going on";
            if (past.Any(e => IsLarge(e.Tool) && day - e.SignDay < Tuning.BetweenLarge * pauses)) return "something large happened lately";
            return null;
        }

        /// <summary>The first day it may happen, once its sign has been given.</summary>
        public static float EarliestStart(float signDay) => signDay + Tuning.Warning;
    }
}
