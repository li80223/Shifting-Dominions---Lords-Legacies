using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace OverhaulUnits
{
    /// <summary>Joins the units to the campaign: its events, its clock and its save. If it fails, units stop and the game goes on.</summary>
    public sealed class OverhaulUnitsBehavior : CampaignBehaviorBase
    {
        private readonly UnitTracker _tracker = new UnitTracker();
        private readonly Promotions _promotions;
        private bool _running;

        public OverhaulUnitsBehavior() : base("OverhaulUnits") { _promotions = new Promotions(_tracker); }

        public UnitTracker Tracker => _tracker;
        public Promotions Promotions => _promotions;

        public override void RegisterEvents()
        {
            // The later of the two launch events: the game calls the newest listener first, so at the earlier one its own menus don't exist yet.
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, Launched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Try(_tracker.DayPassed));
            CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, party => Try(() => _tracker.LordsDay(party)));
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, (party, by) => Try(() => _tracker.Destroyed(party)));
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => Try(_promotions.HourPassed));
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, battle => Try(() => _tracker.BattleEnded(battle)));
            CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, Update);
        }

        private void Launched(CampaignGameStarter starter)
        {
            Followers.AddMenus(starter);
            _running = true;
            Try(_tracker.Launched);
            UnitsNow.Promoting = SubModule.ButtonsClosed;
            if (!SubModule.ButtonsClosed) SubModule.Show("promotion is off, so the game's own upgrades apply (see Reports\\promotion-error.txt)", true);
            Update();
        }

        public void Update() => Try(_tracker.Update);

        private void Try(Action action)
        {
            if (!_running) return;
            try { action(); }
            catch (Exception e)
            {
                _running = false;
                UnitsNow.Promoting = false;
                SubModule.Fail("units have stopped for this session; the rest of the game is not affected", e);
            }
        }

        public override void SyncData(IDataStore store)
        {
            // A list of strings is something the game saves for itself, so the save can be read without this mod.
            List<string> lines = store.IsSaving ? UnitSave.Write(_tracker.Store) : null;
            store.SyncData("units", ref lines);
            if (!store.IsLoading) return;
            int bad = UnitSave.Read(_tracker.Store, lines);
            if (bad > 0) SubModule.Show(bad + " units could not be read from the save; their men will form new ones", true);
        }
    }
}
