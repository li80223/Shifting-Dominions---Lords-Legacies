using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace RegionMovement
{
    /// <summary>
    /// Something a party can do to another party in reach. The player's block list offers every action that is
    /// available for the chosen party; the AI will use the same actions later.
    /// Today there is one: <see cref="InteractAction"/>. Planned: ambush, attack, harass.
    /// </summary>
    public interface IBlockAction
    {
        /// <summary>Stable id, e.g. "interact", "ambush".</summary>
        string Id { get; }

        /// <summary>Button text, e.g. "Interact".</summary>
        string Label { get; }

        /// <summary>Whether <paramref name="actor"/> can do this to <paramref name="target"/> right now; if not, why (shown to the player).</summary>
        bool IsAvailable(MobileParty actor, MobileParty target, out string reason);

        /// <summary>Do it. Main thread only. Returns false if it couldn't happen after all.</summary>
        bool Execute(MobileParty actor, MobileParty target);
    }

    /// <summary>The registered actions, in the order the player sees them. Main thread only.</summary>
    public static class BlockActions
    {
        private static readonly List<IBlockAction> Actions = new List<IBlockAction> { new InteractAction() };

        public static IReadOnlyList<IBlockAction> All => Actions;

        public static void Register(IBlockAction action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            Actions.RemoveAll(a => a.Id == action.Id);
            Actions.Add(action);
        }

        public static void Unregister(string id) => Actions.RemoveAll(a => a.Id == id);

        /// <summary>The actions <paramref name="actor"/> can take against <paramref name="target"/> now.</summary>
        public static List<IBlockAction> AvailableFor(MobileParty actor, MobileParty target)
        {
            var list = new List<IBlockAction>();
            foreach (IBlockAction a in Actions)
                if (a.IsAvailable(actor, target, out _)) list.Add(a);
            return list;
        }
    }

    /// <summary>Walk up to the party: the game's normal encounter (talk, trade, attack, leave). Same block only.</summary>
    public sealed class InteractAction : IBlockAction
    {
        public string Id => "interact";
        public string Label => "Interact";

        public bool IsAvailable(MobileParty actor, MobileParty target, out string reason)
        {
            reason = null;
            if (actor == null || target == null || actor == target || !actor.IsActive || !target.IsActive) { reason = "not available"; return false; }
            if (actor.MapEvent != null || target.MapEvent != null) { reason = "in a battle"; return false; }
            if (actor.CurrentSettlement != null || target.CurrentSettlement != null) { reason = "inside a settlement"; return false; }
            int block = BlockEncounters.BlockOf(actor);
            if (block == 0 || block != BlockEncounters.BlockOf(target)) { reason = "not in your block"; return false; }
            if (FactionManager.IsAtWarAgainstFaction(actor.MapFaction, target.MapFaction) && !PartyStates.CanCatch(actor, target))
            {
                reason = "they slip away: " + PartyStates.Men(actor) + " men at speed " + actor.LastCalculatedBaseSpeed.ToString("0.0")
                         + " can't pin down " + PartyStates.Men(target) + " at " + target.LastCalculatedBaseSpeed.ToString("0.0");
                return false;
            }
            return true;
        }

        public bool Execute(MobileParty actor, MobileParty target)
        {
            if (!IsAvailable(actor, target, out _)) return false;
            if (actor != MobileParty.MainParty)
            {
                target.OnPartyInteraction(actor);
                return true;
            }
            // The game's contact call ignores the player when the target is already after them, so do its two steps here.
            (Game.Current.GameStateManager.ActiveState as MapState)?.OnMainPartyEncounter();
            EncounterManager.StartPartyEncounter(actor.Party, (target.AttachedTo ?? target).Party);
            return true;
        }
    }
}
