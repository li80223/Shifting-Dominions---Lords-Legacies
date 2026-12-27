// The short, timed block with a weapon, close quarters, who counts as an attacker, and how often a soldier's block works.
using System;
using OverhaulCombat;

static class ShortBlockTests
{
    static readonly Weapon Sword = new Weapon(1.50f, 1.01f, 0.38f), Dagger = new Weapon(0.45f, 0.40f, 0.30f), Spear = new Weapon(1.60f, 1.90f, 0.45f, twoHanded: true), Great = new Weapon(3.00f, 1.30f, 0.62f, twoHanded: true),
        Shield = new Weapon(4f, 0.6f, 0.4f, shield: true);

    static bool Near(float a, float b, float by = 0.002f) => Math.Abs(a - b) <= by;

    public static void Run(Action<string, bool> check)
    {
        var wear = new GuardWear();
        var row = new BlockRow(wear);
        check("a block with a sword costs about 6 breath", row.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out float cost) && Near(cost, Choices.BlockCosts));
        ShortBlock b = row.At(10f);
        var edge = new ShortBlock(Side.Left, 10f, 0.1f, 0.1f, 0.3f, 0.2f);
        check("room: a block that was over for 0.04 s, or up 0.04 s too late, only just stops the blow", edge.Nearly(10.44f, 1f, 0.05f) && edge.Nearly(10.06f, 1f, 0.05f) && !edge.Nearly(10.48f, 1f, 0.05f) && !edge.Nearly(10.02f, 1f, 0.05f));
        check("... close by it is over sooner, and the room begins there", edge.Nearly(10.24f, 0.4f, 0.05f) && !edge.Nearly(10.3f, 0.4f, 0.05f));
        check("... never for one that is there, or given up, or without the setting", !edge.Nearly(10.2f, 1f, 0.05f) && !edge.GiveUp(10.44f).Nearly(10.44f, 1f, 0.05f) && !edge.Nearly(10.44f, 1f, 0f));
        check("... and it is no parry", !edge.Parries(10.06f) && !edge.Parries(10.44f));
        var whole = new BlockRow(new GuardWear()); whole.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out _);
        var just = new BlockRow(new GuardWear()); just.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out _);
        check("... he gets no breath back for it", whole.Stopped(0.3f, 10.2f) > 0f && just.Stopped(0.3f, 10.2f, true) == 0f);
        float easy = FirstBlow.Rests(0.3f, false, false), hard = FirstBlow.Rests(Tuning.GuardLimit, false, false);
        check($"initiative: a parry gives most ({FirstBlow.Rests(0.3f, false, true):0.00} s), an easy block {easy:0.00}, one that only just holds {hard:0.00}", FirstBlow.Rests(0.3f, false, true) > easy && easy > hard && hard >= 0.3f && FirstBlow.Rests(0.3f, true, false) == hard);
        var firstBlow = new FirstBlow();
        firstBlow.Stopped(1, 2, easy, false, 10f);
        check("... the blocker has it, the other rests, and nobody else is concerned", firstBlow.Of(2, 10.1f).Has && firstBlow.Of(2, 10.1f).Opponent == 1 && !firstBlow.Of(1, 10.1f).Has && firstBlow.Of(3, 10.1f) == null && firstBlow.Of(1, 11f) == null);
        firstBlow.Lost(2, false);
        check("... whoever is struck loses it, and then nobody rests for it", firstBlow.Of(2, 10.1f) == null && firstBlow.Of(1, 10.1f) == null);
        firstBlow.Stopped(1, 2, easy, false, 10f); firstBlow.Lost(1, false);
        check("... being struck doesn't free the man whose blow was stopped", !firstBlow.Of(1, 10.1f).Has);
        foreach (float s in new[] { 0f, 100f, 200f, 300f })
        {
            // Both with this skill: the blocker's answer against the other's next blow, both from the contact.
            float draw = AttackSpeed.WindUp(Sword, false, s), answer = FirstBlow.After(s, 0f) + draw, next = FirstBlow.Rests(0.5f, false, false) + draw;
            check($"... skill {s}: a soldier who strikes back lets go {next - answer:0.00} s before the other can", next - answer > 0.15f);
        }
        check("why a block stopped nothing", ShortBlock.Why(null, 1f) == "no block" && ShortBlock.Why(edge, 10.05f).Contains("yet") && ShortBlock.Why(edge, 10.45f).Contains("already") && ShortBlock.Why(edge, 10.3f).Contains("close"));
        check("it isn't there at once, then counts for a third of a second, and is over by itself", !b.Covers(10f) && b.Covers(b.Up) && Near(b.Ends - b.Up, 0.35f, 0.01f) && !b.Covers(b.Ends + 0.01f) && b.Up - 10f > 0.05f && b.Up - 10f < 0.2f);
        check("its first part is the parry", b.Parries(b.Up + 0.05f) && !b.Parries(b.Up + 0.25f) && b.Covers(b.Up + 0.25f));
        check("... and he can't block again at once", !row.Press(Side.Left, Sword, 150f, 1f, 0f, b.Ends + 0.05f, out _) && !row.Free(b.FreeAt - 0.01f) && row.Free(b.FreeAt + 0.01f));
        check("the next without a rest costs more and counts for less", row.Press(Side.Up, Sword, 150f, 1f, 0f, b.FreeAt + 0.01f, out float second) && second > cost * 1.1f && row.At(b.FreeAt + 0.02f) is ShortBlock c && c.Ends - c.Up < (b.Ends - b.Up) * 0.95f);

        float first = 0f, last = 0f, paid = 0f, now = 100f;
        row = new BlockRow(new GuardWear());
        for (int i = 0; i < 6; i++)
        {
            row.Press(Side.Left, Sword, 150f, 1f, 0f, now, out float each);
            ShortBlock one = row.At(now);
            if (i == 0) first = one.Ends - one.Up;
            last = one.Ends - one.Up;
            paid += each;
            now = one.FreeAt + 0.001f;
        }
        check("pressing six times in a row is far dearer and hardly covers him", paid > 6f * Choices.BlockCosts * 1.4f && last < first * 0.5f);
        row.Press(Side.Left, Sword, 150f, 1f, 0f, now + 10f, out float rested);
        check("... and a rest puts that right", Near(rested, Choices.BlockCosts) && Near(row.At(now + 10f).Ends - row.At(now + 10f).Up, first));
        check("pressing alone never breaks his guard", !new Func<bool>(() => { var w = new GuardWear(); for (int i = 0; i < 20; i++) w.Pressed(1f); return w.Broken(1f) || w.At(1f) >= 1f; })());

        row = new BlockRow(new GuardWear());
        row.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out _);
        check("the mouse just after the press turns it once, and it comes up anew", row.Turn(Side.Up, 10.05f) && row.At(10.05f).Side == Side.Up && row.At(10.05f).Up > 10.1f && !row.Turn(Side.Right, 10.08f));
        check("one block meets one blow", row.Take() && !row.Take());
        float up = row.At(10.06f).Up;
        float back = row.Stopped(0.3f, up + 0.2f);
        check("what it stops easily gives breath back, and frees him sooner", back > 0f && back < Choices.BlockCosts && row.Free(up + 0.2f + Choices.BlockRecovers * 0.6f));
        row = new BlockRow(new GuardWear());
        row.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out _);
        row.Parried(row.At(10f).Up + 0.03f);
        check("after a parry he can act at once", row.Free(10.3f));
        row = new BlockRow(new GuardWear());
        row.Press(Side.Left, Sword, 150f, 1f, 0f, 10f, out _);
        float free = row.At(10f).FreeAt;
        row.GiveUp(10.2f);
        check("beginning a blow ends the block but not the wait for the next", !row.At(10.21f).Shows(10.21f) && !row.Free(10.3f) && row.Block.FreeAt == free);
        check("a heavy weapon blocks more slowly and needs longer after it", BlockRow.Rises(Great, 150f) > BlockRow.Rises(Sword, 150f) * 1.2f && BlockRow.Recovers(Great, 150f) > BlockRow.Recovers(Sword, 150f));
        check("an exhausted man's block is shorter", BlockRow.Counts(0f, Exhaustion.Timing(1f)) < BlockRow.Counts(0f, 1f) * 0.9f);

        check("up close is 1.2 m, and past 1.4 m nothing changes", CloseQuarters.Near(1.15f) == 1f && CloseQuarters.Near(1.19f) == 1f && CloseQuarters.Near(1.3f) > 0.4f && CloseQuarters.Near(1.3f) < 0.6f && CloseQuarters.Near(1.41f) == 0f && CloseQuarters.Near(float.MaxValue) == 0f);
        check("a sword's block mostly fails there, a dagger's doesn't, a shield doesn't care", Near(CloseQuarters.Block(Sword, 1.2f), Choices.CloseBlocks) && CloseQuarters.Block(Dagger, 1.2f) == 1f && CloseQuarters.Block(Shield, 1.2f) == 1f && CloseQuarters.Block(Sword, 1.7f) == 1f);
        check("a spear is drawn back more slowly there, a dagger faster, and outside both are as usual", CloseQuarters.Draw(Spear, false, 1.2f) > 1.4f && CloseQuarters.Draw(Dagger, true, 1.2f) < 0.8f && CloseQuarters.Draw(Spear, true, 2f) == 1f && CloseQuarters.Draw(Dagger, true, 2f) == 1f);
        check("with a sword a stab is the quicker blow there", CloseQuarters.Draw(Sword, true, 1.2f) < CloseQuarters.Draw(Sword, false, 1.2f));
        check("a spear also comes back more slowly there, a sword as usual, a dagger sooner", CloseQuarters.Recovery(Spear, true, 1.15f) > 1.3f && CloseQuarters.Recovery(Sword, false, 1.15f) < 1.1f && CloseQuarters.Recovery(Dagger, true, 1.15f) < 0.8f);

        check("a man who watches from the ring doesn't count as an attacker", !Foes.Counts(4f, 1f, false, false) && !Foes.Counts(2.5f, 1f, false, false) && !Foes.Counts(4f, 1f, false, true));
        check("... one who could reach does, and one who means it and is near", Foes.Counts(1.8f, 1f, false, false) && Foes.Counts(2.5f, 1f, false, true));
        check("... and one in mid-swing always", Foes.Counts(4f, 1f, true, false));

        Console.WriteLine("---- a soldier's block, sword against sword, rested, he watches the blow from its beginning");
        float[] works = new float[4], two = new float[4];
        for (int i = 0; i < 4; i++)
        {
            float s = i * 100f;
            works[i] = Works(s, 1, 0f, out float parried);
            two[i] = Works(s, 2, 0f, out _);
            Console.WriteLine($"INFO skill {s,3}: stopped or parried {works[i]:P0}, of these a parry {parried / works[i]:P0} | two attackers {two[i]:P0} | exhausted {Works(s, 1, 1f, out _):P0} | against a stab {Works(s, 1, 0f, out _, true):P0}");
        }
        check("a beginner stops less than half, a master most", works[0] > 0.25f && works[0] < 0.5f && works[3] > 0.7f && works[3] < 0.95f && works[1] > works[0] && works[2] > works[1]);
        check("two attackers are harder for everyone", two[0] < works[0] && two[3] < works[3]);
        check("a stab is harder than a swing", Works(300f, 1, 0f, out _, true) < works[3] && Works(0f, 1, 0f, out _, true) < works[0]);
        check("... and every step in skill helps against it", Works(100f, 1, 0f, out _, true) > Works(0f, 1, 0f, out _, true) + 0.03f && Works(200f, 1, 0f, out _, true) > Works(100f, 1, 0f, out _, true) + 0.03f && Works(300f, 1, 0f, out _, true) > Works(200f, 1, 0f, out _, true) + 0.03f);
    }

    /// <summary>He sees the draw for 0.42 s, then the blow lands after 0.38 s.</summary>
    public static float Works(float skill, int foes, float tired, out float parried, bool stab = false)
    {
        var random = new Random(7);
        float R() => (float)random.NextDouble();
        int stopped = 0, parries = 0;
        const int Many = 20000;
        for (int n = 0; n < Many; n++)
        {
            var eyes = new SoldierEyes();
            var row = new BlockRow(new GuardWear());
            float how = R(), which = R(), lands = 10f + 0.42f + Tuning.BlowArrives;
            float begins = SoldierTiming.Begins(lands, Sword, skill, Exhaustion.GuardSpeed(tired), 0f, tired, foes, R(), R(), stab);
            for (float t = 10f; t <= lands; t += 0.02f)
            {
                eyes.See(1, stab ? Side.Down : Side.Left, stab, skill, tired, foes, how, which, t);
                if (t < begins || row.Block != null || !eyes.Alert(t)) continue;
                row.Press(!stab ? eyes.Side : which < SoldierEyes.Right(skill, tired, foes) ? Side.Left : Side.Up, Sword, skill, Exhaustion.GuardSpeed(tired), tired, t, out _);
            }
            ShortBlock b = row.At(lands);
            if (b == null || !b.Covers(lands)) continue;
            bool side = stab ? b.Side == Side.Left : b.Side == GuardTurn.Against(Side.Left), parry = b.Parries(lands, stab ? Choices.BlockStabs : 1f);
            if (!side || stab && !parry) continue;
            stopped++;
            if (parry) parries++;
        }
        parried = parries / (float)Many;
        return stopped / (float)Many;
    }
}
