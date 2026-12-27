namespace OverhaulBattleAI.Rules
{
    /// <summary>What a soldier is to the enemy he was given. Who that is, is decided elsewhere (<c>Game/Opponents.cs</c>).</summary>
    public enum OpponentRole
    {
        /// <summary>This enemy is his. First, so that whoever says nothing has an opponent.</summary>
        Main,
        /// <summary>He helps a friend against this enemy. Same rules: he takes his turn like the others.</summary>
        Helper,
        /// <summary>He has none, and could take one.</summary>
        Free,
        /// <summary>He has none and shouldn't: called away, or too far from his place.</summary>
        None
    }

    /// <summary>Why his opponent is someone else than before, for the log.</summary>
    public enum OpponentChange { Unknown, HeFell, HeLeaves, OutOfReach, Attacked, HadNone, HasNone }

    public static class Opposing
    {
        public static bool Has(OpponentRole role) => role == OpponentRole.Main || role == OpponentRole.Helper;

        /// <summary>The reason as far as it can be seen from outside, while the game changes opponents without giving one.</summary>
        /// <param name="had">He had one, and has one now.</param>
        /// <param name="gap">Metres to the old one now.</param>
        public static OpponentChange Guess(bool had, bool has, bool oldFell, bool oldLeaves, float gap, bool newAttacksHim) =>
            !had ? OpponentChange.HadNone : oldFell ? OpponentChange.HeFell : !has ? OpponentChange.HasNone : oldLeaves ? OpponentChange.HeLeaves
            : gap > Tuning.CareFromM ? OpponentChange.OutOfReach : newAttacksHim ? OpponentChange.Attacked : OpponentChange.Unknown;
    }
}
