using System;
using System.Diagnostics;
using OverhaulDamage.Rules;

/// <summary>Opt-in allocation and timing check for the real troop rule code.</summary>
public static class TroopBenchmark
{
    private static TroopKit Attacker()
    {
        var kit = new TroopKit();
        kit.Hand.Add(new Strike { Kind = DamageKind.Cut, EnergyJ = 120f, MassKg = 1.2f, Sharpness = 1f, Skill = 0.4f, Toughness = 1f });
        kit.Hand.Add(new Strike { Kind = DamageKind.Pierce, Thrust = true, EnergyJ = 100f, MassKg = 1f, Sharpness = 1f, Skill = 0.4f, Toughness = 1f });
        kit.Shots.Add(new Strike { Kind = DamageKind.Pierce, EnergyJ = 75f, MassKg = 0.05f, Sharpness = 1f, Skill = 0.4f, Toughness = 1f });
        return kit;
    }

    private static TroopKit Defender(ArmourMaterial material, float points)
    {
        var kit = new TroopKit();
        if (points > 0f)
            for (int i = 0; i < kit.Armour.Length; i++) kit.Armour[i].Add(new ArmourPiece(material, points, 0.8f));
        return kit;
    }

    public static void Run()
    {
        var by = new[] { Attacker() };
        var cases = new[]
        {
            (Name: "bare-melee", On: new[] { Defender(ArmourMaterial.None, 0f) }, Shot: false),
            (Name: "mail-melee", On: new[] { Defender(ArmourMaterial.Mail, 30f) }, Shot: false),
            (Name: "scale-shot", On: new[] { Defender(ArmourMaterial.Scale, 40f) }, Shot: true)
        };
        foreach (var scenario in cases)
        {
            TroopRules.TryMeasure(by, scenario.On, scenario.Shot, out _);
            for (int batch = 0; batch < 3; batch++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long before = GC.GetAllocatedBytesForCurrentThread();
                var clock = Stopwatch.StartNew();
                double checksum = 0;
                const int Runs = 8;
                for (int i = 0; i < Runs; i++)
                {
                    TroopRules.TryMeasure(by, scenario.On, scenario.Shot, out TroopFigures figures);
                    checksum += figures.ToFell + figures.Spread + figures.Spared;
                }
                clock.Stop();
                Console.WriteLine($"{scenario.Name} batch={batch} ms/call={clock.Elapsed.TotalMilliseconds / Runs:F3} bytes/call={(GC.GetAllocatedBytesForCurrentThread() - before) / Runs} checksum={checksum:F6}");
            }
        }
    }
}
