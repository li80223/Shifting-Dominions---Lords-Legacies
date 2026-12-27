using System;

namespace OverhaulAftermath.Rules
{
    /// <summary>Which of a hero's wounds from a battle stay with him afterwards.</summary>
    public static class BattleInjuries
    {
        /// <summary>The one lasting injury he takes from this battle, or null. Only the worst counts, so one bad day never cripples him.</summary>
        /// <param name="felled">He was knocked out. Whoever walks away heals with his health.</param>
        /// <param name="known">What Damage says of him; null when nobody knows.</param>
        /// <param name="played">False for a simulated battle.</param>
        /// <param name="roll">0 to 1.</param>
        public static InjuryKind? Lasting(bool felled, Wounds? known, bool played, bool player, Func<float> roll)
        {
            Choices choices = Choices.Now;
            if (!felled || !(player ? choices.PlayerKeepsInjuries : choices.HeroesKeepInjuries) || !(played || choices.InjuriesInSimulatedBattles)) return null;
            if (known == null)
            {
                if (roll() >= Tuning.InjuryChanceUnknown) return null;
                float kind = roll();
                return kind < 1 / 3f ? InjuryKind.Arm : kind < 2 / 3f ? InjuryKind.Leg : InjuryKind.Internal;
            }
            Wounds wounds = known.Value;
            if ((wounds & Wounds.Internal) != 0) return InjuryKind.Internal;
            bool arm = (wounds & Wounds.WeakArm) != 0, leg = (wounds & Wounds.WeakLeg) != 0;
            if (arm && leg) return roll() < 0.5f ? InjuryKind.Arm : InjuryKind.Leg;
            // An open wound alone closes with his health, and so does a knock on the head.
            return arm ? InjuryKind.Arm : leg ? InjuryKind.Leg : (InjuryKind?)null;
        }
    }
}
