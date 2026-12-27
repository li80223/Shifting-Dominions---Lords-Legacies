using System;
using System.Collections.Generic;
using Overhaul.Contracts;
using OverhaulAutoResolve.Rules;

namespace OverhaulAutoResolve.Bridge
{
    /// <summary>Damage's answers for our rules. Null-safe: without Damage, or where it can't say, the rules fall back pair by pair.</summary>
    public sealed class DamageBlows : IBlows
    {
        private readonly ITroopBlows _damage;
        private DamageBlows(ITroopBlows damage) { _damage = damage; }

        /// <summary>Null when nobody publishes them.</summary>
        public static IBlows Find() => Services.TryGet(out ITroopBlows damage) ? new DamageBlows(damage) : null;

        /// <summary>A default answer, with 0 hits to fell a man, tells <see cref="SafeBlows"/> to use the game's rule.</summary>
        public Blows Of(Troop striker, Troop struck, bool shot) =>
            _damage.TryGet(striker.Id, struck.Id, shot, out TroopBlows b) && b.ToFell >= 1f ? new Blows(b.ToFell, b.Spread, b.KnockOut, b.Spared) : default;
    }

    /// <summary>Which battles have had their loss of morale from surprise. One battle has several stages, and it counts once. Main thread; not saved yet.</summary>
    public sealed class BattleMemory
    {
        private readonly HashSet<string> _taken = new HashSet<string>();
        public bool Taken(string battleId) => _taken.Contains(battleId);
        public void Take(string battleId) => _taken.Add(battleId);
        /// <summary>When the last stage is over.</summary>
        public void Forget(string battleId) => _taken.Remove(battleId);
    }

    /// <summary>The only place that reads Map's battle settings. The level in Surprise is never used: each effect has its own field.</summary>
    public static class MapSettings
    {
        /// <summary>
        /// The plan for the battle this party is in, an ordinary one when Map says nothing. Asking changes nothing: whoever really fights
        /// it calls <see cref="BattleMemory.Take"/> with the id.
        /// </summary>
        /// <param name="roundsBefore">Rounds of this battle already fought, in all its stages.</param>
        /// <param name="gameFleeing">Who flees by the game's word, for a pursuit where Map doesn't say.</param>
        /// <param name="battleId">Null when Map says nothing.</param>
        public static BattlePlan Plan(string partyId, BattleMemory memory, out string battleId, int roundsBefore = 0, Who gameFleeing = Who.Nobody)
        {
            var plan = new BattlePlan { RoundsBefore = roundsBefore }; battleId = null;
            if (!TryGet(partyId, out BattleSetting s) || s.BattleId == null) return plan;
            battleId = s.BattleId;
            plan.Ground = GroundOf(s.Ground); plan.Surprised = WhoOf(s.Surprised);
            plan.SurpriseRounds = s.SurpriseRounds; plan.DefenderReady = s.DefenderReady; plan.AttackerReady = s.AttackerReady;
            plan.DefenderAllReady = AllReady(s.DefenderAllReady); plan.AttackerAllReady = AllReady(s.AttackerAllReady);
            plan.MoraleLoss = memory != null && memory.Taken(s.BattleId) ? 0f : s.SurpriseMorale;
            if (s.Stage != BattleStage.Skirmish) plan.SkirmishRounds = 0;
            if (s.Stage == BattleStage.Pursuit) plan.Fleeing = s.Fleeing != BattleSide.None ? WhoOf(s.Fleeing) : gameFleeing;
            return Inputs.Clean(plan);
        }

        private static bool TryGet(string partyId, out BattleSetting setting)
        {
            setting = default;
            try { return partyId != null && Services.TryGet(out IBattleSettings map) && map.TryGet(partyId, out setting); } catch (Exception) { return false; }
        }

        /// <summary>0 comes with a side that is all ready, where it doesn't matter, or means that Map doesn't know: then our own timing. Never "all ready at once".</summary>
        private static float? AllReady(float rounds) => rounds > 0f ? rounds : (float?)null;

        private static Ground GroundOf(BattleGround g) => g == BattleGround.Forest ? Ground.Forest : g == BattleGround.Crossing ? Ground.Crossing : g == BattleGround.Village ? Ground.Village : Ground.Open;
        private static Who WhoOf(BattleSide s) => s == BattleSide.Defender ? Who.Defender : s == BattleSide.Attacker ? Who.Attacker : Who.Nobody;
    }

    /// <summary>Our loss shares for Units: of the men gone for good, not the wounded. Not registered yet: the skeleton publishes nothing.</summary>
    public sealed class PublishedShares : ILossShares
    {
        /// <summary>The last battle's shares; the game side sets them before the battle's end is announced.</summary>
        public LossShares Last;

        public bool TryGet(string unitId, out float share)
        {
            share = unitId != null && Last != null ? Last.Of(unitId) : 0f;
            // 0 is a real answer only when others of its line were lost.
            return unitId != null && Last != null && Last.LineLost(unitId);
        }
    }
}
