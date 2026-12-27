using System;
using Overhaul.Contracts;

namespace RegionMovement.Bridge
{
    /// <summary>The only Map code that touches the contracts library.</summary>
    public static class Publisher
    {
        public static void Start() => Services.Register<IBattleSettings>(new BattleSettings());

        private sealed class BattleSettings : IBattleSettings
        {
            public bool TryGet(string partyId, out BattleSetting setting)
            {
                setting = default;
                if (!BattleBook.TryGet(partyId, out BattleView v)) return false;
                setting = new BattleSetting(v.BattleId, (BattleGround)v.Ground, Stage(v.Stage), Side(v.Surprised), v.Surprise, v.SurpriseRounds,
                    v.SurpriseMorale, Ready(v.DefenderReady), Ready(v.AttackerReady), Side(v.Fleeing),
                    AllReady(v.DefenderReady, v.DefenderAllReady), AllReady(v.AttackerReady, v.AttackerAllReady));
                return true;
            }

            // The contract promises more than none.
            private static float Ready(float share) => Math.Max(0.01f, Math.Min(1f, share));

            // 0 exactly when everyone is ready from the start.
            private static float AllReady(float ready, float rounds) => ready >= 1f ? 0f : Math.Max(0f, rounds);

            private static BattleStage Stage(FightStage s) => s == FightStage.Skirmish ? BattleStage.Skirmish : s == FightStage.Main ? BattleStage.Main : BattleStage.Pursuit;

            private static BattleSide Side(FightSide s) => s == FightSide.Defender ? BattleSide.Defender : s == FightSide.Attacker ? BattleSide.Attacker : BattleSide.None;
        }
    }
}
