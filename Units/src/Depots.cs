using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulUnits
{
    public enum PlaceKind { Town, Castle, Village }
    public enum Relation { Own, Friendly, Neutral, Hostile }

    /// <summary>What the depots need to know about a settlement now. Unknown supply (-1) falls back on our own rules.</summary>
    public sealed class Place
    {
        public string Id, CultureId = "";
        public PlaceKind Kind;
        public Relation Relation = Relation.Friendly;
        /// <summary>Prosperity, or a village's hearths.</summary>
        public double Wealth;
        /// <summary>Days of travel from the unit to here.</summary>
        public double DaysAway;
        /// <summary>Besieged, raided or in revolt.</summary>
        public bool Closed;
        /// <summary>From ISettlementSupply.TroopTier; -1 = not known.</summary>
        public int TroopTier = -1;
        /// <summary>From ISettlementSupply.Devastation: 0 = whole, 1 = in ruins.</summary>
        public double Devastation;

        public int BestTier => TroopTier >= 0 ? TroopTier : UnitRules.PlaceTier(Kind, Wealth);
    }

    public enum Waiting
    {
        /// <summary>New men on their way into a unit.</summary>
        Replacements,
        /// <summary>Wounded left behind to heal.</summary>
        Wounded,
        /// <summary>Healthy men left to train.</summary>
        Trainees
    }

    /// <summary>Men at a depot who belong to a unit that is elsewhere, or (unit 0) are to form a new one.</summary>
    public sealed class Detachment
    {
        public int Number, Unit, Men, Taken;
        public string PlaceId, OwnerId, TroopId, CultureId = "";
        public Waiting Kind;
        public double Start, ReadyDays, PerDay;
        public float Training;
        /// <summary>The day the place was closed off; NaN while it is open. Time stands still for the men meanwhile.</summary>
        public double PausedAt = double.NaN;

        public int Left => Men - Taken;
        /// <summary>Wounded only: men who were fit again by Start, in fractions, when the care last changed.</summary>
        public double Healed;
        /// <summary>Wounded only: badly hurt, for ICare.</summary>
        public bool Serious;

        /// <summary>The day the last man is ready. Infinite while the wounded don't recover: there is no date then.</summary>
        public double LastDay => Healed >= Men ? Start : PerDay > 0 ? Start + ReadyDays + (Men - Healed) / PerDay : double.PositiveInfinity;
        /// <summary>Wounded fit again by a day, in fractions, those already taken included.</summary>
        internal double Fit(double day) => Math.Min(Men, Healed + Math.Max(0, Now(day) - Start) * PerDay);
        private double Now(double day) => double.IsNaN(PausedAt) ? day : Math.Min(day, PausedAt);

        private int By(double days) => days < 0 ? 0 : (int)Math.Min(Men, Math.Floor(days * PerDay + 1e-6));
        /// <summary>Men who can join today.</summary>
        public int Ready(double day) => !double.IsNaN(PausedAt) ? 0
            : Math.Max(0, (Kind == Waiting.Trainees ? Men : Kind == Waiting.Wounded ? (int)Math.Floor(Fit(day) + 1e-6) : By(day - Start - ReadyDays)) - Taken);
        /// <summary>Men who are there, ready or not.</summary>
        public int Present(double day) => Kind == Waiting.Replacements ? Math.Max(0, By(Now(day) - Start) - Taken) : Left;

        /// <summary>Training of the next men to be taken. They drill while they wait; the wounded don't.</summary>
        public float TrainingAt(double day, int men)
        {
            if (Kind == Waiting.Wounded) return Training;
            double came = Kind == Waiting.Trainees ? 0 : (Taken + men / 2.0) / PerDay;
            return UnitRules.Drill(UnitRules.StyleOf(CultureId), Training, Now(day) - Start - came, true);
        }
    }

    /// <summary>What a place offers a unit. Nothing is agreed until <see cref="DepotStore.Accept"/>.</summary>
    public sealed class DepotOffer
    {
        public string PlaceId;
        public int Men, Price;
        /// <summary>Days until the first and the last man are ready.</summary>
        public double FirstDays, LastDays;
        /// <summary>Days until the last man could be with the unit, travel included.</summary>
        public double Total;
        /// <summary>Why there are no men, for the player; empty when there are.</summary>
        public string Refused = "";
    }

    /// <summary>Men who come to a unit from outside the party. The roster and the store must take them in the same step.</summary>
    public sealed class Arrival
    {
        public int Unit, Men;
        public string TroopId, Why;
        public float Training;
    }

    /// <summary>
    /// Men waiting at settlements: replacements for drilled and levied units, wounded and trainees left behind, new units being raised.
    /// All is worked out from dates when asked, so there is nothing to do per day. Main thread only.
    /// </summary>
    public sealed class DepotStore
    {
        private readonly SortedDictionary<int, Detachment> _all = new SortedDictionary<int, Detachment>();
        /// <summary>Men left in a place's pool on a day. Places not listed are full.</summary>
        private readonly SortedDictionary<string, KeyValuePair<double, double>> _pools = new SortedDictionary<string, KeyValuePair<double, double>>(StringComparer.Ordinal);
        private int _next = 1;

        public IEnumerable<Detachment> All => _all.Values;
        public int WaitingFor(int unit) => unit == 0 ? 0 : _all.Values.Where(d => d.Unit == unit).Sum(d => d.Left);
        public int At(string place, string owner) => _all.Values.Where(d => d.PlaceId == place && d.OwnerId == owner).Sum(d => d.Left);

        /// <summary>Men a place can still send into the ranks.</summary>
        public double Pool(Place p, double day)
        {
            double full = UnitRules.Manpower(p.Kind, p.Wealth) * (1 - Math.Max(0, Math.Min(1, p.Devastation)));
            return !_pools.TryGetValue(p.Id, out var left) ? full : Math.Min(full, left.Key + full / UnitRules.ManpowerDays * Math.Max(0, day - left.Value));
        }

        /// <summary>
        /// What a place can do for a unit that lacks men. unit 0 asks for a new unit. menPrice is the game's price for one such man.
        /// Only drilled and levied units are served; the others have their own ways.
        /// </summary>
        public DepotOffer Offer(int unit, string cultureId, UnitStyle style, int tier, int missing, Place p, string ownerId, double day, int menPrice, int gold)
        {
            var o = new DepotOffer { PlaceId = p.Id };
            DepotOffer No(string why) { o.Men = 0; o.Refused = why; return o; }
            if (style != UnitStyle.Drilled && style != UnitStyle.Levied) return No("these men don't wait at depots");
            if (p.Closed) return No("nobody can get in or out");
            if (p.Relation != Relation.Own && p.Relation != Relation.Friendly) return No("not a friendly place");
            if (p.Kind == PlaceKind.Village && style != UnitStyle.Levied) return No("only towns and castles drill men");
            bool foreign = p.CultureId != cultureId;
            if (foreign && p.Relation != Relation.Own) return No("people here don't join such units");
            missing -= WaitingFor(unit);
            if (missing <= 0) return No("enough men are on their way");
            int room = UnitRules.DepotRoom(p.Kind) - At(p.Id, ownerId);
            if (room <= 0) return No("there is no more room");
            int pool = (int)Math.Floor(Pool(p, day) * (foreign ? UnitRules.ForeignShare : 1) + 1e-6);
            if (pool <= 0) return No("there are no more men to be had for now");
            double each = Math.Max(0, menPrice) * UnitRules.ReplacementPrice(style, p.Relation == Relation.Own);
            int men = Math.Min(missing, Math.Min(room, pool));
            if (each > 0) men = Math.Min(men, (int)Math.Floor(Math.Max(0, gold) / each + 1e-6));
            if (men <= 0) return No("not enough gold");
            o.Men = men;
            o.Price = Math.Min(Math.Max(0, gold), (int)Math.Ceiling(men * each - 1e-6));
            double per = UnitRules.GatherPerDay(style), ready = UnitRules.ReadyDays(style, tier, p.BestTier);
            o.FirstDays = ready + 1 / per;
            o.LastDays = ready + men / per;
            o.Total = Math.Max(p.DaysAway, o.LastDays);
            return o;
        }

        /// <summary>The offer that brings most men soonest, or null. Travel and training go on at the same time.</summary>
        public static DepotOffer Best(IEnumerable<DepotOffer> offers) =>
            offers.Where(o => o.Men > 0).OrderBy(o => (o.Total + 1) / o.Men).ThenBy(o => o.Price).ThenBy(o => o.PlaceId, StringComparer.Ordinal).FirstOrDefault();

        /// <summary>Agrees to an offer made just now; the caller takes the gold.</summary>
        public Detachment Accept(DepotOffer o, int unit, string troopId, string cultureId, UnitStyle style, int tier, Place p, string ownerId, double day)
        {
            if (o == null || o.Men <= 0 || o.PlaceId != p.Id) return null;
            _pools[p.Id] = new KeyValuePair<double, double>(Math.Max(0, Pool(p, day) - o.Men), day);
            float training = UnitRules.Clamp01(UnitRules.StartTraining(tier) - (style == UnitStyle.Levied ? UnitRules.LevyRaw : 0));
            return Add(Waiting.Replacements, unit, troopId, cultureId, o.Men, training, p.Id, ownerId, day,
                UnitRules.ReadyDays(style, tier, p.BestTier), UnitRules.GatherPerDay(style));
        }

        /// <summary>
        /// Leaves men of a unit behind, to heal or to train. Null when there is no room. recovery: average days until a wounded man is fit,
        /// from ICare.DaysToRecover; infinite when nobody recovers there now.
        /// </summary>
        public Detachment Leave(Waiting kind, int unit, string troopId, string cultureId, int men, float training, Place p, string ownerId, double day, double recovery = UnitRules.DepotRecovery, bool serious = false)
        {
            if (kind == Waiting.Replacements || men <= 0 || p.Closed || (p.Relation != Relation.Own && p.Relation != Relation.Friendly)
                || At(p.Id, ownerId) + men > UnitRules.DepotRoom(p.Kind)) return null;
            Detachment d = Add(kind, unit, troopId, cultureId, men, training, p.Id, ownerId, day, 0, kind == Waiting.Wounded ? UnitRules.RecoverPerDay(men, recovery) : men);
            d.Serious = serious && kind == Waiting.Wounded;
            return d;
        }

        /// <summary>
        /// How well the wounded at a place are looked after from now on; call it once a day. recovery answers for light (false) and serious
        /// (true) wounds in average days, like ICare.DaysToRecover. While it is infinite the wounded stay as they are and wait; those
        /// already fit can still be fetched. What has healed so far is kept, so recovery goes on where it stopped.
        /// </summary>
        public void Care(string place, Func<bool, double> recovery, double day)
        {
            foreach (Detachment d in _all.Values.Where(d => d.PlaceId == place && d.Kind == Waiting.Wounded))
            {
                double per = UnitRules.RecoverPerDay(d.Men, recovery(d.Serious)), fit = d.Fit(day);
                if (per == d.PerDay || fit >= d.Men) continue;
                d.Healed = fit;
                d.Start = double.IsNaN(d.PausedAt) ? Math.Max(d.Start, day) : d.PausedAt; // a siege moves it on when it ends
                d.PerDay = per;
            }
        }

        private Detachment Add(Waiting kind, int unit, string troopId, string cultureId, int men, float training, string place, string owner, double day, double ready, double per)
        {
            var d = new Detachment { Number = _next++, Kind = kind, Unit = unit, TroopId = troopId, CultureId = cultureId ?? "", Men = men, Training = training,
                PlaceId = place, OwnerId = owner, Start = day, ReadyDays = ready, PerDay = per };
            _all.Add(d.Number, d);
            return d;
        }

        /// <summary>The owner's men at a place who can join today, oldest first.</summary>
        public List<Detachment> ReadyAt(string place, string owner, double day) =>
            _all.Values.Where(d => d.PlaceId == place && d.OwnerId == owner && d.Ready(day) > 0).ToList();

        /// <summary>Takes ready men away. The caller puts exactly these into the roster and the unit store.</summary>
        public Arrival Take(int number, int most, double day)
        {
            if (!_all.TryGetValue(number, out Detachment d)) return null;
            int men = Math.Min(most, d.Ready(day));
            if (men <= 0) return null;
            var a = new Arrival { Unit = d.Unit, TroopId = d.TroopId, Men = men, Training = d.TrainingAt(day, men), Why = "depot" };
            d.Taken += men;
            if (d.Left == 0) _all.Remove(number);
            return a;
        }

        /// <summary>Closed off (a siege, a raid) or open again. While closed nobody comes, heals, trains or leaves.</summary>
        public void Close(string place, bool closed, double day)
        {
            foreach (Detachment d in _all.Values.Where(d => d.PlaceId == place && double.IsNaN(d.PausedAt) == closed))
                if (closed) d.PausedAt = day;
                else { d.Start += Math.Max(0, day - d.PausedAt); d.PausedAt = double.NaN; }
        }

        /// <summary>A place changes hands. Half of the men there get away to the refuge, if there is one; the wounded are taken. Returns the men lost.</summary>
        public int Fell(string place, string owner, Place refuge, double day)
        {
            int lost = 0;
            foreach (Detachment d in _all.Values.Where(d => d.PlaceId == place && d.OwnerId == owner).ToList())
            {
                int present = d.Present(day);
                int away = refuge == null || d.Kind == Waiting.Wounded ? 0 : (int)Math.Floor(present * UnitRules.EscapeShare);
                float training = d.TrainingAt(day, Math.Max(1, present));
                _all.Remove(d.Number);
                lost += present - away;
                if (away > 0) Add(Waiting.Trainees, d.Unit, d.TroopId, d.CultureId, away, training, refuge.Id, owner, day + refuge.DaysAway, 0, away);
            }
            return lost;
        }

        /// <summary>What the men cost today: half their wage for those who are there.</summary>
        public int Upkeep(string owner, double day, Func<string, int> wage) =>
            (int)Math.Ceiling(_all.Values.Where(d => d.OwnerId == owner).Sum(d => d.Present(day) * wage(d.TroopId) * UnitRules.DepotWage) - 1e-6);

        /// <summary>Men nobody has collected for long go home. Returns how many.</summary>
        public int Forget(double day)
        {
            int gone = 0;
            foreach (Detachment d in _all.Values.Where(d => double.IsNaN(d.PausedAt) && day - d.LastDay > UnitRules.DepotKeepDays).ToList())
            {
                gone += d.Left;
                _all.Remove(d.Number);
            }
            return gone;
        }

        // ---- Saving: lines of text, as for units ----

        public List<string> Write()
        {
            string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            var lines = new List<string> { "OverhaulDepots\t1\t" + _next };
            lines.AddRange(_pools.Select(p => string.Join("\t", "P", p.Key, N(p.Value.Key), N(p.Value.Value))));
            lines.AddRange(_all.Values.Select(d => string.Join("\t", "D", d.Number, d.Unit, (int)d.Kind, d.PlaceId, d.OwnerId, d.TroopId, d.CultureId,
                d.Men, d.Taken, N(d.Start), N(d.ReadyDays), N(d.PerDay), d.Training.ToString("R", CultureInfo.InvariantCulture), N(d.PausedAt), N(d.Healed), d.Serious ? 1 : 0)));
            return lines;
        }

        /// <summary>Replaces everything. Returns how many lines could not be read.</summary>
        public int Read(IList<string> lines)
        {
            _all.Clear(); _pools.Clear(); _next = 1;
            int bad = 0;
            foreach (string line in lines ?? new string[0])
            {
                string[] f = (line ?? "").Split('\t');
                try
                {
                    double D(int i) => double.Parse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture);
                    int I(int i) => int.Parse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
                    if (f[0] == "OverhaulDepots") _next = Math.Max(1, I(2));
                    else if (f[0] == "P") _pools[f[1]] = new KeyValuePair<double, double>(D(2), D(3));
                    else if (f[0] == "D")
                    {
                        var d = new Detachment { Number = I(1), Unit = I(2), Kind = (Waiting)I(3), PlaceId = f[4], OwnerId = f[5], TroopId = f[6], CultureId = f[7],
                            Men = I(8), Taken = I(9), Start = D(10), ReadyDays = D(11), PerDay = D(12), Training = (float)D(13), PausedAt = D(14),
                            Healed = f.Length > 15 ? D(15) : 0, Serious = f.Length > 16 && f[16] == "1" };
                        if (d.Number <= 0 || d.Men <= 0 || d.Taken < 0 || d.Taken >= d.Men || !(d.PerDay > 0 || (d.PerDay == 0 && d.Kind == Waiting.Wounded)) || !(d.Healed >= 0 && d.Healed <= d.Men) || !Enum.IsDefined(typeof(Waiting), d.Kind)
                            || double.IsNaN(d.Start) || _all.ContainsKey(d.Number)) bad++;
                        else _all.Add(d.Number, d);
                    }
                    else bad++;
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException) { bad++; }
            }
            if (_all.Count > 0) _next = Math.Max(_next, _all.Keys.Max() + 1);
            return bad;
        }
    }
}
