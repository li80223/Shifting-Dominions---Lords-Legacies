using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace RegionMovement
{
    /// <summary>
    /// Who is in which block, and the rules for parties interacting there. This is the API other features
    /// (scouting, sneaking, ambush) and other mods build on.
    ///
    /// Thread rules: <see cref="BlockOf"/>, <see cref="AreNeighbours"/>, <see cref="InReach"/>, <see cref="MayEngage"/> and <see cref="PartiesIn"/>
    /// are safe on the game's worker threads (the AI calls MayEngage there, so rules must be too).
    /// Everything else, and every event, is main thread only.
    /// </summary>
    public static class BlockEncounters
    {
        /// <summary>
        /// A rule on whether <paramref name="actor"/> may engage, chase or flee from <paramref name="target"/>.
        /// Return true to allow, false to forbid, or null for no opinion. Rules are asked newest first; the first
        /// opinion wins, and with none the default applies: same or neighbouring block.
        /// Called on worker threads, often: keep it fast and read-only.
        /// </summary>
        public delegate bool? EngageRule(MobileParty actor, MobileParty target);

        private static EngageRule[] _rules = new EngageRule[0];
        private static readonly object RulesLock = new object();

        /// <summary>A party moved from one block to another (0 = off the map: in a settlement, in an army, gone).</summary>
        public static event Action<MobileParty, int, int> BlockChanged;

        /// <summary>A party arrived in a block where another party already was: (arriving party, party already there).</summary>
        public static event Action<MobileParty, MobileParty> PartiesMet;

        private static Dictionary<MobileParty, int> _blockOf = new Dictionary<MobileParty, int>();
        // Replaced whole on every update and never changed afterwards, so worker threads can read it.
        private static volatile Dictionary<int, List<MobileParty>> _partiesIn = new Dictionary<int, List<MobileParty>>();
        private static readonly List<MobileParty> Empty = new List<MobileParty>();
        private static bool _primed;

        public static void AddEngageRule(EngageRule rule)
        {
            lock (RulesLock)
            {
                var next = new EngageRule[_rules.Length + 1];
                next[0] = rule;
                Array.Copy(_rules, 0, next, 1, _rules.Length);
                _rules = next;
            }
        }

        public static void RemoveEngageRule(EngageRule rule)
        {
            lock (RulesLock) _rules = Array.FindAll(_rules, r => r != rule);
        }

        /// <summary>The block a party is on: an army member counts as being where its army is. 0 if unknown.</summary>
        public static int BlockOf(MobileParty party)
        {
            RegionMap map = SubModule.Map;
            if (map == null || party == null) return 0;
            MobileParty where = party.AttachedTo ?? party;
            int face = where.CurrentNavigationFace.FaceIndex;
            return face >= 0 && face < map.FaceRegion.Length ? map.FaceRegion[face] : 0;
        }

        /// <summary>Same block, or blocks that share a border (on foot, by water or at a shore or port).</summary>
        public static bool AreNeighbours(int a, int b)
        {
            RegionMap map = SubModule.Map;
            if (map == null || a <= 0 || b <= 0) return false;
            return a == b || map.Regions[a]?.LinkTo(b) != null;
        }

        public static bool InReach(MobileParty a, MobileParty b) => AreNeighbours(BlockOf(a), BlockOf(b));

        /// <summary>Whether the rules let <paramref name="actor"/> engage, chase or flee from <paramref name="target"/>.</summary>
        public static bool MayEngage(MobileParty actor, MobileParty target)
        {
            EngageRule[] rules = _rules;
            for (int i = 0; i < rules.Length; i++)
            {
                bool? say = rules[i](actor, target);
                if (say.HasValue) return say.Value;
            }
            return InReach(actor, target);
        }

        /// <summary>The parties standing on a block, as of the last update (not in settlements, armies as their leader).</summary>
        public static IReadOnlyList<MobileParty> PartiesIn(int block) =>
            _partiesIn.TryGetValue(block, out List<MobileParty> list) ? list : Empty;

        /// <summary>
        /// Runs a registered action (see <see cref="BlockActions"/>), e.g. "interact": the normal encounter, as if
        /// <paramref name="actor"/> had walked into <paramref name="target"/>. Main thread only.
        /// </summary>
        public static bool Act(string actionId, MobileParty actor, MobileParty target)
        {
            foreach (IBlockAction a in BlockActions.All)
                if (a.Id == actionId) return a.Execute(actor, target);
            return false;
        }

        internal static void Reset()
        {
            _blockOf = new Dictionary<MobileParty, int>();
            _partiesIn = new Dictionary<int, List<MobileParty>>();
            _primed = false;
        }

        /// <summary>Main thread: recount who is where and raise the events. The first count after loading raises none.</summary>
        internal static void Update()
        {
            RegionMap map = SubModule.Map;
            if (map == null || Campaign.Current == null) return;
            var blockOf = new Dictionary<MobileParty, int>(_blockOf.Count + 16);
            var partiesIn = new Dictionary<int, List<MobileParty>>();
            foreach (MobileParty p in Campaign.Current.MobileParties)
            {
                if (!p.IsActive || p.AttachedTo != null || p.CurrentSettlement != null) continue;
                int block = BlockOf(p);
                if (block == 0) continue;
                blockOf[p] = block;
                if (!partiesIn.TryGetValue(block, out List<MobileParty> list)) partiesIn[block] = list = new List<MobileParty>();
                list.Add(p);
            }

            Dictionary<MobileParty, int> before = _blockOf;
            _blockOf = blockOf;
            _partiesIn = partiesIn;
            if (!_primed) { _primed = true; return; }

            foreach (var kv in blockOf)
            {
                before.TryGetValue(kv.Key, out int was);
                if (was == kv.Value) continue;
                Raise(BlockChanged, kv.Key, was, kv.Value);
                foreach (MobileParty other in partiesIn[kv.Value])
                {
                    if (other == kv.Key) continue;
                    // Two parties arriving together meet once, not twice.
                    before.TryGetValue(other, out int otherWas);
                    bool otherAlsoArrived = otherWas != kv.Value;
                    if (otherAlsoArrived && string.CompareOrdinal(other.StringId, kv.Key.StringId) < 0) continue;
                    RaiseMet(kv.Key, other);
                }
            }
            foreach (var kv in before)
                if (!blockOf.ContainsKey(kv.Key)) Raise(BlockChanged, kv.Key, kv.Value, 0);
        }

        private static void Raise(Action<MobileParty, int, int> handler, MobileParty p, int from, int to)
        {
            if (handler == null) return;
            foreach (Action<MobileParty, int, int> h in handler.GetInvocationList())
            {
                try { h(p, from, to); }
                catch (Exception e) { MovementPatches.LastError = MovementPatches.LastError ?? "BlockChanged handler: " + e; }
            }
        }

        private static void RaiseMet(MobileParty arriving, MobileParty present)
        {
            Action<MobileParty, MobileParty> handler = PartiesMet;
            if (handler == null) return;
            foreach (Action<MobileParty, MobileParty> h in handler.GetInvocationList())
            {
                try { h(arriving, present); }
                catch (Exception e) { MovementPatches.LastError = MovementPatches.LastError ?? "PartiesMet handler: " + e; }
            }
        }
    }
}
