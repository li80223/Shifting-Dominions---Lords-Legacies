namespace OverhaulBattleAI.Rules
{
    /// <summary>
    /// Numbers of <see cref="Pairing"/>. All UNDECIDED: the user decided only that a man without an opponent helps a friend by default, if his
    /// place in his unit allows it.
    /// </summary>
    public static class PairingTuning
    {
        /// <summary>Whether a man without an opponent helps a friend. Decided by the user, 2026-12-26: yes.</summary>
        public static bool HelpsFriends = true;
        /// <summary>Men who may help against one enemy, besides the one whose opponent he is. Our suggestion: with one, two at most go at a man.</summary>
        public static int HelpersMost = 1;

        /// <summary>Metres within which he looks for an opponent, and for a friend's fight to join.</summary>
        public const float SeeksM = 6f;
        /// <summary>He gives his opponent up when he is farther than this, or out of what his place allows by the slack, for so many seconds.</summary>
        public const float KeepsM = 6.5f, PlaceSlackM = 0.5f, LostAfter = 2f;
        /// <summary>
        /// Two who are this near are fighting, also while they wait for an opening (up to 3.8 m, spear against spear). Who didn't get that near
        /// to his opponent for so many seconds takes a free enemy who is nearer by the last number.
        /// </summary>
        public const float ContactM = 4f, NeverMetAfter = 5f, NearerByM = 1.5f;
        /// <summary>Attacked by another, he turns to him when his own opponent is this much out of his reach of him, and not more often than this.</summary>
        public const float OutOfHisReachM = 0.3f, TurnsApart = 3f;
        /// <summary>A helper stays for at least so long before he looks for an opponent of his own.</summary>
        public const float HelpsAtLeast = 2f;
        /// <summary>Who is less fit than this (health times breath) doesn't go to help.</summary>
        public const float HelpsFromFit = 0.3f;
        /// <summary>A friend stands in the way when he is this near to the straight line to the enemy.</summary>
        public const float InTheWayM = 0.5f;

        // ---- Whom he takes: the least metres, after adding and taking off these ----

        /// <summary>The enemy attacks him; has him as his opponent; attacks a friend who has another one already.</summary>
        public const float WorthAttacksMe = 2f, WorthFacesMe = 1.5f, WorthSavesFriend = 1f;
        /// <summary>A friend is in the way. In a formation that rules the enemy out.</summary>
        public const float CostsInTheWay = 2f;
        /// <summary>Whom he helps: per enemy too many on the friend, up to a most, and for a friend at the end of his strength.</summary>
        public const float WorthPerFoe = 2f, WorthSpent = 2f;
        public const int FoesCount = 2;
    }
}
