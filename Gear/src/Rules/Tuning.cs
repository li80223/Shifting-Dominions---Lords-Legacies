namespace OverhaulGear.Rules
{
    /// <summary>
    /// Every number that shapes the gear rules, in one place. All are first guesses. Wear runs from 0 (as new) to 1 (broken).
    /// Arrays are indexed by the enum named in their comment.
    /// </summary>
    public static class Tuning
    {
        // ---- Quality ----

        /// <summary>Gear tiers run from 1 to this; 0 is a tool or a toy.</summary>
        public const int TopTier = 6;
        /// <summary>Added to a weapon's tier share for its workmanship. By Workmanship: Poor to Legendary.</summary>
        public static readonly float[] WorkmanshipBonus = { -0.25f, -0.12f, 0f, 0.08f, 0.15f, 0.25f };

        // ---- Wear ----

        /// <summary>Wear at which a weapon stops being Sound, and at which it counts as Damaged.</summary>
        public const float WornFrom = 0.35f, DamagedFrom = 0.70f;
        /// <summary>
        /// Wear from one ordinary event (load 1) for a weapon of middling quality.
        /// By Use: HitBody, HitArmour, HitShield, HitWorld, GuardHeld, GuardBeaten, Shot.
        /// </summary>
        public static readonly float[] WearPerUse = { 0.0005f, 0.003f, 0.002f, 0.006f, 0.003f, 0.008f, 0.0015f };
        /// <summary>Wear is multiplied by the first at quality 0 and by the second at quality 1.</summary>
        public const float FragileAtWorst = 1.7f, FragileAtBest = 0.5f;
        /// <summary>
        /// How fast each kind wears. By WeaponFamily: Dagger, Sword, GreatSword, Axe, GreatAxe, Mace, GreatHammer, Spear, Thrown, Bow, Crossbow, Sling, Shield.
        /// Edges chip and shafts split; blunt heads hardly care. A shield wears by its own hit points in battle, not by these rules.
        /// </summary>
        public static readonly float[] FamilyWear = { 1f, 1f, 1f, 0.9f, 0.9f, 0.5f, 0.6f, 1.3f, 1f, 1f, 0.8f, 0.5f, 0f };
        /// <summary>Loads above this count as this, so one freak number can't ruin a weapon.</summary>
        public const float HighestLoad = 5f;

        // ---- Breaking ----

        /// <summary>
        /// Chance that a weapon worn to the limit breaks at one ordinary event (load 1), middling quality; a hard battle has about 25.
        /// It is 0 while the weapon is Sound and grows with the square of the wear beyond that: a quarter of this when it turns Damaged.
        /// </summary>
        public const float SnapAtLimit = 0.03f;
        /// <summary>Use and neglect wear a weapon no further than this. Only breaking takes it to 1, so it is always a matter of luck when.</summary>
        public const float WearLimit = 0.99f;
        /// <summary>From this load on, even a sound weapon can break: a couched lance, a galloping horse, a great hammer on a sword.</summary>
        public const float FreakLoad = 2f;
        /// <summary>Chance of that at exactly this load, middling quality. It grows with the load.</summary>
        public const float SnapByFreak = 0.002f;

        // ---- Care ----

        /// <summary>Wear a day of care in the field takes off. It can't mend what is already Damaged.</summary>
        public const float FieldCarePerDay = 0.01f;
        /// <summary>Rust and rot on a day when nobody looks after the weapon.</summary>
        public const float NeglectPerDay = 0.003f;
        /// <summary>A smith whose settlement can't make this tier still gets a weapon back to this wear.</summary>
        public const float PoorRepairLeaves = 0.35f;

        // ---- Armour in battle ----

        private const float Never = float.PositiveInfinity;
        /// <summary>
        /// Joules for each armour point of the spot: up to the first a blow leaves no mark, and the spot takes the second beyond that before it is
        /// ruined. By ArmourMade: Cloth, Leather, Mail, Scale, Plate, ScaleOverMail. How it fails, what a ruined spot keeps, then edge, point and blunt.
        /// </summary>
        public static readonly ArmourToughness[] ArmourTakes =
        {
            ArmourToughness.PerPoint(ArmourFails.Cuts, 0.1f, 1f, 12f, 0.5f, 19f, 0f, Never),
            ArmourToughness.PerPoint(ArmourFails.Cuts, 0.1f, 1.5f, 14f, 0.7f, 21f, 4f, 60f),
            ArmourToughness.PerPoint(ArmourFails.RingsTorn, 0.1f, 4f, 20f, 1f, 25f, 2f, 60f),
            ArmourToughness.PerPoint(ArmourFails.PlatesLost, 0.1f, 4f, 18f, 2f, 40f, 1.5f, 14f),
            ArmourToughness.PerPoint(ArmourFails.Dents, 0.3f, 5f, 60f, 3f, 80f, 1.8f, 16f),
            ArmourToughness.PerPoint(ArmourFails.PlatesLost, 0.4f, 4f, 25f, 2.2f, 50f, 1.5f, 18f),
        };
        /// <summary>Weight usual for one armour point, by Worn: Helmet, BodyArmour, Shoulders, Gloves, Boots. Heavier for its points = tougher, within the limits.</summary>
        public static readonly float[] UsualKgPerPoint = { 0.07f, 0.45f, 0.5f, 0.07f, 0.15f };
        public const float FlimsyArmour = 0.85f, StoutArmour = 1.15f;

        // ---- Armour between battles ----

        /// <summary>Spots worn up to this are mended in the field; anything worse waits for a smith.</summary>
        public const float FieldMendsUpTo = 0.3f;
        /// <summary>Wear a day in the field takes off such a spot. By ArmourMade: Cloth, Leather, Mail, Scale, Plate, ScaleOverMail. A dent needs an anvil.</summary>
        public static readonly float[] FieldMendPerDay = { 0.10f, 0.06f, 0.04f, 0.05f, 0.02f, 0.05f };
        /// <summary>A smith whose place can't make the piece's tier brings each spot back to this.</summary>
        public const float PoorArmourRepairLeaves = 0.3f;
        /// <summary>Mending a piece that is ruined everywhere costs this share of its price; less damage costs less in proportion.</summary>
        public const float ArmourRepairShare = 0.1f;

        // ---- Supply without the Technology module ----

        /// <summary>
        /// Prosperity a town needs for gear tiers 2 to 6. The game's towns start between 1,700 and 5,600, half of them above 3,500: tier 4 to 6
        /// at the start, as in Technology's own plan. War lowers prosperity, and with it the gear.
        /// </summary>
        public static readonly float[] TownProsperityForTier = { 0f, 800f, 1600f, 3500f, 5300f };
        /// <summary>Castles have an armourer, villages a smithy at best.</summary>
        public const int CastleTier = 3, VillageTier = 1;

        // ---- Bows and crossbows ----

        /// <summary>Joules per point of the game's missile damage: the same as in Damage, or draw weights stop fitting the hits.</summary>
        public const float JoulesPerRangedDamage = 1.6f;
        /// <summary>
        /// Joules an arrow gets for each kilogram of draw weight. A real war bow of 73 kg (160 pounds) gives about 150 J. Short recurved
        /// bows waste a little less. A crossbow's string moves only a hand's width, so it needs several times the force; light ones pull further.
        /// </summary>
        public const float LongbowJPerKg = 2.1f, ShortBowJPerKg = 2.35f, LightCrossbowJPerKg = 0.8f, HeavyCrossbowJPerKg = 0.49f;
        /// <summary>The heaviest crossbow spanned by hand with a belt hook, and with a lever. Above that it takes a windlass.</summary>
        public const float HandSpansKg = 160f, LeverSpansKg = 245f;

        /// <summary>What a man can draw fully: untrained, more for each point of skill, and this much more at the end of the strength branch.</summary>
        public const float DrawKgUntrained = 24f, DrawKgPerSkill = 0.17f, StrengthDraws = 0.2f;
        /// <summary>A bow drawn only part of the way gives (share drawn) to this power. Above 1, so too strong a bow never beats one that fits.</summary>
        public const float HalfDrawnLoses = 1.5f;
        /// <summary>Seconds to put an arrow on the string, x the first at skill 0 and the second at 300; and to draw a bow at the limit of one's strength, x 1.5.</summary>
        public const float NockSeconds = 2.2f, NockSlowest = 1.3f, NockFastest = 0.6f, DrawSeconds = 0.8f;
        /// <summary>Breath for one draw and for a second at full draw, at the limit of one's strength. A sprint costs 8 a second in Combat, a swing 4.</summary>
        public const float DrawBreath = 4f, HoldBreath = 12f;
        /// <summary>Length of the steady moment with a toy bow and at the limit of one's strength.</summary>
        public const float SteadyMost = 4f, SteadyAtLimit = 0.7f;
        /// <summary>Added to the shake for a bow twice as heavy as he can draw.</summary>
        public const float TooStrongShakes = 1f;
        /// <summary>Right after the draw the aim still swings this much more, and settles in so many seconds.</summary>
        public const float UnsettledShake = 1.8f, SettleSeconds = 0.4f;
        /// <summary>After the steady moment the shake grows by this share per second, at the limit of one's strength. It ends at the most.</summary>
        public const float TiringPerSecond = 0.6f, MostShake = 5f;

        /// <summary>Seconds to reload at middling skill, and breath it costs. By Spanning: None, Hand, Lever, Windlass.</summary>
        public static readonly float[] SpanSeconds = { 0f, 7f, 10f, 17f }, SpanBreath = { 0f, 12f, 9f, 8f };
        /// <summary>Reloading takes this many times as long at skill 0 and at 300.</summary>
        public const float SpanSlowest = 1.25f, SpanFastest = 0.75f;
        /// <summary>A crossbow is steady without effort.</summary>
        public const float CrossbowShake = 0.45f, CrossbowSteadySeconds = 30f;

        // ---- Arrows and bolts ----

        /// <summary>By ArrowKind: Plain, Bodkin, Broadhead, Fire, Blunt. On sharpness, and on the wound of what gets through.</summary>
        public static readonly float[] ArrowSharpness = { 1f, 1.2f, 0.7f, 0.6f, 0f }, ArrowWound = { 1f, 0.85f, 1.3f, 1f, 1f };
        /// <summary>Share of the arrows that can be used again when the field is ours: of those that hit something, and of those that missed.</summary>
        public const float GatherHit = 0.25f, GatherMissed = 0.55f;
        /// <summary>Arrows and bolts a soldier carries at most. The game gives one quiver of about 25, often two.</summary>
        public const int Quiver = 30, BoltCase = 20;

        // ---- Units refilling their arms ----

        /// <summary>
        /// The smallest place that makes a kind at all. By ArmKind: Dagger, Sword, GreatSword, Axe, Mace, GreatAxe, GreatHammer, Spear, LongSpear,
        /// Polearm, Javelin, ThrowingAxe, ThrowingKnife, Sling, Bow, Crossbow, Shield. Village smiths make tools, and what is nearly one.
        /// </summary>
        public static readonly Place[] MadeFrom =
        {
            Place.Village, Place.Castle, Place.Town, Place.Village, Place.Castle, Place.Village, Place.Castle, Place.Village, Place.Village,
            Place.Castle, Place.Village, Place.Village, Place.Village, Place.Village, Place.Village, Place.Town, Place.Village,
        };
        /// <summary>Arms handed over in a day at most. By Place: Village, Castle, Town.</summary>
        public static readonly float[] ArmsPerDay = { 5f, 15f, 40f };
        /// <summary>Gold for a plain generic arm of tier 1 to 6, and how much dearer or cheaper each kind is. By ArmKind, as above.</summary>
        public static readonly float[] PriceByTier = { 15f, 35f, 80f, 180f, 400f, 900f };
        public static readonly float[] PriceOfKind = { 0.4f, 1f, 1.4f, 0.6f, 0.7f, 0.9f, 1f, 0.5f, 0.6f, 1.1f, 0.4f, 0.5f, 0.3f, 0.2f, 0.8f, 1.5f, 0.6f };
        /// <summary>Arms in use are only replaced by bought ones when they are more than this many tiers below. Loot of that much less is still kept as a reserve.</summary>
        public const int WorthReplacing = 1;
        /// <summary>Spares kept from loot, as a share of the men who carry that kind.</summary>
        public const float SpareShare = 0.25f;

        /// <summary>Full quivers a unit lays in for each archer. Arrows come in bundles; a place makes so many bundles for each arm it could make.</summary>
        public const float ReserveBattles = 3f, BundlesPerArm = 2f;
        public const int Bundle = 25;
        /// <summary>Gold for one arrow or bolt, and for one with a point against armour, which takes a unit and a place of at least this tier.</summary>
        public const float ArrowPrice = 0.2f, PointPrice = 0.6f;
        public const int PointsFromTier = 3;

        // ---- Smithing ----

        /// <summary>
        /// Bars of metal in one arm; 0 = not made at a forge. By ArmKind: Dagger, Sword, GreatSword, Axe, Mace, GreatAxe, GreatHammer, Spear,
        /// LongSpear, Polearm, Javelin, ThrowingAxe, ThrowingKnife, Sling, Bow, Crossbow, Shield.
        /// </summary>
        public static readonly int[] MetalPerArm = { 1, 3, 4, 2, 3, 3, 4, 1, 1, 3, 1, 1, 1, 0, 0, 0, 0 };
        /// <summary>Skill at which a smith does decent plain work, for tier 1 to 6. The game asks 50 for each tier of a weapon's parts.</summary>
        public static readonly float[] ForgeSkill = { 0f, 40f, 85f, 135f, 190f, 250f };
        /// <summary>Points of skill that each grade of metal above the needed one is worth.</summary>
        public const float BetterMetalHelps = 12f;
        /// <summary>
        /// For at least Inferior, Common, Fine, Masterwork, Legendary: how far above the needed skill it becomes an even matter, and the most it can
        /// ever reach. The width says how much luck there is.
        /// </summary>
        public static readonly float[] StepFrom = { -65f, -20f, 40f, 90f, 140f }, StepMost = { 1f, 1f, 0.8f, 0.45f, 0.15f };
        public const float StepWidth = 20f;
        /// <summary>Each earlier copy of the same design takes away from what it teaches.</summary>
        public const float CopiesTeachLess = 0.2f;
        /// <summary>A town pays this share of the last price for the next one of a kind, never less than the second. After so many days it has forgotten half of them.</summary>
        public const float NextCopySells = 0.85f, LeastSeriesPrice = 0.3f, TownForgetsDays = 21f;
        /// <summary>Bars of metal a middling smith works into plain arms in a day, for tier 1 to 6, and how much slower a beginner and faster a master is.</summary>
        public static readonly float[] LotPerDay = { 24f, 20f, 15f, 10f, 6f, 3f };
        public const float LotSlowest = 0.6f, LotFastest = 1.4f;
        /// <summary>Share of the metal that melting gives back.</summary>
        public const float MeltGivesBack = 0.6f;

        // ---- Loot ----

        /// <summary>Share of his arms a man leaves to the winner: dead, captured, and fled. The rest is ruined, lost or carried off.</summary>
        public const float DeadLeave = 0.5f, CapturedLeave = 0.9f, FleeingDrop = 0.05f;
        /// <summary>Whoever runs throws away what hinders him.</summary>
        public const float FleeingThrowAway = 0.35f;
        public static readonly ArmKind[] ThrownAwayByFleeing = { ArmKind.Shield, ArmKind.LongSpear, ArmKind.Polearm, ArmKind.Spear };
        /// <summary>Share of our own dead men's arms we find again on our field.</summary>
        public const float OwnFound = 0.8f;
        /// <summary>Chance that a looted arm of tier 1 to 6 is better than plain, and how many of those are masterwork and legendary.</summary>
        public static readonly float[] FineByTier = { 0f, 0.002f, 0.005f, 0.01f, 0.02f, 0.04f };
        public const float MasterworkShare = 0.25f, LegendaryShare = 0.05f;
        /// <summary>Traders pay this share of the price for used generic arms.</summary>
        public const float LootSellsFor = 0.2f;

        /// <summary>
        /// Armour and horses: how much dearer than a generic arm of the same tier. By Worn: Helmet, BodyArmour, Shoulders, Gloves, Boots, Harness, Horse.
        /// </summary>
        public static readonly float[] PriceOfWorn = { 0.8f, 3f, 0.8f, 0.4f, 0.4f, 2f, 2f };
        /// <summary>Share a dead man's armour, and a rider's horse and harness, that the winner gets. Prisoners' armour goes by CapturedLeave.</summary>
        public const float DeadLeaveArmour = 0.4f, DeadLeaveHorse = 0.3f, CapturedLeaveHorse = 0.6f;
        /// <summary>Traders pay this share of a horse's price.</summary>
        public const float HorseSellsFor = 0.5f;
    }
}
