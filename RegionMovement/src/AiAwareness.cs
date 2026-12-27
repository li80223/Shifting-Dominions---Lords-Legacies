using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace RegionMovement
{
    /// <summary>
    /// Makes the game's own AI think in blocks:
    /// - distances to settlements come from block routes, so it weighs up trips by what they will really cost;
    /// - enemies it hasn't found, or that are out of reach, don't exist for it;
    /// - it doesn't chase what it can't catch;
    /// - parties on their way somewhere steer around stronger enemies they have seen.
    /// The player's map shows parties by the same rules.
    /// </summary>
    public static class AiAwareness
    {
        /// <summary>Map units per route hour, set so typical distances keep the size the AI's limits were tuned for. 0 = off.</summary>
        private static volatile float _unitsPerRouteHour;
        private static BlockDistances _distances;
        private static Dictionary<Settlement, int> _blockOfSettlement;

        // ---- Patching ----

        public static void Apply(Harmony harmony)
        {
            Type ai = typeof(DefaultMobilePartyAIModel);
            harmony.Patch(Required(AccessTools.Method(ai, "GetBestInitiativeBehavior"), "GetBestInitiativeBehavior"), transpiler: Mine(nameof(SkipUnknownTranspiler)));
            harmony.Patch(Required(AccessTools.Method(ai, "CalculateInitiativeScoresForEnemy"), "CalculateInitiativeScoresForEnemy"), postfix: Mine(nameof(ScorePostfix)));
            // War Sails' visibility model calls this one.
            harmony.Patch(Required(AccessTools.Method(typeof(DefaultMapVisibilityModel), "GetMobilePartyVisibilityAndInspectedState"), "GetMobilePartyVisibilityAndInspectedState"),
                          postfix: Mine(nameof(VisibilityPostfix)));
        }

        /// <summary>Call once every module is loaded: War Sails brings its own distance model.</summary>
        public static void ApplyDistances(Harmony harmony)
        {
            var models = new List<Type> { typeof(DefaultMapDistanceModel) };
            Type naval = AccessTools.TypeByName("NavalDLC.GameComponents.NavalDLCMapDistanceModel");
            if (naval != null) models.Add(naval);
            Type f = typeof(float).MakeByRefType(), nav = typeof(MobileParty.NavigationType);
            foreach (Type m in models)
            {
                harmony.Patch(Required(AccessTools.DeclaredMethod(m, "GetDistance", new[] { typeof(Settlement), typeof(Settlement), typeof(bool), typeof(bool), nav, f }), m.Name + " settlements"),
                              postfix: Mine(nameof(SettlementDistancePostfix)));
                harmony.Patch(Required(AccessTools.DeclaredMethod(m, "GetDistance", new[] { typeof(MobileParty), typeof(Settlement), typeof(bool), nav, f }), m.Name + " party to settlement"),
                              postfix: Mine(nameof(PartyDistancePostfix)));
            }
        }

        private static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(AiAwareness), name);

        private static MethodInfo Required(MethodInfo method, string name) => method ?? throw new MissingMethodException(name);

        // ---- Distances ----

        internal static void Reset()
        {
            _unitsPerRouteHour = 0;
            _distances = null;
            _blockOfSettlement = null;
        }

        /// <summary>Main thread, after the map loads. Returns a line for the report.</summary>
        internal static string SetUpDistances(RegionMap map)
        {
            Reset();
            var blocks = new Dictionary<Settlement, int>();
            var forts = new List<Settlement>();
            foreach (Settlement s in Settlement.All)
            {
                int face = s.GatePosition.Face.FaceIndex;
                int block = face >= 0 && face < map.FaceRegion.Length ? map.FaceRegion[face] : 0;
                if (block == 0) continue;
                blocks[s] = block;
                if (s.IsFortification) forts.Add(s);
            }

            // Compare the game's distances with ours for each fortification and its four nearest, and take the middle ratio.
            var distances = new BlockDistances(map);
            MapDistanceModel model = Campaign.Current.Models.MapDistanceModel;
            var ratios = new List<double>();
            foreach (Settlement a in forts)
            {
                var near = new List<KeyValuePair<float, Settlement>>();
                foreach (Settlement b in forts)
                {
                    if (a == b) continue;
                    float d = model.GetDistance(a, b, false, false, MobileParty.NavigationType.Default);
                    if (d > 0 && d < 1e6f) near.Add(new KeyValuePair<float, Settlement>(d, b));
                }
                near.Sort((x, y) => x.Key.CompareTo(y.Key));
                for (int i = 0; i < near.Count && i < 4; i++)
                {
                    float hours = distances.Hours(blocks[a], blocks[near[i].Value]);
                    if (hours > 0 && !float.IsInfinity(hours)) ratios.Add(near[i].Key / hours);
                }
            }
            if (ratios.Count < 20) throw new InvalidDataException("only " + ratios.Count + " settlement pairs to compare distances with");
            ratios.Sort();
            _distances = distances;
            _blockOfSettlement = blocks;
            _unitsPerRouteHour = (float)ratios[ratios.Count / 2];
            return "AI distances: " + blocks.Count + " settlements, " + ratios.Count + " pairs compared, "
                   + ratios[ratios.Count / 2].ToString("0.00") + " map units per route hour (middle 80%: "
                   + ratios[ratios.Count / 10].ToString("0.00") + " to " + ratios[ratios.Count * 9 / 10].ToString("0.00") + ")";
        }

        private static void SettlementDistancePostfix(Settlement fromSettlement, Settlement toSettlement, bool isFromPort, bool isTargetingPort,
                                                      MobileParty.NavigationType navigationCapability, ref float landRatio, ref float __result)
        {
            float scale = _unitsPerRouteHour;
            if (scale <= 0 || isFromPort || isTargetingPort || fromSettlement == null || toSettlement == null || fromSettlement == toSettlement || __result > 1e6f) return;
            // With ships allowed, only trips that are all on land anyway.
            if (navigationCapability != MobileParty.NavigationType.Default && !(navigationCapability == MobileParty.NavigationType.All && landRatio >= 0.99f)) return;
            Dictionary<Settlement, int> blocks = _blockOfSettlement;
            BlockDistances distances = _distances;
            if (blocks == null || distances == null || !blocks.TryGetValue(fromSettlement, out int a) || !blocks.TryGetValue(toSettlement, out int b) || a == b) return;
            float hours = distances.Hours(a, b);
            if (!float.IsInfinity(hours)) __result = hours * scale;
        }

        private static void PartyDistancePostfix(MobileParty fromMobileParty, Settlement toSettlement, bool isTargetingPort,
                                                 MobileParty.NavigationType customCapability, ref float __result)
        {
            float scale = _unitsPerRouteHour;
            // Trips with ships allowed ask again for the land-only distance, so they get this too.
            if (scale <= 0 || isTargetingPort || customCapability != MobileParty.NavigationType.Default || fromMobileParty.IsCurrentlyAtSea || __result > 1e6f) return;
            Dictionary<Settlement, int> blocks = _blockOfSettlement;
            BlockDistances distances = _distances;
            if (blocks == null || distances == null || !blocks.TryGetValue(toSettlement, out int to)) return;
            int from = BlockEncounters.BlockOf(fromMobileParty);
            if (from == 0 || from == to) return;
            float hours = distances.Hours(to, from);
            if (!float.IsInfinity(hours)) __result = hours * scale;
        }

        // ---- Who the AI notices and chases ----

        /// <summary>In the loop over nearby enemies, "should be ignored" also covers enemies not found or out of reach.</summary>
        private static IEnumerable<CodeInstruction> SkipUnknownTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo ignored = Required(AccessTools.PropertyGetter(typeof(MobileParty), "ShouldBeIgnored"), "MobileParty.ShouldBeIgnored");
            MethodInfo skip = AccessTools.Method(typeof(AiAwareness), nameof(ShouldSkip));
            int found = 0;
            var result = new List<CodeInstruction>();
            foreach (CodeInstruction ins in instructions)
            {
                if (!ins.Calls(ignored)) { result.Add(ins); continue; }
                found++;
                var first = new CodeInstruction(OpCodes.Ldarg_1); // the party deciding
                ins.MoveLabelsTo(first);
                result.Add(first);
                result.Add(new CodeInstruction(OpCodes.Call, skip));
            }
            if (found != 1) throw new InvalidOperationException("expected one ShouldBeIgnored check in the AI's enemy loop, found " + found);
            return result;
        }

        public static bool ShouldSkip(MobileParty enemy, MobileParty actor)
        {
            if (enemy.ShouldBeIgnored) return true;
            if (SubModule.Map == null) return false;
            try { return !BlockEncounters.MayEngage(actor, enemy) || !PartyStates.Knows(actor, enemy); }
            catch (Exception e) { Report(actor, e); return false; }
        }

        /// <summary>
        /// Close by, the game scores an attack 100 times higher whatever the speeds. Not when the enemy would just slip away,
        /// and bandits leave alone what friendly scouts protect.
        /// </summary>
        private static void ScorePostfix(MobileParty mobileParty, MobileParty enemyParty, ref float attackScore)
        {
            if (attackScore <= 0f || SubModule.Map == null) return;
            try { if (!PartyStates.CanCatch(mobileParty, enemyParty) || ScoutGuard.Deters(mobileParty, enemyParty, out _)) attackScore = 0f; }
            catch (Exception e) { Report(mobileParty, e); }
        }

        /// <summary>The player only sees parties their own party has found. Never shows more than the game would.</summary>
        private static void VisibilityPostfix(MobileParty mobileParty, ref bool isVisible, ref bool isInspected)
        {
            MobileParty main = MobileParty.MainParty;
            if (!isVisible || SubModule.Map == null || main == null || !main.IsActive || mobileParty == main) return;
            try
            {
                if (PartyStates.Knows(main, mobileParty)) return;
                isVisible = false;
                isInspected = false;
            }
            catch (Exception e) { Report(mobileParty, e); }
        }

        private static void Report(MobileParty party, Exception e)
        {
            if (MovementPatches.LastError == null) MovementPatches.LastError = party?.Name + " (awareness): " + e;
        }

        // ---- Dangers on the road ----

        /// <summary>The blocks up to two away where a party has seen an enemy that is stronger and looking for a fight.</summary>
        internal sealed class DangerSense : IDangerSense
        {
            public MobileParty Party;

            public void Collect(int block, ICollection<int> dangerous)
            {
                RegionMap map = SubModule.Map;
                Region here = map?.Regions[block];
                if (here == null) return;
                float own = PartyStates.Strength(Party);
                var done = new HashSet<int> { block };
                foreach (Link l in here.Links)
                {
                    if (done.Add(l.To)) Check(l.To, own, dangerous);
                    foreach (Link l2 in map.Regions[l.To].Links)
                        if (done.Add(l2.To)) Check(l2.To, own, dangerous);
                }
            }

            private void Check(int block, float own, ICollection<int> dangerous)
            {
                foreach (MobileParty other in BlockEncounters.PartiesIn(block))
                {
                    if (!other.IsActive || other.Aggressiveness < 0.1f || other.ShouldBeIgnored
                        || !FactionManager.IsAtWarAgainstFaction(other.MapFaction, Party.MapFaction)) continue;
                    if (PartyStates.Strength(other) <= own || !PartyStates.Knows(Party, other)) continue;
                    dangerous.Add(block);
                    return;
                }
            }
        }
    }
}
