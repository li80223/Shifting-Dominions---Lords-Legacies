using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Overhaul.Contracts;

namespace OverhaulUnits
{
    /// <summary>
    /// Publishes the units to the other modules. Kept in its own library so that the module runs without the contracts.
    /// The main library starts it by name.
    /// </summary>
    public static class Bridge
    {
        public static void Start()
        {
            Services.Register<IUnits>(new Published());
            // Looked up at every question, because the module that answers may start after us.
            UnitsNow.LossShare = unit => Services.TryGet(out ILossShares losses) && losses.TryGet(unit, out float share) ? share : (float?)null;
            UnitsNow.Reported += n => CampaignLog.Report(new CampaignEvent
            {
                Module = "OverhaulUnits", Kind = n.Kind, Place = n.Place, Actor = n.Actor, Target = n.Target, Amount = n.Amount, Landmark = n.Landmark, Details = n.Details
            });
        }

        /// <summary>
        /// Called by name after <see cref="Start"/>, on its own, so that a contracts library from before IUnitChanges only costs this part.
        /// </summary>
        public static void StartChanges() => Services.Register<IUnitChanges>(new Changes());

        private sealed class Changes : IUnitChanges
        {
            public event Action<string, string, int> MenMoved;

            public Changes() { UnitsNow.MenMoved += Pass; }

            // One by one, so that a listener that fails doesn't keep the news from the others.
            private void Pass(string from, string to, int men)
            {
                if (MenMoved == null) return;
                foreach (Action<string, string, int> listener in MenMoved.GetInvocationList())
                    try { listener(from, to, men); }
                    catch (Exception) { /* its own trouble */ }
            }

            public bool TryGetWounded(string unitId, out int wounded)
            {
                UnitView unit = UnitsNow.Find(unitId);
                wounded = unit?.Wounded ?? 0;
                return unit != null;
            }
        }

        private sealed class Published : IUnits
        {
            // The store hands out the same array until something changes, so each is wrapped only once.
            private readonly ConditionalWeakTable<UnitView[], IUnitInfo[]> _wrapped = new ConditionalWeakTable<UnitView[], IUnitInfo[]>();

            public IReadOnlyList<IUnitInfo> InParty(string partyId) =>
                _wrapped.GetValue(UnitsNow.InParty(partyId), units => units.Select(u => (IUnitInfo)new Info(u)).ToArray());

            public IUnitInfo OfAgent(int agent)
            {
                UnitView unit = UnitsNow.OfAgent(agent);
                return unit == null ? null : new Info(unit);
            }
        }

        private sealed class Info : IUnitInfo
        {
            private readonly UnitView _u;
            public Info(UnitView u) { _u = u; }

            public string Id => _u.Id;
            public string Name => _u.Name;
            public string PartyId => _u.PartyId;
            public string CultureId => _u.CultureId;
            public string TroopId => _u.TroopId;
            public int Men => _u.Men;
            public int FullStrength => _u.FullStrength;
            public float Training => _u.Training;
            public int GearTier => _u.GearTier;
        }
    }
}
