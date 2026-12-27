using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>How each blow ended, for whoever plans bursts, and what one blow does to a guard..</summary>
    public static class Blows
    {
        private readonly struct Ended { public readonly int Attacker, Victim; public readonly BlowEnding How; public Ended(int a, int v, BlowEnding how) { Attacker = a; Victim = v; How = how; } }

        private static readonly ConcurrentQueue<Ended> News = new ConcurrentQueue<Ended>();
        private static readonly Dictionary<long, float> Told = new Dictionary<long, float>();
        private static readonly Dictionary<int, float> LastBlow = new Dictionary<int, float>();
        private static readonly int[] Counts = new int[5];
        private static volatile Action<int, int, BlowEnding>[] _listeners = new Action<int, int, BlowEnding>[0];
        private static bool _saidDeaf;
        private static int _soon, _later, _long;

        /// <summary>Attacker, victim or -1, how. On the main thread, in the tick after it happened.</summary>
        public static event Action<int, int, BlowEnding> BlowEnded
        {
            add { lock (News) _listeners = _listeners.Concat(new[] { value }).ToArray(); }
            remove { lock (News) { var left = _listeners.ToList(); left.Remove(value); _listeners = left.ToArray(); } }
        }

        // ---- Safe on any thread ----

        public static void End(int attacker, int victim, BlowEnding how) { if (Features.Exhaustion) News.Enqueue(new Ended(attacker, victim, how)); }

        public static BlowEnding From(Defence met) =>
            met == Defence.Blocked ? BlowEnding.Blocked : met == Defence.Parried ? BlowEnding.Parried : met == Defence.Overpowered ? BlowEnding.GuardBroken : BlowEnding.Hit;

        public static bool TryGetGuardWear(int agent, out float wear)
        {
            wear = 0f;
            if (!Features.Exhaustion || !Men.TryGetWear(agent, out GuardWear guard)) return false;
            float now = Mission.Current?.CurrentTime ?? Men.Clocked;
            wear = guard.Broken(now) ? 1f : guard.At(now);
            return true;
        }

        public static bool TryGetGoodBlows(int agent, out int blows)
        {
            blows = 0;
            Agent man = Find(agent);
            if (man == null || !Fighter.HasMeleeInHand(man) || !Men.TryGetStamina(agent, out float breath, out _, out _)) return false;
            blows = Swings.Good(breath * Tuning.BreathFull, Fighter.BlowCost(man, OnlyStabs(man)), Fighter.SkillOf(man, Fighter.WeaponOf(man)));
            return true;
        }

        public static bool TryGetBlowWear(int attacker, int victim, out float wear)
        {
            wear = 0f;
            Agent a = Find(attacker), v = Find(victim);
            if (a == null || v == null || !Fighter.HasMeleeInHand(a)) return false;
            Weapon guard = Fighter.GuardOf(v);
            bool stab = OnlyStabs(a);
            // A stab goes past a weapon that is only held up.
            if (stab && !guard.Shield && Features.Stabs) { wear = 1f; return true; }
            float strain = Blocking.Strain(Fighter.Describe(a.WieldedWeapon, Fighter.WeaponOf(a)), Fighter.UsualSpeed(a, stab), stab, guard,
                Fighter.SkillOf(v, Fighter.WeaponOf(v)), Guards.FitnessOf(v));
            wear = GuardWear.Adds(strain, guard.Shield);
            // A short block wears him by itself.
            if (TimedBlocks.For(v)) wear = Math.Min(1f, wear * Choices.BlockedWears + Choices.BlockWears);
            return true;
        }

        private static bool OnlyStabs(Agent man) => Fighter.IsStab(man, Agent.UsageDirection.AttackLeft);

        private static Agent Find(int agent)
        {
            Agent man = Features.Exhaustion ? Mission.Current?.FindAgentWithIndex(agent) : null;
            return man != null && man.IsActive() && man.IsHuman ? man : null;
        }

        // ---- Main thread ----

        public static void Tick(float now)
        {
            // Only what is there now: a listener might cause more.
            for (int left = News.Count; left > 0 && News.TryDequeue(out Ended news); left--)
            {
                long pair = ((long)news.Attacker << 32) | (uint)news.Victim;
                // The engine also reports the body behind a guard that broke, and may report one hit twice.
                bool again = Told.TryGetValue(pair, out float at) && now >= at && now - at < Tuning.SameBlow;
                if (news.How == BlowEnding.Hit && again) continue;
                Told[pair] = now;
                Counts[(int)news.How]++;
                Men.Settle(news.Attacker, news.How, now);
                foreach (var listener in _listeners)
                    try { listener(news.Attacker, news.Victim, news.How); }
                    catch (Exception e)
                    {
                        if (_saidDeaf) continue;
                        _saidDeaf = true;
                        TestLog.Write("another module failed when told how a blow ended: " + e);
                    }
            }
        }

        /// <summary>A soldier lets go of a blow. Counts how soon it follows his last one, if he could reach his man then and now.</summary>
        public static void Released(Agent man, float now)
        {
            if (!Features.Exhaustion || man.IsMainAgent) return;
            Agent enemy = man.GetTargetAgent();
            bool near = enemy != null && enemy.IsActive() && (enemy.Position.AsVec2 - man.Position.AsVec2).Length
                <= StepIn.Reach(Fighter.Describe(man.WieldedWeapon, Fighter.WeaponOf(man)).LengthM) + StepIn.Most(0f);
            if (!near) { LastBlow.Remove(man.Index); return; }
            if (LastBlow.TryGetValue(man.Index, out float last))
            {
                float gap = now - last;
                if (gap <= 1.5f) _soon++; else if (gap <= Choices.WearRests) _later++; else _long++;
            }
            LastBlow[man.Index] = now;
        }

        public static void Forget(int agent) => LastBlow.Remove(agent);

        public static void Reset()
        {
            if (Counts.Sum() > 0)
                TestLog.Write("blows: " + string.Join(", ", Counts.Select((n, i) => (BlowEnding)i + " " + n)) + "; a soldier in reach struck again within 1.5 s: " + _soon
                    + ", within " + Choices.WearRests.ToString("0.0") + " s: " + _later + ", later: " + _long);
            while (News.TryDequeue(out _)) { }
            Told.Clear();
            LastBlow.Clear();
            Array.Clear(Counts, 0, 5);
            _soon = _later = _long = 0;
            _saidDeaf = false;
        }
    }
}
