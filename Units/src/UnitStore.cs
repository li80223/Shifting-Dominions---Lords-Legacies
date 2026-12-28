using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulUnits
{
    /// <summary>
    /// Every lasting unit, kept in step with the game's rosters. The roster decides how many men there are; the store decides who they are.
    /// Change it on the main thread only. <see cref="InParty"/> and <see cref="Find"/> are safe on any thread.
    /// </summary>
    public sealed class UnitStore
    {
        private static readonly UnitView[] None = new UnitView[0];
        private static readonly Dictionary<int, UnitLosses> NoLosses = new Dictionary<int, UnitLosses>();

        private readonly SortedDictionary<int, Unit> _units = new SortedDictionary<int, Unit>();
        /// <summary>The same units by party, oldest first, emptied ones included. Every change of party goes through <see cref="Put"/> and <see cref="Drop"/>.</summary>
        private readonly Dictionary<string, List<Unit>> _byParty = new Dictionary<string, List<Unit>>();
        /// <summary>Whose names must differ, per party; see <see cref="PartyRoster.Owner"/>.</summary>
        private readonly Dictionary<string, string> _owners = new Dictionary<string, string>();
        /// <summary>Parties changed since the last <see cref="Publish"/>.</summary>
        private readonly HashSet<string> _changed = new HashSet<string>();

        private readonly List<(int From, int To, int Men)> _moves = new List<(int, int, int)>();

        /// <summary>
        /// Men of one unit now serve in another: from, to, how many. At a split, a merge or fold, a promotion of part of a unit, and when a
        /// detachment is found in another party. Not when a unit moves, or rises, as a whole: it stays itself. Raised once all is done
        /// and can be read, so every count is the one after, for all moves of the same change; the first unit may be gone by then. A listener that fails is passed over.
        /// </summary>
        public event Action<int, int, int> MenMoved;

        /// <summary>What readers see: replaced as a whole, never changed.</summary>
        private volatile Dictionary<string, UnitView[]> _picture = new Dictionary<string, UnitView[]>();
        private readonly ConcurrentDictionary<int, UnitView> _views = new ConcurrentDictionary<int, UnitView>();

        internal int NextNumber { get; private set; } = 1;

        /// <summary>All units, including emptied ones, oldest first. Main thread only.</summary>
        public IEnumerable<Unit> All => _units.Values;

        public int Count => _units.Count;

        /// <summary>Ids of the parties that have units, emptied ones included. Main thread only.</summary>
        public IEnumerable<string> Parties => _byParty.Keys;

        /// <summary>A party's units, emptied ones included, oldest first. Main thread only.</summary>
        public IReadOnlyList<Unit> Of(string partyId) => partyId != null && _byParty.TryGetValue(partyId, out List<Unit> units) ? units : NoUnits;

        private static readonly List<Unit> NoUnits = new List<Unit>();

        /// <summary>The party's units that have men, oldest first.</summary>
        public UnitView[] InParty(string partyId) =>
            partyId != null && _picture.TryGetValue(partyId, out UnitView[] units) ? units : None;

        public UnitView Find(int number) => _views.TryGetValue(number, out UnitView unit) ? unit : null;

        // ---- Keeping in step with the rosters ----

        /// <summary>
        /// Brings the units of these parties into line with their rosters. Parties that may have exchanged men belong in one call.
        /// Units of parties that are not named are left alone.
        /// </summary>
        /// <param name="shares">After a simulated battle: each unit's share of its party's dead of its troop type (ILossShares), used only as weights. Units not named count by size.</param>
        public void Reconcile(IReadOnlyList<PartyRoster> parties, ITroops troops, double day, IReadOnlyDictionary<int, UnitLosses> losses = null,
            IReadOnlyDictionary<int, float> shares = null)
        {
            losses = losses ?? NoLosses;
            var books = new List<Book>();
            foreach (PartyRoster p in parties)
                if (books.All(b => b.PartyId != p.PartyId)) { books.Add(new Book(p, Of(p.PartyId))); _owners[p.PartyId] = p.Owner ?? ""; _changed.Add(p.PartyId); }

            foreach (Book b in books)
            {
                KnownLosses(b, losses, day);
                Changes(b, troops, day, forward: true);
                Changes(b, troops, day, forward: false);
            }
            Transfers(books, troops, day);
            foreach (Book b in books)
            {
                OtherLosses(b, day, shares);
                Gains(b, troops, day);
                Wounds(b, losses);
            }
            foreach (Book b in books) Forget(b.PartyId, day);
            Publish();
        }

        /// <summary>What a party's roster says beside what its units say, per troop type.</summary>
        private sealed class Book
        {
            public readonly string PartyId;
            public readonly bool AfterBattle;
            public readonly IReadOnlyDictionary<string, int> Dead;
            /// <summary>Men in the roster beyond those in units; negative when the units have too many.</summary>
            public readonly SortedDictionary<string, int> Gap = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> Wounded = new Dictionary<string, int>();

            public Book(PartyRoster roster, IEnumerable<Unit> units)
            {
                PartyId = roster.PartyId;
                AfterBattle = roster.AfterBattle;
                Dead = roster.Dead;
                foreach (RosterLine line in roster.Lines)
                {
                    if (line.TroopId == null || line.Men <= 0) continue;
                    Add(Gap, line.TroopId, line.Men);
                    Add(Wounded, line.TroopId, Math.Max(0, Math.Min(line.Men, line.Wounded)));
                }
                foreach (Unit u in units) Add(Gap, u.TroopId, -u.Men);
            }

            private static void Add(IDictionary<string, int> to, string key, int n)
            {
                to.TryGetValue(key, out int had);
                to[key] = had + n;
            }
        }

        private List<Unit> Of(string partyId, string troopId) =>
            Of(partyId).Where(u => u.TroopId == troopId).ToList();

        private void KnownLosses(Book b, IReadOnlyDictionary<int, UnitLosses> losses, double day)
        {
            // The dead first: routed men may have come back.
            foreach (bool routed in new[] { false, true })
                foreach (KeyValuePair<int, UnitLosses> l in losses.OrderBy(l => l.Key))
                {
                    if (!_units.TryGetValue(l.Key, out Unit u) || u.PartyId != b.PartyId) continue;
                    int n = Math.Min(routed ? l.Value.Routed : l.Value.Killed, Math.Min(u.Men, -b.Gap[u.TroopId]));
                    if (n <= 0) continue;
                    Remove(u, n, day, mayReturn: false);
                    b.Gap[u.TroopId] += n;
                }
        }

        /// <summary>Men missing from one troop type and extra in the next are the same men, promoted (or, more rarely, demoted).</summary>
        private void Changes(Book b, ITroops troops, double day, bool forward)
        {
            foreach (string from in b.Gap.Keys.ToList())
                foreach (string to in b.Gap.Keys.ToList())
                {
                    int n = Math.Min(-b.Gap[from], b.Gap[to]);
                    if (n <= 0 || !(forward ? troops.Upgrades(from, to) : troops.Upgrades(to, from))) continue;
                    b.Gap[from] += n;
                    b.Gap[to] -= n;
                    TroopInfo info = troops.Find(to) ?? new TroopInfo();
                    foreach (Unit u in Whole(b.PartyId, from, ref n)) Become(u, to, info);
                    Detach(b.PartyId, from, n, b.PartyId, to, troops, day);
                }
        }

        /// <summary>A whole unit changes its troop type and stays itself.</summary>
        private static void Become(Unit u, string troopId, TroopInfo info)
        {
            u.TroopId = troopId;
            u.GearTier = info.Tier;
            u.Away = 0; // those men are still of the old type
            u.Path = "";
            u.Blooded = false;
        }

        private void Transfers(List<Book> books, ITroops troops, double day)
        {
            foreach (Book from in books)
                foreach (Book to in books)
                {
                    if (from == to) continue;
                    foreach (string troop in from.Gap.Keys.ToList())
                    {
                        if (!to.Gap.TryGetValue(troop, out int wanted)) continue;
                        int n = Math.Min(-from.Gap[troop], wanted);
                        if (n <= 0) continue;
                        from.Gap[troop] += n;
                        to.Gap[troop] -= n;
                        foreach (Unit u in Whole(from.PartyId, troop, ref n))
                        {
                            Drop(u);
                            u.PartyId = to.PartyId;
                            Put(u);
                            u.Away = 0;
                        }
                        Detach(from.PartyId, troop, n, to.PartyId, troop, troops, day);
                    }
                }
        }

        /// <summary>Units small enough to be wholly among <paramref name="n"/> men, largest first; takes their men off n.</summary>
        private List<Unit> Whole(string partyId, string troopId, ref int n)
        {
            var whole = new List<Unit>();
            foreach (Unit u in Of(partyId, troopId).Where(u => u.Men > 0).OrderByDescending(u => u.Men))
                if (u.Men <= n) { whole.Add(u); n -= u.Men; }
            return whole;
        }

        /// <summary>Takes men out of the largest units and puts them in a weak unit of the new kind, or a new one. They keep their training.</summary>
        private void Detach(string partyId, string troopId, int n, string toParty, string toTroop, ITroops troops, double day)
        {
            foreach (Unit u in Of(partyId, troopId).OrderByDescending(u => u.Men))
            {
                if (n <= 0) return;
                int take = Math.Min(n, u.Men);
                if (take <= 0) continue;
                n -= take;
                float training = u.Training;
                Remove(u, take, day, mayReturn: false);
                Join(toParty, toTroop, take, training, troops, day, u.Number);
            }
        }

        private void OtherLosses(Book b, double day, IReadOnlyDictionary<int, float> shares)
        {
            foreach (string troop in b.Gap.Keys.ToList())
            {
                int n = -b.Gap[troop];
                if (n <= 0) continue;
                List<Unit> units = Of(b.PartyId, troop);
                int[] men = units.Select(u => u.Men).ToArray(), share = new int[men.Length];
                if (b.AfterBattle && shares != null)
                {
                    // The shares are about the dead. Prisoners and runaways, where they are known, go by size.
                    int dead = b.Dead == null ? n : Math.Min(n, b.Dead.TryGetValue(troop, out int d) ? Math.Max(0, d) : 0);
                    share = ShareBy(dead, men, units, shares);
                }
                int[] others = Share(n - share.Sum(), men.Select((m, i) => m - share[i]).ToArray());
                for (int i = 0; i < share.Length; i++) share[i] += others[i];
                for (int i = 0; i < share.Length; i++) Remove(units[i], share[i], day, mayReturn: !b.AfterBattle);
                b.Gap[troop] = 0;
            }
        }

        /// <summary>
        /// Divides n men by the shares, which are only weights: they never decide how many go. As far as each unit has the men; whatever is
        /// left over by size. While some units have no answer the shares count as they stand, and the rest goes by size.
        /// </summary>
        private static int[] ShareBy(int n, int[] men, List<Unit> units, IReadOnlyDictionary<int, float> shares)
        {
            var weight = new double[men.Length];
            bool all = true;
            for (int i = 0; i < men.Length; i++)
                if (!shares.TryGetValue(units[i].Number, out float part) || float.IsNaN(part)) all &= men[i] == 0;
                else weight[i] = Math.Max(0, Math.Min(1, part));
            double sum = weight.Sum();
            if (sum > 0 && (all || sum > 1)) for (int i = 0; i < men.Length; i++) weight[i] /= sum;
            var share = new int[men.Length];
            for (int i = 0; i < men.Length; i++)
                share[i] = Math.Min(men[i], Math.Min(n - share.Sum(), (int)Math.Round(n * weight[i], MidpointRounding.AwayFromZero)));
            int[] rest = Share(n - share.Sum(), men.Select((m, i) => m - share[i]).ToArray());
            for (int i = 0; i < men.Length; i++) share[i] += rest[i];
            return share;
        }

        private void Gains(Book b, ITroops troops, double day)
        {
            // New units across this party's troop types share one name list. It lives only
            // for this reconciliation, so later renames, moves and owner changes are seen.
            HashSet<string> names = null;
            foreach (string troop in b.Gap.Keys.ToList())
            {
                int n = b.Gap[troop];
                if (n <= 0) continue;
                foreach (Unit u in Of(b.PartyId, troop).Where(u => u.Away > 0 && day - u.SinceDay <= UnitRules.KeepDays).OrderByDescending(u => u.SinceDay))
                {
                    int back = Math.Min(n, Math.Min(u.Away, u.Missing));
                    if (back <= 0) continue;
                    u.Men += back; // old hands: training is as it was
                    u.Away -= back;
                    n -= back;
                }
                Join(b.PartyId, troop, n, UnitRules.StartTraining(troops.Find(troop)?.Tier ?? 1), troops, day, 0, ref names);
                b.Gap[troop] = 0;
            }
        }

        private void Wounds(Book b, IReadOnlyDictionary<int, UnitLosses> losses)
        {
            foreach (string troop in b.Gap.Keys)
            {
                List<Unit> units = Of(b.PartyId, troop);
                b.Wounded.TryGetValue(troop, out int target);
                int change = target - units.Sum(u => u.Wounded);
                if (change > 0)
                {
                    foreach (Unit u in units)
                    {
                        if (!losses.TryGetValue(u.Number, out UnitLosses l)) continue;
                        int n = Math.Min(change, Math.Min(l.Wounded, u.Healthy));
                        u.Wounded += n;
                        change -= n;
                    }
                    int[] share = Share(change, units.Select(u => u.Healthy).ToArray());
                    for (int i = 0; i < share.Length; i++) units[i].Wounded += share[i];
                }
                else if (change < 0)
                {
                    int[] share = Share(-change, units.Select(u => u.Wounded).ToArray());
                    for (int i = 0; i < share.Length; i++) units[i].Wounded -= share[i];
                }
            }
        }

        private void Remove(Unit u, int n, double day, bool mayReturn)
        {
            if (n <= 0) return;
            u.Men -= n;
            u.Wounded = Math.Min(u.Wounded, u.Men);
            u.Away = mayReturn ? Math.Min(u.Missing, u.Away + n) : Math.Min(u.Missing, u.Away);
            u.SinceDay = day;
        }

        /// <summary>
        /// Puts men into weak units of the troop type, the fullest first, then emptied ones, then new units. Returns the first they went to.
        /// </summary>
        /// <param name="from">The unit the men come from; 0 for newcomers.</param>
        private Unit Join(string partyId, string troopId, int n, float training, ITroops troops, double day, int from = 0)
        {
            HashSet<string> names = null;
            return Join(partyId, troopId, n, training, troops, day, from, ref names);
        }

        private Unit Join(string partyId, string troopId, int n, float training, ITroops troops, double day, int from, ref HashSet<string> names)
        {
            Unit first = null;
            if (n <= 0) return null;
            foreach (Unit u in Of(partyId, troopId).Where(u => u.Missing > 0).OrderByDescending(u => u.Men).ThenByDescending(u => u.SinceDay))
            {
                int add = Math.Min(n, u.Missing);
                u.Training = (u.Training * u.Men + training * add) / (u.Men + add);
                u.Men += add;
                u.Away = Math.Min(u.Away, u.Missing);
                Moved(from, u.Number, add);
                n -= add;
                first = first ?? u;
                if (n == 0) return first;
            }
            TroopInfo info = troops.Find(troopId) ?? new TroopInfo();
            names = names ?? Names(partyId);
            while (n > 0)
            {
                Unit u = Create(partyId, troopId, info, day, names);
                u.Men = Math.Min(n, u.FullStrength);
                u.Training = UnitRules.Clamp01(training);
                Moved(from, u.Number, u.Men);
                n -= u.Men;
                first = first ?? u;
            }
            return first;
        }

        private Unit Create(string partyId, string troopId, TroopInfo info, double day, HashSet<string> names = null)
        {
            var u = new Unit
            {
                Number = NextNumber++, PartyId = partyId, TroopId = troopId, CultureId = info.CultureId ?? "", GearTier = info.Tier,
                FullStrength = UnitRules.FullStrength(info.CultureId), SinceDay = day
            };
            u.Name = UnitRules.NewName(UnitRules.StyleOf(info.CultureId, info.Hired), u.Number, names ?? Names(partyId));
            names?.Add(u.Name);
            Put(u);
            return u;
        }

        /// <summary>Names already taken in this party and all others of the same owner.</summary>
        private HashSet<string> Names(string partyId)
        {
            string owner = OwnerOf(partyId);
            return new HashSet<string>(_byParty.Where(p => p.Key == partyId || OwnerOf(p.Key) == owner).SelectMany(p => p.Value).Select(u => u.Name));
        }

        private string OwnerOf(string partyId) => _owners.TryGetValue(partyId, out string owner) ? owner : "";

        private void Put(Unit u)
        {
            _units[u.Number] = u;
            if (!_byParty.TryGetValue(u.PartyId, out List<Unit> units)) _byParty.Add(u.PartyId, units = new List<Unit>());
            int at = units.Count;
            while (at > 0 && units[at - 1].Number > u.Number) at--;
            units.Insert(at, u);
            _changed.Add(u.PartyId);
        }

        private void Moved(int from, int to, int men) { if (from != 0 && men > 0) _moves.Add((from, to, men)); }

        private void TellMoves()
        {
            if (_moves.Count == 0) return;
            (int From, int To, int Men)[] moves = _moves.ToArray();
            _moves.Clear(); // first, in case a listener changes units itself
            if (MenMoved == null) return;
            foreach (var m in moves)
                foreach (Action<int, int, int> listener in MenMoved.GetInvocationList())
                    try { listener(m.From, m.To, m.Men); }
                    catch (Exception) { /* its own trouble: units must go on */ }
        }

        private void Drop(Unit u)
        {
            _units.Remove(u.Number);
            _changed.Add(u.PartyId);
            if (!_byParty.TryGetValue(u.PartyId, out List<Unit> units)) return;
            units.Remove(u);
            if (units.Count == 0) _byParty.Remove(u.PartyId);
        }

        private void Forget(string partyId, double day)
        {
            foreach (Unit u in Of(partyId).ToList())
            {
                if (day - u.SinceDay <= UnitRules.KeepDays) continue;
                u.Away = 0;
                if (u.Men == 0) Drop(u);
            }
        }

        /// <summary>Shares n out by weight, never giving anyone more than their weight; ties go to the earlier one.</summary>
        internal static int[] Share(int n, int[] weights)
        {
            var share = new int[weights.Length];
            long total = weights.Sum(w => (long)w);
            if (n <= 0 || total <= 0) return share;
            if (n > total) n = (int)total;
            for (int i = 0; i < weights.Length; i++) share[i] = (int)((long)n * weights[i] / total);
            int left = n - share.Sum();
            foreach (int i in Enumerable.Range(0, weights.Length).OrderByDescending(i => (long)n * weights[i] % total))
            {
                if (left == 0) break;
                if (share[i] >= weights[i]) continue;
                share[i]++;
                left--;
            }
            return share;
        }

        // ---- Promotion ----

        /// <summary>
        /// The men of a unit who are ready to become <paramref name="to"/>, or null. Drilled, levied and hired units change as a whole once
        /// trained enough. Warband units must have fought since, and then only their proven men step out, unless the unit is very small.
        /// </summary>
        public Rise RiseOf(int number, string to, ITroops troops)
        {
            if (!_units.TryGetValue(number, out Unit u) || u.Men == 0 || !troops.Upgrades(u.TroopId, to)) return null;
            TroopInfo now = troops.Find(u.TroopId), next = troops.Find(to);
            if (now == null || next == null || u.Training < UnitRules.TrainingFor(now.Tier, next.Tier)) return null;
            if (Style(u, troops) == UnitStyle.Warband)
            {
                if (!u.Blooded) return null;
                if (u.Men > UnitRules.SmallBand)
                {
                    int proven = UnitRules.Proven(u.Men);
                    return proven > u.Healthy ? null : new Rise(number, u.TroopId, to, proven, 0, false);
                }
            }
            return new Rise(number, u.TroopId, to, u.Men, u.Wounded, true);
        }

        /// <summary>
        /// Carries out a rise that has just been made in the roster too. Returns the unit the men now serve in,
        /// or null when the rise no longer fits the unit; then nothing has changed.
        /// </summary>
        public Unit Promote(Rise rise, ITroops troops, double day)
        {
            Rise now = RiseOf(rise.Number, rise.To, troops);
            if (now == null || now.From != rise.From || now.Men != rise.Men || now.Wounded != rise.Wounded || now.Whole != rise.Whole) return null;
            Unit u = _units[rise.Number], where = u;
            _changed.Add(u.PartyId);
            if (rise.Whole) Become(u, rise.To, troops.Find(rise.To));
            else
            {
                float proven = Math.Min(1, u.Training + UnitRules.ProvenLead);
                float rest = u.Training - (proven - u.Training) * rise.Men / (u.Men - rise.Men);
                Remove(u, rise.Men, day, mayReturn: false);
                u.Training = UnitRules.Clamp01(rest);
                u.Blooded = false;
                where = Join(u.PartyId, rise.To, rise.Men, proven, troops, day, u.Number);
            }
            Publish();
            return where;
        }

        /// <summary>Remembers which way a unit is to go. False when its troop can't go there.</summary>
        public bool SetPath(int number, string to, ITroops troops)
        {
            if (!_units.TryGetValue(number, out Unit u) || !troops.Upgrades(u.TroopId, to)) return false;
            _changed.Add(u.PartyId);
            u.Path = to;
            Publish();
            return true;
        }

        /// <summary>For testing: adds to the training of a party's units, as if they had also fought.</summary>
        public void Teach(string partyId, float amount)
        {
            _changed.Add(partyId);
            foreach (Unit u in Of(partyId).Where(u => u.Men > 0))
            {
                u.Training = UnitRules.Clamp01(u.Training + amount);
                u.Blooded = true;
            }
            Publish();
        }

        // ---- Men who come and go by our own doing. The caller changes the roster in the same step. ----

        /// <summary>
        /// Healthy men join a unit; those it has no room for go to others of their troop type, as do all when the unit is gone, elsewhere or changed.
        /// Returns the first unit they went to.
        /// </summary>
        public Unit Reinforce(int number, string partyId, string troopId, int men, float training, ITroops troops, double day)
        {
            if (men <= 0) return null;
            _changed.Add(partyId);
            Unit first = null;
            if (_units.TryGetValue(number, out Unit u) && u.PartyId == partyId && u.TroopId == troopId && u.Missing > 0)
            {
                int add = Math.Min(men, u.Missing);
                u.Training = UnitRules.Clamp01((u.Training * u.Men + training * add) / (u.Men + add));
                u.Men += add;
                u.Away = Math.Min(u.Away, u.Missing);
                men -= add;
                first = u;
            }
            Unit other = Join(partyId, troopId, men, UnitRules.Clamp01(training), troops, day);
            Publish();
            return first ?? other;
        }

        /// <summary>Men arrive as units of their own, even where others of their kind have room. Returns the first.</summary>
        public Unit Form(string partyId, string troopId, int men, float training, ITroops troops, double day)
        {
            Unit first = null;
            TroopInfo info = troops.Find(troopId) ?? new TroopInfo();
            while (men > 0)
            {
                Unit u = Create(partyId, troopId, info, day);
                u.Men = Math.Min(men, u.FullStrength);
                u.Training = UnitRules.Clamp01(training);
                men -= u.Men;
                first = first ?? u;
            }
            Publish();
            return first;
        }

        /// <summary>Men leave a unit for a depot. They aren't awaited as "away": the depot knows where they are. False when it hasn't that many.</summary>
        public bool SendOff(int number, int healthy, int wounded, double day)
        {
            if (!_units.TryGetValue(number, out Unit u) || healthy < 0 || wounded < 0 || healthy + wounded == 0 || healthy > u.Healthy || wounded > u.Wounded) return false;
            _changed.Add(u.PartyId);
            u.Wounded -= wounded;
            Remove(u, healthy + wounded, day, mayReturn: false);
            Publish();
            return true;
        }

        // ---- Changes that leave the roster as it is ----

        /// <summary>Moves some of a unit's men, healthy ones first, into a new unit beside it. Null when the numbers don't allow it.</summary>
        public Unit Split(int number, int men, double day)
        {
            if (!_units.TryGetValue(number, out Unit u) || men <= 0 || men >= u.Men) return null;
            var part = new Unit
            {
                Number = NextNumber++, PartyId = u.PartyId, TroopId = u.TroopId, CultureId = u.CultureId, GearTier = u.GearTier,
                FullStrength = u.FullStrength, Training = u.Training, SinceDay = day, Men = men, Wounded = Math.Max(0, men - u.Healthy),
                Path = u.Path, Blooded = u.Blooded
            };
            part.Name = UnitRules.NewName(UnitRules.StyleOf(u.CultureId), part.Number, Names(u.PartyId));
            u.Men -= men;
            u.Wounded -= part.Wounded;
            u.Peak = u.Men; // or splitting would let both halves gather "scattered" men
            Put(part);
            Moved(number, part.Number, men);
            Publish();
            return part;
        }

        /// <summary>Folds one unit into another of the same party and troop type, if there is room. The second unit is gone afterwards.</summary>
        public bool Merge(int into, int from)
        {
            bool done = MergeQuietly(into, from);
            if (done) Publish();
            return done;
        }

        private bool MergeQuietly(int into, int from)
        {
            if (into == from || !_units.TryGetValue(into, out Unit a) || !_units.TryGetValue(from, out Unit b)) return false;
            if (a.PartyId != b.PartyId || a.TroopId != b.TroopId || a.Men + b.Men > a.FullStrength) return false;
            int men = a.Men + b.Men;
            if (men > 0) a.Training = (a.Training * a.Men + b.Training * b.Men) / men;
            a.Men = men;
            a.Wounded += b.Wounded;
            a.Away = Math.Min(a.Missing, a.Away + b.Away);
            a.SinceDay = Math.Max(a.SinceDay, b.SinceDay);
            if (a.Path.Length == 0) a.Path = b.Path;
            a.Blooded |= b.Blooded;
            a.Peak = Math.Min(a.FullStrength, Math.Max(a.Peak, b.Peak));
            Moved(from, into, b.Men);
            Drop(b);
            return true;
        }

        public bool Rename(int number, string name)
        {
            name = Clean(name);
            if (name.Length == 0 || !_units.TryGetValue(number, out Unit u)) return false;
            _changed.Add(u.PartyId);
            u.Name = name;
            Publish();
            return true;
        }

        /// <summary>The party is gone, and its units with it. Reconcile first if its men may have gone to another party.</summary>
        public void RemoveParty(string partyId)
        {
            foreach (Unit u in Of(partyId).ToList()) Drop(u);
            _owners.Remove(partyId);
            Publish();
        }

        /// <summary>A day passes for a party: drilled units train, and weak warband units fold together.</summary>
        public void Day(string partyId, ITroops troops, bool atDepot)
        {
            _changed.Add(partyId);
            foreach (Unit u in Of(partyId).Where(u => u.Men > 0).ToList())
                u.Training = UnitRules.Drill(Style(u, troops), u.Training, 1, atDepot);

            foreach (Unit weak in Of(partyId).Where(u => u.Men > 0).OrderBy(u => u.Men).ToList())
            {
                if (weak.Men >= weak.FullStrength * UnitRules.FoldBelow || Style(weak, troops) != UnitStyle.Warband) continue;
                Unit host = Of(partyId, weak.TroopId).Where(u => u != weak && u.Men >= weak.Men && u.Men + weak.Men <= u.FullStrength)
                    .OrderByDescending(u => u.Men).FirstOrDefault();
                if (host != null) MergeQuietly(host.Number, weak.Number);
            }
            Publish();
        }

        /// <summary>The party came through a battle: its men learn from it. Weight is 0 for no fight to 1 for a hard one.</summary>
        public void Fought(string partyId, ITroops troops, double weight)
        {
            _changed.Add(partyId);
            foreach (Unit u in Of(partyId))
            {
                if (u.Men == 0) continue;
                u.Training = UnitRules.Blood(Style(u, troops), u.Training, weight);
                u.Blooded |= weight > 0;
            }
            Publish();
        }

        private static UnitStyle Style(Unit u, ITroops troops) => UnitRules.StyleOf(u.CultureId, troops.Find(u.TroopId)?.Hired ?? false);

        // ---- Publishing and loading ----

        /// <summary>Shows readers the parties that have changed; the others keep the very arrays they had.</summary>
        private void Publish()
        {
            if (_changed.Count == 0) return;
            var next = new Dictionary<string, UnitView[]>(_picture);
            var before = new List<UnitView>();
            foreach (string party in _changed)
            {
                if (next.TryGetValue(party, out UnitView[] old)) before.AddRange(old);
                foreach (Unit u in Of(party)) u.Peak = Math.Max(u.Peak, u.Men);
                UnitView[] now = Of(party).Where(u => u.Men > 0).Select(u => new UnitView(u)).ToArray();
                if (now.Length == 0) next.Remove(party); else next[party] = now;
                foreach (UnitView u in now) _views[u.Number] = u;
            }
            _changed.Clear();
            _picture = next;
            foreach (UnitView u in before)
                if (!_units.TryGetValue(u.Number, out Unit unit) || unit.Men == 0) _views.TryRemove(u.Number, out _);
            TellMoves();
        }

        /// <summary>Replaces everything in the store, for loading.</summary>
        internal void Restore(IEnumerable<Unit> units, int nextNumber)
        {
            _units.Clear();
            _byParty.Clear();
            _owners.Clear();
            _changed.Clear();
            _moves.Clear();
            _views.Clear();
            _picture = new Dictionary<string, UnitView[]>();
            foreach (Unit u in units.OrderBy(u => u.Number)) Put(u);
            NextNumber = Math.Max(Math.Max(1, nextNumber), _units.Count == 0 ? 1 : _units.Keys.Max() + 1);
            Publish();
        }

        internal static string Clean(string text) => (text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
    }
}
