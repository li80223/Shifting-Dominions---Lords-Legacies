using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    /// <summary>One side as a commander counts it. Shares are of all its men, from 0 to 1.</summary>
    public struct Host
    {
        public float Men, Training;
        public float Heavy, Hammers, Evaders, Mounted, Shooters, Spears, SteadyFoot;

        public static Host Of(IEnumerable<BattleUnit> units)
        {
            var h = new Host();
            foreach (BattleUnit u in units)
            {
                float men = u.Agents.Count;
                Doctrine d = Doctrine.For(u.Kind, u.CultureId);
                bool rides = u.Kind == UnitKind.HeavyCavalry || u.Kind == UnitKind.LightCavalry || u.Kind == UnitKind.HorseArchers;
                h.Men += men; h.Training += men * u.Training;
                if (u.Kind == UnitKind.HeavyCavalry) h.Heavy += men;
                if (rides) h.Mounted += men;
                if (d.Jobs.Contains(Job.Hammer)) h.Hammers += men;
                if (d.Habit == Habit.Evade) h.Evaders += men;
                if (d.Habit == Habit.Shoot || u.Kind == UnitKind.HorseArchers) h.Shooters += men;
                if (u.Kind == UnitKind.Spears || (!rides && u.Outfit.Polearms >= Tuning.BracesFrom)) h.Spears += men;
                if (d.Jobs.Contains(Job.Anvil)) h.SteadyFoot += men;
            }
            if (h.Men <= 0) return h;
            h.Training /= h.Men; h.Heavy /= h.Men; h.Hammers /= h.Men; h.Evaders /= h.Men; h.Mounted /= h.Men;
            h.Shooters /= h.Men; h.Spears /= h.Men; h.SteadyFoot /= h.Men;
            return h;
        }

        public float Strength => Men * (0.5f + Training);
    }

    public struct Ground
    {
        /// <summary>-1 = the enemy stands above us, 1 = we above him.</summary>
        public float Height;
        /// <summary>0 = woods or a village, 1 = open plain.</summary>
        public float Open;
        /// <summary>The other side has to come to us.</summary>
        public bool Defending;
    }

    public sealed class Commander
    {
        /// <summary>The game's skill, 0 to 300.</summary>
        public float Tactics;
        public string CultureId;

        /// <summary>0 = guesses, 1 = sees the enemy as he is.</summary>
        public float Judgement => Num.Clamp01(Tactics / Tuning.TacticsSeesAll);
    }

    /// <summary>The battle thought out beforehand: which idea, and who does what.</summary>
    public static class Planning
    {
        private static readonly Strategy[] All = (Strategy[])Enum.GetValues(typeof(Strategy));

        public static bool Leans(string culture, Strategy s)
        {
            switch (culture)
            {
                case "empire": return s == Strategy.HammerAndAnvil || s == Strategy.Vanguard;
                case "vlandia": return s == Strategy.Vanguard || s == Strategy.HoldAndShoot;
                case "sturgia": case "nord": return s == Strategy.HoldAndShoot;
                case "khuzait": case "aserai": return s == Strategy.HarassAndDraw;
                default: return s == Strategy.AllForward;
            }
        }

        /// <summary>Which ideas a commander has at all, at the game's own steps of the skill.</summary>
        public static bool Knows(Commander c, Strategy s)
        {
            float needs = s == Strategy.AllForward ? 0 : s == Strategy.HammerAndAnvil || s == Strategy.HarassAndDraw ? Tuning.TacticsSecond : Tuning.TacticsFirst;
            if (Choices.CultureTeaches && Leans(c.CultureId, s)) needs = needs >= Tuning.TacticsSecond ? Tuning.TacticsFirst : 0;
            return c.Tactics >= needs;
        }

        /// <summary>What the commander takes the enemy for. Only his skill makes him see better; he never gets hidden knowledge.</summary>
        public static Host Guess(in Host real, Commander c, ref Dice dice)
        {
            Host h = real;
            float off = Tuning.CommanderMisjudges * (1 - c.Judgement);
            h.Men *= 1 + off * dice.Luck();
            h.Training = Num.Clamp01(h.Training + off * dice.Luck());
            h.Heavy = Num.Clamp01(h.Heavy + off * dice.Luck() * 0.5f);
            h.Shooters = Num.Clamp01(h.Shooters + off * dice.Luck() * 0.5f);
            h.Spears = Num.Clamp01(h.Spears + off * dice.Luck() * 0.5f);
            return h;
        }

        /// <summary>Whether the army has what the idea asks for.</summary>
        public static bool Possible(Strategy s, in Host own)
        {
            switch (s)
            {
                case Strategy.Vanguard: return own.Heavy >= Tuning.VanguardNeeds;
                case Strategy.HammerAndAnvil: return own.Hammers >= Tuning.HammerNeeds && own.SteadyFoot >= Tuning.AnvilNeeds;
                case Strategy.HoldAndShoot: return own.Shooters >= Tuning.ShootersNeeded;
                case Strategy.HarassAndDraw: return own.Evaders >= Tuning.EvadersNeeded;
                default: return true;
            }
        }

        /// <summary>How well an idea fits both armies and the ground; about 0 to 1.2.</summary>
        public static float Fits(Strategy s, in Host own, in Host foe, in Ground ground)
        {
            float odds = foe.Strength <= 0 ? 1 : Math.Max(-1, Math.Min(1, own.Strength / foe.Strength - 1));
            switch (s)
            {
                case Strategy.Vanguard: return 0.3f + 0.5f * Math.Min(1, own.Heavy / 0.3f) + 0.15f * ground.Open - 0.6f * foe.Spears - 0.2f * Math.Max(0, -ground.Height);
                case Strategy.HammerAndAnvil: return 0.35f + 0.45f * Math.Min(1, own.Hammers / 0.25f) + 0.2f * own.Training - 0.3f * foe.Evaders;
                case Strategy.HoldAndShoot: return 0.35f + 0.8f * (own.Shooters - foe.Shooters) + 0.25f * ground.Height + (ground.Defending ? 0.15f : -0.1f) - 0.2f * Math.Max(0, odds);
                case Strategy.HarassAndDraw: return 0.15f + 0.7f * own.Evaders + 0.25f * ground.Open - 0.4f * Math.Max(0, foe.Shooters - own.Shooters) - 0.2f * foe.Evaders;
                default: return 0.35f + 0.35f * odds;
            }
        }

        /// <param name="current">The plan so far; it counts for more, so a commander doesn't waver. Null before the battle.</param>
        public static Strategy Choose(Commander c, in Host own, in Host guessed, in Ground ground, Strategy? current = null)
        {
            Strategy best = Strategy.AllForward;
            float most = float.MinValue;
            foreach (Strategy s in All)
            {
                if (!Knows(c, s) || !Possible(s, own)) continue;
                float fits = Fits(s, own, guessed, ground) + (Leans(c.CultureId, s) ? Tuning.CultureLeans : 0) + (s == current ? Tuning.KeepsPlan : 0);
                if (fits > most) { most = fits; best = s; }
            }
            return best;
        }

        /// <summary>Gives every unit one job. Whoever must wait for his moment is chosen for discipline, because he will be tempted.</summary>
        public static BattlePlan Assign(Strategy s, IReadOnlyList<BattleUnit> units, Commander c)
        {
            var jobs = new Dictionary<BattleUnit, Job>();
            foreach (BattleUnit u in units) jobs[u] = Usual(s, u);

            if (s == Strategy.HammerAndAnvil)
            {
                List<BattleUnit> fit = units.Where(u => Doctrine.For(u.Kind, u.CultureId).Jobs.Contains(Job.Hammer))
                    .OrderByDescending(u => u.Kind == UnitKind.HeavyCavalry).ThenByDescending(Steady).ToList();
                // One in three guards a flank, so that the enemy's riders don't do the same to us.
                int guards = fit.Count / 3;
                for (int i = 0; i < fit.Count; i++) jobs[fit[i]] = i < fit.Count - guards ? Job.Hammer : Job.GuardFlank;
            }
            List<BattleUnit> foot = units.Where(u => jobs[u] == Job.Line || jobs[u] == Job.Anvil).ToList();
            if (c.Tactics >= Tuning.TacticsSecond && s != Strategy.AllForward && foot.Count >= Tuning.ReserveFrom)
                jobs[foot.OrderByDescending(Steady).First()] = Job.Reserve;

            return new BattlePlan(s, units.Select(u => new Order(u, jobs[u], Commits(s, jobs[u]))).ToList());
        }

        private static float Steady(BattleUnit u) => Obedience.Discipline(u.Training, u.CultureId, false);

        private static Job Usual(Strategy s, BattleUnit u)
        {
            IReadOnlyList<Job> fit = Doctrine.For(u.Kind, u.CultureId).Jobs;
            bool foot = fit.Contains(Job.Line);
            switch (s)
            {
                case Strategy.AllForward: return fit[0] == Job.Anvil ? Job.Line : fit[0];
                case Strategy.Vanguard: return foot ? Job.Line : fit[0];
                case Strategy.HammerAndAnvil: return fit.Contains(Job.Anvil) ? Job.Anvil : fit[0];
                case Strategy.HoldAndShoot: return u.Kind == UnitKind.HeavyCavalry ? Job.Reserve : u.Kind == UnitKind.HorseArchers ? Job.Harass : fit.Contains(Job.Anvil) ? Job.Anvil : fit.Contains(Job.GuardFlank) && !fit.Contains(Job.Shoot) ? Job.GuardFlank : fit[0];
                default: return u.Kind == UnitKind.HeavyCavalry ? Job.Hammer : fit.Contains(Job.Anvil) ? Job.Anvil : fit[0];
            }
        }

        /// <summary>The phase a job waits for.</summary>
        public static Phase Commits(Strategy s, Job job)
        {
            switch (job)
            {
                case Job.Hammer: case Job.Reserve: return Phase.Strike;
                case Job.Vanguard: case Job.Harass: case Job.Shoot: case Job.GuardFlank: return Phase.Approach;
                case Job.Line: return s == Strategy.AllForward ? Phase.Approach : s == Strategy.HoldAndShoot || s == Strategy.HarassAndDraw ? Phase.Strike : Phase.Fix;
                // Who wants to be attacked doesn't go to the enemy before the end.
                default: return s == Strategy.HoldAndShoot || s == Strategy.HarassAndDraw ? Phase.Strike : Phase.Approach;
            }
        }
    }

    /// <summary>What the commander sees of his own plan while it runs.</summary>
    public struct Progress
    {
        public bool Formed;
        /// <summary>Seconds that a unit of ours has been in melee; 0 = none is.</summary>
        public float ContactSeconds;
        public bool EnemyTurnedAway, AnvilWavers, ArrowsGone, EnemyDrawnOut;
        /// <summary>Share of the enemy's units that flee.</summary>
        public float EnemyBroken;
        /// <summary>Seconds in which nobody on the field was hurt.</summary>
        public float QuietSeconds;
        public bool WantsTheFight;
    }

    /// <summary>The phases of a running plan. Only ever forwards; a new plan starts a new course.</summary>
    public sealed class Course
    {
        public readonly Strategy Strategy;
        public Phase Phase { get; private set; } = Phase.Deploy;
        private float _in;

        public Course(Strategy strategy, Phase from = Phase.Deploy) { Strategy = strategy; Phase = from; }

        public Phase Next(in Progress p, float seconds)
        {
            _in += seconds;
            Phase next = Phase;
            if (p.EnemyBroken >= Tuning.PursuesFrom) next = Phase.Pursue;
            else switch (Phase)
            {
                case Phase.Deploy: if (p.Formed || _in >= Tuning.DeployAtMost) next = Phase.Approach; break;
                case Phase.Approach:
                    if (p.ContactSeconds > 0) next = Phase.Fix;
                    // Nothing may wait for ever: arrows run out, and the side that wants the fight has to go in the end.
                    else if (p.ArrowsGone || p.EnemyDrawnOut || p.QuietSeconds >= (p.WantsTheFight ? Tuning.QuietAttacker : Tuning.QuietDefender) || _in >= Tuning.ApproachAtMost) next = Phase.Strike;
                    break;
                case Phase.Fix: if (p.ContactSeconds >= Tuning.HeldFor || p.EnemyTurnedAway || p.AnvilWavers || _in >= Tuning.FixAtMost) next = Phase.Strike; break;
            }
            if (next > Phase) { Phase = next; _in = 0; }
            return Phase;
        }
    }

    public enum Reason { WingGone, HammerDead, FreshMen, PlanImpossible }

    /// <summary>When a commander thinks again. Not at every setback, and the less he knows, the later.</summary>
    public sealed class SecondThoughts
    {
        private float _since = float.MaxValue, _waited;
        private Reason? _reason;

        /// <returns>True when he now makes a new plan (<see cref="Planning.Choose"/>).</returns>
        public bool Next(Reason? reason, Commander c, float seconds)
        {
            if (_since < float.MaxValue) _since += seconds;
            if (_reason == null && reason != null && _since >= Tuning.ReplanAgain) { _reason = reason; _waited = 0; }
            if (_reason == null) return false;
            _waited += seconds;
            if (_waited < Num.Lerp(Tuning.ReplanRaw, Tuning.ReplanBest, c.Judgement)) return false;
            _reason = null; _since = 0;
            return true;
        }

        /// <summary>A unit that is off the plan, or runs, doesn't hear of the new one until it is back.</summary>
        public static bool Hears(bool offPlan, bool broken) => !offPlan && !broken;
    }

    /// <summary>One unit leaving the plan and coming back to it.</summary>
    public sealed class Breakout
    {
        private readonly float _training, _mood;
        private float _calm;

        public bool Off { get; private set; }

        /// <param name="luck">-1 to 1, one for the battle.</param>
        public Breakout(float training, float luck) { _training = training; _mood = luck * Tuning.MoodMost; }

        /// <param name="tempting">What tempts it now, if anything.</param>
        public bool Next(IEnumerable<Temptation> tempting, float discipline, float seconds)
        {
            bool falls = tempting.Any(t => !Obedience.KeepsToPlan(discipline, t, _mood));
            if (falls) { Off = true; _calm = 0; }
            else if (Off && (_calm += seconds) >= Num.Lerp(Tuning.ReturnRaw, Tuning.ReturnBest, _training)) Off = false;
            return Off;
        }
    }

    public enum Voice
    {
        /// <summary>It flees and hears nobody.</summary>
        Fear,
        /// <summary>A direct order, until the unit is handed back.</summary>
        Direct,
        Plan,
        /// <summary>Its own habit.</summary>
        Habit
    }

    public static class Command
    {
        /// <summary>Whom a unit listens to.</summary>
        public static Voice Of(bool broken, bool directOrder, bool offPlan, bool hasJob)
        {
            if (broken) return Voice.Fear;
            if (directOrder && (Choices.DirectOrdersHold || !offPlan)) return Voice.Direct;
            return hasJob && !offPlan ? Voice.Plan : Voice.Habit;
        }
    }
}
