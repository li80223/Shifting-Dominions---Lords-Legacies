using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.ObjectSystem;

namespace OverhaulUnits
{
    /// <summary>
    /// Keeps the store in step with the game: reads the rosters of the player's own parties and garrisons whenever they change.
    /// Main thread only. It never changes a roster; only <see cref="Promotions"/> does.
    /// </summary>
    public sealed class UnitTracker
    {
        public readonly UnitStore Store = new UnitStore();
        public readonly BattleRoll Roll;
        public readonly GameTroops Troops = new GameTroops();

        /// <summary>The roster and its version at the last look, per party.</summary>
        private readonly Dictionary<string, KeyValuePair<TroopRoster, int>> _seen = new Dictionary<string, KeyValuePair<TroopRoster, int>>();
        /// <summary>Parties that have fought since the last look, and how hard the fight was.</summary>
        private readonly Dictionary<string, double> _fought = new Dictionary<string, double>();

        /// <summary>The dead of those fights by party and troop type, as the game counted them.</summary>
        private readonly Dictionary<string, Dictionary<string, int>> _dead = new Dictionary<string, Dictionary<string, int>>();
        /// <summary>Lords' parties and garrisons whose units are kept too. Always empty unless <see cref="Switches.LordUnits"/> is on.</summary>
        private readonly Dictionary<string, MobileParty> _lords = new Dictionary<string, MobileParty>();
        /// <summary>Enemies who fell in the main party's victories since yesterday, counted by how hard the fights were.</summary>
        private double _victory;

        /// <summary>Units have trained or fought since promotions were last looked at.</summary>
        internal bool PromotionsDue;

        public UnitTracker()
        {
            Roll = new BattleRoll(Store);
            Store.MenMoved += (from, to, men) => UnitsNow.TellMoved(Unit.IdOf(from), Unit.IdOf(to), men);
        }

        /// <summary>The parties whose units are kept: the player's own, the clan's, and garrisons of its settlements.</summary>
        public static List<MobileParty> Followed()
        {
            var parties = new List<MobileParty>();
            void Add(MobileParty p) { if (p?.MemberRoster != null && !parties.Contains(p)) parties.Add(p); }
            Add(MobileParty.MainParty);
            Clan clan = Clan.PlayerClan;
            if (clan == null) return parties;
            foreach (WarPartyComponent c in clan.WarPartyComponents) Add(c.MobileParty);
            foreach (Settlement s in clan.Settlements) Add(s.Town?.GarrisonParty);
            return parties;
        }

        /// <summary>Whether a party is among the followed ones. Asked often, so it doesn't build the list.</summary>
        public static bool Follows(MobileParty p)
        {
            if (p == null) return false;
            if (p == MobileParty.MainParty) return true;
            Clan clan = Clan.PlayerClan;
            return clan != null && (p.PartyComponent is WarPartyComponent war ? war.Clan == clan
                : p.PartyComponent is GarrisonPartyComponent garrison && garrison.Settlement?.OwnerClan == clan);
        }

        /// <summary>Looks for changed rosters and brings the units into line. Cheap when nothing has changed.</summary>
        public void Update()
        {
            List<MobileParty> followed = Followed();
            LordsAfterBattle();
            // A party in battle is left alone until it is over: the roll of soldiers must keep matching the units.
            List<MobileParty> free = followed.Where(p => p.MapEvent == null).ToList();
            var ids = new HashSet<string>(followed.Select(p => p.StringId));
            List<string> gone = Store.Parties.Where(id => !ids.Contains(id) && !_lords.ContainsKey(id)).ToList();
            if (gone.Count == 0 && !free.Any(Changed)) return;

            // Parties we no longer follow count as empty, so men they handed to another party are recognised there.
            var rosters = free.Select(Read).Concat(gone.Select(id => new PartyRoster(id) { AfterBattle = _fought.ContainsKey(id), Dead = DeadOf(id) })).ToList();
            List<Unit> had = followed.SelectMany(p => Store.Of(p.StringId)).Where(u => u.Men > 0).ToList();
            Store.Reconcile(rosters, Troops, CampaignTime.Now.ToDays, Roll.Losses, Shares(rosters));
            foreach (Unit u in had)
                if (u.Men == 0 && _fought.ContainsKey(u.PartyId))
                    UnitsNow.Tell(new UnitNews { Kind = "unit.wiped_out", Actor = u.Id, Target = u.PartyId, Amount = u.Peak, Details = u.Name + " was wiped out" });
            foreach (string id in gone)
            {
                Store.RemoveParty(id);
                _seen.Remove(id);
                _fought.Remove(id);
                _dead.Remove(id);
            }
            foreach (MobileParty p in free)
            {
                _seen[p.StringId] = new KeyValuePair<TroopRoster, int>(p.MemberRoster, p.MemberRoster.VersionNo);
                if (!_fought.TryGetValue(p.StringId, out double weight)) continue;
                Store.Fought(p.StringId, Troops, weight);
                _fought.Remove(p.StringId);
                _dead.Remove(p.StringId);
                PromotionsDue = true;
            }
            Roll.Settle(new HashSet<string>(followed.Except(free).Concat(_lords.Values.Where(p => p.MapEvent != null)).Select(p => p.StringId)));
        }

        /// <summary>
        /// How Auto-resolve says a simulated battle's losses fell, if it does. Units with soldier-level losses fought a played battle, where
        /// its answer would be about an earlier one, so their party isn't asked about.
        /// </summary>
        private Dictionary<int, float> Shares(IEnumerable<PartyRoster> rosters)
        {
            if (UnitsNow.LossShare == null) return null;
            var shares = new Dictionary<int, float>();
            foreach (PartyRoster r in rosters.Where(r => r.AfterBattle))
            {
                IReadOnlyList<Unit> units = Store.Of(r.PartyId);
                if (units.Any(u => Roll.Losses.ContainsKey(u.Number))) continue;
                foreach (Unit u in units)
                    if (UnitsNow.AskShare(u.Id) is float share) shares[u.Number] = share;
            }
            return shares;
        }

        // ---- Lords' parties and garrisons, only when switched on ----

        private static bool IsLords(MobileParty p) => p?.MemberRoster != null && p.IsActive && (p.IsLordParty || p.IsGarrison) && !Follows(p);

        /// <summary>After loading: the parties whose saved units are still theirs. All others' units are dropped at the next look, also when the switch is off.</summary>
        public void Launched()
        {
            _lords.Clear();
            if (!Switches.Now.LordUnits) return;
            foreach (MobileParty p in MobileParty.AllLordParties.Concat(MobileParty.AllGarrisonParties).Where(IsLords)) _lords[p.StringId] = p;
        }

        /// <summary>The game spreads this over the day, one party at a time.</summary>
        public void LordsDay(MobileParty p)
        {
            if (!Switches.Now.LordUnits || !IsLords(p)) return;
            _lords[p.StringId] = p;
            if (p.MapEvent != null) return;
            // A lord may have left men in the garrison, or taken some along.
            MobileParty garrison = p.IsGarrison ? null : p.CurrentSettlement?.Town?.GarrisonParty;
            var look = new List<MobileParty> { p };
            if (garrison != null && _lords.ContainsKey(garrison.StringId) && garrison.MapEvent == null) look.Add(garrison);
            Look(look.Where(IsLords).ToList());
            Settlement at = p.CurrentSettlement;
            Store.Day(p.StringId, Troops, at != null && at.IsFortification && at.MapFaction == p.MapFaction);
        }

        public void Destroyed(MobileParty p) { if (p != null) _lords.Remove(p.StringId); }

        private void LordsAfterBattle()
        {
            if (_lords.Count == 0 || _fought.Count == 0) return;
            List<MobileParty> done = _fought.Keys.ToList().Where(_lords.ContainsKey).Select(id => _lords[id]).Where(p => p.MapEvent == null && IsLords(p)).ToList();
            foreach (MobileParty p in done) Look(new List<MobileParty> { p });
        }

        private void Look(List<MobileParty> parties)
        {
            if (!parties.Any(Changed)) return;
            List<PartyRoster> rosters = parties.Select(Read).ToList();
            foreach (PartyRoster r in rosters) r.Owner = r.PartyId;
            Store.Reconcile(rosters, Troops, CampaignTime.Now.ToDays, Roll.Losses, Shares(rosters));
            foreach (MobileParty p in parties)
            {
                _seen[p.StringId] = new KeyValuePair<TroopRoster, int>(p.MemberRoster, p.MemberRoster.VersionNo);
                if (!_fought.TryGetValue(p.StringId, out double weight)) continue;
                Store.Fought(p.StringId, Troops, weight);
                _fought.Remove(p.StringId);
                _dead.Remove(p.StringId);
            }
        }

        // ---- Men who come by themselves, only when switched on ----

        private void Gather()
        {
            MobileParty p = MobileParty.MainParty;
            double victory = _victory;
            _victory = 0;
            if (!Switches.Now.Regroup || p == null || p.MapEvent != null || !p.IsActive) return;
            var now = new PartyNow
            {
                ClanTier = Clan.PlayerClan?.Tier ?? 0, LandCulture = p.CurrentSettlement?.Culture?.StringId ?? "",
                Room = p.Party.PartySizeLimit - p.MemberRoster.TotalManCount
            };
            Take(p, Regroup.Daily(Store.Of(p.StringId), Troops, now, CampaignTime.Now.ToDays), "scattered men have found their way back");
            now.Room = p.Party.PartySizeLimit - p.MemberRoster.TotalManCount;
            Take(p, Regroup.AfterVictory(Store.Of(p.StringId), Troops, now, (int)victory, 1), "men have joined after your victory");
        }

        private void Take(MobileParty p, List<Arrival> come, string what)
        {
            int men = 0;
            foreach (Arrival a in come)
            {
                CharacterObject troop = GameTroops.Character(a.TroopId);
                if (troop == null) continue;
                p.MemberRoster.AddToCounts(troop, a.Men);
                Store.Reinforce(a.Unit, p.StringId, a.TroopId, a.Men, a.Training, Troops, CampaignTime.Now.ToDays);
                men += a.Men;
            }
            if (men > 0) SubModule.Show(men + " " + what, false);
        }

        private bool Changed(MobileParty p) =>
            _fought.ContainsKey(p.StringId) || !_seen.TryGetValue(p.StringId, out var last)
            || !ReferenceEquals(last.Key, p.MemberRoster) || last.Value != p.MemberRoster.VersionNo;

        private PartyRoster Read(MobileParty p)
        {
            var roster = new PartyRoster(p.StringId) { AfterBattle = _fought.ContainsKey(p.StringId), Dead = DeadOf(p.StringId) };
            TroopRoster men = p.MemberRoster;
            for (int i = 0; i < men.Count; i++)
            {
                TroopRosterElement e = men.GetElementCopyAtIndex(i);
                if (e.Character == null || e.Character.IsHero || e.Number <= 0) continue;
                roster.Lines.Add(new RosterLine(e.Character.StringId, e.Number, e.WoundedNumber));
            }
            return roster;
        }

        /// <summary>A battle is ending. The parties are still in it, so this only notes it for the next look.</summary>
        public void BattleEnded(MapEvent battle)
        {
            List<MobileParty> followed = Followed();
            foreach (PartyBase party in battle.InvolvedParties)
            {
                MobileParty p = party.MobileParty;
                MapEventSide side = party.MapEventSide;
                if (p == null || side == null || !(followed.Contains(p) || _lords.ContainsKey(p.StringId))) continue;
                int own = side.Parties.Sum(m => m.Party.MemberRoster.TotalManCount);
                double weight = Math.Min(1, side.OtherSide.TroopCasualties / (double)Math.Max(1, own));
                _fought.TryGetValue(p.StringId, out double before);
                _fought[p.StringId] = Math.Max(before, weight);
                Bury(p.StringId, side.Parties.FirstOrDefault(m => m.Party == party)?.DiedInBattle);
                if (p.IsMainParty && battle.HasWinner && side.MissionSide == battle.WinningSide) _victory += side.OtherSide.TroopCasualties * weight;
            }
        }

        private Dictionary<string, int> DeadOf(string party) => _dead.TryGetValue(party, out Dictionary<string, int> dead) ? dead : null;

        private void Bury(string party, TroopRoster dead)
        {
            if (dead == null) return;
            if (!_dead.TryGetValue(party, out Dictionary<string, int> count)) _dead.Add(party, count = new Dictionary<string, int>());
            for (int i = 0; i < dead.Count; i++)
            {
                TroopRosterElement e = dead.GetElementCopyAtIndex(i);
                if (e.Character == null || e.Character.IsHero) continue;
                count.TryGetValue(e.Character.StringId, out int had);
                count[e.Character.StringId] = had + e.Number;
            }
        }

        public void DayPassed()
        {
            Update();
            foreach (MobileParty p in Followed())
            {
                if (p.MapEvent != null) continue;
                Settlement at = p.CurrentSettlement;
                bool depot = at != null && at.IsFortification && at.MapFaction == p.MapFaction;
                Store.Day(p.StringId, Troops, depot);
            }
            Gather();
            PromotionsDue = true;
        }

        /// <summary>Where units and rosters disagree, for the console; empty when all is well.</summary>
        public List<string> Differences()
        {
            var wrong = new List<string>();
            foreach (MobileParty p in Followed())
            {
                if (p.MapEvent != null) { wrong.Add(p.Name + ": in battle, not compared"); continue; }
                Dictionary<string, RosterLine> lines = Read(p).Lines.ToDictionary(l => l.TroopId);
                UnitView[] units = Store.InParty(p.StringId);
                foreach (string troop in lines.Keys.Union(units.Select(u => u.TroopId)))
                {
                    lines.TryGetValue(troop, out RosterLine l);
                    int men = units.Where(u => u.TroopId == troop).Sum(u => u.Men), wounded = units.Where(u => u.TroopId == troop).Sum(u => u.Wounded);
                    if (men != l.Men || wounded != l.Wounded)
                        wrong.Add($"{p.Name}, {troop}: roster {l.Men} ({l.Wounded} wounded), units {men} ({wounded} wounded)");
                }
            }
            return wrong;
        }
    }

    /// <summary>Troop types as the game defines them.</summary>
    public sealed class GameTroops : ITroops
    {
        private readonly Dictionary<string, TroopInfo> _known = new Dictionary<string, TroopInfo>();

        public static CharacterObject Character(string troopId) => MBObjectManager.Instance?.GetObject<CharacterObject>(troopId);

        public TroopInfo Find(string troopId)
        {
            if (_known.TryGetValue(troopId, out TroopInfo info)) return info;
            CharacterObject c = Character(troopId);
            if (c != null)
                info = new TroopInfo
                {
                    CultureId = c.Culture?.StringId ?? "",
                    Tier = c.Tier,
                    Hired = c.Occupation == Occupation.Mercenary || c.Occupation == Occupation.CaravanGuard || c.Occupation == Occupation.Gangster
                };
            return _known[troopId] = info;
        }

        public bool Upgrades(string from, string to)
        {
            CharacterObject[] targets = Character(from)?.UpgradeTargets;
            return targets != null && targets.Any(t => t != null && t.StringId == to);
        }
    }
}
