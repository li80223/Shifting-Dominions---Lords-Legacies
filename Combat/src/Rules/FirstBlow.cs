using System;
using System.Collections.Concurrent;

namespace OverhaulCombat
{
    /// <summary>
    /// Who may strike first after a blow that a block in time has stopped. The man whose blow it was can't go on at once: he may block and walk, but not begin another
    /// blow for a moment. He is not open by it; only a parry, a broken guard or a missed block opens a man. Safe on any thread.
    /// </summary>
    public sealed class FirstBlow
    {
        /// <summary>One man's side of it. Never changed, only replaced.</summary>
        public sealed class Stand
        {
            public readonly int Opponent;
            /// <summary>He has the initiative; else his own blow was stopped.</summary>
            public readonly bool Has, Parried;
            public readonly float Until;
            public Stand(int opponent, bool has, bool parried, float until) { Opponent = opponent; Has = has; Parried = parried; Until = until; }
        }

        private readonly ConcurrentDictionary<int, Stand> _men = new ConcurrentDictionary<int, Stand>();

        /// <summary>Seconds from the contact until he can begin another blow. The harder his blow was to stop, the less; one that goes through costs him nothing.</summary>
        /// <param name="nearly">The block was only just there.</param>
        public static float Rests(float strain, bool nearly, bool parried) => parried ? Choices.ParriedOpens
            : Choices.StoppedRests * (nearly ? Choices.HardRests : 1f - (1f - Choices.HardRests) * Blocking.Clamp01(strain / Tuning.GuardLimit));

        /// <summary>How often a soldier uses it, and after how many seconds he sees that he can.</summary>
        public static bool Answers(float skill, float roll) => roll < Choices.SoldiersAnswer * (0.4f + 0.6f * Blocking.Clamp01(skill / 300f));
        public static float After(float skill, float tired) => SoldierGuard.Reaction(skill, tired) * 0.7f;

        public void Stopped(int attacker, int blocker, float seconds, bool parried, float now)
        {
            if (!(seconds > 0f)) return;
            _men[attacker] = new Stand(blocker, false, parried, now + seconds);
            _men[blocker] = new Stand(attacker, true, parried, now + seconds);
        }

        /// <summary>Null: nobody has it over anybody here.</summary>
        public Stand Of(int agent, float now) => _men.TryGetValue(agent, out Stand stand) && now < stand.Until && stand.Until - now <= Tuning.OpenMost ? stand : null;

        /// <summary>He was struck, or is gone: whatever he had is over. What his own stopped blow asks of him stays.</summary>
        public void Lost(int agent, bool gone)
        {
            if (!_men.TryGetValue(agent, out Stand stand) || !gone && !stand.Has) return;
            _men.TryRemove(agent, out _);
            if (_men.TryGetValue(stand.Opponent, out Stand other) && other.Opponent == agent) _men.TryRemove(stand.Opponent, out _);
        }

        public void Clear() => _men.Clear();
    }
}
