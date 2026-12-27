using System;

namespace OverhaulBattleAI.Rules
{
    public enum Attack { None, Swing, Stab }

    /// <summary>What an attack costs in time. The figures are Combat's; a weapon that can't stab or can't swing has 0 there.</summary>
    public struct AttackTimes
    {
        /// <summary>Seconds of wind-up, while the aim can still move.</summary>
        public float WindUpSwing, WindUpStab;
        /// <summary>Seconds from the release until he can answer again.</summary>
        public float Stab, Swing;
    }

    /// <summary>
    /// When a man commits to an attack. After the release he is frozen, so an attack that an enemy steps out of leaves him open.
    /// Swinging and stepping aside themselves are Combat's business.
    /// </summary>
    public static class Committing
    {
        /// <param name="hemmedIn">The enemy stands between his neighbours and has no room to step aside.</param>
        public static Attack Choose(in Facing f, in Exposure him, bool hemmedIn, in AttackTimes own)
        {
            if (f.Gap > Distance.Reach(f)) return Attack.None;
            bool canStab = own.Stab > 0 && f.Gap > Distance.Inside(f.OwnLength);
            float sees = Tuning.SeesDodge + (1 - Tuning.SeesDodge) * Clamp01(f.Skill);
            float stab = canStab ? Worth(1, sees * Dodges(f, him, hemmedIn, own.WindUpStab), Price(f, own.Stab)) : float.MinValue;
            float swing = own.Swing > 0 ? Worth(Tuning.SwingWorth, sees * Dodges(f, him, hemmedIn, own.WindUpSwing) * Tuning.SwingDodged, Price(f, own.Swing)) : float.MinValue;
            if (Math.Max(stab, swing) < Wants(f)) return Attack.None;
            return stab >= swing ? Attack.Stab : Attack.Swing;
        }

        /// <summary>The chance that this enemy steps out of a stab, 0 to 1.</summary>
        public static float Dodges(in Facing f, in Exposure him, bool hemmedIn, float windUp)
        {
            if (hemmedIn || him.TurnedAway || (him.OpenSeconds > 0 && him.OpenSeconds >= windUp)) return 0;
            float chance = Tuning.DodgeBase + Tuning.DodgeFromSkill * Clamp01(f.HisSkill);
            return chance * (him.Busy ? Tuning.DodgeBusy : 1) * (1 - (1 - Tuning.DodgeWinded) * Distance.Low(him.Winded));
        }

        /// <summary>What a miss costs him: the time he is frozen, and who is there to use it or to cover him.</summary>
        public static float Price(in Facing f, float lockedSeconds) =>
            Math.Max(Tuning.MissLeast, Math.Min(1, lockedSeconds) + Tuning.MissPerFoe * Few(f.OtherFoes) - Tuning.MissPerFriend * Few(f.Friends));

        private static float Worth(float hit, float dodged, float price) => (1 - dodged) * hit - dodged * price;

        /// <summary>How much an attack must be worth to him. Waiting wears it down until anything will do.</summary>
        private static float Wants(in Facing f)
        {
            if (f.Charging) return -Tuning.WorstWorth;
            float worn = Clamp01(f.Waited / (f.Attacker ? Tuning.PatienceAttacker : Tuning.PatienceSeconds));
            return Tuning.AttackWorth - (Tuning.AttackWorth + Tuning.WorstWorth) * worn;
        }

        private static int Few(int n) => Math.Max(0, Math.Min(Tuning.NeighboursCount, n));

        private static float Clamp01(float v) => Math.Max(0, Math.Min(1, v));
    }

    public enum Punishment
    {
        /// <summary>Too late, too far, or too dangerous: let it pass.</summary>
        Leave,
        /// <summary>No time for a blow, but time to get inside with the shorter weapon.</summary>
        GoIn,
        /// <summary>Time for a full blow before the enemy can answer.</summary>
        Strike
    }

    /// <summary>What a man does with an enemy who overcommitted.</summary>
    public static class Punishing
    {
        /// <summary>Seconds before he acts on what he sees.</summary>
        public static float Reaction(float skill) => Tuning.ReactRaw - (Tuning.ReactRaw - Tuning.ReactMaster) * Math.Max(0, Math.Min(1, skill));

        /// <param name="openSeconds">How long the enemy still can't answer.</param>
        /// <param name="ownBlow">Seconds from the start of his own quickest attack until it lands.</param>
        public static Punishment Choose(in Facing f, float openSeconds, float ownBlow)
        {
            float metres = Math.Max(0, f.Gap - Distance.Reach(f));
            if (f.OtherFoes > 0 && metres > Tuning.ChasesM) return Punishment.Leave;
            float left = openSeconds - Reaction(f.Skill);
            if (left - metres / Tuning.GoesInAt >= ownBlow) return Punishment.Strike;
            float toInside = Math.Max(0, f.Gap - Distance.Inside(f.HisLength));
            bool shorter = f.OwnLength + Tuning.ShorterByM <= f.HisLength;
            return shorter && f.OtherFoes == 0 && left >= toInside / Tuning.GoesInAt ? Punishment.GoIn : Punishment.Leave;
        }
    }
}
