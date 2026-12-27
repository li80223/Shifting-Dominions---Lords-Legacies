using System.Collections.Concurrent;
using System.Collections.Generic;

namespace OverhaulUnits
{
    /// <summary>
    /// Which unit each soldier on the field belongs to, and what became of him. Losses add up over every stage of one battle
    /// until <see cref="Clear"/>. Written on the main thread; <see cref="UnitOf"/> is safe on any thread.
    /// </summary>
    public sealed class BattleRoll
    {
        private readonly UnitStore _store;
        private readonly ConcurrentDictionary<int, int> _unitOfAgent = new ConcurrentDictionary<int, int>();
        private readonly Dictionary<int, int> _placed = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _goneBefore = new Dictionary<int, int>();
        private readonly Dictionary<int, UnitLosses> _losses = new Dictionary<int, UnitLosses>();

        public BattleRoll(UnitStore store) { _store = store; }

        public IReadOnlyDictionary<int, UnitLosses> Losses => _losses;

        /// <summary>A new field: soldiers are placed afresh, but earlier losses in the same battle still count.</summary>
        public void StartField()
        {
            _unitOfAgent.Clear();
            _placed.Clear();
            _goneBefore.Clear();
            foreach (KeyValuePair<int, UnitLosses> l in _losses) _goneBefore[l.Key] = l.Value.Killed + l.Value.Wounded;
        }

        /// <summary>Losses have been dealt with, except for parties still in their battle.</summary>
        public void Settle(ICollection<string> stillFighting)
        {
            foreach (int unit in new List<int>(_losses.Keys))
                if (!stillFighting.Contains(_store.Find(unit)?.PartyId)) _losses.Remove(unit);
            StartField();
        }

        /// <summary>Gives a soldier who appears a place in a unit, filling one unit before the next so that men stand with their own. 0 if there is none.</summary>
        public int Place(int agent, string partyId, string troopId)
        {
            int last = 0;
            foreach (UnitView u in _store.InParty(partyId))
            {
                if (u.TroopId != troopId) continue;
                last = u.Number;
                _placed.TryGetValue(u.Number, out int placed);
                _goneBefore.TryGetValue(u.Number, out int gone);
                if (placed < u.Men - u.Wounded - gone) break;
            }
            if (last == 0) { _unitOfAgent.TryRemove(agent, out _); return 0; }
            _placed.TryGetValue(last, out int had);
            _placed[last] = had + 1;
            _unitOfAgent[agent] = last;
            return last;
        }

        public int UnitOf(int agent) => _unitOfAgent.TryGetValue(agent, out int unit) ? unit : 0;

        public void Killed(int agent) => Note(agent, new UnitLosses { Killed = 1 });
        public void Wounded(int agent) => Note(agent, new UnitLosses { Wounded = 1 });
        public void Routed(int agent) => Note(agent, new UnitLosses { Routed = 1 });

        private void Note(int agent, UnitLosses add)
        {
            int unit = UnitOf(agent);
            if (unit == 0) return;
            _losses.TryGetValue(unit, out UnitLosses l);
            l.Killed += add.Killed; l.Wounded += add.Wounded; l.Routed += add.Routed;
            _losses[unit] = l;
        }
    }
}
