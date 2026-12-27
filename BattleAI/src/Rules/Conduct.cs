using System;
using System.Collections.Generic;

namespace OverhaulBattleAI.Rules
{
    public enum Shape { Line, Loose, ShieldWall, Square, Wedge, Swarm }

    /// <summary>What a unit has to stand against at this moment.</summary>
    public enum Pressure { None, Arrows, Riders, Melee, Surrounded, OwnCharge }

    /// <summary>What a unit goes by when it runs itself: its doctrine, seen through its training and what it carries.</summary>
    public sealed class Standards
    {
        public readonly Doctrine Doctrine;
        public readonly Outfit Outfit;
        public readonly float Training;
        public readonly bool Mounted;

        public Standards(UnitKind kind, string cultureId, float training, Outfit outfit)
        {
            Doctrine = Doctrine.For(kind, cultureId); Outfit = outfit; Training = Num.Clamp01(training);
            Mounted = kind == UnitKind.HeavyCavalry || kind == UnitKind.LightCavalry || kind == UnitKind.HorseArchers;
        }

        public Standards(BattleUnit unit) : this(unit.Kind, unit.CultureId, unit.Training, unit.Outfit) { }

        /// <summary>Seconds to be in order again after a charge.</summary>
        public float FormUpSeconds => Num.Lerp(Tuning.FormUpRaw, Tuning.FormUpBest, Training);

        /// <summary>Riders who evade by habit and are trained enough run away on purpose, to be followed.</summary>
        public bool Feigns => Doctrine.Habit == Habit.Evade && Training >= Tuning.FeignsFrom;

        /// <summary>Enough long weapons to stop horses.</summary>
        public bool Braces => !Mounted && Outfit.Polearms >= Tuning.BracesFrom;

        public bool WallsUp => !Mounted && Outfit.Shields >= Tuning.WallFrom;

        /// <summary>How weak it takes an enemy to be. The luck stays the same for one unit and one enemy (<see cref="Dice.Of"/>).</summary>
        public float Believes(in Weakness look, float luck) => Num.Clamp01(look.Sum + luck * Tuning.UnitMisjudges * (1 - Training));

        public Shape ShapeFor(Pressure pressure)
        {
            if (Mounted)
                return pressure == Pressure.OwnCharge && Doctrine.Habit == Habit.Charge && Training >= Tuning.DrillFrom ? Shape.Wedge
                    : Doctrine.Habit == Habit.Evade || pressure == Pressure.Arrows ? Shape.Loose : Shape.Line;
            switch (pressure)
            {
                case Pressure.Arrows: return WallsUp ? Shape.ShieldWall : Shape.Loose;
                case Pressure.Surrounded: return Training >= Tuning.DrillFrom && (Braces || WallsUp) ? Shape.Square : Shape.Swarm;
                case Pressure.Riders: return Braces || !WallsUp ? Shape.Line : Shape.ShieldWall;
                case Pressure.Melee: return WallsUp && Doctrine.Habit == Habit.Hold ? Shape.ShieldWall : Shape.Line;
                case Pressure.OwnCharge: return Doctrine.OffPlan == Habit.Charge && Training < Tuning.DrillFrom ? Shape.Swarm : Shape.Line;
                default: return Doctrine.Habit == Habit.Shoot ? Shape.Loose : Shape.Line;
            }
        }
    }

    /// <summary>One enemy unit, as one of ours sees it.</summary>
    public struct Seen
    {
        public int Id;
        public UnitKind Kind;
        /// <summary>Metres.</summary>
        public float Gap;
        public Weakness Look;
        /// <summary>It moves towards us.</summary>
        public bool Comes;
        /// <summary>It flees; no danger, and a temptation.</summary>
        public bool Runs;
        /// <summary>Seconds that one of our units has held it in melee; 0 = nobody has.</summary>
        public float HeldSeconds;
        /// <summary>Seconds until another enemy unit can be there to help it.</summary>
        public float HelpSeconds;
        /// <summary>Luck of this unit about that one, -1 to 1, fixed for the battle.</summary>
        public float Luck;

        public bool Riders => Kind == UnitKind.HeavyCavalry || Kind == UnitKind.LightCavalry || Kind == UnitKind.HorseArchers;
    }

    /// <summary>What the unit knows about itself.</summary>
    public struct Own
    {
        /// <summary>Its part in the plan; null = none, it goes by its habit.</summary>
        public Job? Job;
        /// <summary>The plan has reached the phase in which this unit commits itself.</summary>
        public bool Committed;
        /// <summary>It has left the plan (<see cref="Breakout"/>).</summary>
        public bool OffPlan;
        /// <summary>It has arrows, bolts or javelins left.</summary>
        public bool Missiles;
        /// <summary>It is in melee now.</summary>
        public bool InContact;
        /// <summary>It is being shot at.</summary>
        public bool UnderArrows;
        /// <summary>Seconds in which nobody on the field was hurt. Wears down how weak an enemy must look, so that evading ends some day.</summary>
        public float QuietSeconds;
    }

    public enum Move
    {
        /// <summary>Stand in its place.</summary>
        Hold,
        /// <summary>Walk at the enemy in order, fight where it meets him.</summary>
        Advance,
        /// <summary>Stand and shoot.</summary>
        Shoot,
        /// <summary>Circle at bow range and shoot.</summary>
        Skirmish,
        /// <summary>Riders: stay out of reach and to the side, ready to go.</summary>
        WaitAside,
        /// <summary>Set spears or shields against a charge.</summary>
        Brace,
        /// <summary>Get away from what comes.</summary>
        Evade,
        /// <summary>Run away, slowly enough to be followed.</summary>
        FeignFlight,
        /// <summary>Go in with everything.</summary>
        Strike,
        /// <summary>Riders after a pass: out, away from the enemy.</summary>
        PullOut,
        /// <summary>Get back in order.</summary>
        FormUp
    }

    public struct Act
    {
        public Move Move;
        /// <summary>The enemy it is about; -1 = none.</summary>
        public int Target;
        public Act(Move move, int target = -1) { Move = move; Target = target; }
    }

    /// <summary>
    /// How one unit runs itself, in the plan or off it: "captain mode". Keeps the little it has to remember, above all where riders are
    /// in their pass: in, out, form up, and only then again. Asked about twice a second.
    /// </summary>
    public sealed class Conduct
    {
        private readonly Standards _way;
        private Move _pass = Move.Hold;
        private int _target = -1;
        private float _since, _backedAway, _empty, _aside;
        /// <summary>Its patience is gone: no more breaking off halfway. Without arrows it stays so, as there is nothing left to wait for.</summary>
        private bool _allIn;

        public Conduct(Standards way) { _way = way; }

        public Act Next(in Own own, IReadOnlyList<Seen> enemies, float seconds)
        {
            _since += seconds;
            _seconds = seconds;
            // Out of arrows, its own clock runs too: a scuffle elsewhere is no reason to go on waiting.
            _empty = own.Missiles ? 0 : _empty + seconds;
            if (Math.Max(own.QuietSeconds, _empty) >= Tuning.EvadesPatiently + Tuning.PatienceWears) _allIn = true;
            else if (own.Missiles && own.QuietSeconds < Tuning.EvadesPatiently && _pass != Move.Strike) _allIn = false;
            int near = Nearest(enemies);
            if (_way.Mounted && _pass != Move.Hold)
            {
                Act? going = Pass(own, enemies, near);
                if (going != null) return going.Value;
            }
            if (near < 0) return new Act(own.OffPlan || own.Job == null || own.Committed ? Move.FormUp : Move.Hold);

            Habit habit = own.OffPlan ? _way.Doctrine.OffPlan : _way.Doctrine.Habit;
            if (own.OffPlan || own.Job == null || own.Job == Job.Harass) return ByHabit(habit, own, enemies, near);
            return ByJob(own.Job.Value, own, enemies, near);
        }

        // ---- A riders' pass ----

        private Act? Pass(in Own own, IReadOnlyList<Seen> enemies, int near)
        {
            switch (_pass)
            {
                case Move.Strike:
                    int t = Find(enemies, _target);
                    if (t >= 0)
                    {
                        bool evades = _way.Doctrine.Habit == Habit.Evade && !_allIn;
                        // The time counts from the first contact, or a long ride would use it up.
                        if (!own.InContact && !_touched && _since < Tuning.RideInAtMost && !(evades && Threat(enemies, _target) >= 0)) return new Act(Move.Strike, _target);
                        if (!_touched && own.InContact) { _touched = true; _since = 0; }
                        bool enough = _since >= (evades ? Tuning.PassLight : Tuning.PassHeavy);
                        bool help = evades && enemies[t].HelpSeconds < Tuning.HelpMargin;
                        if (_touched && !enough && !help) return new Act(Move.Strike, _target);
                    }
                    Enter(Move.PullOut);
                    return near < 0 ? new Act(Move.FormUp) : new Act(Move.PullOut, enemies[near].Id);
                case Move.PullOut:
                    if (near >= 0 && enemies[near].Gap < Tuning.ClearM && _since < Tuning.PullOutAtMost) return new Act(Move.PullOut, enemies[near].Id);
                    Enter(Move.FormUp);
                    return new Act(Move.FormUp);
                case Move.FormUp:
                    if (_since < _way.FormUpSeconds && Threat(enemies, -1) < 0) return new Act(Move.FormUp);
                    Enter(Move.Hold);
                    return null;
                default: return null;
            }
        }

        private bool _touched;
        private float _seconds;

        private void Enter(Move pass) { _pass = pass; _since = 0; _touched = false; }

        private Act Strike(int id)
        {
            _aside = 0;
            if (_way.Mounted) { Enter(Move.Strike); _target = id; }
            return new Act(Move.Strike, id);
        }

        // ---- What the plan asks ----

        private Act ByJob(Job job, in Own own, IReadOnlyList<Seen> enemies, int near)
        {
            if (!own.Committed) return Waits(own, enemies, near);
            // Its moment may never come. Then riders make their own rather than watch the battle being lost.
            if (_way.Mounted && (job == Job.Hammer || job == Job.GuardFlank) && (_aside += _seconds) >= Tuning.WaitsAtMost) { _aside = 0; return Strike(enemies[Best(enemies, Breakable)].Id); }
            switch (job)
            {
                case Job.Vanguard: return Strike(enemies[Best(enemies, Breakable)].Id);
                case Job.Hammer:
                    int held = Best(enemies, e => e.HeldSeconds >= Tuning.HeldFor || e.Look.TurnedAway >= 0.5f ? 1 + e.Look.Sum : -1);
                    return held >= 0 ? Strike(enemies[held].Id) : Waits(own, enemies, near);
                case Job.Reserve: return Strike(enemies[Best(enemies, e => 1 + e.Look.Sum - Math.Min(0.9f, e.Gap * Tuning.FarPerM))].Id);
                case Job.Line: return Comes(enemies, near) && _way.Braces && enemies[near].Riders ? new Act(Move.Brace, enemies[near].Id) : new Act(Move.Advance, enemies[near].Id);
                // The anvil goes up to the enemy and then stays: it must never follow him.
                case Job.Anvil: return own.InContact || Comes(enemies, near) ? Waits(own, enemies, near) : new Act(Move.Advance, enemies[near].Id);
                case Job.GuardFlank:
                    int prey = Prey(enemies);
                    return prey >= 0 && enemies[prey].Gap <= Tuning.GuardsWithinM ? Strike(enemies[prey].Id) : Waits(own, enemies, near);
                case Job.Shoot: return Shoots(own, enemies, near);
                default: return ByHabit(_way.Doctrine.Habit, own, enemies, near);
            }
        }

        /// <summary>Not its turn yet. It defends itself, no more.</summary>
        private Act Waits(in Own own, IReadOnlyList<Seen> enemies, int near)
        {
            int threat = Threat(enemies, -1);
            if (_way.Mounted)
            {
                if (threat < 0) return own.Missiles && _way.Doctrine.Habit == Habit.Evade ? new Act(Move.Skirmish, enemies[near].Id) : new Act(Move.WaitAside);
                // Heavy riders take a charge at the gallop, not standing. Light ones aren't there.
                return _way.Doctrine.Habit == Habit.Charge && enemies[threat].Riders ? Strike(enemies[threat].Id) : new Act(Move.Evade, enemies[threat].Id);
            }
            if (threat >= 0 && (_way.Braces || _way.WallsUp)) return new Act(Move.Brace, enemies[threat].Id);
            return own.Missiles && enemies[near].Gap <= Tuning.ShootsWithinM ? new Act(Move.Shoot, enemies[near].Id) : new Act(Move.Hold);
        }

        // ---- What it does by itself ----

        private Act ByHabit(Habit habit, in Own own, IReadOnlyList<Seen> enemies, int near)
        {
            float patience = _allIn ? 0 : 1 - Num.Clamp01((own.QuietSeconds - Tuning.EvadesPatiently) / Tuning.PatienceWears);
            int prey = Prey(enemies, _way.Doctrine.StrikesAt * patience, patience <= 0);
            switch (habit)
            {
                case Habit.Evade:
                    int threat = Threat(enemies, -1);
                    if (patience <= 0) return Strike(enemies[prey >= 0 ? prey : near].Id);
                    if (threat >= 0) return new Act(_way.Feigns && !enemies[threat].Riders ? Move.FeignFlight : Move.Evade, enemies[threat].Id);
                    // In, one pass, and out again before help comes; otherwise not at all.
                    if (prey >= 0 && enemies[prey].HelpSeconds >= enemies[prey].Gap / Tuning.RidesAt + Tuning.PassLight) return Strike(enemies[prey].Id);
                    return own.Missiles ? new Act(Move.Skirmish, enemies[near].Id) : new Act(Move.WaitAside);
                case Habit.Shoot: return Shoots(own, enemies, near);
                case Habit.Charge:
                    if (_way.Mounted) return Strike(enemies[Best(enemies, Breakable)].Id);
                    return Strike(enemies[prey >= 0 ? prey : near].Id);
                default:
                    return prey >= 0 ? Strike(enemies[prey].Id) : Waits(own, enemies, near);
            }
        }

        private Act Shoots(in Own own, IReadOnlyList<Seen> enemies, int near)
        {
            int threat = Threat(enemies, -1);
            if (own.InContact) return new Act(Move.Strike, enemies[near].Id);
            if (threat < 0) _backedAway = 0;
            else if (_way.Braces || _way.WallsUp) return new Act(Move.Brace, enemies[threat].Id);
            // They make way for a while; then they turn and fight, or the chase would never end.
            else return new Act((_backedAway += _seconds) <= Tuning.BacksAwayAtMost ? Move.Evade : Move.Strike, enemies[threat].Id);
            if (own.Missiles) return new Act(Move.Shoot, enemies[near].Id);
            // Out of arrows they are poor foot soldiers, but not useless: they join in where the enemy is weak.
            int prey = Prey(enemies, Math.Min(_way.Doctrine.StrikesAt, Tuning.EmptyQuiverStrikesAt));
            return prey >= 0 ? Strike(enemies[prey].Id) : new Act(Move.Hold);
        }

        // ---- Picking out an enemy ----

        /// <summary>The weakest one that it believes to be weak enough; -1 = none.</summary>
        private int Prey(IReadOnlyList<Seen> enemies, float? from = null, bool anyone = false) =>
            Best(enemies, e =>
            {
                float weak = _way.Believes(e.Look, e.Luck);
                // Spears set against riders are no prey, unless they look the other way.
                if (!anyone && _way.Mounted && e.Kind == UnitKind.Spears && e.Look.TurnedAway < 0.5f) return -1;
                return weak >= (from ?? _way.Doctrine.StrikesAt) ? weak : -1;
            });

        /// <summary>Where a first charge breaks through best: loose men without spears, not too far away.</summary>
        private static float Breakable(Seen e) =>
            2 + e.Look.Loose + e.Look.Sum + (e.Kind == UnitKind.Archers || e.Kind == UnitKind.Skirmishers ? Tuning.BreakShooters : 0)
            - (e.Kind == UnitKind.Spears ? Tuning.BreakSpears * (1 - e.Look.TurnedAway) : 0) - Math.Min(0.9f, e.Gap * Tuning.FarPerM);

        /// <summary>The nearest enemy that comes at the unit and is dangerously close; -1 = none.</summary>
        private int Threat(IReadOnlyList<Seen> enemies, int except)
        {
            int best = -1;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i].Id != except && Comes(enemies, i) && (best < 0 || enemies[i].Gap < enemies[best].Gap)) best = i;
            return best;
        }

        private static bool Comes(IReadOnlyList<Seen> enemies, int i) =>
            enemies[i].Comes && !enemies[i].Runs && enemies[i].Gap <= (enemies[i].Riders ? Tuning.ThreatRidersM : Tuning.ThreatFootM);

        private static int Nearest(IReadOnlyList<Seen> enemies)
        {
            // Those who run count only when nobody else is left.
            int best = Best(enemies, e => e.Runs ? -1 : 1e6f - e.Gap);
            return best >= 0 ? best : Best(enemies, e => 1e6f - e.Gap);
        }

        private static int Find(IReadOnlyList<Seen> enemies, int id)
        {
            for (int i = 0; i < enemies.Count; i++) if (enemies[i].Id == id && !enemies[i].Runs) return i;
            return -1;
        }

        /// <summary>The enemy with the highest score; one below 0 is out. A score that must always find someone may not go below 0.</summary>
        private static int Best(IReadOnlyList<Seen> enemies, Func<Seen, float> score)
        {
            int best = -1;
            float most = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                float s = score(enemies[i]);
                if (s >= 0 && (best < 0 || s > most)) { best = i; most = s; }
            }
            return best;
        }
    }
}
