// Offline unit tests for foot-soldier rider seizing rules (RiderDrag.cs and RiderDragTuning.cs).
using System;
using OverhaulCombat;

static class RiderDragTests
{
    public static void Run(Action<string, bool> check)
    {
        // ---- DragAnswer value type ----
        var ans = new DragAnswer(DragOutcome.HoldsOn, 0.65f);
        check("rider drag answer: preserves outcome and progress", ans.Outcome == DragOutcome.HoldsOn && Near(ans.Progress, 0.65f));

        // ---- Target picking ----
        var targets = new[]
        {
            new DragTarget { Agent = 10, Gap = 1.4f, Facing = 0.95f, HorseSpeed = 0.5f, CurrentDraggers = 0 },
            new DragTarget { Agent = 20, Gap = 1.9f, Facing = 0.80f, HorseSpeed = 1.0f, CurrentDraggers = 1 },
            new DragTarget { Agent = 30, Gap = 1.1f, Facing = 0.90f, HorseSpeed = 2.5f, CurrentDraggers = 0 }, // too fast
            new DragTarget { Agent = 40, Gap = 1.2f, Facing = 0.20f, HorseSpeed = 0.0f, CurrentDraggers = 0 }, // not in front
            new DragTarget { Agent = 50, Gap = 1.3f, Facing = 0.95f, HorseSpeed = 0.0f, CurrentDraggers = RiderDragTuning.MaxDraggersPerRider }, // full
        };
        check("rider drag pick: locked eligible rider beats a closer unlocked one", RiderDrag.Pick(targets, locked: 20) == 1);
        check("rider drag pick: nearest eligible rider when unlocked or locked is ineligible",
            RiderDrag.Pick(targets, locked: -1) == 0 && RiderDrag.Pick(targets, locked: 30) == 0 && RiderDrag.Pick(targets, locked: 50) == 0);
        check("rider drag pick: returns -1 when all riders are too far, too fast, behind or full",
            RiderDrag.Pick(new[] { targets[2], targets[3], targets[4], new DragTarget { Agent = 60, Gap = RiderDragTuning.StartReachM + 0.1f, Facing = 1f, HorseSpeed = 0f } }, locked: 60) == -1
            && RiderDrag.Pick(null, -1) == -1);

        // ---- Start eligibility ----
        check("rider drag start: valid halted rider is allowed",
            RiderDrag.CanStart(1.8f, 0.9f, 0.4f, 50f, 0, busy: false, onCooldown: false) == DragEnd.None);
        check("rider drag start: rejects too far, behind, too fast, winded, busy, cooldown, and full slots",
            RiderDrag.CanStart(RiderDragTuning.StartReachM + 0.05f, 0.9f, 0f, 50f, 0, false, false) == DragEnd.TooFar
            && RiderDrag.CanStart(1.5f, RiderDragTuning.FacingMin - 0.05f, 0f, 50f, 0, false, false) == DragEnd.TooFar
            && RiderDrag.CanStart(1.5f, 0.9f, RiderDragTuning.MaxHorseSpeed + 0.1f, 50f, 0, false, false) == DragEnd.TooFast
            && RiderDrag.CanStart(1.5f, 0.9f, 0f, RiderDragTuning.StartBreathMin - 1f, 0, false, false) == DragEnd.Winded
            && RiderDrag.CanStart(1.5f, 0.9f, 0f, 50f, 0, busy: true, onCooldown: false) == DragEnd.NotPossible
            && RiderDrag.CanStart(1.5f, 0.9f, 0f, 50f, 0, busy: false, onCooldown: true) == DragEnd.NotPossible
            && RiderDrag.CanStart(1.5f, 0.9f, 0f, 50f, RiderDragTuning.MaxDraggersPerRider, false, false) == DragEnd.NotPossible);

        // ---- Pull strength ----
        check("rider drag strength: fresh average man pulls at 1.0, strong man higher, winded drops to floor, clamped to [0, 2]",
            Near(RiderDrag.Strength(1f, 0f), 1f)
            && Near(RiderDrag.Strength(1f, 1f), RiderDragTuning.StrengthBase + RiderDragTuning.StrengthFromSkill)
            && Near(RiderDrag.Strength(0f, 0f), RiderDragTuning.StrengthTiredFloor)
            && RiderDrag.Strength(10f, 10f) <= RiderDragTuning.StrengthMax
            && RiderDrag.Strength(-5f, -5f) >= 0f);

        // ---- Session: steady pull to unhorse + cooldown + HUD line ----
        var s = new RiderDragSession();
        check("rider drag session: starts cleanly", s.TryStart(7, 1.6f, 0.9f, 0.2f, 60f, 0, false, 10f, out DragEnd startReason) && startReason == DragEnd.None && s.Active && s.Rider == 7);
        DragStepResult r1 = s.Step(0.1f, 1.7f, 60f, DragOutcome.HoldsOn, 0.45f, 10.1f);
        check("rider drag session: holds on, drains breath and reports HUD progress",
            r1.Active && Near(r1.BreathCost, RiderDragTuning.BreathPerSecond * 0.1f) && Near(s.Progress, 0.45f) && s.StatusLine(10.1f) == "Pulling rider: 45%");
        DragStepResult rOff = s.Step(0.1f, 1.7f, 55f, DragOutcome.Off, 1f, 10.2f);
        check("rider drag session: Off ends with Unhorsed, starts cooldown, shows Unhorsed briefly then clears",
            !rOff.Active && !s.Active && rOff.Ended == DragEnd.Unhorsed && Near(s.Progress, 1f)
            && s.OnCooldown(10.5f) && !s.OnCooldown(10.2f + RiderDragTuning.CooldownSeconds + 0.01f)
            && s.StatusLine(10.5f) == "Unhorsed!" && s.StatusLine(10.2f + RiderDragTuning.StatusStaysSeconds + 0.1f) == "");
        check("rider drag session: refused while on cooldown, allowed afterwards",
            !s.TryStart(7, 1.6f, 0.9f, 0f, 60f, 0, false, 10.5f, out DragEnd cdReason) && cdReason == DragEnd.NotPossible
            && s.TryStart(7, 1.6f, 0.9f, 0f, 60f, 0, false, 12f, out DragEnd okReason) && okReason == DragEnd.None);

        // ---- Session: NeedsHelp stays active and eventually times out ----
        DragStepResult rHelp = s.Step(0.1f, 1.8f, 60f, DragOutcome.NeedsHelp, 0.30f, 12.1f);
        check("rider drag session: NeedsHelp stays active with clear HUD text",
            rHelp.Active && s.LastOutcome == DragOutcome.NeedsHelp && s.StatusLine(12.1f) == "Needs help (30%)");
        DragStepResult rTimeout = s.Step(0.1f, 1.8f, 60f, DragOutcome.NeedsHelp, 0.30f, 12f + RiderDragTuning.MaxHoldSeconds);
        check("rider drag session: stalemated pull times out cleanly",
            !rTimeout.Active && rTimeout.Ended == DragEnd.TimedOut && s.StatusLine(12f + RiderDragTuning.MaxHoldSeconds + 0.1f) == "Could not unhorse");

        // ---- Session: TooFast grace window and reset ----
        s.Reset();
        s.TryStart(8, 1.5f, 0.9f, 0.5f, 80f, 0, false, 20f, out _);
        DragStepResult blip = s.Step(0.10f, 1.6f, 80f, DragOutcome.TooFast, 0.25f, 20.10f);
        string blipLine = s.StatusLine(20.10f);
        DragStepResult recovered = s.Step(0.10f, 1.6f, 78f, DragOutcome.HoldsOn, 0.35f, 20.20f);
        DragStepResult fast1 = s.Step(0.15f, 1.6f, 76f, DragOutcome.TooFast, 0.35f, 20.35f);
        DragStepResult fast2 = s.Step(0.15f, 1.6f, 74f, DragOutcome.TooFast, 0.35f, 20.50f);
        check("rider drag session: brief TooFast survives and resets on slow-down, sustained TooFast breaks grip",
            blip.Active && blipLine == "Horse pulling away" && recovered.Active && fast1.Active
            && !fast2.Active && fast2.Ended == DragEnd.TooFast && s.StatusLine(20.6f) == "Horse broke free");

        // ---- Session: break on distance, breath, hit interrupt, release, NotPossible, and clock reset ----
        s.Reset();
        s.TryStart(9, 1.5f, 0.9f, 0f, 50f, 0, false, 30f, out _);
        DragStepResult far = s.Step(0.05f, RiderDragTuning.HoldBreakM + 0.05f, 50f, DragOutcome.HoldsOn, 0.2f, 30.05f);
        check("rider drag session: breaks when rider moves out of HoldBreakM", !far.Active && far.Ended == DragEnd.TooFar && s.StatusLine(30.1f) == "Lost grip");

        s.Reset();
        s.TryStart(9, 1.5f, 0.9f, 0f, 20f, 0, false, 35f, out _);
        DragStepResult winded = s.Step(0.25f, 1.5f, 2f, DragOutcome.HoldsOn, 0.5f, 35.25f);
        check("rider drag session: breaks when breath drops below floor", !winded.Active && winded.Ended == DragEnd.Winded && s.StatusLine(35.3f) == "Too winded to hold on");

        s.Reset();
        s.TryStart(9, 1.5f, 0.9f, 0f, 50f, 0, false, 40f, out _);
        s.Interrupt(DragEnd.Struck, 40.2f);
        check("rider drag session: hit interrupts active pull", !s.Active && s.LastEnd == DragEnd.Struck && s.StatusLine(40.3f) == "Grip broken");

        s.Reset();
        s.TryStart(9, 1.5f, 0.9f, 0f, 50f, 0, false, 45f, out _);
        s.Release(45.2f);
        check("rider drag session: release ends silently and clears on battle clock restart",
            !s.Active && s.LastEnd == DragEnd.Released && s.StatusLine(45.3f) == "" && s.OnCooldown(45.5f) && !s.OnCooldown(1.0f));

        s.Reset();
        s.TryStart(9, 1.5f, 0.9f, 0f, 50f, 0, false, 50f, out _);
        DragStepResult np = s.Step(0.05f, 1.5f, 50f, DragOutcome.NotPossible, 0f, 50.05f);
        check("rider drag session: NotPossible ends immediately with zero breath cost", !np.Active && np.Ended == DragEnd.NotPossible && np.BreathCost == 0f);

        // ---- AI soldier participation ----
        check("rider drag AI: joins ally on NeedsHelp or HoldsOn, acts alone when weapon ineffective and HoldsOn",
            RiderDrag.SoldierShouldPull(DragOutcome.NeedsHelp, 0.6f, 1, allyPulling: true, weaponIneffective: false)
            && RiderDrag.SoldierShouldPull(DragOutcome.HoldsOn, 0.6f, 1, allyPulling: true, weaponIneffective: false)
            && RiderDrag.SoldierShouldPull(DragOutcome.HoldsOn, 0.6f, 0, allyPulling: false, weaponIneffective: true));
        check("rider drag AI: refuses alone on NeedsHelp, refuses when winded, full, or horse too fast",
            !RiderDrag.SoldierShouldPull(DragOutcome.NeedsHelp, 0.8f, 0, allyPulling: false, weaponIneffective: true)
            && !RiderDrag.SoldierShouldPull(DragOutcome.HoldsOn, 0.1f, 1, allyPulling: true, weaponIneffective: true)
            && !RiderDrag.SoldierShouldPull(DragOutcome.HoldsOn, 0.8f, RiderDragTuning.MaxDraggersPerRider, allyPulling: true, weaponIneffective: true)
            && !RiderDrag.SoldierShouldPull(DragOutcome.TooFast, 0.8f, 1, allyPulling: true, weaponIneffective: true)
            && !RiderDrag.SoldierShouldPull(DragOutcome.NotPossible, 0.8f, 1, allyPulling: true, weaponIneffective: true));

        // ---- AI soldier planning: the strength he can keep up, and the men beside him ----
        check("rider drag AI plan: counts on less than his fresh strength, and less still when he is already tired",
            RiderDrag.PlannedStrength(1f, 0.33f) < RiderDrag.Strength(1f, 0.33f)
            && RiderDrag.PlannedStrength(0.5f, 0.33f) < RiderDrag.PlannedStrength(1f, 0.33f)
            && Near(RiderDrag.PlannedStrength(0.3f, 0f), RiderDragTuning.StrengthTiredFloor));
        check("rider drag AI plan: a lone man starts on a light rider but not on a medium one he would lose hold of",
            StartsWith(LightRider, 1) && !StartsWith(MediumRider, 1));
        check("rider drag AI plan: two start on a medium rider, but only three or four on a cataphract",
            StartsWith(MediumRider, 2) && !StartsWith(Cataphract, 1) && !StartsWith(Cataphract, 2) && StartsWith(Cataphract, 3) && StartsWith(Cataphract, 4));
        check("rider drag AI plan: men beyond the free places at the rider are not counted",
            Near(RiderDrag.TeamStrength(0.2f, new[] { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f }), 0.2f * RiderDragTuning.MaxDraggersPerRider)
            && Near(RiderDrag.TeamStrength(0.5f, null), 0.5f)
            && Near(RiderDrag.TeamStrength(1.5f, new[] { 1.5f }), RiderDragTuning.StrengthMax));

        // ---- AI target selection & cooperative multi-man dragging ----
        var aiTargets = new[]
        {
            new DragTarget { Agent = 100, Gap = 1.2f, Facing = 0.95f, HorseSpeed = 0.2f, CurrentDraggers = 0 },
            new DragTarget { Agent = 200, Gap = 1.8f, Facing = 0.85f, HorseSpeed = 0.4f, CurrentDraggers = 1 },
            new DragTarget { Agent = 300, Gap = 1.1f, Facing = 0.95f, HorseSpeed = 0.0f, CurrentDraggers = RiderDragTuning.MaxDraggersPerRider },
        };
        check("rider drag AI pick: prioritizes rider already being dragged over closer undragged rider",
            RiderDrag.PickForSoldier(aiTargets, preferred: 100, weaponIneffective: true) == 1
            && RiderDrag.PickForSoldier(aiTargets, preferred: 100, weaponIneffective: false) == 1);
        check("rider drag AI pick: starts solo on undragged rider only when weapon is ineffective",
            RiderDrag.PickForSoldier(new[] { aiTargets[0], aiTargets[2] }, preferred: 100, weaponIneffective: true) == 0
            && RiderDrag.PickForSoldier(new[] { aiTargets[0], aiTargets[2] }, preferred: 100, weaponIneffective: false) == -1);

        // Two-man cooperative simulation: first man gets NeedsHelp, second joins, combined pull reaches Off.
        var m1 = new RiderDragSession();
        var m2 = new RiderDragSession();
        bool started1 = m1.TryStart(200, 1.5f, 0.9f, 0f, 80f, 0, false, 60f, out _);
        DragStepResult solo = m1.Step(0.1f, 1.5f, 80f, DragOutcome.NeedsHelp, 0.2f, 60.1f);
        bool started2 = m2.TryStart(200, 1.6f, 0.9f, 0f, 80f, 1, false, 60.1f, out _);
        DragStepResult coop1 = m1.Step(0.1f, 1.5f, 78f, DragOutcome.HoldsOn, 0.6f, 60.2f);
        DragStepResult coop2 = m2.Step(0.1f, 1.6f, 78f, DragOutcome.Off, 1.0f, 60.2f);
        DragStepResult finish1 = m1.Step(0.1f, 1.5f, 76f, DragOutcome.NotPossible, 1.0f, 60.3f);
        check("rider drag multi-man: lone man gets NeedsHelp, second joins to unhorse, first cleans up on NotPossible",
            started1 && solo.Active && solo.Outcome == DragOutcome.NeedsHelp && started2 && coop1.Active
            && !coop2.Active && coop2.Ended == DragEnd.Unhorsed && !finish1.Active && finish1.Ended == DragEnd.NotPossible);
    }

    // Strength at which Damage says a steady pull suffices (Unhorse.Suffices), for its light, medium and heaviest riders.
    private const float LightRider = 0.60f, MediumRider = 0.81f, Cataphract = 1.65f;

    /// <summary>Whether the first of this many fresh men (Athletics 100) with useless weapons takes hold, with Damage's answer modelled as a threshold.</summary>
    private static bool StartsWith(float needed, int men)
    {
        float each = RiderDrag.PlannedStrength(1f, 1f / 3f);
        var beside = new float[men - 1];
        for (int i = 0; i < beside.Length; i++) beside[i] = each;
        DragOutcome ask = RiderDrag.TeamStrength(each, beside) > needed ? DragOutcome.HoldsOn : DragOutcome.NeedsHelp;
        return RiderDrag.SoldierShouldPull(ask, 1f, 0, allyPulling: false, weaponIneffective: true);
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;
}
