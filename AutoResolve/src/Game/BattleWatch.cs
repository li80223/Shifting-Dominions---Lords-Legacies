using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OverhaulAutoResolve.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;

namespace OverhaulAutoResolve.Game
{
    /// <summary>
    /// Watch only: listens to the campaign's battles and hands plain copies to <see cref="Watch"/>, which writes to the game's log. Off
    /// unless the file watch-on.txt lies in the module's folder; then nothing below Attach's first line runs. It is no campaign
    /// behaviour, so the save knows nothing of it, and one campaign's watcher goes with that campaign's events. No static state.
    /// To drop it: delete this folder and the lines in SubModule.cs that name it.
    /// </summary>
    internal sealed class BattleWatch
    {
        private const string Module = "OverhaulAutoResolve", Contracts = "OverhaulContracts", Switch = "watch-on.txt";

        /// <summary>What we copied of a battle under way.</summary>
        private sealed class Seen { public WatchedBattle Copy; public readonly HashSet<string> Parties = new HashSet<string>(); }

        private readonly Watch _watch;
        private readonly BattleReader _reader = new BattleReader();
        /// <summary>Doesn't keep a battle alive: when the game drops one, its entry goes too.</summary>
        private readonly ConditionalWeakTable<MapEvent, Seen> _underWay = new ConditionalWeakTable<MapEvent, Seen>();

        private BattleWatch(IBlows damage) { _watch = new Watch(Print, damage); }

        /// <summary>For each campaign, new or loaded. Reads the switch each time.</summary>
        public static void Attach()
        {
            try
            {
                Tuning.WatchBattles = File.Exists(System.IO.Path.Combine(BasePath.Name, "Modules", Module, Switch));
                if (!Tuning.WatchBattles) return;
                IBlows damage = null;
                try { damage = Damage(); } catch (Exception e) { Print("Auto-resolve watch: Damage can't be reached, " + e.GetType().Name + ", " + e.Message); }
                var me = new BattleWatch(damage);
                CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(me, _ => me._watch.FirstQuestion(me._reader.Anyone));
                CampaignEvents.TickEvent.AddNonSerializedListener(me, _ => me._watch.NewTick());
                CampaignEvents.MapEventStarted.AddNonSerializedListener(me, (battle, attacker, defender) => me._watch.Try(() => me.Started(battle)));
                CampaignEvents.OnPartyAddedToMapEventEvent.AddNonSerializedListener(me, party => me._watch.Try(() => me.Joined(party)));
                CampaignEvents.MapEventEnded.AddNonSerializedListener(me, battle => me._watch.Try(() => me.Ended(battle)));
                Print("Auto-resolve watch: on, it only reads. Damage's figures " + (damage != null ? "are asked for" : "aren't there, the game's armour rule is used"));
            }
            catch (Exception e) { Tuning.WatchBattles = false; Print("Auto-resolve watch: not started after an error: " + e); }
        }

        private void Started(MapEvent battle)
        {
            if (!_watch.Open) return;
            var seen = new Seen();
            seen.Copy = _watch.Started(() => _reader.Start(battle, seen.Parties));
            if (seen.Copy != null) { _underWay.Remove(battle); _underWay.Add(battle, seen); }
        }

        /// <summary>The game also says this for the parties a battle starts with; those come before it and aren't known here yet.</summary>
        private void Joined(PartyBase party)
        {
            MapEvent battle = party?.MapEvent;
            if (battle == null || !_underWay.TryGetValue(battle, out Seen seen) || !seen.Parties.Add(party.Id)) return;
            _watch.Joined(seen.Copy, () => _reader.Late(battle, party));
        }

        private void Ended(MapEvent battle)
        {
            Seen seen = null;
            if (_underWay.TryGetValue(battle, out seen)) _underWay.Remove(battle);
            _watch.Ended(seen?.Copy, copy => _reader.Finish(battle, copy, seen.Parties));
        }

        /// <summary>Null without the contracts module or without Damage. Only the bridge knows the contracts, and it is loaded only here.</summary>
        private static IBlows Damage()
        {
            string modules = System.IO.Path.Combine(BasePath.Name, "Modules"), bin = System.IO.Path.Combine("bin", "Win64_Shipping_Client");
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Overhaul.Contracts"))
            {
                string contracts = System.IO.Path.Combine(modules, Contracts, bin, "Overhaul.Contracts.dll");
                if (!Utilities.GetModulesNames().Contains(Contracts) || !File.Exists(contracts)) return null;
                Assembly.LoadFrom(contracts);
            }
            string bridge = System.IO.Path.Combine(modules, Module, bin, "OverhaulAutoResolve.Contracts.dll");
            if (!File.Exists(bridge)) return null;
            return (IBlows)Assembly.LoadFrom(bridge).GetType("OverhaulAutoResolve.Bridge.DamageBlows", true).GetMethod("Find").Invoke(null, null);
        }

        private static void Print(string line) => Debug.Print(line);
    }
}
