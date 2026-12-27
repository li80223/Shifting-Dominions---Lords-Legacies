using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulUnits
{
    /// <summary>Ways a clan can get men. Volunteers and followers are always there.</summary>
    [Flags]
    public enum Ways
    {
        Followers = 1, Volunteers = 2,
        /// <summary>Bands come by themselves.</summary>
        Bands = 4,
        /// <summary>Whole units raised at a town or castle: pay, wait, collect.</summary>
        Drill = 8,
        /// <summary>Whole units called up from the land.</summary>
        Levy = 16,
        Companies = 32,
        /// <summary>Standing units with depots, and clan parties that raise their own.</summary>
        Standing = 64
    }

    /// <summary>What decides how a clan gets men.</summary>
    public sealed class ClanNow
    {
        public string CultureId = "";
        public int Tier;
        /// <summary>Under a mercenary contract.</summary>
        public bool Mercenary;
        /// <summary>Holds land, or serves a lord who does. Without it nobody can be called up.</summary>
        public bool Land;

        public UnitStyle Style => UnitRules.StyleOf(CultureId);
    }

    /// <summary>A band that would join.</summary>
    public sealed class Band
    {
        public string CultureId;
        public int Tier, Men, Until;
        /// <summary>Share of the ordinary recruiting price they ask for.</summary>
        public double PriceShare;
    }

    /// <summary>What a clan may raise as a whole unit; empty Refused when it may.</summary>
    public sealed class RaiseTerms
    {
        public UnitStyle Style;
        public int Men, Tier;
        public string Refused = "";
    }

    /// <summary>How the ways to get men open up with clan tier, by culture and contract. No state.</summary>
    public static class Recruiting
    {
        public static Ways Open(ClanNow c)
        {
            Ways w = Ways.Followers | Ways.Volunteers;
            if (c.Tier >= UnitRules.BandsFrom) w |= Ways.Bands;
            // A mercenary's own trade: a tier earlier. But he has no land to call men up from.
            if (c.Tier >= UnitRules.CompaniesFrom - (c.Mercenary ? 1 : 0)) w |= Ways.Companies;
            if (c.Tier >= UnitRules.UnitsFrom)
            {
                if (c.Style == UnitStyle.Drilled) w |= Ways.Drill;
                if (c.Style == UnitStyle.Levied && c.Land && !c.Mercenary) w |= Ways.Levy;
            }
            if (c.Tier >= UnitRules.StandingFrom && c.Land) w |= Ways.Standing;
            return w;
        }

        /// <summary>What unit the clan may raise at a place. The order itself is a <see cref="DepotStore"/> offer for unit 0, with these men and this tier.</summary>
        public static RaiseTerms Raise(ClanNow c, Place p, int onOrder)
        {
            Ways open = Open(c);
            var t = new RaiseTerms { Style = c.Style };
            if ((open & (Ways.Drill | Ways.Levy)) == 0)
                t.Refused = c.Style == UnitStyle.Warband ? "your people come to a leader by themselves" : c.Tier < UnitRules.UnitsFrom ? "your name isn't known well enough"
                    : c.Mercenary ? "a sword for hire can't call men from the land" : "you need land to call men from";
            else if (onOrder >= UnitRules.RaiseAtOnce(c.Tier)) t.Refused = "enough new units are being raised";
            else if (p.Kind == PlaceKind.Village && t.Style == UnitStyle.Drilled) t.Refused = "only towns and castles drill men";
            else
            {
                t.Men = Math.Max(1, (int)Math.Round(UnitRules.FullStrength(p.CultureId) * UnitRules.RaiseShare(c.Tier), MidpointRounding.AwayFromZero));
                t.Tier = Math.Max(1, Math.Min(UnitRules.RaiseTier(c.Tier), p.BestTier));
            }
            return t;
        }

        /// <summary>Gold to sign a company on, wages of its first ten days included.</summary>
        public static int CompanyPrice(ClanNow c, int men, int wageEach) => (int)Math.Ceiling(men * (double)wageEach * UnitRules.CompanyPrice(c.Mercenary));

        /// <summary>Men in a company for hire: more for a clan with a name. luck: 0 to 1.</summary>
        public static int CompanyMen(ClanNow c, string cultureId, double luck) =>
            Math.Max(5, (int)Math.Round(UnitRules.FullStrength(cultureId) * Math.Min(1, 0.4 + 0.1 * c.Tier + 0.2 * luck)));
    }

    /// <summary>A clan's fame, which draws warbands and fades, and the band now asking to join. Main thread only.</summary>
    public sealed class FameBook
    {
        private double _fame, _day;
        /// <summary>The day the last band came or was offered.</summary>
        private double _lastBand = -1000;

        public Band Offer { get; private set; }

        public double Fame(double day) => _fame * Math.Pow(0.5, Math.Max(0, day - _day) / UnitRules.FameHalfLife);

        /// <summary>
        /// A battle is over. weight: 0 to 1, how hard it was; ownShare: the share of the own men who fell. Count a battle in several stages once.
        /// Returns the fame won, or lost (negative).
        /// </summary>
        public double Battle(bool won, int enemiesFallen, double weight, double ownShare, double day)
        {
            double had = Fame(day), now = had;
            if (!won) now = had * (1 - (1 - UnitRules.FameAfterRout) * Math.Max(0, Math.Min(1, ownShare)));
            else if (enemiesFallen >= UnitRules.FameLeastFallen)
                now = Math.Min(UnitRules.FameCap, had + Math.Min(UnitRules.FameAtMost, enemiesFallen / 100.0 * UnitRules.FamePerHundred * Math.Max(0, Math.Min(1, weight))));
            _fame = now; _day = day;
            return now - had;
        }

        /// <summary>
        /// Whether a band turns up now: once a day with gained 0, or right after a battle with the fame it gave. landCulture is the people around.
        /// The three lucks are numbers from 0 to 1. At most one band stands waiting, and there are some days between two.
        /// </summary>
        public Band Look(ClanNow c, string landCulture, double gained, double day, double luckComes, double luckSize, double luckTier)
        {
            if (Offer != null && day > Offer.Until) Offer = null;
            if (Offer != null || day - _lastBand < UnitRules.BandRest) return null;
            double fame = Fame(day);
            double chance = gained > 0 ? UnitRules.BandChanceAfter(c.Style, c.Tier, gained) : UnitRules.BandChance(c.Style, c.Tier, fame);
            if (luckComes >= chance) return null;
            // Free peoples follow a name wherever it is; elsewhere the band is of the leader's own people if those are warbands, or outlaws.
            string culture = UnitRules.StyleOf(landCulture) == UnitStyle.Warband ? landCulture : c.Style == UnitStyle.Warband ? c.CultureId : "looters";
            Offer = new Band
            {
                CultureId = culture, PriceShare = UnitRules.BandPrice(c.Style), Until = (int)Math.Ceiling(day + UnitRules.OfferDays),
                Men = Math.Max(3, (int)Math.Round(UnitRules.FullStrength(culture) * UnitRules.BandShare(c.Tier, fame, luckSize))),
                Tier = Math.Min(4, 1 + (int)(luckTier * (1 + c.Tier / 2.0)))
            };
            _lastBand = day;
            return Offer;
        }

        /// <summary>The offer has been taken or turned down.</summary>
        public Band Close(double day) { Band b = Offer; Offer = null; _lastBand = day; return b; }

        public string Write()
        {
            string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            string s = string.Join("\t", "F", N(_fame), N(_day), N(_lastBand));
            return Offer == null ? s : s + "\t" + string.Join("\t", Offer.CultureId, N(Offer.Tier), N(Offer.Men), N(Offer.Until), N(Offer.PriceShare));
        }

        /// <summary>False, and an empty book, when the line can't be read.</summary>
        public bool Read(string line)
        {
            _fame = _day = 0; _lastBand = -1000; Offer = null;
            string[] f = (line ?? "").Split('\t');
            var v = new double[f.Length];
            for (int i = 1; i < f.Length; i++)
                if (i != 4 && (!double.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || double.IsNaN(v[i]) || double.IsInfinity(v[i]))) return false;
            if (f[0] != "F" || f.Length < 4) return false;
            _fame = Math.Max(0, Math.Min(UnitRules.FameCap, v[1])); _day = v[2]; _lastBand = v[3];
            if (f.Length >= 9) Offer = new Band { CultureId = f[4], Tier = (int)v[5], Men = (int)v[6], Until = (int)v[7], PriceShare = v[8] };
            return true;
        }
    }
}
