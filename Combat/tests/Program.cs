// Offline checks of the combat rules: lock-on, controls, parry timing, weapon against weapon, and pushing.
// Weights, lengths, balance and impact speeds are the medians of the game's own weapons, worked out with the game's formulas
// from SandBoxCore's weapons.xml and Native's crafting pieces (2026-12-23). "Slow" is a swing caught early or late, at half speed.
using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulCombat;

int failures = 0;
void Check(string what, bool ok)
{
    if (!ok) failures++;
    Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
}
void Same<T>(string what, T actual, T expected) => Check($"{what}: {actual}" + (Equals(actual, expected) ? "" : $" (expected {expected})"), Equals(actual, expected));

// ---- Weapon against weapon ----
var dagger = new Weapon(0.62f, 0.54f, 0.21f);
var reversedDagger = new Weapon(0.62f, 0.54f, 0.21f, hasGuard: false);
var twoDaggers = new Weapon(0.62f, 0.54f, 0.21f, paired: true);
var sword = new Weapon(1.50f, 1.01f, 0.38f);
var axe = new Weapon(1.06f, 0.66f, 0.85f);
var mace = new Weapon(1.87f, 0.66f, 0.57f);
var longsword = new Weapon(1.63f, 1.09f, 0.39f, twoHanded: true);
var greatAxe = new Weapon(1.50f, 1.14f, 0.75f, twoHanded: true);
var hammer = new Weapon(2.07f, 1.03f, 0.56f, twoHanded: true);
var spear = new Weapon(1.90f, 1.79f, 0.27f, twoHanded: true);
var shield = new Weapon(4f, 0.8f, 0.5f, shield: true);

var attacks = new (string Name, Weapon Weapon, float Speed, bool Thrust)[]
{
    ("dagger", dagger, 24.8f, false), ("sword", sword, 25.3f, false), ("axe", axe, 21.0f, false), ("mace", mace, 19.7f, false),
    ("longsword", longsword, 25.2f, false), ("slow longsword", longsword, 12.6f, false), ("great axe", greatAxe, 18.2f, false),
    ("hammer", hammer, 23.7f, false), ("slow hammer", hammer, 11.9f, false), ("spear stab", spear, 7.1f, true),
};
var guards = new (string Name, Weapon Weapon)[]
{
    ("reversed dagger", reversedDagger), ("dagger", dagger), ("two daggers", twoDaggers), ("sword", sword), ("axe", axe),
    ("longsword", longsword), ("great axe", greatAxe), ("spear", spear), ("shield", shield),
};
float Strain(string attack, string guard, float skill = 150)
{
    var a = attacks.First(x => x.Name == attack);
    return Blocking.Strain(a.Weapon, a.Speed, a.Thrust, guards.First(x => x.Name == guard).Weapon, skill);
}
Defence Meets(string attack, string guard, float skill = 150) => Blocking.Settle(true, false, Strain(attack, guard, skill));

Console.WriteLine("Strain on the guard, attack across, guard down, skill 150 (above " + Tuning.GuardLimit + " it is beaten):");
Console.WriteLine(new string(' ', 16) + string.Concat(attacks.Select(a => a.Name.PadLeft(15))));
foreach (var g in guards) Console.WriteLine(g.Name.PadRight(16) + string.Concat(attacks.Select(a =>
{
    float s = Strain(a.Name, g.Name);
    if (a.Thrust && !g.Weapon.Shield) return "goes past".PadLeft(15);
    return (float.IsInfinity(s) ? "can't" : s.ToString("0.00") + (s > Tuning.GuardLimit ? " X" : s > 1 ? " ~" : "  ")).PadLeft(15);
})));

Same("a dagger blocks a dagger", Meets("dagger", "dagger"), Defence.Blocked);
Same("a dagger can't block a sword", Meets("sword", "dagger"), Defence.Overpowered);
Same("two daggers block a sword", Meets("sword", "two daggers"), Defence.Blocked);
Same("two daggers block an axe", Meets("axe", "two daggers"), Defence.Blocked);
Same("two daggers can't block a two-handed hammer", Meets("hammer", "two daggers"), Defence.Overpowered);
Same("... not even a slow one", Meets("slow hammer", "two daggers"), Defence.Overpowered);
Same("two daggers can't block a longsword at speed", Meets("longsword", "two daggers"), Defence.Overpowered);
Same("two daggers block a slow longsword", Meets("slow longsword", "two daggers"), Defence.Blocked);
Check("two daggers are better than one against everything", attacks.All(a => Strain(a.Name, "two daggers") < Strain(a.Name, "dagger")));
Same("a sword blocks a longsword", Meets("longsword", "sword"), Defence.Blocked);
Check("... but is strained by it", Strain("longsword", "sword") > 1);
Same("a sword can't block a two-handed hammer", Meets("hammer", "sword"), Defence.Overpowered);
Same("an axe blocks a sword", Meets("sword", "axe"), Defence.Blocked);
Same("an axe blocks an axe", Meets("axe", "axe"), Defence.Blocked);
Same("a longsword blocks a hammer", Meets("hammer", "longsword"), Defence.Blocked);
Check("a shield stops everything", attacks.All(a => Meets(a.Name, "shield") == Defence.Blocked));
Same("a weapon without a guard can't block", Meets("dagger", "reversed dagger"), Defence.Overpowered);
Same("... but can parry", Blocking.Settle(true, true, Strain("hammer", "reversed dagger")), Defence.Parried);
Same("no guard, no parry", Blocking.Settle(false, false, 0f), Defence.Open);
Check("skill makes a guard stronger", Strain("longsword", "sword", 300) < Strain("longsword", "sword", 0));
Check("a wounded man guards worse", Blocking.Strength(sword, 150, 0.5f) < Blocking.Strength(sword, 150));

// ---- Parry timing ----
const float Dt0 = 1f / 60f;
var parry = new Parry();
Check("no press, no parry", !parry.Covers(5f, 300));
parry.Press(10f);
Check("parries at once", parry.Covers(10f, 0));
Check("parries just inside the window", parry.Covers(10f + Tuning.ParryWindow - 0.01f, 0));
Check("too early a press misses", !parry.Covers(10f + Tuning.ParryWindow + 0.01f, 0));
Check("skill widens the window", parry.Covers(10f + Tuning.ParryWindow + 0.05f, 300));
parry.Press(10.3f);
Check("tapping quickly doesn't parry", !parry.Covers(10.35f, 300));
parry.Press(11f);
Check("a calm press does", parry.Covers(11.1f, 0));
Check("the hit takes the parry", parry.Take(11.1f, 0));
Check("one press parries one hit", !parry.Take(11.12f, 0));
Check("a used press isn't a missed one", !parry.Missed(12f, 0));
parry.Press(13f);
Check("not missed while it can still parry", !parry.Missed(13.1f, 0));
Check("missed once it has run out", parry.Missed(13.5f, 0));
Check("... and only once", !parry.Missed(13.6f, 0));
{
    int won = 0;
    for (int round = 0; round < 200; round++)
    {
        var shared = new Parry();
        shared.Press(1f);
        System.Threading.Tasks.Parallel.For(0, 8, _ => { if (shared.Take(1.05f, 0)) System.Threading.Interlocked.Increment(ref won); });
    }
    Same("of eight hits landing at once, one is parried", won, 200);
}

// ---- What is remembered about an attack ----
{
    var hits = new HitLedger();
    bool Knows(int a, int v, float now) => hits.TryGet(a, v, now, out _, out _);
    hits.Record(1, 2, Defence.Blocked, 0.8f, 10f);
    Check("a block is known while the hit lands", hits.TryGet(1, 2, 10f, out Defence how, out float load) && how == Defence.Blocked && load == 0.8f);
    Check("not for the other way round", !Knows(2, 1, 10f));
    Check("not for the same attacker and someone else", !Knows(1, 3, 10f));
    Check("an old block doesn't touch a later hit", !Knows(1, 2, 10.3f));
    hits.Record(1, 2, Defence.Overpowered, 1.9f, 11f);
    Check("a broken guard is known until the swing reaches the body", Knows(1, 2, 11.3f));
    hits.Sweep(11f, _ => false);
    Check("... not swept in the tick it happened", Knows(1, 2, 11f));
    hits.Sweep(11.1f, _ => true);
    Check("... kept while he still swings", Knows(1, 2, 11.1f));
    hits.Sweep(11.2f, _ => false);
    Check("... gone when the swing is over", !Knows(1, 2, 11.2f) && hits.Count == 0);
    hits.Record(1, 2, Defence.Overpowered, 1.9f, 20f);
    Check("... or after the longest swing", !Knows(1, 2, 20f + Tuning.RememberBroken + 0.01f));
    Check("a new battle's clock starts again at 0", !Knows(1, 2, 0f));
    hits.Sweep(0f, _ => true);
    Same("... and clears the old one's attacks", hits.Count, 0);
    hits.Record(1, 2, Defence.Overpowered, 2f, 1f); hits.Record(3, 1, Defence.Blocked, 1f, 1f); hits.Record(4, 5, Defence.Blocked, 1f, 1f);
    hits.Forget(1);
    Check("a fallen soldier is forgotten on both sides", !Knows(1, 2, 1f) && !Knows(3, 1, 1f) && Knows(4, 5, 1f));
    hits.Record(7, 8, Defence.Overpowered, float.PositiveInfinity, 1f);
    hits.TryGet(7, 8, 1f, out _, out load);
    Same("no guard at all counts as the highest strain", load, Tuning.MostStrain);

    int wrong = 0;
    System.Threading.Tasks.Parallel.For(0, 20000, i =>
    {
        int a = i % 50, v = 100 + i % 7;
        hits.Record(a, v, a % 2 == 0 ? Defence.Blocked : Defence.Overpowered, a, 5f);
        if (hits.TryGet(a, v, 5f, out Defence d, out float s) && (d != (a % 2 == 0 ? Defence.Blocked : Defence.Overpowered) || s != Math.Min(a, Tuning.MostStrain))) System.Threading.Interlocked.Increment(ref wrong);
        if (i % 100 == 0) { hits.Sweep(5f, _ => true); hits.Forget(a); }
    });
    Same("many threads never see a mixed answer", wrong, 0);
}

// ---- Breath and pace ----
{
    var breath = new Breath();
    float t = 0;
    while (!breath.Winded && t < 60) { t += Dt0; breath.Spend(Tuning.SprintCost * Dt0, t); }
    Check($"a sprint lasts {t:0.0} s, about 12", t > 11.5f && t < 13.5f);
    breath.Rest(t + 0.5f, 0.5f, 150);
    Check("no breath back in the first second", breath.Left <= 0f);
    float rested = 0;
    while (breath.Winded && rested < 60) { rested += Dt0; breath.Rest(t + Tuning.BreathDelay + rested, Dt0, 150); }
    Check($"out of breath for {rested + Tuning.BreathDelay:0.0} s, about 3", rested > 1.5f && rested < 2.6f);
    breath.Regain(1000f);
    Same("never more than full", breath.Left, Tuning.BreathFull);
    breath.Spend(50f, 100f); breath.Spend(-5f, 100f); breath.Spend(float.NaN, 100f);
    Same("only real costs count", breath.Left, 50f);
    Check("a parry gives breath back, a broken guard costs more than a block", Breath.CostOf(Defence.Parried, 1f) < 0 && Breath.CostOf(Defence.Overpowered, 3f) > Breath.CostOf(Defence.Blocked, 1.2f) && Breath.CostOf(Defence.Open, 0f) == 0);
}
{
    var breath = new Breath();
    Check("the bar is hidden when nothing was spent", breath.AtRest(0));
    breath.Spend(5, 10);
    Check("it shows after an effort", !breath.AtRest(10));
    breath.Regain(5);
    Check("... stays a moment when full again", !breath.AtRest(11) && breath.AtRest(10 + Tuning.BreathBarStays));
}
Check("at rest nothing changes", Pace.Of(false, false).IsNormal);
Check("a sprint is only faster feet", Pace.Of(true, false).Same(new Pace(Tuning.SprintSpeed, 1f, 1f)));
Check("out of breath: no sprint, slower weapon and guard", Pace.Of(true, true).Same(new Pace(1f, Tuning.WindedSwing, Tuning.WindedGuardSpeed)));
Same("out of breath, a sword no longer holds a longsword", Blocking.Settle(true, false, Blocking.Strain(longsword, 25.2f, false, sword, 150, Tuning.WindedGuard)), Defence.Overpowered);

// ---- Lock-on and ready stance ----
TargetView See(int id, float distance, float angle, bool visible = true, bool threat = false) => new TargetView(id, distance, angle, visible, threat);
var views = new List<TargetView> { See(1, 3, 0.6f), See(2, 5, 0.05f), See(3, 9, 0f), See(4, Tuning.LockRange + 5f, 0f), See(5, 2, 2.5f), See(6, 2, 0f, visible: false) };
var lockOn = new LockOn();
Check("locks", lockOn.Acquire(views));
Same("takes the one looked at, not the nearest", lockOn.Target, 2);
var order = new List<int> { lockOn.Target };
for (int i = 0; i < 4; i++) { lockOn.Switch(views); order.Add(lockOn.Target); }
Same("switching visits everyone in reach, then starts again", string.Join(",", order.Take(3).OrderBy(x => x)) + " then " + (order[3] != order[2] && order.Take(3).Contains(order[3])), "1,2,3 then True");
lockOn.Release();
Check("released", !lockOn.Locked && !lockOn.Ready);
Check("nobody in reach, no lock", !lockOn.Acquire(new[] { See(4, Tuning.LockRange + 5f, 0f), See(5, 2, 2.5f) }) && !lockOn.Locked);
Check("wide lock-on reaches up to 35 m", lockOn.Acquire(new[] { See(8, 34f, 0f) }) && lockOn.Target == 8 && lockOn.Ready);
lockOn.Release();
{
    var stance = new LockOn();
    Check("tap Q with nobody nearby enters untargeted ready stance", stance.Toggle(Array.Empty<TargetView>(), false) && stance.Ready && !stance.Locked);
    Check("tap Q again exits ready stance", stance.Toggle(Array.Empty<TargetView>(), false) && !stance.Ready && !stance.Locked);
    var farEnemy = new[] { new TargetView(9, 32f, 0.02f, true, false, 0.01f), new TargetView(10, 20f, 0.3f, true, false, 0.4f) };
    Check("tap Q with an enemy under the dot at 32 m enters stance and locks on", stance.Toggle(farEnemy, false) && stance.Ready && stance.Target == 9);
    Check("hold Q cycles targets without leaving stance", stance.Hold(farEnemy) && stance.Ready && stance.Target == 10);
    Check("target moving past 42 m breaks lock into untargeted ready stance", !stance.Keep(See(10, Tuning.LockBreakRange + 1f, 0f), 0.1f, keepStance: true) && stance.Ready && !stance.Locked);
    Check("hold Q from untargeted ready stance locks a target", stance.Hold(farEnemy) && stance.Ready && stance.Target == 9);
    Check("hidden target breaking lock also keeps ready stance", !stance.Keep(See(9, 10f, 0f, visible: false), Tuning.LockHiddenGrace + 0.2f, keepStance: true) && stance.Ready && !stance.Locked);
    Check("tap Q from untargeted ready stance exits stance even with enemies in view", stance.Toggle(farEnemy, false) && !stance.Ready && !stance.Locked);

    var rangedStance = new LockOn();
    Check("ranged Q enters shooting stance without locking a target", rangedStance.Toggle(farEnemy, true, canLockTarget: false) && rangedStance.Ready && !rangedStance.Locked);
    Check("hold Q in ranged keeps free-aim shooting stance", !rangedStance.Hold(farEnemy, canLockTarget: false) && rangedStance.Ready && !rangedStance.Locked);
    Check("tap Q exits shooting stance", rangedStance.Toggle(farEnemy, true, canLockTarget: false) && !rangedStance.Ready);
}
{
    var unreadyControls = new Controls();
    ControlOutput blockedSwing = unreadyControls.Step(new ControlInput { Now = 1f, Unready = true, ByHand = true, Wanted = Attack.Left, StabPressed = true, CanStab = true, CanBash = true, ParryHeld = true });
    Check("outside ready stance: no swing, no stab, no bash and no block", blockedSwing.Attack == Attack.None && !blockedSwing.Guard && !blockedSwing.Bash);
    float rx = 1f, ry = 1f;
    GuardedPace.Clamp(ref rx, ref ry);
    float onceX = rx, onceY = ry;
    GuardedPace.Clamp(ref rx, ref ry);
    Check("stance pace clamps movement to the guarded ellipse and is idempotent with Battle AI", onceX < 0.55f && onceY < 0.65f && rx == onceX && ry == onceY);
}
lockOn.Acquire(new[] { See(1, 4, 0f), See(2, 4, 0.1f, threat: true) });
Same("prefers the one attacking the player", lockOn.Target, 2);
Check("alone, switching keeps the lock", !lockOn.Switch(new[] { See(2, 4, 0f) }) && lockOn.Target == 2);
Check("still locked just past the lock range", lockOn.Keep(See(2, Tuning.LockRange + 1, 0f), 0.1f) && lockOn.Locked);
Check("a short time out of sight is fine", lockOn.Keep(See(2, 4, 0f, visible: false), Tuning.LockHiddenGrace - 0.1f) && lockOn.Locked);
Check("a long time out of sight breaks it", !lockOn.Keep(See(2, 4, 0f, visible: false), 0.2f) && !lockOn.Locked);
lockOn.Acquire(new[] { See(7, 4, 0f) });
Check("too far breaks it", !lockOn.Keep(See(7, Tuning.LockBreakRange + 1, 0f), 0.1f) && !lockOn.Locked);
lockOn.Acquire(new[] { See(7, 4, 0f) });
Check("death breaks it", !lockOn.Keep(null, 0.1f) && !lockOn.Locked);

// ---- The dot ----
{
    TargetView Seen(int id, float distance, float fromDot, bool visible = true, float angle = 0f) => new TargetView(id, distance, angle, visible, false, fromDot);
    int Tapped(int locked, bool wide, params TargetView[] seen)
    {
        var tap = new LockOn();
        if (locked != LockOn.None) tap.Acquire(new[] { See(locked, 3, 0) });
        tap.Tap(seen, wide);
        return tap.Target;
    }
    float near = Choices.DotAngle * 0.5f, beside = Choices.DotAngle * 1.5f;
    Same("Q takes the enemy under the dot, not a nearer one beside it", Tapped(LockOn.None, false, Seen(1, 2, near), Seen(2, 8, 0)), 2);
    Same("... of two under it, the one in front", Tapped(LockOn.None, false, Seen(1, 8, 0), Seen(2, 4, 0), Seen(3, 6, 0)), 2);
    Same("... a little beside the dot is enough", Tapped(LockOn.None, false, Seen(1, 5, near), Seen(2, 5, near * 1.5f)), 1);
    Same("... but not far beside it", Tapped(LockOn.None, false, Seen(1, 5, beside)), LockOn.None);
    Same("... nor hidden, too far away, or behind the player", Tapped(LockOn.None, false, Seen(1, 5, 0, visible: false), Seen(2, Tuning.LockRange + 1, 0), Seen(3, 2, 0, angle: 2.5f)), LockOn.None);
    Same("without a dot on screen, the best one around", Tapped(LockOn.None, true, Seen(1, 5, beside)), 1);
    Same("... but the middle of the view still comes first", Tapped(LockOn.None, true, Seen(1, 2, beside), Seen(2, 9, 0)), 2);
    Same("locked, Q on him releases", Tapped(1, false, Seen(1, 3, 0)), LockOn.None);
    Same("... also when somebody else is under the dot too", Tapped(1, false, Seen(2, 2, 0), Seen(1, 3, near)), LockOn.None);
    Same("... and when he can't be seen", Tapped(1, false, Seen(1, 3, 0, visible: false), Seen(2, 5, 0)), LockOn.None);
    Same("Q on nobody releases", Tapped(1, true, Seen(1, 3, beside), Seen(2, 3, beside)), LockOn.None);
    Same("Q on another man takes him", Tapped(1, false, Seen(1, 3, beside), Seen(2, 5, near)), 2);
    var after = new LockOn(); after.Acquire(new[] { See(1, 3, 0) });
    Check("holding still goes to the next man", after.Switch(new[] { Seen(1, 3, 0), Seen(2, 5, beside) }) && after.Target == 2);

    Same("the dot on his chest is on him", DotSight.Off(0f, -1f, 5f, 0.6f, 5f), 0f);
    Same("... and on his shoulder", DotSight.Off(-0.29f, -1f, 5f, 0.6f, 5f), 0f);
    Check("a metre beside a man 10 m away is about the limit", DotSight.Off(1.3f, -1f, 10f, 0.6f, 10f) is float side && Math.Abs(side - Choices.DotAngle) < 0.002f);
    Check("over his head and under his feet count too", Math.Abs(DotSight.Off(0, -2f, 10f, -0.5f, 10f) - 0.05f) < 0.001f && Math.Abs(DotSight.Off(0, 0.5f, 10f, 2f, 10f) - 0.05f) < 0.001f);
    Check("behind the camera is nowhere", float.IsPositiveInfinity(DotSight.Off(0, -1, -5, 1, -5)) && float.IsPositiveInfinity(DotSight.Off(0, -1, float.NaN, 1, 5)));
    Check("the dot says what Q would do", DotSight.Sign(LockOn.None, LockOn.None) == DotSign.Nobody && DotSight.Sign(LockOn.None, 3) == DotSign.Enemy
        && DotSight.Sign(3, 3) == DotSign.Locked && DotSight.Sign(3, LockOn.None) == DotSign.Locked && DotSight.Sign(3, 4) == DotSign.Enemy);
}

string Keys(params bool[] frames) // 0.1 s each
{
    var key = new HoldKey();
    return string.Join(" ", frames.Select(f => key.Update(f, 0.1f)).Where(e => e != KeyEvent.None));
}
Same("short press is a tap", Keys(true, true, false, false), "Tap");
Same("long press is one hold and no tap", Keys(true, true, true, true, true, true, false, false), "Hold");
Same("two presses are two taps", Keys(true, false, true, false), "Tap Tap");

// ---- Controls ----
const float Dt = 1f / 60f;
// A stand-in for the engine: readies an attack while a direction is asked for, releases it when it no longer is.
// It raises a guard in 0.1 s, and shows a bash for 0.4 s.
List<string> Play(float seconds, Func<float, (Attack wanted, bool stab, bool parry)> player, bool locked = true, bool canStab = true,
    bool canBash = true, bool shield = false, Func<float, bool> stepping = null, float windUp = 0, List<(string, float)> times = null, Func<float, bool> guardMoving = null, Func<float, bool> open = null, bool goes = false, bool commit = true, Func<float, bool> down = null)
{
    var own = new Commitment { Recovery = 0.2f };
    var controls = new Controls();
    var seen = new List<string>();
    Swing swing = Swing.None;
    Attack current = Attack.None;
    float until = 0, guardSince = -1;
    for (int f = 0; f * Dt < seconds; f++)
    {
        float now = f * Dt;
        if (swing == Swing.Release && now >= until) swing = Swing.None;
        var p = player(now);
        own.See(swing, now);
        ControlOutput o = controls.Step(new ControlInput { Now = now, Locked = locked, Wanted = p.wanted, StabPressed = p.stab, CanStab = canStab, ParryHeld = p.parry, Swing = swing,
            OneSwing = goes, ButtonDown = down?.Invoke(now) == true, Commit = commit && windUp > 0, WindUp = windUp, WindUpStab = windUp, Frozen = commit && own.Frozen || open?.Invoke(now) == true, GuardMoving = guardMoving?.Invoke(now) == true,
            CanBash = canBash, Shield = shield, Stepping = stepping?.Invoke(now) == true, GuardUp = guardSince >= 0 && now - guardSince >= 0.1f });
        guardSince = !o.Guard ? -1 : guardSince < 0 ? now : guardSince;
        string what;
        if (o.Bash) what = o.Guard ? "bash" : "bash without a guard";
        else if (o.Guard) { what = "guard"; if (swing == Swing.Ready) swing = Swing.None; }
        else if (o.Attack != Attack.None && swing == Swing.None) { swing = Swing.Ready; current = o.Attack; what = "ready " + current; }
        else if (o.Attack == Attack.None && swing == Swing.Ready) { swing = Swing.Release; until = now + 0.4f; what = "release " + current; }
        else continue;
        if (o.Guard && o.Attack != Attack.None) what += " and attack";
        if (seen.Count == 0 || seen[seen.Count - 1] != what) { seen.Add(what); times?.Add((what, now)); }
    }
    return seen;
}
bool Between(float t, float a, float b) => t >= a && t < b;
bool At(float t, float a) => t >= a && t < a + Dt;
Same("locked: guard, swing left, guard", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.8f) ? Attack.Left : Attack.None, false, false))), "guard, ready Left, release Left, guard");
Same("not locked: no guard by itself", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.8f) ? Attack.Right : Attack.None, false, false), locked: false)), "ready Right, release Right");
Same("the engine's down attack becomes the top swing", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.8f) ? Attack.Stab : Attack.None, false, false))), "guard, ready Top, release Top, guard");
{
    var controls = new Controls();
    Check("a sprinter has no guard up", !controls.Step(new ControlInput { Now = 0, Locked = true, Sprinting = true }).Guard && controls.Step(new ControlInput { Now = 1, Locked = true }).Guard);
}
Same("wheel up stabs", string.Join(", ", Play(2, t => (Attack.None, At(t, 0.5f), false))), "guard, ready Stab, release Stab, guard");
Same("without a thrust it bashes from the guard", string.Join(", ", Play(2, t => (Attack.None, At(t, 0.5f), false), canStab: false)), "guard, bash, guard");
Same("not locked, the guard comes up for the bash and goes again", string.Join(", ", Play(2, t => (Attack.None, At(t, 0.5f), false), locked: false, canStab: false)), "guard, bash, guard");
Same("a bash asked for during a swing follows it", string.Join(", ", Play(2, t => (Between(t, 0.2f, 0.4f) ? Attack.Left : Attack.None, At(t, 0.6f), false), canStab: false)), "guard, ready Left, release Left, guard, bash, guard");
Same("nothing to stab or bash with: ignored", string.Join(", ", Play(2, t => (Attack.None, At(t, 0.5f), false), canStab: false, canBash: false)), "guard");
{
    var controls = new Controls();
    ControlOutput o = default;
    bool bashed = false;
    for (float t = 0; t < Tuning.BashTimeout + 0.1f; t += Dt)
    {
        o = controls.Step(new ControlInput { Now = t, StabPressed = t < Dt, CanBash = true });
        bashed |= o.Bash;
    }
    Check("a guard that never comes up: no kick by mistake, and the guard is let go", !bashed && !o.Guard && controls.Playing == Move.None);
}

// ---- Commitment ----
Console.WriteLine("Wind-up and recovery (after a hit / a miss) in seconds, skill 150:");
foreach (var (name, w) in new[] { ("dagger", dagger), ("sword", sword), ("longsword", longsword), ("spear", spear), ("axe", axe), ("hammer", hammer), ("great axe", greatAxe) })
    Console.WriteLine(name.PadRight(12) + string.Join("   ", new[] { false, true }.Select(stab => (stab ? "stab " : "swing ") + AttackSpeed.WindUp(w, stab, 150).ToString("0.00") + ", "
        + AttackSpeed.Recovery(w, stab).ToString("0.00") + " / " + (AttackSpeed.Recovery(w, stab) * Tuning.RecoverMiss).ToString("0.00"))));
Check("a dagger is quicker than a sword, a sword than a great axe", AttackSpeed.WindUp(dagger, false, 150) < AttackSpeed.WindUp(sword, false, 150) && AttackSpeed.WindUp(sword, false, 150) < AttackSpeed.WindUp(greatAxe, false, 150));
Check("a sword stabs quicker than it swings", AttackSpeed.WindUp(sword, true, 150) < AttackSpeed.WindUp(sword, false, 150));
Check("a missed spear stab leaves him open longest among stabs", AttackSpeed.Recovery(spear, true) > AttackSpeed.Recovery(sword, true) && AttackSpeed.Recovery(sword, true) > AttackSpeed.Recovery(dagger, true));
Check("no wind-up outlasts the time a stab may take to start", new[] { dagger, sword, longsword, spear, axe, hammer, greatAxe, mace }.All(w => AttackSpeed.WindUp(w, false, 0) < Tuning.StabTimeout - 0.05f && AttackSpeed.WindUp(w, true, 0) < Tuning.StabTimeout - 0.05f));
{
    var c = new Commitment { Recovery = 0.2f };
    c.See(Swing.Ready, 1f);
    Check("winding up he is still free to turn", c.Phase == Phase.WindUp && !c.Frozen);
    c.See(Swing.None, 1.1f);
    Check("... and to change his mind", c.Phase == Phase.Free);
    c.See(Swing.Ready, 2f); 
    Check("let go, he is frozen", c.See(Swing.Release, 2.3f) && c.Frozen && c.Phase == Phase.Release);
    c.See(Swing.None, 2.7f);
    Check("... and still when the swing is over", c.Phase == Phase.Recover && c.Frozen);
    c.See(Swing.Ready, 2.9f);
    Check("... for longer after a miss, even if the engine starts something new", c.Frozen);
    c.See(Swing.None, 2.7f + 0.2f * Tuning.RecoverMiss + 0.01f);
    Check("... and then free", !c.Frozen);
    c.See(Swing.Release, 4f); c.Landed(); c.See(Swing.None, 4.3f); c.See(Swing.None, 4.51f);
    Check("a hit is got over sooner", !c.Frozen);
    c.See(Swing.Release, 6f);
    c.See(Swing.Release, 6f + Tuning.ReleaseMost + 0.1f);
    Check("an engine that never ends a swing doesn't freeze him for good", !c.Frozen);
    c.See(Swing.Release, 6f + Tuning.ReleaseMost + 0.2f);
    Check("... nor again in the same swing", !c.Frozen);
    c.See(Swing.None, 9f); c.See(Swing.Release, 9.1f); c.See(Swing.None, 9.2f); c.See(Swing.None, 0f);
    Check("a new battle's clock starting at 0 frees him", !c.Frozen);
}
{
    // Swings in the stand-in engine last 0.4 s; with a miss he then recovers for 0.32 s.
    float When(List<(string What, float Time)> log, string what, int nth = 0) => log.Where(x => x.What == what).ElementAt(nth).Time;
    var log = new List<(string, float)>();
    Same("committed: a quick click still gives a whole attack", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.55f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, times: log)), "guard, ready Left, release Left, guard");
    float up = When(log, "release Left") - When(log, "ready Left"), back = When(log, "guard", 1) - When(log, "release Left");
    Check($"... after its wind-up ({up:0.00} s)", up >= 0.29f && up < 0.36f);
    Check($"... and the guard is back only after the recovery ({back:0.00} s)", back >= 0.4f + 0.2f * Tuning.RecoverMiss - 0.02f && back < 0.4f + 0.2f * Tuning.RecoverMiss + 0.1f);
    Same("with the game's way he can hold it as long as he likes", string.Join(", ", Play(3, t => (Between(t, 0.5f, 1.5f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f)), "guard, ready Left, release Left, guard");
    log.Clear();
    Play(2, t => (Attack.None, At(t, 0.5f), false), windUp: 0.3f, times: log);
    Check("wheel up: the stab has its wind-up too", When(log, "release Stab") - When(log, "ready Stab") >= 0.29f);
    Same("right mouse takes back an attack in its wind-up, even if the button was let go", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.55f) ? Attack.Left : Attack.None, false, Between(t, 0.65f, 0.7f)), windUp: 0.3f)), "guard, ready Left, guard");
    log.Clear();
    Same("... but not once it was let go", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.55f) ? Attack.Left : Attack.None, false, Between(t, 0.95f, 1.2f)), windUp: 0.3f, times: log)), "guard, ready Left, release Left, guard");
    Check("... nor does it bring the guard back sooner", When(log, "guard", 1) - When(log, "release Left") >= 0.7f);
    Same("a click near the end of the recovery is remembered", string.Join(", ", Play(3.2f, t => (Between(t, 0.5f, 0.55f) || Between(t, 1.4f, 1.42f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f)), "guard, ready Left, release Left, ready Left, release Left, guard");
    Same("an attack waits for the guard to arrive", string.Join(", ", Play(3, t => (Between(t, 0.5f, 0.52f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, guardMoving: t => t < 0.8f)), "guard, ready Left, release Left, guard");
    log.Clear();
    Play(3, t => (Between(t, 0.5f, 0.52f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, guardMoving: t => t < 0.8f, times: log);
    Check("... and starts then", When(log, "ready Left") >= 0.79f);
    Same("a missed parry: no guard for a moment, and it comes back", string.Join(", ", Play(2, t => (Attack.None, false, false), windUp: 0.3f, open: t => Between(t, 0.5f, 0.85f), times: null).Distinct()), "guard");
}

// ---- A swing goes by itself ----
{
    float When(List<(string What, float Time)> log, string what, int nth = 0) => log.Where(x => x.What == what).ElementAt(nth).Time;
    string All(List<string> seen) => string.Join(", ", seen);
    var log = new List<(string, float)>();
    foreach (bool foot in new[] { true, false })
    {
        string who = foot ? "on foot" : "mounted";
        log.Clear();
        Same(who + ": a held button gives one swing and no second one", All(Play(5, t => (Between(t, 0.5f, 4.5f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, commit: foot, times: log)), "guard, ready Left, release Left, guard");
        float held = When(log, "release Left") - When(log, "ready Left");
        log.Clear();
        Play(2, t => (Between(t, 0.5f, 0.52f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, commit: foot, times: log);
        float tapped = When(log, "release Left") - When(log, "ready Left");
        Check($"... it goes at the end of the wind-up, no sooner for letting go: {held:0.00} s held, {tapped:0.00} s tapped", held >= 0.29f && held < 0.36f && Math.Abs(held - tapped) < 0.02f);
        Same("... its side is fixed as the wind-up starts", All(Play(2, t => (Between(t, 0.5f, 0.6f) ? Attack.Left : Between(t, 0.6f, 1.2f) ? Attack.Right : Attack.None, false, false), windUp: 0.3f, goes: true, commit: foot)), "guard, ready Left, release Left, guard");
        Same("... right mouse takes it back, and the held button doesn't start it again", All(Play(3, t => (Between(t, 0.5f, 2.5f) ? Attack.Left : Attack.None, false, Between(t, 0.65f, 0.7f)), windUp: 0.3f, goes: true, commit: foot)), "guard, ready Left, guard");
        Same("... a second press gives a second swing", All(Play(4, t => (Between(t, 0.5f, 1f) || Between(t, 2f, 2.5f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, commit: foot)), "guard, ready Left, release Left, guard, ready Left, release Left, guard");
        Same("... a gap in what the game says about a held button is no new press", All(Play(4, t => (Between(t, 0.5f, 1f) || Between(t, 2f, 3f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, commit: foot, down: t => Between(t, 0.5f, 3f))), "guard, ready Left, release Left, guard");
        log.Clear();
        Play(2, t => (Attack.None, At(t, 0.5f), false), windUp: 0.3f, goes: true, commit: foot, times: log);
        Check("... a stab with the wheel has its wind-up", When(log, "release Stab") - When(log, "ready Stab") >= 0.29f);
    }
    Same("a held button waits for the guard and swings once", All(Play(3, t => (Between(t, 0.5f, 2.8f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, guardMoving: t => t < 0.8f)), "guard, ready Left, release Left, guard");
    Same("a quick step with a held button: one blow after it", All(Play(3, t => (Between(t, 0.6f, 2.8f) ? Attack.Left : Attack.None, false, false), windUp: 0.3f, goes: true, stepping: t => Between(t, 0.5f, 0.75f))), "guard, ready Stab, release Stab, guard");

    var c = new Controls();
    ControlInput In(float now, bool waits, Swing swing, bool stepHolds = false) => new ControlInput { Now = now, ByHand = true, Wanted = Attack.Left, ButtonDown = true, Unready = waits, GetsReady = waits, OneSwing = true, Commit = true, WindUp = 0.3f, Swing = swing, StepHolds = stepHolds };
    c.Step(In(1f, true, Swing.None));
    Check("pressed while he gets ready and held: the swing starts then", c.Step(In(1.3f, false, Swing.None)).Attack == Attack.Left && c.Step(In(1.32f, false, Swing.Ready)).LettingGo);
    Check("... it waits for the end of its step, not for the button", c.Step(In(1.7f, false, Swing.Ready, true)).Attack == Attack.Left && c.Step(In(1.75f, false, Swing.Ready)).Attack == Attack.None);
    c.Step(In(1.8f, false, Swing.Release));
    Check("... and no second one follows", c.Step(In(3f, false, Swing.None)).Attack == Attack.None);
    c = new Controls();
    c.Used();
    Check("a button still down from a hold starts no swing", c.Step(In(1f, false, Swing.None)).Attack == Attack.None);

    c = new Controls();
    ControlInput Resting(float now, bool rests, Swing swing, bool stab = false) { var i = In(now, false, swing); i.Rests = rests; i.StabPressed = stab; i.CanStab = true; if (stab) { i.Wanted = Attack.None; i.ButtonDown = false; } return i; }
    Check("after a swing taken back a held button begins the next only when he has rested", c.Step(Resting(1f, true, Swing.None)).Attack == Attack.None && c.Step(Resting(1.5f, true, Swing.None)).Attack == Attack.None && c.Step(Resting(1.6f, false, Swing.None)).Attack == Attack.Left);
    c = new Controls();
    Check("... a stab too", c.Step(Resting(1f, true, Swing.None, true)).Attack == Attack.None && c.Step(Resting(1.02f, false, Swing.None, true)).Attack == Attack.Stab);
    Check("a good soldier takes a swing back for a blow that comes more often than a beginner, nobody always", OneSwing.GivesWay(300f, 0.6f) && !OneSwing.GivesWay(0f, 0.6f) && OneSwing.GivesWay(0f, 0.1f) && !OneSwing.GivesWay(300f, 0.8f));
    var draws = new DrawTally();
    draws.Add(0.4f, 0.45f, 0); draws.Add(0.4f, 0.2f, 1); draws.Add(0.4f, 0.9f, 0);
    Check("the log counts a weapon held longer than planned", draws.Held == 1 && draws.ToString().Contains("3 wind-ups: 2 went, 1 taken back, 0 cut short") && draws.ToString().Contains("at worst by 0.50 s"));

    Check("a soldier begins when his man is in reach", OneSwing.Begins(1.5f, 1.6f, 0f, 0.45f, 0f, false) && !OneSwing.Begins(3f, 1.6f, 0f, 0.45f, 0f, false));
    Check("... or will be as it lands: by his step, or because they close in", OneSwing.Begins(2.5f, 1.6f, 0f, 0.45f, 1f, false) && OneSwing.Begins(3f, 1.6f, 2f, 0.45f, 0f, false));
    Check("... nobody waits for a man who walks away from him, if he is in reach now", OneSwing.Begins(1.5f, 1.6f, -3f, 0.45f, 0f, false));
    Check("a rider at 10 m/s begins about 10 m before his man, not at 20", OneSwing.Begins(10f, 1.7f, 10f, 0.45f, 0f, true) && !OneSwing.Begins(14f, 1.7f, 10f, 0.45f, 0f, true));

    Check("axes, maces and hammers have their harm at the end, swords, spears that only stab and daggers don't", OneSwing.HeadAtEnd(0.81f, 0.72f, 0.58f, true) && OneSwing.HeadAtEnd(0.8f, float.NaN, 0.6f, true)
        && !OneSwing.HeadAtEnd(1f, 0.15f, 0.38f, true) && !OneSwing.HeadAtEnd(1.8f, 1.6f, 0.3f, false) && !OneSwing.HeadAtEnd(0.5f, float.NaN, 0.3f, true));
    float axeEnds = StepIn.EndsAt(0.81f, true);
    Check($"an axe of 0.81 m ends its step at {axeEnds:0.00} m: its head lands from 1.35 m on, and it still reaches", axeEnds >= 1.40f && axeEnds <= StepIn.Reach(0.81f) - 0.05f);
    Check($"while he swings an axe of 0.85 m he walks no closer than {StepIn.KeepsOff(0.85f, true):0.00} m, inside the step's end; a sword doesn't care", StepIn.KeepsOff(0.85f, true) == 1.4f && StepIn.KeepsOff(0.85f, true) < StepIn.EndsAt(0.85f, true) && StepIn.KeepsOff(0.85f, false) == 0f);
    Check($"... a mace of 0.72 m steps to {StepIn.EndsAt(0.72f, true):0.00} m, one of 0.6 m to {StepIn.EndsAt(0.6f, true):0.00} m, as it is too short for more", StepIn.EndsAt(0.72f, true) >= 1.36f && StepIn.EndsAt(0.6f, true) <= StepIn.Reach(0.6f) - 0.04f);
    Check("... a man who comes on fast stops a little sooner, one who stands further off walks on", StepIn.Holds(1.5f, 2.6f, 0.85f, true) && !StepIn.Holds(1.7f, 2.6f, 0.85f, true) && !StepIn.Holds(1.5f, 0f, 0.85f, true) && StepIn.Holds(1.2f, 0f, 0.85f, true) && !StepIn.Holds(1.1f, 2f, 1f, false));
    Check($"to a man on the ground the step ends closer, as near as bodies allow: axe {StepIn.EndsAtDown(0.81f):0.00} m, sword {StepIn.EndsAtDown(1f):0.00} m, spear {StepIn.EndsAtDown(1.9f):0.00} m",
        StepIn.EndsAtDown(0.81f) == Tuning.BodiesEnemy && StepIn.EndsAtDown(1f) < StepIn.EndsAt(1f) && StepIn.EndsAtDown(1.9f) < StepIn.EndsAt(1.9f));
    Check("... from 1.7 m he steps in, although standing he would reach", StepIn.Length(1.7f, 0.81f, 0f, 1f, true, true, true) > 0.5f);
    Check("... a sword of that length as before", Math.Abs(StepIn.EndsAt(0.81f) - 0.9f * StepIn.Reach(0.81f)) < 0.001f);
    Check("... and nobody with a head steps for less than it is worth", StepIn.Length(axeEnds + 0.05f, 0.81f, 0f, 1f, true, true) == 0f && StepIn.Length(2.2f, 0.81f, 0f, 1f, true, true) > 0.7f);
}

// ---- Quick step ----
bool Stepping(float t) => Between(t, 0.5f, 0.75f);
string Chain(Func<float, (Attack, bool, bool)> player, bool canStab = true, bool shield = false) =>
    string.Join(", ", Play(2.5f, player, canStab: canStab, shield: shield, stepping: Stepping));
Same("step and attack with a sword: a stab", Chain(t => (Between(t, 0.6f, 0.65f) ? Attack.Left : Attack.None, false, false)), "guard, ready Stab, release Stab, guard");
Same("... with an axe: a top swing", Chain(t => (Between(t, 0.6f, 0.65f) ? Attack.Left : Attack.None, false, false), canStab: false), "guard, ready Top, release Top, guard");
Same("... with a shield: a bash", Chain(t => (Between(t, 0.6f, 0.65f) ? Attack.Left : Attack.None, false, false), shield: true), "guard, bash, guard");
Same("a button still held doesn't attack twice", Chain(t => (Between(t, 0.6f, 1.6f) ? Attack.Left : Attack.None, false, false)), "guard, ready Stab, release Stab, guard");
Same("wheel up during the step stabs after it", Chain(t => (Attack.None, At(t, 0.52f), false)), "guard, ready Stab, release Stab, guard");
Same("a parry during the step cancels the attack", Chain(t => (Between(t, 0.55f, 0.6f) ? Attack.Left : Attack.None, false, Between(t, 0.65f, 0.7f))), "guard");
{
    var controls = new Controls();
    Check("no guard during a step", !controls.Step(new ControlInput { Now = 0, Locked = true, Stepping = true }).Guard);
}
{
    Step.Direction(0, 0, out float x, out float y);
    Check("without a direction he steps back", x == 0 && y == -1);
    Step.Direction(1, 1, out x, out y);
    Check("diagonal steps are no longer than others", Math.Abs(x * x + y * y - 1) < 0.001f && x > 0 && y > 0);
    Step.Direction(float.NaN, 0, out x, out y);
    Check("a senseless direction counts as none", x == 0 && y == -1);
    Same("an open step", Step.Distance(5, 3, 0), Tuning.StepDistance);
    Same("a wall shortens it", Step.Distance(1, 5, 0), 1f);
    Same("no room, no step", Step.Distance(0.3f, 5, 0), 0f);
    Check("towards the target it ends at arm's length", Math.Abs(Step.Distance(5, 2.2f, 1) - (2.2f - Tuning.StepStandOff)) < 0.001f);
    Same("from further off, a step at him is shorter than others", Step.Distance(5, 4f, 1), Tuning.StepCloseDistance);
    Check("... and costs more", Step.Cost(1) > Step.Cost(0) && Step.Cost(-1) == Step.Cost(0));
    // From just outside a spear's reach (its length and an arm, 2.5 m) a sword (1.6 m) needs one step, a dagger (1.2 m) two.
    Check("one step brings a sword past a spear's point, but not a dagger", 2.6f - Step.Distance(5, 2.6f, 1) <= 1.6f && 2.6f - Step.Distance(5, 2.6f, 1) > 1.2f);
    Same("no step into a man right in front", Step.Distance(5, 1.3f, 1), 0f);
    Same("away from him there is always room", Step.Distance(5, 1.3f, -1), Tuning.StepDistance);
    foreach (int rate in new[] { 30, 60, 144 })
    {
        // Moves the way the game would: each tick a push, then a tick of movement.
        float dt = 1f / rate, went = 0, speed = 0, most = 0;
        for (int i = 0; i * dt < Tuning.StepTime; i++)
        {
            float push = Step.Acceleration(Step.SpeedAt(i * dt, 2), speed, dt);
            most = Math.Max(most, Math.Abs(push));
            speed += push * dt;
            went += speed * dt;
        }
        Check($"at {rate} frames a second a step goes {went:0.00} m", went > 1.6f && went < 2.2f && most <= Tuning.StepMostAcceleration);
    }
    Same("no push without time", Step.Acceleration(8, 0, 0), 0f);
    Same("no speed after the step", Step.SpeedAt(Tuning.StepTime, 2), 0f);
}

// ---- Moving the guard ----
Console.WriteLine("Seconds to move the guard to another side, skill 0 / 150 / 300, and how often a soldier turns a stab at 50 / 150 / 300:");
foreach (var g in guards.Where(g => g.Weapon.HasGuard))
    Console.WriteLine(g.Name.PadRight(16) + string.Join(" / ", new[] { 0, 150, 300 }.Select(k => GuardSpeed.Seconds(g.Weapon, k).ToString("0.00"))) + "   pace " + GuardSpeed.Pace(GuardSpeed.Seconds(g.Weapon, 150)).ToString("0.00")
        + (g.Weapon.Shield ? "   stops it" : "   " + string.Join(" / ", new[] { 50, 150, 300 }.Select(k => GuardSpeed.StabChance(g.Weapon, k).ToString("0%")))));
float Turns(string guard, float skill = 150, float fitness = 1) => GuardSpeed.Seconds(guards.First(x => x.Name == guard).Weapon, skill, fitness);
Check("a dagger moves quickest, then a longsword, a sword, an axe, a great axe, a shield",
    string.Join(",", new[] { "dagger", "longsword", "sword", "axe", "great axe", "shield" }.OrderBy(g => Turns(g))) == "dagger,longsword,sword,axe,great axe,shield");
Check("two hands turn the same weapon quicker", GuardSpeed.Seconds(new Weapon(1.5f, 1.01f, 0.38f, twoHanded: true), 150) < Turns("sword"));
Check("two daggers are quicker than one", Turns("two daggers") < Turns("dagger"));
Check("skill helps, wounds don't", Turns("sword", 300) < Turns("sword", 0) && Turns("sword", 150, 0.5f) > Turns("sword"));
Check("a man who can hardly fight still moves his guard", Turns("sword", 0, 0) < 1f);
Check("every guard moves in 0.1 to 0.6 s", guards.All(g => new[] { 0, 300 }.All(k => GuardSpeed.Seconds(g.Weapon, k) > 0.08f && GuardSpeed.Seconds(g.Weapon, k) < 0.6f)));
Check("an ordinary sword keeps about the game's own pace", Math.Abs(GuardSpeed.Pace(Turns("sword")) - 1f) < 0.05f);
Check("paces stay within limits", GuardSpeed.Pace(0) == 1f && GuardSpeed.Pace(0.01f) == Tuning.GuardPaceMost && GuardSpeed.Pace(9) == Tuning.GuardPaceLeast);
{
    const float Time = 0.4f;
    var move = GuardMove.Standing(Side.Left).Next(Side.Right, 10f, Time, true);
    Check("on the way it covers nothing", !move.Covers(10.01f) && !move.Covers(10.39f));
    Check("... and then the new side", move.Covers(10.41f) && move.To == Side.Right);
    Check("a parry may meet the blow from halfway", !move.Halfway(10.19f) && move.Halfway(10.21f));
    Check("a sweep turns a stab as it passes the middle", move.TurnsStab(10.2f, 0));
    Check("the stab comes too soon after it began", !move.TurnsStab(10.1f, 0) && move.SincePassing(10.1f) < 0);
    Check("the stab comes too late", !move.TurnsStab(10.3f, 0) && move.SincePassing(10.3f) > 0);
    Check("skill widens the window", move.TurnsStab(10.29f, 300) && !move.TurnsStab(10.29f, 0));
    Check("a guard that stands still never turns a stab", !GuardMove.Standing(Side.Down).TurnsStab(10f, 300) && !move.TurnsStab(12f, 300));
    Check("nor one that moved by itself", !GuardMove.Standing(Side.Left).Next(Side.Right, 10f, Time, false).TurnsStab(10.2f, 300));
    Check("nor one that was only raised", !GuardMove.Standing(Side.Left).Next(Side.None, 9f, Time, true).Next(Side.Down, 10f, Time, true).TurnsStab(10f + Time * Tuning.GuardRaise / 2, 300));
    Check("nothing covers while it is down", !GuardMove.Standing(Side.Left).Next(Side.None, 9f, Time, true).Covers(20f));
    Check("raising is quicker than crossing", GuardMove.Standing(Side.None).Next(Side.Up, 10f, Time, false).Covers(10f + Time * Tuning.GuardRaise + 0.001f));
    {
        var up = GuardMove.Standing(Side.Left).Next(Side.None, 9f, Time, false).Next(Side.Left, 10f, Time, false);
        float there = 10f + Time * Tuning.GuardRaise;
        Check("a shield covers once it is up", !up.IsUp(there - 0.01f) && up.IsUp(there + 0.01f));
        Check("... not sooner by turning meanwhile", !up.Next(Side.Right, 10.05f, Time, false).IsUp(there - 0.01f) && up.Next(Side.Right, 10.05f, Time, false).IsUp(there + 0.01f));
        Check("... and also while it turns", move.IsUp(10.01f) && !move.Covers(10.01f));
        Check("... not once it is lowered", !move.Next(Side.None, 11f, Time, false).IsUp(20f));
    }
    Check("asking for the same side again changes nothing", move.Next(Side.Right, 10.3f, Time, true).End == move.End);
    var back = move.Next(Side.Left, 10.45f, Time, true);
    Check("sweeping back at once stops nothing", !back.TurnsStab(10.65f, 300) && back.To == Side.Left);
    Check("... after a moment it does", move.Next(Side.Left, 10.55f, Time, true).TurnsStab(10.75f, 0));
    Check("turning round halfway isn't a sweep", !move.Next(Side.Left, 10.2f, Time, true).IsSweep);

    // Waving the weapon without looking must be a bad plan.
    var wave = GuardMove.Standing(Side.Left);
    int turned = 0, ticks = 0;
    for (float t = 0; t < 60; t += 1f / 60f, ticks++)
    {
        if (wave.Covers(t)) wave = wave.Next(wave.To == Side.Left ? Side.Right : Side.Left, t, 0.28f, true);
        if (wave.TurnsStab(t, 150)) turned++;
    }
    Check($"waving about turns {100 * turned / ticks}% of stabs, less than a third", turned * 3 < ticks);
}
{
    float Chance(string guard, float skill, float fitness = 1) => GuardSpeed.StabChance(guards.First(x => x.Name == guard).Weapon, skill, fitness);
    Check("soldiers: a recruit hardly ever turns a stab, a master every other one", Chance("sword", 0) < 0.08f && Chance("sword", 300) > 0.5f && Chance("sword", 300) < 0.7f);
    Check("... and never more than two in three", guards.All(g => GuardSpeed.StabChance(g.Weapon, 300) <= Tuning.StabChanceMost));
    Check("... a longsword turns more than a great axe", Chance("longsword", 150) > Chance("great axe", 150));
    Check("... nobody without a guard", Chance("reversed dagger", 300) == 0f);
    Check("... wounds count", Chance("sword", 150, 0.5f) < Chance("sword", 150));
    float sum = 0; int low = 0;
    for (int i = 0; i < 20000; i++) { float r = GuardSpeed.Roll(i % 300, i % 41, i * 0.0167f); sum += r; if (r < 0.25f) low++; if (r < 0 || r > 1) low += 100000; }
    Check($"the dice are fair: mean {sum / 20000:0.00}, a quarter below 0.25: {low / 200f:0}%", Math.Abs(sum / 20000 - 0.5f) < 0.02f && Math.Abs(low / 20000f - 0.25f) < 0.02f);
    Check("one attack, one roll", GuardSpeed.Roll(1, 2, 3.5f) == GuardSpeed.Roll(1, 2, 3.5f) && GuardSpeed.Roll(1, 2, 3.5f) != GuardSpeed.Roll(2, 1, 3.5f));
}

// ---- What a guard does to an attack ----
{
    Defence Met(bool thrust = false, bool shield = false, bool parried = false, bool chambered = false, float strain = 0.5f,
        bool covers = true, bool halfway = true, bool turns = false, bool turnRule = true, bool stabRule = true) =>
        Blocking.Meet(new Meeting { Thrust = thrust, Shield = shield, Parried = parried, Chambered = chambered, Strain = strain, Covers = covers, Halfway = halfway, TurnsStab = turns, TurnRule = turnRule, StabRule = stabRule });
    Same("a swing against a standing guard", Met(), Defence.Blocked);
    Same("a swing against a guard still on its way", Met(covers: false, halfway: false), Defence.Open);
    Same("... parried halfway", Met(covers: false, parried: true), Defence.Parried);
    Same("... parried too soon", Met(covers: false, halfway: false, parried: true), Defence.Open);
    Same("a stab against a standing guard goes past it", Met(thrust: true), Defence.Open);
    Same("... however weak the stab", Met(thrust: true, strain: 0.01f), Defence.Open);
    Same("... a parry click doesn't stop it either", Met(thrust: true, parried: true), Defence.Open);
    Same("... a sweep does", Met(thrust: true, turns: true, covers: false, halfway: false), Defence.Parried);
    Same("a sweep doesn't stop a swing", Met(turns: true, covers: false, halfway: false), Defence.Open);
    Same("a shield stops a stab", Met(thrust: true, shield: true), Defence.Blocked);
    Same("... not before it is up", Met(thrust: true, shield: true, covers: false, halfway: false), Defence.Open);
    Same("the same attack at the same moment meets anything", Met(thrust: true, chambered: true), Defence.Parried);
    Same("guard speed off: the guard is there at once", Met(covers: false, halfway: false, turnRule: false), Defence.Blocked);
    Same("stab rule off: a held guard stops a stab", Met(thrust: true, stabRule: false), Defence.Blocked);
    Same("too heavy a swing still beats the guard", Met(strain: 2f), Defence.Overpowered);
    Check("what goes past or through a guard reaches the body", Blocking.Passes(Defence.Open) && Blocking.Passes(Defence.Overpowered) && !Blocking.Passes(Defence.Blocked) && !Blocking.Passes(Defence.Parried));

    var hits = new HitLedger();
    hits.Record(1, 2, Defence.Open, Tuning.MostStrain, 10f);
    Check("an attack that went past the guard is known until it reaches the body", hits.TryGet(1, 2, 10.3f, out Defence how, out float strain) && how == Defence.Open && strain == Tuning.MostStrain);

    var click = new Parry();
    click.Press(1f);
    click.Cancel();
    Check("a click that becomes a sweep neither parries nor counts as missed", !click.Take(1.05f, 300) && !click.Missed(2f, 0));
}

// ---- Guard towards the locked enemy ----
{
    const float Time = 0.3f;
    // The older way, in which the guard may turn by itself.
    Choices.Guard = GuardTurns.ByItselfOrPlayer;
    var turn = new GuardTurn();
    Same("at first above, one of the three sides", turn.Side, Side.Up);
    turn.See(Side.Left, false, 1f, Time, false);
    Same("his left is my right", turn.Side, Side.Right);
    Check("... and it takes time to get there", !turn.Move.Covers(1.2f) && turn.Move.Covers(1.31f));
    turn.See(Side.None, false, 2f, Time, false);
    Same("stays there between attacks", turn.Side, Side.Right);
    turn.See(Side.Down, true, 2f, Time, false);
    Same("doesn't move for a stab", turn.Side, Side.Right);
    Same("... unless that rule is off", Follow(Side.Down, true), Side.Down);
    turn.See(Side.Up, true, 2f, Time, false);
    Same("nor for a stab from above", turn.Side, Side.Right);
    turn.See(Side.Up, false, 2f, Time, false);
    Same("but for a swing from above", turn.Side, Side.Up);
    Same("the other sides", string.Join(" ", new[] { Side.Up, Side.Down, Side.Left, Side.Right }.Select(GuardTurn.Against)), "Up Down Right Left");

    turn.See(Side.Right, false, 3f, Time, false);
    turn.See(Side.Down, true, 4f, Time, false);
    Check("sweeping goes to the other side", turn.Choose(Side.Left, 4f, Time, true) == GuardChoice.Swept && turn.Side == Side.Right);
    Same("... past the side that meets the stab", turn.ForEngine(4.05f, 150), Side.Down);
    Same("... which it holds until the window closes", turn.ForEngine(4.15f + GuardMove.Window(150) / 2 - 0.01f, 150), Side.Down);
    Same("... and then on", turn.ForEngine(4.25f, 150), Side.Right);
    Check("the stab is turned", turn.Move.TurnsStab(4.15f, 150));
    turn.See(Side.Right, false, 4.1f, Time, false);
    Same("a swing doesn't call it back halfway", turn.Side, Side.Right);
    Check("no second sweep during the first", turn.Choose(Side.Right, 4.2f, Time, true) == GuardChoice.None);
    turn.See(Side.Right, false, 5.1f, Time, false);
    Same("after it, it turns to swings again", turn.Side, Side.Left);
    turn.See(Side.Up, true, 6f, Time, false);
    turn.Choose(Side.Right, 6f, Time, true);
    {
        var steady = new GuardTurn { RunsItsCourse = true };
        steady.See(Side.Left, false, 1f, Time, false);
        steady.See(Side.Right, false, 1.1f, Time, false);
        Same("committed: a feint can't call the guard back halfway", steady.Side, Side.Right);
        steady.See(Side.Right, false, 1.4f, Time, false);
        Same("... once there, it follows again", steady.Side, Side.Left);
    }
    Same("a stab from above is met above", turn.ForEngine(6.1f, 150), Side.Up);

    turn.Hold(false, 7f, Time);
    Check("lowered for his own attack, it covers nothing and can't sweep", !turn.Move.Covers(7.5f) && turn.Choose(Side.Right, 7.5f, Time, true) == GuardChoice.None);
    Side kept = turn.Side;
    turn.Hold(true, 8f, Time);
    Check("it comes up on the same side, after a moment", turn.Move.To == kept && !turn.Move.Covers(8.1f) && turn.Move.Covers(8.2f));
    turn.Reset();
    Check("for the next enemy it starts above, ready", turn.Side == Side.Up && turn.Move.Covers(0f));
    Check("from above it sweeps the way he moves", turn.Choose(Side.Right, 9f, Time, true) == GuardChoice.Swept && turn.Side == Side.Right);

    Side Follow(Side attack, bool stabs) { var g = new GuardTurn(); g.See(Side.Left, false, 0f, Time, stabs); g.See(attack, true, 1f, Time, stabs); return g.Side; }
}
{
    // The engine as the test of 2026-12-25 showed it: it takes the side when the guard is raised, and keeps it while it is held.
    var sides = new[] { Side.Up, Side.Down, Side.Left, Side.Right };
    (float turned, float open) Turned(Side from, Side to, int rate, float needs, bool letGo = true)
    {
        var hold = new GuardHold();
        Side shown = Side.None;
        float down = 9f, open = 0f, step = 1f / rate;
        for (int i = 0; i < 3 * rate; i++)
        {
            float now = i * step;
            Side side = now < 1f ? from : to;
            bool held = hold.Ask(true, side, shown, now) || !letGo;
            if (!held) { down += step; if (now >= 1f) open += step; if (down >= needs) shown = Side.None; }
            else { if (shown == Side.None) shown = side; down = 0f; }
            if (now >= 1f && shown == to) return (now - 1f, open);
        }
        return (float.PositiveInfinity, open);
    }
    foreach (Side to in sides)
    {
        var others = sides.Where(s => s != to).ToArray();
        Check($"a held guard never turns to {to} by asking alone", others.All(from => float.IsPositiveInfinity(Turned(from, to, 60, 0f, letGo: false).turned)));
        Check($"let go for a moment, it turns to {to} from every side", others.All(from => new[] { 30, 60, 165 }.All(rate => Turned(from, to, rate, 0f).turned < 0.08f)));
        Check($"... also when the engine needs longer", others.All(from => new[] { 30, 60, 165 }.All(rate => Turned(from, to, rate, 0.1f).turned < 0.8f)));
    }
    {
        var hold = new GuardHold();
        bool still = true;
        for (float t = 0; t < 3; t += 0.01f) still &= hold.Ask(true, Side.Up, t < 0.1f ? Side.None : Side.Up, t);
        Check("a guard on the right side is never let go", still);
        Check("nor through a hit, when it shows none", hold.Ask(true, Side.Up, Side.None, 3.1f));
        Check("but it is when the side changed during the hit", !hold.Ask(true, Side.Left, Side.None, 3.2f) && hold.Ask(true, Side.Left, Side.None, 3.25f));
        hold.Ask(false, Side.Left, Side.Left, 4f);
        Check("after his own attack it comes up at once, on the new side", hold.Ask(true, Side.Right, Side.None, 4.1f));
    }
    foreach (Side attack in sides)
    {
        var g = new GuardTurn();
        g.See(attack == Side.Left ? Side.Right : Side.Left, false, 0f, 0f, true);
        g.See(attack, false, 1f, 0f, true);
        Same($"a swing from {attack} is met on its side", g.ForEngine(1f, 0), attack == Side.Left ? Side.Right : attack == Side.Right ? Side.Left : attack);
    }
    {
        GuardTurn Facing(Side attack, bool stab = false) { var g = new GuardTurn(); g.See(attack, stab, 0f, 0f, false); return g; }
        foreach (Side side in new[] { Side.Left, Side.Right, Side.Up })
        {
            var g = Facing(side == Side.Up ? Side.Left : Side.Up);
            Check($"by hand to {side} during his swing", g.Choose(side, 0.1f, 0f, true) == GuardChoice.Moved && g.Side == side && g.ForEngine(0.1f, 0) == side);
            g.See(side == Side.Up ? Side.Right : Side.Up, false, 0.9f, 0f, false);
            Same("... it stays a second, whatever he does", g.Side, side);
            g.KeepChoice(1f);
            g.See(side == Side.Up ? Side.Right : Side.Up, false, 1.9f, 0f, false);
            Same("... longer while right mouse is held", g.Side, side);
            g.See(side == Side.Up ? Side.Right : Side.Up, false, 2.1f, 0f, false);
            Same("... then it turns by itself again", g.Side, side == Side.Up ? Side.Left : Side.Up);
        }
        Check("mouse to where it is already: it stays there", Facing(Side.Up).Choose(Side.Up, 0.1f, 0f, false) == GuardChoice.Moved);

        Choices.Guard = GuardTurns.Player;
        var alone = Facing(Side.Left);
        Same("player only: it doesn't turn by itself", alone.Side, Side.Up);
        Check("... but where he moves it, and stays", alone.Choose(Side.Right, 1f, 0f, false) == GuardChoice.Moved && alone.Side == Side.Right);
        alone.See(Side.Up, false, 9f, 0f, false);
        Same("... for good", alone.Side, Side.Right);
        Check("... and he still sweeps stabs", Facing(Side.Down, true).Choose(Side.Left, 1f, 0.3f, true) == GuardChoice.Swept);

        Choices.Guard = GuardTurns.ByItself;
        Check("automatic only: the mouse doesn't move it", Facing(Side.Left).Choose(Side.Up, 1f, 0f, true) == GuardChoice.None);
        Check("... but still sweeps stabs", Facing(Side.Down, true).Choose(Side.Left, 1f, 0.3f, true) == GuardChoice.Swept);
        Choices.Guard = GuardTurns.ByItselfOrPlayer;

        var three = new GuardTurn();
        bool never = true;
        for (int i = 0; i < 400; i++)
        {
            float now = i * 0.1f;
            three.See(sides[i * 7 % 4], sides[i * 7 % 4] == Side.Down, now, 0f, false);
            if (i % 11 == 0) three.Choose(sides[i % 3 == 1 ? 0 : i % 3 == 0 ? 2 : 3], now, 0f, false);
            never &= three.ForEngine(now, 0) != Side.Down;
        }
        Check("with the rule for stabs on, the guard never rests below", never);
        var before = new GuardTurn();
        before.See(Side.Down, true, 0f, 0f, true);
        Same("below that test level it meets a stab below, as the game does", before.Side, Side.Down);
        before.See(Side.None, false, 1f, 0f, true);
        Same("... and goes back up", before.Side, Side.Up);

        var steady = new GuardTurn { RunsItsCourse = true };
        steady.See(Side.Left, false, 1f, 0.3f, false);
        Check("committed: a new side only once it has arrived", steady.Choose(Side.Up, 1.1f, 0.3f, true) == GuardChoice.None && steady.Choose(Side.Up, 1.4f, 0.3f, true) == GuardChoice.Moved
            && !steady.Move.Covers(1.5f) && steady.Move.Covers(1.71f));
        Check("moving it against a swing is no sweep", !steady.Move.TurnsStab(1.55f, 300));

        var press = new Parry();
        press.Press(1f); press.Forgive();
        Check("a click that moves the guard can still parry", press.Take(1.05f, 0));
        press.Press(3f); press.Forgive();
        Check("... and is no missed parry", !press.Missed(4f, 0) && !press.Take(4f, 0));
        press.Press(5f);
        Check("the next click counts as always", press.Missed(6f, 0));
    }

    int Flicks(Func<float, float> speed, int rate, float seconds = 0.5f) // speed in units per second
    {
        var flick = new Flick();
        int n = 0;
        for (float t = 0; t < seconds; t += 1f / rate) { Side s = flick.Update(speed(t) / rate, 0f, 1f / rate, Side.Up); n += s == Side.Right ? 1 : s == Side.Left ? -1 : 0; }
        return n;
    }
    /// Seconds until it counts, for a movement of so many units a second; NaN: never.
    float Counts(float across, float up, Side kept, int rate = 144)
    {
        var flick = new Flick();
        for (int i = 1; i <= rate / 5; i++) if (flick.Update(across / rate, up / rate, 1f / rate, kept) != Side.None) return i / (float)rate;
        return float.NaN;
    }
    float flickedBefore = 25f / 6000f;
    Check($"a clear flick (6,000 units a second, as in his logs) changes the side after {Counts(6000f, 0f, Side.Left) * 1000f:0} ms, before 0.16.5 after about {flickedBefore * 1000f:0}", Counts(6000f, 0f, Side.Left) <= 0.015f);
    Check("a small movement (300 a second) confirms his side and doesn't change it", !float.IsNaN(Counts(300f, 0f, Side.Right)) && float.IsNaN(Counts(300f, 0f, Side.Left)));
    Check("... between two sides the last one stays, clearly to one it counts", float.IsNaN(Counts(3000f, 2700f, Side.Left)) && !float.IsNaN(Counts(3000f, 1500f, Side.Left)) && !float.IsNaN(Counts(1000f, 3000f, Side.Left)));
    var turning = new Flick();
    Check("... from one side straight on to another both count", turning.Update(100f, 0f, 0.01f, Side.Up) == Side.Right && turning.Update(0f, 300f, 0.01f, Side.Right) == Side.Up);

    var swingSide = new SwingSide();
    swingSide.See(Attack.Left, false, 1f);
    swingSide.See(Attack.Right, false, 1.1f);
    Check("a swing keeps its side when the mouse only trembled", swingSide.Of(Attack.Right) == Attack.Left);
    swingSide.See(Attack.Right, true, 1.2f);
    Check("... a clear movement changes it at once", swingSide.Of(Attack.Right) == Attack.Right);
    swingSide.See(Attack.Right, false, 1.3f); swingSide.See(Attack.Top, false, 1.6f);
    Check("... and trembling long after it doesn't", swingSide.Of(Attack.Top) == Attack.Right);
    var mute = new SwingSide();
    mute.See(Attack.None, false, 1f);
    bool firstSide = mute.Of(Attack.Left) == Attack.Left;
    mute.Begun(); mute.See(Attack.None, false, 2f);
    bool stayed = mute.Of(Attack.Right) == Attack.Left;
    mute.See(Attack.None, true, 3f); mute.See(Attack.None, false, 4f);
    Check("... also when the game tells the side only with the button down", firstSide && stayed && mute.OnlyWhenPressed && mute.Of(Attack.Right) == Attack.Right);

    foreach (int rate in new[] { 30, 60, 144 })
    {
        Same($"at {rate} frames a second: a quick movement right is one flick", Flicks(t => t < 0.1f ? 1500 : 0, rate), 1);
        Same("... left", Flicks(t => t < 0.1f ? -1500 : 0, rate), -1);
        Same("... slow drifting is none", Flicks(t => 100, rate, 3f), 0);
        Same("... two movements are two", Flicks(t => t < 0.1f || Between(t, 0.5f, 0.6f) ? 1500 : 0, rate, 1f), 2);
        Same("... one long pull is one", Flicks(t => 1500, rate), 1);
    }
}
Same("a stab asked for during a swing follows it", string.Join(", ", Play(2, t => (Between(t, 0.2f, 0.4f) ? Attack.Left : Attack.None, At(t, 0.6f), false))), "guard, ready Left, release Left, ready Stab, release Stab, guard");
Same("parry cancels a readied swing", string.Join(", ", Play(2, t => (Between(t, 0.5f, 0.8f) ? Attack.Left : Attack.None, false, t >= 0.7f))), "guard, ready Left, guard");
{
    // An engine that never readies the stab must not leave the player stuck without a guard.
    var controls = new Controls();
    ControlOutput o = default;
    for (float t = 0; t < Tuning.StabTimeout + 0.1f; t += Dt)
        o = controls.Step(new ControlInput { Now = t, Locked = true, StabPressed = t < Dt, CanStab = true });
    Check("a stab that never starts gives the guard back", o.Guard && controls.Playing == Move.None);
}

// ---- Push ----
PushResult Run(float speed, bool sprint, float mine, float his, PushSide side, bool braced, out bool stumble) =>
    Push.Settle(Push.Ratio(speed, 95, mine, 95, his, side, braced), sprint, out stumble);
Same("walking into someone", Run(1.8f, false, 100, 100, PushSide.Front, false, out _), PushResult.Nothing);
Same("running into someone", Run(4.5f, false, 100, 100, PushSide.Front, false, out _), PushResult.Nudge);
Same("running into his back", Run(4.5f, false, 100, 100, PushSide.Back, false, out _), PushResult.Stagger);
Same("sprinting into an equal", Run(6f, true, 100, 100, PushSide.Front, false, out bool s1), PushResult.Stagger);
Check("... without stumbling", !s1);
Same("sprinting into his back", Run(6f, true, 100, 100, PushSide.Back, false, out _), PushResult.KnockDown);
Same("an athlete sprinting into a clumsy man", Run(6f, true, 250, 50, PushSide.Front, false, out _), PushResult.KnockDown);
Same("a clumsy man sprinting into a braced athlete", Run(6f, true, 50, 250, PushSide.Front, true, out bool s2), PushResult.Nudge);
Check("... stumbles himself", s2);
Same("sprinting at a man who points his weapon", Push.Settle(Push.Ratio(6f, 95, 100, 95, 100, PushSide.Front, false, true), true, out bool s3), PushResult.Nudge);
Check("... and stumbling on it", s3);
Same("... from behind it doesn't help him", Push.Settle(Push.Ratio(6f, 95, 100, 95, 100, PushSide.Back, false, true), true, out _), PushResult.KnockDown);
Check("which side a push hits", Push.SideOf(-1f) == PushSide.Front && Push.SideOf(1f) == PushSide.Back && Push.SideOf(0f) == PushSide.Side);
Same("Damage makes him fall", Push.Carry(PushResult.KnockDown, () => true), PushResult.KnockDown);
Same("Damage says he can't fall now", Push.Carry(PushResult.KnockDown, () => false), PushResult.Stagger);
Same("without Damage he staggers", Push.Carry(PushResult.KnockDown, null), PushResult.Stagger);
Same("a nudge never asks Damage", Push.Carry(PushResult.Nudge, () => throw new Exception("asked")), PushResult.Nudge);
Same("moving away does nothing", Run(-2f, false, 100, 100, PushSide.Front, false, out _), PushResult.Nothing);

ExhaustionTests.Run(Check);
GrappleTests.Run(Check);
BurstTests.Run(Check);
Choices.Guard = GuardTurns.Player;
BlockTests.Run(Check);
ReadyTests.Run(Check);
ShortBlockTests.Run(Check);
FightTests.Run(Check);
ContestTests.Run(Check);
AimTests.Run(Check);
DisplayTests.Run(Check);
DisplayTests.Rising(Check);
RiderDragTests.Run(Check);

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
