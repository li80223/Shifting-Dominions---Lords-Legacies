using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OverhaulDamage.Rules;

/// <summary>The text of the battle reports: the same on every PC, old columns where they were, and the names of the files.</summary>
static class Reports
{
    static HitRecord Hit()
    {
        var h = new HitRecord
        {
            Strike = new Strike { Kind = DamageKind.Cut, Part = BodyPart.Head, EnergyJ = 1234.5f, MassKg = 1.25f, Sharpness = 0.5f, Skill = 0.37f, Toughness = 1f, AngleLoss = 0.25f },
            Contact = new Contact { AlongM = 0.95f, ReportedM = -0.13f, LengthM = 1.17f, EdgeFromM = 0.08f, RoomM = 1.5f }, Wound = 12.5f, Bruise = 1.5f, Blow = 70f, KnockDownPower = 0.75f, ArmourStrength = 1f, StoppedBy = ArmourMaterial.Mail,
            Time = 61.5f, Attacker = 1234, Victim = 7, AttackerTroop = "battanian_hero", VictimTroop = "odd,name", Weapon = "sword", DistanceM = 1.75f, Progress = 0.5f, VictimHealth = 100f
        };
        h.Force.GameJ = 3000f; h.Force.SpotJ = 2469f; h.Force.UsedJ = 1234.5f; h.Force.ShareGiven = 0.5f; h.Force.ShareNext = 0f;
        return h;
    }

    public static void Run()
    {
        Console.WriteLine("8. The battle report");
        // Columns other modules' tools read, as they were before there were more.
        const string old = "kind,part,thrust,joules,mass,sharpness,skill,toughness,wound,bruise,blow,knockdown,internal,gap,stopped_by,armour_strength,along_m,reported_m,length_m,edge_from_m,point,room_m,angle_loss,shaft";
        string[] names = BattleReport.HitHeader.Split(',');
        string line = BattleReport.Line(Hit());
        Program.Check(BattleReport.HitHeader.StartsWith(old + ",") && names.Distinct().Count() == names.Length, "the old columns stand first, in the old order, and no name comes twice");
        Program.Check(line.StartsWith("Cut,Head,False,1234,1.25,0.50,0.37,1.00,12.5,1.5,70,0.75,False,False,Mail,1.00,0.95,-0.13,1.17,0.08,False,1.50,0.25,False,") || line.StartsWith("Cut,Head,False,1235,1.25,0.50,0.37,1.00,12.5,1.5,70,0.75,False,False,Mail,1.00,0.95,-0.13,1.17,0.08,False,1.50,0.25,False,"), "and are written as before");
        var ev = new EventRecord { Time = 1234.5f, What = "blocked", Attacker = 1234, Victim = -1, Progress = 0.5f, ShareNext = 0f, Note = "a,b\r\nc" };
        Program.Check(line.Split(',').Length == names.Length && BattleReport.Line(ev).Split(',').Length == BattleReport.EventHeader.Split(',').Length, "every line has a cell for every column, also when a name holds a comma");

        CultureInfo before = CultureInfo.CurrentCulture; string name = BattleReport.NameFor(BattleReport.HitsName, new DateTime(2026, 12, 25, 18, 30, 19)); var odd = new List<string>();
        foreach (CultureInfo culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
            if (BattleReport.Line(Hit()) != line || BattleReport.NameFor(BattleReport.HitsName, new DateTime(2026, 12, 25, 18, 30, 19)) != name) odd.Add(culture.Name);
        }
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = before;
        Program.Check(odd.Count == 0 && name == "hits-2026-12-25_18-30-19.csv", $"numbers and file names are the same in all {CultureInfo.GetCultures(CultureTypes.AllCultures).Length} languages and countries" + (odd.Count > 0 ? ": not in " + string.Join(" ", odd.Take(8)) : ""));

        ForceTrace f = Hit().Force;
        Program.Check(f.ShareUsed == 0.5f && f.Cuts(0.25f, false) == "spot+spent+angle", "force that was cut names each cut: " + f.Cuts(0.25f, false));
        var weary = new ForceTrace { GameJ = 100, SpotJ = 100, ShareGiven = 1f, Breath = 0.56f, UsedJ = 56 };
        Program.Check(weary.Cuts(0f, false) == "tired" && names[^11] == "blow_strength" && names[^10] == "open" && line.EndsWith(",1.000,,,,,0,0.0,,,,"), "a tired blow is named once, and its strength and the opening have their columns, empty when nobody knew");
        // What the file had before 0.20.1, then what is new.
        HitRecord bent = Hit(); bent.ArmourLost = 0.27f; bent.ArmourLeft = 0.605f; bent.Down = "lying"; bent.ArmourPoints = 46f; bent.DamageRules = 12.34f; bent.Difficulty = 0.3f; bent.HandShoulderM = 0.52f; bent.HandSpotM = 0.61f; bent.HandAlongM = -0.05f;
        Program.Check(names.Length == 67 && string.Join(" ", names.TakeLast(9)) == "armour_lost armour_left down armour_points damage_rules difficulty hand_shoulder_m hand_spot_m hand_along_m" && BattleReport.Line(bent) == line.Substring(0, line.Length - 12) + "0.270,0.605,lying,46,12.3,0.300,0.52,0.61,-0.05", "what the armour lost, what is left of it, whether he lay, how much armour he wore there and the damage before the difficulty setting come last");
        var scale = new ArmourPiece(ArmourSlot.Body, BodyPart.Chest, ArmourMaterial.Scale, 48) { Wear = 0.2f }; var cape = new ArmourPiece(ArmourSlot.Cape, BodyPart.Chest, ArmourMaterial.Scale, 6);
        var both = new[] { cape, scale }; Strike axe = Troops.GreatAxe.At(BodyPart.Chest); HitResult bends = HitRules.Resolve(axe, new[] { scale }, 1f, () => 0.99f), scratch = HitRules.Resolve(Troops.HuntingBow.At(BodyPart.Chest), new[] { scale }, 1f, () => 0.99f);
        float alone = HitRules.WearOf(bends, new[] { scale }).Value.lost, together = HitRules.WearOf(bends, both).Value.lost;
        Program.Check(Math.Abs(together - alone * 48f / 54f) < 1e-4f, "two pieces over one spot count by their points");
        var (lost, left) = HitRules.WearOf(bends, new[] { scale }).Value; HitRules.Commit(bends);
        Program.Check(lost > 0.1f && Math.Abs(1f - scale.Wear - left) < 1e-5f && Math.Abs(0.8f - lost - left) < 1e-5f && HitRules.WearOf(bends, new ArmourPiece[0]) == null, $"a two-handed axe takes {lost:P0} off worn scale and leaves {left:P0}, as the armour then shows; no armour, no figure");
        Program.Check(HitRules.WearOf(scratch, new[] { scale }) is (float none, float same) && none == 0f && Math.Abs(same - (1f - scale.Wear)) < 1e-5f, "a hit too light to harm it says 0 and how it was");
        var guard = new ForceTrace { GameJ = 100, SpotJ = 100, GameFactor = 1.2f, OurFactor = 1f, ShareGiven = 1f, ShareAfterGuard = 0.4f, UsedJ = 40 };
        Program.Check(guard.Cuts(0f, false) == "skill+guard" && new ForceTrace { GameJ = 100, SpotJ = 100, StabShare = 0.8f, ShareGiven = 1f, UsedJ = 12 }.Cuts(0f, true) == "light+game+shaft" && new ForceTrace { GameJ = 100, SpotJ = 100, ShareGiven = 1f, UsedJ = 100 }.Cuts(0f, false) == ""
            && new ForceTrace { UsedJ = 50 }.ShareUsed == null, "a broken guard, a light weapon and the game's own cut for a shaft are told apart, and a whole hit names none");

        string[] files = Enumerable.Range(1, 9).Select(d => $"hits-2026-01-0{d}_10-00-00.csv").Concat(new[] { "hits.csv", "hits-mine.csv", "events-2026-01-01_10-00-00.csv", "hits-2026-13-01_10-00-00.csv" }).ToArray();
        Program.Check(BattleReport.TooMany(BattleReport.HitsName, files, 7).OrderBy(x => x).SequenceEqual(files.Take(2)) && BattleReport.TooMany(BattleReport.HitsName, files, 0).Count == 8, "the oldest battles go first, never the newest, and never a file with another name");
    }
}
