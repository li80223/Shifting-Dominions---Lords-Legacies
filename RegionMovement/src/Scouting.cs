using System;

namespace RegionMovement
{
    /// <summary>How a party is conducting itself. There is no control for it yet: patrols screen, everyone else marches.</summary>
    public enum PartyStance
    {
        /// <summary>Default: moving or waiting normally.</summary>
        Marching,
        /// <summary>Scouts pushed out into neighbouring blocks: more vision, more scout-on-scout clashes.</summary>
        Screening,
        /// <summary>Keeping low: harder to find, scouts held in close (planned: slower movement).</summary>
        Hiding,
        /// <summary>Stopped and resting (planned: recovery, but easier to surprise).</summary>
        Camped
    }

    /// <summary>
    /// What matters about a party for seeing and being seen, copied from its rosters now and then.
    /// Never changed after it is made, so worker threads can read it. An army counts as one party.
    /// </summary>
    public sealed class PartyTraits
    {
        public int Men;
        public int Mounted;      // men with their own horse
        public int SpareMounts;  // riding horses in the baggage: scouts get these
        public int Beasts;       // pack animals and livestock
        public int Scouts;
        public PartyStance Stance;
        /// <summary>The game's own spotting bonus (scouting skill and perks): 1 = no bonus.</summary>
        public double Sight = 1;
        /// <summary>Villagers and patrols know the country they work in.</summary>
        public bool Local;
        public string Culture;
    }

    /// <summary>A party's stance and state. Kept in memory only for now, so it restarts when a save is loaded.</summary>
    public sealed class PartyConduct
    {
        public PartyStance Stance = PartyStance.Marching;

        /// <summary>Men sent out as scouts. More scouts see more but run into enemy scouts more often.</summary>
        public int Scouts;

        /// <summary>Scouts and stance follow the defaults until someone sets them.</summary>
        public bool Auto = true;

        internal volatile PartyTraits Traits;
        internal volatile int Block;
        internal double EnteredHour;

        /// <summary>Campaign hours this party has been in <paramref name="block"/>; 0 when it has only just arrived.</summary>
        internal double HoursIn(int block, double now) => Block == block ? Math.Max(0, now - EnteredHour) : 0;
    }

    /// <summary>
    /// Who sees whom and who can catch whom. All numbers are first guesses, meant to be tuned.
    /// A party is seen when the looker's Detection reaches its Stealth: no dice, so nothing flickers.
    /// Game-independent and thread-safe.
    /// </summary>
    public static class ScoutingRules
    {
        // ---- Seeing ----

        /// <summary>What any party notices by itself.</summary>
        public const double BodySight = 6.5;
        /// <summary>Added per square root of scouts, times the stance factor.</summary>
        public const double ScoutSight = 3;
        /// <summary>Staying in a block raises detection by up to this much (1 = doubles it)...</summary>
        public const double SearchGain = 1;
        /// <summary>...getting 63% of the way there in this many hours on foot, or on horseback.</summary>
        public const double SearchHoursOnFoot = 4, SearchHoursMounted = 2.5;
        public const double LocalKnowledge = 1.4;
        public const double NightSight = 0.5;
        /// <summary>How much carries to the next block, and the one after that: for the main body and for scouts.</summary>
        private static readonly double[] BodyReach = { 1, 0.3, 0.15 }, ScoutReach = { 1, 0.7, 0.3 };
        public const int MaxSight = 2;

        /// <summary>How well a party looks into a block <paramref name="distance"/> blocks away (0 = its own).</summary>
        /// <param name="hoursInBlock">How long it has been in its own block: the longer, the better it knows the surroundings.</param>
        public static double Detection(PartyTraits t, int distance, double hoursInBlock, bool night)
        {
            if (distance < 0 || distance > MaxSight) return 0;
            bool held = t.Stance == PartyStance.Hiding || t.Stance == PartyStance.Camped;
            double scouts = distance > 0 && held ? 0 : ScoutSight * Math.Sqrt(Math.Max(0, t.Scouts)) * StanceFactor(t.Stance);
            double seen = BodySight * BodyReach[distance] + scouts * ScoutReach[distance];

            double riding = t.Scouts > 0 ? Math.Min(1, (t.Mounted + t.SpareMounts) / (double)t.Scouts) : 0;
            double searchHours = SearchHoursOnFoot + (SearchHoursMounted - SearchHoursOnFoot) * riding;
            seen *= 1 + SearchGain * (1 - Math.Exp(-Math.Max(0, hoursInBlock) / searchHours));
            return seen * t.Sight * (t.Local ? LocalKnowledge : 1) * (night ? NightSight : 1);
        }

        internal static double StanceFactor(PartyStance s) =>
            s == PartyStance.Screening ? 1.0 : s == PartyStance.Marching ? 0.6 : s == PartyStance.Camped ? 0.8 : 0.3;

        // ---- Hiding ----

        /// <summary>
        /// The camouflage rating. Down with men, beasts of burden and horses; up with cover, home terrain, a hiding stance,
        /// and scouts (the army is split into smaller groups).
        /// </summary>
        /// <param name="cover">0 = open ground, 1 = thick forest.</param>
        /// <param name="homeShare">Share of the block that is the culture's home terrain, 0 to 1.</param>
        public static double Stealth(PartyTraits t, double cover, double homeShare)
        {
            int men = Math.Max(1, t.Men);
            double bulk = men + 2.0 * t.Beasts + 0.5 * (t.Mounted + t.SpareMounts);
            bulk /= 1 + 2 * Math.Min(0.5, Math.Max(0, t.Scouts) / (double)men);
            double ground = 0.6 + 0.9 * Math.Max(0, Math.Min(1, cover));
            double home = 1 + 0.25 * Math.Max(0, Math.Min(1, homeShare));
            double stance = t.Stance == PartyStance.Hiding ? 1.5 : t.Stance == PartyStance.Camped ? 1.1 : 1;
            return 100 / Math.Sqrt(bulk + 30) * ground * home * stance;
        }

        /// <summary>The terrain a culture hides best in (TerrainType number), 0 for none.</summary>
        public static int HomeTerrain(string culture)
        {
            switch (culture)
            {
                case "battania": case "sturgia": case "nord": case "vakken": case "forest_bandits": case "mountain_bandits": return 4;
                case "aserai": case "darshi": case "desert_bandits": return 2;
                case "khuzait": case "steppe_bandits": return 5;
                case "empire": case "vlandia": case "looters": return 1;
                default: return 0;
            }
        }

        public static double HomeShare(Region block, string culture)
        {
            int home = HomeTerrain(culture);
            return home == 4 ? block.ForestShare : home == 2 ? block.DesertShare : home == 5 ? block.SteppeShare : home == 1 ? block.PlainShare : 0;
        }

        /// <summary>Whether a looker in one block sees a party in another (or the same) one.</summary>
        public static bool Sees(RegionMap map, PartyTraits looker, int lookerBlock, double hoursInBlock, bool night, PartyTraits other, int otherBlock)
        {
            int apart = BlocksApart(map, lookerBlock, otherBlock);
            if (apart < 0) return false;
            Region r = map.Regions[otherBlock];
            return Detection(looker, apart, hoursInBlock, night) >= Stealth(other, r.Cover, HomeShare(r, other.Culture));
        }

        // ---- Unwieldiness: catching a party that doesn't want to be caught ----

        /// <summary>Up to this many men move like a scouting party. Bigger bodies are ever clumsier at pinning a small one down.</summary>
        public const int ScoutingPartyMen = 40;
        /// <summary>Extra speed needed for every doubling in size.</summary>
        public const double EdgePerDoubling = 0.1;

        /// <summary>How many times faster than its quarry a chaser must be. Its speed already carries its size, baggage and horses.</summary>
        public static double SpeedEdgeNeeded(int chaserMen, int quarryMen) =>
            1 + EdgePerDoubling * Math.Log(Math.Max(1, chaserMen / (double)Math.Max(ScoutingPartyMen, quarryMen)), 2);

        public static bool CanCatch(double chaserSpeed, int chaserMen, double quarrySpeed, int quarryMen) =>
            chaserSpeed >= quarrySpeed * SpeedEdgeNeeded(chaserMen, quarryMen);

        // ---- Scouts ----

        /// <summary>Scouts a party sends out unless told otherwise: half of a patrol, else a tenth, a few at least.</summary>
        public static int DefaultScouts(int fitMen, bool patrol) =>
            patrol ? Math.Min(30, fitMen / 2) : Math.Min(25, Math.Max(fitMen / 10, Math.Min(5, (fitMen + 1) / 2)));

        /// <summary>Bandits each scout holds off when the party is screening (fewer in other stances).</summary>
        public const double BanditsPerScout = 2;

        /// <summary>
        /// How many bandits a party's scouts keep off friends <paramref name="distance"/> blocks away: its own block and
        /// all those around it. Nothing further, and nothing at all while hiding.
        /// </summary>
        public static double BanditsHeldOff(PartyTraits t, int distance)
        {
            if (t == null || distance < 0 || distance > 1 || t.Stance == PartyStance.Hiding || (distance == 1 && t.Stance == PartyStance.Camped)) return 0;
            return BanditsPerScout * Math.Max(0, t.Scouts) * StanceFactor(t.Stance);
        }

        /// <summary>Clash rate per hour per sqrt(scouts A × scouts B) while two screens touch.</summary>
        public const double ClashRate = 0.05;

        /// <summary>How many blocks out a party's scouts are: 0 = its own block, 1 = its neighbours too.</summary>
        public static int ScreenReach(PartyConduct c) =>
            c != null && c.Scouts > 0 && c.Stance != PartyStance.Hiding && c.Stance != PartyStance.Camped ? 1 : 0;

        /// <summary>Whether two parties' screens touch: they share a block, or one screen reaches the other's.</summary>
        public static bool ScreensTouch(int blocksApart, PartyConduct a, PartyConduct b) =>
            blocksApart >= 0 && blocksApart <= ScreenReach(a) + ScreenReach(b);

        /// <summary>Chance that scouts clash within <paramref name="hours"/> while the screens touch. No scouts on either side, no clash. Not used yet.</summary>
        public static double ClashChance(PartyConduct a, PartyConduct b, double hours)
        {
            int sa = a?.Scouts ?? 0, sb = b?.Scouts ?? 0;
            if (sa <= 0 || sb <= 0) return 0;
            return 1 - Math.Exp(-ClashRate * Math.Sqrt((double)sa * sb) * Math.Max(0, hours));
        }

        /// <summary>Blocks apart by any border (walk, sail, shore, port): 0, 1 or 2; -1 if further or unknown. Allocates nothing.</summary>
        public static int BlocksApart(RegionMap map, int a, int b)
        {
            if (map == null || a <= 0 || b <= 0 || a >= map.Regions.Length || b >= map.Regions.Length) return -1;
            if (a == b) return 0;
            Region ra = map.Regions[a];
            if (ra == null || map.Regions[b] == null) return -1;
            if (ra.LinkTo(b) != null) return 1;
            foreach (Link l in ra.Links)
                if (map.Regions[l.To].LinkTo(b) != null) return 2;
            return -1;
        }
    }
}
