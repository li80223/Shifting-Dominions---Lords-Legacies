using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>A town or castle as the manager sees it. The defaults are those of a quiet, well-kept place.</summary>
    public sealed class Place
    {
        public string Id, Owner, Culture;
        public bool IsTown;
        /// <summary>0 to 100, the game's own.</summary>
        public float Loyalty = 60;
        public float FoodDays = 30;
        /// <summary>Against what is usual for this place: 1 = as rich as ever.</summary>
        public float Wealth = 1;
        public int Militia, Garrison;
        /// <summary>Since the present owner took it.</summary>
        public float HeldDays = 1000;
        public float BesiegedDays;
        public float DaysSinceSack = 1000;
        /// <summary>At a coast, steppe or desert that strangers can come from.</summary>
        public bool AtEdge;
        /// <summary>Within sight of the player or half a day's ride.</summary>
        public bool NearPlayer;
        /// <summary>Places that trade with it.</summary>
        public List<string> Links = new List<string>();

        public float Land => IsTown ? Tuning.TownLand : Tuning.CastleLand;
    }

    /// <summary>A kingdom, or an independent clan with land.</summary>
    public sealed class Realm
    {
        public string Id, Culture, Leader;
        /// <summary>The game's own measure of its soldiers. The rules read it as men.</summary>
        public float Strength;
        /// <summary>A clan that rose against its lord. The game makes it an ordinary clan after 30 days, but it stays marked here until it joins or founds a kingdom.</summary>
        public bool FromRebellion;
        public float DaysSinceRising;
        public List<string> Enemies = new List<string>();
    }

    /// <summary>A kingdom that is gone.</summary>
    public sealed class FallenRealm
    {
        public string Id, Culture;
        /// <summary>A living member of its ruling family, or null.</summary>
        public string Heir;
    }

    /// <summary>Who may have a reason to help the player, best reason first.</summary>
    public enum FriendKind { GratefulLord, OldCompanion, EnemyOfEnemy, FreeCompany }

    public sealed class Friend
    {
        public FriendKind Kind;
        public string Id;
        /// <summary>Men this friend can spare.</summary>
        public int Men;
        /// <summary>Why, in words that finish "... because". Always true.</summary>
        public string Why;
    }

    public sealed class PlayerView
    {
        public PlayerReading Reading;
        /// <summary>The kingdom the player belongs to, or null.</summary>
        public string Realm;
        /// <summary>The nearest settlement.</summary>
        public string Near;
        public float CampedDays, HungryDays;
        /// <summary>Wounded that nobody treats, as a share of the party.</summary>
        public float Untreated;
        public List<Friend> Friends = new List<Friend>();
    }

    /// <summary>What Technology's story asks for. The defaults hold without that module.</summary>
    public sealed class StoryView
    {
        public float ExpectedPowers = Tuning.ExpectedPowers;
        /// <summary>Realms and settlements the story still needs.</summary>
        public HashSet<string> Protected = new HashSet<string>();
        public HashSet<Tool> Forbidden = new HashSet<Tool>();
        /// <summary>The last large event of the story, in days since the campaign began.</summary>
        public float? LastEvent;
    }

    /// <summary>Everything the rules may know about the campaign, on one day. Plain values, no game types.</summary>
    public sealed class Snapshot
    {
        /// <summary>Days since the campaign began, in days of a normal year (see <see cref="Calendar"/>).</summary>
        public float Day;
        public List<Realm> Realms = new List<Realm>();
        public List<Place> Places = new List<Place>();
        public List<FallenRealm> Fallen = new List<FallenRealm>();
        public PlayerView Player;
        public StoryView Story = new StoryView();
        /// <summary>Deserters and other men without a lord.</summary>
        public int MasterlessMen;
        /// <summary>Soldiers the whole world lost in the past 84 days.</summary>
        public int MenLost;
        /// <summary>Wealth of all settlements against the start of the campaign.</summary>
        public float WorldWealth = 1;

        public Realm Realm(string id) => Realms.FirstOrDefault(r => r.Id == id);
        public Place Place(string id) => Places.FirstOrDefault(p => p.Id == id);
        public IEnumerable<Place> Of(string realm) => Places.Where(p => p.Owner == realm);
        public float LandOf(string realm) => Of(realm).Sum(p => p.Land);

        /// <summary>Realms without land count by their soldiers only.</summary>
        public WorldReading Read() => new WorldReading(Day,
            Realms.Select(r => new Power(r.Id, Of(r.Id).Count(p => p.IsTown), Of(r.Id).Count(p => !p.IsTown), r.Strength)),
            Places.Count(p => p.HeldDays <= Tuning.Season));
    }

    /// <summary>The rules count in days of a normal year of 84. The game's fast mode has 24, so convert at the edge, in both directions.</summary>
    public static class Calendar
    {
        public static float ToRules(float gameDays, float daysInYear) => gameDays * Tuning.Year / daysInYear;
        public static float ToGame(float ruleDays, float daysInYear) => ruleDays * daysInYear / Tuning.Year;

        /// <summary>A warning must be long enough to act on, and riding takes as many days in fast mode as otherwise.</summary>
        public static float Warning(float daysInYear) =>
            System.Math.Max(Tuning.Warning, ToRules(Tuning.LeastWarningInGameDays, daysInYear));
    }
}
