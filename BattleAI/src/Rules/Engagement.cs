using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    /// <summary>What a soldier close to the enemy may do with his feet. The rest, above all attack and guard, stays the game's.</summary>
    public enum Footing
    {
        /// <summary>As the game wants.</summary>
        Free,
        /// <summary>No step nearer to the enemy; sideways and back as the game wants.</summary>
        Stand,
        Back,
        /// <summary>Step in.</summary>
        In,
        /// <summary>Slowly nearer: his blow, with its quick step, should start from here.</summary>
        Creep,
        /// <summary>Sideways round the enemy to his front, no nearer.</summary>
        AroundLeft, AroundRight
    }

    /// <summary>Why, for the log.</summary>
    public enum Cause { NoEnemyNear, OrderToCharge, BlockMovesOn, FriendAhead, EnoughOnHim, SteppingIn, FightingClose, Inside, MakingRoom, TooClose, Waiting, ComingUp, KeepsRing, GivingGround, GettingOut, BackingOff, SetToStrike, CatchingBreath, Bursting, Threatens, NoOpponent, Evades, GoesRound }

    /// <summary>One soldier on foot and what is around him.</summary>
    public struct Surroundings
    {
        public Facing Man;
        public Exposure Him;
        /// <summary>Who the enemy is, any number that stays his, and what the man is to him. Without an opponent the enemy is only the nearest danger.</summary>
        public int Foe;
        public OpponentRole Role;
        /// <summary>Without an opponent, this enemy is the one he was told to keep an eye on: he stays around him, but strikes at nobody.</summary>
        public bool Watches;
        /// <summary>For a helper: the man whose opponent this is stands ready for the next turn. <see cref="Turns.Look"/>.</summary>
        public bool MainReady;
        /// <summary>And how far that man is from him.</summary>
        public float MainGap;
        /// <summary>Someone other than his opponent is striking at him right now, from within reach.</summary>
        public bool SideBlow;
        /// <summary>The enemy is someone to be careful with: on foot, with a melee weapon in hand, not running.</summary>
        public bool HeFights;
        /// <summary>He was hit since the last time, and the share of his full health that cost.</summary>
        public bool Hurt;
        public float Blow;
        /// <summary>He let go of a blow of his own since the last time.</summary>
        public bool Struck;
        /// <summary>He has a place in a formation that isn't charging, and is this far from it.</summary>
        public bool HasPlace;
        public float OffPlaceM;
        /// <summary>The formation stands close: any but loose order.</summary>
        public bool Tight;
        /// <summary>Metres to a friend right between him and the enemy, and right behind him; large = none.</summary>
        public float FriendAheadM, FriendBehindM;
        /// <summary>That friend ahead is moving forward himself.</summary>
        public bool FriendAheadGoes;
        /// <summary>How fast he comes nearer to that friend, and to the enemy, in metres per second.</summary>
        public float ClosesOnFriend, ClosesOnHim;
        /// <summary>Friends who are nearer to this enemy than he is, and near enough to fight him.</summary>
        public int FriendsOnHim;
        /// <summary>Other men who face this enemy, those of them who are going at him, and seconds since one set off: <see cref="Turns.Look"/>.</summary>
        public int Others, OthersGoing;
        /// <summary>One of them is in his burst, or was a moment ago: <see cref="Turns.Look"/>.</summary>
        public bool OtherBursts, HisBreak;
        /// <summary>His last blow was parried (false when nobody tells), and another enemy is near and going for him.</summary>
        public bool Parried, Threatened;
        /// <summary>His last blow missed or was blocked. False when nobody tells.</summary>
        public bool Wasted;
        /// <summary>
        /// Who has the initiative after a well-timed block. Above 0 it is his: for so many seconds this enemy can't strike. Below 0 he lost it, and can't
        /// strike himself for so long. 0 = nobody has it, or nobody tells.
        /// </summary>
        public float Lead;
        public float SinceTurn;
        /// <summary>The enemy's own friends near him.</summary>
        public int HisHelpers;
        /// <summary>Men his side has on the field.</summary>
        public int SideMen;
        /// <summary>-1 to 1, fixed for this man and this enemy (<see cref="Dice.Of"/>).</summary>
        public float Luck;
    }

    /// <summary>
    /// One soldier's care near the enemy, from moment to moment: <see cref="Distance"/> says what he wants, this adds the friends around him,
    /// his place in the formation, and what he has to remember. Asked about four times a second.
    /// </summary>
    public sealed class Engagement
    {
        private float _waited, _in, _back, _out, _shaken, _lost, _calm, _from, _set, _rests = -1, _rested = 99, _step, _calmFor = 99;

        // Blows he still means to strike in this turn, and those he struck.
        private int _left, _done;
        // This turn is the one blow into a guard that another man broke.
        private bool _follows;
        // He had his one blow at a man on the ground who is someone else's.
        private bool _joined;
        // He used the initiative he has now, and this turn is his answer with it.
        private bool _led, _answers;

        // His opponent, whether he has been near him at all, how long he has had none, and the patience he set off with.
        private int _foe;
        private bool _knows, _reaches, _side, _has = true;
        private float _alone, _had, _yields;

        public Cause Why { get; private set; }

        /// <summary>He is going at his enemy, or is at him: he has one of the turns.</summary>
        public bool Going => _in > 0 || Why == Cause.Inside || Why == Cause.Threatens;

        /// <summary>It is his turn to strike: from the moment he sets off to his last blow.</summary>
        public bool Bursting => _in > 0;

        /// <summary>He is getting out or getting his breath back: a helper may take the next turn.</summary>
        public bool Resting => Why == Cause.CatchingBreath || Why == Cause.GettingOut || Why == Cause.BackingOff;

        /// <summary>What he has in mind, for whoever moves his guard.</summary>
        public Guarding Guarding => Rules.Burst.Guards(Why, Bursting, _reaches, _has, _alone, _side);

        /// <summary>The blows of a turn that ended with this thought; -1 = none ended.</summary>
        public int Finished { get; private set; } = -1;

        /// <summary>How fast he goes, whatever he does with his feet.</summary>
        public Pace Pace { get; private set; }

        /// <summary>He was thrown to the ground himself: his turn is over.</summary>
        public void Fell()
        {
            _in = _back = _out = _set = _waited = 0; _left = _done = 0; _follows = false;
            Why = Cause.Waiting;
        }

        public Footing Next(in Surroundings s, float seconds)
        {
            Surroundings now = s;
            _step = s.Man.OwnStep;
            now.Man.HeLies = s.Him.Down;
            if (!s.Him.Down || s.Foe != _foe) _joined = false;
            now.Man.SmallSide = s.SideMen < Tuning.IndividualsBelow;
            // No step into a friend's back.
            if (s.FriendAheadM < s.Man.Gap) now.Man.OwnStep = 0;
            if (now.Man.Timed)
            {
                // Without a shield nobody holds a guard up, so there is none to hammer or to wear down.
                if (!now.Him.Shield) now.Him.GuardHeld = now.Him.GuardWear = now.Him.BlowWear = 0;
                if (!now.Man.Shield) now.Man.GuardWear = 0;
            }
            bool burst = Bursting;
            int before = _done;
            bool other = Meets(now);
            _has = Opposing.Has(s.Role); _side = s.SideBlow;
            // Told whom to watch he isn't left alone: others fight that man, and he would be the third.
            _alone = _has || s.Watches ? 0 : _alone + seconds;
            Footing footing = Decide(now, seconds);
            // Where he will be at his next thought counts; once he may strike, a little more room doesn't take it back.
            float reach = Distance.Reach(now.Man);
            _reaches = s.Man.Gap <= reach + (_reaches && !other ? Tuning.BurstFollowsM : 0) || (s.Man.Gap - Math.Max(0, s.ClosesOnHim) * Tuning.ThinksEvery <= reach && !other);
            Finished = burst && (other || !Bursting) ? other ? before : _done : -1;
            if (Finished > 0 && !other) _rests = 0;
            Pace pace = Paces.Choose(Why, now);
            // He may always hurry at once, but slows down only a moment after the last reason to hurry, or he would change with every step.
            _calmFor = pace == Pace.Run || Why == Cause.BlockMovesOn ? 0 : pace == Pace.AsTheGame ? Tuning.PaceHolds : _calmFor + seconds;
            if (pace != Pace.CombatWalk || _calmFor >= Tuning.PaceHolds) Pace = pace;
            return footing;
        }

        /// <summary>
        /// A burst belongs to one opponent. With another one it is over: a new one needs its own reason, and breath for it. Whoever hadn't
        /// struck yet keeps the patience he had, or a man between two enemies would never strike at all.
        /// </summary>
        /// <returns>True when his opponent is someone else than at his last thought.</returns>
        private bool Meets(in Surroundings s)
        {
            bool has = Opposing.Has(s.Role), other = _knows && (s.Foe != _foe || has != _has);
            _foe = s.Foe; _knows = true;
            if (!other) return false;
            if (Bursting)
            {
                _waited = _done > 0 ? 0 : _had;
                if (_done > 0 && _rests < 0 && 1 - s.Man.Winded < Math.Min(Tuning.RestsUntil, (1 - s.Man.Exhaustion) * Tuning.RestsNearCap)) _rests = 0;
            }
            _in = _out = _set = 0; _left = _done = 0; _follows = false;
            // Being inside this one's weapon, or next in line at that one, says nothing about the new one.
            if (Why != Cause.BackingOff && Why != Cause.CatchingBreath) Why = Cause.Waiting;
            return true;
        }

        private Footing Decide(in Surroundings s, float seconds)
        {
            Facing man = s.Man;
            if (!s.HeFights || man.Gap > Tuning.CareFromM) { _waited = _in = _back = _out = _shaken = 0; _rests = -1; return Say(Cause.NoEnemyNear, Footing.Free); }
            bool reckless = Distance.Reckless(man);
            float own = Scale.OwnJudgement(s.SideMen);
            Feel(s, seconds, reckless);
            // Clearly more of us than of them: two at a time, the others make a ring.
            bool has = Opposing.Has(s.Role), watches = !has && s.Watches;
            bool crowd = !reckless && (watches || s.Others + 1 > Tuning.AtMostGoing * (1 + s.HisHelpers));
            // Runs on whatever holds him up, or a man stuck behind a friend would keep his turn for good.
            bool going = _in > 0;
            _in = Math.Max(0, _in - seconds);
            if (_rests >= 0) _rests += seconds; else _rested += seconds;
            // A line is men beside or behind him. A man alone is none, whatever his formation is called: he may step back.
            bool tight = s.HasPlace && s.Tight && (s.Man.Friends > 0 || s.FriendBehindM < Tuning.LineWithinM);
            // The block comes first: whoever it leaves behind, or calls back, goes where it wants him.
            if (s.HasPlace && s.OffPlaceM > (crowd && s.HisHelpers == 0 ? Tuning.OffPlaceRing : tight ? Tuning.OffPlaceTight : Tuning.OffPlaceLoose)) return Say(Cause.BlockMovesOn, Footing.Free);

            // Nobody to fight: he goes where the game sends him, his guard up, and only makes room for whoever is too near.
            if (!has && !watches && !reckless)
            {
                _in = 0;
                return Say(Cause.NoOpponent, man.Gap < Distance.Outside(man) - Tuning.StandSlackM && GoesBack(s, tight, seconds, Tuning.BackAtMost * own, Tuning.BehindFriendM) ? Footing.Back : Footing.Free);
            }

            // He runs on until his next thought, so what counts is where he will be then.
            // A friend who walks on may be followed closer, but not onto his heels: he can stop at any moment.
            // Keeping off each other is no fear, so a charge doesn't end it.
            bool spaced = !reckless || Choices.SpacingInCharge;
            float ahead = s.FriendAheadM - Math.Max(0, s.ClosesOnFriend) * Tuning.ThinksEvery;
            // Once he stands he wants a little more room before he sets off, or he creeps up step by step.
            float room = (s.FriendAheadGoes ? Tuning.OnHisHeelsM : Tuning.BehindFriendM) + (Why == Cause.FriendAhead ? Tuning.SetsOffM : 0);
            if (crowd && !tight && s.FriendAheadM < Tuning.GivesWayM && s.FriendBehindM >= Tuning.RoomBehindM) return Say(Cause.FriendAhead, Footing.Back);
            if (spaced && ahead < room && crowd) _in = 0;
            if (spaced && ahead < room) return Say(Cause.FriendAhead, Footing.Stand);
            if (spaced && !crowd && s.FriendsOnHim >= Tuning.AtMostOnOne && man.Gap > Distance.Reach(man)) return Say(Cause.EnoughOnHim, Footing.Stand);

            // Ordered to charge, and nothing holds him back: the game's own charge.
            if (reckless) { _waited = _in = _back = _out = _shaken = 0; _rests = -1; return Say(Cause.OrderToCharge, Footing.Free); }

            // A man on the ground can't answer: his opponent goes in at once, tired or shaken, and strikes until he is up again. Not while someone
            // else strikes at him, and never as a third.
            bool finishes = s.Him.Down && has && s.Role != OpponentRole.Helper && !s.SideBlow && s.OthersGoing < Tuning.AtMostGoing && Burst.CanFinish(man) && Distance.InTime(man, s.Him);
            // On his way, and that man will be up before he gets there: he saves his turn.
            if (s.Him.Down && going && _done == 0 && man.Gap > Distance.Reach(man) && !Distance.InTime(man, s.Him)) { going = false; _in = 0; _waited = _had; }
            if (finishes) _shaken = _out = 0;
            float outside = Distance.Outside(man) - Tuning.StandSlackM;
            bool lost = man.Timed && s.Lead < 0;
            if (!(s.Lead > 0)) _led = false;
            if (!going) _answers = false;
            // A heavy blow: out of reach, and no pressing for a while. In a line he only stops pressing.
            if (_shaken > 0)
                return Say(Cause.BackingOff, man.Gap < outside && GoesBack(s, tight, seconds, Tuning.BacksOffWalks * own, Tuning.RoomBehindM) ? Footing.Back : Footing.Stand);

            // He blocked in good time, and that man can't strike now: his own blow at once, whoever's turn it was and tired or not, if he has the breath
            // for one. Once for each time, and never as a third or while someone else strikes at him.
            if (man.Timed && s.Lead > 0 && !_led && has && !s.Him.Down && !s.SideBlow && s.OthersGoing < Tuning.AtMostGoing && 1 - man.Winded >= Tuning.BlowCost - 0.001f && Distance.ComesFirst(man, s.Lead))
            {
                _led = _answers = true; _out = 0;
                if (_rests >= 0) { _rests = -1; _rested = 0; }
                if (!going)
                {
                    _left = s.OthersGoing == 0 && Burst.CanStrike(man) ? Burst.Blows(man, s.Him) : 1; _follows = _left == 1; _done = 0; _had = _waited;
                    _in = SwingTimes.Single(man) + Distance.Needs(man); _from = man.Gap; _waited = _back = _set = 0;
                    return Nears(man, tight, seconds);
                }
            }

            // A blow is coming, and he isn't at the enemy himself: out of its reach, and his patience stays, for the miss may be his chance.
            if (man.Timed && s.Him.Strikes && !(going && (_done > 0 || man.Gap <= Distance.Reach(man))) && !Distance.IsInside(man) && man.Gap < Distance.HisReach(man) + Tuning.StandSlackM && GoesBack(s, tight, seconds, Tuning.BackAtMost * own, Tuning.BehindFriendM))
            {
                if (going) { _in = 0; _waited = _had; }
                return Say(Cause.Evades, Footing.Back);
            }

            if (watches) { _in = 0; return OutOfFront(s, tight) ? Around(s, Rings(s, man, tight, seconds)) : Rings(s, man, tight, seconds); }

            bool aside = OutOfFront(s, tight);
            // On the way in a hit makes him think again. In his burst he goes on, unless it was a heavy one.
            if (s.Hurt && _done == 0) _in = 0;
            // Who lost the initiative can't go on: he guards and gives ground.
            bool over = (going && Burst.Stops(s, _done > 0)) || (lost && (going || _out <= 0));
            // He links as many as his skill allows only while they work: after a miss or a block his turn has two blows and no more.
            if (going && s.Wasted && !Burst.GoesOn(s.Him)) { _left = man.Timed ? Math.Min(_left, Math.Max(0, Tuning.BurstLeast - _done)) : _left - 1; over |= _left <= (s.Struck ? 1 : 0); }
            if (s.Struck && going && !over)
            {
                _done++; _left--; _set = 0;
                // The guard gave way or is about to: one more, but never more than the most.
                if (_left <= 0 && !_follows && (finishes || Burst.CanStrike(man) && (s.Him.OpenSeconds > 0 && _done < SwingTimes.Links(man)) || (Burst.Finishes(s.Him) && _done < Burst.Most(man, s.Him)))) _left = 1;
                if (_left > 0) _in = SwingTimes.Next(man) + (man.Gap > Distance.Reach(man.OwnLength) ? Tuning.StepSeconds : 0);
            }
            else if (going && (s.Struck || (_done == 0 && (s.Parried || s.Wasted)))) _done++; // told of its end before the swing was over
            // His blows are struck, and out again before the answer comes. Only who got inside a longer weapon stays there, unless others wait for their turn.
            if ((over || (s.Struck && !(going && _left > 0))) && (crowd || over || man.OwnLength + Tuning.ShorterByM > man.HisLength))
            {
                _in = _back = 0; _out = Tuning.GetsOutSeconds * own;
                _waited = crowd ? 0 : Tuning.PatienceAfterBlow * (man.Attacker ? Tuning.PatienceAttacker : Tuning.PatienceSeconds);
                Why = Cause.GettingOut;
            }
            if (_out > 0)
            {
                _out -= seconds;
                if (!tight && man.Gap < outside && s.FriendBehindM >= Tuning.RoomBehindM) return Say(Cause.GettingOut, Footing.Back);
                _out = 0;
            }
            if (lost) return Say(Cause.GettingOut, Footing.Stand);
            float opening = Distance.Opening(man, s.Him);
            if (!finishes && !_answers && Rests(man, s.Him, opening))
            {
                _in = 0; _waited += seconds;
                // Out of his own reach too. Only inside a longer weapon he stays: getting out would cost him more.
                bool inside = !crowd && Distance.Choose(man, 0) == Step.StayInside;
                float away = (crowd ? Distance.Ring(man) : Math.Max(Distance.StandsAt(man), Distance.Reach(man.OwnLength))) + Tuning.RestsFartherM;
                return Say(Cause.CatchingBreath, !inside && man.Gap < away - Tuning.StandSlackM && GoesBack(s, tight, seconds, Tuning.RingBackAtMost * own, Tuning.RoomBehindM) ? Footing.Back : Footing.Stand);
            }
            if (going && _in > 0)
            {
                // Friends shoulder to shoulder in front of him: someone who can get through goes instead.
                if (_done == 0 && crowd && man.Gap > Distance.Goal(man) && _in < SwingTimes.First(man) - Tuning.StuckAfter && man.Gap > _from - Tuning.StuckM) { _in = _waited = 0; return Say(Cause.KeepsRing, Footing.Stand); }
                return Nears(man, tight, seconds);
            }
            if (going && _done > 0) _waited = 0;
            if (finishes)
            {
                _left = Burst.Blows(man, s.Him); _done = 0; _follows = false; _had = _waited; _yields = 0;
                _in = SwingTimes.First(man); _from = man.Gap; _waited = _back = _set = 0;
                return Nears(man, tight, seconds);
            }
            // One more man may use it, with one blow each time he falls, beside his opponent or in his place. The others keep watch.
            // Whoever is nearer goes first.
            bool first = s.OthersGoing == 0 && (!s.MainReady || man.Gap < s.MainGap - Tuning.StandSlackM);
            if (s.Him.Down && s.Role == OpponentRole.Helper && !_joined && !s.SideBlow && !s.Threatened && (first || s.OthersGoing == 1) && Burst.CanFinish(man) && man.Gap <= Distance.Reach(man) + Tuning.JoinsFromM && Distance.InTime(man, s.Him))
            {
                _in = SwingTimes.Single(man) + Distance.Needs(man); _from = man.Gap; _left = 1; _done = 0; _follows = _joined = true; _had = _waited; _waited = _back = _set = 0;
                return Nears(man, tight, seconds);
            }
            if (s.Him.Down) return Rings(s, man, tight, seconds);
            // Nobody sets off from beside or behind a man alone.
            if (aside) return Around(s, Rings(s, man, tight, seconds));

            // The breaker's next blow may come too late: whoever waits beside him uses the broken guard, with one blow.
            // With timed blocks any clear opening will do, such as a block that failed.
            bool chance = Why == Cause.Threatens && s.Him.Broken
                || (man.Timed && s.Him.OpenSeconds > 0 && s.OthersGoing < Tuning.AtMostGoing && (Why == Cause.Threatens || ((s.OtherBursts || s.HisBreak) && (Why == Cause.Waiting || Why == Cause.ComingUp))));
            if (chance && Burst.CanStrike(man) && (s.Him.OpenSeconds <= 0 || Distance.Needs(man) <= s.Him.OpenSeconds))
            {
                _in = SwingTimes.Single(man); _from = man.Gap; _left = 1; _done = 0; _follows = true; _had = _waited; _waited = _back = _set = 0;
                return Nears(man, tight, seconds);
            }
            man.Waited = _waited * (1 + Tuning.PatienceVaries * (s.Luck + 1) / 2);
            Step step = Distance.Choose(man, Distance.Believed(opening, man.Skill, s.Luck));
            // The enemy is inside his longer weapon: he makes room. Where he can't, he fights by the same turns as everyone.
            if (step == Step.MakeRoom)
            {
                _waited += seconds;
                if (GoesBack(s, tight, seconds, Tuning.BackAtMost * own, Tuning.BehindFriendM)) return Say(Cause.MakingRoom, Footing.Back);
                step = opening >= Distance.Caution(man) ? Step.CloseIn : Step.Wait;
            }
            // Inside a longer weapon he needs no opening, but his blows come in bursts too.
            bool inTurn = Choices.OneBurstAtATime && (s.OtherBursts || s.HisBreak);
            // The next turn is the main man's, as long as he stands ready. Whoever only waits doesn't keep a helper off for good.
            if (s.Role == OpponentRole.Helper && s.MainReady && step != Step.Wait && _yields < Tuning.HelperWaits) { inTurn = true; _yields += seconds; }
            // Without a turn there is only the ring, whatever he thinks of his chances.
            if (crowd && !(step != Step.Wait && step != Step.MakeRoom && (Why == Cause.Inside || (Why == Cause.Threatens && s.OthersGoing < Tuning.AtMostGoing) || (s.OthersGoing < Tuning.AtMostGoing && s.FriendAheadM > man.Gap && s.SinceTurn >= (opening > 0 ? Tuning.TurnsApartOpen : Tuning.TurnsApart)))))
            {
                return Rings(s, man, tight, seconds);
            }
            switch (step)
            {
                case Step.CloseIn when inTurn:
                    return Threatens(s, man, tight, seconds, own);
                case Step.CloseIn: case Step.StayInside when !inTurn:
                    _left = Burst.Blows(man, s.Him); _done = 0; _follows = false; _had = _waited; _yields = 0;
                    _in = SwingTimes.First(man); _from = man.Gap; _waited = _back = _set = 0;
                    return Nears(man, tight, seconds);
                case Step.StayInside:
                    _waited = 0;
                    return Say(Cause.Inside, tight || man.Gap <= Distance.Goal(man) ? Footing.Free : Footing.In);
                default:
                    float stands = Distance.StandsAt(man);
                    if (man.Gap - Math.Max(0, s.ClosesOnHim) * Tuning.ThinksEvery > stands + Tuning.StandSlackM) { _back = 0; return Say(Cause.ComingUp, !tight && man.Gap < stands + Tuning.SlowsBeforeM ? Footing.Creep : Footing.Free); }
                    // Only waiting in front of the enemy wears patience down.
                    _waited += seconds;
                    return man.Gap < stands - Tuning.StandSlackM && GoesBack(s, tight, seconds, Tuning.BackAtMost * own, Tuning.BehindFriendM) ? Say(Cause.TooClose, Footing.Back) : Say(Cause.Waiting, Footing.Stand);
            }
        }

        /// <summary>
        /// With a quick step he strikes from farther out: there he only creeps on for a moment, so that the blow starts. If the game doesn't
        /// swing from there, he goes on in as he would without the step.
        /// </summary>
        private Footing Nears(in Facing man, bool tight, float seconds)
        {
            // With timed blocks he doesn't walk on into close quarters while he strikes.
            if (man.Gap <= Distance.NearEnough(man)) return Say(_done > 0 ? Cause.Bursting : Cause.FightingClose, man.Timed && !tight ? Footing.Stand : Footing.Free);
            // To a man on the ground he walks all the way.
            if (man.HeLies) return Say(Cause.SteppingIn, tight ? Footing.Free : Footing.In);
            // With the shorter weapon he doesn't linger where only the enemy reaches: with timed blocks he walks on in.
            if (!(man.Timed && man.OwnLength + Tuning.ShorterByM <= man.HisLength) && man.OwnStep > 0 && man.Gap <= Distance.Reach(man) && _set < SwingTimes.Set(man)) { _set += seconds; return Say(Cause.SetToStrike, tight ? Footing.Free : Footing.Creep); }
            return Say(Cause.SteppingIn, tight ? Footing.Free : Footing.In);
        }

        /// <summary>He is one of several on a man without friends, and that man doesn't look his way.</summary>
        private static bool OutOfFront(in Surroundings s, bool tight) => Choices.KeepsInFront && !s.Him.Down && s.Man.Timed && s.Man.SmallSide && !tight && s.Others > 0 && s.HisHelpers == 0 && s.Him.Aside > Tuning.FrontDegrees;

        /// <summary>Round to his front, unless he comes too near or is still far off.</summary>
        private Footing Around(in Surroundings s, Footing otherwise) => otherwise == Footing.Back || Why == Cause.ComingUp ? otherwise : Say(Cause.GoesRound, s.Him.FrontIs >= 0 ? Footing.AroundRight : Footing.AroundLeft);

        /// <summary>Around the enemy, out of his reach, while others are at him.</summary>
        private Footing Rings(in Surroundings s, in Facing man, bool tight, float seconds)
        {
            float ring = Distance.Ring(man);
            if (man.Gap - Math.Max(0, s.ClosesOnHim) * Tuning.ThinksEvery > ring + Tuning.StandSlackM) { _back = 0; return Say(Cause.ComingUp, Footing.Free); }
            // Also while he gives ground, or a man who keeps walking at them would never be attacked.
            _waited += seconds;
            if (man.Gap - Math.Max(0, s.ClosesOnHim) * Tuning.ThinksEvery >= ring - Tuning.StandSlackM) { _back = 0; return Say(Cause.KeepsRing, Footing.Stand); }
            return Say(Cause.GivingGround, GoesBack(s, tight, seconds, Tuning.RingBackAtMost, Tuning.RoomBehindM) ? Footing.Back : Footing.Stand);
        }

        /// <summary>
        /// He is next: just out of the enemy's reach he keeps him looking both ways, and takes over when the other man's burst is over and
        /// the enemy had his moment.
        /// </summary>
        private Footing Threatens(in Surroundings s, in Facing man, bool tight, float seconds, float own)
        {
            // Out of his own reach too, step included: the engine swings as soon as he is in it, and that would be a second burst.
            float stands = Math.Max(Distance.StandsAt(man), Distance.Reach(man.OwnLength) + _step + Tuning.ThreatensFartherM);
            if (man.Gap - Math.Max(0, s.ClosesOnHim) * Tuning.ThinksEvery > stands + Tuning.StandSlackM) return Say(Cause.Threatens, tight ? Footing.Free : man.Gap < stands + Tuning.SlowsBeforeM ? Footing.Creep : Footing.In);
            return Say(Cause.Threatens, man.Gap < stands - Tuning.StandSlackM && GoesBack(s, tight, seconds, Tuning.BackAtMost * own, Tuning.BehindFriendM) ? Footing.Back : Footing.Stand);
        }

        /// <summary>Backwards only with room behind, never out of a tight line, and not for long: the enemy walks forward faster.</summary>
        private bool GoesBack(in Surroundings s, bool tight, float seconds, float most, float room)
        {
            if (tight || s.FriendBehindM < room || _back >= most) return false;
            _back += seconds;
            return true;
        }

        /// <summary>
        /// The one rule for getting his breath back: after every burst, and whenever he has no breath for a safe blow. He keeps off and guards,
        /// and his turn goes to a friend. It ends by itself, so nobody is out of the fight for good.
        /// </summary>
        private bool Rests(in Facing man, in Exposure him, float opening)
        {
            bool can = Burst.CanStrike(man);
            if (_rests < 0)
            {
                if (can || _rested < Tuning.RestsAgain) return false;
                _rests = 0; _back = 0;
                return true;
            }
            float breath = 1 - man.Winded, enough = Math.Min(Tuning.RestsUntil, (1 - man.Exhaustion) * Tuning.RestsNearCap);
            bool ready = can && (_rests >= Tuning.RestsAtMost || (_rests >= Tuning.RestsAtLeast && breath >= enough && !Burst.Gathers(man, him)) || (opening >= Tuning.BreakOpening && _rests >= Tuning.RowEnds));
            if (!ready && _rests < Tuning.RestsGivesUp) return true;
            _rests = -1; _rested = 0;
            return false;
        }

        /// <summary>Adds up the blows he takes. Small ones count together when they follow each other.</summary>
        private void Feel(in Surroundings s, float seconds, bool reckless)
        {
            _shaken = Math.Max(0, _shaken - seconds);
            _calm += seconds;
            if (_calm >= Tuning.HeavyWithin) _lost = 0;
            if (s.Blow <= 0 || s.Man.Fearless) return;
            _lost += s.Blow; _calm = 0;
            if (_lost < Tuning.HeavyBlow) return;
            _shaken = reckless ? 0 : Tuning.BacksOffSeconds;
            _lost = _in = _back = _out = _waited = 0;
        }

        private Footing Say(Cause why, Footing footing) { Why = why; return footing; }
    }

    /// <summary>Changes only the part of a soldier's step that goes toward or away from the enemy. In his own frame: x right, y forward.</summary>
    public static class Steering
    {
        /// <summary>A direction on the ground, seen by a man who looks along (lookX, lookY). Both of length 1.</summary>
        public static void ToOwnFrame(float x, float y, float lookX, float lookY, out float right, out float forward)
        {
            right = x * lookY - y * lookX;
            forward = x * lookX + y * lookY;
        }

        /// <param name="toX">Where the enemy is, in his own frame, of length 1.</param>
        /// <summary>Where a man is, seen by his enemy: degrees from where that one looks, and which way round leads to his front.</summary>
        /// <param name="toX">From the man to the enemy, of length 1, on the ground like the look.</param>
        public static void Aside(float toX, float toY, float lookX, float lookY, out float degrees, out int front)
        {
            degrees = (float)(Math.Acos(Math.Max(-1, Math.Min(1, -(toX * lookX + toY * lookY)))) * 180 / Math.PI);
            front = lookX * toY - lookY * toX >= 0 ? 1 : -1;
        }

        public static void Apply(Footing footing, ref float x, ref float y, float toX, float toY)
        {
            float along = x * toX + y * toY, wanted;
            switch (footing)
            {
                case Footing.Stand: wanted = Math.Min(0, along); break;
                case Footing.Back: wanted = Math.Min(-Tuning.StepBackInput, along); break;
                case Footing.In: wanted = Math.Max(Tuning.StepInInput, along); break;
                case Footing.Creep: wanted = Tuning.CreepInput; break;
                case Footing.AroundLeft: case Footing.AroundRight:
                    wanted = Math.Min(0, along);
                    float side = footing == Footing.AroundRight ? Tuning.CirclesInput : -Tuning.CirclesInput;
                    x = wanted * toX + side * toY; y = wanted * toY - side * toX;
                    return;
                default: return;
            }
            x += (wanted - along) * toX; y += (wanted - along) * toY;
            float length = (float)Math.Sqrt(x * x + y * y);
            if (length > 1) { x /= length; y /= length; }
        }
    }

    /// <summary>Thinking per man is dear, so only so many do it, those nearest the player first.</summary>
    public static class Attention
    {
        /// <param name="near">Men with an enemy near: who, metres to the player, and whether he thinks already.</param>
        public static List<int> Pick(IEnumerable<(int Man, float ToPlayer, bool Already)> near, int most) =>
            // Whoever thinks already keeps a small lead, or two men would take turns and forget everything each time.
            near.OrderBy(n => n.ToPlayer - (n.Already ? Tuning.KeepsAttentionM : 0)).ThenBy(n => n.Man).Take(most).Select(n => n.Man).ToList();
    }
}
