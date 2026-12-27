using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;

namespace RegionMovement
{
    /// <summary>
    /// Every party's stance, scouts and time in its block, and from those: who knows about whom, and who can catch whom.
    /// The queries are safe on the game's worker threads. In memory only: time in a block restarts when a save is loaded.
    /// </summary>
    public static class PartyStates
    {
        private const int RefreshPerUpdate = 150;

        private static ConditionalWeakTable<MobileParty, PartyConduct> _conduct = new ConditionalWeakTable<MobileParty, PartyConduct>();
        private static int _turn;

        public static PartyConduct Of(MobileParty party) => _conduct.GetOrCreateValue(party);

        public static void SetStance(MobileParty party, PartyStance stance)
        {
            PartyConduct c = Of(party);
            c.Auto = false;
            c.Stance = stance;
            c.Traits = null; // recounted on the next update
        }

        /// <summary>Sets how many men scout, kept between 0 and the party's fit men.</summary>
        public static void SetScouts(MobileParty party, int scouts)
        {
            int fit = party?.MemberRoster?.TotalHealthyCount ?? 0;
            PartyConduct c = Of(party);
            c.Auto = false;
            c.Scouts = scouts < 0 ? 0 : scouts > fit ? fit : scouts;
            c.Traits = null;
        }

        /// <summary>Blocks apart for two parties: 0 = same block, 1 = neighbours, 2 = one between, -1 if further.</summary>
        public static int BlocksApart(MobileParty a, MobileParty b) =>
            ScoutingRules.BlocksApart(SubModule.Map, BlockEncounters.BlockOf(a), BlockEncounters.BlockOf(b));

        /// <summary>Whether the two parties' scout screens touch, so their scouts could clash.</summary>
        public static bool ScreensTouch(MobileParty a, MobileParty b) =>
            ScoutingRules.ScreensTouch(BlocksApart(a, b), Of(a), Of(b));

        /// <summary>
        /// Whether <paramref name="looker"/> has found <paramref name="other"/>. Friends, fights, sieges, parties in settlements,
        /// quest parties and anything at sea count as known: the block rules for hiding are for armies on land.
        /// </summary>
        public static bool Knows(MobileParty looker, MobileParty other)
        {
            RegionMap map = SubModule.Map;
            if (map == null || looker == null || other == null) return true;
            looker = looker.AttachedTo ?? looker;
            other = other.AttachedTo ?? other;
            if (looker == other || looker.IsCurrentlyAtSea || other.IsCurrentlyAtSea || other.MapEvent != null || other.SiegeEvent != null
                || other.CurrentSettlement != null || other.IsCurrentlyUsedByAQuest || looker.MapFaction == other.MapFaction) return true;
            if (!_conduct.TryGetValue(looker, out PartyConduct lc) || !_conduct.TryGetValue(other, out PartyConduct oc)) return true;
            PartyTraits lt = lc.Traits, ot = oc.Traits;
            int from = BlockEncounters.BlockOf(looker), to = BlockEncounters.BlockOf(other);
            if (lt == null || ot == null || from == 0 || to == 0) return true; // not counted yet: as the game has it
            return ScoutingRules.Sees(map, lt, from, lc.HoursIn(from, CampaignTime.Now.ToHours), Campaign.Current.IsNight, ot, to);
        }

        /// <summary>
        /// Whether <paramref name="chaser"/> could bring <paramref name="quarry"/> to a fight. A party only slips away if it is weaker,
        /// free to move and has seen the chaser coming; then the chaser needs the speed, and big bodies need more of it.
        /// </summary>
        public static bool CanCatch(MobileParty chaser, MobileParty quarry)
        {
            if (SubModule.Map == null || chaser == null || quarry == null) return true;
            chaser = chaser.AttachedTo ?? chaser;
            quarry = quarry.AttachedTo ?? quarry;
            if (chaser.IsCurrentlyAtSea || quarry.IsCurrentlyAtSea || quarry.MapEvent != null || quarry.SiegeEvent != null
                || quarry.CurrentSettlement != null || quarry.IsCurrentlyUsedByAQuest) return true;
            float chaserSpeed = chaser.LastCalculatedBaseSpeed, quarrySpeed = quarry.LastCalculatedBaseSpeed;
            if (chaserSpeed < 0.1f || quarrySpeed < 0.1f) return true; // not worked out yet
            if (ScoutingRules.CanCatch(chaserSpeed, Men(chaser), quarrySpeed, Men(quarry))) return true;
            return Strength(quarry) >= Strength(chaser) || !Knows(quarry, chaser);
        }

        /// <summary>How well the party looks into its own block now, and how well hidden it is there. False if not counted yet.</summary>
        public static bool TryRate(MobileParty party, out double detection, out double stealth)
        {
            detection = stealth = 0;
            RegionMap map = SubModule.Map;
            party = party?.AttachedTo ?? party;
            if (map == null || party == null || !_conduct.TryGetValue(party, out PartyConduct c) || c.Traits == null) return false;
            int block = BlockEncounters.BlockOf(party);
            Region r = map.Regions[block];
            if (r == null) return false;
            PartyTraits t = c.Traits;
            detection = ScoutingRules.Detection(t, 0, c.HoursIn(block, CampaignTime.Now.ToHours), Campaign.Current.IsNight);
            stealth = ScoutingRules.Stealth(t, r.Cover, ScoutingRules.HomeShare(r, t.Culture));
            return true;
        }

        /// <summary>How many bandits this party's scouts keep off friends that many blocks away; 0 if not counted yet.</summary>
        public static double HeldOffBy(MobileParty party, int distance) =>
            _conduct.TryGetValue(party, out PartyConduct c) ? ScoutingRules.BanditsHeldOff(c.Traits, distance) : 0;

        public static int Men(MobileParty p) => Leads(p) ? p.Army.TotalManCount : p.MemberRoster.TotalManCount;

        public static float Strength(MobileParty p) => Leads(p) ? p.Army.EstimatedStrength : p.Party.EstimatedStrength;

        private static bool Leads(MobileParty p) => p.Army != null && p.Army.LeaderParty == p;

        internal static void Reset()
        {
            _conduct = new ConditionalWeakTable<MobileParty, PartyConduct>();
            _turn = 0;
        }

        /// <summary>Main thread: notes who changed block, and recounts a share of the parties each time.</summary>
        internal static void Update()
        {
            if (SubModule.Map == null || Campaign.Current == null) return;
            double now = CampaignTime.Now.ToHours;
            List<MobileParty> all = Campaign.Current.MobileParties;
            int rounds = System.Math.Max(1, all.Count / RefreshPerUpdate);
            _turn = (_turn + 1) % rounds;
            for (int i = 0; i < all.Count; i++)
            {
                MobileParty p = all[i];
                if (!p.IsActive || p.AttachedTo != null || p.IsGarrison || p.IsMilitia) continue;
                PartyConduct c = Of(p);
                int block = BlockEncounters.BlockOf(p);
                if (block != 0 && block != c.Block)
                {
                    c.EnteredHour = now;
                    c.Block = block;
                }
                if (c.Traits == null || i % rounds == _turn) c.Traits = Count(p, c);
            }
        }

        private static PartyTraits Count(MobileParty p, PartyConduct c)
        {
            var t = new PartyTraits { Culture = p.MapFaction?.Culture?.StringId, Local = p.IsVillager || p.IsPatrolParty };
            int fit = 0;
            Add(p, t, ref fit);
            if (Leads(p)) foreach (MobileParty member in p.AttachedParties) Add(member, t, ref fit);
            if (c.Auto)
            {
                c.Stance = p.IsPatrolParty ? PartyStance.Screening : PartyStance.Marching;
                c.Scouts = ScoutingRules.DefaultScouts(fit, p.IsPatrolParty);
            }
            t.Stance = c.Stance;
            t.Scouts = System.Math.Min(c.Scouts, fit);
            // The game's spotting range over its base for the hour: what is left is scouting skill and perks.
            float baseRange = Campaign.Current.Models.MapVisibilityModel.GetPartySeeingRangeBase(p);
            t.Sight = baseRange > 0 ? System.Math.Max(0.5, System.Math.Min(2.5, p.SeeingRange / baseRange)) : 1;
            return t;
        }

        private static void Add(MobileParty p, PartyTraits t, ref int fit)
        {
            ItemRoster items = p.ItemRoster;
            t.Men += p.MemberRoster.TotalManCount;
            t.Mounted += p.Party.NumberOfMenWithHorse;
            t.SpareMounts += items.NumberOfMounts;
            t.Beasts += items.NumberOfPackAnimals + items.NumberOfLivestockAnimals;
            fit += p.MemberRoster.TotalHealthyCount;
        }
    }
}
