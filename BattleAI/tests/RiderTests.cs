// Offline unit tests for Battle AI foot-vs-cavalry rules (Riders.cs, DESIGN.md §4.10 cases 1-5).
using System;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void RiderTests()
    {
        Console.WriteLine("Riders: foot soldiers against cavalry");

        // Case 1: classification
        Check(AntiCavalry.Classify(8f, 0.9f, 0f) == RiderThreat.Charging, "fast horse aimed at him counts as charging");
        Check(AntiCavalry.Classify(8f, 0.1f, 0f) == RiderThreat.Passing, "fast horse not aimed at him counts as passing");
        Check(AntiCavalry.Classify(0.8f, 0.9f, 0.6f) == RiderThreat.Halted, "slow horse for over half a second counts as halted");
        Check(AntiCavalry.Classify(0.8f, 0.9f, 0.2f) == RiderThreat.None && AntiCavalry.Classify(3f, 0.9f, 0f) == RiderThreat.None,
            "briefly slow or trotting horse is neither halted nor charging");

        // Case 2 & 3: charging rider -> brace, sidestep, or hold tight line
        var charge = new RiderView { Gap = 6f, HorseSpeed = 8f, TowardCos = 0.95f, LateralCross = 1f, HasBracingSpear = true };
        Check(AntiCavalry.Choose(charge) == FootVsRider.Brace, "spearman with bracing weapon stands and braces against a charge");
        charge.HasBracingSpear = false;
        Check(AntiCavalry.Choose(charge) == FootVsRider.SidestepRight, "unbraced man sidesteps right when horse passes on his left");
        charge.LateralCross = 0f;
        Check(AntiCavalry.Choose(charge) == FootVsRider.SidestepRight, "a head-on charge breaks the tie to the right");
        charge.LateralCross = -1f;
        Check(AntiCavalry.Choose(charge) == FootVsRider.SidestepLeft, "unbraced man sidesteps left when horse passes on his right");
        charge.InTightLine = true;
        Check(AntiCavalry.Choose(charge) == FootVsRider.Ignore, "in a close line there is no room to sidestep");
        charge.InTightLine = false; charge.Gap = 15f;
        Check(AntiCavalry.Choose(charge) == FootVsRider.Ignore, "a distant charge doesn't trigger an early sidestep");

        // Case 5: passing rider -> never chase, strike only in reach
        var passing = new RiderView { Gap = 3.5f, HorseSpeed = 7f, TowardCos = 0.1f, OwnReachM = 1.8f };
        Check(AntiCavalry.Choose(passing) == FootVsRider.Ignore, "nobody chases a fast passing rider");
        passing.Gap = 1.6f;
        Check(AntiCavalry.Choose(passing) == FootVsRider.StrikePassing, "someone already in reach of a passing rider strikes once");

        // Case 4: halted rider -> up to 4 converge, solo heavy rider refused unless seizing
        var haltedHeavy = new RiderView { Gap = 1.8f, HorseSpeed = 0.3f, SlowForSeconds = 0.8f, HeavyRider = true, OwnReachM = 1.8f };
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.WaitTurn, "nobody attacks a halted heavy rider alone without an anti-rider weapon");
        haltedHeavy.CanSeize = true;
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.Seize, "... except to seize him when close enough");
        haltedHeavy.CanSeize = false; haltedHeavy.HasAntiRiderWeapon = true;
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.Converge, "a man with a hook or heavy anti-rider weapon opens the assault");
        haltedHeavy.HasAntiRiderWeapon = false; haltedHeavy.AlliesOnRider = 2; haltedHeavy.TogetherWindowLeft = 1.5f;
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.Converge, "allies converge during the 2 s window");
        haltedHeavy.CanSeize = true;
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.Seize, "an ally in reach without an anti-rider weapon helps seize the halted rider");
        haltedHeavy.AlliesOnRider = RiderTuning.ConvergeMaxMen;
        Check(AntiCavalry.Choose(haltedHeavy) == FootVsRider.WaitTurn, "a fifth man waits once four are already on the rider");

        // HaltedRiderGroup "together" window & priority
        var group = new HaltedRiderGroup();
        Check(group.TryJoin(1, false, 10f) && group.TryJoin(2, false, 10.5f) && group.TryJoin(3, false, 11f) && group.TryJoin(4, false, 11.5f)
            && !group.TryJoin(5, false, 11.6f), "up to four men join within the 2 s together window, fifth is refused");
        Check(group.TryJoin(6, priority: true, 11.7f) && group.Count == RiderTuning.ConvergeMaxMen,
            "a hook or heavy-weapon man takes priority over one ordinary man when the group is full");
        Check(!group.TryJoin(7, true, 10f + RiderTuning.TogetherWindowSeconds + 0.1f),
            "a full group swaps nobody once the 2 s window has closed");
        group.Leave(1); group.Leave(2); group.Leave(3); group.Leave(4); group.Leave(6);
        Check(group.Count == 0 && group.TryJoin(8, false, 15f), "once everyone leaves, a fresh group opens a new window");
        group.Prune(18f);
        Check(group.Count == 0 && group.TryJoin(8, false, 18f), "an expired man can rejoin a new group");
        group.Prune(18.1f);
        Check(group.Count == 1, "the previous prune does not remove the returning man");

        // One man who stays on the rider must not keep the free places shut
        var lone = new HaltedRiderGroup();
        for (float t = 0f; t <= 10f; t += 0.5f) lone.TryJoin(1, false, t);
        var second = new RiderView { Gap = 3f, HorseSpeed = 0.3f, SlowForSeconds = 10f, HeavyRider = true, OwnReachM = 1.8f,
            AlliesOnRider = lone.Count, TogetherWindowLeft = lone.WindowLeft(10f) };
        Check(AntiCavalry.Choose(second) == FootVsRider.Converge, "a second man goes in although the first has been there longer than 2 s");
        Check(lone.TryJoin(2, false, 10f) && lone.Count == 2, "... and gets one of the free places");
        Check(lone.WindowLeft(11f) > 0.9f && lone.WindowLeft(11f) < 1.1f, "... which opens a new 2 s window for the others");
        Check(lone.TryJoin(3, false, 11f) && lone.TryJoin(4, true, 11.5f) && !lone.TryJoin(5, false, 11.6f) && lone.WindowLeft(13f) == 0f,
            "the new window fills up to four, and a full group lets nobody else in");
    }
}
