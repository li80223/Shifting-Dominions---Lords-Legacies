using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulAftermath.Rules
{
    /// <summary>
    /// Follows one party for the log: what the game heals, and what our rule would have healed of the same wounded. Looked at once
    /// a day. It only counts; nothing here reaches the game. Nobody tells us how men were wounded, so the fixed share stands.
    /// </summary>
    public sealed class HealingWatch
    {
        public readonly string Name;
        public readonly bool Player;
        /// <summary>Wounded in the game, and if our rule had healed them.</summary>
        public int Game { get; private set; }
        public int Ours => _ours.Total;
        public float GamePerDay { get; private set; }
        public float OursPerDay { get; private set; }
        public Place Place { get; private set; }

        private readonly WoundedMen _ours = new WoundedMen();
        private float _savedGame, _savedOurs;

        public HealingWatch(string name, bool player) { Name = name; Player = player; }

        /// <summary>Nobody is wounded, in the game or by our rule.</summary>
        public bool Over => Game == 0 && Ours == 0;

        /// <param name="wounded">Wounded soldiers in the roster now.</param>
        /// <param name="gamePerDay">The game's answer now. It is taken to hold until the next look.</param>
        public void Look(int wounded, float gamePerDay, Place place)
        {
            wounded = Math.Max(0, wounded);
            // What the game should have healed since the last look. More wounded than that leaves are new; far fewer have left the party.
            _savedGame = Game == 0 ? 0f : _savedGame + Math.Max(0f, GamePerDay);
            int healed = Math.Min(Game, (int)_savedGame);
            _savedGame -= (int)_savedGame;
            int expected = Game - healed, change = wounded - expected;
            OurDay();
            if (change > 0) _ours.Match(_ours.Total + change);
            else if (-change > Math.Max(2, Game / 5))
            {
                var left = new WoundedMen((int)Math.Round(_ours.Total * (float)wounded / expected), _ours.Serious * wounded / expected);
                _ours.TakeSerious(int.MaxValue); _ours.TakeLight(int.MaxValue);
                _ours.Add((int)Math.Round(left.Light), left.Total - (int)Math.Round(left.Light));
            }
            Game = wounded; GamePerDay = gamePerDay; Place = place;
            OursPerDay = Healing.MenPerDay(_ours, gamePerDay, false, place);
        }

        private void OurDay()
        {
            for (int hour = 0; hour < 24 && _ours.Total > 0; hour++)
            {
                _savedOurs += Math.Max(0f, Healing.MenPerDay(_ours, GamePerDay, false, Place)) / 24f;
                int up = Math.Min(_ours.Total, (int)_savedOurs);
                _savedOurs -= (int)_savedOurs;
                _ours.Recover(up);
            }
            if (_ours.Total == 0) _savedOurs = 0f;
        }

        public string Line(int day) => string.Format(CultureInfo.InvariantCulture,
            "day {0} | {1}{2} | {3} | wounded: game {4}, ours {5} | heals a day: game {6:0.0}, ours {7:0.0} | assumed {8:0}% of new wounded badly hurt",
            day, Player ? "PLAYER " : "", Clean(Name), GamePerDay < 0f ? "starving or adrift" : Place.ToString().ToLowerInvariant(), Game, Ours,
            GamePerDay, OursPerDay, Tuning.SeriousShareUnknown * 100f);

        private static string Clean(string name) => (name ?? "?").Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ');

        /// <summary>The lines of one day: the player's party first, then those with the most wounded, and no more than Tuning.LogParties of them.</summary>
        public static List<string> Lines(IEnumerable<HealingWatch> all, int day)
        {
            List<HealingWatch> hurt = all.Where(w => !w.Over).ToList();
            return hurt.Where(w => w.Player).Concat(hurt.Where(w => !w.Player).OrderByDescending(w => Math.Max(w.Game, w.Ours))
                .ThenBy(w => w.Name, StringComparer.Ordinal).Take(Tuning.LogParties)).Select(w => w.Line(day)).ToList();
        }
    }
}
