// The hold as a contest: directions, control, tiers, blows, wrenching weapons away, the mount. And whole holds between soldiers.
using System;
using OverhaulCombat;

static class ContestTests
{
    static readonly Weapon Dagger = new Weapon(0.62f, 0.54f, 0.21f), Sword = new Weapon(1.50f, 1.01f, 0.38f), Mace = new Weapon(1.8f, 0.8f, 0.6f), Spear = new Weapon(1.90f, 1.79f, 0.27f, twoHanded: true);

    static Wrestler Man(in Weapon weapon, float skill = 150f, float mass = 80f, bool stabs = true) => new Wrestler(mass, 100f, skill, weapon, stabs);

    sealed class Hold
    {
        public readonly Breath A = new Breath(true), B = new Breath(true);
        public readonly Contest Rules;
        public ContestInput Seizer = new ContestInput { Escape = Dial.None, Track = Dial.None, Roll = 0.99f }, Held = new ContestInput { Escape = Dial.None, Track = Dial.None, Roll = 0.99f };
        public float Now;
        public int SeizerBlows, HeldBlows;
        public CloseBlow Last;
        public ContestOutput Out;
        public Hold(in Wrestler a, HeldWeapon wa, in Wrestler b, HeldWeapon wb) => Rules = new Contest(a, wa, A, b, wb, B, 0f);
        public Hold() : this(Man(Sword), HeldWeapon.Blade, Man(Sword), HeldWeapon.Blade) { }

        /// <summary>Goes on for so long, or until something is true.</summary>
        public Hold Go(float seconds, Func<Hold, bool> until = null, bool follows = false)
        {
            for (float end = Now + seconds; Now < end && Rules.Phase != ContestPhase.Over;)
            {
                Now += 0.02f;
                if (follows) Seizer.Track = Rules.ToFollow(true) is int to && Dial.Has(to) ? to : 0;
                Out = Rules.Step(Seizer, Held, Now);
                if (Out.SeizerLands != CloseBlow.None) { SeizerBlows++; Last = Out.SeizerLands; }
                if (Out.HeldLands != CloseBlow.None) HeldBlows++;
                Seizer.Takedown = Seizer.Disarm = Seizer.LetGo = Held.Takedown = Held.Disarm = Held.LetGo = false;
                if (until != null && until(this)) break;
            }
            return this;
        }
        public Hold Lead(Tier tier) { Held.Escape = 2; return Go(10f, h => h.Rules.TierOf(true) >= tier, follows: true); }
    }

    public static void Run(Action<string, bool> check)
    {
        // ---- Directions ----
        check("eight directions, clockwise from ahead", Dial.Of(0, 1, 0.3f) == 0 && Dial.Of(1, 1, 0.3f) == 1 && Dial.Of(1, 0, 0.3f) == 2 && Dial.Of(0, -1, 0.3f) == 4 && Dial.Of(-1, 0, 0.3f) == 6 && Dial.Of(-1, 1, 0.3f) == 7);
        check("too little is none, and so is nonsense", Dial.Of(0.1f, 0.1f, 0.3f) == Dial.None && Dial.Of(0, 0, 0) == Dial.None && Dial.Of(float.NaN, 1f, 0.3f) == Dial.None);
        check("he goes to his right: for the man across from him that is left, and back is away from both", Dial.Across(2) == 6 && Dial.Across(4) == 0 && Dial.Across(Dial.None) == Dial.None && Dial.Apart(7, 1) == 2);

        var mouse = new MouseDial();
        bool still = mouse.Direction == Dial.None; mouse.Move(5, 5); still &= mouse.Direction == Dial.None;
        mouse.Move(5000, 0); bool right = mouse.Direction == 2; mouse.Move(-1.5f * Tuning.TrackReach, 0);
        check("the mouse is a stick: it stays at its edge, and comes back from there at once", still && right && mouse.Direction == 6);
        mouse.Move(float.NaN, 1); mouse.Move(0.5f * Tuning.TrackReach, Tuning.TrackReach);
        check("... up is away from him, and nonsense changes nothing", mouse.Direction == 0);
        check("the meter shows the first tier in the middle and the second at its end", Contest.OnMeter(0) == 0 && Math.Abs(Contest.OnMeter(Tuning.TierOne) - 0.5f) < 0.001f && Math.Abs(Contest.OnMeter(-Tuning.TierTwo) + 1f) < 0.001f && Contest.OnMeter(1f) == 1f);

        // ---- Control ----
        var even = new Hold().Go(3f);
        check("nobody does anything: it slips back to even, and costs nothing", even.Rules.Control == 0f && even.A.Left == 100f);
        var follows = new Hold(); follows.Held.Escape = 2; follows.Go(1f, null, true);
        check("following his direction gains control", Math.Abs(follows.Rules.Control - Tuning.ContestStart - Tuning.ControlGain * Contest.Handy(Man(Sword))) < 0.02f);
        var beside = new Hold(); beside.Held.Escape = 2; beside.Seizer.Track = 7; beside.Go(1f);
        var wrong = new Hold(); wrong.Held.Escape = 2; wrong.Seizer.Track = 2; wrong.Go(1f);
        check("a step beside gains less, the wrong way nothing", beside.Rules.Control > Tuning.ContestStart && beside.Rules.Control < follows.Rules.Control && wrong.Rules.Control < Tuning.ContestStart);
        var both = new Hold(); both.Seizer.Escape = 0; both.Seizer.Track = 6; both.Held.Escape = 2; both.Held.Track = Dial.Across(0); both.Go(2f);
        check("both do both at once: equal men who follow equally well stay even", Math.Abs(both.Rules.Control - Tuning.ContestStart) < 0.01f);
        var strong = new Hold(Man(Sword, mass: 110), HeldWeapon.Blade, Man(Sword, mass: 75), HeldWeapon.Blade); strong.Held.Escape = 2; strong.Go(1f, null, true);
        check("a stronger man gains it faster", strong.Rules.Control > follows.Rules.Control + 0.05f);
        check("a long weapon is in his way, a dagger and an empty hand aren't", Contest.Handy(Man(Dagger)) > 0.99f && Contest.Handy(Man(default)) == 1f && Contest.Handy(Man(Sword)) > Contest.Handy(Man(Spear)) && Contest.Handy(Man(Spear)) > 0.7f);
        check("... within limits", Contest.Gain(1000, 1) == Tuning.ControlGain * Tuning.ControlForceMost && Contest.Gain(1, 1000) == Tuning.ControlGain * Tuning.ControlForceLeast && Contest.Gain(1, 0) > 0);
        var tired = new Hold(); tired.B.Spend(100, 0); tired.Held.Escape = 2; tired.Go(1f, null, true);
        check("a man without breath is held more easily", tired.Rules.Control > follows.Rules.Control);
        var flips = new Hold(); int changes = 0, was = Dial.None;
        for (int i = 0; i < 100; i++) { flips.Held.Escape = i % 2 == 0 ? 2 : 6; flips.Go(0.02f); if (flips.Rules.EscapeOf(false) != was) { changes++; was = flips.Rules.EscapeOf(false); } }
        check("jumping between two keys turns him only so often: " + changes, changes <= 2f / Tuning.EscapeHolds + 1 && changes > 1);

        // ---- Tier I ----
        var early = new Hold(); early.Seizer.Strike = true; early.Held.Strike = true; early.Go(0.5f);
        check("in the opening contest nobody strikes", early.SeizerBlows + early.HeldBlows == 0 && early.Rules.BlowOf(true) == CloseBlow.None);
        var one = new Hold().Lead(Tier.One); float then = one.Now;
        check($"tier I soon, against a man who always pulls the same way, by perfect following: {then:0.0} s", then > 0.3f && then < 2f && one.Rules.TierOf(false) == Tier.None);
        one.Seizer.Strike = one.Seizer.Stab = true; float breath = one.A.Left, control = one.Rules.Control; one.Seizer.Track = Dial.None; one.Go(2f, h => h.SeizerBlows == 1);
        check("the leader strikes, with one hand, and pays for it in breath and control", one.SeizerBlows == 1 && one.Last == CloseBlow.Stab && one.A.Left < breath && one.Rules.Control < control);
        check("bare hands, blunt, blade: a punch, a blow to the head, a stab or a cut", Contest.Kind(HeldWeapon.Fist, true, true) == CloseBlow.Punch && Contest.Kind(HeldWeapon.Blunt, true, true) == CloseBlow.HeadStrike
            && Contest.Kind(HeldWeapon.Blade, true, true) == CloseBlow.Stab && Contest.Kind(HeldWeapon.Blade, true, false) == CloseBlow.Slash && Contest.Kind(HeldWeapon.Blade, false, true) == CloseBlow.Slash);
        var turns = new Hold().Lead(Tier.One); turns.Seizer.Track = Dial.None; turns.Seizer.Escape = 0; turns.Held.Escape = Dial.None; turns.Held.Track = 4; turns.Go(6f, h => h.Rules.TierOf(false) == Tier.One);
        check("the other can take the upper hand from him", turns.Rules.TierOf(false) == Tier.One && turns.Rules.TierOf(true) == Tier.None && turns.Rules.ControlOf(false) > 0);
        var tight = new Hold().Lead(Tier.One); tight.Held.LetGo = true; tight.Go(0.1f);
        bool stays = tight.Rules.Phase == ContestPhase.Standing; tight.Seizer.LetGo = true; tight.Go(0.1f);
        check("whoever is held tight can't just let go, the leader can", stays && tight.Rules.End == ContestEnd.LetGo && tight.Out.Seizer == After.Free && tight.Out.Held == After.Free);

        // ---- Weapons ----
        float Chance(in Weapon w) => new Hold(Man(Sword), HeldWeapon.Blade, Man(w), HeldWeapon.Blade).Rules.DisarmChance(true);
        check($"longer weapons go more easily, a dagger never: {Chance(Dagger):0.00}, {Chance(Sword):0.00}, {Chance(new Weapon(1.6f, 1.5f, 0.4f)):0.00}", Chance(Dagger) == 0f && Chance(Sword) > 0f && Chance(new Weapon(1.6f, 1.5f, 0.4f)) > Chance(Sword));
        var wrench = new Hold(Man(Dagger), HeldWeapon.Blade, Man(Spear), HeldWeapon.Blade).Lead(Tier.One); wrench.Seizer.Disarm = true; wrench.Seizer.Roll = 0f; wrench.Go(0.02f);
        bool gone = wrench.Out.HeldDisarmed; wrench.Seizer.Disarm = true; wrench.Go(2f);
        check("the leader wrenches it away, once, and then he has only his fists", gone && wrench.Rules.DisarmChance(true) == 0f);
        var fails = new Hold(Man(Dagger), HeldWeapon.Blade, Man(Spear), HeldWeapon.Blade).Lead(Tier.One); control = fails.Rules.Control; fails.Seizer.Disarm = true; fails.Seizer.Roll = 1f; fails.Go(0.02f);
        check("a try that fails costs control", !fails.Out.HeldDisarmed && fails.Rules.Control < control - 0.03f);
        var hopes = new Hold(Man(Dagger), HeldWeapon.Blade, Man(Spear), HeldWeapon.Blade); hopes.Seizer.Disarm = true; hopes.Seizer.Roll = 0f; hopes.Go(0.02f);
        check("without the upper hand nobody does", !hopes.Out.HeldDisarmed);

        // ---- Tier II ----
        var low = new Hold().Lead(Tier.One); low.Seizer.Takedown = true; low.Go(0.1f);
        check("a takedown needs the second tier", low.Rules.Phase == ContestPhase.Standing);
        var down = new Hold().Lead(Tier.Two); down.Seizer.Takedown = true; down.Go(0.02f);
        bool falls = down.Out.Falls && down.Rules.Phase == ContestPhase.Falling; down.Seizer.LetGo = true; down.Go(2f, h => h.Out.Mounts);
        check("then he brings him down and sits on him; nothing stops it halfway", falls && down.Rules.Phase == ContestPhase.Mounted && down.Rules.Mounts(true));
        down.Held.Strike = down.Held.LetGo = true; down.Seizer.Strike = down.Seizer.Stab = true; float sat = down.Now; down.Go(30f);
        check($"he strikes until his breath is gone: {down.SeizerBlows} blows in {down.Now - sat:0.0} s, and the other none", down.Rules.End == ContestEnd.OutOfBreath && down.SeizerBlows >= 4 && down.HeldBlows == 0 && down.A.Left == 0f);
        check("afterwards he is free, and the other gets up from the ground", down.Out.Seizer == After.Free && down.Out.Held == After.KnockDown);
        var ends = new Hold().Lead(Tier.Two); ends.Seizer.Takedown = true; ends.Go(1.2f); ends.Seizer.LetGo = true; ends.Go(0.1f);
        check("or he gets off by himself", ends.Rules.End == ContestEnd.LetGo && ends.Out.Held == After.KnockDown);
        var lazy = new Hold().Lead(Tier.Two); lazy.Seizer.Takedown = true; lazy.Go(60f);
        check($"nobody sits there forever: {lazy.Now:0} s", lazy.Rules.End == ContestEnd.OutOfBreath && lazy.Now < 45f);

        // ---- It always ends ----
        var idle = new Hold().Go(60f);
        check("a hold in which nothing happens ends by itself", idle.Rules.End == ContestEnd.TimeUp && idle.Now < Tuning.ContestMost + 0.1f);
        foreach (Tier at in new[] { Tier.None, Tier.One, Tier.Two })
        {
            bool all = true;
            foreach (bool seizer in new[] { true, false })
                foreach (bool dies in new[] { true, false })
                {
                    var hit = at == Tier.None ? new Hold() : new Hold().Lead(at);
                    if (at == Tier.Two) { hit.Seizer.Takedown = true; hit.Go(1.2f); }
                    if (seizer) { hit.Seizer.Struck = !dies; hit.Seizer.Gone = dies; } else { hit.Held.Struck = !dies; hit.Held.Gone = dies; }
                    hit.Go(0.02f);
                    all &= hit.Rules.Phase == ContestPhase.Over && hit.Out.End == (dies ? ContestEnd.Gone : ContestEnd.Struck) && hit.Rules.TrackOf(true) == Dial.None && float.IsNaN(hit.Rules.LandsAt(true));
                }
            check("a third man's hit or a death ends it at once, at tier " + at, all);
        }
        var broken = new Hold().Go(0.1f);
        check("the game side can end it, and it stays over", broken.Rules.Break(ContestEnd.NoRoom).End == ContestEnd.NoRoom && broken.Rules.Step(broken.Seizer, broken.Held, 9f).End == ContestEnd.NoRoom);

        // ---- Whole holds between soldiers ----
        check("a skilled soldier follows sooner and errs less, a tired one later", SoldierContest.Reaction(300, 0) < SoldierContest.Reaction(0, 0) && SoldierContest.Reaction(100, 1) > SoldierContest.Reaction(100, 0) && SoldierContest.Wrong(300) < SoldierContest.Wrong(0) && SoldierContest.Wrong(300) > 0);
        Console.WriteLine("INFO holds between soldiers, 1000 each: the seizer mounts | the held man mounts | nobody | length | blows by each | weapons lost");
        var fair = Fights("equal swords, skill 100", Man(Sword, 100), Man(Sword, 100), HeldWeapon.Blade, HeldWeapon.Blade);
        var good = Fights("skill 250 seizes 50", Man(Sword, 250), Man(Sword, 50), HeldWeapon.Blade, HeldWeapon.Blade);
        var held = Fights("skill 50 seizes 250", Man(Sword, 50), Man(Sword, 250), HeldWeapon.Blade, HeldWeapon.Blade);
        var big = Fights("110 kg seizes 75 kg", Man(Sword, 100, 110), Man(Sword, 100, 75), HeldWeapon.Blade, HeldWeapon.Blade);
        var knife = Fights("dagger seizes a spear", Man(Dagger, 100), Man(Spear, 100), HeldWeapon.Blade, HeldWeapon.Blade);
        Fights("mace seizes a sword", Man(Mace, 100, stabs: false), Man(Sword, 100), HeldWeapon.Blunt, HeldWeapon.Blade);
        check("between equals either can win", fair.Seizer > 0.15f && fair.Held > 0.15f && fair.Seizer < 0.75f);
        check("skill wins, whoever took hold", good.Seizer > good.Held + 0.3f && held.Held > held.Seizer + 0.2f);
        check("so does strength", big.Seizer > fair.Seizer + 0.05f);
        var pike = Fights("spear seizes a dagger", Man(Spear, 100), Man(Dagger, 100), HeldWeapon.Blade, HeldWeapon.Blade);
        check("a spear is often lost to a man with a dagger", knife.Lost > 0.3f);
        check("at equal skill the dagger clearly beats the spear, whoever took hold", knife.Seizer > 1.5f * knife.Held && pike.Held > 1.5f * pike.Seizer);
        check("no hold goes on for long", fair.Length < 25f && good.Length < 25f && fair.Longest < 45f);
    }

    struct Result { public float Seizer, Held, Length, Longest, Lost; }

    static Result Fights(string what, Wrestler a, Wrestler b, HeldWeapon wa, HeldWeapon wb)
    {
        var random = new Random(7);
        float R() => (float)random.NextDouble();
        var r = new Result();
        int own = 0, his = 0;
        const int Times = 1000;
        for (int i = 0; i < Times; i++)
        {
            var hold = new Hold(a, wa, b, wb);
            SoldierContest one = new SoldierContest(), other = new SoldierContest();
            bool mounted = false;
            while (hold.Rules.Phase != ContestPhase.Over && hold.Now < 100f)
            {
                hold.Seizer = one.Decide(hold.Rules, true, a.Skill, hold.A.Left / 100f, hold.A.Tired, false, hold.Rules.ToFollow(true), hold.Now, R);
                hold.Held = other.Decide(hold.Rules, false, b.Skill, hold.B.Left / 100f, hold.B.Tired, false, hold.Rules.ToFollow(false), hold.Now, R);
                hold.Go(0.02f);
                if (hold.Out.SeizerDisarmed || hold.Out.HeldDisarmed) r.Lost += 1f / Times;
                if (hold.Out.Mounts) { mounted = true; if (hold.Rules.Mounts(true)) r.Seizer += 1f / Times; else r.Held += 1f / Times; }
            }
            own += hold.SeizerBlows; his += hold.HeldBlows;
            r.Length += hold.Now / Times;
            r.Longest = Math.Max(r.Longest, hold.Now);
        }
        Console.WriteLine($"INFO {what,-24} {r.Seizer,4:P0} | {r.Held,4:P0} | {1 - r.Seizer - r.Held,4:P0} | {r.Length:0.0} s, {r.Longest:0} at most | {(float)own / Times:0.0} and {(float)his / Times:0.0} | {r.Lost:0.00}");
        return r;
    }
}
