using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;

namespace OverhaulUnits
{
    /// <summary>
    /// Promotes the units of the player's parties by itself when their training allows it and the game's price can be paid.
    /// Asks only where a unit with the player can go two ways. The one place in the module that turns men into better men.
    /// </summary>
    public sealed class Promotions
    {
        private readonly UnitTracker _tracker;
        /// <summary>When a put-off question may be asked again, by unit. Not saved: after loading it may be asked at once.</summary>
        private readonly Dictionary<int, double> _askAgain = new Dictionary<int, double>();
        /// <summary>What each unit is waiting for, so that it is said only once.</summary>
        private readonly Dictionary<int, string> _waiting = new Dictionary<int, string>();

        public Promotions(UnitTracker tracker) { _tracker = tracker; }

        /// <summary>
        /// Every hour of campaign time; does something only after a day or a battle. Time stands still in battles, the party screen
        /// and conversations, so the rosters are nobody else's at this moment.
        /// </summary>
        public void HourPassed()
        {
            if (!_tracker.PromotionsDue || !UnitsNow.Promoting) return;
            _tracker.Update();
            _tracker.PromotionsDue = false;
            foreach (MobileParty p in UnitTracker.Followed())
            {
                if (p.MapEvent != null || !p.IsActive) continue;
                foreach (UnitView u in _tracker.Store.InParty(p.StringId)) Consider(p, u);
            }
            foreach (int gone in _waiting.Keys.Where(n => _tracker.Store.Find(n) == null).ToList()) _waiting.Remove(gone);
        }

        private void Consider(MobileParty p, UnitView u)
        {
            CharacterObject troop = GameTroops.Character(u.TroopId);
            if (troop == null || troop.UpgradeTargets.Length == 0) return;
            if (!troop.UpgradeTargets.Any(t => _tracker.Store.RiseOf(u.Number, t.StringId, _tracker.Troops) != null)) { _waiting.Remove(u.Number); return; }
            List<CharacterObject> ways = Ways(p, troop);
            if (ways.Count == 0) { Wait(p, u, "a leader with the Veterans' Respect perk"); return; }

            CharacterObject to = ways.Count == 1 ? ways[0] : ways.FirstOrDefault(w => w.StringId == u.Path);
            if (to == null && !p.IsMainParty)
            {
                // Away from the player, their captain picks the way the game itself would.
                PartyTroopUpgradeModel model = Campaign.Current.Models.PartyTroopUpgradeModel;
                to = ways.OrderByDescending(w => model.GetUpgradeChanceForTroopUpgrade(p.Party, troop, Array.IndexOf(troop.UpgradeTargets, w))).First();
                _tracker.Store.SetPath(u.Number, to.StringId, _tracker.Troops);
            }
            if (to == null) { Ask(u, troop, ways, false); return; }
            Rise rise = _tracker.Store.RiseOf(u.Number, to.StringId, _tracker.Troops);
            if (rise != null) Raise(p, u, troop, to, rise);
        }

        /// <summary>The troops these men may become under the game's own rule that bandits only serve honestly under some leaders.</summary>
        private static List<CharacterObject> Ways(MobileParty p, CharacterObject troop) =>
            troop.UpgradeTargets.Where(t => t != null && Campaign.Current.Models.PartyTroopUpgradeModel.DoesPartyHaveRequiredPerksForUpgrade(p.Party, troop, t, out _)).ToList();

        private void Raise(MobileParty p, UnitView u, CharacterObject from, CharacterObject to, Rise rise)
        {
            TroopRoster men = p.MemberRoster;
            int line = men.FindIndexOfTroop(from), way = Array.IndexOf(from.UpgradeTargets, to);
            if (line < 0 || men.GetElementNumber(line) < rise.Men || men.GetElementWoundedNumber(line) < rise.Wounded) return; // the next look will tell

            PartyWageModel wages = Campaign.Current.Models.PartyWageModel;
            int raise = rise.Men * (wages.GetCharacterWage(to) - wages.GetCharacterWage(from));
            if (raise > 0 && p.HasLimitedWage() && p.TotalWage + raise > p.PaymentLimit) { Wait(p, u, "a higher wage limit"); return; }

            // The game's price, paid by whoever the game has pay for it. Nobody to pay means nothing to pay, as in the game.
            int price = Math.Max(0, from.GetUpgradeGoldCost(p.Party, way)) * rise.Men;
            Hero payer = p.Party.Owner != null && p.Party.Owner.IsAlive ? p.Party.Owner : p.LeaderHero != null && p.LeaderHero.IsAlive ? p.LeaderHero : null;
            int kept = payer == Hero.MainHero ? UnitRules.WageDaysKept * MobileParty.MainParty.TotalWage : 0;
            if (payer != null && price > 0 && payer.Gold - kept < price)
            {
                Wait(p, u, price + " denars" + (kept > 0 ? $" beyond the {kept} kept for wages" : ""));
                return;
            }

            // As in the game, only the player's own party has to bring the horses.
            ItemCategory needed = p.IsMainParty ? to.UpgradeRequiresItemFromCategory : null;
            List<ItemRosterElement> horses = needed == null ? null : Unlocked(p.ItemRoster, needed);
            if (needed != null && horses.Sum(h => h.Amount) < rise.Men)
            {
                Wait(p, u, $"{rise.Men} x {needed.GetName()} (you have {horses.Sum(h => h.Amount)} not locked)");
                return;
            }

            if (payer != null && price > 0) GiveGoldAction.ApplyBetweenCharacters(payer, null, price, true);
            if (needed != null) Take(p.ItemRoster, horses, rise.Men);
            Move(men, from, to, rise.Men, rise.Wounded, from.GetUpgradeXpCost(p.Party, way));
            Unit now = _tracker.Store.Promote(rise, _tracker.Troops, CampaignTime.Now.ToDays);
            _waiting.Remove(u.Number);
            _askAgain.Remove(u.Number);
            Tell(p, u, to, rise, now, price, needed);

            // The same skill experience as for the game's own upgrades. In the player's party it follows from the event, which quests also use.
            if (p.IsMainParty) CampaignEventDispatcher.Instance.OnPlayerUpgradedTroops(from, to, rise.Men);
            else if (payer != null) SkillLevelingManager.OnUpgradeTroops(p.Party, from, to, rise.Men);
        }

        /// <summary>Turns men of one troop into another in a roster. Never changes how many there are, nor how many are wounded.</summary>
        public static void Move(TroopRoster men, CharacterObject from, CharacterObject to, int count, int wounded, int experienceEach)
        {
            int line = men.FindIndexOfTroop(from);
            men.SetElementXp(line, (int)Math.Max(0, men.GetElementXp(line) - (long)experienceEach * count));
            men.AddToCounts(from, -count, false, -wounded);
            men.AddToCounts(to, count, false, wounded);
        }

        /// <summary>Items of a category the player hasn't locked, cheapest first.</summary>
        private static List<ItemRosterElement> Unlocked(ItemRoster items, ItemCategory category)
        {
            var locked = new HashSet<string>(Campaign.Current.GetCampaignBehavior<IViewDataTracker>()?.GetInventoryLocks() ?? new string[0]);
            return items.Where(i => i.EquipmentElement.Item?.ItemCategory == category && i.Amount > 0
                    && !locked.Contains(i.EquipmentElement.Item.StringId + (i.EquipmentElement.ItemModifier?.StringId ?? "")))
                .OrderBy(i => i.EquipmentElement.ItemValue).ToList();
        }

        private static void Take(ItemRoster items, List<ItemRosterElement> from, int count)
        {
            foreach (ItemRosterElement i in from)
            {
                int n = Math.Min(count, i.Amount);
                if (n <= 0) return;
                items.AddToCounts(i.EquipmentElement, -n);
                count -= n;
            }
        }

        // ---- Talking to the player ----

        private static void Tell(MobileParty p, UnitView u, CharacterObject to, Rise rise, Unit now, int price, ItemCategory horses)
        {
            string where = p.IsMainParty ? "" : $" ({p.Name})", cost = price > 0 ? $", for {price} denars" : "";
            if (horses != null) cost += $" and {rise.Men} x {horses.GetName()}";
            SubModule.Show(rise.Whole
                ? $"{u.Name}{where}: now {to.Name}, {rise.Men} men{cost}"
                : $"{rise.Men} men of {u.Name}{where} have proven themselves and serve as {to.Name} in {now?.Name ?? "a unit of their own"}{cost}", false);
        }

        private void Wait(MobileParty p, UnitView u, string what)
        {
            bool said = _waiting.ContainsKey(u.Number);
            _waiting[u.Number] = what;
            if (!said && p.IsMainParty) SubModule.Show($"{u.Name}: ready for promotion, but it needs {what}", false);
        }

        private void Ask(UnitView u, CharacterObject troop, List<CharacterObject> ways, bool now)
        {
            double day = CampaignTime.Now.ToDays;
            if (!now && _askAgain.TryGetValue(u.Number, out double when) && day < when) return;
            if (!now && (InformationManager.IsAnyInquiryActive() || !(GameStateManager.Current?.ActiveState is MapState)))
            {
                _tracker.PromotionsDue = true; // one question at a time
                return;
            }
            if (!now)
            {
                _askAgain[u.Number] = day + UnitRules.AskAgainDays;
                _waiting[u.Number] = "your word on which way to go";
            }
            var list = ways.Select(w => new InquiryElement(w.StringId, w.Name.ToString(), new CharacterImageIdentifier(CharacterCode.CreateFrom(w)), true,
                $"Tier {w.Tier}" + (w.UpgradeRequiresItemFromCategory == null ? "" : $"\nEach man needs: {w.UpgradeRequiresItemFromCategory.GetName()}"))).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData("The way ahead for " + u.Name,
                $"These {troop.Name} can go more than one way. The unit will remember your choice and be promoted when it is ready and the price can be paid.",
                list, true, 1, 1, "Choose", "Later", chosen =>
                {
                    if (chosen == null || chosen.Count == 0) return;
                    if (!_tracker.Store.SetPath(u.Number, (string)chosen[0].Identifier, _tracker.Troops)) return; // the unit has changed or gone meanwhile
                    _waiting.Remove(u.Number);
                    _tracker.PromotionsDue = true;
                }, null, "", false), true, false);
        }

        /// <summary>Lets the player choose or change a unit's way at any time. False when there is only one, or none.</summary>
        public bool AskNow(int number)
        {
            UnitView u = _tracker.Store.Find(number);
            CharacterObject troop = u == null ? null : GameTroops.Character(u.TroopId);
            if (troop == null) return false;
            List<CharacterObject> ways = Ways(MobileParty.MainParty, troop);
            if (ways.Count < 2) return false;
            Ask(u, troop, ways, true);
            return true;
        }

        /// <summary>What comes next for a unit, in a line or two.</summary>
        public string Outlook(UnitView u)
        {
            CharacterObject troop = GameTroops.Character(u.TroopId);
            if (troop == null || troop.UpgradeTargets.Length == 0) return "The best of their kind";
            CharacterObject path = troop.UpgradeTargets.FirstOrDefault(t => t.StringId == u.Path);
            string next = path != null ? path.Name.ToString() : string.Join(" or ", troop.UpgradeTargets.Select(t => t.Name.ToString()));
            float need = (path != null ? new[] { path } : troop.UpgradeTargets).Min(t => UnitRules.TrainingFor(troop.Tier, t.Tier));
            bool warband = UnitRules.StyleOf(u.CultureId, _tracker.Troops.Find(u.TroopId)?.Hired ?? false) == UnitStyle.Warband;
            string state = _waiting.TryGetValue(u.Number, out string what) ? "Waiting for " + what
                : u.Training < need ? $"Needs training {need:P0}" + (warband ? ", learned only in battle" : "")
                : warband && !u.Blooded ? "Ready after the next battle" : "Ready";
            return "Next: " + next + "\n" + state;
        }
    }
}
