using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>
    /// What happens when one of our parts fails over a single man: he is left out, counted, and written down once. The part itself goes on for everybody else.
    /// Safe on any thread.
    /// </summary>
    public sealed class Skips
    {
        /// <summary>After so many failures over the same man that part leaves him alone for the battle; and a part that looks after nobody in particular, or only the player, stops after so many.</summary>
        public const int MostForOne = 3, MostForAll = 20;

        private readonly object _gate = new object();
        private readonly Dictionary<string, Dictionary<int, int>> _men = new Dictionary<string, Dictionary<int, int>>();
        private readonly SortedDictionary<string, int> _times = new SortedDictionary<string, int>();
        private volatile bool _any;

        /// <returns>True for the first failure of this part in the battle: that one is written down in full.</returns>
        public bool Failed(string part, int man)
        {
            lock (_gate)
            {
                _any = true;
                if (!_men.TryGetValue(part, out Dictionary<int, int> men)) _men[part] = men = new Dictionary<int, int>();
                men.TryGetValue(man, out int his);
                men[man] = his + 1;
                _times.TryGetValue(part, out int times);
                _times[part] = times + 1;
                return times == 0;
            }
        }

        public bool LeavesOut(string part, int man)
        {
            if (!_any) return false;
            lock (_gate) return _men.TryGetValue(part, out Dictionary<int, int> men) && men.TryGetValue(man, out int his) && his >= MostForOne;
        }

        public bool GivesUp(string part)
        {
            if (!_any) return false;
            lock (_gate) return _times.TryGetValue(part, out int times) && times >= MostForAll;
        }

        public void Clear() { lock (_gate) { _men.Clear(); _times.Clear(); _any = false; } }

        public override string ToString()
        {
            string line = "";
            lock (_gate)
                foreach (var one in _times) line += (line == "" ? "" : "; ") + one.Key + ": " + one.Value + " times, over " + _men[one.Key].Count + (_men[one.Key].Count == 1 ? " man" : " men");
            return line;
        }
    }
}
