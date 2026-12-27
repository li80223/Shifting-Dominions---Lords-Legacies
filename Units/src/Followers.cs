using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;

namespace OverhaulUnits
{
    /// <summary>
    /// Finding and hiring followers from a menu, wherever they are. Someone in the same place joins at once;
    /// others travel to the party by the game's own delayed travel, which the game saves itself.
    /// </summary>
    public static class Followers
    {
        internal static Promotions Promotions;
        /// <summary>The unit whose way the player wants to choose, once the list has closed.</summary>
        private static int _chosen;

        private sealed class Offer
        {
            public Hero Hero;
            public int Price;
            public double Hours;
            public bool Here;
        }

        public static void AddMenus(CampaignGameStarter starter)
        {
            foreach (string menu in new[] { "town", "castle", "village" })
            {
                starter.AddGameMenuOption(menu, "overhaul_units_followers", "{=!}Find followers", args =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Conversation;
                    return true;
                }, args => Guard(ShowOffers), false, 1);
                starter.AddGameMenuOption(menu, "overhaul_units_list", "{=!}Review your units", args =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.TroopSelection;
                    return UnitsNow.InParty(MobileParty.MainParty?.StringId).Length > 0;
                }, args => Guard(ShowUnits), false, 2);
            }
        }

        private static void Guard(Action action)
        {
            try { action(); }
            catch (Exception e) { SubModule.Fail("that didn't work", e); }
        }

        // The same people the game lets the player hire by talking to them, wherever they are staying.
        private static bool ForHire(Hero h) =>
            h != null && h.IsWanderer && h.IsActive && !h.IsPrisoner && h.CompanionOf == null && h.PartyBelongedTo == null && h.CurrentSettlement != null;

        private static List<Offer> Offers()
        {
            MobileParty party = MobileParty.MainParty;
            CompanionHiringPriceCalculationModel prices = Campaign.Current.Models.CompanionHiringPriceCalculationModel;
            return Hero.AllAliveHeroes.Where(ForHire)
                .Select(h => new Offer { Hero = h, Here = h.CurrentSettlement == party.CurrentSettlement, Hours = h.CurrentSettlement == party.CurrentSettlement ? 0 : TravelHours(party, h.CurrentSettlement) })
                .OrderBy(o => o.Hours).ThenBy(o => o.Hero.StringId, StringComparer.Ordinal)
                .Take(UnitRules.FollowersListed)
                .Select(o => { o.Price = prices.GetCompanionHiringPrice(o.Hero); return o; })
                .ToList();
        }

        /// <summary>The game's own travel time for someone joining a party (its model needs a clan, which a wanderer doesn't have yet).</summary>
        private static double TravelHours(MobileParty party, Settlement from)
        {
            DelayedTeleportationModel model = Campaign.Current.Models.DelayedTeleportationModel;
            var by = Clan.PlayerClan.HasNavalNavigationCapability ? MobileParty.NavigationType.All : MobileParty.NavigationType.Default;
            float most = model.MaximumDistanceForDelayAsDays * Campaign.Current.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay;
            float distance = DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, from, by);
            return Math.Max(0, Math.Min(distance, most)) * model.DefaultTeleportationSpeed;
        }

        private static int Room => Clan.PlayerClan.CompanionLimit - Clan.PlayerClan.Companions.Count;

        private static void ShowOffers()
        {
            List<Offer> offers = Offers();
            if (offers.Count == 0) { SubModule.Show("nobody is looking for a leader just now", false); return; }
            int gold = Hero.MainHero.Gold, room = Room;
            var list = offers.Select(o => new InquiryElement(o, Title(o), new CharacterImageIdentifier(CharacterCode.CreateFrom(o.Hero.CharacterObject)),
                room > 0 && o.Price <= gold, Hint(o) + (room <= 0 ? "\nYou have as many followers as you can lead." : o.Price > gold ? "\nYou can't afford this." : ""))).ToList();
            string about = $"You have {gold} denars and room for {Math.Max(0, room)} more followers. Those further away are paid now and will travel to you.";
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData("Find followers", about, list, true, 0, Math.Max(1, room),
                "Hire", "Leave", chosen => Guard(() => Hire(chosen.Select(c => (Offer)c.Identifier))), null, "", false), true, false);
        }

        private static string Title(Offer o) =>
            $"{o.Hero.Name}, {o.Hero.CurrentSettlement.Name}{(o.Here ? "" : $" ({o.Hours / 24:0.0} days)")}: {o.Price} denars";

        private static string Hint(Offer o)
        {
            IEnumerable<string> skills = Skills.All.Select(s => (Skill: s, Value: o.Hero.GetSkillValue(s))).Where(s => s.Value > 0)
                .OrderByDescending(s => s.Value).Take(4).Select(s => s.Skill.Name + " " + s.Value);
            Role best = FollowerSearch.BestAs(Roles(o.Hero));
            return $"{o.Hero.Culture?.Name}, aged {(int)o.Hero.Age}\n" + (best == Role.None ? "" : "Best as " + best.ToString().ToLowerInvariant() + "\n") + string.Join("\n", skills);
        }

        /// <summary>What someone could do for the party. The game says which skills belong to weapons, since other modules change those.</summary>
        private static Dictionary<Role, int> Roles(Hero h)
        {
            int Best(params SkillObject[] skills) => skills.Max(s => h.GetSkillValue(s));
            var shooting = new[] { DefaultSkills.Bow, DefaultSkills.Crossbow, DefaultSkills.Throwing };
            int fighting = Skills.All.Where(s => (s.Attributes?.Contains(DefaultCharacterAttributes.Vigor) ?? false)).Select(h.GetSkillValue).DefaultIfEmpty(0).Max();
            return new Dictionary<Role, int>
            {
                [Role.Captain] = Best(DefaultSkills.Leadership, DefaultSkills.Tactics), [Role.Scout] = Best(DefaultSkills.Scouting), [Role.Surgeon] = Best(DefaultSkills.Medicine),
                [Role.Quartermaster] = Best(DefaultSkills.Steward), [Role.Engineer] = Best(DefaultSkills.Engineering), [Role.Trader] = Best(DefaultSkills.Trade),
                [Role.Rogue] = Best(DefaultSkills.Roguery), [Role.Archer] = Best(shooting), [Role.Fighter] = fighting
            };
        }

        private static void Hire(IEnumerable<Offer> chosen)
        {
            MobileParty party = MobileParty.MainParty;
            foreach (Offer o in chosen)
            {
                Hero hero = o.Hero;
                if (!ForHire(hero)) { SubModule.Show(hero.Name + " is no longer looking", false); continue; }
                if (Room <= 0) { SubModule.Show("you have as many followers as you can lead", true); break; }
                if (Hero.MainHero.Gold < o.Price) { SubModule.Show("you can't afford " + hero.Name + " as well", true); continue; }

                // The same steps as hiring in conversation.
                hero.SetHasMet();
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, hero, o.Price);
                AddCompanionAction.Apply(Clan.PlayerClan, hero);
                if (o.Here)
                {
                    LocationComplex.Current?.RemoveCharacterIfExists(hero);
                    AddHeroToPartyAction.Apply(hero, party);
                }
                else
                {
                    TeleportHeroAction.ApplyDelayedTeleportToParty(hero, party);
                    SubModule.Show($"{hero.Name} is on the way and should reach you in about {o.Hours / 24:0.0} days", false);
                }
            }
            var menu = Campaign.Current.CurrentMenuContext;
            if (menu != null) Campaign.Current.GameMenuManager.RefreshMenuOptions(menu);
        }

        internal static void Forget() => _chosen = 0;

        /// <summary>Asks about the unit picked from the list. Not from the list's own button, whose window is still open then.</summary>
        internal static void AfterList()
        {
            if (_chosen == 0 || InformationManager.IsAnyInquiryActive()) return;
            int unit = _chosen;
            _chosen = 0;
            Guard(() =>
            {
                if (Promotions != null && !Promotions.AskNow(unit)) SubModule.Show("that unit has no choice to make", false);
            });
        }

        private static void ShowUnits()
        {
            var list = UnitsNow.InParty(MobileParty.MainParty.StringId).Select(u =>
            {
                CharacterObject troop = GameTroops.Character(u.TroopId);
                return new InquiryElement(u.Number, Describe(u), troop == null ? null : new CharacterImageIdentifier(CharacterCode.CreateFrom(troop)), true,
                    $"{u.Men} of {u.FullStrength} men, {u.Wounded} wounded\nTraining {u.Training:P0}\nTier {u.GearTier}\n" + Promotions?.Outlook(u));
            }).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData("Your units", "Everyone but you and your followers serves in one of these. "
                + "Units are promoted by themselves. Pick one to choose its way ahead, where it has more than one.",
                list, true, 0, 1, "Done", "", chosen => Guard(() =>
                {
                    if (chosen == null || chosen.Count == 0 || Promotions == null) return;
                    _chosen = (int)chosen[0].Identifier;
                }), null, "", false), true, false);
        }

        internal static string Describe(UnitView u) =>
            $"{u.Name}: {GameTroops.Character(u.TroopId)?.Name?.ToString() ?? u.TroopId}, {u.Men}/{u.FullStrength}";
    }
}
