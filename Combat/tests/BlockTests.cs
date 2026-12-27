// Our own block: which side a guard is on, who may be wrong about it, and what the engine's opinion is worth.
using System;
using System.Linq;
using OverhaulCombat;

static class BlockTests
{
    static readonly Side[] Sides = { Side.Left, Side.Right, Side.Up };

    /// <summary>One soldier, sword in hand, guard down at first. Each enemy strikes once: he pulls back, lets go, and the blow arrives.</summary>
    /// <param name="seen">Seconds from the first sight of the blow to its arrival.</param>
    static float Share(float skill, float tired, int enemies, float seen, int fights = 4000, bool feint = false)
    {
        var random = new Random(7);
        float R() => (float)random.NextDouble();
        var sword = new Weapon(1.50f, 1.01f, 0.38f);
        float moves = GuardSpeed.Seconds(sword, skill, Exhaustion.GuardSpeed(tired));
        int stopped = 0, blows = 0;
        for (int f = 0; f < fights; f++)
        {
            var eyes = new SoldierEyes();
            var guard = GuardMove.Standing(Side.Up).Next(Side.None, 0f, 0f, false);
            var side = new Side[enemies]; var begins = new float[enemies]; var how = new float[enemies]; var which = new float[enemies]; var done = new bool[enemies];
            for (int e = 0; e < enemies; e++) { side[e] = Sides[random.Next(3)]; begins[e] = 1f + (e == 0 ? 0f : R() * seen); how[e] = R(); which[e] = R(); }
            for (float t = 1f; t < 1f + 2f * seen + 0.1f; t += 0.02f)
            {
                int next = -1;
                for (int e = 0; e < enemies; e++) if (!done[e] && t >= begins[e] && (next < 0 || begins[e] < begins[next])) next = e;
                if (next >= 0)
                {
                    if (feint && t >= begins[next] + 0.2f && t < begins[next] + 0.22f) { side[next] = Sides[(Array.IndexOf(Sides, side[next]) + 1) % 3]; which[next] = R(); }
                    eyes.See(next, side[next], false, skill, tired, enemies, how[next], which[next], t);
                }
                guard = guard.Next(eyes.Alert(t) ? eyes.Side : Side.None, t, moves, false);
                for (int e = 0; e < enemies; e++)
                {
                    if (done[e] || t < begins[e] + seen) continue;
                    done[e] = true; blows++;
                    var m = new Meeting { SideRule = true, TurnRule = true, StabRule = true, Facing = 1f, Strain = 0.8f, Covers = guard.Covers(t), Halfway = guard.Halfway(t), RightSide = guard.To == GuardTurn.Against(side[e]) };
                    if (Blocking.Meet(m) == Defence.Blocked) stopped++;
                }
            }
        }
        return (float)stopped / blows;
    }

    public static void Run(Action<string, bool> check)
    {
        Console.WriteLine("---- our own block");
        Meeting Blow(Action<Meeting[]> change = null)
        {
            var m = new[] { new Meeting { SideRule = true, TurnRule = true, StabRule = true, RightSide = true, Covers = true, Halfway = true, Facing = 1f, Strain = 0.5f } };
            change?.Invoke(m);
            return m[0];
        }
        Defence Met(Action<Meeting[]> change = null) => Blocking.Meet(Blow(change));
        string Why(Action<Meeting[]> change) { Blocking.Meet(Blow(change), out string why); return why; }
        check("the right side blocks", Met() == Defence.Blocked && Why(null) == "");
        check("a wrong side doesn't, and we say why", Met(m => m[0].RightSide = false) == Defence.Open && Why(m => m[0].RightSide = false) == "wrong side");
        check("a parry on the wrong side turns nothing", Met(m => { m[0].RightSide = false; m[0].Parried = true; }) == Defence.Open);
        check("a parry on the right side does", Met(m => m[0].Parried = true) == Defence.Parried);
        check("... also when the guard is only half there", Met(m => { m[0].Parried = true; m[0].Covers = false; }) == Defence.Parried);
        check("a guard still on its way stops nothing", Met(m => m[0].Covers = m[0].Halfway = false) == Defence.Open);
        check("nobody guards while he strikes or is struck", Met(m => m[0].Helpless = true) == Defence.Open);
        check("... but the same blow at the same moment still meets it", Met(m => m[0].Helpless = m[0].Chambered = true) == Defence.Parried);
        check("nor against a blow from behind", Met(m => m[0].Facing = -0.5f) == Defence.Open && Met(m => m[0].Facing = 0.5f) == Defence.Blocked);
        check("a broken guard stops nothing, but a parry still does", Why(m => m[0].Broken = true) == "it was broken" && Met(m => m[0].Broken = m[0].Parried = true) == Defence.Parried);
        check("the weapon table still counts", Met(m => m[0].Strain = 1.9f) == Defence.Overpowered);
        check("a stab goes past a held weapon on any side", Met(m => m[0].Thrust = true) == Defence.Open && Why(m => m[0].Thrust = true).Contains("stab"));
        check("... and is swept aside in time, whatever side", Met(m => { m[0].Thrust = m[0].TurnsStab = true; m[0].RightSide = false; }) == Defence.Parried);
        check("riders: without the side rule the engine's word counts", Met(m => { m[0].SideRule = m[0].RightSide = false; m[0].Facing = -1f; }) == Defence.Blocked);

        Defence Shield(ShieldCover cover, bool right, float facing, bool thrust = false, float strain = 0.5f)
        {
            ShieldCover before = Choices.Shield;
            Choices.Shield = cover;
            try { return Met(m => { m[0].Shield = true; m[0].RightSide = right; m[0].Facing = facing; m[0].Thrust = thrust; m[0].Strain = strain; }); }
            finally { Choices.Shield = before; }
        }
        check("a shield stops its own side from almost anywhere in front", Shield(ShieldCover.Ahead, true, 0.1f) == Defence.Blocked);
        check("... another side only from straight ahead", Shield(ShieldCover.Ahead, false, 1f) == Defence.Blocked && Shield(ShieldCover.Ahead, false, 0.5f) == Defence.Open);
        check("... where it is strained twice as much", Shield(ShieldCover.Ahead, false, 1f, strain: 0.9f) == Defence.Overpowered && Shield(ShieldCover.Ahead, true, 1f, strain: 0.9f) == Defence.Blocked);
        check("... and stabs from the front on any side", Shield(ShieldCover.Ahead, false, 0.5f, thrust: true) == Defence.Blocked && Shield(ShieldCover.Ahead, false, -0.5f, thrust: true) == Defence.Open);
        check("the two other settings: like a weapon, or the whole front", Shield(ShieldCover.OwnSide, false, 1f) == Defence.Open && Shield(ShieldCover.Front, false, 0.1f, strain: 0.9f) == Defence.Blocked);

        // ---- The player's hand ----
        check("our own block is on", Choices.Block == BlockBy.Ours);
        ControlOutput Hand(bool locked, bool held) => new Controls().Step(new ControlInput { Now = 1f, ByHand = true, Locked = locked, ParryHeld = held });
        check("the guard is up while right mouse is held, locked on or not, and never by itself", Hand(true, true).Guard && Hand(false, true).Guard && !Hand(true, false).Guard && !Hand(false, false).Guard);
        {
            var turn = new GuardTurn { RunsItsCourse = true };
            turn.Hold(true, 0f, 0.3f);
            turn.Choose(Side.Left, 1f, 0.3f, true);
            bool still = true;
            for (int i = 0; i < 300; i++) { float t = 2f + i * 0.02f; turn.See(Sides[i / 30 % 3], false, t, 0.3f, false); turn.Hold(i % 100 < 60, t, 0.3f); still &= turn.Side == Side.Left; }
            check("no swing turns it: it stays where he put it, also when let go and raised again", still);
        }

        // ---- Soldiers ----
        {
            var eyes = new SoldierEyes();
            eyes.See(1, Side.Left, false, 150, 0, 1, 0.5f, 0f, 1f);
            bool early = eyes.Alert(1.1f);
            eyes.See(1, Side.Left, false, 150, 0, 1, 0.5f, 0f, 1.2f); eyes.See(1, Side.Left, false, 150, 0, 1, 0.5f, 0f, 1.45f);
            check("a soldier needs time, then guards the side it comes from", !early && eyes.Alert(1.45f) && eyes.Side == Side.Right);
            eyes.See(1, Side.Up, false, 150, 0, 1, 0.5f, 0f, 1.5f);
            check("changed under his eyes, he stays on the old side at first", eyes.Side == Side.Right && eyes.Alert(1.5f));
            eyes.See(1, Side.Up, false, 150, 0, 1, 0.5f, 0f, 1.8f); eyes.See(1, Side.Up, false, 150, 0, 1, 0.5f, 0f, 2f);
            check("... and follows later", eyes.Side == Side.Up);
            check("the guard comes down when nothing threatens", !eyes.Alert(3f));
            eyes.See(2, Side.Left, false, 0, 0, 1, 0f, 0.99f, 5f); eyes.See(2, Side.Left, false, 0, 0, 1, 0f, 0.99f, 5.33f);
            Side wrong = eyes.Side;
            for (float t = 5.35f; t < 6f; t += 0.02f) eyes.See(2, Side.Left, false, 0, 0, 1, 0f, 0.99f, t);
            check("a wrong guess is noticed too late for a quick blow", wrong != Side.Right && eyes.Side == Side.Right);
            eyes.See(3, Side.Down, true, 300, 0, 1, 0f, 0f, 8f); eyes.See(3, Side.Down, true, 300, 0, 1, 0f, 0f, 8.3f);
            check("a stab moves his guard to no side", eyes.SeesStab(8.3f) && eyes.Side == Side.Right);
        }
        check("skill sees more, exhaustion and company less", SoldierEyes.Right(300, 0, 1) > SoldierEyes.Right(0, 0, 1) + 0.3f && SoldierEyes.Right(150, 1, 1) < SoldierEyes.Right(150, 0, 1) - 0.1f
            && SoldierEyes.Right(150, 0, 2) < SoldierEyes.Right(150, 0, 1) - 0.1f && SoldierEyes.Right(300, 0, 1) < 0.95f);
        check("a feint costs him time", SoldierEyes.Reaction(150, 0, 1, true, 0.5f) > SoldierEyes.Reaction(150, 0, 1, false, 0.5f) * 1.1f);

        Console.WriteLine("INFO swings a soldier blocks (sword against sword, guard down at first, no parries): skill | one enemy, usual blow 0.80 s | quick 0.65 s | side changed after 0.2 s | exhausted | two enemies");
        float last = 0f; bool rises = true, fewer = true, never = true;
        foreach (int skill in new[] { 0, 50, 100, 150, 200, 250, 300 })
        {
            float one = Share(skill, 0, 1, 0.8f), quick = Share(skill, 0, 1, 0.65f), fooled = Share(skill, 0, 1, 0.8f, feint: true), worn = Share(skill, 1, 1, 0.8f), two = Share(skill, 0, 2, 0.8f);
            Console.WriteLine($"INFO {skill,4} | {one:P0} | {quick:P0} | {fooled:P0} | {worn:P0} | {two:P0}");
            rises &= one >= last - 0.01f; last = one;
            fewer &= quick <= one + 0.01f && two < one && worn < one && fooled < one;
            never &= one < 0.95f;
        }
        check("more skill blocks more; a quick blow, a feint, exhaustion and a second enemy each less", rises && fewer);
        check("nobody blocks everything, and a beginner blocks something", never && Share(0, 0, 1, 0.8f) > 0.1f);

        var sprints = new SprintCount();
        bool may = sprints.Add("", 1f) && !sprints.Add("test level below 5", 2f) && !sprints.Add("test level below 5", 139f) && !sprints.Add("just struck", 140f);
        check("refused sprints are counted by reason, with their time, in one line", may && sprints.ToString() == "soldiers' sprints asked for: 4; refused, just struck: 1 (140 to 140 s); refused, test level below 5: 2 (2 to 139 s)");

        var count = new BlockCount();
        bool same = !count.Add(true, Defence.Blocked, "") && !count.Add(false, Defence.Open, "wrong side");
        check("disagreements with the engine are counted with their reason", same && count.Add(true, Defence.Open, "wrong side") && count.Add(false, Defence.Blocked, "")
            && count.ToString().Contains("agreed on 2") && count.ToString().Contains("block made a hit (wrong side): 1") && count.ToString().Contains("hit made a block: 1"));
        count.Clear();
        check("... and a battle without any says nothing", count.ToString() == "");
    }
}
