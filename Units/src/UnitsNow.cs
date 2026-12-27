using System;

namespace OverhaulUnits
{
    /// <summary>Something that changed the state of the world, in the shape of the contracts' CampaignEvent. The bridge passes it on.</summary>
    public sealed class UnitNews
    {
        /// <summary>A constant, never renamed.</summary>
        public string Kind;
        public string Place, Actor, Target, Details;
        public float Amount;
        public bool Landmark;
    }

    /// <summary>The running campaign's units, for reading from anywhere. Safe on any thread; empty when no campaign is running.</summary>
    public static class UnitsNow
    {
        private static readonly UnitView[] None = new UnitView[0];
        private static volatile UnitTracker _tracker;

        private static volatile bool _promoting;

        /// <summary>Set by the bridge: a unit's share of its party's losses in a simulated battle, or null.</summary>
        public static Func<string, float?> LossShare;

        /// <summary>From unit, to unit, men; see <see cref="UnitStore.MenMoved"/>. Main thread.</summary>
        public static event Action<string, string, int> MenMoved;

        internal static void TellMoved(string from, string to, int men) => MenMoved?.Invoke(from, to, men);

        /// <summary>A unit with men in it, by id, or null. Safe on any thread.</summary>
        public static UnitView Find(string id) =>
            id != null && id.Length > 1 && id[0] == 'u' && int.TryParse(id.Substring(1), out int n) && Unit.IdOf(n) == id ? _tracker?.Store.Find(n) : null;

        /// <summary>Main thread.</summary>
        public static event Action<UnitNews> Reported;

        /// <summary>Never fails: an installed contracts library may be older than the bridge, and units must go on without it.</summary>
        internal static void Tell(UnitNews news)
        {
            try { Reported?.Invoke(news); }
            catch (Exception) { Reported = null; }
        }

        internal static float? AskShare(string unit)
        {
            try { return LossShare?.Invoke(unit); }
            catch (Exception) { LossShare = null; return null; }
        }

        internal static UnitTracker Tracker { get => _tracker; set => _tracker = value; }

        /// <summary>
        /// Whether we promote the player's men at present. When not (no campaign, or units have stopped after an error), the game's own upgrades apply.
        /// </summary>
        internal static bool Promoting { get => _promoting; set => _promoting = value; }

        public static UnitView[] InParty(string partyId) => _tracker?.Store.InParty(partyId) ?? None;

        /// <summary>The unit a soldier in the current battle belongs to, or null.</summary>
        public static UnitView OfAgent(int agent)
        {
            UnitTracker t = _tracker;
            int unit = t?.Roll.UnitOf(agent) ?? 0;
            return unit == 0 ? null : t.Store.Find(unit);
        }
    }
}
