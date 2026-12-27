using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>How the manager picks among ideas that are allowed and worth it.</summary>
    public enum Choosing
    {
        /// <summary>At random, better ideas more often. Doing nothing is one of them.</summary>
        Weighted,
        /// <summary>Always the best one.</summary>
        Best,
        /// <summary>The cheapest one that is good enough: nudge before you create.</summary>
        Smallest
    }

    /// <summary>When the manager may act at all, on top of <see cref="Limits"/>.</summary>
    public static class Pacing
    {
        /// <summary>Points left to spend. Worked out from what was done, so it needs no saving.</summary>
        public static float Budget(float day, Setting setting, IEnumerable<SteeringEvent> past)
        {
            float perDay = (setting == Setting.Harsh ? Tuning.HarshBudget : Tuning.BudgetPer42) / 42, points = Tuning.BudgetStart, last = 0;
            foreach (SteeringEvent e in past.OrderBy(e => e.SignDay))
            {
                points = Math.Max(0, Math.Min(Tuning.BudgetMost, points + (e.SignDay - last) * perDay) - e.Cost);
                last = e.SignDay;
            }
            return Math.Min(Tuning.BudgetMost, points + (day - last) * perDay);
        }

        /// <summary>Men that may still be added: a share of those the world lost, less those already added this season.</summary>
        public static int MenAllowance(Snapshot now, IEnumerable<SteeringEvent> past) =>
            Math.Max(0, (int)(now.MenLost * Tuning.MenComeBack)
                - past.Where(e => e.Stage != Stage.Averted && now.Day - e.SignDay < Tuning.Season).Sum(e => e.NewMen));

        /// <summary>Why this idea must wait, or null. Watch is judged as if it were Gentle, so its log shows what Gentle would do.</summary>
        public static string WhyNot(Idea idea, Snapshot now, Setting setting, IReadOnlyCollection<SteeringEvent> past)
        {
            string limit = Limits.WhyNot(idea.Tool, idea.Cause, now.Day, setting == Setting.Watch ? Setting.Gentle : setting, past);
            if (limit != null) return limit;
            // Someone who has lost everything isn't told to wait for the budget or a quieter time.
            if (idea.Tool == Tool.SaviourArmy) return null;
            float pauses = setting == Setting.Harsh ? Tuning.HarshPauses : 1;
            if (idea.Place != null && past.Any(e => e.Place == idea.Place && idea.Tool != Tool.CampSickness && now.Day - e.SignDay < Tuning.BetweenSamePlace * pauses))
                return "that place has had its share";
            if (Limits.IsLarge(idea.Tool))
            {
                if (past.Any(e => Limits.IsLarge(e.Tool) && e.Stage != Stage.Averted && e.EndDay != null && now.Day - e.EndDay < Tuning.QuietAfter * pauses))
                    return "the world is still recovering from the last one";
                if (now.Day - now.Story.LastEvent < Tuning.QuietAfter) return "the story has just had its turn";
            }
            float budget = Budget(now.Day, setting, past);
            return idea.Cost > budget ? $"it costs {Text.N(idea.Cost)} and only {Text.N(budget)} is left" : null;
        }

        /// <summary>Tools used lately count for less, so campaigns don't repeat themselves.</summary>
        public static float Freshness(Tool tool, float day, IEnumerable<SteeringEvent> past)
        {
            float last = past.Where(e => e.Tool == tool).Select(e => e.SignDay).DefaultIfEmpty(float.MinValue).Max();
            return Math.Max(Tuning.StaleWeight, Math.Min(1, (day - last) / Tuning.FreshAgain));
        }
    }

    /// <summary>What the manager decided this week, and why, for every idea it had.</summary>
    public sealed class Decision
    {
        public Idea Chosen;
        public List<Idea> Ideas;
        public string Reason;
    }

    public static class Chooser
    {
        public static Decision Pick(List<Idea> ideas, Snapshot now, Setting setting, IReadOnlyCollection<SteeringEvent> past, uint seed, Choosing way)
        {
            foreach (Idea idea in ideas)
            {
                idea.Verdict = idea.Refused ?? Pacing.WhyNot(idea, now, setting, past);
                if (idea.Verdict != null) continue;
                idea.Weight = idea.Help * idea.CauseWeight * Pacing.Freshness(idea.Tool, now.Day, past);
                if (idea.Weight < Tuning.LeastWeight) idea.Verdict = "it would hardly help";
            }
            var decision = new Decision { Ideas = ideas };
            // One idea per tool and plan, its best: otherwise a realm with many towns would mostly get raiders.
            List<Idea> open = ideas.Where(i => i.Verdict == null).GroupBy(i => new { i.Tool, i.Plan })
                .Select(g => g.OrderByDescending(i => i.Weight).ThenBy(i => i.Place, StringComparer.Ordinal).First())
                .OrderByDescending(i => i.Weight).ThenBy(i => i.Tool).ThenBy(i => i.Plan).ToList();
            foreach (Idea idea in ideas.Where(i => i.Verdict == null && !open.Contains(i))) idea.Verdict = "another place suits it better";
            if (open.Count == 0) { decision.Reason = "nothing was both possible and allowed"; return decision; }

            Idea chosen = open.FirstOrDefault(i => i.Tool == Tool.SaviourArmy); // help for the ruined isn't left to chance
            if (chosen == null && way == Choosing.Best) chosen = open[0];
            if (chosen == null && way == Choosing.Smallest) chosen = open.OrderBy(i => i.Cost).ThenByDescending(i => i.Weight).First();
            if (chosen == null)
            {
                float nothing = setting == Setting.Harsh ? Tuning.HarshNothingWeight : Tuning.NothingWeight;
                float roll = Roll.Of(seed, now.Day, "pick") * (open.Sum(i => i.Weight) + nothing);
                foreach (Idea idea in open) { roll -= idea.Weight; if (roll < 0) { chosen = idea; break; } }
            }
            foreach (Idea idea in open) idea.Verdict = idea == chosen ? "chosen" : "possible, but not picked this time";
            decision.Chosen = chosen;
            decision.Reason = chosen == null ? "something could have happened, but this week was left alone" : $"{chosen.What}, because {chosen.Cause}";
            return decision;
        }
    }
}
