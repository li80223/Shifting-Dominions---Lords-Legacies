using System;
using System.Collections.Concurrent;

namespace OverhaulGear.Rules
{
    /// <summary>
    /// What every man in the battle carries: by man, slot and use. Asking is safe on any thread. Reading a man's slots is
    /// not, so that happens on the main thread only and each answer comes from a finished copy.
    /// From the moment something in his slots changes until the next Reread he is unknown: better no answer than the old weapon's.
    /// </summary>
    public sealed class CarriedArms
    {
        private readonly ConcurrentDictionary<int, Man> _men = new ConcurrentDictionary<int, Man>();
        private readonly ConcurrentQueue<Man> _changed = new ConcurrentQueue<Man>();

        /// <summary>The last thing that went wrong while reading somebody's slots. He stays unknown until his slots change again.</summary>
        public Exception LastError { get; private set; }

        /// <summary>
        /// Starts with a new man, in place of whoever had his number before. read gives his slots, each with the stats of every
        /// use; null for an empty slot. Main thread. Call Changed on the answer whenever one of his slots changes.
        /// </summary>
        public Man Watch(int agent, Func<PieceStats[][]> read)
        {
            var man = new Man(this, read ?? throw new ArgumentNullException(nameof(read)));
            _men[agent] = man;
            man.Read();
            return man;
        }

        /// <summary>Reads everyone whose slots changed since the last time. Main thread, once per step of the battle.</summary>
        public void Reread()
        {
            // Only those waiting now: whoever changes meanwhile waits for the next step.
            for (int waiting = _changed.Count; waiting > 0 && _changed.TryDequeue(out Man man); waiting--) man.Read();
        }

        public void Forget(int agent) => _men.TryRemove(agent, out _);

        public void Clear()
        {
            _men.Clear();
            while (_changed.TryDequeue(out _)) { }
            LastError = null;
        }

        /// <summary>False when the man, the slot or the use is unknown, and while his slots are changing. Any thread.</summary>
        public bool TryGet(int agent, int slot, int usage, out PieceStats stats)
        {
            stats = default;
            PieceStats[][] slots = _men.TryGetValue(agent, out Man man) ? man.Slots : null;
            if (slots == null || slot < 0 || slot >= slots.Length) return false;
            PieceStats[] uses = slots[slot];
            if (uses == null || usage < 0 || usage >= uses.Length) return false;
            stats = uses[usage];
            return true;
        }

        public sealed class Man
        {
            private readonly CarriedArms _all;
            private readonly Func<PieceStats[][]> _read;
            private readonly object _gate = new object();
            private volatile PieceStats[][] _slots;
            private int _changes;
            private bool _waiting;

            internal Man(CarriedArms all, Func<PieceStats[][]> read) { _all = all; _read = read; }

            /// <summary>Never changed once it is here, only replaced.</summary>
            internal PieceStats[][] Slots => _slots;

            /// <summary>Something in his slots is different now. Any thread.</summary>
            public void Changed()
            {
                lock (_gate)
                {
                    _changes++;
                    _slots = null;
                    if (_waiting) return;
                    _waiting = true;
                }
                _all._changed.Enqueue(this);
            }

            internal void Read()
            {
                int changes;
                lock (_gate) { changes = _changes; _waiting = false; }
                PieceStats[][] slots = null;
                try { slots = _read(); }
                catch (Exception e) { _all.LastError = e; }
                // Changed while we were reading: what we read may be half old. He is in the queue again.
                lock (_gate) if (changes == _changes) _slots = slots;
            }
        }
    }
}
