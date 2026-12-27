using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulSkills.Rules
{
    /// <summary>Names of the battle reports, and which of them are too old to keep.</summary>
    public static class BattleFiles
    {
        private const string Start = "battle-", Form = "yyyy-MM-dd_HH-mm-ss", End = ".csv";

        public static string NameFor(DateTime when) => Start + when.ToString(Form, CultureInfo.InvariantCulture) + End;

        /// <summary>Everything but the newest. Only files with a name we made: whatever else lies in the folder is never ours to delete.</summary>
        public static IReadOnlyList<string> TooMany(IEnumerable<string> names, int keep) =>
            names.Where(IsOurs).OrderByDescending(n => n, StringComparer.Ordinal).Skip(keep).ToList();

        private static bool IsOurs(string name) =>
            name.Length == Start.Length + Form.Length + End.Length && name.StartsWith(Start, StringComparison.Ordinal) && name.EndsWith(End, StringComparison.Ordinal)
            && DateTime.TryParseExact(name.Substring(Start.Length, Form.Length), Form, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }
}
