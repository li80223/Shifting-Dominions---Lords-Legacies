using System;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void VolleyTests()
    {
        Console.WriteLine("28. The odds of a shot, against the tables in Combat's design");
        var table = new (float Skill, float M20, float M50, float M100, float Block)[] { (30, .37f, .09f, .02f, .19f), (100, .61f, .21f, .06f, .30f), (200, .88f, .45f, .18f, .44f), (300, .98f, .66f, .34f, .49f) };
        Check(table.All(t => Math.Abs(Odds.Man(Missile.Bow, t.Skill, 20) - t.M20) < .04 && Math.Abs(Odds.Man(Missile.Bow, t.Skill, 50) - t.M50) < .04 && Math.Abs(Odds.Man(Missile.Bow, t.Skill, 100) - t.M100) < .04), "one arrow at one man, at 20, 50 and 100 m");
        Check(table.All(t => Math.Abs(Odds.Block(Missile.Bow, t.Skill, 100) - t.Block) < .04), "one arrow into a dense block at 100 m");
        Check(Odds.HalfAt(Missile.Crossbow, 30) > Odds.HalfAt(Missile.Bow, 30) && Odds.HalfAt(Missile.Crossbow, 300) < Odds.HalfAt(Missile.Bow, 300), "the crossbow is better in unskilled hands, the bow in skilled ones");

        Console.WriteLine("29. When to shoot");
        Aim A(float gap, Func<Aim, Aim> change = null) { var a = new Aim { Kind = Missile.Bow, Skill = 100, Training = 0.45f, Discipline = 0.5f, Ammunition = 1, ReloadSeconds = 3, Gap = gap, Dense = true }; return change == null ? a : change(a); }
        (Fire Fire, Because Why) Does(Aim a) { Fire f = Volleys.Choose(a, out Because w); return (f, w); }
        Check(Does(A(90)) == (Fire.Volley, Because.Clear), "a trained unit shoots volleys at a block");
        Check(Does(A(90, a => { a.Dense = false; return a; })).Why == Because.TooFar && Does(A(35, a => { a.Dense = false; return a; })).Fire == Fire.AtWill, "at loose men it waits until they are near, then each man picks his own");
        Check(Does(A(250)).Why == Because.TooFar && Does(A(250, a => { a.Training = 0.05f; a.Discipline = 0.25f; return a; })).Fire == Fire.AtWill, "raw men open far too early, and at will");
        Check(Does(A(90, a => { a.Discipline = 0.3f; return a; })).Fire == Fire.AtWill, "without discipline there are no volleys");
        Check(Does(A(90, a => { a.ToldToHold = true; return a; })).Why == Because.NotOrdered && Does(A(90, a => { a.ToldToHold = true; a.Discipline = 0.3f; return a; })).Fire != Fire.Hold, "told to hold, trained men do, raw men don't");
        Check(Does(A(20, a => { a.ToldToHold = true; a.ComesAt = 3; return a; })).Fire == Fire.AtWill, "nobody holds his fire when the enemy is upon him");
        Check(Does(A(40, a => { a.ComesAt = 14; a.ReloadSeconds = 5; return a; })).Fire == Fire.AtWill, "against fast riders there is no time for a volley");
        float Far(float shields, float ammo) => Enumerable.Range(3, 97).Select(i => i * 5f).Where(g => Does(A(g, a => { a.Shields = shields; a.Ammunition = ammo; return a; })).Fire != Fire.Hold).DefaultIfEmpty(0).Max();
        Console.WriteLine($"      a tier 4 unit shoots at a block from {Far(0, 1)} m, behind shields from {Far(1, 1)} m, with half its arrows from {Far(0, 0.5f)} m");
        Check(Far(1, 1) < Far(0, 1) && Far(0, 0.5f) < Far(0, 1), "shields and an emptier quiver make it wait for a shorter shot");

        Check(new[] { 1f, 0.6f, 0.3f }.All(am => Volleys.ShootsFrom(A(0, a => { a.Dense = false; a.Ammunition = am; return a; })) is float m && Does(A(m, a => { a.Dense = false; a.Ammunition = am; return a; })).Fire != Fire.Hold), "where it goes to shoot, it does shoot");

        Console.WriteLine("30. Arrows and friends");
        Check(Does(A(60, a => { a.Ammunition = 0; return a; })).Why == Because.NoAmmunition && Does(A(40, a => { a.Ammunition = 0.1f; return a; })).Why == Because.SavingTheLast && Does(A(40, a => { a.Ammunition = 0.1f; a.ComesAt = 3; return a; })).Fire != Fire.Hold, "the last arrows are kept for those who come");
        Check(Does(A(60, a => { a.FriendsThere = 0.5f; return a; })).Why == Because.FriendsInTheWay, "they don't shoot into a fight with friends in it");
        Check(Does(A(12, a => { a.FriendsThere = 0.3f; a.Skill = 280; return a; })).Fire != Fire.Hold, "masters close by do, because they hit their man");
        Check(Volleys.FriendRisk(A(60, a => { a.FriendsThere = 0.5f; return a; })) > Volleys.FriendRisk(A(20, a => { a.FriendsThere = 0.5f; return a; })), "the farther, the more friends are hit");
        Check(Does(A(40, a => { a.FriendsBetween = true; return a; })).Why == Because.FriendsInTheWay && Does(A(80, a => { a.FriendsBetween = true; return a; })).Fire != Fire.Hold, "over the heads of friends only from far enough");
        Choices.Ruthless = true; Check(Does(A(30, a => { a.FriendsThere = 0.5f; return a; })).Fire != Fire.Hold, "option: a ruthless commander accepts it"); Choices.Ruthless = false;
        Check(Volleys.Ranks(A(60, a => { a.Kind = Missile.Crossbow; a.ReloadSeconds = 9; return a; }), 4) == 3 && Volleys.Ranks(A(60, a => { a.ReloadSeconds = 9; a.Training = 0.1f; return a; }), 4) == 1, "drilled crossbowmen shoot by ranks");
        Check(Volleys.Frightens(2, 30) && !Volleys.Frightens(1, 30), "a volley that hits enough at once frightens");
    }
}
