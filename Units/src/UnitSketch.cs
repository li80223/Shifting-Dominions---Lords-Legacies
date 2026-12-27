using System.Linq;

namespace OverhaulUnits
{
    /// <summary>
    /// Units for a party whose units are not kept (bandits, caravans, and lords while their units are off): worked out from the roster,
    /// the same every time for the same roster, and thrown away. Their ids look like "party/1" and mean nothing to the store.
    /// </summary>
    public static class UnitSketch
    {
        public static UnitView[] Of(PartyRoster roster, ITroops troops)
        {
            var store = new UnitStore();
            var sorted = new PartyRoster(roster.PartyId);
            sorted.Lines.AddRange(roster.Lines.OrderBy(l => l.TroopId, System.StringComparer.Ordinal));
            store.Reconcile(new[] { sorted }, troops, 0);
            return store.InParty(roster.PartyId).Select((u, i) => new UnitView(u, -1 - i, roster.PartyId + "/" + (i + 1))).ToArray();
        }
    }
}
