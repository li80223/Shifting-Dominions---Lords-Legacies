// Are fights short, and does thinking pay? Whole fights with the real rules for blocks, breath, wear, haste, close quarters and soldiers' eyes.
// What the engine adds is measured or guessed: see Man. The hits that bring a man down are Damage's targets, not measured.
using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulCombat;

static class FightTests
{
    /// <summary>Spam: always strikes. Burst: goes in, a few blows, rests. Patient: blocks and strikes at openings, and goes in when nothing happens. Waits: never begins anything.</summary>
    public enum Way { Spam, Burst, Patient, Waits }
    enum Doing { Free, Draws, Swings, Recovers, Reels, Lies }

    /// <summary>A weapon and how many clean hits bring a man in light armour down, about.</summary>
    public sealed class Kit
    {
        public string Name; public Weapon Weapon, Shield; public bool Stabs, HasShield; public float Speed, Harm;
        public float Reach => Math.Max(1.3f, StepIn.Reach(Weapon.LengthM));
        /// <summary>What is left of a blow's force up close. The rule and its numbers are Damage's (0.20.0); here only so that the weapons compare.</summary>
        public float Bites(float gap)
        {
            float room = gap - 0.15f, L = Weapon.LengthM, x = Stabs ? L < 0.6f ? 1f : (room / L - 0.6f) / 0.35f : (room / (0.5f + 0.6f * L) - 0.55f) / 0.55f;
            x = Math.Max(0f, Math.Min(1f, x));
            return 0.05f + 0.95f * x * x * (3f - 2f * x);
        }
    }

    /// <summary>What both men wear, for the fights in heavy armour. A blow of full force to a man who is ready and to one who is wholly open: what it takes of him, and how often armour stops it.
    /// From Damage 0.20.0's rules (its tier 5 sword, or hammer, on its Legionary), all over the body as it aims in its own duels.</summary>
    public sealed class Suit
    {
        public float Ready, Open, ReadyStops, OpenStops;
        public Func<float, float, (float harm, bool stopped)> Ask;
        public (float harm, bool stopped) Meets(float open, float force, float roll) => Ask != null ? Ask(open, force) : (force * (Ready + (Open - Ready) * open), roll < ReadyStops + (OpenStops - ReadyStops) * open);
    }
    /// <summary>A tier 5 sword on a tier 5 legionary, as Damage 0.20.0 has it.</summary>
    public static readonly Suit Heavy = new Suit { Ready = 0.098f, Open = 0.303f, ReadyStops = 0.85f, OpenStops = 0.40f };
    /// <summary>Null: light armour, by the weapon's own Harm, as in all the older fights.</summary>
    public static Suit Wears;
    /// <summary>Whether they grapple, by the soldiers' own rule, and with the newer hold.</summary>
    public static bool Grapples, NewHold;
    /// <summary>How the tries ended, counted by name, when somebody wants to know.</summary>
    public static Dictionary<string, int> Ends;

    public static readonly Kit Sword = new Kit { Name = "sword", Weapon = new Weapon(1.50f, 1.01f, 0.38f), Speed = 25.3f, Harm = 0.70f };
    public static readonly Kit Dagger = new Kit { Name = "dagger", Weapon = new Weapon(0.45f, 0.40f, 0.30f), Stabs = true, Speed = 9f, Harm = 0.55f };
    public static readonly Kit Spear = new Kit { Name = "spear", Weapon = new Weapon(1.60f, 1.90f, 0.45f, twoHanded: true), Stabs = true, Speed = 9f, Harm = 0.70f };
    public static readonly Kit Great = new Kit { Name = "two-handed axe", Weapon = new Weapon(3.00f, 1.30f, 0.62f, twoHanded: true, head: true), Speed = 24f, Harm = 1.05f };
    public static readonly Kit Shielded = new Kit { Name = "sword and shield", Weapon = Sword.Weapon, Speed = 25.3f, Harm = 0.70f, HasShield = true, Shield = new Weapon(4f, 0.6f, 0.4f, shield: true) };

    /// <summary>In steps of 0.02 s, on a line. The engine draws back for about 0.4 s, and a blow that lets go arrives after 0.38 s, or runs 0.64 s when it meets nothing
    /// (duels of 2026-12-25). He sways the blow past him in one of seven tries whatever the other does.</summary>
    sealed class Man
    {
        const float Draw = 0.24f, Runs = 0.64f, Reeling = 0.5f, Misses = 0.15f, In = 1.6f, Back = 1.0f, Inside = 0.5f, Follows = 1.0f;
        static readonly Side[] Sides = { Side.Left, Side.Right, Side.Up };
        readonly Way _way; readonly Kit _kit; readonly float _skill, _reaction; readonly Random _random;
        readonly Tempo _tempo = new Tempo();
        readonly GuardWear _wear = new GuardWear();
        readonly BlockRow _blocks;
        readonly SoldierEyes _eyes = new SoldierEyes();
        Doing _doing; Side _side;
        float _until, _thinks, _how, _which, _openSince = float.NaN, _quietSince, _pressAt = float.PositiveInfinity, _letGo;
        int _left, _number, _watched, _planned;
        bool _misses;
        public float X;
        float _shaken = float.NegativeInfinity, _looks;
        /// <summary>Until then he begins no blow, as his last was stopped; when he means to strike back, and at whom.</summary>
        float _rests = float.NegativeInfinity, _answers = float.PositiveInfinity; Man _stopped;
        /// <summary>In a hold, or reaching for one: his own rules rest.</summary>
        public bool Bound;
        public int Stops;
        public float Skill => _skill;
        public float Tired(float now) => Exhaustion.Of(Left(now));
        public bool Lying => _doing == Doing.Lies;
        public bool Busy(float now) => _doing != Doing.Free;
        /// <summary>As others are told, and as Damage reads it: 0 ready, 1 wholly open.</summary>
        float Openness(float now) => _doing == Doing.Swings || _doing == Doing.Lies ? 1f : Math.Max(0f, Math.Min(1f, Math.Max(_doing == Doing.Recovers || _doing == Doing.Reels ? _until - now : 0f, _shaken - now) / 0.5f));
        public float Told(float now) => _doing == Doing.Swings ? 1f : Math.Max(_doing == Doing.Recovers || _doing == Doing.Reels || _doing == Doing.Lies ? _until - now : 0f, _shaken - now);
        public bool Shaken(float now) => _doing == Doing.Free && now < _shaken;
        public Wrestler Body => new Wrestler(110f, 150f, _skill, _kit.Weapon, true);
        public Kit Holds => _kit;
        public bool Looks(float now) { if (now < _looks) return false; _looks = now + Tuning.LookEvery; return true; }
        public void Frees(After what, float now)
        {
            Bound = false;
            Do(what == After.Free ? Doing.Free : what == After.KnockDown ? Doing.Lies : Doing.Reels, what == After.KnockDown ? Tuning.ThrowDownTime : what == After.Open ? Tuning.GrabOpening : what == After.Stagger ? Reeling : 0f, now);
        }
        public void Taken(float now) { Bound = true; _left = 0; Do(Doing.Free, 0f, now); }
        /// <summary>A blow in a hold, at a man who can't turn his armour to it.</summary>
        public void Strikes(Man at, float force) { at.Health -= Wears.Meets(1f, force * _kit.Bites(Tuning.GrabArrives), R()).harm * (0.75f + 0.5f * R()); }
        public readonly Breath Breath = new Breath(true, 100);
        public float Health = 1f, Winded, Struck = float.NaN;
        public int Blows, Tried, Stopped, Turned, Seen;
        public Man At;
        /// <summary>Hit while he reaches for the other.</summary>
        public bool Struck2;
        /// <summary>Battle AI's rule: one strikes, a second only when their enemy stands open. And whether the enemy keeps them in a row, so that one man alone reaches him.</summary>
        public bool Turns, Row;
        public List<Man> Friends;

        public Man(Way way, Kit kit, float skill, Random random, float x)
        {
            _way = way; _kit = kit; _skill = skill; _random = random; X = x; _blocks = new BlockRow(_wear);
            _reaction = Tuning.SoldierReaction - Tuning.SoldierReactionSkill * skill / 300f;
        }

        float R() => (float)_random.NextDouble();
        float Left(float now) { Breath.Read(now, out float left, out _, out _); return left; }
        void Do(Doing what, float seconds, float now) { _doing = what; _until = now + seconds; }
        public bool Strikes2 => Threatens;
        bool Threatens => _doing == Doing.Draws || _doing == Doing.Swings;
        bool Open(float now) => _doing == Doing.Recovers || _doing == Doing.Reels || _doing == Doing.Lies || now < _shaken || _wear.Broken(now);
        float Gap(Man other) => Math.Abs(X - other.X);
        float Gap2(Man friend) => Math.Abs(friend.X - At.X);
        public bool Down => Health <= 0.001f;

        float Speeds(float left) => Swings.Quick(_kit.Weapon, _skill) * Swings.Speed(Swings.InSteps(left));

        void Strike(float now)
        {
            _side = _kit.Stabs ? Side.Down : Sides[_random.Next(3)];
            _number++;
            _misses = R() < Misses;
            _tempo.Skill = _skill;
            float own = AttackSpeed.WindUp(_kit.Weapon, _kit.Stabs, _skill) * Swings.Drag(Left(now)), more = Tempo.WindUp(_tempo.Haste(now)) * CloseQuarters.Draw(_kit.Weapon, _kit.Stabs, Gap(At));
            // Our wind-up only makes the engine's longer.
            Do(Doing.Draws, Math.Max(Draw, own * more + (Draw - Math.Min(Draw, own))), now);
            _blocks.GiveUp(now);
        }

        public void Step(List<Man> foes, float now, float dt)
        {
            if (Down || Bound) return;
            if (At == null || At.Down) At = foes.Where(f => !f.Down).OrderBy(Gap).FirstOrDefault();
            if (At == null) return;
            float left = Left(now), tired = Exhaustion.Of(left), rested = left / Math.Max(1f, Breath.Cap) * 100f;
            if (left < 35f) Winded += dt;
            // A shield held up gives him less rest.
            bool shieldUp = _kit.HasShield && _way != Way.Spam && _doing == Doing.Free && _eyes.Alert(now);
            Breath.Rest(now, 0f, 100f, shieldUp ? Choices.ShieldRecovers : 1f);
            if (_doing != Doing.Free && _doing != Doing.Swings && now >= _until)
            {
                if (_doing == Doing.Draws)
                {
                    Breath.Spend(_tempo.Strikes(Swings.Cost(_kit.Weapon, _kit.Stabs), now), now);
                    Blows++;
                    _letGo = now;
                    Do(Doing.Swings, (_misses ? Runs : Tuning.BlowArrives) / Speeds(left), now);
                }
                else { Do(Doing.Free, 0f, now); _thinks = now + (_way == Way.Spam ? 0.3f : 0.15f) * (0.7f + 0.6f * R()); }
            }
            if (_doing == Doing.Swings && now >= _until) Arrive(now, left, tired);

            // Whom he watches: the first who threatens him, else his own man.
            Man eyes = foes.Where(f => !f.Down && f.At == this && f.Threatens).OrderBy(f => f._doing == Doing.Swings ? 0 : 1).FirstOrDefault() ?? At;
            int near = Math.Max(1, foes.Count(f => !f.Down && f.At == this && Gap(f) < f._kit.Reach + 0.5f));
            if (_way != Way.Spam && eyes.Threatens)
            {
                int key = foes.IndexOf(eyes) * 10000 + eyes._number;
                if (_watched != key) { _watched = key; _how = R(); _which = R(); }
                _eyes.See(foes.IndexOf(eyes), eyes._side, eyes._kit.Stabs, _skill, tired, near, _how, _which, now);
                if (eyes._doing == Doing.Swings && _planned != key)
                {
                    _planned = key;
                    _pressAt = SoldierTiming.Begins(eyes._letGo + Swings.Arrives(eyes.Speeds(eyes.Left(now))), _kit.Weapon, _skill, 1f, _wear.At(now), tired, near, R(), R(), eyes._kit.Stabs);
                }
                if (!_kit.HasShield && _planned == key && now >= _pressAt && _eyes.Alert(now) && _doing == Doing.Free && _blocks.Free(now) && Gap(eyes) < eyes._kit.Reach + 0.3f)
                {
                    Side side = eyes._kit.Stabs ? (_which < SoldierEyes.Right(_skill, tired, near) ? Side.Left : Side.Up) : _eyes.Side;
                    if (_blocks.Press(side, _kit.Weapon, _skill, 1f, tired, now, out float cost)) { Breath.Spend(cost, now); Tried++; }
                    _pressAt = float.PositiveInfinity;
                }
            }
            if (At._doing != Doing.Free) _quietSince = now;
            if (!At.Open(now)) _openSince = float.NaN; else if (float.IsNaN(_openSince)) _openSince = now;

            // Feet: he wants to be where his weapon is at home, and keeps a longer weapon's point away when he waits.
            float gap = Gap(At), mine = StepIn.EndsAt(_kit.Weapon.LengthM, _kit.Weapon.Head), away = At._kit.Reach + 0.4f;
            bool goes = _way == Way.Spam || _way == Way.Burst && (_left > 0 || rested >= 70f || !float.IsNaN(_openSince) && left > 25f) || _way == Way.Patient && (rested > 60f && now - _quietSince > 1f || !float.IsNaN(_openSince) && left > 25f);
            // Against a much longer weapon he wants to get inside.
            if (At._kit.Weapon.LengthM > _kit.Weapon.LengthM + Inside) mine = Math.Min(mine, Choices.CloseFull);
            float want = goes ? mine : away;
            if (Row && Friends.Where(f => !f.Down).OrderBy(Gap2).First() != this) want = Math.Max(want, Friends.Where(f => !f.Down).Min(Gap2) + 1.1f);
            if (_doing == Doing.Free || _doing == Doing.Draws || _doing == Doing.Swings)
            {
                // His feet go on during a blow, at the combat walk.
                float step = gap > want + 0.05f ? Math.Min((_doing == Doing.Swings ? Follows : In) * dt, gap - want) : gap < want - 0.05f && _doing == Doing.Free ? -Back * dt : 0f;
                X += Math.Sign(At.X - X) * step;
            }
            if (_doing != Doing.Free || now < _thinks || _blocks.At(now) is ShortBlock b && b.Shows(now) || gap > _kit.Reach) return;

            // He has the initiative: his block stopped the other's blow, who can't go on yet.
            bool first = now >= _answers && _stopped == At && now < At._rests;
            if (now > _answers) _answers = float.PositiveInfinity;
            if (now < _rests) return;
            if (first && _way != Way.Spam && _way != Way.Waits && left > 25f) { Strike(now); return; }

            if (Turns && Friends.Any(f => f != this && !f.Down && f.Threatens) && !At.Open(now)) return;
            bool opening = !float.IsNaN(_openSince) && now - _openSince > _reaction, quiet = now - _quietSince > 1f && !At.Threatens, danger = eyes.Threatens && _eyes.Alert(now);
            switch (_way)
            {
                case Way.Spam: Strike(now); break;
                case Way.Waits: if (opening && left > 25f) Strike(now); break;
                case Way.Patient: if (opening && left > 25f || quiet && rested > 60f) Strike(now); break;
                default:
                    if (_left > 0) { _left--; Strike(now); }
                    else if (rested >= 70f && !danger || opening && left > 25f) { _left = Tempo.Links(_skill) - 1; Strike(now); }
                    break;
            }
        }

        void Arrive(float now, float left, float tired)
        {
            BlowEnding how = BlowEnding.Missed;
            Man enemy = At;
            // He stepped back out of it.
            if (Gap(enemy) > _kit.Reach + 0.25f) _misses = true;
            if (!_misses && !enemy.Down)
            {
                float its = Exhaustion.Of(enemy.Left(now)), speed = _kit.Speed * Swings.Strength(Swings.InSteps(left)), gap = Gap(enemy);
                Weapon guard = enemy._kit.HasShield ? enemy._kit.Shield : enemy._kit.Weapon;
                float strain = Blocking.Strain(_kit.Weapon, speed, _kit.Stabs, guard, enemy._skill, Exhaustion.Guard(its)), share = CloseQuarters.Block(guard, gap);
                ShortBlock block = enemy._blocks.At(now);
                bool shield = enemy._kit.HasShield, up = shield ? enemy._doing == Doing.Free && enemy._eyes.Alert(now) && enemy._way != Way.Spam : block != null;
                Side to = shield ? enemy._eyes.Side : block?.Side ?? Side.None;
                var m = new Meeting
                {
                    SideRule = true, TurnRule = true, StabRule = true, Facing = 1f, Strain = strain, Shield = shield, Thrust = _kit.Stabs, Helpless = enemy._doing == Doing.Lies || enemy._doing == Doing.Swings || enemy._doing == Doing.Reels || enemy._doing == Doing.Recovers || !up,
                    Broken = enemy._wear.Broken(now), RightSide = to == GuardTurn.Against(_side), Covers = shield ? up : block != null && block.Covers(now, share), Halfway = !shield && block != null && block.Parries(now, share),
                    Parried = !shield && block != null && block.Parries(now, share), TurnsStab = !shield && block != null && (to == Side.Left || to == Side.Right) && block.Parries(now, share * Choices.BlockStabs)
                };
                Defence met = Blocking.Meet(m);
                enemy.Seen++;
                if (!Blocking.Passes(met) && !shield && !enemy._blocks.Take()) met = Defence.Open;
                if (met == Defence.Blocked && enemy._wear.Takes(enemy.At == this ? 1 : 2, Blocking.StrainOf(m), shield, now, shield ? 1f : Choices.BlockedWears)) met = Defence.Overpowered;
                if (met == Defence.Parried) { enemy._wear.Parried(now); enemy._blocks.Parried(now); enemy.Turned++; enemy.Breath.Met(met, strain, now); }
                else if (met == Defence.Blocked) { if (shield) enemy.Breath.Met(met, Blocking.StrainOf(m), now); else enemy.Breath.Regain(enemy._blocks.Stopped(strain, now)); enemy.Stopped++; }
                if (!shield && !Blocking.Passes(met))
                {
                    _rests = now + FirstBlow.Rests(strain, false, met == Defence.Parried);
                    enemy._stopped = this;
                    enemy._answers = FirstBlow.Answers(enemy._skill, R()) ? now + FirstBlow.After(enemy._skill, its) : float.PositiveInfinity;
                }
                else if (Blocking.Passes(met)) enemy._answers = float.PositiveInfinity;
                how = met == Defence.Blocked ? BlowEnding.Blocked : met == Defence.Parried ? BlowEnding.Parried : met == Defence.Overpowered ? BlowEnding.GuardBroken : BlowEnding.Hit;
                if (how == BlowEnding.Hit || how == BlowEnding.GuardBroken)
                {
                    float force = (how == BlowEnding.Hit ? 1f : 0.5f) * Swings.Force(left) * _kit.Bites(Gap(enemy));
                    if (Wears == null) enemy.Health -= _kit.Harm * (0.75f + 0.5f * R()) * force;
                    else
                    {
                        var (harm, stopped) = Wears.Meets(enemy.Openness(now), force, R());
                        enemy.Health -= harm * (0.75f + 0.5f * R());
                        Stops = stopped ? Stops + 1 : 0;
                    }
                    enemy._left = 0;
                    enemy._blocks.Stop();
                    if (float.IsNaN(enemy.Struck)) enemy.Struck = now;
                    if (!shield && how != BlowEnding.GuardBroken && block != null && !block.GivenUp) enemy._shaken = now + Choices.MissedBlockTells;
                    if (enemy.Bound) enemy.Struck2 = true;
                    else if (enemy._doing != Doing.Lies) enemy.Do(Doing.Reels, how == BlowEnding.GuardBroken ? Choices.BrokenOpens : !shield && block != null && !block.GivenUp ? Math.Max(Reeling, Choices.MissedBlockOpens) : Reeling, now);
                }
            }
            float extra = _tempo.Ends(how);
            if (extra > 0f) Breath.Spend(extra, now); else Breath.Regain(-extra);
            if (how == BlowEnding.Missed || how == BlowEnding.Parried) _left = 0;
            float recovers = AttackSpeed.Recovery(_kit.Weapon, _kit.Stabs, _skill) * Swings.Drag(left) * Exhaustion.Recovery(tired) * CloseQuarters.Recovery(_kit.Weapon, _kit.Stabs, Gap(enemy));
            Do(Doing.Recovers, how == BlowEnding.Parried ? Choices.ParriedOpens : how == BlowEnding.Missed ? recovers * Tuning.RecoverMiss : recovers, now);
        }
    }

    /// <summary>Two men, one of whom reaches for the other: the real rules of both holds.</summary>
    sealed class Hold
    {
        readonly Man _a, _b; readonly Grapple _rules; readonly Random _random;
        readonly HeldSoldier _mindA = new HeldSoldier(), _mindB = new HeldSoldier();
        readonly SoldierContest _wantsA = new SoldierContest(), _wantsB = new SoldierContest();
        Contest _contest;
        public bool Held, Thrown, Over;
        public Man Seizer => _a; public Man Victim => _b;

        public Hold(Man a, Man b, Random random, float lunge, float now)
        {
            _a = a; _b = b; _random = random; a.Taken(now); a.Struck2 = false;
            _rules = new Grapple(a.Body, a.Breath, b.Body, b.Breath, now, lunge);
        }

        float R() => (float)_random.NextDouble();

        public void Step(GrabRests rests, float now, float dt)
        {
            if (_a.Down || _b.Down) { End(After.Free, After.Free, rests, now); return; }
            float gap = Math.Abs(_a.X - _b.X);
            if (_contest != null)
            {
                bool standing = _contest.Phase == ContestPhase.Standing;
                float shareA = _a.Breath.Left / 100f, shareB = _b.Breath.Left / 100f;
                ContestOutput c = _contest.Step(_wantsA.Decide(_contest, true, _a.Skill, shareA, _a.Tired(now), false, _contest.ToFollow(true), now, R), _wantsB.Decide(_contest, false, _b.Skill, shareB, _b.Tired(now), false, _contest.ToFollow(false), now, R), now);
                if (c.SeizerLands != CloseBlow.None) _a.Strikes(_b, _contest.ForceOf(true));
                if (c.HeldLands != CloseBlow.None) _b.Strikes(_a, _contest.ForceOf(false));
                Thrown |= c.Falls;
                if (c.Phase == ContestPhase.Over) End(c.Seizer, c.Held, rests, now);
                return;
            }
            bool holds = _rules.Phase == GrapplePhase.Hold;
            var a = new GrappleInput { Struck = _a.Struck2, Roll = R() }; var b = new GrappleInput { Roll = R() };
            _a.Struck2 = false;
            b.Busy = !_rules.Closed && _b.Busy(now);
            if (!holds) b.Counter = _mindB.Counters(_b.Skill, _rules.Closed || !b.Busy, R(), _rules.Closes, now);
            else
            {
                a.Act = SoldierGrab.Act(true, Sees(_a, _b, _rules.ThrowChance(true), now)); b.Act = SoldierGrab.Act(false, Sees(_b, _a, _rules.ThrowChance(false), now));
                a.Parry = _mindA.Parries(_a.Skill, _rules.LandsAt(false), R(), now); b.Parry = _mindB.Parries(_b.Skill, _rules.LandsAt(true), R(), now);
            }
            if (!_rules.Closed && gap > Tuning.GrabArrives) _a.X += Math.Sign(_b.X - _a.X) * Math.Min(gap - Tuning.GrabArrives, 3.5f * dt);
            GrapplePhase before = _rules.Phase;
            GrappleOutput o = _rules.Step(a, b, gap, 1f, false, now, dt);
            if (before == GrapplePhase.Reach && _rules.Closed) _b.Taken(now);
            if (before == GrapplePhase.Counter && o.Phase == GrapplePhase.Hold)
            {
                Held = true;
                if (NewHold) _contest = new Contest(_a.Body, HeldWeapon.Blade, _a.Breath, _b.Body, HeldWeapon.Blade, _b.Breath, now);
            }
            if (o.SeizerBlow == BlowResult.Lands) _a.Strikes(_b, _rules.ForceOf(true));
            if (o.HeldBlow == BlowResult.Lands) _b.Strikes(_a, _rules.ForceOf(false));
            Thrown |= o.End == GrappleEnd.Thrown;
            if (o.Phase == GrapplePhase.Over) End(o.Seizer, o.Held, rests, now);
        }

        void End(After a, After b, GrabRests rests, float now)
        {
            Over = true;
            string how = _contest != null ? _contest.End + (Thrown ? ", on the ground" : "") : _rules.End.ToString();
            if (Ends != null) Ends[how] = Ends.TryGetValue(how, out int n) ? n + 1 : 1;
            bool was = _b.Bound;
            _a.Frees(a, now);
            if (was) _b.Frees(b, now);
            rests.Over(0, 1, Held, now);
        }

        public static GrabMoment Sees(Man a, Man b, float throws, float now) => new GrabMoment
        {
            EnemyOpen = b.Told(now) >= Grabs.Seconds(Grabs.Lunge(Math.Abs(a.X - b.X), Choices.SoldiersLunge)), EnemyTired = b.Tired(now), OwnTired = a.Tired(now), OwnFitness = 1f, HeavyArmour = true, ThrowChance = throws,
            ShortBlade = a.Holds.Weapon.LengthM <= Tuning.HoldShortBlade, Stops = a.Stops, HeavyWeapon = SoldierGrab.Heavy(a.Holds.Weapon), EnemyStrikes = b.Strikes2,
            SpentByThrow = SoldierGrab.Spends(a.Breath.Left, Swings.Cost(a.Holds.Weapon, false), Tuning.ThrowCost)
        };
    }

    /// <summary>For each man: a try to take hold every so many seconds of fighting; and of all tries, how many held and how many brought him down.</summary>
    public struct Outcome { public float Wins, Seconds, Endless, Works, HisWorks, Blows, Middle, Nine, TryEvery, Held, Down, Tries; }

    public static Outcome Fights(Way mine, Kit kit, float skill, Way his, Kit hisKit, float hisSkill, int many = 1, int fights = 1000, bool turns = false, bool row = false)
    {
        var o = new Outcome();
        var times = new List<float>();
        float seen = 0, held = 0, hisSeen = 0, hisHeld = 0;
        float tries = 0, holds = 0, downs = 0, limit = Wears == null ? 121f : 301f;
        for (int f = 0; f < fights; f++)
        {
            Hold hold = null; var restsOf = new[] { new GrabRests(), new GrabRests() };
            var random = new Random(1000 + f);
            var us = new List<Man> { new Man(mine, kit, skill, random, 0f) };
            var them = Enumerable.Range(0, many).Select(i => new Man(his, hisKit, hisSkill, random, row ? 3f + 1.2f * i : (i % 2 == 0 ? 3f : -3f) * (1 + i / 2))).ToList();
            foreach (Man m in them) { m.Friends = them; m.Turns = turns; m.Row = row; }
            float t = 1f;
            for (; t < limit && us.Any(m => !m.Down) && them.Any(m => !m.Down); t += 0.02f)
            {
                foreach (Man m in f % 2 == 0 ? us.Concat(them) : them.Concat(us)) m.Step(us.Contains(m) ? them : us, t, 0.02f);
                if (!Grapples || many > 1) continue;
                if (hold != null)
                {
                    // One book for each direction: who reached for whom.
                    GrabRests book = restsOf[hold.Seizer == us[0] ? 0 : 1];
                    hold.Step(book, t, 0.02f);
                    if (hold.Over) { holds += hold.Held ? 1 : 0; downs += hold.Thrown ? 1 : 0; hold = null; }
                    continue;
                }
                foreach (Man m in new[] { us[0], them[0] })
                {
                    Man other = m == us[0] ? them[0] : us[0];
                    if (hold != null || !m.Looks(t) || m.Down || other.Down || other.Lying || m.Busy(t) || m.Told(t) > 0f && m.Shaken(t) == false) continue;
                    float gap = Math.Abs(m.X - other.X);
                    GrabMoment sees = Hold.Sees(m, other, Wrestling.ThrowChance(m.Body, m.Breath.Left / 100f, other.Body, other.Breath.Left / 100f), t);
                    bool gives = SoldierGrab.GivesUpBlows(sees), lunges = Choices.SoldiersLunge || gives && Choices.StoppedLunges;
                    int me = m == us[0] ? 0 : 1;
                    if (Grabs.Reach(gap, 1f, lunges) != NoGrab.None || !SoldierGrab.Wants(sees) || restsOf[me].Since(0, 1, t) < Tuning.GrabAgain || restsOf[1 - me].Since(0, 1, t) < Tuning.GrabAgain || !restsOf[me].SoldierMay(0, 1, t, gives)) continue;
                    hold = new Hold(m, other, random, Grabs.Lunge(gap, lunges), t);
                    tries++;
                }
            }
            t -= 1f;
            if (t >= limit - 1.1f) o.Endless++;
            bool lost = us[0].Down, won = them.All(m => m.Down);
            o.Wins += won && !lost ? 1f : lost && !won ? 0f : us[0].Health > them.Average(m => m.Health) ? 1f : 0f;
            o.Seconds += t; times.Add(t);
            o.Blows += us[0].Blows + them.Sum(m => m.Blows);
            seen += us[0].Seen; held += us[0].Stopped + us[0].Turned; hisSeen += them.Sum(m => m.Seen); hisHeld += them.Sum(m => m.Stopped + m.Turned);
        }
        times.Sort();
        o.Middle = times[fights / 2]; o.Nine = times[fights * 9 / 10];
        o.TryEvery = tries > 0f ? 2f * times.Sum() / tries : float.PositiveInfinity; o.Held = holds / Math.Max(1f, tries); o.Down = downs / Math.Max(1f, tries); o.Tries = tries / fights;
        o.Works = held / Math.Max(1f, seen); o.HisWorks = hisHeld / Math.Max(1f, hisSeen);
        o.Wins /= fights; o.Seconds /= fights; o.Endless /= fights; o.Blows /= fights;
        return o;
    }

    public static Outcome Say(string name, Way a, Kit k, float s, Way b, Kit l, float t, int many = 1, bool turns = false, bool row = false)
    {
        Outcome o = Fights(a, k, s, b, l, t, many, 1000, turns, row);
        Console.WriteLine($"INFO {name,-44} skill {s,3} against {t,3}: wins {o.Wins,4:P0} | half are over in {o.Middle,4:0.0} s, average {o.Seconds,4:0.0} | {o.Blows,4:0.0} blows | stopped {o.Works:P0} and {o.HisWorks:P0} | {o.Endless:P0} without an end");
        return o;
    }

    public static void Run(Action<string, bool> check)
    {
        float[] skills = { 0f, 100f, 200f, 300f };
        foreach (float s in skills)
        {
            check($"skill {s}: standing there and only waiting loses", Fights(Way.Burst, Sword, s, Way.Waits, Sword, s, 1, 300).Wins > 0.9f);
            check($"skill {s}: a man who blocks and strikes back beats a spammer", Fights(Way.Patient, Sword, s, Way.Spam, Sword, s, 1, 300).Wins > 0.6f);
            check($"skill {s}: so do bursts, though less clearly", Fights(Way.Burst, Sword, s, Way.Spam, Sword, s, 1, 1000).Wins > 0.5f);
            check($"skill {s}: half of all fights between two who mean it are over in 15 s", Fights(Way.Burst, Sword, s, Way.Burst, Sword, s, 1, 300).Middle < 15f);
        }
        check("skill counts", Fights(Way.Patient, Sword, 300f, Way.Patient, Sword, 150f, 1, 300).Wins > 0.7f);
        Outcome shield = Fights(Way.Burst, Shielded, 150f, Way.Burst, Sword, 150f, 1, 2000);
        check("a shield is an advantage but no wall", shield.Wins > 0.55f && shield.Wins < 0.75f);
        Console.WriteLine("---- fights in light armour: who wins, how long, blows by both, the part of blows each man stopped");
        foreach (var (name, a, b) in new[] { ("bursts against patient", Way.Burst, Way.Patient), ("bursts against one who only waits", Way.Burst, Way.Waits), ("patient against one who only waits", Way.Patient, Way.Waits), ("bursts against spammer", Way.Burst, Way.Spam), ("patient against spammer", Way.Patient, Way.Spam), ("bursts against bursts", Way.Burst, Way.Burst) })
            foreach (float s in skills) Say(name, a, Sword, s, b, Sword, s);
        foreach (float s in new[] { 100f, 200f }) Say("better swordsman, both bursts", Way.Burst, Sword, s + 100f, Way.Burst, Sword, s);
        foreach (var (name, a, b) in new[] { ("both bursts", Way.Burst, Way.Burst), ("both patient", Way.Patient, Way.Patient), ("patient against a better spammer", Way.Patient, Way.Spam) })
        {
            bool worse = b == Way.Spam;
            Say(name, a, Sword, worse ? 100f : 200f, b, Sword, worse ? 200f : 100f); Say(name, a, Sword, worse ? 80f : 300f, b, Sword, worse ? 300f : 80f);
        }
        Kit[] kits = { Sword, Dagger, Spear, Great, Shielded };
        for (int i = 0; i < kits.Length; i++) for (int j = i + 1; j < kits.Length; j++) Say(kits[i].Name + " against " + kits[j].Name, Way.Burst, kits[i], 150f, Way.Burst, kits[j], 150f);
        foreach (float s in new[] { 150f, 300f }) foreach (int n in new[] { 2, 3 })
        {
            Say("one patient man against " + n + ", all at once", Way.Patient, Sword, s, Way.Burst, Sword, 80f, n);
            Say("... they strike in turns", Way.Patient, Sword, s, Way.Burst, Sword, 80f, n, true);
            Say("... in turns, and he keeps them in a row", Way.Patient, Sword, s, Way.Burst, Sword, 80f, n, true, true);
        }

        // Heavy armour: how long others see a man open after a block that failed, and the hold as a way out.
        Wears = Heavy;
        float tells = Choices.MissedBlockTells; int stops = Choices.StopsToGrab;
        Outcome now = Fights(Way.Burst, Sword, 250f, Way.Burst, Sword, 250f, 1, 600);
        Choices.MissedBlockTells = Choices.MissedBlockOpens;
        Outcome before = Fights(Way.Burst, Sword, 250f, Way.Burst, Sword, 250f, 1, 600);
        Choices.MissedBlockTells = tells;
        check("in heavy armour a fight is shorter when others see him open for longer", now.Middle < before.Middle * 0.95f);
        check("... and skill still counts", Fights(Way.Patient, Sword, 300f, Way.Burst, Sword, 80f, 1, 300).Wins > 0.7f);
        Grapples = true;
        Console.WriteLine("---- tier 5 swords in heavy armour, skill 250: tries to take hold, for each man");
        foreach (bool newer in new[] { false, true })
        {
            NewHold = newer;
            Choices.StopsToGrab = 0;
            Outcome never = Fights(Way.Burst, Sword, 250f, Way.Burst, Sword, 250f, 1, 300);
            Choices.StopsToGrab = stops;
            Outcome often = Fights(Way.Burst, Sword, 250f, Way.Burst, Sword, 250f, 1, 300);
            check((newer ? "newer" : "older") + " hold: with a sword nobody gets to it by himself, and he does once armour stops his blows", never.Tries < 0.2f && often.Tries > 1.5f && often.Held > 0.2f);
            Console.WriteLine($"  {(newer ? "newer" : "older")} hold: every {often.TryEvery:0} s, {often.Held:P0} get hold, {often.Down:P0} bring him down; half the fights over in {often.Middle:0} s, {never.Middle:0} s without");
        }
        Grapples = NewHold = false; Wears = null;
    }
}
