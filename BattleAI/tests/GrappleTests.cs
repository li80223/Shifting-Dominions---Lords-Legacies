using System;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void GrappleTests()
    {
        const float dagger = 0.54f, sword = 1.01f, spear = 1.79f;
        Grip G(float own, float his, Func<Grip, Grip> change = null)
        {
            var g = new Grip { Gap = 0.9f, GrabM = 1.2f, OwnLength = own, HisLength = his, ThrowOdds = 0.3f, HisArmour = 0.2f, Skill = 0.4f, HisSkill = 0.4f, Fitness = 1 };
            return change == null ? g : change(g);
        }
        Console.WriteLine("31. Weapons in a hold: one rule for all of them");
        var lengths = Enumerable.Range(0, 40).Select(i => 0.3f + i * 0.05f).ToArray();
        Check(lengths.Zip(lengths.Skip(1)).All(p => Grappling.Disarm(p.First) <= Grappling.Disarm(p.Second) && Grappling.UpClose(p.First) >= Grappling.UpClose(p.Second)), "the longer the weapon, the easier it is lost and the less it does");
        Check(Grappling.Disarm(dagger) == 0 && Grappling.UpClose(dagger) == 1 && Math.Abs(Grappling.UpClose(1) - 0.2f) < 1e-5 && Grappling.UpClose(spear) == 0, "a dagger is never wrenched away and does all its harm, a sword a fifth, a spear none");
        Check(Grappling.Next(G(sword, sword)) == HoldMove.Attack && Grappling.Next(G(dagger, spear)) == HoldMove.Attack, "sword and dagger both strike at the face");
        Check(Grappling.Next(G(spear, sword)) == HoldMove.PushOff && Grappling.Next(G(1.3f, sword, g => { g.HisSkill = 1; return g; })) == HoldMove.PushOff, "a spearman gets away, and so does a long sword held by a master");
        Choices.HoldAttacks = HoldArms.Always; Check(Grappling.Next(G(spear, sword)) == HoldMove.Attack, "option: everyone strikes, whatever he holds"); Choices.HoldAttacks = HoldArms.WhenWorthIt;
        Check(Grappling.Next(G(sword, spear, g => { g.HeStrikes = true; return g; })) == HoldMove.Defend && Grappling.Next(G(sword, spear, g => { g.HeStrikes = true; g.Skill = 0.1f; return g; })) == HoldMove.Attack, "a skilled man waits to catch a long weapon that strikes at him");
        Check(Grappling.Next(G(sword, sword, g => { g.OtherFoes = 1; g.Seizer = true; return g; })) == HoldMove.LetGo && Grappling.Next(G(sword, sword, g => { g.OtherFoes = 1; return g; })) == HoldMove.PushOff, "when another enemy comes, the one who took hold lets go; the other must push");
        Check(Grappling.Worth(G(spear, sword, g => { g.ThrowOdds = 0.6f; return g; })) < Grappling.Worth(G(sword, sword, g => { g.ThrowOdds = 0.6f; return g; })), "a man with a long weapon has more to lose by taking hold");
        bool legal = true;
        foreach (float a in lengths) foreach (float b in lengths) for (int bits = 0; bits < 32; bits++)
            legal &= Grappling.Next(G(a, b, g => { g.Seizer = (bits & 1) != 0; g.HeStrikes = (bits & 2) != 0; g.OtherFoes = bits >> 2 & 1; g.Winded = (bits & 8) != 0; g.Friends = bits >> 4 & 1; return g; })) != HoldMove.LetGo || (bits & 1) != 0;
        Check(legal, "the man who is held never tries to let go");

        Check(Tuning.ParriesToDisarm == 2 && Math.Abs(Grappling.Caught(1) - 0.49f) < 1e-5 && Grappling.Caught(0) < Grappling.Caught(1), "one parry never takes a weapon: two in a row are rarer than one");
        Check(Grappling.KeepsStriking(0) && Grappling.KeepsStriking(1) && !Grappling.KeepsStriking(5), "between two blows the enemy still counts as striking, long after them he doesn't");

        Console.WriteLine("32. Without a weapon");
        Check(Disarmed.Choose(true, true, 1, 1) == EmptyHanded.DrawSideArm && Disarmed.Choose(false, true, 0.5f, 9) == EmptyHanded.FightOn, "a side arm comes first; without one, a held man fights on with his hands");
        Check(Disarmed.Choose(false, false, 1, 5) == EmptyHanded.PickUp && Disarmed.Choose(false, false, 1, 2) == EmptyHanded.BehindFriends && Disarmed.Choose(false, false, 20, 50) == EmptyHanded.BehindFriends, "he picks up a weapon only when he has time, else goes behind his friends");
    }
}
