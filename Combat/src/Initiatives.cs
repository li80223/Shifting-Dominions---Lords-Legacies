using System.Collections.Concurrent;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>The initiative after a timed block (rules in Rules/FirstBlow.cs): the stopped man rests from striking, and a soldier who has it often strikes back at once.</summary>
    public static class Initiatives
    {
        private struct Answer { public int At; public float When; }

        private static readonly FirstBlow Book = new FirstBlow();
        private static readonly ConcurrentDictionary<int, Answer> Due = new ConcurrentDictionary<int, Answer>();
        private static int _blocks, _parries, _due, _began;
        private static float _rested;

        // ---- Any thread ----

        public static bool TryGet(int agent, out int opponent, out bool has, out float seconds, out bool parried)
        {
            float now = Men.Clocked;
            FirstBlow.Stand stand = Features.Commit ? Book.Of(agent, now) : null;
            opponent = stand?.Opponent ?? -1;
            has = stand != null && stand.Has;
            parried = stand != null && stand.Parried;
            seconds = stand == null ? 0f : stand.Until - now;
            return stand != null;
        }

        /// <summary>He can't begin a blow yet, because his last one was stopped.</summary>
        public static bool Rests(int agent, float now) => Features.Commit && Book.Of(agent, now) is FirstBlow.Stand stand && !stand.Has;

        /// <summary>A block in time, or a parry, has met his blow. On the thread of the contact.</summary>
        public static void Stopped(Agent attacker, Agent blocker, float strain, bool nearly, bool parried, float now)
        {
            if (!Features.Commit || attacker.HasMount || blocker.HasMount) return;
            float seconds = FirstBlow.Rests(strain, nearly, parried);
            Book.Stopped(attacker.Index, blocker.Index, seconds, parried, now);
            if (parried) _parries++; else _blocks++;
            _rested += seconds;
            if (!blocker.IsMainAgent) Due[blocker.Index] = new Answer { At = attacker.Index, When = now + FirstBlow.After(Fighter.SkillOf(blocker, Fighter.WeaponOf(blocker)), Men.TiredOf(blocker)) };
            if (attacker.IsMainAgent || blocker.IsMainAgent)
                TestLog.Write("initiative: " + (blocker.IsMainAgent ? "yours" : "his") + (parried ? ", by a parry" : ", by a block") + "; the other can't begin a blow for " + seconds.ToString("0.00") + " s");
        }

        public static void Struck(int agent) { Book.Lost(agent, false); Due.TryRemove(agent, out _); }

        // ---- Main thread ----

        public static void Tick(Mission mission)
        {
            float now = mission.CurrentTime;
            foreach (var one in Due)
            {
                if (now < one.Value.When) continue;
                Due.TryRemove(one.Key, out _);
                Agent man = mission.FindAgentWithIndex(one.Key);
                if (man == null || !man.IsActive() || !(Book.Of(one.Key, now) is FirstBlow.Stand stand) || !stand.Has || stand.Opponent != one.Value.At || SoldierGuards.Defends(one.Key, now)) continue;
                // Not with his last breath: then the pause is worth more to him.
                if (Men.TryGetStamina(one.Key, out float breath, out _, out _) && breath < Tuning.AnswerBreath || !FirstBlow.Answers(Fighter.SkillOf(man, Fighter.WeaponOf(man)), MBRandom.RandomFloat)) continue;
                _due++;
                if (StepAttacks.Start(mission, one.Key, one.Value.At)) _began++;
            }
        }

        public static void Forget(int agent) { Book.Lost(agent, true); Due.TryRemove(agent, out _); }

        public static void Reset()
        {
            int all = _blocks + _parries;
            if (all > 0) TestLog.Write("initiative: " + _blocks + " by blocks, " + _parries + " by parries; the stopped man rested " + (_rested / all).ToString("0.00") + " s on average; soldiers wanted to strike back "
                + _due + " times, and could " + _began);
            Book.Clear();
            Due.Clear();
            _blocks = _parries = _due = _began = 0;
            _rested = 0f;
        }
    }
}
