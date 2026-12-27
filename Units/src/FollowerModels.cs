using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Localization;

namespace OverhaulUnits
{
    /// <summary>Followers ask for a share of the price the game would set. Wraps whatever model was active.</summary>
    public sealed class FollowerPriceModel : CompanionHiringPriceCalculationModel
    {
        public override int GetCompanionHiringPrice(Hero companion) =>
            Math.Max(1, (int)(BaseModel.GetCompanionHiringPrice(companion) * UnitRules.FollowerPriceShare(Clan.PlayerClan?.Tier ?? 0)));
    }

    /// <summary>Lets the player have more followers. Everything else is passed on to whatever model was active.</summary>
    public sealed class FollowerLimitModel : ClanTierModel
    {
        public override int GetCompanionLimit(Clan clan) =>
            BaseModel.GetCompanionLimit(clan) + (clan == Clan.PlayerClan ? UnitRules.ExtraFollowers : 0);

        public override int MinClanTier => BaseModel.MinClanTier;
        public override int MaxClanTier => BaseModel.MaxClanTier;
        public override int MercenaryEligibleTier => BaseModel.MercenaryEligibleTier;
        public override int VassalEligibleTier => BaseModel.VassalEligibleTier;
        public override int BannerEligibleTier => BaseModel.BannerEligibleTier;
        public override int RebelClanStartingTier => BaseModel.RebelClanStartingTier;
        public override int CompanionToLordClanStartingTier => BaseModel.CompanionToLordClanStartingTier;
        public override int CalculateInitialRenown(Clan clan) => BaseModel.CalculateInitialRenown(clan);
        public override int CalculateInitialInfluence(Clan clan) => BaseModel.CalculateInitialInfluence(clan);
        public override int CalculateTier(Clan clan) => BaseModel.CalculateTier(clan);
        public override (ExplainedNumber, bool) HasUpcomingTier(Clan clan, out TextObject extraExplanation, bool includeDescriptions = false) =>
            BaseModel.HasUpcomingTier(clan, out extraExplanation, includeDescriptions);
        public override int GetRequiredRenownForTier(int tier) => BaseModel.GetRequiredRenownForTier(tier);
        public override int GetPartyLimitForTier(Clan clan, int clanTierToCheck) => BaseModel.GetPartyLimitForTier(clan, clanTierToCheck);
    }
}
