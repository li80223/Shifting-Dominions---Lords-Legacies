using System.Collections.Concurrent;

namespace OverhaulSkills.Rules
{
    /// <summary>Who is on the field under which number. The game gives numbers out again, so a man only ever takes himself off. Any thread.</summary>
    public sealed class Lineup<T> where T : class
    {
        private readonly ConcurrentDictionary<int, T> _men = new ConcurrentDictionary<int, T>();

        /// <summary>A horse takes the number from whoever had it, and isn't found itself.</summary>
        public void Enter(int number, T one, bool human)
        {
            if (human && one != null) _men[number] = one;
            else _men.TryRemove(number, out _);
        }

        public void Leave(int number, T one)
        {
            if (_men.TryGetValue(number, out T now) && ReferenceEquals(now, one)) _men.TryRemove(number, out _);
        }

        public bool TryGet(int number, out T one) => _men.TryGetValue(number, out one);

        public void Clear() => _men.Clear();
    }
}
