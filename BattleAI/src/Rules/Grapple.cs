using System;

namespace OverhaulBattleAI.Rules
{
    /// <summary>One man who might take hold of one enemy, or already has.</summary>
    public struct Grip
    {
        /// <summary>Metres from middle to middle, and how far a man can grab. The second is Combat's figure.</summary>
        public float Gap, GrabM;
        /// <summary>The weapons in hand, in metres; 0 = bare hands.</summary>
        public float OwnLength, HisLength;
        /// <summary>Combat's chance that a throw works, 0 to 1: his strength against the enemy's stamina.</summary>
        public float ThrowOdds;
        /// <summary>0 = none, 1 = the best in the game.</summary>
        public float HisArmour;
        /// <summary>0 to 1, like Skill 0 to 300.</summary>
        public float Skill, HisSkill;
        /// <summary>He is the one who took hold, so he can simply let go.</summary>
        public bool Seizer;
        /// <summary>
        /// The enemy in the hold keeps striking at him, also between two blows (<see cref="Grappling.KeepsStriking"/>). Not the same as
        /// the contract's IsStriking, which is true only while a blow is on its way.
        /// </summary>
        public bool HeStrikes;
        /// <summary>The enemy is locked in his own attack or step, so he can't counter.</summary>
        public bool HeIsLocked;
        /// <summary>1 = unhurt, 0 = can't fight.</summary>
        public float Fitness;
        public bool Winded;
        /// <summary>Friends who are free to use the opening, and enemies near enough to reach him in a hold, besides this one.</summary>
        public int Friends, OtherFoes;
        /// <summary>He stands in a tight line or shield wall.</summary>
        public bool InLine;
        /// <summary>Either of the two rides.</summary>
        public bool Mounted;
        /// <summary>Someone already holds this enemy.</summary>
        public bool Taken;
    }

    /// <summary>The same names as HoldMove in the contracts. A bridge translates them by name, never by number.</summary>
    public enum HoldMove
    {
        /// <summary>Get him away and be free again.</summary>
        PushOff,
        /// <summary>Keep him close, for the friends who are coming or because close is where he is weak.</summary>
        PullIn,
        Throw,
        /// <summary>Swing or stab at his face with whatever he holds.</summary>
        Attack,
        /// <summary>Only for the one who took hold.</summary>
        LetGo,
        /// <summary>Only parry. Against a long weapon that is also the way to wrench it from him.</summary>
        Defend
    }

    /// <summary>
    /// The decisions around a hold. How it goes, and whether a man who is grabbed counters in time, is Combat's business.
    /// </summary>
    public static class Grappling
    {
        /// <summary>Reasons that no advantage outweighs.</summary>
        public static bool Never(in Grip g) =>
            g.Gap > g.GrabM || g.OtherFoes > 0 || g.InLine || g.Mounted || g.Taken || g.Winded || g.Fitness < Tuning.HoldFitness;

        /// <summary>How good an idea it is, 0 to 1.</summary>
        public static float Worth(in Grip g)
        {
            if (Never(g)) return 0;
            float worth = Math.Max(Tuning.HoldWeapon * UpClose(g.OwnLength), g.OwnLength + Tuning.ShorterByM <= g.HisLength ? Tuning.HoldShorter : 0)
                - Tuning.HoldOwnRisk * Disarm(g.OwnLength)
                + Tuning.HoldThrow * g.ThrowOdds + Tuning.HoldArmour * g.HisArmour
                + Tuning.HoldPerFriend * Math.Max(0, Math.Min(Tuning.HoldFriendsCount, g.Friends))
                + (g.HeIsLocked ? Tuning.HoldLocked : -Tuning.HoldCounter * g.HisSkill);
            return Math.Max(0, Math.Min(1, worth));
        }

        /// <param name="worth">What he takes it for: <see cref="Distance.Believed"/> of <see cref="Worth"/>.</param>
        public static bool Starts(in Grip g, float worth) => !Never(g) && worth >= Tuning.HoldFrom;

        /// <summary>What a weapon still does to a face half a metre away: a dagger all, a sword about a fifth, a spear nothing. After Damage's rule.</summary>
        public static float UpClose(float length) =>
            length <= 0 ? Tuning.UpCloseFist : length <= Tuning.UpCloseFullM ? 1
                : length <= Tuning.UpCloseSwordM ? Num.Lerp(1, Tuning.UpCloseSword, (length - Tuning.UpCloseFullM) / (Tuning.UpCloseSwordM - Tuning.UpCloseFullM))
                : Num.Lerp(Tuning.UpCloseSword, 0, (length - Tuning.UpCloseSwordM) / (Tuning.UpCloseNoneM - Tuning.UpCloseSwordM));

        /// <summary>
        /// How easily a weapon is wrenched away once it is caught: never a dagger, more the longer it is. Combat decides whether it happens;
        /// this is its figure for two equally strong men, so that a soldier knows what he risks.
        /// </summary>
        public static float Disarm(float length) =>
            Tuning.DisarmMost * Num.Clamp01((length - Tuning.UpCloseFullM) / (Tuning.DisarmFullM - Tuning.UpCloseFullM));

        /// <summary>The chance that so many blows in a row are parried that a weapon can be lost. One parry alone never takes it.</summary>
        public static float Caught(float parrierSkill) =>
            (float)Math.Pow(Tuning.HoldParryBase + Tuning.HoldParrySkill * Num.Clamp01(parrierSkill), Tuning.ParriesToDisarm);

        /// <summary>Whether a man who struck so many seconds ago is still at it. Otherwise the one who parries would give up between two blows.</summary>
        public static bool KeepsStriking(float secondsSinceHisBlow) => secondsSinceHisBlow <= Tuning.StrikesAgainWithin;

        /// <summary>Whether a blow in a hold is worth the risk of losing the weapon with it.</summary>
        public static bool Strikes(in Grip g) =>
            Choices.HoldAttacks == HoldArms.Always
            || UpClose(g.OwnLength) - Disarm(g.OwnLength) * Caught(g.HisSkill) >= Tuning.HoldStrikesFrom;

        /// <summary>What he does once they are locked together. The same for the man who was grabbed, but he can't let go.</summary>
        public static HoldMove Next(in Grip g)
        {
            if (g.ThrowOdds >= Tuning.ThrowsFrom) return HoldMove.Throw;
            if (g.OtherFoes > 0 || g.Winded) return g.Seizer ? HoldMove.LetGo : HoldMove.PushOff;
            // Friends do more harm than a long blade up close.
            if (g.Friends > 0 && UpClose(g.OwnLength) < 0.5f) return HoldMove.PullIn;
            // His long weapon is the prize; it takes skill to catch it.
            if (g.HeStrikes && g.Skill >= Tuning.HoldCatchesFrom && Disarm(g.HisLength) > Disarm(g.OwnLength) + 0.1f && UpClose(g.OwnLength) < 0.5f) return HoldMove.Defend;
            if (Strikes(g)) return HoldMove.Attack;
            return g.OwnLength + Tuning.ShorterByM <= g.HisLength ? HoldMove.PullIn : HoldMove.PushOff;
        }
    }

    public enum EmptyHanded { DrawSideArm, PickUp, FightOn, BehindFriends }

    /// <summary>What a man does whose weapon was wrenched from his hand.</summary>
    public static class Disarmed
    {
        /// <param name="weaponM">Metres to a weapon on the ground he could use.</param>
        /// <param name="enemyM">Metres to the nearest enemy who can strike.</param>
        public static EmptyHanded Choose(bool sideArm, bool held, float weaponM, float enemyM)
        {
            if (sideArm) return EmptyHanded.DrawSideArm;
            if (held) return EmptyHanded.FightOn;
            return weaponM <= Tuning.PicksUpWithinM && enemyM >= weaponM + Tuning.PicksUpClearM ? EmptyHanded.PickUp : EmptyHanded.BehindFriends;
        }
    }

    public enum Beside
    {
        /// <summary>The pair is none of his business.</summary>
        OwnFight,
        /// <summary>Strike the enemy in the pair, from the side away from the friend.</summary>
        Strike,
        /// <summary>Stand between the pair and the enemies who come for it.</summary>
        Cover
    }

    /// <summary>What a man does when a friend beside him is locked together with an enemy, whoever started it.</summary>
    public static class Pairs
    {
        /// <param name="free">No enemy of his own is upon him.</param>
        /// <param name="inLine">He has a place in a tight line, so he can only do what he can reach from there.</param>
        /// <param name="reaches">He can hit the enemy in the pair without a step.</param>
        /// <param name="striking">Friends who already strike at that enemy, and friends who already cover.</param>
        /// <param name="threats">Free enemies near the pair.</param>
        public static Beside Choose(bool free, bool inLine, bool reaches, int striking, int covering, int threats)
        {
            if (!free) return Beside.OwnFight;
            if (inLine) return reaches && striking < Tuning.PairStrikers ? Beside.Strike : Beside.OwnFight;
            if (striking == 0) return Beside.Strike;
            if (covering < Math.Min(threats, Tuning.PairCovers)) return Beside.Cover;
            return threats == 0 && striking < Tuning.PairStrikers ? Beside.Strike : Beside.OwnFight;
        }
    }
}
