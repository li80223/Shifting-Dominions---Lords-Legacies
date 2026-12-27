using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OverhaulAftermath.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace OverhaulAftermath
{
    /// <summary>
    /// Once a day, writes what the game heals and what our rule would. It only reads: no model, no patch, nothing saved. The game
    /// is asked through whichever healing model is active, so War Sails' is covered. Only there with Choices.LogHealing.
    /// </summary>
    public sealed class HealingLogBehavior : CampaignBehaviorBase
    {
        private const long LargestLog = 1024 * 1024;
        private readonly Dictionary<MobileParty, HealingWatch> _watched = new Dictionary<MobileParty, HealingWatch>();
        private bool _stopped;

        public HealingLogBehavior() : base("OverhaulAftermathHealingLog") { }

        public override void RegisterEvents() => CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Day);
        public override void SyncData(IDataStore dataStore) { }

        private void Day()
        {
            if (_stopped) return;
            try
            {
                foreach (MobileParty gone in _watched.Keys.Where(p => !p.IsActive).ToList()) _watched.Remove(gone);
                Look(MobileParty.MainParty);
                // Never garrisons: the game rolls a die when it is asked about a starving one, and one more roll would change what follows.
                foreach (MobileParty party in MobileParty.AllLordParties) if (party != MobileParty.MainParty) Look(party);
                List<string> lines = HealingWatch.Lines(_watched.Values, (int)CampaignTime.Now.ToDays);
                foreach (MobileParty well in _watched.Where(w => w.Value.Over).Select(w => w.Key).ToList()) _watched.Remove(well);
                if (lines.Count > 0) Write("healing.txt", lines);
            }
            catch (Exception e)
            {
                _stopped = true;
                Write("healing-error.txt", new[] { DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " the healing log stopped; the game goes on without it", e.ToString() });
            }
        }

        private void Look(MobileParty party)
        {
            if (party == null || !party.IsActive || party.IsGarrison) return;
            int wounded = party.MemberRoster.TotalWoundedRegulars;
            if (!_watched.TryGetValue(party, out HealingWatch watch))
            {
                if (wounded == 0) return;
                _watched[party] = watch = new HealingWatch(party.Name?.ToString(), party == MobileParty.MainParty);
            }
            watch.Look(wounded, party.Party.HealingRateForMemberRegulars, Where(party));
        }

        private static Place Where(MobileParty party)
        {
            Settlement here = party.CurrentSettlement;
            return here != null && here.IsFortification ? Place.Town : here != null && here.IsVillage ? Place.Village
                : party.IsMoving ? Place.March : Place.Camp;
        }

        /// <summary>Adds to a file in our own Reports folder, which starts over once it is a megabyte long.</summary>
        private static void Write(string name, IEnumerable<string> lines)
        {
            try
            {
                string folder = System.IO.Path.Combine(BasePath.Name, "Modules", "OverhaulAftermath", "Reports");
                Directory.CreateDirectory(folder);
                var file = new FileInfo(System.IO.Path.Combine(folder, name));
                if (file.Exists && file.Length > LargestLog) File.WriteAllLines(file.FullName, lines);
                else File.AppendAllLines(file.FullName, lines);
            }
            catch (Exception) { /* a log that can't be written must not disturb the game */ }
        }
    }
}
