using System;
using System.Collections.Generic;

namespace OverhaulGear.Rules
{
    /// <summary>Parts that wait for a test in the game. All off unless settings.txt in the module's folder says otherwise, one per line: "lasting_armour = on".</summary>
    public sealed class Switches
    {
        /// <summary>Heroes keep damaged armour after a battle in a campaign. Adds a list of text to the save.</summary>
        public bool LastingArmour;

        /// <param name="bad">Lines that could not be understood; what they meant stays off.</param>
        public static Switches Parse(IEnumerable<string> lines, out List<string> bad)
        {
            var s = new Switches();
            bad = new List<string>();
            foreach (string line in lines ?? new string[0])
            {
                string text = (line ?? "").Trim();
                if (text.Length == 0 || text[0] == '#') continue;
                string[] f = text.Split('=');
                string value = f.Length == 2 ? f[1].Trim().ToLowerInvariant() : "";
                if (f[0].Trim().ToLowerInvariant() == "lasting_armour" && (value == "on" || value == "off")) s.LastingArmour = value == "on";
                else bad.Add(text);
            }
            return s;
        }
    }
}
