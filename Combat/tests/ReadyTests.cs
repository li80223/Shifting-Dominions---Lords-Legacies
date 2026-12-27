// Attack or block gets a man on foot ready and locks on; the button goes ahead after the delay only if it is still down.
using System;
using OverhaulCombat;

static class ReadyTests
{
    public static void Run(Action<string, bool> check)
    {
        var r = new Readying();
        check("nothing pressed: nothing happens", !r.Step(false, true, false, false, 0f) && !r.Waiting);
        check("attack or block out of the stance: he gets ready", r.Step(false, true, true, false, 1f) && r.Waiting);
        check("... once, not on every tick the button is down", !r.Step(true, true, true, false, 1.02f) && r.Waiting);
        check("... and can act after the delay", !r.Step(true, true, true, false, 1f + Choices.ReadyTakes - 0.02f) && r.Waiting && !r.Step(true, true, true, false, 1.01f + Choices.ReadyTakes) && !r.Waiting);
        check("in the stance neither button does anything more, also after the lock was let go by hand", !r.Step(true, true, false, false, 2f) && !r.Step(true, true, true, false, 2.1f) && !r.Waiting);
        r.Reset();
        r.Step(false, true, true, false, 1f);
        bool early = r.GoesAhead;
        r.Step(true, true, true, false, 1.1f);
        early |= r.GoesAhead;
        r.Step(true, true, true, false, 1f + Choices.ReadyTakes + 0.01f);
        bool goes = r.GoesAhead;
        r.Step(true, true, true, false, 1f + Choices.ReadyTakes + 0.03f);
        check("a button still down goes ahead once, after the delay and not before: a short block begins only then", !early && goes && !r.GoesAhead);
        r.Reset();
        r.Step(false, true, true, false, 1f);
        r.Step(true, true, false, false, 1.1f);
        r.Step(true, true, false, false, 1f + Choices.ReadyTakes + 0.01f);
        check("... after a tap nothing does", !r.GoesAhead && !r.Waiting);
        r.Reset();
        check("on a horse, with a bow, in a hold or in a blow: nothing", !r.Step(false, false, true, false, 1f) && !r.Waiting);
        r.Reset();
        r.Step(false, true, true, false, 1f);
        r.Step(false, true, true, false, 1.1f);
        check("leaving the stance ends the waiting, and a button still down doesn't bring it back", !r.Waiting && !r.Step(false, true, true, false, 1.2f));
        r.Reset();
        r.Step(false, true, false, true, 1f);
        check("Q is down when he presses attack: the same press of Q doesn't take the stance away", r.Step(false, true, true, true, 1.1f) && r.KeySpent);
        r.Step(true, true, true, false, 1.2f);
        bool atRelease = r.KeySpent;
        r.Step(true, true, true, false, 1.22f);
        check("... until it has come up, then Q counts again", atRelease && !r.KeySpent);
        r.Reset();
        r.Step(false, true, true, false, 1f);
        r.Step(true, true, true, true, 1.1f);
        check("Q pressed afterwards counts as always", !r.KeySpent);

        var one = new[] { new TargetView(1, 3f, 0.3f, true, false, 0.3f) };
        var lockOn = new LockOn();
        check("he locks on to the enemy he looks at, else the best one around", lockOn.Hold(new[] { new TargetView(1, 2f, 0.3f, true, false, 0.3f), new TargetView(2, 6f, 0f, true, false, 0f) }) && lockOn.Target == 2
            && new LockOn() is LockOn other && other.Hold(one) && other.Target == 1);
        var alone = new LockOn();
        alone.Hold(new TargetView[0]);
        check("... with nobody near he is ready without a target", alone.Ready && !alone.Locked);
        check("middle mouse lets the lock go and keeps the stance", lockOn.TapLock(one, true) && lockOn.Ready && !lockOn.Locked);
        check("... and locks on again", lockOn.TapLock(one, true) && lockOn.Target == 1);
        lockOn.Toggle(one, true);
        check("Q leaves the stance, and the lock with it", !lockOn.Ready && !lockOn.Locked);

        ControlInput In(float now, Attack wanted, bool waits, bool unready, bool block = false) => new ControlInput { Now = now, ByHand = true, Locked = !unready || waits, Wanted = wanted, Unready = unready, GetsReady = waits, ParryHeld = block, CanStab = true };
        var c = new Controls();
        check("no blow while he gets ready", c.Step(In(1f, Attack.Left, true, true)).Attack == Attack.None);
        check("... it goes ahead if the button is still down", c.Step(In(1.3f, Attack.Left, false, false)).Attack == Attack.Left);
        c = new Controls();
        c.Step(In(1f, Attack.Left, true, true));
        c.Step(In(1.1f, Attack.None, true, true));
        check("... a tap only got him ready", c.Step(In(1.3f, Attack.None, false, false)).Attack == Attack.None);
        c = new Controls();
        check("no guard while he gets ready, and it comes up afterwards if the button is still down", !c.Step(In(1f, Attack.None, true, true, true)).Guard && c.Step(In(1.3f, Attack.None, false, false, true)).Guard);
        c = new Controls();
        c.Step(In(1f, Attack.Left, false, true));
        check("out of the stance for another reason, a held button still has to be pressed anew", c.Step(In(1.3f, Attack.Left, false, false)).Attack == Attack.None);
    }
}
