using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

/// <summary>
/// Men on foot on a flat field, two groups, 0.1 s a step. How they walk as the game sends them, strike and get hurt is made up: it shows how
/// they behave around each other, never balance.
/// </summary>
sealed class CrowdSim
{
    public sealed class Man
    {
        public int Row, WornBy = -1;
        public int Id, Side;
        public float X, Y, VX, VY, Length = 1.01f, Skill = 0.4f, Luck, Health = 1, Blow, NextBlow, OpenUntil, LookX, LookY;
        /// <summary>Not a soldier: stands or walks at the nearest enemy, and never dies, so that we see what he has to face.</summary>
        public bool Lone, Struck, WasNear;
        public Man Foe, Judged;
        public OpponentRole Role;
        public bool Watches;
        public Engagement E = new Engagement();
        public Footing Footing;
        public float Haste = 1;
        public int PaceChanges, Rests;
        public float Breath = 1, Cap = 1;
        /// <summary>Only holds his guard up and never strikes; how worn it is, since when it is up, and when it was last hit.</summary>
        public bool Passive, Parried, Wasted;
        public float Wear, GuardUp, WearAt = -9, SpentAt = -9, BrokenAt = -9, RestFrom = -9, LandsAt, LetGoAt = -9, BlockedAt = -9, ShakenUntil = -9, DownUntil = -9, StoppedUntil = -9, StoodAt = -9;
        public Man StoppedBy; public int Chain;
        public bool Down;
    }

    public const float Tick = 0.1f, RunM = 4f;
    public List<Man> Men = new List<Man>();
    /// <summary>Whether men know of each other's turns and of blows. Without it: version 0.1.0.</summary>
    public bool Care = true, Charge, LoneWalks, LoneRuns;
    /// <summary>Whether the engine starts a blow from as far out as the step allows, or only in reach.</summary>
    public bool SwingsEarly = true;
    /// <summary>Whether men tire, roughly by Combat's numbers, and whether they know it.</summary>
    public bool Tires, KnowsBreath = true;
    public float Time, OverTwo, NearSum, Quiet, LongestQuiet, LastStart = -99;
    public int NearMost, Entries, BlowsAtLone, Together, GroundA, GroundB;
    public int SideMen;
    /// <summary>Metres of a quick step with a blow, for everyone; and what became of the blows: from how far they started, and how near a step ended.</summary>
    public float Step;
    /// <summary>Whether blows wear a guard down and can be parried, by Combat's first guesses.</summary>
    public bool Guards;
    /// <summary>What a blow adds to a guard: a sword against a sword, about 0.1 against a shield.</summary>
    public float BlowWear = 0.34f;
    /// <summary>Everyone counts as standing in a close formation, on his place.</summary>
    public bool InLine;
    /// <summary>Whether Combat follows the hints: no blow while he guards first, and only at an opening while he threatens.</summary>
    public bool Heeds;
    /// <summary>What a blow costs; by Combat 0.14.0 half more when it meets nothing, double when it is parried, a fifth back after a hit.</summary>
    public float BlowCost = Tuning.BlowCost;
    /// <summary>Whether Combat tells how many good blows are left.</summary>
    public bool Tells = true;
    public int Empty, Fifths, RestCount;
    public float RestSum;
    /// <summary>Opponents come from pairing, not the nearest enemy.</summary>
    public bool Pairs;
    readonly Pairing _pairing = new Pairing(); Dictionary<int, Paired> _pairs = new Dictionary<int, Paired>();
    public int FreeLooks, HelpLooks, MainLooks, ThirdBlows, Alive;
    /// <summary>Timed blocks and lethal blows, by Combat 0.16.0's figures; every blow takes a moment to land, and whoever is away by then is missed.</summary>
    public bool Timed;
    /// <summary>Neither side is the attacker, whose men wait only half as long.</summary>
    public bool SamePatience;
    /// <summary>For the starting order: who is asked first gets no advantage over many fights.</summary>
    public bool Backwards;
    /// <summary>Health a clean hit takes in light armour: at least, and at most.</summary>
    public float HarmLeast = 0.45f, HarmMost = 1f;
    /// <summary>The share of a hit that the first side's armour lets through, when not 1.</summary>
    public float Armoured = 1;
    /// <summary>Seconds the attacker can't strike after a parry and after a plain block in time, and whether the men know it. Blocks in a row, each answered by a blow that was blocked in turn: the most, and three or more.</summary>
    public float ParryStops = Tuning.ParryLeads, BlockStops = 0.6f;
    static Facing As(Man m) => new Facing { Timed = true, Skill = m.Skill, OwnLength = m.Length, Winded = 1 - m.Breath };
    public bool KnowsLead = true;
    public int ChainMost, Chains;
    void Stops(Man m, Man foe, float seconds)
    {
        foe.Chain = Time - m.StoodAt < 2.5f ? m.Chain + 1 : 1; foe.StoodAt = Time; ChainMost = Math.Max(ChainMost, foe.Chain); if (foe.Chain == 3) Chains++;
        if (seconds > 0) { m.StoppedUntil = Time + seconds; m.StoppedBy = foe; }
    }
    public int TimedBlocks, FailedBlocks, CleanHits, Whiffs, CloseFails, Kills;
    int AttackersOf(Man m) => Men.Count(o => o.Health > 0 && o.Side != m.Side && o.Foe == m && ((o.LandsAt > 0 && Away(o, m) <= Distance.Reach(o.Length) + Tuning.CountsBeyondM) || (o.E.Guarding >= Guarding.Threaten && Away(o, m) <= Tuning.CountsWithinM)));
    static float At(float[] of, float skill) { float at = Math.Max(0, Math.Min(2.999f, skill * 3)); int i = (int)at; return of[i] + (of[i + 1] - of[i]) * (at - i); }

    void LandTimed(Man m, bool reaches)
    {
        Man foe = m.Foe; m.Struck = true;
        if (foe.Health <= 0) return;
        if (!reaches) { Whiffs++; Waste(m, 0.5f); m.OpenUntil = Time + SwingTimes.Recovers(As(m), true); return; }
        // Who is open, or in a blow of his own, has no block.
        if (!foe.Down && foe.OpenUntil <= Time && foe.LandsAt <= 0 && foe.Breath > 0.02f && (!NeedsEyes || foe.LookX * (m.X - foe.X) + foe.LookY * (m.Y - foe.Y) > 0.26f * Away(m, foe)))
        {
            float chance = foe.Breath < 0.1f ? At(Tuning.BlocksSpent, foe.Skill) : m.Length > 1.6f ? At(Tuning.BlocksStab, foe.Skill) : At(AttackersOf(foe) > 1 ? Tuning.BlocksTwo : Tuning.BlocksOne, foe.Skill);
            float close = 1 - 0.65f * Near(Away(m, foe)) * Unhandy(foe);
            Spend(foe, Tuning.BlockCost * (Time - foe.BlockedAt < 1.5f ? 2 : 1)); foe.BlockedAt = Time;
            if (_dice.NextDouble() < chance * close)
            {
                TimedBlocks++; foe.Breath = Math.Min(foe.Cap, foe.Breath + Tuning.BlockCost / 2);
                bool parry = _dice.NextDouble() < 0.1f + 0.25f * foe.Skill; Stops(m, foe, parry ? ParryStops : BlockStops);
                if (parry) { Spend(m, BlowCost); m.Parried = true; m.OpenUntil = Time + Tuning.ParryLeads; ParriedBlows++; } else Waste(m, 0);
                return;
            }
            FailedBlocks++; if (close < 1) CloseFails++; foe.OpenUntil = Time + Tuning.BlockFailedOpen; foe.ShakenUntil = foe.OpenUntil + Tuning.ShakenSeconds;
        }
        if (_dice.NextDouble() > 0.75f + 0.2f * m.Skill) { Whiffs++; Waste(m, 0.5f); m.OpenUntil = Time + SwingTimes.Recovers(As(m), true); return; }
        CleanHits++; foe.LandsAt = 0; if (foe.Down) HitDown++;
        else if (Falls > 0 && _dice.NextDouble() < Falls) { Fallen++; foe.DownUntil = Time + LiesFor; foe.Down = true; foe.E.Fell(); }
        float harm = (HarmLeast + (HarmMost - HarmLeast) * (float)_dice.NextDouble()) * Swift(m) * Swift(m) * Bites(m, Away(m, foe)) * (foe.Side < 0 ? Armoured : 1);
        foe.Health -= harm; foe.Blow += harm; if (foe.Health <= 0) Kills++;
    }
    public int Changes, Followed, Swings, Again, Unguarded;
    public float ManSeconds;
    /// <summary>Combat's block rates by skill 0 to 300: against one enemy, against two, and exhausted.</summary>
    static readonly float[] One = { 0.42f, 0.62f, 0.74f, 0.88f }, Two = { 0.10f, 0.22f, 0.34f, 0.45f }, Spent = { 0.09f, 0.21f, 0.44f, 0.56f };
    float Blocks(Man m)
    {
        float[] of = m.Breath < 0.1f ? Spent : Men.Count(o => o.Health > 0 && o.Side != m.Side && Away(o, m) < 2) > 1 ? Two : One;
        float at = Math.Max(0, Math.Min(2.999f, m.Skill * 3)); int i = (int)at; return of[i] + (of[i + 1] - of[i]) * (at - i);
    }
    public int Turns1, TurnBlows, TurnMost, Broken, ParriedBlows, Breaks;
    float _lastAtLone = -99;
    public float BreathSum;
    public int BreathLooks, Blows, TiredBlows;
    public float FarthestStart, NearestStart = 99, NearestEnd = 99, SpeedSum, StartSum;
    public int Starts;
    public int SpeedLooks;
    readonly Dictionary<Man, Turns> _turns = new Dictionary<Man, Turns>();
    readonly Random _dice;

    public CrowdSim(int seed) { _dice = new Random(seed); }

    public Man Add(int side, float x, float y) { var m = new Man { Id = Men.Count, Side = side, X = x, Y = y, LookY = side > 0 ? 1 : -1, Luck = (float)_dice.NextDouble() * 2 - 1, NextBlow = (float)_dice.NextDouble() }; Men.Add(m); return m; }

    static float Away(Man a, Man b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    public void Run(float seconds, bool untilOver)
    {
        for (int t = 0; Time < seconds; t++, Time += Tick)
        {
            var alive = Men.Where(m => m.Health > 0).ToList();
            if (Timed && (t + (Backwards ? 1 : 0)) % 2 == 1) alive.Reverse();
            if (untilOver && (alive.All(m => m.Side > 0) || alive.All(m => m.Side < 0))) return;
            if (Pairs && t % 3 == 0)
                _pairs = _pairing.Update(alive.Select(m => new PairMan { Id = m.Id, Side = m.Side, X = m.X, Y = m.Y, Decides = !m.Lone, ReachM = Distance.Reach(m.Length) + Adds(m), Fit = m.Health * m.Breath, Fights = m.Lone && m.Foe != null ? m.Foe.Id : -1,
                    AttackedBy = alive.Where(o => o.Side != m.Side && o.Foe == m && Time - o.LetGoAt < 1).OrderBy(o => m.Foe == o).Select(o => o.Id).DefaultIfEmpty(-1).First() }).ToList(), Time).ToDictionary(a => a.Man);
            foreach (Man m in alive)
            {
                Man nearest = alive.Where(o => o.Side != m.Side).OrderBy(o => Away(o, m)).FirstOrDefault();
                m.Role = OpponentRole.Main; m.Watches = false; m.Foe = nearest;
                if (Pairs && !m.Lone && _pairs.TryGetValue(m.Id, out Paired a))
                {
                    Man foe = Men.FirstOrDefault(o => o.Id == a.Opponent && o.Health > 0), eyes = Men.FirstOrDefault(o => o.Id == a.Watches && o.Health > 0);
                    m.Role = foe == null ? OpponentRole.Free : a.Role == PairRole.Helper ? OpponentRole.Helper : OpponentRole.Main; m.Watches = foe == null && eyes != null; m.Foe = foe ?? eyes ?? nearest;
                }
                m.Down = Time < m.DownUntil;
                if (m.Foe == null) continue;
                float gap = Math.Max(0.01f, Away(m, m.Foe)), dx = (m.Foe.X - m.X) / gap, dy = (m.Foe.Y - m.Y) / gap;
                m.LookX = dx; m.LookY = dy;
                if ((t + m.Id) % 3 == 0 && !m.Lone && !m.Down) { Footing was = m.Footing; m.Footing = Care ? Think(m, alive, gap, dx, dy, 0.3f) : Footing.Free; if (m.Footing == Footing.Back && was != Footing.Back) { if (m.Side > 0) GroundA++; else GroundB++; } }
            }
            foreach (Man m in alive) if (m.Foe != null && !m.Down) Move(m, alive);
            foreach (Man m in alive) if (m.Foe != null && !m.Down) Strike(m);
            if (Falls > 0) foreach (Man d in alive) if (d.Down) { int at = alive.Count(o => !o.Down && o.Foe == d && o.Judged == d && o.Side != d.Side && o.E.Bursting); AtDownMost = Math.Max(AtDownMost, at); if (at > 2) OverTwoAtDown += Tick; }
            foreach (Man one in alive) if (alive.Count(m => m.Side == one.Side) == 1) foreach (Man m in alive) if (m.Side != one.Side && !m.E.Going && Away(m, one) < 5)
            {
                float sees = (one.LookX * (m.X - one.X) + one.LookY * (m.Y - one.Y)) / Math.Max(0.01f, Away(m, one));
                if (sees > 0.26f) InFront += Tick; else if (sees > -0.5f) Beside += Tick; else Behind += Tick;
            }
            Man lone = alive.FirstOrDefault(m => m.Lone);
            if (lone == null) continue;
            int near = 0;
            foreach (Man m in alive.Where(m => !m.Lone))
            {
                bool now = Away(m, lone) <= Distance.Reach(m.Length);
                if (now) near++;
                if (now && !m.WasNear) { Entries++; if (Time - LastStart < 0.5f) Together++; LastStart = Time; }
                m.WasNear = now;
            }
            if (near > 2) OverTwo += Tick;
            NearMost = Math.Max(NearMost, near); NearSum += near * Tick;
            Quiet = near > 0 ? 0 : Quiet + Tick; if (Entries > 0) LongestQuiet = Math.Max(LongestQuiet, Quiet);
        }
    }

    /// <summary>Where the step of Combat ends, as a share of the reach; and where blocks fail. To try other figures than Combat's.</summary>
    public float EndsAt = 0.9f, CloseFull = Tuning.CloseFull, CloseFades = Tuning.CloseFades;
    float Ends(float length) => Math.Max(Tuning.NearestM, Distance.Reach(length) * (Timed ? EndsAt : 0.85f));
    /// <summary>A dagger costs less and is quicker than a sword, a spear a little slower.</summary>
    /// <summary>Metres a second he walks on at most during his own blow, as Combat reckons.</summary>
    public float Follows = 1;
    /// <summary>And how fast he gets backwards at most, as Combat reckons.</summary>
    public float Backs = 1;
    /// <summary>He doesn't step out of a blow that is coming.</summary>
    public bool Stays;
    /// <summary>The share of clean hits that throw a man to the ground, for how long, and whether the others know what that means. How many fell, how many blows met them there, the most who were at one, and the seconds with more than two.</summary>
    public float Falls, LiesFor = 3.5f, OverTwoAtDown;
    public bool KnowsDown = true;
    public int Fallen, HitDown, AtDownMost;
    /// <summary>What men make of the end of a failed block: a weaker opening, as good as the rest, or they aren't told, as before Combat 0.16.2.</summary>
    public bool Told = true, TakenAsOpen;
    /// <summary>To see what each is worth: Combat's rules for close quarters, Damage's for the force of a blow in there, and that nobody blocks what he doesn't see.</summary>
    public bool CloseRules = true, BitesLess = true, NeedsEyes = true;
    /// <summary>For the enemies of a man alone who aren't at him: seconds in his front, beside him and behind him.</summary>
    public float InFront, Beside, Behind;
    static float Part(float v) => Math.Max(0, Math.Min(1, v));
    float Near(float gap) => CloseRules ? Part((CloseFades - gap) / (CloseFades - CloseFull)) : 0;
    static bool Stabs(Man m) => m.Length < 0.7f || m.Length > 1.6f;
    static float Unhandy(Man m) => Part((m.Length - 0.5f) / 0.4f);
    static float Long(Man m) => Part((m.Length - 0.9f) / 0.9f);
    float DrawOf(Man m, float gap) => 1 + Near(gap) * (0.6f * (Stabs(m) ? 0.5f : 1) * (0.3f * Unhandy(m) + 0.7f * Long(m)) - 0.45f * Math.Max(Stabs(m) ? 0.5f : 0, 1 - Unhandy(m)) * (1 - Long(m)));
    float Bites(Man m, float gap)
    {
        if (!BitesLess) return 1;
        float room = gap - 0.15f, x = Part(Stabs(m) ? m.Length < 0.6f ? 1 : (room / m.Length - 0.6f) / 0.35f : (room / (0.5f + 0.6f * m.Length) - 0.55f) / 0.55f);
        return 0.05f + 0.95f * x * x * (3 - 2 * x);
    }
    float CostOf(Man m) => !Timed ? BlowCost : m.Length < 0.7f ? 0.13f : m.Length > 1.6f ? 0.22f : BlowCost;
    float Quick(Man m) => !Timed ? 1 : 0.6f + 0.4f * m.Length;
    float Adds(Man m) => m.Lone ? 0 : Distance.StepAdds(m.Length, Step, Ends(m.Length));

    Footing Think(Man m, List<Man> alive, float gap, float dx, float dy, float seconds)
    {
        Man foe = m.Foe;
        var s = new Surroundings { HeFights = true, FriendAheadM = 99, FriendBehindM = 99, Luck = m.Luck, Hurt = m.Blow > 0, Blow = m.Blow, Struck = m.Struck, SideMen = SideMen, Foe = foe.Id, Role = m.Role, Watches = m.Watches };
        if (gap < 5) { if (m.Role == OpponentRole.Free) FreeLooks++; else if (m.Role == OpponentRole.Helper) HelpLooks++; else MainLooks++; }
        if (m.Judged != null && m.Judged != foe && _turns.TryGetValue(m.Judged, out Turns old)) { old.Leave(m.Id, Time); Changes++; }
        m.Judged = foe;
        s.SideBlow = alive.Any(o => o.Side != m.Side && o != foe && o.Foe == m && Away(o, m) <= Distance.Reach(o.Length) + 0.1f && o.E.Guarding == Guarding.Attack && o.NextBlow - Time < 0.4f && o.OpenUntil <= Time);
        s.Man = new Facing { Gap = gap, OwnLength = m.Length, HisLength = foe.Length, Skill = m.Skill, HisSkill = foe.Skill, Fitness = m.Health, Attacker = m.Side > 0 && !SamePatience, Charging = Charge, OwnStep = Adds(m), HisStep = Adds(foe) };
        if (KnowsBreath) { s.Man.Winded = 1 - m.Breath; s.Man.Exhaustion = 1 - m.Cap; s.Him.Winded = 1 - foe.Breath; }
        s.HasPlace = s.Tight = InLine;
        s.Parried = m.Parried; m.Parried = false; s.Wasted = m.Wasted; m.Wasted = false;
        s.Him.GuardHeld = foe.Passive ? Time - foe.GuardUp : 0;
        if (Guards) { s.Him.GuardWear = foe.Wear; s.Man.GuardWear = m.Wear; s.Him.BlowWear = BlowWear; s.Him.Broken = Time - foe.BrokenAt < Tuning.BrokenFor; if (Tires && Tells) s.Man.GoodBlows = Burst.Safe(m.Breath, CostOf(m), CostOf(m) / 2); }
        if (Timed)
        {
            Steering.Aside(dx, dy, foe.LookX, foe.LookY, out s.Him.Aside, out s.Him.FrontIs);
            s.Man.Timed = true; s.Him.GuardWear = s.Man.GuardWear = s.Him.BlowWear = 0; s.Him.Broken = false;
            s.Him.Strikes = !Stays && foe.LandsAt > 0 && foe.Foe == m && gap <= Distance.Reach(foe.Length) + Tuning.CountsBeyondM;
            s.SideBlow = alive.Any(o => o.Side != m.Side && o != foe && o.Foe == m && o.LandsAt > 0 && Away(o, m) <= Distance.Reach(o.Length) + Tuning.CountsBeyondM);
        }
        if (Timed && KnowsLead) s.Lead = m.StoppedUntil > Time ? Time - m.StoppedUntil : foe.StoppedBy == m && foe.StoppedUntil > Time ? foe.StoppedUntil - Time : 0;
        s.Threatened = alive.Any(o => o.Side != m.Side && o != foe && o.Foe == m && Away(o, m) < 2.5f);
        s.ClosesOnHim = (m.VX - foe.VX) * dx + (m.VY - foe.VY) * dy;
        foreach (Man o in alive)
        {
            if (o == m || o == foe) continue;
            float away = Away(o, m), fromHim = Away(o, foe);
            if (o.Side != m.Side) { if (fromHim < 2.5f) s.HisHelpers++; if (away < 2.5f) s.Man.OtherFoes++; continue; }
            float ahead = (o.X - m.X) * dx + (o.Y - m.Y) * dy, aside = MathF.Sqrt(Math.Max(0, away * away - ahead * ahead));
            if (aside < 0.4f && ahead > 0 && ahead < gap) { if (ahead < s.FriendAheadM) { s.FriendAheadM = ahead; float goes = o.VX * dx + o.VY * dy; s.ClosesOnFriend = m.VX * dx + m.VY * dy - goes; s.FriendAheadGoes = goes > 1; } }
            else if (aside < 0.4f && ahead < 0) s.FriendBehindM = Math.Min(s.FriendBehindM, -ahead);
            else if (away < 2) s.Man.Friends++;
            if (fromHim < 2.5f && fromHim < gap && (!Pairs || (o.Foe == foe && Opposing.Has(o.Role)))) s.FriendsOnHim++;
        }
        s.Him.OpenSeconds = Math.Max(0, foe.OpenUntil - Time);
        float shaken = Timed && Told ? Math.Max(0, foe.ShakenUntil - Math.Max(Time, foe.OpenUntil)) : 0;
        if (TakenAsOpen && shaken > 0) s.Him.OpenSeconds = foe.ShakenUntil - Time; else s.Him.ShakenSeconds = shaken;
        s.Him.Down = foe.Down && KnowsDown;
        s.Him.TurnedAway = foe.LookX * dx + foe.LookY * dy > 0.2f;
        s.Him.Busy = !foe.Lone && foe.Foe != m && s.FriendsOnHim > 0;
        if (!_turns.TryGetValue(foe, out Turns turns)) _turns[foe] = turns = new Turns();
        turns.Look(m.Id, Time, ref s);
        Pace was = m.E.Pace; bool rested = m.E.Why == Cause.CatchingBreath;
        Footing f = m.E.Next(s, seconds);
        if (!rested && m.E.Why == Cause.CatchingBreath) m.Rests++;
        if (was != m.E.Pace) m.PaceChanges++;
        if (m.RestFrom >= 0 && m.E.Why != Cause.CatchingBreath && m.E.Why != Cause.GettingOut) { RestSum += Time - m.RestFrom; RestCount++; m.RestFrom = -9; }
        if (m.E.Finished > 0) m.RestFrom = Time;
        if (m.E.Finished > 0) { Turns1++; TurnBlows += m.E.Finished; TurnMost = Math.Max(TurnMost, m.E.Finished); }
        if (Opposing.Has(m.Role)) turns.Tell(m.Id, Time, m.E.Going, m.E.Bursting, m.Role == OpponentRole.Main && !m.E.Resting, gap);
        m.Blow = 0; m.Struck = false;
        return f;
    }

    void Move(Man m, List<Man> alive)
    {
        float gap = Away(m, m.Foe), dx = m.LookX, dy = m.LookY, x = 0, y = 0;
        // As the game sends him: at the enemy until his weapon reaches well.
        if (!m.Lone || LoneWalks) y = gap > Distance.Reach(m.Length) * 0.8f ? 1 : 0;
        Man before = alive.Where(o => o != m && o.Side == m.Side).FirstOrDefault(o => { float a = (o.X - m.X) * dx + (o.Y - m.Y) * dy; return a > 0 && a < 1 && Away(o, m) < 1; });
        if (before != null && y > 0) x = m.Id % 2 == 0 ? 0.7f : -0.7f;
        m.Haste = Paces.Toward(m.Haste, m.Lone ? LoneRuns ? Pace.Run : Pace.CombatWalk : Care ? m.E.Pace : Pace.AsTheGame, Tick);
        Steering.Apply(m.Footing, ref x, ref y, 0, 1);
        Paces.Limit(m.Haste, ref x, ref y);
        if (y < -0.6f) y = -0.6f; // nobody walks backwards as fast as forwards
        float speed = RunM * Tick; if (Timed && m.LandsAt > 0) { float all = MathF.Sqrt(x * x + y * y); if (all * RunM > Follows) speed *= Follows / (all * RunM); }
        if (Timed && y < 0 && -y * speed > Backs * Tick) y = -Backs * Tick / speed;
        float vx = (dx * y + dy * x) * speed, vy = (dy * y - dx * x) * speed;
        // Bodies slide past each other, as far as there is room.
        bool Free(float ax, float ay) => alive.All(o => { if (o == m) return true; float nx = m.X + ax - o.X, ny = m.Y + ay - o.Y, d = MathF.Sqrt(nx * nx + ny * ny); return d >= (o.Side == m.Side ? 0.5f : 1.1f) || d >= Away(o, m); });
        if (!Free(vx, vy))
        {
            float side = m.Id % 2 == 0 ? 0.7f : -0.7f, ax = vx, ay = vy; vx = vy = 0;
            foreach (float turn in new[] { side, -side, 2 * side, -2 * side })
            {
                float c = MathF.Cos(turn), n = MathF.Sin(turn), bx = (ax * c - ay * n) * 0.6f, by = (ax * n + ay * c) * 0.6f;
                if (Free(bx, by)) { vx = bx; vy = by; break; }
            }
        }
        if (!m.Lone && gap < 5) { ManSeconds += Tick; SpeedSum += MathF.Sqrt(vx * vx + vy * vy) / Tick; SpeedLooks++; }
        if (Time - m.WearAt > 3.5f) m.Wear = Math.Max(0, m.Wear - 0.4f * Tick);
        if (Tires) { m.Breath = Math.Min(m.Cap, m.Breath + (Guards ? Time - m.SpentAt > 1.8f ? 0.173f * Math.Min(1.4f, 0.8f + 0.2f * (Time - m.SpentAt - 1.8f)) : 0 : MathF.Sqrt(vx * vx + vy * vy) / Tick > 2.6f ? 0.045f : 0.09f) * Tick); if (!m.Lone) { BreathSum += m.Breath; BreathLooks++; } }
        m.X += vx; m.Y += vy; m.VX = vx / Tick; m.VY = vy / Tick;
    }

    /// <summary>Stamina for the battle only goes when breath runs out.</summary>
    void Spend(Man m, float cost) { if (cost <= 0) return; m.Breath -= cost; if (m.Breath <= 0) { m.Cap = Math.Max(0.4f, m.Cap + m.Breath); m.Breath = 0; if (!m.Lone) Empty++; } }
    void Waste(Man m, float extra) { m.Wasted = true; if (Tires && Guards) Spend(m, CostOf(m) * extra); }

    void Strike(Man m)
    {
        float gap = Away(m, m.Foe);
        // The step only goes with a blow while he moves towards the enemy.
        float reach = Distance.Reach(m.Length), far = reach + (m.VX * m.LookX + m.VY * m.LookY > 0.1f ? Adds(m) : 0);
        if (m.Passive) return;
        // A blow with a step lands later, on whoever is still there.
        if (m.LandsAt > 0) { if (Time < m.LandsAt) return; m.LandsAt = 0; if (Timed) { LandTimed(m, gap <= (m.Foe.Down ? Distance.OnGround(m.Length) + Tuning.StandSlackM : reach) + 0.1f); return; } if (gap <= reach + 0.1f) Land(m); else { Waste(m, 0.5f); m.Struck = true; m.OpenUntil = Time + 0.8f - 0.6f * m.Skill; } return; }
        if (Heeds && !m.Lone && (m.E.Guarding == Guarding.DefendFirst || (m.E.Guarding == Guarding.Threaten && m.Foe.OpenUntil - Time < 0.25f))) return;
        if (Time < m.StoppedUntil) return;
        if (Time < m.NextBlow || Time < m.OpenUntil || gap > (SwingsEarly ? far : reach)) return;
        if (far > reach)
        {
            // Combat's part: the step goes with the blow, as far as it needs, and not into a friend.
            float step = Math.Max(0, Math.Min(Step, gap - Ends(m.Length))), nx = m.X + m.LookX * step, ny = m.Y + m.LookY * step;
            if (Men.Any(o => o != m && o != m.Foe && o.Health > 0 && MathF.Sqrt((o.X - nx) * (o.X - nx) + (o.Y - ny) * (o.Y - ny)) < 0.5f)) { if (gap > reach) return; step = 0; }
            FarthestStart = Math.Max(FarthestStart, gap); NearestStart = Math.Min(NearestStart, gap); NearestEnd = Math.Min(NearestEnd, gap - step); StartSum += gap; Starts++;
            m.X += m.LookX * step; m.Y += m.LookY * step;
        }
        // Skill: how often he strikes and hits, and how long he is open after a miss. Nobody parries while he is open.
        float last = m.LetGoAt; if (!m.Lone) { Swings++; if (Time - last <= 2) Again++; } m.LetGoAt = Time;
        m.NextBlow = Time + (1.8f - m.Skill) * Quick(m);
        // The engine draws for 0.4 s, and a blow arrives 0.38 s after he lets go (Combat, from the duels).
        float at = Away(m, m.Foe), lands = Timed ? SwingTimes.Lands(As(m)) + SwingTimes.Draws(As(m)) * (Math.Max(1, DrawOf(m, at)) - 1) : 0;
        // And the engine takes its time before the next one, the less the better he is: so a blow of skill 120 came every 1.4 s before 0.16.5, as in the duels.
        if (Timed) m.NextBlow = Time + lands + SwingTimes.Recovers(As(m)) * (1 + Near(at) * 0.6f * Long(m)) + 0.9f - 0.6f * m.Skill;
        float tired = Math.Max(0, (0.35f - m.Breath) / 0.35f);
        if (Tires) { Blows++; if (tired > 0) TiredBlows++; m.SpentAt = Time; m.Row = Time - last <= Tuning.RowEnds ? m.Row + 1 : 1; int links = Timed ? SwingTimes.Links(As(m)) : 4; if (m.Row > links && !m.Lone) Fifths++; int haste = Math.Max(0, Math.Min(4, m.Row - links)); Spend(m, (Guards ? CostOf(m) * (1 + 0.2f * haste) : 0.18f) + (far > reach && gap > reach ? 0.05f : 0)); m.NextBlow += 0.4f * tired; if (Timed) m.NextBlow += SwingTimes.Draws(As(m)) * 0.15f * haste; else if (Guards) m.NextBlow += (1.8f - m.Skill) * (1 / Swift(m) - 1 + 0.15f * haste); }
        if (far > reach && gap > reach) { m.NextBlow += Tuning.StepSeconds; m.LandsAt = Time + Tuning.StepSeconds + lands; return; }
        if (Timed) { m.LandsAt = Time + lands; return; }
        Land(m);
    }

    /// <summary>Speed of his blows by his breath.</summary>
    static float Swift(Man m) => 0.75f + 0.25f * m.Breath;

    void Land(Man m)
    {
        m.Struck = true;
        float tired = Math.Max(0, (0.35f - m.Breath) / 0.35f);
        if (m.Foe.Health <= 0) return;
        if (m.Foe.Lone) { if (Time - _lastAtLone > 1.9f) Breaks++; _lastAtLone = Time; }
        bool open = m.Foe.OpenUntil > Time;
        if (open && Time - m.Foe.BrokenAt < 0.8f) Followed++;
        if (Guards && !open)
        {
            if (!m.Foe.Passive && _dice.NextDouble() < 0.05f + 0.3f * m.Foe.Skill) { if (Tires) Spend(m, BlowCost); m.Foe.Wear *= 0.25f; m.Parried = true; m.OpenUntil = Time + 0.7f; ParriedBlows++; if (m.Foe.Lone) BlowsAtLone++; return; }
            if (m.Foe.Passive || _dice.NextDouble() < Blocks(m.Foe))
            {
                Waste(m, 0);
                m.Foe.Wear += BlowWear * (m.Foe.WornBy >= 0 && m.Foe.WornBy != m.Id && m.Foe.Wear > 0 ? 0.35f : 1); m.Foe.WornBy = m.Id; m.Foe.WearAt = Time;
                if (m.Foe.Wear >= 1) { Broken++; m.Foe.Wear = 0; m.Foe.WornBy = -1; m.Foe.BrokenAt = Time; m.Foe.OpenUntil = Time + 0.8f; m.Foe.GuardUp = Time + 0.8f; }
                if (m.Foe.Lone) BlowsAtLone++;
                return;
            }
        }
        if (m.Foe.Lone) Unguarded++;
        bool hits = _dice.NextDouble() < (m.Foe.OpenUntil > Time ? 0.8f : 0.3f + 0.4f * (m.Skill - m.Foe.Skill)) * (1 - 0.3f * tired);
        if (!hits) { Waste(m, 0.5f); m.OpenUntil = Time + 0.8f - 0.6f * m.Skill; }
        if (m.Foe.Lone) BlowsAtLone++;
        if (!hits) return;
        if (Tires && Guards) m.Breath = Math.Min(m.Cap, m.Breath + 0.2f * BlowCost);
        if (m.Foe.Lone) return;
        float harm = Tires && Guards ? 0.3f * Swift(m) * Swift(m) : 0.3f;
        m.Foe.Health -= harm; m.Foe.Blow += harm;
    }
}
