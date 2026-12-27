using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace OverhaulDamage.Rules
{
    /// <summary>
    /// Figures for pairs of troops, kept once worked out. A pair takes several milliseconds, so one thread in the background does
    /// them one after another, and the one who asks never waits. Each pair has its own dice, so the order makes no difference.
    /// </summary>
    public sealed class TroopFigureBook
    {
        private sealed class Pair { public (string by, string on, bool shot) Key; public List<TroopKit> By, On; }

        private readonly Func<string, List<TroopKit>> _kitsOf;
        private readonly ConcurrentDictionary<string, List<TroopKit>> _kits = new ConcurrentDictionary<string, List<TroopKit>>();
        /// <summary>Null: there is an answer, and it is no.</summary>
        private readonly ConcurrentDictionary<(string, string, bool), TroopFigures?> _known = new ConcurrentDictionary<(string, string, bool), TroopFigures?>();
        private readonly ConcurrentDictionary<(string, string, bool), bool> _asked = new ConcurrentDictionary<(string, string, bool), bool>();
        private readonly ConcurrentQueue<Pair> _waiting = new ConcurrentQueue<Pair>();
        private int _working, _measured;
        private Exception _error;
        private volatile bool _closed;

        /// <param name="kitsOf">Reads a troop's equipment, on the thread that asks. Null when the troop isn't known yet; then he is asked again next time.</param>
        public TroopFigureBook(Func<string, List<TroopKit>> kitsOf) => _kitsOf = kitsOf;

        public int Measured => _measured;
        public bool Busy => _working != 0 || !_waiting.IsEmpty;

        /// <summary>Something that went wrong in the background, once. That pair stays without figures.</summary>
        public Exception TakeError() => Interlocked.Exchange(ref _error, null);

        /// <summary>Nobody needs the rest any more.</summary>
        public void Close() => _closed = true;

        /// <summary>False when he can't say, or not yet: then the pair is worked out in the background.</summary>
        public bool TryGet(string by, string on, bool shot, out TroopFigures figures)
        {
            figures = default;
            if (string.IsNullOrEmpty(by) || string.IsNullOrEmpty(on)) return false;
            var key = (by, on, shot);
            if (_known.TryGetValue(key, out TroopFigures? known)) { figures = known ?? default; return known.HasValue; }
            if (_closed || _asked.ContainsKey(key)) return false;
            List<TroopKit> striker = Kits(by), struck = Kits(on);
            if (striker == null || struck == null || !_asked.TryAdd(key, true)) return false;
            _waiting.Enqueue(new Pair { Key = key, By = striker, On = struck });
            Start();
            return false;
        }

        private List<TroopKit> Kits(string id)
        {
            if (_kits.TryGetValue(id, out List<TroopKit> known)) return known;
            List<TroopKit> made = _kitsOf(id);
            return made == null || made.Count == 0 ? null : _kits.GetOrAdd(id, made);
        }

        private void Start()
        {
            if (Interlocked.CompareExchange(ref _working, 1, 0) == 0) ThreadPool.QueueUserWorkItem(_ => Work());
        }

        private void Work()
        {
            while (!_closed && _waiting.TryDequeue(out Pair pair))
            {
                TroopFigures? found = null;
                try
                {
                    if (TroopRules.TryMeasure(pair.By, pair.On, pair.Key.shot, out TroopFigures figures)) found = figures;
                }
                catch (Exception e) { _error = e; }
                _known[pair.Key] = found;
                Interlocked.Increment(ref _measured);
            }
            Volatile.Write(ref _working, 0);
            // Somebody may have asked between the last look and now.
            if (!_closed && !_waiting.IsEmpty) Start();
        }
    }
}
