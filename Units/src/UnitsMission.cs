using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulUnits
{
    /// <summary>In a campaign battle, gives each soldier of a followed party his unit and notes who falls.</summary>
    public sealed class UnitsMission : MissionBehavior
    {
        private readonly BattleRoll _roll;

        public UnitsMission(BattleRoll roll)
        {
            _roll = roll;
            _roll.StartField();
        }

        public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (!agent.IsHuman || !(agent.Origin?.BattleCombatant is PartyBase party) || party.MapEvent == null) return;
            BasicCharacterObject troop = agent.Origin.Troop;
            string id = party.MobileParty?.StringId;
            if (id != null && troop != null && !troop.IsHero) _roll.Place(agent.Index, id, troop.StringId);
        }

        public override void OnRemoveBehavior()
        {
            base.OnRemoveBehavior();
            _roll.StartField(); // agent numbers mean nothing outside the battle; the losses stay until the next look
        }

        public override void OnAgentRemoved(Agent affected, Agent affector, AgentState state, KillingBlow blow)
        {
            if (affected == null || !affected.IsHuman) return;
            if (state == AgentState.Killed) _roll.Killed(affected.Index);
            else if (state == AgentState.Unconscious) _roll.Wounded(affected.Index);
            else if (state == AgentState.Routed) _roll.Routed(affected.Index);
        }
    }
}
