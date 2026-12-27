using System;
using System.Linq;
using OverhaulCampaignManager.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace OverhaulCampaignManager.Game
{
    /// <summary>Copies what the rules want to know out of the running campaign. It only reads; of the game models it asks only the one for the calendar.</summary>
    internal static class CampaignReader
    {
        public static float Today() => Calendar.ToRules(Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow, CampaignTime.DaysInYear);

        public static Snapshot Read(out int gold, out float prosperity)
        {
            var now = new Snapshot { Day = Today() };
            foreach (Kingdom k in Kingdom.All.Where(k => !k.IsEliminated))
                now.Realms.Add(new Realm { Id = k.StringId, Culture = k.Culture?.StringId, Leader = k.Leader?.StringId, Strength = k.CurrentTotalStrength, Enemies = Enemies(k) });
            // Clans of their own count once they hold land.
            foreach (Clan c in Clan.All.Where(c => c.Kingdom == null && !c.IsEliminated && !c.IsBanditFaction && c.Fiefs.Count > 0))
                now.Realms.Add(new Realm { Id = c.StringId, Culture = c.Culture?.StringId, Leader = c.Leader?.StringId, Strength = c.CurrentTotalStrength, FromRebellion = c.IsRebelClan, Enemies = Enemies(c) });

            prosperity = 0;
            foreach (Settlement s in Settlement.All.Where(s => s.Town != null && (s.IsTown || s.IsCastle)))
            {
                Town t = s.Town;
                prosperity += t.Prosperity;
                now.Places.Add(new Place
                {
                    Id = s.StringId, Owner = s.MapFaction?.StringId, Culture = s.Culture?.StringId, IsTown = s.IsTown, Loyalty = t.Loyalty,
                    FoodDays = t.FoodStocks > 0 ? 30 : 0, Militia = (int)s.Militia, Garrison = t.GarrisonParty?.Party.NumberOfHealthyMembers ?? 0,
                    BesiegedDays = s.SiegeEvent == null ? 0 : Calendar.ToRules(s.SiegeEvent.SiegeStartTime.ElapsedDaysUntilNow, CampaignTime.DaysInYear)
                });
            }

            Hero me = Hero.MainHero;
            gold = me.Gold;
            int men = Clan.PlayerClan.WarPartyComponents.Where(p => p.MobileParty != null).Select(p => p.MobileParty)
                .Concat(new[] { MobileParty.MainParty }).Where(p => p != null).Distinct().Sum(p => p.Party.NumberOfHealthyMembers);
            now.Player = new PlayerView
            {
                Realm = Clan.PlayerClan.Kingdom?.StringId,
                Reading = new PlayerReading(now.Day, men, men, 0, Clan.PlayerClan.Fiefs.Count > 0, me.IsPrisoner)
            };
            now.MasterlessMen = MobileParty.AllBanditParties.Sum(p => p.Party.NumberOfHealthyMembers);
            return now;
        }

        private static System.Collections.Generic.List<string> Enemies(IFaction f) =>
            f.FactionsAtWarWith.Where(e => !e.IsBanditFaction && !e.IsEliminated).Select(e => e.StringId).ToList();
    }
}
