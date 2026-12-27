using System;
using System.Linq;
using OverhaulAftermath.Rules;

static partial class Program
{
    static void FateTests()
    {
        Func<float> low = () => 0f, high = () => 0.99f;
        Console.WriteLine("8. What a hero takes home from a battle");
        InjuryKind? Of(Wounds? w, bool felled = true, bool played = true, bool player = false, Func<float> roll = null) => BattleInjuries.Lasting(felled, w, played, player, roll ?? low);
        Check(Of(Wounds.WeakArm | Wounds.Internal, felled: false) == null, "whoever walks away heals with his health");
        Check(Of(Wounds.WeakArm | Wounds.Internal | Wounds.Unconscious) == InjuryKind.Internal, "of several wounds only the worst stays");
        Check(Of(Wounds.WeakLeg | Wounds.Bleeding) == InjuryKind.Leg && Of(Wounds.WeakArm) == InjuryKind.Arm, "a wounded limb stays");
        Check(Of(Wounds.WeakLeg | Wounds.WeakArm, roll: low) == InjuryKind.Arm && Of(Wounds.WeakLeg | Wounds.WeakArm, roll: high) == InjuryKind.Leg, "of two limbs, one by chance");
        Check(Of(Wounds.Unconscious | Wounds.KnockedDown) == null && Of(Wounds.Bleeding | Wounds.Unconscious) == null, "a knock on the head or an open wound alone doesn't");
        Check(Of(null, roll: high) == null && Of(null, roll: low) != null, "without Damage it is a matter of chance");
        var random = new Random(5);
        int hurt = Enumerable.Range(0, 20000).Count(_ => Of(null, roll: () => (float)random.NextDouble()) != null);
        Check(Math.Abs(hurt / 20000f - 0.5f) < 0.02f, "half of the time");
        Check(Of(Wounds.Internal, played: false) == null && With(new Choices { InjuriesInSimulatedBattles = true }, () => Of(Wounds.Internal, played: false)) != null, "simulated battles only count when chosen");
        Check(With(new Choices { PlayerKeepsInjuries = false }, () => Of(Wounds.Internal, player: true) == null && Of(Wounds.Internal) != null), "the player can be spared alone");
        Check(With(new Choices { HeroesKeepInjuries = false }, () => Of(Wounds.Internal, player: true) != null && Of(Wounds.Internal) == null), "and so can the others");

        Console.WriteLine("9. What becomes of the wounded after a battle");
        var men = new WoundedMen(100, 50);
        Check(AfterBattle.Settle(men, 200, BattleEnd.Won).Lost == 0 && men.Total == 100, "the winner keeps them all");
        Check(AfterBattle.Settle(men, 200, BattleEnd.Retreated).Lost == 0 && men.Total == 100, "an orderly retreat with enough healthy men brings everyone home");
        men = new WoundedMen(100, 50);
        Fate fate = AfterBattle.Settle(men, 40, BattleEnd.Retreated);
        Check(fate.CapturedSerious + fate.Scattered == 30 && men.Total == 70 && Near(men.Serious, 20) && fate.CapturedLight == 0, "40 healthy men carry 20 of 50, the other 30 stay behind, and the lightly wounded walk");
        Check(fate.CapturedSerious > fate.Scattered && fate.Scattered > 0, "most of them are caught");
        men = new WoundedMen(100, 50);
        Check(With(new Choices { RetreatLeavesWounded = false }, () => AfterBattle.Settle(men, 0, BattleEnd.Retreated)).Lost == 0 && men.Total == 100, "with the choice off, a retreat costs nobody, as in the game");
        fate = AfterBattle.Settle(men, 40, BattleEnd.Lost);
        Check(men.Total == 0 && fate.CapturedLight == 50 && fate.CapturedSerious == 50 && fate.CapturedHealthy == 10 && fate.Scattered == 30, "after a defeat the game's own capture stands");
        Check(AfterBattle.Stragglers(fate) == 0 && With(new Choices { StragglersReturn = true }, () => AfterBattle.Stragglers(fate)) == 15, "stragglers only return when chosen");
        bool sound = true;
        for (int i = 0; i < 50000; i++)
        {
            int total = random.Next(400), healthy = random.Next(400);
            men = new WoundedMen(total, (float)random.NextDouble() * total);
            var end = (BattleEnd)random.Next(3);
            fate = AfterBattle.Settle(men, healthy, end);
            int before = total + (end == BattleEnd.Lost ? healthy : 0);
            sound &= men.Total + fate.Lost == before && fate.CapturedLight >= 0 && fate.CapturedSerious >= 0 && fate.Scattered >= 0 && men.Serious >= 0 && men.Serious <= men.Total;
        }
        Check(sound, "in 50,000 random battles nobody is lost from the count or counted twice");

        Console.WriteLine("10. Day by day");
        var party = new PartyAftermath(new WoundedMen(100, 50));
        DayLosses day = party.Day(5, Place.March, 200);
        Check(day.Died + day.Retired + day.FellIll + day.SickDied == 0 && party.Tired.Level == 0 && !party.Illness.Start(1) && party.Wounded.Total == 100, "with the suggested choices a day costs nobody");
        int Deaths(float perDay) => With(new Choices { WoundedDieLater = true }, () => Run(300, perDay, Place.March, true).Died);
        Check(Deaths(5) > 10 && Deaths(5) < 25, $"later deaths: {Deaths(5)} of 150 badly wounded on the march");
        Check(Deaths(30) < Deaths(5) / 2, $"and {Deaths(30)} with a good surgeon in a town");
        int retired = With(new Choices { UnfitRetire = true }, () => Run(300, 5, Place.March, true).Retired);
        Check(retired >= 6 && retired <= 8, $"unfit for service: {retired} of 150 badly wounded go home");
        Check(With(new Choices { PartiesTire = true }, () =>
        {
            var tired = new Tiredness();
            for (int i = 0; i < 30; i++) tired.Day(Place.March);
            bool worn = tired.Level == 1 && Near(tired.Strength, 0.9f);
            for (int i = 0; i < 4; i++) tired.Day(Place.Camp);
            return worn && tired.Level == 0 && tired.Strength == 1;
        }), "a month on the march wears a party out, four days of rest mend it");
        Check(With(new Choices { PartiesTire = true }, () => Healing.MenPerDay(new WoundedMen(100, 50), 5, false, Place.March, 1f)) < Healing.MenPerDay(new WoundedMen(100, 50), 5), "tired men heal more slowly");
        With(new Choices { Sickness = true }, () =>
        {
            var sick = new Sickness();
            sick.Start(1);
            int healthy = 200, most = 0, dead = 0, days = 0;
            while (days < 200 && (sick.Severity > 0 || sick.Sick > 0))
            {
                sick.Day(1, healthy, out int ill, out int well, out int died);
                healthy += well - ill; dead += died; most = Math.Max(most, sick.Sick); days++;
            }
            Check(days < 60 && healthy + dead == 200, $"the worst sickness burns out by itself in {days} days");
            Check(most > 20 && most < 100 && dead < 20, $"at most {most} of 200 are ill at once, and {dead} die");
            return 0;
        });
    }
}
