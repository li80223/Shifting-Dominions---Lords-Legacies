using System;
using OverhaulCombat;

static class DisplayTests
{
    public static void Run(Action<string, bool> check)
    {
        var skips = new Skips();
        bool first = skips.Failed("a part", 7), second = skips.Failed("a part", 7);
        check("errors: written down once, and he isn't left out at once", first && !second && !skips.LeavesOut("a part", 7));
        skips.Failed("a part", 7);
        check("... after three he is, and nobody else", skips.LeavesOut("a part", 7) && !skips.LeavesOut("a part", 8) && !skips.LeavesOut("another part", 7) && !skips.GivesUp("a part") && skips.ToString().Contains("3 times, over 1 man"));
        for (int i = 0; i < 40; i++) skips.Failed("the pace", -1);
        check("... a part that never works stops, the others don't", skips.GivesUp("the pace") && !skips.GivesUp("a part"));
        skips.Clear();
        check("... a new battle forgets it", !skips.LeavesOut("a part", 7) && !skips.GivesUp("the pace") && skips.ToString() == "");

        // There at 10.1, parries until 10.2, counts until 10.4.
        var left = new ShortBlock(Side.Left, 10f, 0.1f, 0.1f, 0.3f, 0.2f);
        BlockWord Word(Defence ours, float now, bool right = true, bool stab = false, bool broke = false, ShortBlock block = null, bool brief = true, bool covers = false) =>
            Display.Of(ours, broke, brief, block, 1f, stab, right, covers, now);

        check("display: a good block says so", Word(Defence.Parried, 10.15f, block: left) == BlockWord.Parried && Word(Defence.Blocked, 10.3f, block: left) == BlockWord.Blocked);
        check("... pressed too late, it wasn't there yet", Word(Defence.Open, 10.05f, block: left) == BlockWord.Late);
        check("... pressed too early, it was over", Word(Defence.Open, 10.45f, block: left) == BlockWord.Early);
        check("... in time but on the wrong side", Word(Defence.Open, 10.2f, right: false, block: left) == BlockWord.WrongSide);
        check("... timing comes before the side, for the side of a block that isn't there says nothing", Word(Defence.Open, 10.05f, right: false, block: left) == BlockWord.Late);
        check("... a stab wants the block sideways", Word(Defence.Open, 10.11f, stab: true, block: new ShortBlock(Side.Up, 10f, 0.1f, 0.1f, 0.3f, 0.2f)) == BlockWord.WrongSide);
        check("... a broken guard", Word(Defence.Overpowered, 10.2f, broke: true, block: left) == BlockWord.Broken);
        check("... nothing for a man who didn't try", Word(Defence.Open, 10f) == BlockWord.None && Word(Defence.Open, 10f, block: left.GiveUp(10f)) == BlockWord.None);
        check("... a shield on the wrong side", Word(Defence.Open, 10f, right: false, brief: false, covers: true) == BlockWord.WrongSide && Word(Defence.Open, 10f, right: false, brief: false) == BlockWord.None);
        bool words = true;
        foreach (BlockWord word in (BlockWord[])Enum.GetValues(typeof(BlockWord))) words &= (Display.Say(word) != "") == (word != BlockWord.None);
        check("... every one of them has words", words);

        check("keys: names as one reads them", Display.KeyName("LeftMouseButton") == "Left mouse" && Display.KeyName("Space") == "Space" && Display.KeyName("LeftShift") == "Left shift"
            && Display.KeyName("D4") == "4" && Display.KeyName("C") == "C" && Display.KeyName("F10") == "F10" && Display.KeyName("Invalid") == "" && Display.KeyName(null) == "");

        var open = new OpenMark();
        check("open: the mark runs from full to nothing", open.Left(float.NegativeInfinity, 1f) == 0f && Near(open.Left(3f, 2f), 1f) && Near(open.Left(3f, 2.5f), 0.5f) && open.Left(3f, 3f) == 0f);
        check("... begins again when more is added", Near(open.Left(5f, 4f), 1f) && Near(open.Left(6f, 4.5f), 1f));
        check("... a tiny opening isn't shown", new OpenMark().Left(2.2f, 2f) == 0f);
        var again = new OpenMark(); again.Left(100f, 99f);
        check("... and a new battle doesn't remember the last", Near(again.Left(2f, 1f), 1f));

        var fade = new Fade();
        float alpha = 1f;
        for (int i = 0; i < 40; i++) alpha = fade.Update(1f, 0.1f);
        check("a full bar fades, and comes back at once", Near(alpha, Display.Faded) && fade.Update(0.9f, 0.01f) == 1f);

        var ground = new GroundLine();
        check("ground: nothing to say while he stands", ground.Say(false, false, 1f) == "" && ground.Say(false, true, 1.1f) == "");
        ground.Fell(2f, 2f);
        check("... thrown: the time that is left", ground.Say(true, true, 2.8f) == "Down: 1.2 s");
        check("... Damage frees him while the game still plays it: he can't move yet", ground.Say(false, true, 4f) == "Getting up" && ground.Say(false, true, 4.5f) == "Getting up");
        check("... then he can, and it says so for a moment", ground.Say(false, false, 5f) == "You can move" && ground.Say(false, false, 5.5f) == "You can move" && ground.Say(false, false, 7f) == "");
        check("... a fall by a blow has no time that we know", ground.Say(true, true, 8f) == "Down");
        ground.Say(false, true, 9f);
        check("... and it never waits forever for the game", ground.Say(false, true, 9f + Display.RisesMost) == "You can move");
        check("... a new battle begins at nothing", ground.Say(false, false, 0.5f) == "");
    }

    public static void Rising(Action<string, bool> check)
    {
        var state = new GroundState { Down = true, MayAct = true, Seconds = 2.4f };
        var line = new GroundLine();
        check("ground: Damage's own time, and the key", line.Say(state, true, "Space", 1f) == "Down: 2.4 s   Space: get up now" && line.Say(state, true, "", 1.1f) == "Down: 2.4 s");
        state.MayAct = false; state.Rising = true; state.Seconds = 0.6f;
        check("... getting up: until he can act", line.Say(state, true, "Space", 2f) == "Getting up: 0.6 s");
        check("... then he can move", line.Say(default, false, "Space", 2.7f) == "You can move");
        check("... helpless: no key and no false hope", new GroundLine().Say(new GroundState { Down = true, Helpless = true, Seconds = 1f }, true, "Space", 1f) == "Down, you can't get up");

        var lies = new GroundState { Down = true, MayAct = true, Seconds = 2.4f };
        bool Gets(float athletics, float breath, bool threatened, float roll, float after, GroundState s)
        {
            var mind = new RiseMind();
            mind.Wants(s, athletics, breath, threatened, roll, 10f);
            return mind.Wants(s, athletics, breath, threatened, 0f, 10f + after);
        }
        check("a soldier gets up early, a good one sooner", Gets(300f, 1f, false, 0.5f, 0.25f, lies) && !Gets(30f, 1f, false, 0.3f, 0.25f, lies) && Gets(30f, 1f, false, 0.3f, 0.7f, lies));
        check("... a clumsy one often stays, and one roll decides it for this fall", !Gets(30f, 1f, false, 0.9f, 1f, lies) && Gets(300f, 1f, false, 0.9f, 1f, lies));
        check("... not while someone strikes at him, not without breath, not for the last moment", !Gets(300f, 1f, true, 0f, 1f, lies) && !Gets(300f, 0.2f, false, 0f, 1f, lies)
            && !Gets(300f, 1f, false, 0f, 1f, new GroundState { Down = true, MayAct = true, Seconds = 0.3f }));
        check("... and never when Damage says he can't", !Gets(300f, 1f, false, 0f, 1f, new GroundState { Down = true, Seconds = 2f }) && !Gets(300f, 1f, false, 0f, 1f, new GroundState { Down = true, Rising = true, MayAct = true, Seconds = 2f }));
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;
}
