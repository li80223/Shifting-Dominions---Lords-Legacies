using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    /// <summary>
    /// Who faces one enemy, and who of them is going at him right now. One per enemy, asked and told at each thought of a man. Whoever falls,
    /// leaves or turns to someone else stops telling, and is forgotten by himself. Main thread.
    /// </summary>
    public sealed class Turns
    {
        private readonly Dictionary<int, (float Seen, bool Going, bool Bursts, bool Ready, float Gap)> _men = new Dictionary<int, (float, bool, bool, bool, float)>();
        private float _last = float.NegativeInfinity, _burst = float.NegativeInfinity;

        /// <summary>Tells a man about the others: how many face this enemy, how many of them are at him, and for how long nobody set off.</summary>
        public void Look(int man, float now, ref Surroundings s)
        {
            foreach (int gone in _men.Where(m => now - m.Value.Seen > Tuning.DecisionLasts).Select(m => m.Key).ToList()) _men.Remove(gone);
            s.Others = s.OthersGoing = 0;
            s.OtherBursts = s.MainReady = false;
            foreach (KeyValuePair<int, (float Seen, bool Going, bool Bursts, bool Ready, float Gap)> m in _men)
                if (m.Key != man) { s.Others++; if (m.Value.Going) s.OthersGoing++; s.OtherBursts |= m.Value.Bursts; if (m.Value.Ready) { s.MainReady = true; s.MainGap = m.Value.Gap; } }
            s.HisBreak = now - _burst < Tuning.BurstsApart;
            s.SinceTurn = now - _last;
        }

        /// <param name="ready">This enemy is his, and he isn't resting: a helper leaves the next turn to him.</param>
        public void Tell(int man, float now, bool going, bool bursts = false, bool ready = false, float gap = 0)
        {
            if (bursts) _burst = float.NegativeInfinity;
            else if (_men.TryGetValue(man, out var was) && was.Bursts) _burst = now;
            if (going && !(_men.TryGetValue(man, out var before) && before.Going)) _last = now;
            _men[man] = (now, going, bursts, ready, gap);
        }

        /// <summary>He turned to someone else: his turn is free at once, and the enemy has his moment.</summary>
        public void Leave(int man, float now)
        {
            if (_men.TryGetValue(man, out var was) && was.Bursts) _burst = now;
            _men.Remove(man);
        }

        public bool Empty(float now) => _men.Values.All(m => now - m.Seen > Tuning.DecisionLasts);
    }
}
