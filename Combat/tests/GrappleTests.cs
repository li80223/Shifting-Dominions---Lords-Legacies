// Grappling: who can be seized, slipping out, the struggle, throws, blows in a hold, other men, and what soldiers do.
using System;
using System.Linq;
using OverhaulCombat;

static class GrappleTests
{
    const float Dt = 1f / 60f;
    static readonly Weapon Dagger = new Weapon(0.62f, 0.54f, 0.21f), Sword = new Weapon(1.50f, 1.01f, 0.38f),
        GreatAxe = new Weapon(1.50f, 1.14f, 0.75f, twoHanded: true), Spear = new Weapon(1.90f, 1.79f, 0.27f, twoHanded: true);

    static Wrestler Man(Weapon weapon, float skill = 150, float athletics = 100, float mass = 95, float vigor = -1, float fitness = 1, bool stab = true) =>
        new Wrestler(mass, athletics, skill, weapon, stab, fitness, vigor);

    static Breath With(float share)
    {
        var b = new Breath();
        b.Spend((1 - share) * Tuning.BreathFull, 0f);
        return b;
    }

    sealed class Fight
    {
        public readonly Breath A, B;
        public readonly Grapple Grapple;
        public float Now, Moved, Gap = 1f, Facing = 1f;
        public int ALanded, BLanded, AParried, BParried;
        public bool ADisarmed, NoRoom;
        public GrappleOutput Last;

        public Fight(Wrestler a, Wrestler b, float aBreath = 1, float bBreath = 1)
        {
            A = With(aBreath); B = With(bBreath);
            Grapple = new Grapple(a, A, b, B, 0f);
        }

        /// <summary>Until it is over or the time is up. Inputs may depend on the time.</summary>
        public Fight Run(float until, Func<float, GrappleInput> a = null, Func<float, GrappleInput> b = null)
        {
            while (Now < until && Grapple.Phase != GrapplePhase.Over)
            {
                Now += Dt;
                Last = Grapple.Step(a?.Invoke(Now) ?? default, b?.Invoke(Now) ?? default, Gap, Facing, NoRoom, Now, Dt);
                Moved += Last.Along;
                if (Last.SeizerBlow == BlowResult.Lands) ALanded++; else if (Last.SeizerBlow == BlowResult.Parried) AParried++;
                if (Last.HeldBlow == BlowResult.Lands) BLanded++; else if (Last.HeldBlow == BlowResult.Parried) BParried++;
                ADisarmed |= Last.SeizerDisarmed;
            }
            return this;
        }

        /// <summary>Past the moment in which he can slip out.</summary>
        public Fight Hold() { while (Grapple.Phase != GrapplePhase.Hold && Grapple.Phase != GrapplePhase.Over) Run(Now + Dt); return this; }
    }

    static Func<float, GrappleInput> Does(HoldAct act, float roll = 0.99f) => _ => new GrappleInput { Act = act, Roll = roll };

    public static void Run(Action<string, bool> check)
    {
        Console.WriteLine();
        Console.WriteLine("Grappling");
        void Near(string what, float actual, float expected, float by = 0.0051f) => check($"{what}: {actual:0.000}, meant {expected:0.00}", Math.Abs(actual - expected) <= by);
        void End(string what, Fight f, GrappleEnd end, After seizer, After held) =>
            check($"{what}: {f.Grapple.End}, {f.Last.Seizer}, {f.Last.Held}", f.Grapple.End == end && f.Last.Seizer == seizer && f.Last.Held == held);

        // ---- Reaching ----
        var free = new GrabChance { Gap = 1f, Facing = 1f, HandsFit = true, OnFoot = true, SinceLast = 99f };
        GrabChance But(Func<GrabChance, GrabChance> f) => f(free);
        check("an enemy in front can be seized", Wrestling.CanReach(free) == NoGrab.None);
        check("not from too far", Wrestling.CanReach(But(c => { c.Gap = 1.6f; return c; })) == NoGrab.TooFar);
        check("not beside him", Wrestling.CanReach(But(c => { c.Facing = 0.7f; return c; })) == NoGrab.NotInFront);
        check("not on horseback", Wrestling.CanReach(But(c => { c.OnFoot = false; return c; })) == NoGrab.NotOnFoot);
        check("not with a bow", Wrestling.CanReach(But(c => { c.HandsFit = false; return c; })) == NoGrab.WrongWeapon);
        check("not during a swing", Wrestling.CanReach(But(c => { c.Busy = true; return c; })) == NoGrab.Busy);
        check("also when exhausted", Wrestling.CanReach(But(c => { c.Winded = true; return c; })) == NoGrab.None);
        check("one man holds one man", Wrestling.CanReach(But(c => { c.Taken = true; return c; })) == NoGrab.Taken);
        check("not again at once", Wrestling.CanReach(But(c => { c.SinceLast = 1f; return c; })) == NoGrab.TooSoon);

        var plain = Man(Sword);
        var missed = new Fight(plain, plain) { Gap = 1.9f }.Run(1f);
        End("he stepped back in time", missed, GrappleEnd.Missed, After.Open, After.Free);
        check("... and it cost breath", Math.Abs(missed.A.Left - 90f) < 0.01f);
        // Walking sideways at 3 m/s from 1 m away, against standing still.
        float side = 3f * Tuning.GrabTime;
        End("a walk to the side makes it miss", new Fight(plain, plain) { Gap = (float)Math.Sqrt(1 + side * side), Facing = 1f / (float)Math.Sqrt(1 + side * side) }.Run(1f), GrappleEnd.Missed, After.Open, After.Free);
        End("a blow during the reach ends it", new Fight(plain, plain).Run(1f, t => new GrappleInput { Struck = t > 0.1f }), GrappleEnd.Struck, After.Free, After.Free);

        // ---- From how far, and whom ----
        Near("the player can start from two metres and a bit", Grabs.From(true), 2.2f);
        Near("a soldier only from where his hands reach", Grabs.From(Choices.SoldiersLunge), 1.5f);
        check("bodies that touch, 1.11 m apart, are well within reach", Tuning.GrabReach > Tuning.BodiesEnemy + 0.3f);
        Near("the lunge brings him to 1.2 m from the longest distance", 2.2f - Grabs.Lunge(2.2f, true), 1.2f);
        check("nobody lunges into a man he touches", Grabs.Lunge(1.11f, true) == 0f);
        check("a longer way gives more warning", Grabs.Seconds(1f) > Grabs.Seconds(0f) && Grabs.Seconds(0f) == Tuning.GrabTime);
        check("it is shorter than a dodge", Choices.GrabLunge < 1.6f);
        var lunging = new Grapple(plain, With(1), plain, With(1), 0f, 1f);
        Near("the hands close later after a lunge", lunging.Closes, 0.45f);
        float left = 0f; { var own = With(1); new Grapple(plain, own, plain, With(1), 0f, 1f); left = own.Left; }
        Near("a lunge costs breath, whatever comes of it", left, 90f);
        // The rules decide a miss from where he is when the hands close: a step back of 0.8 m after a full lunge.
        check("stepping back helps against a lunge", !Wrestling.InReach(1.2f + 1.8f * Grabs.Seconds(1f), 1f));
        Choices.GrabLunge = 0f;
        check("without lunges it is the hands alone", Grabs.From(true) == Tuning.GrabReach && Grabs.Lunge(1.5f, true) == 0f);
        Choices.GrabLunge = 1f;

        GrabTarget T(int agent, float gap, float facing = 1f) => new GrabTarget { Agent = agent, Gap = gap, Facing = facing };
        int Picks(int locked, params GrabTarget[] men) { int at = Grabs.Pick(men, locked, true); return at < 0 ? -1 : men[at].Agent; }
        check("the locked man comes first, also when another is nearer", Picks(2, T(1, 1.2f), T(2, 2f)) == 2 && Picks(2, T(2, 2f), T(1, 1.2f)) == 2);
        check("when he can't be reached, whoever can", Picks(2, T(1, 1.2f), T(2, 3f)) == 1 && Picks(2, T(2, 3f), T(1, 1.2f)) == 1);
        check("nobody locked: the nearest in front", Picks(-1, T(1, 2f), T(2, 1.2f, 0.1f), T(3, 1.6f)) == 3);
        check("nobody in reach: the answer is about the locked man", Picks(2, T(1, 2.5f), T(2, 3f), T(3, 2.4f)) == 2);
        check("... or about the nearest", Picks(-1, T(1, 2.5f), T(2, 3f), T(3, 2.4f)) == 3);
        check("nobody at all", Picks(5) == -1);
        check("too far, beside him and nobody are three answers", Grabs.Reach(2.6f, 1f, true) == NoGrab.TooFar && Grabs.Reach(1.2f, 0.5f, true) == NoGrab.NotInFront
            && Grabs.Say(NoGrab.TooFar, "X", 2.6f, true) == "X is " + (0.4f).ToString("0.0") + " m too far away to grab" && Grabs.Say(NoGrab.NotInFront, "X", 1f, true) != Grabs.Say(NoGrab.NobodyThere, null, 0f, true));
        var said = new System.Collections.Generic.HashSet<string>();
        foreach (NoGrab no in Enum.GetValues(typeof(NoGrab))) said.Add(Grabs.Say(no, "X", 3f, true));
        check("every reason has its own words", said.Count == Enum.GetValues(typeof(NoGrab)).Length);

        // ---- Being carried ----
        check("a lunge goes its whole way, and is quick at first", Step.Travel(0.25f, 0.25f, 1f) == 1f && Step.Travel(0.125f, 0.25f, 1f) > 0.6f && Step.Travel(9f, 0.25f, 1f) == 1f && Step.Travel(0f, 0.25f, 1f) == 0f);
        check("it stops before it runs into somebody, but can leave him", Step.Bumps(1.2f, 1.05f, 1.11f) && !Step.Bumps(1.05f, 1.1f, 1.11f) && !Step.Bumps(2f, 1.5f, 1.11f));

        // ---- The step with a blow ----
        float Goes(float gap, float weapon = 0.9f, float tired = 0f, float facing = 1f, bool comes = true) => StepIn.Length(gap, weapon, tired, facing, comes);
        Near("a sword's step ends at 1.44 m", StepIn.EndsAt(0.9f), 1.44f);
        Near("... from 2.2 m it is as long as needed", Goes(2.2f), 0.76f);
        Near("... from 2.5 m a whole metre, and he is in reach", Goes(2.5f), 1f);
        check("... from 2.7 m it wouldn't reach, so he stays", Goes(2.7f) == 0f);
        check("nobody steps who reaches already", Goes(1.4f) == 0f && Goes(1.2f) == 0f);
        check("nobody steps who stands, goes away or looks elsewhere", Goes(2.2f, comes: false) == 0f && Goes(2.2f, facing: 0.5f) == 0f);
        check("a dagger ends where bodies touch, not inside", StepIn.EndsAt(0.3f) == Tuning.StepInLeast && StepIn.EndsAt(0.3f) > Tuning.BodiesEnemy);
        check("with every weapon but the shortest it ends outside close quarters, and at least 0.15 m inside its reach", Enumerable.Range(8, 20).All(i => CloseQuarters.Near(StepIn.EndsAt(i * 0.1f)) == 0f || i < 9) && Enumerable.Range(9, 20).All(i => StepIn.Reach(i * 0.1f) - StepIn.EndsAt(i * 0.1f) >= 0.15f));
        check("a spear stays further away", StepIn.EndsAt(2f) > 2.2f && Goes(3.1f, 2f) > 0.6f);
        check("an exhausted man's step is shorter", Goes(2.4f, tired: 1f) < 0.75f && StepIn.Most(1f) > 0.5f);
        bool stops = true;
        for (float weapon = 0.2f; weapon < 3f; weapon += 0.1f) for (float gap = 1f; gap < 5f; gap += 0.05f) { float went = Goes(gap, weapon); stops &= went >= 0f && went <= 1f && (went == 0f || gap - went >= StepIn.EndsAt(weapon) - 0.001f && gap - went <= StepIn.Reach(weapon) + 0.001f); }
        check("whatever the weapon and distance: never too close, never short of him", stops);
        Near("the step is over before the blow goes, with a moment to stand", StepIn.Takes, Tuning.StepInTime + Tuning.StepInSettles);
        check("... decided as late as a long wind-up allows, and at once in a short one", !StepIn.Decides(1f, 0.6f) && StepIn.Decides(1f, 0.71f) && StepIn.Decides(0.15f, 0f));
        check("a miss is explained: too far, past him, too early, or the engine", StepIn.WhyNothing(2f, 0.9f, 1f, false).Contains("reach") && StepIn.WhyNothing(1.4f, 0.9f, 0.3f, false).Contains("past")
            && StepIn.WhyNothing(1.4f, 0.9f, 1f, true).Contains("let go") && StepIn.WhyNothing(1.4f, 0.9f, 1f, false).Contains("NO CONTACT"));
        var came = new StepCount();
        came.Add(true, false); came.Add(false, true); came.Add(false, true);
        check("blows with and without a step are counted apart", came.ToString() == "with a step 0 touched somebody and 1 nothing; without one 2 and 0" && came.Any);
        came.Clear();
        check("... and forgotten after the battle", !came.Any);
        {
            // The player lets go after 0.1 s, his weapon needs 0.2 s, and the step holds the blow until 0.5 s.
            float Went(bool stab, float holdsUntil, float button = 0.1f)
            {
                var controls = new Controls();
                var swing = Swing.None;
                for (int i = 0; i < 200; i++)
                {
                    float t = i * 0.01f;
                    ControlOutput o = controls.Step(new ControlInput { Now = t, Locked = true, Commit = true, WindUp = 0.2f, WindUpStab = 0.2f, CanStab = true, StabPressed = stab && i == 0,
                        Wanted = !stab && t < button ? Attack.Left : Attack.None, Swing = swing, StepHolds = swing == Swing.Ready && t < holdsUntil });
                    if (o.Attack != Attack.None) { if (swing == Swing.Ready && !stab && o.LettingGo != t >= button) return -1f; swing = Swing.Ready; }
                    else if (swing == Swing.Ready) return t;
                }
                return -1f;
            }
            check("without a step a swing goes after its wind-up", Math.Abs(Went(false, 0f) - 0.21f) < 0.03f);
            check("with one it stays drawn until the step is over", Math.Abs(Went(false, 0.5f) - 0.5f) < 0.02f);
            check("a stab too, and it doesn't run out meanwhile", Math.Abs(Went(true, 0.8f) - 0.8f) < 0.02f);
            check("a swing held drawn long also steps first", Math.Abs(Went(false, 1.3f, 1f) - 1.3f) < 0.02f);
        }
        Choices.StepIn = 0f; check("it can be switched off", Goes(2.2f) == 0f); Choices.StepIn = 1f;
        var c2 = new Commitment(); c2.See(Swing.Release, 0f); c2.Recovery = 0.2f; c2.Stretched = 0.2f;
        Near("a miss after a step takes longer to recover from", c2.RecoversIn(false), 0.2f * Tuning.RecoverMiss + 0.2f);
        Near("... a hit doesn't", c2.RecoversIn(true), 0.2f);

        // ---- Soldiers' sprint ----
        var run = new SprintRun { Until = float.NegativeInfinity, NotBefore = float.NegativeInfinity };
        check("a sprint runs out unless it is asked for again", run.Ask(1f, 0f) && run.Goes(0.9f) && !run.Goes(1.1f) && run.Ask(1f, 0.8f) && run.Goes(1.7f));
        check("nobody can ask for a whole battle", run.Ask(500f, 2f) && !run.Goes(2.1f + Tuning.SprintAskMost));
        run.Hit(3f);
        check("a hit ends it, and he can't start again at once", !run.Goes(3f) && !run.Ask(1f, 3.5f) && run.Ask(1f, 3.1f + Tuning.SprintAfterHit));

        // ---- The guarded pace ----
        Near("guarded: ahead", GuardedPace.Share(0, 1), 0.60f); Near("... sideways", GuardedPace.Share(-1, 0), 0.50f); Near("... back", GuardedPace.Share(0, -1), 0.45f);
        check("... slantwise in between", GuardedPace.Share(1, 1) > 0.50f && GuardedPace.Share(1, 1) < 0.60f && GuardedPace.Share(1, -1) < 0.50f && GuardedPace.Share(1, -1) > 0.45f);
        check("... standing still is no reason to stop him", GuardedPace.Share(0, 0) == 0.60f);
        check("it begins within 5 m and ends a little further out", GuardedPace.Near(4.9f, false) && !GuardedPace.Near(5.2f, false) && GuardedPace.Near(5.2f, true) && !GuardedPace.Near(5.6f, true));

        float Back(float speed) { var b = new Breath(true); b.Spend(50f, 0f); b.Rest(0f, 0f, 100f, GuardedPace.Recovers(speed)); b.Read(4f, out float now, out _, out _); return now - 50f; }
        check("breath comes back at a combat walk, and half as fast while running", Math.Abs(Back(1.5f) - 2f * Back(4f)) < 0.01f && Back(4f) > 5f);

        // ---- Slipping out ----
        Func<float, GrappleInput> At(float when, bool busy = false) => t => new GrappleInput { Counter = t >= when && t < when + Dt, Busy = busy };
        End("he slips out in time", new Fight(plain, plain).Run(1f, null, At(0.45f)), GrappleEnd.Countered, After.Stagger, After.Free);
        End("a press just before the hands close counts", new Fight(plain, plain).Run(1f, null, At(0.23f)), GrappleEnd.Countered, After.Stagger, After.Free);
        check("a press too early doesn't", new Fight(plain, plain).Run(1f, null, At(0.05f)).Grapple.Phase == GrapplePhase.Hold);
        check("tapping the key doesn't", new Fight(plain, plain).Run(1f, null, t => new GrappleInput { Counter = (int)(t * 60) % 6 == 0 }).Grapple.Phase == GrapplePhase.Hold);
        check("nor when he is in the middle of an attack", new Fight(plain, plain).Run(1f, null, At(0.45f, true)).Grapple.Phase == GrapplePhase.Hold);
        check("too late for a beginner", new Fight(plain, Man(Sword, 0)).Run(1f, null, At(0.62f)).Grapple.Phase == GrapplePhase.Hold);
        End("... but not for a master", new Fight(plain, Man(Sword, 300)).Run(1f, null, At(0.62f)), GrappleEnd.Countered, After.Stagger, After.Free);

        // ---- Throws: the table in DESIGN.md section 14 ----
        float Chance(float mine, float his, float a = 100, float b = 100, float massA = 95, float massB = 95, float vigor = -1) =>
            Wrestling.ThrowChance(Man(Sword, 150, a, massA, vigor), mine, Man(Sword, 150, b, massB), his);
        Near("throw, both fresh", Chance(1, 1), 0.29f);
        Near("throw, he has half his breath", Chance(1, 0.5f), 0.59f);
        Near("throw, he is out of breath", Chance(1, 0), 0.90f);
        Near("throw, both have half", Chance(0.5f, 0.5f), 0.34f);
        Near("throw, athletics 250 against 50", Chance(1, 1, 250, 50), 0.64f);
        Near("throw, athletics 50 against 250", Chance(1, 1, 50, 250), 0.10f);
        Near("throw, 50 against 250 out of breath", Chance(1, 0, 50, 250), 0.75f);
        Near("throw, a hero with Vigor 10", Chance(1, 1, vigor: 10), 0.40f);
        Near("throw, 80 kg against 110 kg", Chance(1, 1, massA: 80, massB: 110), 0.10f);

        var thrown = new Fight(plain, plain).Hold();
        End("a throw that works", thrown.Run(9f, Does(HoldAct.Throw, 0.2f)), GrappleEnd.Thrown, After.Free, After.KnockDown);
        check("... costs 20 breath", Math.Abs(thrown.A.Left - 80f) < 0.01f);
        End("a throw that fails", new Fight(plain, plain).Hold().Run(9f, Does(HoldAct.Throw, 0.5f)), GrappleEnd.ThrowFailed, After.Open, After.Free);
        End("the held man can throw too", new Fight(plain, plain).Hold().Run(9f, null, Does(HoldAct.Throw, 0.2f)), GrappleEnd.Thrown, After.KnockDown, After.Free);
        End("his last breath still carries a throw", new Fight(plain, plain, 0.15f).Hold().Run(9f, Does(HoldAct.Throw, 0.05f)), GrappleEnd.Thrown, After.Free, After.KnockDown);

        // ---- The struggle ----
        var push = new Fight(plain, plain).Hold();
        float from = push.Now;
        End("kept up, a push gets rid of him", push.Run(9f, Does(HoldAct.Push)), GrappleEnd.PushedOff, After.Free, After.Stagger);
        Near("... in seconds", push.Now - from, 0.8f, 0.04f);
        check("... and he gave ground", push.Moved > 0.7f && push.Moved < 0.9f);
        End("the held man breaks free the same way", new Fight(plain, plain).Hold().Run(9f, null, Does(HoldAct.Push)), GrappleEnd.PushedOff, After.Stagger, After.Free);
        var even = new Fight(plain, plain).Hold().Run(2.5f, Does(HoldAct.Push), Does(HoldAct.Push));
        check("two equal men push without result", even.Grapple.Phase == GrapplePhase.Hold && Math.Abs(even.Moved) < 0.05f);
        End("the stronger man wins a pushing match", new Fight(Man(Sword, 150, 250), Man(Sword, 150, 50)).Hold().Run(9f, Does(HoldAct.Push), Does(HoldAct.Push)), GrappleEnd.PushedOff, After.Free, After.Stagger);
        check("pulling drags him along", new Fight(plain, plain).Hold().Run(2f, Does(HoldAct.Pull)).Moved < -0.8f);
        End("it ends by itself", new Fight(plain, plain).Run(9f), GrappleEnd.TimeUp, After.Stagger, After.Stagger);
        End("running out of breath doesn't end it", new Fight(plain, plain, 0.1f).Hold().Run(9f, Does(HoldAct.Pull)), GrappleEnd.TimeUp, After.Stagger, After.Stagger);
        check("an exhausted man still pulls, but less", Math.Abs(new Fight(plain, plain, 0).Hold().Run(2f, Does(HoldAct.Pull)).Moved) is float weak && weak > 0.3f && weak < Math.Abs(new Fight(plain, plain).Hold().Run(2f, Does(HoldAct.Pull)).Moved) * 0.8f);
        End("an exhausted man's grip is weaker: the other one pushes him off", new Fight(plain, plain, 0).Hold().Run(9f, Does(HoldAct.Push), Does(HoldAct.Push)), GrappleEnd.PushedOff, After.Stagger, After.Free);
        check("his blows are slower", new Fight(Man(Dagger), plain, 0).Hold().Run(3f, Does(HoldAct.Blow)).ALanded < new Fight(Man(Dagger), plain).Hold().Run(3f, Does(HoldAct.Blow)).ALanded);
        Choices.HoldEndsWhenEmpty = true;
        End("the older rule: it ends when he runs out of breath", new Fight(plain, plain, 0.1f).Hold().Run(9f, Does(HoldAct.Pull)), GrappleEnd.OutOfBreath, After.Stagger, After.Stagger);
        check("... a man who was winded before can be held", new Fight(plain, plain, 1, 0).Hold().Run(2f).Grapple.Phase == GrapplePhase.Hold);
        check("... and can't seize anyone", Wrestling.CanReach(But(c => { c.Winded = true; return c; })) == NoGrab.Winded);
        Choices.HoldEndsWhenEmpty = false;
        End("letting go", new Fight(plain, plain).Hold().Run(9f, Does(HoldAct.LetGo)), GrappleEnd.LetGo, After.Free, After.Free);
        check("the held man can't just let go", new Fight(plain, plain).Hold().Run(2f, null, Does(HoldAct.LetGo)).Grapple.Phase == GrapplePhase.Hold);
        var apart = new Fight(plain, plain).Hold(); apart.Gap = 2f;
        End("pulled apart", apart.Run(9f), GrappleEnd.PulledApart, After.Stagger, After.Stagger);
        End("a wall in the way", new Fight(plain, plain) { NoRoom = true }.Run(9f), GrappleEnd.NoRoom, After.Stagger, After.Stagger);

        // ---- Blows ----
        Near("a dagger stabs every", HoldBlow.Of(Man(Dagger)).Again, 0.35f);
        check("longer weapons are slower in a hold", HoldBlow.Of(Man(Sword)).Again > 0.35f && HoldBlow.Of(Man(Spear)).Again > HoldBlow.Of(Man(Sword)).Again);
        foreach (var (name, w, stab) in new[] { ("dagger", Dagger, true), ("sword", Sword, true), ("great axe", GreatAxe, false), ("spear", Spear, true) })
        {
            var blow = HoldBlow.Of(Man(w, stab: stab));
            Console.WriteLine($"  {name,-10} every {blow.Again:0.00} s, {blow.Breath:0.0} breath, disarmed {Wrestling.DisarmChance(Man(w), 1, plain, 1):0%}");
        }
        var stabs = new Fight(Man(Dagger), plain).Hold().Run(9f, Does(HoldAct.Blow));
        check($"a dagger lands many stabs in one hold ({stabs.ALanded})", stabs.ALanded >= 10 && stabs.ALanded <= 12);

        Func<float, GrappleInput> Parries(Fight f, float before, float roll = 0.99f)
        {
            float done = float.NaN;
            return t =>
            {
                float lands = f.Grapple.LandsAt(true);
                bool now = !float.IsNaN(lands) && lands != done && t >= lands - before;
                if (now) done = lands;
                return new GrappleInput { Parry = now };
            };
        }
        var parried = new Fight(Man(Dagger), plain).Hold();
        End("two parries in a row break the hold", parried.Run(9f, Does(HoldAct.Blow), Parries(parried, 0.05f)), GrappleEnd.BlowsParried, After.Stagger, After.Free);
        check("... and no stab landed", parried.ALanded == 0 && parried.AParried == 2 && !parried.ADisarmed);
        var early = new Fight(Man(Dagger), Man(Sword, 0)).Hold();
        check("too early a click parries nothing", early.Run(2f, Does(HoldAct.Blow), Parries(early, 0.15f)).AParried == 0);
        check("nor does clicking all the time", new Fight(Man(Dagger), plain).Hold().Run(3f, Does(HoldAct.Blow), _ => new GrappleInput { Parry = true }).AParried == 0);

        // ---- Losing the weapon (how is UNDECIDED) ----
        float Loses(Weapon w) => Wrestling.DisarmChance(Man(w), 1, plain, 1);
        check("a dagger is never wrenched away", Loses(Dagger) == 0);
        check("a longer weapon goes more easily", Loses(new Weapon(1.5f, 1.4f, 0.4f)) > Loses(Sword) && Loses(Sword) > 0);
        check("two hands keep it better", Loses(new Weapon(1.5f, 1.4f, 0.4f, twoHanded: true)) < Loses(new Weapon(1.5f, 1.4f, 0.4f)));
        Fight Disarm(DisarmBy how)
        {
            var before = Choices.Disarm;
            Choices.Disarm = how;
            var f = new Fight(Man(Sword), plain).Hold();
            f.Run(9f, Does(HoldAct.Blow, 0f), Parries(f, 0.05f));
            Choices.Disarm = before;
            return f;
        }
        check("the parry that breaks the hold can take his sword", Disarm(DisarmBy.BreakingParry).ADisarmed);
        check("... unless that is switched off", !Disarm(DisarmBy.Never).ADisarmed);

        var asked = new Fight(Man(Dagger), plain).Run(0.2f);
        check("before the hands close they are no pair", !asked.Grapple.Closed);
        asked.Run(0.4f);
        check("... then they are, while he can still slip out", asked.Grapple.Closed && asked.Grapple.Phase == GrapplePhase.Counter && !asked.Grapple.Striking(true));
        asked.Hold().Run(asked.Now + 0.05f, Does(HoldAct.Blow));
        check("he strikes while a blow is on its way, and only he", asked.Grapple.Striking(true) && !asked.Grapple.Striking(false));
        asked.Run(asked.Now + 0.25f, Does(HoldAct.None));
        check("... and not once it has landed", asked.ALanded == 1 && !asked.Grapple.Striking(true));
        asked.Run(9f, Does(HoldAct.LetGo));
        check("afterwards they are no pair", !asked.Grapple.Closed && !asked.Grapple.Striking(true));
        Choices.Disarm = DisarmBy.Never;
        check("with disarming off, the chance is told as 0", Loses(Sword) == 0);
        Choices.Disarm = DisarmBy.BreakingParry;

        // ---- Others ----
        End("a third man's hit breaks the hold", new Fight(plain, plain).Hold().Run(9f, null, _ => new GrappleInput { Struck = true }), GrappleEnd.Struck, After.Free, After.Stagger);
        End("a dead man holds nobody", new Fight(plain, plain).Hold().Run(9f, _ => new GrappleInput { Gone = true }), GrappleEnd.Gone, After.Free, After.Free);
        check("at most two strike at a held man", ThirdMan.MayStrike(true, 1) && !ThirdMan.MayStrike(false, 2));

        // ---- Soldiers ----
        Near("a soldier counters, skill 50", HeldSoldier.CounterChance(50), 0.25f);
        Near("a soldier counters, skill 150", HeldSoldier.CounterChance(150), 0.45f);
        Near("a soldier counters, skill 300", HeldSoldier.CounterChance(300), 0.75f);
        Near("his reaction, skill 50", HeldSoldier.Reaction(50), 0.42f);
        Near("his reaction, skill 300", HeldSoldier.Reaction(300), 0.25f);
        GrappleEnd Soldier(float skill, float noticesAt, float roll)
        {
            var f = new Fight(plain, Man(Sword, skill));
            var mind = new HeldSoldier();
            f.Run(1f, null, t => new GrappleInput { Counter = mind.Counters(skill, t >= noticesAt, roll, f.Grapple.Closes, t) });
            return f.Grapple.End;
        }
        check("a recruit who sees it coming can slip out", Soldier(50, 0, 0.1f) == GrappleEnd.Countered);
        check("... but doesn't always think of it", Soldier(50, 0, 0.9f) == GrappleEnd.None);
        check("seized from behind he is too slow", Soldier(50, Tuning.GrabTime, 0.1f) == GrappleEnd.None);
        check("... and a master isn't", Soldier(300, Tuning.GrabTime, 0.1f) == GrappleEnd.Countered);
        int Turned(float skill)
        {
            int parries = 0;
            for (int n = 0; n < 400; n++)
            {
                var f = new Fight(Man(Dagger), Man(Sword, skill)).Hold();
                var mind = new HeldSoldier();
                f.Run(f.Now + 0.3f, Does(HoldAct.Blow), t => new GrappleInput { Parry = mind.Parries(skill, f.Grapple.LandsAt(true), GuardSpeed.Roll(n, 7, 1.5f), t) });
                parries += f.AParried;
            }
            return parries;
        }
        Near("a soldier parries stabs in a hold, skill 0", Turned(0) / 400f, 0.15f, 0.06f);
        Near("... and skill 300", Turned(300) / 400f, 0.55f, 0.07f);
        check("Battle AI's wish goes first", HeldSoldier.Act(HoldAct.Throw, false, 1f) == HoldAct.Throw);
        check("left alone, a held soldier pushes", HeldSoldier.Act(HoldAct.None, false, 1f) == HoldAct.Push && HeldSoldier.Act(HoldAct.None, false, 0.05f) == HoldAct.Push);
        check("a wounded soldier has less breath", HeldSoldier.StartingBreath(0.5f, 0f).Left == 50f && !HeldSoldier.StartingBreath(0f, 0f).Winded);

        // ---- Whatever the two men do, it ends, and everyone is let go exactly once ----
        var chance = new Random(7);
        int stuck = 0, wrong = 0; var ends = new System.Collections.Generic.SortedDictionary<string, int>();
        for (int n = 0; n < 4000; n++)
        {
            Weapon[] arms = { Dagger, Sword, GreatAxe, Spear, default };
            Wrestler Any() => Man(arms[chance.Next(5)], chance.Next(301), chance.Next(301), 60 + chance.Next(80), fitness: (float)chance.NextDouble());
            GrappleInput Acts(float _) => new GrappleInput
            {
                Act = (HoldAct)chance.Next(5), Counter = chance.Next(200) == 0, Parry = chance.Next(12) == 0, Roll = (float)chance.NextDouble(), BlowSide = (Side)chance.Next(5), GuardSide = (Side)chance.Next(5), GuardByHand = chance.Next(2) == 0,
                Struck = chance.Next(2000) == 0, Gone = chance.Next(4000) == 0
            };
            Choices.ParryStopsGrab = n % 4 == 0; // or most would never come to a hold
            var f = new Fight(Any(), Any(), (float)chance.NextDouble(), (float)chance.NextDouble());
            f.Run(12f, Acts, Acts);
            if (f.Grapple.Phase != GrapplePhase.Over || f.Now > 6f) stuck++;
            if (float.IsNaN(f.Moved) || Math.Abs(f.Moved) > 6f || (f.Last.End == GrappleEnd.Thrown) != (f.Last.Seizer == After.KnockDown || f.Last.Held == After.KnockDown)) wrong++;
            var again = f.Grapple.Step(default, default, 1f, 1f, false, f.Now + 1f, Dt);
            if (again.Phase != GrapplePhase.Over || again.Seizer != After.Free || again.Held != After.Free || again.Along != 0) wrong++;
            ends[f.Grapple.End.ToString()] = ends.TryGetValue(f.Grapple.End.ToString(), out int c) ? c + 1 : 1;
        }
        Choices.ParryStopsGrab = true;
        check($"4,000 random grapples all end within 6 s ({stuck} didn't)", stuck == 0);
        check($"... and end cleanly ({wrong} didn't)", wrong == 0);
        Console.WriteLine("  They ended by: " + string.Join(", ", System.Linq.Enumerable.Select(ends, e => e.Key + " " + e.Value)));
        check("a man who can hardly stand is still no trouble for the rules", !float.IsNaN(Wrestling.ThrowChance(Man(Sword, fitness: 0), 0, Man(Sword, fitness: 0), 0)));

        // ---- A soldier's wounds count once (how is UNDECIDED) ----
        (float Throw, float Disarm) Wounded(SoldierWounds how)
        {
            Choices.Wounds = how;
            var hurt = new Wrestler(95, 100, 150, Sword, true, 0.5f, -1f, soldier: true);
            float share = HeldSoldier.StartingBreath(0.5f, 0f).Left / Tuning.BreathFull;
            var both = (Wrestling.ThrowChance(plain, 1, hurt, share), Wrestling.DisarmChance(hurt, share, plain, 1));
            Choices.Wounds = SoldierWounds.Breath;
            return both;
        }
        var once = Wounded(SoldierWounds.Breath);
        Near("a soldier at half fitness is thrown like a man with half his breath", once.Throw, Chance(1, 0.5f), 0.001f);
        check("... and disarmed like one", Math.Abs(once.Disarm - Wrestling.DisarmChance(plain, 0.5f, plain, 1)) < 0.001f);
        check("counting only his strength gives him full breath", Math.Abs(Wounded(SoldierWounds.Strength).Throw - Wrestling.ThrowChance(plain, 1, Man(Sword, fitness: 0.5f), 1)) < 0.001f);
        check("counting both is harder on him", Wounded(SoldierWounds.Both).Throw > once.Throw && Wounded(SoldierWounds.Both).Disarm > once.Disarm);

        // ---- A parry against the hands ----
        Func<float, GrappleInput> Clicks(float at, Side side = Side.None, bool byHand = false) =>
            t => new GrappleInput { Parry = t >= at && t < at + Dt * 0.99f, GuardSide = side, GuardByHand = byHand, Roll = 0.99f };
        End("a parry timed to the hands stops a grab", new Fight(plain, plain).Run(2, null, Clicks(0.2f)), GrappleEnd.GrabParried, After.Open, After.Free);
        check("... one too early doesn't", new Fight(plain, plain).Run(0.5f, null, Clicks(0.01f)).Grapple.Closed);
        check("... nor does clicking all the time", new Fight(plain, plain).Run(0.5f, null, t => new GrappleInput { Parry = true }).Grapple.Closed);
        check("... nor a click in the middle of his own attack", new Fight(plain, plain).Run(0.5f, null, t => new GrappleInput { Parry = t > 0.2f, Busy = true }).Grapple.Closed);
        check("a guard that is only held doesn't stop it, on any side", Array.TrueForAll(new[] { Side.Left, Side.Right, Side.Up },
            side => new Fight(plain, plain).Run(0.5f, null, t => new GrappleInput { GuardSide = side }).Grapple.Closed));
        Choices.ParryStopsGrab = false;
        check("switched off, no parry stops a grab", new Fight(plain, plain).Run(0.5f, null, Clicks(0.2f)).Grapple.Closed);
        Choices.ParryStopsGrab = true;

        // ---- Three sides in a hold ----
        int Parried(bool stab, Side swing, Side guard, bool byHand)
        {
            var f = new Fight(Man(Sword, stab: stab), plain).Hold();
            f.Run(f.Now + Dt, t => new GrappleInput { Act = HoldAct.Blow, BlowSide = swing });
            float due = f.Grapple.LandsAt(true);
            f.Run(due + 2 * Dt, t => new GrappleInput { BlowSide = Side.Up }, Clicks(due - 0.06f, guard, byHand));
            return f.AParried - f.ALanded;
        }
        foreach (Side his in new[] { Side.Left, Side.Right, Side.Up })
            foreach (Side guard in new[] { Side.Left, Side.Right, Side.Up })
                check($"in a hold, a swing from his {his} against a guard {guard}", Parried(false, his, guard, true) == (guard == GuardTurn.Against(his) ? 1 : -1));
        check("a guard that turns by itself only needs the moment", Parried(false, Side.Up, Side.None, false) == 1);
        check("... one that doesn't needs a side", Parried(false, Side.Up, Side.None, true) == -1);
        check("a stab in a hold only needs the moment, on any side", Parried(true, Side.None, Side.Left, true) == 1 && Parried(true, Side.None, Side.None, true) == 1);

        // ---- When a soldier grabs ----
        var moment = new GrabMoment { EnemyOpen = true, OwnFitness = 1f, ShortBlade = true, ThrowChance = 0.3f };
        bool Wants(Func<GrabMoment, GrabMoment> f) => SoldierGrab.Wants(f(moment));
        check("a soldier with a dagger grabs an enemy who opened himself", SoldierGrab.Wants(moment));
        check("... or an exhausted one", Wants(m => { m.EnemyOpen = false; m.EnemyTired = 0.6f; return m; }));
        check("... not one who is ready", !Wants(m => { m.EnemyOpen = false; return m; }));
        check("... not when he is exhausted himself", !Wants(m => { m.OwnTired = 0.6f; return m; }));
        check("... not with a second enemy near", !Wants(m => { m.SecondEnemy = true; return m; }));
        check("... not in a tight line", !Wants(m => { m.TightLine = true; return m; }));
        check("... not on a horse", !Wants(m => { m.Mounted = true; return m; }));
        check("... not badly hurt", !Wants(m => { m.OwnFitness = 0.4f; return m; }));
        check("with a sword only for heavy armour or a likely throw", !Wants(m => { m.ShortBlade = false; return m; })
            && Wants(m => { m.ShortBlade = false; m.HeavyArmour = true; return m; }) && Wants(m => { m.ShortBlade = false; m.ThrowChance = 0.6f; return m; }));
        check("in the hold he stabs, throws when it is likely, or pushes", SoldierGrab.Act(true, moment) == HoldAct.Blow
            && SoldierGrab.Act(true, new GrabMoment { ShortBlade = true, ThrowChance = 0.6f }) == HoldAct.Throw && SoldierGrab.Act(false, new GrabMoment()) == HoldAct.Push);
        check("... he doesn't throw when it leaves him no breath for a blow, also not when Battle AI wishes it", SoldierGrab.Spends(21f, 12f, Tuning.ThrowCost) && !SoldierGrab.Spends(40f, 12f, Tuning.ThrowCost)
            && SoldierGrab.Act(true, new GrabMoment { ThrowChance = 0.6f, SpentByThrow = true }) == HoldAct.Push && SoldierGrab.Allowed(HoldAct.Throw, true) == HoldAct.Push
            && SoldierGrab.Allowed(HoldAct.Throw, false) == HoldAct.Throw && SoldierGrab.Allowed(HoldAct.Blow, true) == HoldAct.Blow);
        check("... and gets out when a second enemy comes or he is exhausted", SoldierGrab.Act(true, new GrabMoment { SecondEnemy = true }) == HoldAct.LetGo
            && SoldierGrab.Act(false, new GrabMoment { SecondEnemy = true, ShortBlade = true }) == HoldAct.Push && SoldierGrab.Act(true, new GrabMoment { OwnTired = 1f, ShortBlade = true }) == HoldAct.LetGo);

        // ---- His blows don't get through ----
        var stopped = new GrabMoment { OwnFitness = 1f, HeavyArmour = true, ThrowChance = 0.29f, Stops = Choices.StopsToGrab };
        bool Gives(Func<GrabMoment, GrabMoment> f) => SoldierGrab.Wants(f(stopped));
        check("a soldier whose blow armour stopped grabs a man who is ready", SoldierGrab.Wants(stopped) && !Gives(m => { m.Stops = 0; return m; }));
        check("... with a hammer or a heavy axe only after more of them", !Gives(m => { m.HeavyWeapon = true; return m; }) && Gives(m => { m.HeavyWeapon = true; m.Stops = Choices.StopsToGrabHeavy; return m; }));
        check("... not into a blow that is coming", !Gives(m => { m.EnemyStrikes = true; return m; }));
        check("... never with a second enemy near, exhausted, in a tight line, on a horse or badly hurt", !Gives(m => { m.SecondEnemy = true; return m; }) && !Gives(m => { m.OwnTired = 0.6f; return m; })
            && !Gives(m => { m.TightLine = true; return m; }) && !Gives(m => { m.Mounted = true; return m; }) && !Gives(m => { m.OwnFitness = 0.4f; return m; }));
        check("... and then tries a throw against an equal", SoldierGrab.Act(true, stopped) == HoldAct.Throw && SoldierGrab.Act(true, new GrabMoment { OwnFitness = 1f, ThrowChance = 0.29f }) == HoldAct.Push);
        int usual = Choices.StopsToGrab;
        Choices.StopsToGrab = 0;
        check("... and never does it with the setting off", !SoldierGrab.Wants(stopped));
        Choices.StopsToGrab = usual;
        check("a sword and a dagger aren't heavy; a hammer, an axe with weight and anything in two hands are", !SoldierGrab.Heavy(new Weapon(1.54f, 1.06f, 0.39f)) && !SoldierGrab.Heavy(new Weapon(0.62f, 0.54f, 0.21f))
            && SoldierGrab.Heavy(new Weapon(1.87f, 0.66f, 0.57f)) && SoldierGrab.Heavy(new Weapon(1.9f, 0.8f, 0.7f)) && SoldierGrab.Heavy(new Weapon(1.6f, 1.09f, 0.39f, twoHanded: true)));
        var row = new StoppedBlows();
        row.Landed(1, 9, true, 5f); row.Landed(1, 9, true, 7f);
        check("stopped blows are counted, for each man against his own enemy", row.Of(1, 9, 7f) == 2 && row.Of(1, 8, 7f) == 0 && row.Of(2, 9, 7f) == 0);
        check("... and forgotten after a pause", row.Of(1, 9, 7.1f + Tuning.StopsRemembered) == 0);
        row.Landed(1, 9, false, 8f);
        check("... or once a blow gets through", row.Of(1, 9, 8f) == 0);
        row.Landed(1, 9, true, 9f); row.Landed(1, 8, true, 10f);
        check("... or when he strikes at another", row.Of(1, 9, 10f) == 0 && row.Of(1, 8, 10f) == 1);

        var rests = new GrabRests();
        check("nobody rests at first", rests.SoldierMay(1, 9, 0f) && float.IsPositiveInfinity(rests.Since(1, 9, 0f)));
        rests.Over(1, 9, held: false, now: 10f);
        check("after a failed try no soldier grabs that man for 6 s", !rests.SoldierMay(2, 9, 15.9f) && rests.SoldierMay(2, 9, 16.1f));
        check("... and the one who failed tries nobody for 12 s", !rests.SoldierMay(1, 8, 21.9f) && rests.SoldierMay(1, 8, 22.1f));
        check("... or 6 s if his blows don't get through", !rests.SoldierMay(1, 8, 15.9f, givesUp: true) && rests.SoldierMay(1, 8, 16.1f, givesUp: true));
        check("... but others may be grabbed meanwhile", rests.SoldierMay(2, 8, 10.1f));
        rests.Over(3, 7, held: true, now: 30f);
        check("after a hold the held man rests, and the other may go on", !rests.SoldierMay(2, 7, 35f) && rests.SoldierMay(3, 8, 31f));
        check("the short pause after any grapple counts for both", rests.Since(3, 8, 31f) == 1f && rests.Since(2, 7, 31f) == 1f);
        rests.Forget(7);
        check("a man who is gone leaves nothing behind", rests.SoldierMay(2, 7, 31f));

        // ---- Space ----
        var keys = new HoldKeys();
        check("space throws in a hold", keys.SpaceMeans(true, true, true) == HoldKeys.Space.Throw);
        check("... and then nothing until it is let go", keys.SpaceMeans(false, true, true) == HoldKeys.Space.Nothing && keys.SpaceMeans(false, true, false) == HoldKeys.Space.Nothing);
        check("... then it steps or jumps again", keys.SpaceMeans(false, true, true) == HoldKeys.Space.Step && keys.SpaceMeans(false, false, true) == HoldKeys.Space.Jump);
        check("forward and back together do nothing", HoldKeys.Act(false, false, false, true, true) == HoldAct.None);
    }
}
