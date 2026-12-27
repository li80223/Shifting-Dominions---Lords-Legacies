using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

/// <summary>
/// A crude battle of whole units on a flat field, to run the rules together and look for stalemates and nonsense. How men move and
/// die here is made up; only the decisions are the module's. Its results say nothing about balance in the game.
/// </summary>
sealed class BattleSim
{
    const float Tick = 0.5f, Touch = 5, Limit = 1500;

    public sealed class Body
    {
        public BattleUnit Unit; public int Id, Side; public float X, Y, FaceX, FaceY, Men, Began, Ammo = 1, ContactFor, Reload;
        public Conduct Conduct; public Standards Way; public UnitMorale Morale; public Breakout Leaves; public Order Order; public Act Act = new Act(Move.Hold);
        public bool Off, Shot, Out; public int Strikes, Breakouts, Waited; public readonly HashSet<int> Touching = new HashSet<int>();
        public bool Fights => !Out && !Morale.Broken;
        public bool Mounted => Way.Mounted;
        public float Speed => Mounted ? Unit.Kind == UnitKind.HeavyCavalry ? 8 : 9.5f : 2.2f;
        public float Power => (Unit.Kind == UnitKind.HeavyCavalry ? 1.7f : Unit.Kind == UnitKind.Archers || Unit.Kind == UnitKind.HorseArchers ? 0.5f : Unit.Kind == UnitKind.Shock ? 1.25f : 1) * (0.5f + Unit.Training);
    }

    public readonly List<Body> All = new List<Body>();
    public readonly Strategy[] Plans = new Strategy[2];
    public float Seconds, Quiet;
    public int Winner = -1, NewPlans;
    readonly Course[] _course = new Course[2];
    readonly Commander[] _lords;
    readonly SecondThoughts[] _thinks = { new SecondThoughts(), new SecondThoughts() };
    readonly int _seed;
    Dice _dice;

    public BattleSim(List<BattleUnit> a, Commander ca, List<BattleUnit> b, Commander cb, int seed, Strategy? forceA = null, Strategy? forceB = null)
    {
        _seed = seed; _dice = new Dice(seed); _lords = new[] { ca, cb };
        var hosts = new[] { Host.Of(a), Host.Of(b) };
        foreach (int side in new[] { 0, 1 })
        {
            List<BattleUnit> units = side == 0 ? a : b;
            Host guess = Planning.Guess(hosts[1 - side], _lords[side], ref _dice);
            Plans[side] = (side == 0 ? forceA : forceB) ?? Planning.Choose(_lords[side], hosts[side], guess, new Ground { Open = 1, Defending = side == 1 });
            _course[side] = new Course(Plans[side]);
            BattlePlan plan = Planning.Assign(Plans[side], units, _lords[side]);
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit u = units[i]; var way = new Standards(u); int dir = side == 0 ? 1 : -1;
                float back = plan.Orders[i].Job == Job.Reserve ? 40 : way.Doctrine.Habit == Habit.Shoot ? -15 : 0;
                float wing = way.Mounted ? (i % 2 == 0 ? 1 : -1) * 90 : 0;
                var body = new Body { Unit = u, Id = All.Count, Side = side, Way = way, Conduct = new Conduct(way), Morale = new UnitMorale(u.Training, false), Order = plan.Orders[i], Men = u.Agents.Count, Began = u.Agents.Count,
                    X = (i - units.Count / 2f) * 22 + wing, Y = -dir * (100 + back), FaceY = dir };
                body.Leaves = new Breakout(u.Training, Dice.Of(seed, body.Id, -1).Luck());
                All.Add(body);
            }
        }
    }

    static float Gap(Body a, Body b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    /// <summary>1 = o is straight in front of b, -1 = behind.</summary>
    static float Front(Body b, Body o) { float g = Math.Max(0.1f, Gap(b, o)); return ((o.X - b.X) * b.FaceX + (o.Y - b.Y) * b.FaceY) / g; }

    public BattleSim Run() { while (Winner < 0 && Seconds < Limit) Step(); return this; }

    public float Left(int side) => All.Where(b => b.Side == side).Sum(b => b.Men) / All.Where(b => b.Side == side).Sum(b => b.Began);

    void Step()
    {
        Seconds += Tick; Quiet += Tick;
        List<Body> here = All.Where(b => !b.Out).ToList();
        foreach (Body b in here)
        {
            var now = here.Where(o => o.Side != b.Side && Gap(o, b) <= Touch).ToList();
            foreach (Body o in now) if (b.Touching.Add(o.Id) && b.Fights) Meet(b, o);
            b.Touching.RemoveWhere(id => now.All(o => o.Id != id));
            b.ContactFor = now.Any(o => o.Fights) ? b.ContactFor + Tick : 0;
        }
        for (int side = 0; side < 2; side++) Lead(side, here);
        var acts = here.Select(b => (b, act: b.Fights ? Decide(b, here) : new Act(Move.Evade))).ToList();
        foreach (var (b, act) in acts) { if (act.Move == Move.Strike && b.Act.Move != Move.Strike) b.Strikes++; if (act.Move == Move.WaitAside) b.Waited++; b.Act = act; b.Shot = false; }
        var hurt = new float[All.Count];
        foreach (Body b in here.Where(x => x.Fights)) { Melee(b, here, hurt); Shoot(b, here, hurt); }
        foreach (Body b in here) Walk(b, here);
        foreach (Body b in here)
        {
            if (hurt[b.Id] > 0) { Quiet = 0; b.Men = Math.Max(0, b.Men - hurt[b.Id]); b.Morale.Losses(b.Men / b.Began); }
            bool was = !b.Morale.Broken;
            var foes = here.Where(o => o.Side != b.Side && o.Fights).ToList();
            b.Morale.Next(new Strain { InContact = b.ContactFor > 0, EnemyGap = foes.Count == 0 ? 999 : foes.Min(o => Gap(o, b)), UnderArrowsWithoutAnswer = b.Shot && b.Act.Move == Move.Hold, Outnumbered = b.Touching.Sum(id => All[id].Men) > 2 * b.Men }, Tick);
            if (b.Men < 1 || Math.Abs(b.X) > 400 || Math.Abs(b.Y) > 400) b.Out = true;
            if (b.Morale.Broken) Broke(b);
        }
        bool a = All.Any(b => b.Side == 0 && b.Fights), z = All.Any(b => b.Side == 1 && b.Fights);
        if (!a || !z) Winner = a ? 0 : z ? 1 : 2;
    }

    readonly HashSet<int> _told = new HashSet<int>();
    void Broke(Body b)
    {
        if (!_told.Add(b.Id)) return;
        foreach (Body o in All.Where(o => o != b && !o.Out && UnitMorale.Spreads(Gap(o, b)))) o.Morale.Suffer(o.Side == b.Side ? Shock.FriendsBreak : Shock.EnemyBreaks);
    }

    void Meet(Body by, Body at)
    {
        if (by.Act.Move != Move.Strike && by.Act.Move != Move.Advance) return;
        float front = Front(at, by);
        if (front < -0.5f) at.Morale.Suffer(Shock.HitInBack); else if (front < 0.4f) at.Morale.Suffer(Shock.HitInSide);
        if (!by.Mounted) return;
        bool set = at.Act.Move == Move.Brace && at.Way.Braces && front > 0.4f;
        if (by.Unit.Kind == UnitKind.HeavyCavalry && !set) at.Morale.Suffer(Shock.HeavyCharge);
        Body loses = set ? by : at;
        loses.Men = Math.Max(0, loses.Men - Math.Min(by.Men, 25) * by.Power * 0.12f); loses.Morale.Losses(loses.Men / loses.Began); Quiet = 0;
    }

    void Lead(int side, List<Body> here)
    {
        var own = here.Where(b => b.Side == side).ToList(); var foes = All.Where(b => b.Side != side).ToList();
        bool Has(Job j) => own.Any(b => b.Fights && b.Order.Job == j);
        Reason? why = Plans[side] == Strategy.HammerAndAnvil && !Has(Job.Hammer) ? Reason.HammerDead : (Reason?)null;
        if (_thinks[side].Next(why, _lords[side], Tick) && own.Any(b => b.Fights))
        {
            var fit = own.Where(b => b.Fights).ToList();
            Host mine = Host.Of(fit.Select(b => b.Unit)), his = Planning.Guess(Host.Of(foes.Where(b => b.Fights).Select(b => b.Unit)), _lords[side], ref _dice);
            Plans[side] = Planning.Choose(_lords[side], mine, his, new Ground { Open = 1 }, Plans[side]); NewPlans++;
            BattlePlan plan = Planning.Assign(Plans[side], fit.Select(b => b.Unit).ToList(), _lords[side]);
            for (int i = 0; i < fit.Count; i++) if (SecondThoughts.Hears(fit[i].Off, false)) fit[i].Order = plan.Orders[i];
            _course[side] = new Course(Plans[side], Phase.Approach);
        }
        _course[side].Next(new Progress
        {
            Formed = Seconds > 5, ContactSeconds = own.Where(b => b.Fights && !b.Mounted).Select(b => b.ContactFor).DefaultIfEmpty(0).Max(), QuietSeconds = Quiet, WantsTheFight = side == 0,
            AnvilWavers = own.Any(b => b.Order.Job == Job.Anvil && b.Morale.Nerve >= Nerve.Wavering), EnemyBroken = foes.Count(b => !b.Fights) / (float)foes.Count,
            ArrowsGone = own.Any(b => b.Way.Outfit.Missiles > 0.5f) && own.Where(b => b.Way.Outfit.Missiles > 0.5f).All(b => b.Ammo <= 0.05f)
        }, Tick);
    }

    Act Decide(Body b, List<Body> here)
    {
        var seen = new List<Seen>();
        foreach (Body o in here.Where(o => o.Side != b.Side))
        {
            float gap = Gap(b, o), front = Front(o, b);
            var friends = here.Where(f => f.Side == o.Side && f != o && f.Fights).ToList();
            seen.Add(new Seen
            {
                Id = o.Id, Kind = o.Unit.Kind, Gap = gap, Runs = !o.Fights, Comes = o.Fights && o.Act.Target == b.Id && (o.Act.Move == Move.Strike || o.Act.Move == Move.Advance),
                HeldSeconds = o.Touching.Any(id => id != b.Id && All[id].Fights) ? o.ContactFor : 0, Luck = Dice.Of(_seed, b.Id, o.Id).Luck(),
                HelpSeconds = friends.Count == 0 ? 60 : friends.Min(f => Gap(f, o) / f.Speed),
                Look = new Weakness { TurnedAway = front < -0.3f ? 1 : front < 0.3f ? 0.5f : 0, Busy = o.Touching.Any(id => id != b.Id) ? 1 : 0, Loose = o.Way.Doctrine.Habit == Habit.Shoot ? 0.7f : 0.4f * (1 - o.Unit.Training), Shaken = o.Morale.Looks,
                    Outnumbered = Math.Max(0, Math.Min(1, here.Where(f => f.Side == b.Side && f.Fights && Gap(f, o) < 60).Sum(f => f.Men) / Math.Max(1, o.Men + friends.Where(f => Gap(f, o) < 40).Sum(f => f.Men)) - 1)) }
            });
        }
        var tempts = new List<Temptation>();
        if (seen.Any(s => s.Runs && s.Gap < 40)) tempts.Add(Temptation.EnemyRunsBeforeThem);
        if (b.Shot && b.Ammo <= 0) tempts.Add(Temptation.ShotAtWithoutAnswer);
        if (seen.Any(s => !s.Runs && s.Gap < 80 && s.Look.Sum > 0.6f)) tempts.Add(Temptation.TargetLooksHelpless);
        if (here.Any(f => f.Side == b.Side && !f.Fights && Gap(f, b) < 40)) tempts.Add(Temptation.FriendsRunBesideThem);
        bool off = b.Leaves.Next(tempts, Obedience.Discipline(b.Unit.Training, b.Unit.CultureId, false), Tick);
        if (off && !b.Off) b.Breakouts++;
        b.Off = off;
        bool pursue = _course[b.Side].Phase == Phase.Pursue;
        return b.Conduct.Next(new Own { Job = pursue ? (Job?)Job.Reserve : b.Order.Job, Committed = _course[b.Side].Phase >= b.Order.CommitsIn, OffPlan = off, Missiles = b.Way.Outfit.Missiles > 0.5f && b.Ammo > 0, InContact = b.ContactFor > 0, UnderArrows = b.Shot, QuietSeconds = Quiet }, seen, Tick);
    }

    void Melee(Body b, List<Body> here, float[] hurt)
    {
        Body o = here.Where(x => x.Side != b.Side && Gap(x, b) <= Touch).OrderBy(x => x.Id == b.Act.Target ? 0 : 1).ThenBy(x => Gap(x, b)).FirstOrDefault();
        if (o == null) return;
        // Only the front ranks fight; from behind they do more, and men who run hardly defend themselves.
        float side = Front(o, b) < 0 ? 1.6f : 1, guard = (0.6f + o.Unit.Training) * (1 + 0.5f * o.Way.Outfit.Shields + 0.5f * o.Way.Outfit.Armour);
        hurt[o.Id] += Math.Min(b.Men, 20) * b.Power * side * (b.Way.Braces && o.Mounted && Front(b, o) > 0.3f ? 1.8f : 1) * (o.Fights ? 1 : 2) / guard * 0.012f * Tick * (0.8f + 0.4f * _dice.Next());
    }

    static Aim AimAt(Body b, Body o, List<Body> here)
    {
        float all = here.Where(x => Gap(x, o) < 12).Sum(x => x.Men), ours = here.Where(x => x.Side == b.Side && Gap(x, o) < 12).Sum(x => x.Men);
        return new Aim { Kind = Missile.Bow, Skill = 20 + 200 * b.Unit.Training, Training = b.Unit.Training, Discipline = Obedience.Discipline(b.Unit.Training, b.Unit.CultureId, false), Ammunition = b.Ammo, ReloadSeconds = 5, Gap = Gap(b, o),
            ComesAt = o.Act.Target == b.Id && o.Act.Move != Move.Hold ? o.Speed : 0, Dense = o.Way.Doctrine.Habit != Habit.Evade, Shields = Front(o, b) > 0.3f ? o.Way.Outfit.Shields : 0, FriendsThere = ours / Math.Max(1, all) };
    }

    void Shoot(Body b, List<Body> here, float[] hurt)
    {
        b.Reload -= Tick;
        if (b.Act.Move != Move.Shoot && b.Act.Move != Move.Skirmish || b.Ammo <= 0 || b.Reload > 0) return;
        Body o = All[b.Act.Target];
        Aim aim = AimAt(b, o, here);
        if (Volleys.Choose(aim, out _) == Fire.Hold) return;
        b.Reload = 5; b.Ammo -= 1 / 24f; o.Shot = true;
        float hits = b.Men * Volleys.Worth(aim) * (b.Mounted ? 0.6f : 1);
        hurt[o.Id] += hits * 0.25f;
        if (Volleys.Frightens((int)hits, (int)o.Men)) o.Morale.Suffer(Shock.Volley);
    }

    void Walk(Body b, List<Body> here)
    {
        Body o = b.Act.Target >= 0 && b.Fights ? All[b.Act.Target] : here.Where(x => x.Side != b.Side && x.Fights).OrderBy(x => Gap(x, b)).FirstOrDefault();
        if (o == null) return;
        float gap = Math.Max(0.1f, Gap(b, o)), dx = (o.X - b.X) / gap, dy = (o.Y - b.Y) / gap, go = 0, turn = 0;
        switch (b.Act.Move)
        {
            case Move.Strike: go = gap > Touch * 0.6f ? 1 : 0; break;
            case Move.Advance: go = gap > Touch * 0.6f ? 0.7f : 0; break;
            case Move.Shoot: go = gap > Volleys.ShootsFrom(AimAt(b, o, here)) ? 0.7f : 0; break;
            case Move.Skirmish: float at = Math.Max(30, Math.Min(90, Volleys.ShootsFrom(AimAt(b, o, here)))); go = gap > at ? 0.7f : gap < at - 15 ? -0.8f : 0; turn = 0.6f; break;
            case Move.WaitAside: go = gap < 70 ? -0.8f : 0; turn = gap < 140 ? 0.3f : 0; break;
            case Move.FeignFlight: go = -0.6f; break;
            case Move.Evade: case Move.PullOut: go = -1; break;
        }
        // A unit in melee can't just walk away: foot leaves slowly, riders not at all in the first moment.
        if (go < 0 && b.ContactFor > 0 && b.Fights) go *= b.Mounted ? 0.7f : 0.4f;
        b.X += (dx * go - dy * turn) * b.Speed * Tick; b.Y += (dy * go + dx * turn) * b.Speed * Tick;
        // The edge of the field stops those who still fight.
        if (b.Fights) { b.X = Math.Clamp(b.X, -300, 300); b.Y = Math.Clamp(b.Y, -300, 300); }
        // It turns to its first enemy only; a second one finds its side or back.
        if (b.ContactFor > Tick && b.Fights && b.Touching.Count > 0) o = All[b.Touching.First()];
        gap = Math.Max(0.1f, Gap(b, o)); int look = b.Fights ? 1 : -1;
        b.FaceX = look * (o.X - b.X) / gap; b.FaceY = look * (o.Y - b.Y) / gap;
    }
}
