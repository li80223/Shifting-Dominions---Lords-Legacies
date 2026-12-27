using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace OverhaulUnits
{
    /// <summary>
    /// Keeps the game from upgrading troops in the parties whose units we promote. Everyone else's upgrades, and every price, are passed on
    /// to whatever model was active.
    /// </summary>
    public sealed class UpgradeModel : PartyTroopUpgradeModel
    {
        private static bool Ours(PartyBase party) => UnitsNow.Promoting && UnitTracker.Follows(party?.MobileParty);

        // The game's daily upgrades ask this first, for every party.
        public override bool IsTroopUpgradeable(PartyBase party, CharacterObject character) =>
            !Ours(party) && BaseModel.IsTroopUpgradeable(party, character);

        public override bool CanPartyUpgradeTroopToTarget(PartyBase party, CharacterObject character, CharacterObject target) =>
            !Ours(party) && BaseModel.CanPartyUpgradeTroopToTarget(party, character, target);

        public override bool DoesPartyHaveRequiredItemsForUpgrade(PartyBase party, CharacterObject upgradeTarget) =>
            BaseModel.DoesPartyHaveRequiredItemsForUpgrade(party, upgradeTarget);
        public override bool DoesPartyHaveRequiredPerksForUpgrade(PartyBase party, CharacterObject character, CharacterObject upgradeTarget, out PerkObject requiredPerk) =>
            BaseModel.DoesPartyHaveRequiredPerksForUpgrade(party, character, upgradeTarget, out requiredPerk);
        public override ExplainedNumber GetGoldCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget) =>
            BaseModel.GetGoldCostForUpgrade(party, characterObject, upgradeTarget);
        public override int GetXpCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget) =>
            BaseModel.GetXpCostForUpgrade(party, characterObject, upgradeTarget);
        public override int GetSkillXpFromUpgradingTroops(PartyBase party, CharacterObject troop, int numberOfTroops) =>
            BaseModel.GetSkillXpFromUpgradingTroops(party, troop, numberOfTroops);
        public override float GetUpgradeChanceForTroopUpgrade(PartyBase party, CharacterObject troop, int upgradeTargetIndex) =>
            BaseModel.GetUpgradeChanceForTroopUpgrade(party, troop, upgradeTargetIndex);
    }

    /// <summary>
    /// Closes the party screen's upgrade buttons, which don't ask the model above. The screen has a switch for this that the game
    /// uses itself in some quests; the second patch refuses the command in case anything still sends it.
    /// </summary>
    public static class UpgradeButtons
    {
        public static void Apply(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(PartyScreenLogic), nameof(PartyScreenLogic.Initialize)),
                prefix: new HarmonyMethod(typeof(UpgradeButtons), nameof(BeforeInitialize)));
            harmony.Patch(AccessTools.Method(typeof(PartyScreenLogic), nameof(PartyScreenLogic.ValidateCommand)),
                prefix: new HarmonyMethod(typeof(UpgradeButtons), nameof(BeforeValidateCommand)));
        }

        public static void BeforeInitialize(ref PartyScreenLogicInitializationData initializationData)
        {
            if (UnitsNow.Promoting) initializationData.IsTroopUpgradesDisabled = true;
        }

        public static bool BeforeValidateCommand(PartyScreenLogic.PartyCommand command, ref bool __result)
        {
            if (!UnitsNow.Promoting || command == null || command.Code != PartyScreenLogic.PartyCommandCode.UpgradeTroop) return true;
            MBInformationManager.AddQuickInformation(new TextObject("{=!}Units are promoted by themselves when they are trained enough."));
            __result = false;
            return false;
        }
    }
}
