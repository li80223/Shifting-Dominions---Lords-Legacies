// Loads the built bridge as the mod would and reads a battle back through the contracts. No game needed.
// Usage: RegionMovement.BridgeCheck <RegionMovement.Bridge.dll>
using System;
using System.IO;
using Overhaul.Contracts;
using RegionMovement;

int failures = 0;
void Check(string what, bool ok) { if (!ok) failures++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }

string bridge = Path.GetFullPath(args[0]);
Check("off by default: nothing is registered", !BattlePublisher.Connect("", bridge) && !Services.TryGet(out IBattleSettings _));
PlanSettings on = PlanSettings.Current.Copy();
on.PublishBattles = true;
PlanSettings.Current = on;
Check("switched on: the bridge loads and registers", BattlePublisher.Connect("", bridge) && Services.TryGet(out IBattleSettings _));
Services.TryGet(out IBattleSettings settings);

FightForce Force(string id, double men) => new FightForce().Add(new Contingent { PartyId = id, Foot = men });
var battle = new StagedBattle("battle-1", 1, Force("d", 100), Force("a", 300), EncounterKind.Ambush, FightSide.Defender, FieldActions.Effect(SurpriseLevel.Full));
var view = new BattleView { BattleId = battle.Id, Ground = 1, Stage = battle.Stage, Surprised = battle.Surprised, Surprise = 1, SurpriseRounds = 3, SurpriseMorale = 20, DefenderReady = 0.4f };
BattleBook.Set(battle, view);
Check("every field comes through", settings.TryGet("d", out BattleSetting s) && s.BattleId == "battle-1" && s.Ground == BattleGround.Forest && s.Stage == BattleStage.Main
    && s.Surprised == BattleSide.Defender && s.Surprise == 1f && s.SurpriseRounds == 3 && s.SurpriseMorale == 20f && s.DefenderReady == 0.4f && s.AttackerReady == 1f && s.Fleeing == BattleSide.None);
var half = new StagedBattle("battle-2", 1, Force("d2", 100), Force("a2", 100), EncounterKind.Ambush, FightSide.Defender, FieldActions.Effect(SurpriseLevel.Half));
BattleBook.Set(half, new BattleView { BattleId = half.Id, Stage = half.Stage, Surprised = half.Surprised, Surprise = 0.5f, SurpriseRounds = 1 });
Check("half surprise is told as the main stage too", settings.TryGet("a2", out s) && s.Stage == BattleStage.Main && s.Surprise == 0.5f);

// Read the ready share by the rule in the contract's comment, and compare it with Map's own, round by round.
float Share(float ready, float all, int start, int r) => ready >= 1f || r >= all ? 1f : r <= start ? ready : ready + (1f - ready) * (r - start) / (all - start);
bool same = true, known = true;
foreach (SurpriseLevel level in new[] { SurpriseLevel.None, SurpriseLevel.Half, SurpriseLevel.Full })
    foreach (var (ready, tail) in new[] { (1.0, 0.0), (0.6, 0.0), (0.38, 0.84), (0.19, 2.2) })
    {
        // The attackers are a column too, but nobody surprises them.
        FightForce d = Force("d3", 1000), a = Force("a3", 1000);
        d.Ready = ready; d.TailHours = tail; a.Ready = 0.25; a.TailHours = 1.5;
        d.Order = a.Order = FightOrder.Press;
        var b = new StagedBattle("battle-3", 1, d, a, EncounterKind.Attack, FightSide.Defender, FieldActions.Effect(level));
        BattleBook.Set(b, new BattleView { BattleId = b.Id, Stage = b.Stage, Surprised = b.Surprised, SurpriseRounds = b.Surprise.Rounds, DefenderReady = (float)d.Ready, AttackerReady = (float)a.Ready,
            DefenderAllReady = (float)b.AllReadyRounds(FightSide.Defender), AttackerAllReady = (float)b.AllReadyRounds(FightSide.Attacker) });
        settings.TryGet("d3", out s);
        if ((s.DefenderReady < 1f) != (s.DefenderAllReady > 0f) || !(s.AttackerAllReady > 0f)) known = false;
        int start = s.Surprised == BattleSide.Defender ? Math.Max(0, s.SurpriseRounds - 1) : 0;
        for (int r = 0; r < 7 && b.Stage != FightStage.Over; r++)
        {
            if (Math.Abs(Share(s.DefenderReady, s.DefenderAllReady, start, r) - b.ReadyNow(FightSide.Defender)) > 1e-4
                || Math.Abs(Share(s.AttackerReady, s.AttackerAllReady, 0, r) - b.ReadyNow(FightSide.Attacker)) > 1e-4) same = false;
            b.Step(new PlainRound(), 0.5);
        }
    }
Check("all-ready is 0 exactly when a side is ready from the start", known);
Check("a reader who follows the contract's rule gets Map's ready share in every round", same);
Check("a party without a battle gets no answer", !settings.TryGet("x", out _) && !settings.TryGet(null, out _));
while (battle.Stage == FightStage.Main) battle.Step(new PlainRound(), 0.5);
BattleBook.Set(battle, new BattleView { BattleId = battle.Id, Stage = battle.Stage, Fleeing = battle.Fleeing });
Check("the pursuit names who flees", settings.TryGet("a", out s) && s.Stage == BattleStage.Pursuit && s.Fleeing == BattleSide.Defender && s.BattleId == "battle-1");
foreach (var (ours, theirs) in new[] { (0, BattleGround.Open), (1, BattleGround.Forest), (2, BattleGround.Crossing), (3, BattleGround.Village) })
{
    BattleBook.Set(battle, new BattleView { BattleId = battle.Id, Stage = battle.Stage, Ground = ours });
    Check("ground " + theirs, settings.TryGet("a", out s) && s.Ground == theirs);
}
PlanSettings.Current = new PlanSettings();
Check("switched off again: no answers", !settings.TryGet("a", out _));

Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
return failures == 0 ? 0 : 1;
