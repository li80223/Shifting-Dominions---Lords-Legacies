namespace OverhaulTechnology.Rules
{
    /// <summary>
    /// Every tuning number of the module. All are first guesses; nothing has been tried in the game.
    /// Days are game days. A game year is 84 of them, or 24 in the game's fast mode.
    /// </summary>
    public static class Tuning
    {
        /// <summary>The open design questions. Replace it to try another set.</summary>
        public static Options Choice = new Options();

        // ---- Craft: the gear tier a settlement's people know how to make, 0 to 6 ----

        public const float MaxCraft = 6f;

        /// <summary>
        /// Craft at the start of a campaign, between the poorest and the richest settlement of its kind.
        /// Prosperity for towns and castles, hearths for villages. At the start of a campaign towns have 1,700 to 5,600
        /// (half of them above 3,400), castles 420 to 1,100 and villages 100 to 825.
        /// </summary>
        public static readonly StartCraft
            TownStart = new StartCraft(1500f, 4f, 5000f, 6f),
            CastleStart = new StartCraft(400f, 3.5f, 1000f, 4.5f),
            VillageStart = new StartCraft(100f, 1f, 800f, 2f);

        /// <summary>The part of every loss of craft that can never be learned again by itself.</summary>
        public static float LostForGood => Choice.LostForGood;

        /// <summary>A settlement's special craft starts this much higher than its others.</summary>
        public const float SpecialityBonus = 0.5f;

        /// <summary>A workshop can mend gear this many tiers above what it can make.</summary>
        public const int RepairAhead = 1;

        /// <summary>A culture's better (noble) troops need a settlement that makes gear of this tier.</summary>
        public const int NobleTroopsTier = 3;

        /// <summary>A place needs this much horse craft to sell mounts bred in its villages.</summary>
        public const float HorsesFromCraft = 2f;

        // ---- What each blow of war does: devastation added (0 to 1), tiers of craft lost ----

        public static Harm Of(Blow blow)
        {
            switch (blow)
            {
                case Blow.Raided: return new Harm(0.50f, 0.20f);
                case Blow.VillageRaided: return new Harm(0.05f, 0f);
                case Blow.Besieged: return new Harm(0.10f, 0f);
                case Blow.TakenMercy: return new Harm(0.15f, 0.10f);
                case Blow.TakenPillaged: return new Harm(0.35f, 0.50f);
                case Blow.TakenDevastated: return new Harm(0.60f, 1.20f);
                case Blow.Rebellion: return new Harm(0.20f, 0.20f);
                case Blow.Starved: return new Harm(0.003f, 0.004f);
                case Blow.CutOff: return new Harm(0f, 0.001f);
                case Blow.LeftInRuins: return new Harm(0f, 0.002f);
                default: return default;
            }
        }

        /// <summary>
        /// How a loss is spread over the crafts; the five average 1. Raiders drive off the horses, a sack burns the forges,
        /// hunger empties the stables and sends the fletchers away, and a place without trade first loses its armourers.
        /// </summary>
        public static float Share(Blow blow, CraftField field)
        {
            if (!Choice.SplitCrafts) return 1f;
            switch (blow)
            {
                case Blow.Raided: return Pick(field, 0.8f, 0.6f, 0.8f, 2.0f, 0.8f);
                case Blow.TakenMercy:
                case Blow.TakenPillaged:
                case Blow.TakenDevastated: return Pick(field, 1.1f, 1.2f, 0.9f, 0.9f, 0.9f);
                case Blow.Starved: return Pick(field, 0.8f, 0.8f, 1.1f, 1.5f, 0.8f);
                case Blow.CutOff: return Pick(field, 1.1f, 1.5f, 0.8f, 0.8f, 0.8f);
                case Blow.LeftInRuins: return Pick(field, 1.1f, 1.2f, 0.9f, 0.8f, 1.0f);
                default: return 1f;
            }
        }

        private static float Pick(CraftField field, float smithing, float armour, float bows, float horses, float building)
        {
            switch (field)
            {
                case CraftField.Smithing: return smithing;
                case CraftField.Armour: return armour;
                case CraftField.Bows: return bows;
                case CraftField.Horses: return horses;
                default: return building;
            }
        }

        /// <summary>Above this devastation people leave and take their craft along.</summary>
        public const float RuinsDevastation = 0.50f;
        /// <summary>Below this share of its usual trade a place is cut off.</summary>
        public const float CutOffTrade = 0.25f;

        /// <summary>Hunger, ruins and lost trade never take craft below this: someone always stays. Raids and sacks can.</summary>
        public const float SlowLossFloor = 1.5f;

        // ---- Recovery ----

        /// <summary>Devastation repaired per day in peace: 0.6 is gone after 86 days.</summary>
        public const float RepairPerDay = 0.007f;
        /// <summary>Share of that while the war is near.</summary>
        public const float RepairInDanger = 0.25f;
        /// <summary>Tiers of craft learned again per day, in peace and below the devastation limit: 0.42 in a normal year.</summary>
        public const float RelearnPerDay = 0.005f;
        public const float RelearnBelowDevastation = 0.25f;
        /// <summary>Safe days in a row before anyone takes on apprentices again.</summary>
        public const int PeaceBeforeLearning = 14;

        // ---- Knowledge that travels ----

        /// <summary>Trade teaches up to this many tiers below the better place, and never above what a place knew at the start.</summary>
        public const float TradeTeachesBelow = 1f;
        /// <summary>Tiers of lost knowledge that come within reach again per day of full trade: 0.05 a year.</summary>
        public const float TradeTeachesPerDay = 0.0006f;

        /// <summary>A hired master makes this much learnable, and teaches this part of it at once.</summary>
        public const float MasterTeaches = 0.5f, MasterTeachesAtOnce = 0.2f;
        /// <summary>He must know this much more than the pupils do.</summary>
        public const float MasterMustLead = 0.5f;
        /// <summary>His price: this much gold, times the tier he teaches, squared: 5,000 for tier 2 and 45,000 for tier 6.</summary>
        public const float MasterPrice = 1250f;

        // ---- Goods and prices (all guesses; the simulation in tests/ is what they were tried on) ----

        /// <summary>Stock for this many days gives the usual price.</summary>
        public const float EnoughDays = 20f;
        /// <summary>Half the usual stock makes a good 1.5 times as dear.</summary>
        public const float PriceCurve = 0.6f;
        /// <summary>The part of the way to its right price that a price goes each day.</summary>
        public const float PriceStep = 0.15f;
        /// <summary>How strongly people save when a good is dear.</summary>
        public const float Thrift = 0.7f, FoodThrift = 0.15f;
        /// <summary>People get by on this share of the food they would like.</summary>
        public const float LeanFood = 0.7f;
        /// <summary>A great war adds this much to the need for gear and horses.</summary>
        public const float WarNeed = 1f;

        private const float GearLow = 0.5f, GearHigh = 3f;

        public static GoodInfo Info(Good good) => Infos[(int)good];

        private static readonly GoodInfo[] Infos =
        {
            new GoodInfo(12f, 20f, 0.3f, 4f, 0.01f, false),       // Food
            new GoodInfo(50f, 2f, 0.3f, 3f, 0.005f, false),       // Drink
            new GoodInfo(50f, 0f, 0.3f, 4f, 0f, false),           // Ore
            new GoodInfo(25f, 1.5f, 0.3f, 4f, 0.002f, false),     // Wood
            new GoodInfo(60f, 0f, 0.3f, 4f, 0.002f, false),       // Fibre
            new GoodInfo(50f, 0f, 0.3f, 4f, 0.005f, false),       // Hides
            new GoodInfo(300f, 0.15f, 0.4f, 4f, 0.002f, false),   // Horses
            new GoodInfo(180f, 0.5f, 0.3f, 3f, 0.001f, false),    // Cloth
            new GoodInfo(160f, 0.4f, 0.3f, 3f, 0.001f, false),    // Leather
            new GoodInfo(180f, 0.5f, 0.3f, 3f, 0.001f, false),    // Tools
            new GoodInfo(400f, 0.1f, 0.3f, 4f, 0f, false),        // Luxury
            new GoodInfo(150f, 0.5f, GearLow, GearHigh, 0.001f, true), new GoodInfo(600f, 0.15f, GearLow, GearHigh, 0.001f, true), new GoodInfo(2500f, 0.03f, GearLow, GearHigh, 0.001f, true),    // Weapons
            new GoodInfo(250f, 0.3f, GearLow, GearHigh, 0.001f, true), new GoodInfo(1200f, 0.1f, GearLow, GearHigh, 0.001f, true), new GoodInfo(6000f, 0.015f, GearLow, GearHigh, 0.001f, true),   // Armour
            new GoodInfo(100f, 0.3f, GearLow, GearHigh, 0.002f, true), new GoodInfo(400f, 0.1f, GearLow, GearHigh, 0.002f, true), new GoodInfo(1500f, 0.02f, GearLow, GearHigh, 0.002f, true)     // Bows
        };

        // ---- Caravans ----

        /// <summary>Pieces and gold per trip.</summary>
        public const float CaravanLoad = 300f, CaravanPurse = 10000f;
        /// <summary>Days in each town, and the least profit per day worth setting out for.</summary>
        public const float CaravanStay = 0.5f, CaravanDailyCost = 60f;
        /// <summary>Buys only what sells this much dearer.</summary>
        public const float CaravanMargin = 0.10f;
        /// <summary>Leaves this share of the usual stock behind, and brings no more than fills this share.</summary>
        public const float CaravanLeaves = 0.5f, CaravanFills = 1.2f;
        /// <summary>Map's roads were 1.27 times as long on the one route measured. Loads or numbers grow by this in answer.</summary>
        public const float LongRoadFactor = 1.27f;

        // ---- Workshops ----

        /// <summary>A crew's labour per day, and the upkeep and basic wages it costs, with or without work.</summary>
        public const float ShopLabour = 10f, ShopWages = 80f;
        /// <summary>
        /// Undecided: piece wages for one unit of labour. Masters of fine work ask far more than weavers. Together with competition
        /// this aims at about 50 to 200 gold of profit a day in a healthy town.
        /// </summary>
        public static float PieceWage(int tier) => tier >= 5 ? 60f : tier >= 3 ? 35f : 16f;
        /// <summary>Undecided: an AI owner also leaves a trade that pays when another would pay this much more a day.</summary>
        public const float ShopTempted = 100f;
        /// <summary>Share of the market price a shop gets; the trader keeps the rest.</summary>
        public const float ShopSellsAt = 0.9f;
        /// <summary>A shop stops when the shelves hold this many times the usual stock.</summary>
        public const float ShopFills = 1.5f;
        public const float ShopCapital = 10000f, ShopBuilding = 8000f, ShopChangeCost = 2000f;
        /// <summary>Days of loss before an AI owner acts, days that count in the average profit, and the hope of profit that opens a closed shop.</summary>
        public const int ShopPatience = 30, ShopMonth = 30;
        public const float ShopOpensAt = 60f;
        /// <summary>Crew of the hidden craftsmen per 1,000 prosperity, as a share of a workshop's crew.</summary>
        public const float CraftsmenPer1000 = 0.3f;

        private static Amount Of(Good good, float count) => new Amount(good, count);

        public static readonly Recipe[] Recipes =
        {
            new Recipe(ShopKind.Smithy, Good.Tools, CraftField.Smithing, 0, 3f, Of(Good.Ore, 1f), Of(Good.Wood, 0.5f)),
            new Recipe(ShopKind.Weaponsmith, Good.PlainWeapons, CraftField.Smithing, 1, 2f, Of(Good.Ore, 1f), Of(Good.Wood, 0.5f)),
            new Recipe(ShopKind.Weaponsmith, Good.GoodWeapons, CraftField.Smithing, 3, 6f, Of(Good.Ore, 3f), Of(Good.Tools, 0.5f)),
            new Recipe(ShopKind.Weaponsmith, Good.FineWeapons, CraftField.Smithing, 5, 20f, Of(Good.Ore, 6f), Of(Good.Tools, 1f), Of(Good.Luxury, 0.2f)),
            new Recipe(ShopKind.Armourer, Good.PlainArmour, CraftField.Armour, 1, 3f, Of(Good.Hides, 2f), Of(Good.Ore, 1f)),
            new Recipe(ShopKind.Armourer, Good.GoodArmour, CraftField.Armour, 3, 10f, Of(Good.Ore, 6f), Of(Good.Leather, 1f)),
            new Recipe(ShopKind.Armourer, Good.FineArmour, CraftField.Armour, 5, 40f, Of(Good.Ore, 15f), Of(Good.Leather, 2f), Of(Good.Cloth, 1f), Of(Good.Tools, 1f)),
            new Recipe(ShopKind.Bowyer, Good.PlainBows, CraftField.Bows, 1, 1.5f, Of(Good.Wood, 1.5f)),
            new Recipe(ShopKind.Bowyer, Good.GoodBows, CraftField.Bows, 3, 4.5f, Of(Good.Wood, 4f), Of(Good.Hides, 1f)),
            new Recipe(ShopKind.Bowyer, Good.FineBows, CraftField.Bows, 5, 12f, Of(Good.Wood, 6f), Of(Good.Hides, 2f), Of(Good.Leather, 1f)),
            new Recipe(ShopKind.Weaver, Good.Cloth, CraftField.Building, 0, 2.5f, Of(Good.Fibre, 1.5f)),
            new Recipe(ShopKind.Tannery, Good.Leather, CraftField.Building, 0, 2.5f, Of(Good.Hides, 1.5f)),
            new Recipe(ShopKind.Brewery, Good.Drink, CraftField.Building, 0, 0.8f, Of(Good.Food, 1.5f)),
            new Recipe(ShopKind.Silversmith, Good.Luxury, CraftField.Building, 0, 8f, Of(Good.Ore, 3f))
        };

        // ---- The story ----

        /// <summary>When the world is looked at and a story branch chosen, in years from the start.</summary>
        public static readonly float[] ReviewYears = { 1f, 3f, 6f };

        /// <summary>One realm holds this share of all towns and castles: unification.</summary>
        public const float UnifiedShare = 0.40f;
        /// <summary>Nobody holds more than this: the realms have broken up.</summary>
        public const float BrokenShare = 0.15f;
        /// <summary>Average devastation, or share of the world's craft lost, that makes a dark age.</summary>
        public const float DarkDevastation = 0.30f, DarkCraftLost = 0.35f;

        /// <summary>At least this many days between two story events.</summary>
        public const int StoryPause = 20;

        /// <summary>Limits on a lasting change to a settlement: per day, or as a share for output; its length; how many at one place.</summary>
        public const float PressureLoyalty = 3f, PressureProsperity = 10f, PressureOutput = 0.5f;
        public const int PressureMaxDays = 168, PressuresPerPlace = 4;

        /// <summary>How fast settlements recover in each branch.</summary>
        public static float Recovery(Branch branch)
        {
            switch (branch)
            {
                case Branch.Unification: return 1.5f;
                case Branch.Breakup: return 0.75f;
                case Branch.DarkAge: return 0.5f;
                default: return 1f;
            }
        }

        /// <summary>
        /// How many real powers the world should have in each branch, for the campaign manager. It counts "effective powers":
        /// 1 / the sum of the squared shares, so six equal realms are 6.
        /// </summary>
        public static float ExpectedPowers(Branch branch)
        {
            switch (branch)
            {
                case Branch.Unification: return 2f;
                case Branch.Breakup: return 8f;
                case Branch.DarkAge: return 4f;
                default: return 5f;
            }
        }
    }

    /// <summary>Craft at a poor and at a rich settlement, straight line in between.</summary>
    public readonly struct StartCraft
    {
        private readonly float _poor, _poorCraft, _rich, _richCraft;

        public StartCraft(float poor, float poorCraft, float rich, float richCraft)
        {
            _poor = poor; _poorCraft = poorCraft; _rich = rich; _richCraft = richCraft;
        }

        public float At(float wealth)
        {
            float share = (wealth - _poor) / (_rich - _poor);
            return _poorCraft + (_richCraft - _poorCraft) * (share < 0f ? 0f : share > 1f ? 1f : share);
        }
    }
}
