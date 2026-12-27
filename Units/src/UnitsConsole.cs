using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace OverhaulUnits
{
    /// <summary>Developer console: overhaul_units.list and overhaul_units.check only read; overhaul_units.train is for testing promotions.</summary>
    public static class UnitsConsole
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("list", "overhaul_units")]
        public static string List(List<string> args)
        {
            UnitTracker t = UnitsNow.Tracker;
            if (t == null) return "No campaign is running.";
            var lines = new List<string>();
            foreach (MobileParty p in UnitTracker.Followed())
            {
                lines.Add(p.Name + " (" + p.StringId + ")");
                lines.AddRange(t.Store.InParty(p.StringId).Select(u => $"  {u.Id} {Followers.Describe(u)}, {u.Wounded} wounded, training {u.Training:0.00}, tier {u.GearTier}, {Followers.Promotions?.Outlook(u).Replace('\n', ';')}"));
            }
            return string.Join("\n", lines);
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("size", "overhaul_units")]
        public static string Size(List<string> args)
        {
            UnitTracker t = UnitsNow.Tracker;
            if (t == null) return "No campaign is running.";
            var watch = System.Diagnostics.Stopwatch.StartNew();
            List<string> lines = UnitSave.Write(t.Store);
            return $"{t.Store.Count} units in {t.Store.Parties.Count()} parties. Saved as {lines.Sum(l => l.Length) / 1024} KB of text, written in {watch.ElapsedMilliseconds} ms. "
                + "Lords' units are " + (Switches.Now.LordUnits ? "on." : "off.");
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("train", "overhaul_units")]
        public static string Train(List<string> args)
        {
            UnitTracker t = UnitsNow.Tracker;
            if (t == null) return "No campaign is running.";
            if (args == null || args.Count != 1 || !float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float amount) || !(amount > 0 && amount <= 1))
                return "Use: overhaul_units.train 0.1 (adds that much training to the units with you, 0 to 1). Promotions follow within an hour of campaign time.";
            t.Update();
            t.Store.Teach(MobileParty.MainParty.StringId, amount);
            t.PromotionsDue = true;
            return "Done. Let time run for an hour.";
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("check", "overhaul_units")]
        public static string Check(List<string> args)
        {
            UnitTracker t = UnitsNow.Tracker;
            if (t == null) return "No campaign is running.";
            t.Update();
            List<string> wrong = t.Differences();
            return wrong.Count == 0 ? "Units and rosters agree." : string.Join("\n", wrong);
        }
    }
}
