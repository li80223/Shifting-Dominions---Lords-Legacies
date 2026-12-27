using System;
using System.Linq;
using OverhaulGear.Rules;

/// <summary>Armour toughness. Forces are the averages of real weapons on tiers 4 to 6 as they land; the list tries every weapon for itself (--wear).</summary>
static class ArmourTests
{
    static ArmourToughness Body(ArmourMade made, float points, float kg = 0f, Workmanship work = Workmanship.Common) => ArmourToughness.Of(made, Worn.BodyArmour, points, points, kg, work);

    /// <summary>Blows until a spot is ruined, all alike.</summary>
    static float Blows(ArmourToughness t, ArmourLimit sharp, float sharpJ, float bluntJ) => 1f / Math.Max(1e-6f, sharp.Loss(sharpJ) + t.Blunt.Loss(bluntJ));

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("8b. Armour toughness");
        ArmourToughness mail = Body(ArmourMade.Mail, 37), scale = Body(ArmourMade.Scale, 47), plate = Body(ArmourMade.Plate, 42), both = Body(ArmourMade.ScaleOverMail, 47), leather = Body(ArmourMade.Leather, 14), cloth = Body(ArmourMade.Cloth, 15);
        float Sword(ArmourToughness t) => Blows(t, t.Edge, 172, 20);
        float GreatAxe(ArmourToughness t) => Blows(t, t.Edge, 295, 80);
        float Hammer(ArmourToughness t) => Blows(t, t.Edge, 0, 200);
        float Spear(ArmourToughness t) => Blows(t, t.Point, 105, 12);

        check(Sword(scale) > 100 && Sword(plate) > 100 && Sword(mail) > 20, "an ordinary sword hardly wears good scale, plate or mail");
        check(GreatAxe(mail) < 7 && GreatAxe(scale) < 9, $"a few blows of a great axe open good mail and scale ({GreatAxe(mail):0.0} and {GreatAxe(scale):0.0})");
        check(Hammer(scale) < 6 && Hammer(plate) < 6, $"a few blows of a great hammer break good scale and plate ({Hammer(scale):0.0} and {Hammer(plate):0.0})");
        check(Hammer(mail) > 2 * Hammer(scale), "mail gives under a hammer instead of breaking");
        check(Spear(mail) < 15 && Spear(scale) > 3 * Spear(mail), "points tear mail much sooner than scale");
        check(Sword(leather) < 4 && Sword(cloth) < 4, "leather and cloth are cut to pieces in a few blows");
        check(GreatAxe(both) > GreatAxe(scale) && Hammer(both) > Hammer(scale) && both.Keeps > scale.Keeps, "with mail under it, scale lasts longer and keeps more");
        check(mail.Fails == ArmourFails.RingsTorn && scale.Fails == ArmourFails.PlatesLost && both.Fails == ArmourFails.PlatesLost && plate.Fails == ArmourFails.Dents && cloth.Fails == ArmourFails.Cuts && leather.Fails == ArmourFails.Cuts, "every material fails in its own way");

        check(mail.Edge.Loss(mail.Edge.StartsAtJ) == 0f && mail.Edge.Loss(0f) == 0f && mail.Edge.Loss(float.NaN) == 0f && mail.Edge.Loss(1e9f) == 1f, "nothing up to the threshold, never more than all of it");
        check(cloth.Blunt.Loss(1e6f) == 0f && float.IsInfinity(cloth.Blunt.TakesJ), "blows never wear cloth");
        check(Tuning.ArmourTakes.Length == Enum.GetValues<ArmourMade>().Length && Tuning.ArmourTakes.All(t => t.Keeps >= 0f && t.Keeps < 1f && new[] { t.Edge, t.Point, t.Blunt }.All(l => l.StartsAtJ >= 0f && l.TakesJ > 0f)), "every material has sensible figures");

        check(Body(ArmourMade.Mail, 37, 37 * 0.45f).Edge.TakesJ == mail.Edge.TakesJ && mail.Edge.TakesJ == 37 * Tuning.ArmourTakes[(int)ArmourMade.Mail].Edge.TakesJ, "the usual weight for its points changes nothing: points hold it already");
        float heavy = Body(ArmourMade.Mail, 37, 60).Edge.TakesJ / mail.Edge.TakesJ, light = Body(ArmourMade.Mail, 37, 3).Edge.TakesJ / mail.Edge.TakesJ;
        check(Math.Abs(heavy - Tuning.StoutArmour) < 1e-4f && Math.Abs(light - Tuning.FlimsyArmour) < 1e-4f, "heavy or light for its points: a little tougher or weaker, within limits");
        float fine = Body(ArmourMade.Mail, 37, 0, Workmanship.Masterwork).Edge.TakesJ / mail.Edge.TakesJ, poor = Body(ArmourMade.Mail, 37, 0, Workmanship.Poor).Edge.TakesJ / mail.Edge.TakesJ;
        check(Math.Abs(fine - 1.15f) < 1e-4f && Math.Abs(poor - 0.75f) < 1e-4f, "workmanship counts by its own step");
        check(ArmourToughness.Of(ArmourMade.Mail, Worn.BodyArmour, 10, 37, 37 * 0.45f, Workmanship.Common).Edge.TakesJ < mail.Edge.TakesJ / 3, "a thinly covered spot of the same piece takes less");
        ArmourToughness none = Body(ArmourMade.Cloth, 0);
        check(!float.IsNaN(none.Blunt.TakesJ) && none.Edge.TakesJ == 0f, "no points, no senseless numbers");
    }
}
