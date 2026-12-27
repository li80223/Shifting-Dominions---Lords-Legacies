using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace RegionMovement
{
    /// <summary>
    /// Scouts protect friends: a party's scouts watch over friendly parties in its own block and every block around it.
    /// Bandit groups small enough for those scouts leave the friends alone, whether or not the scouts have found them.
    /// Bigger groups are not put off. Quest parties, and anything at sea, are left to the game.
    /// </summary>
    public static class ScoutGuard
    {
        private static string _lastDrivenOff;
        private static double _lastDrivenOffHour;

        public static void Apply(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MobileParty), "OnPartyInteraction") ?? throw new MissingMethodException("MobileParty.OnPartyInteraction"),
                          prefix: new HarmonyMethod(typeof(ScoutGuard), nameof(ContactPrefix)));
        }

        /// <summary>How many bandits the friendly scouts around a party would hold off (not counting its own), and who sends the most. Safe on worker threads.</summary>
        public static double HeldOffAround(MobileParty party, out MobileParty guard)
        {
            guard = null;
            RegionMap map = SubModule.Map;
            party = party?.AttachedTo ?? party;
            if (map == null || party == null || party.IsCurrentlyAtSea) return 0;
            int block = BlockEncounters.BlockOf(party);
            Region here = map.Regions[block];
            if (here == null) return 0;
            double total = 0, best = 0;
            Add(party, block, 0, ref total, ref best, ref guard);
            foreach (Link l in here.Links) Add(party, l.To, 1, ref total, ref best, ref guard);
            return total;
        }

        /// <summary>Whether friendly scouts keep this bandit party off its prey. Safe on worker threads.</summary>
        public static bool Deters(MobileParty bandits, MobileParty prey, out MobileParty guard)
        {
            guard = null;
            if (SubModule.Map == null || bandits == null || prey == null || !bandits.IsBandit || bandits.IsCurrentlyAtSea
                || bandits.IsCurrentlyUsedByAQuest || prey.IsCurrentlyUsedByAQuest || bandits.MapEvent != null || prey.MapEvent != null) return false;
            double held = HeldOffAround(prey, out guard);
            return held > 0 && BanditsNear(bandits, prey) <= held;
        }

        /// <summary>Bandits in the prey's block and the attackers' own: bands close together count as one group.</summary>
        private static int BanditsNear(MobileParty bandits, MobileParty prey)
        {
            int from = BlockEncounters.BlockOf(bandits), to = BlockEncounters.BlockOf(prey);
            int men = PartyStates.Men(bandits) + BanditMenIn(from, bandits);
            return from == to ? men : men + BanditMenIn(to, bandits);
        }

        private static int BanditMenIn(int block, MobileParty except)
        {
            int men = 0;
            foreach (MobileParty p in BlockEncounters.PartiesIn(block))
                if (p != except && p.IsActive && p.IsBandit && p.MapEvent == null) men += PartyStates.Men(p);
            return men;
        }

        private static void Add(MobileParty friend, int block, int distance, ref double total, ref double best, ref MobileParty guard)
        {
            foreach (MobileParty p in BlockEncounters.PartiesIn(block))
            {
                if (p == friend || !p.IsActive || p.IsBandit || p.IsVillager || p.IsCaravan || p.IsMilitia || p.IsGarrison
                    || p.IsCurrentlyAtSea || p.MapEvent != null || p.SiegeEvent != null || !Friends(p.MapFaction, friend.MapFaction)) continue;
                double held = PartyStates.HeldOffBy(p, distance);
                total += held;
                if (held > best) { best = held; guard = p; }
            }
        }

        /// <summary>The same faction, or allied kingdoms.</summary>
        private static bool Friends(IFaction a, IFaction b) =>
            a != null && b != null && (a == b || (a is Kingdom ka && b is Kingdom kb && ka.IsAllyWith(kb)));

        /// <summary>
        /// Last check when bandits reach their prey: guards may have arrived during the chase. The fight doesn't start,
        /// and the bandits pick something else to do at their next decision. Quests start their fights another way.
        /// </summary>
        private static bool ContactPrefix(MobileParty __instance, MobileParty engagingParty)
        {
            try
            {
                if (engagingParty == null || !engagingParty.IsBandit || !Deters(engagingParty, __instance, out MobileParty guard)) return true;
                // The bandits stay in contact until their next decision, so this runs every frame until then: say it once.
                double now = CampaignTime.Now.ToHours;
                bool said = _lastDrivenOff == engagingParty.StringId && Math.Abs(now - _lastDrivenOffHour) < 1;
                if (!said && (__instance == MobileParty.MainParty || __instance.AttachedTo == MobileParty.MainParty))
                {
                    _lastDrivenOff = engagingParty.StringId;
                    _lastDrivenOffHour = now;
                    InformationManager.DisplayMessage(new InformationMessage("Regions: " + guard.Name + "'s scouts drive off " + engagingParty.Name + ".", Colors.Green));
                }
                return false;
            }
            catch (Exception e)
            {
                if (MovementPatches.LastError == null) MovementPatches.LastError = engagingParty?.Name + " (guard): " + e;
                return true;
            }
        }
    }
}
