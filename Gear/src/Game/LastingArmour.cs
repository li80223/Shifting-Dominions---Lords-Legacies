using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace OverhaulGear
{
    /// <summary>
    /// Heroes' damaged armour in a campaign: its condition goes into each battle, comes back out of it, is mended day by day and saved.
    /// Only there when settings.txt switches it on. If it fails, it stops for the session and armour counts as whole; the game goes on.
    /// The player pays a smith in the town and castle menu (DESIGN.md, section 19).
    /// </summary>
    public sealed class LastingArmour : CampaignBehaviorBase
    {
        private const string Player = "player";
        private const int First = (int)EquipmentIndex.Head, Last = (int)EquipmentIndex.Cape;

        private readonly GearBook _book = new GearBook();
        /// <summary>The heroes of the current battle by agent.</summary>
        private readonly Dictionary<int, Hero> _fighting = new Dictionary<int, Hero>();
        /// <summary>What got ruined in this battle, for one message after it.</summary>
        private readonly List<string> _ruined = new List<string>();
        /// <summary>The bill the menu shows now; a click pays this one or nothing.</summary>
        private RepairBill _shown;
        private bool _running;

        public LastingArmour() : base("OverhaulGear") { }

        public ArmourBook Armour => _book.Armour;

        public override void RegisterEvents()
        {
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, Launched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Try(DayPassed));
            CampaignEvents.PlayerInventoryExchangeEvent.AddNonSerializedListener(this, (bought, sold, trading) => Try(MatchPlayer));
            CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, () => Try(MatchPlayer));
        }

        private void Launched(CampaignGameStarter starter)
        {
            _running = true;
            Try(() =>
            {
                int gone = Armour.DropUnknown(id => Items.Find(id) != null);
                if (gone > 0) Debug.Print($"[OverhaulGear] {gone} damaged pieces are of items the game no longer has; forgotten.");
                MatchPlayer();
                // Behind the smithy in a town, behind the stash in a castle.
                AddMenu(starter, "town", 8);
                AddMenu(starter, "castle", 6);
            });
        }

        // ---- The smith ----

        private void AddMenu(CampaignGameStarter starter, string menu, int index) =>
            starter.AddGameMenuOption(menu, "overhaul_gear_mend", "{=!}{OVERHAUL_GEAR_MEND}", Offers, args => Try(() => Clicked(args)), false, index);

        /// <summary>Not shown when he can do nothing for the party.</summary>
        private bool Offers(MenuCallbackArgs args)
        {
            _shown = null;
            bool show = false;
            Try(() =>
            {
                RepairBill bill = Bill();
                if (bill == null || bill.Lines.Count == 0) return;
                int gold = Hero.MainHero.Gold;
                args.optionLeaveType = GameMenuOption.LeaveType.Craft;
                args.Text.SetTextVariable("OVERHAUL_GEAR_MEND", $"Have armour mended{(bill.InPart ? " in part" : "")} ({bill.Total} denars)");
                args.Tooltip = new TextObject("{=!}{TIP}").SetTextVariable("TIP", bill.Tooltip(gold));
                args.IsEnabled = gold >= bill.Total;
                _shown = bill;
                show = true;
            });
            return show;
        }

        private void Clicked(MenuCallbackArgs args)
        {
            RepairBill shown = _shown, now = Bill();
            _shown = null; // one click, one payment
            if (now == null) return;
            Settlement place = Settlement.CurrentSettlement;
            switch (now.Settle(Armour, shown, Hero.MainHero.Gold, cost => GiveGoldAction.ApplyForCharacterToSettlement(Hero.MainHero, place, cost)))
            {
                case Settled.Done: Show(now.InPart ? "Your armour is mended as far as this smith can." : "Your armour is mended."); break;
                case Settled.PriceChanged: Show("The price has changed. Nothing was mended or paid."); break;
                case Settled.TooPoor: Show("You can't pay for this. Nothing was mended."); break;
            }
            GameMenu.SwitchToMenu(args.MenuContext.GameMenu.StringId); // shows the menu afresh, without the line or with the new price
        }

        /// <summary>For what the player and his clan's heroes in the party wear. Null outside towns and castles.</summary>
        private RepairBill Bill()
        {
            Settlement place = Settlement.CurrentSettlement;
            if (place == null || !place.IsFortification || !Armour.Pieces.Any(p => p.Household == Player)) return null;
            MatchPlayer();
            var jobs = new List<RepairJob>();
            foreach (TroopRosterElement e in MobileParty.MainParty.MemberRoster.GetTroopRoster())
                if (e.Character?.HeroObject is Hero hero && hero.Clan == Clan.PlayerClan) jobs.AddRange(Jobs(Armour, hero.StringId, hero.Name?.ToString(), hero.BattleEquipment));
            return new RepairBill(jobs, SmithTier(place));
        }

        public static IEnumerable<RepairJob> Jobs(ArmourBook book, string heroId, string name, Equipment equipment)
        {
            foreach (WornSlot s in WornBy(heroId, equipment))
            {
                WornPiece piece = book.On(heroId, s.Slot);
                if (piece == null || !piece.Kind.Equals(s.Kind)) continue;
                EquipmentElement worn = equipment[s.Slot];
                yield return new RepairJob { Piece = piece, Wearer = name, Name = NameOf(worn), Price = worn.ItemValue, Points = BattleArmour.AllPoints(worn.Item, (EquipmentIndex)s.Slot), Tier = (int)worn.Item.Tier + 1 };
            }
        }

        private static string NameOf(EquipmentElement piece) => piece.GetModifiedItemName()?.ToString() ?? piece.Item.StringId;

        /// <summary>Back on the map: says once what got ruined, and nothing when nothing did.</summary>
        public void AfterBattle()
        {
            if (_ruined.Count == 0) return;
            string text = "Armour ruined: " + string.Join("; ", _ruined) + ". A smith in a town or castle can mend it.";
            _ruined.Clear();
            Show(text);
        }

        private static void Show(string text) => InformationManager.DisplayMessage(new InformationMessage(text));

        // ---- Battles ----

        /// <summary>A battle starts. False when its damage isn't kept: only real battles of the campaign count, no arena, tournament or walk through a town.</summary>
        public bool Begin()
        {
            _fighting.Clear();
            if (!_running || MobileParty.MainParty?.MapEvent == null) return false;
            Try(MatchPlayer);
            return _running;
        }

        /// <summary>What a newcomer's armour is like, by slot from the helmet on and by spot; null = whole.</summary>
        public float[][] Meet(Agent agent)
        {
            _fighting.Remove(agent.Index);
            float[][] start = null;
            Try(() =>
            {
                Hero hero = (agent.Character as CharacterObject)?.HeroObject;
                if (hero == null) return;
                _fighting[agent.Index] = hero;
                start = Conditions(Armour, hero.StringId, WornBy(hero.StringId, agent.SpawnEquipment));
            });
            return start;
        }

        public static float[][] Conditions(ArmourBook book, string heroId, IEnumerable<WornSlot> worn)
        {
            float[][] all = null;
            foreach (WornSlot s in worn)
            {
                WornPiece piece = book.On(heroId, s.Slot);
                if (piece == null || !piece.Kind.Equals(s.Kind)) continue;
                all = all ?? new float[Last - First + 1][];
                all[s.Slot - First] = piece.Wear.Select(w => 1f - w).ToArray();
            }
            return all;
        }

        /// <summary>How his armour stands when his battle is over. A piece that isn't his own (borrowed for the scene) is left out.</summary>
        public void Keep(int agent, IEnumerable<(int Slot, string ItemId, int Spot, float Condition)> spots) => Try(() =>
        {
            if (!_fighting.TryGetValue(agent, out Hero hero)) return;
            string household = HouseholdOf(hero);
            var ruined = Keep(Armour, household, WornBy(hero.StringId, hero.BattleEquipment), spots);
            if (household != Player) return;
            foreach (var piece in ruined.GroupBy(r => r.Slot))
                _ruined.Add($"{hero.Name}'s {NameOf(hero.BattleEquipment[piece.Key])} ({string.Join(", ", piece.Select(r => RepairBill.SpotName(r.Spot)))})");
        });

        /// <summary>Returns the spots this battle ruined; those that were ruined before don't count.</summary>
        public static List<(int Slot, int Spot)> Keep(ArmourBook book, string household, IEnumerable<WornSlot> own, IEnumerable<(int Slot, string ItemId, int Spot, float Condition)> spots)
        {
            Dictionary<int, WornSlot> slots = own.ToDictionary(s => s.Slot);
            var ruined = new List<(int, int)>();
            foreach (var (slot, item, spot, condition) in spots)
            {
                if (!slots.TryGetValue(slot, out WornSlot worn) || worn.Kind.ItemId != item) continue;
                bool Gone() => RepairBill.Ruined(1f - book.Condition(worn.HeroId, slot, item, spot));
                bool before = Gone();
                book.Set(household, worn, spot, condition);
                if (!before && Gone()) ruined.Add((slot, spot));
            }
            return ruined;
        }

        // ---- The map ----

        private void DayPassed()
        {
            MatchPlayer();
            var heroes = Hero.AllAliveHeroes.ToDictionary(h => h.StringId);
            foreach (string lord in Armour.Pieces.Where(p => p.Household != Player).Select(p => p.Household).Distinct().ToList())
                if (heroes.TryGetValue(lord, out Hero hero)) Armour.Match(lord, WornBy(lord, hero.BattleEquipment), kind => 0);
                else Armour.Forget(lord);

            foreach (WornPiece piece in Armour.Pieces.ToList())
            {
                ItemObject item = Items.Find(piece.Kind.ItemId);
                Hero hero = piece.HeroId != null && heroes.TryGetValue(piece.HeroId, out Hero wearer) ? wearer : null;
                if (hero != null && hero.IsPrisoner || !BattleArmour.TryMade(item, out ArmourMade made)) continue;
                Settlement place = hero?.CurrentSettlement;
                // Lords leave their armour with the smith wherever they stay. The player decides and pays for himself.
                if (piece.Household != Player && place != null && place.IsFortification) Armour.Mend(piece, (int)item.Tier + 1, SmithTier(place));
                Armour.MendInField(piece, made, 1f);
            }
        }

        /// <summary>By our own rule. When Technology publishes what a place can mend, that goes here.</summary>
        private static int SmithTier(Settlement place) =>
            place.IsTown ? Supply.GearTier(Place.Town, place.Town.Prosperity) : place.IsCastle ? Supply.GearTier(Place.Castle, 0f) : 0;

        private void MatchPlayer()
        {
            if (Clan.PlayerClan == null || MobileParty.MainParty == null) return;
            var rosters = new List<ItemRoster> { MobileParty.MainParty.ItemRoster };
            rosters.AddRange(Settlement.All.Where(s => s.Stash != null && s.Stash.Count > 0).Select(s => s.Stash));
            var loose = new Dictionary<PieceKind, int>();
            foreach (ItemRoster roster in rosters)
                for (int i = 0; i < roster.Count; i++)
                {
                    ItemRosterElement e = roster.GetElementCopyAtIndex(i);
                    if (e.EquipmentElement.Item?.ArmorComponent == null) continue;
                    PieceKind kind = KindOf(e.EquipmentElement);
                    loose.TryGetValue(kind, out int n); loose[kind] = n + e.Amount;
                }
            Armour.Match(Player, Hero.AllAliveHeroes.Where(h => h.Clan == Clan.PlayerClan).SelectMany(h => WornBy(h.StringId, h.BattleEquipment)), kind => loose.TryGetValue(kind, out int n) ? n : 0);
        }

        private static string HouseholdOf(Hero hero) => hero.Clan != null && hero.Clan == Clan.PlayerClan ? Player : hero.StringId;

        public static PieceKind KindOf(EquipmentElement piece) => new PieceKind(piece.Item?.StringId, piece.ItemModifier?.StringId);

        public static IEnumerable<WornSlot> WornBy(string heroId, Equipment equipment)
        {
            for (int slot = First; equipment != null && slot <= Last; slot++)
                if (equipment[slot].Item?.ArmorComponent != null) yield return new WornSlot(heroId, slot, KindOf(equipment[slot]));
        }

        // ---- The save ----

        /// <summary>A list of strings is something the game saves for itself, so a save needs no types of ours. An error here must never reach the game.</summary>
        public override void SyncData(IDataStore store)
        {
            List<string> lines = null;
            if (store.IsSaving)
                try { lines = GearSave.Write(_book); }
                catch (Exception e) { Stop(e); }
            store.SyncData("gear", ref lines);
            if (!store.IsLoading) return;
            try
            {
                int bad = GearSave.Read(_book, lines);
                if (bad > 0) Debug.Print($"[OverhaulGear] {bad} lines of the save made no sense; that armour is whole.");
            }
            catch (Exception e) { Stop(e); }
        }

        private void Try(Action action)
        {
            if (!_running) return;
            try { action(); }
            catch (Exception e) { Stop(e); }
        }

        private void Stop(Exception e)
        {
            _running = false;
            Debug.Print("[OverhaulGear] damaged armour isn't followed any more in this session: " + e);
        }
    }
}
