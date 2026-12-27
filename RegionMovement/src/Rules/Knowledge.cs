using System;
using System.Collections.Generic;

namespace RegionMovement
{
    /// <summary>What one party knows about another (DESIGN.md 2.4).</summary>
    public enum Intel
    {
        None,
        /// <summary>Something is in that block.</summary>
        Presence,
        /// <summary>Who it is and about how many.</summary>
        Size,
        /// <summary>The troop list.</summary>
        Full
    }

    public enum Weather { Clear, Rain, Storm, Snow }

    public enum NewsSharing
    {
        /// <summary>Everyone knows only what they saw.</summary>
        Nobody,
        /// <summary>News spreads through the faction at a rider's pace.</summary>
        FactionByRider,
        /// <summary>The whole faction knows at once.</summary>
        FactionAtOnce
    }

    public struct Sighting
    {
        public Intel Level;
        public int Block;
        public double Hour;
        /// <summary>The guess at its size; 0 when only its presence is known.</summary>
        public int Men;
    }

    /// <summary>Looking, guessing and tracks. No dice: the same situation always gives the same answer.</summary>
    public static class KnowledgeRules
    {
        public static double WeatherSight(Weather w, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return w == Weather.Rain ? s.RainSight : w == Weather.Storm ? s.StormSight : w == Weather.Snow ? s.SnowSight : 1;
        }

        /// <summary>Size and Full are what the running mod calls seen; Presence is new and lies just below it.</summary>
        public static Intel Level(double lookout, double camouflage, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            double ratio = lookout / Math.Max(0.01, camouflage);
            return ratio >= s.FullAt ? Intel.Full : ratio >= 1 ? Intel.Size : ratio >= s.PresenceAt ? Intel.Presence : Intel.None;
        }

        public static Intel Look(RegionMap map, FieldParty looker, FieldParty other, bool night, Weather weather = Weather.Clear, PlanSettings s = null)
        {
            int apart = ScoutingRules.BlocksApart(map, looker.Block, other.Block);
            if (apart < 0) return Intel.None;
            Region r = map.Regions[other.Block];
            return Level(ScoutingRules.Detection(looker.Traits, apart, looker.HoursInBlock, night) * WeatherSight(weather, s),
                         ScoutingRules.Stealth(other.Traits, r.Cover, ScoutingRules.HomeShare(r, other.Traits.Culture)), s);
        }

        /// <summary>The number a party would report: nothing, a round guess, or the truth. The same pair always gets the same guess.</summary>
        public static int GuessMen(string looker, string other, int men, Intel level, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (level < Intel.Size) return 0;
            if (level == Intel.Full) return men;
            double guess = men * (1 + s.SizeError * (2 * Dice.Fixed(looker, other) - 1));
            int step = guess < 30 ? 5 : guess < 200 ? 10 : 50;
            return Math.Max(step, (int)Math.Round(guess / step) * step);
        }

        /// <summary>Whether tracks in the looker's own block still tell that a party passed: presence at most.</summary>
        public static Intel Tracks(PartyTraits looker, int menPassed, double hoursOld, Weather since = Weather.Clear, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            double life = s.TrackHours * Math.Sqrt(Math.Max(0, menPassed) / 100.0) * looker.Sight
                          * (since == Weather.Snow ? s.TrackSnow : since == Weather.Rain || since == Weather.Storm ? s.TrackRain : 1);
            return hoursOld >= 0 && hoursOld < life ? Intel.Presence : Intel.None;
        }

        /// <summary>Hours until a friend knows, given the march between them; infinity = never.</summary>
        public static double NewsHours(double marchHours, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return s.Sharing == NewsSharing.FactionAtOnce ? 0 : s.Sharing == NewsSharing.Nobody ? double.PositiveInfinity : marchHours * s.RiderHours;
        }
    }

    /// <summary>What one party has seen or been told, fading with time. Main thread only.</summary>
    public sealed class KnowledgeBook
    {
        private readonly Dictionary<string, Sighting> _seen = new Dictionary<string, Sighting>();

        /// <summary>A vaguer sighting never wipes out a better one that hasn't faded.</summary>
        public void Note(string id, Sighting sighting, PlanSettings s = null)
        {
            if (sighting.Level == Intel.None) return;
            if (_seen.TryGetValue(id, out Sighting old) && (old.Hour > sighting.Hour || Faded(old, sighting.Hour, s) > sighting.Level)) return;
            _seen[id] = sighting;
        }

        /// <summary>What is still known now: the level fades, the last block stays.</summary>
        public Sighting Of(string id, double now, PlanSettings s = null)
        {
            if (!_seen.TryGetValue(id, out Sighting x)) return default;
            x.Level = Faded(x, now, s);
            return x.Level == Intel.None ? default : x;
        }

        /// <summary>How many blocks away from the last sighting it could be by now.</summary>
        public static int CouldHaveMoved(Sighting x, double now, double hoursPerBlock = 2.2) => (int)Math.Ceiling(Math.Max(0, now - x.Hour) / hoursPerBlock - 1e-9);

        /// <summary>Hands on everything that a rider could have brought by now.</summary>
        public void TellTo(KnowledgeBook friend, double now, double marchHours, PlanSettings s = null)
        {
            double takes = KnowledgeRules.NewsHours(marchHours, s);
            foreach (KeyValuePair<string, Sighting> kv in _seen)
                if (now - kv.Value.Hour >= takes) friend.Note(kv.Key, kv.Value, s);
        }

        public void Forget(double now, PlanSettings s = null)
        {
            var gone = new List<string>();
            foreach (KeyValuePair<string, Sighting> kv in _seen) if (Faded(kv.Value, now, s) == Intel.None) gone.Add(kv.Key);
            foreach (string id in gone) _seen.Remove(id);
        }

        public int Count => _seen.Count;

        private static Intel Faded(Sighting x, double now, PlanSettings s)
        {
            s = s ?? PlanSettings.Current;
            double age = now - x.Hour;
            Intel level = x.Level;
            if (level == Intel.Full) { if (age < s.FullFades) return level; age -= s.FullFades; level = Intel.Size; }
            if (level == Intel.Size) { if (age < s.SizeFades) return level; age -= s.SizeFades; level = Intel.Presence; }
            return level == Intel.Presence && age < s.PresenceFades ? level : Intel.None;
        }
    }

    /// <summary>Getting past people unseen.</summary>
    public static class SneakRules
    {
        /// <summary>The blocks where at least one watcher would find the mover, were it to walk in now.</summary>
        public static HashSet<int> Watched(RegionMap map, FieldParty mover, IEnumerable<FieldParty> watchers, bool night, Weather weather = Weather.Clear, PlanSettings s = null)
        {
            var found = new HashSet<int>();
            double sight = KnowledgeRules.WeatherSight(weather, s);
            foreach (FieldParty w in watchers)
            {
                Region at = map.Regions[w.Block];
                if (at == null) continue;
                var near = new HashSet<int> { w.Block };
                foreach (Link l in at.Links) { near.Add(l.To); foreach (Link l2 in map.Regions[l.To].Links) near.Add(l2.To); }
                foreach (int block in near)
                {
                    Region r = map.Regions[block];
                    if (!r.IsLand || found.Contains(block)) continue;
                    double seen = ScoutingRules.Detection(w.Traits, ScoutingRules.BlocksApart(map, w.Block, block), w.HoursInBlock, night) * sight;
                    if (seen >= ScoutingRules.Stealth(mover.Traits, r.Cover, ScoutingRules.HomeShare(r, mover.Traits.Culture))) found.Add(block);
                }
            }
            return found;
        }

        /// <summary>A way that keeps out of the watched blocks where a fair detour allows it; null if there is none on foot.</summary>
        /// <param name="exposed">The watched blocks it still goes through.</param>
        public static List<int> Route(RegionMap map, FieldParty mover, int goal, ICollection<int> watched, out int exposed, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            exposed = 0;
            List<int> route = RegionRoute.Find(map, mover.Block, goal, watched, s.SneakDetourHours);
            if (route != null) foreach (int b in route) if (b != mover.Block && watched.Contains(b)) exposed++;
            return route;
        }
    }
}
