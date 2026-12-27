using System;
using System.Collections.Generic;

namespace OverhaulUnits
{
    /// <summary>
    /// Parts that are built but wait for a test in the game or the owner's word. All are off unless settings.txt in the module's folder
    /// says otherwise, one per line: "lord_units = on".
    /// </summary>
    public sealed class Switches
    {
        /// <summary>Keep units for AI lords' parties and all garrisons. Puts far more into every save.</summary>
        public bool LordUnits;
        /// <summary>Scattered men of broken warbands return, and men drift in after victories, in the player's own party.</summary>
        public bool Regroup;

        public static Switches Now = new Switches();

        /// <summary>bad: lines that could not be understood; their switches stay off.</summary>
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
                bool on = value == "on";
                if (!on && value != "off") { bad.Add(text); continue; }
                switch (f[0].Trim().ToLowerInvariant())
                {
                    case "lord_units": s.LordUnits = on; break;
                    case "regroup": s.Regroup = on; break;
                    default: bad.Add(text); break;
                }
            }
            return s;
        }
    }
}
