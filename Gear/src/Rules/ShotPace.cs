using System;
using System.Collections.Generic;
using System.Globalization;

namespace OverhaulGear.Rules
{
    /// <summary>
    /// What a bow or crossbow in this man's hands does to the game's own speeds. Factors; 1 = the game as it is. The game already has a speed for
    /// each item and more for skill, so only what it doesn't know is in here: a bow too strong for the man, and how a crossbow is spanned.
    /// </summary>
    public readonly struct ShotPace
    {
        /// <summary>
        /// On the speed of the arrow. The game's damage goes with the square of the speed on impact against the item's own, so this alone takes the
        /// power off the hit as well (Draw.Power). Whoever uses it must not take Power off a second time.
        /// </summary>
        public readonly float ArrowSpeed;
        /// <summary>On the speed of drawing, and of reloading.</summary>
        public readonly float DrawSpeed, ReloadSpeed;

        public ShotPace(float arrowSpeed, float drawSpeed, float reloadSpeed) { ArrowSpeed = arrowSpeed; DrawSpeed = drawSpeed; ReloadSpeed = reloadSpeed; }

        public static ShotPace Of(RangedStats bow, float skill, float strength = 0f)
        {
            // A crossbow spanned by hand keeps the game's time. The man's skill is in the game's reload speed already.
            if (bow.Spanning != Spanning.None) return new ShotPace(1f, 1f, Tuning.SpanSeconds[(int)Spanning.Hand] / Tuning.SpanSeconds[(int)bow.Spanning]);
            Draw draw = Draw.Of(bow, skill, strength);
            // As in Draw.ReadySeconds: drawing takes (0.5 + effort), and up to his limit that is the game's own time.
            return new ShotPace((float)Math.Sqrt(draw.Power), draw.Effort > 1f ? 1.5f / (0.5f + draw.Effort) : 1f, 1f);
        }
    }

    /// <summary>Times between two shots of the same man with the same weapon: the shortest for each weapon is about what loading it takes.</summary>
    public sealed class ShotTimes
    {
        private readonly Dictionary<int, (string Weapon, float Time)> _last = new Dictionary<int, (string, float)>();
        private readonly SortedDictionary<string, (int Shots, float Shortest)> _weapons = new SortedDictionary<string, (int, float)>(StringComparer.Ordinal);

        public void Shot(int man, string weapon, float time)
        {
            if (!_weapons.TryGetValue(weapon, out var w)) w = (0, float.MaxValue);
            if (_last.TryGetValue(man, out var before) && before.Weapon == weapon && time > before.Time) w.Shortest = Math.Min(w.Shortest, time - before.Time);
            _weapons[weapon] = (w.Shots + 1, w.Shortest);
            _last[man] = (weapon, time);
        }

        /// <summary>The number may belong to somebody else from now on.</summary>
        public void Forget(int man) => _last.Remove(man);

        public IEnumerable<string> Lines()
        {
            foreach (var w in _weapons)
                yield return w.Key + ": " + w.Value.Shots + " shots" + (w.Value.Shortest < float.MaxValue ? ", shortest time between two " + w.Value.Shortest.ToString("0.0", CultureInfo.InvariantCulture) + " s" : "");
        }
    }
}
