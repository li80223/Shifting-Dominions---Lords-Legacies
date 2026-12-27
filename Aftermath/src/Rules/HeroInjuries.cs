using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulAftermath.Rules
{
    public enum InjuryKind { Arm, Leg, Internal }
    public enum InjuryStage { Healing, Healed, OldWound }

    /// <summary>One injury a hero carries from battle to battle: healing, then either gone or an old wound for life.</summary>
    public sealed class HeroInjury
    {
        public readonly InjuryKind Kind;
        public InjuryStage Stage { get; private set; }
        /// <summary>Days left with ordinary care.</summary>
        public float DaysLeft { get; private set; }
        /// <summary>Days since it happened.</summary>
        public float Days { get; private set; }
        /// <summary>It was an old wound before it was hurt again, so it stays one.</summary>
        private bool _old;

        public HeroInjury(InjuryKind kind) { Kind = kind; Reopen(); }
        /// <summary>From a save.</summary>
        internal HeroInjury(InjuryKind kind, InjuryStage stage, float daysLeft, float days, bool old)
        {
            Kind = kind; Stage = stage; DaysLeft = daysLeft; Days = days; _old = old;
        }

        private float FullDays => Kind == InjuryKind.Internal ? Tuning.InternalDays : Tuning.LimbDays;

        /// <summary>Hurt in the same place again.</summary>
        internal void Reopen()
        {
            _old |= Stage == InjuryStage.OldWound;
            Stage = InjuryStage.Healing;
            DaysLeft = FullDays;
            Days = 0f;
        }

        /// <param name="care">1 = ordinary care on the march; see Healing.HeroCare.</param>
        /// <param name="roll">0 to 1, used once, when it has healed.</param>
        /// <param name="mayLeaveOldWound">False when he has enough of them already.</param>
        internal void Pass(float days, float care, bool mayLeaveOldWound, Func<float> roll)
        {
            if (Stage != InjuryStage.Healing) return;
            Days += days;
            DaysLeft -= days * Math.Min(Tuning.MostCare, Math.Max(0f, care));
            if (DaysLeft > 0f) return;
            DaysLeft = 0f;
            Stage = _old || (mayLeaveOldWound && roll() < ChanceOfOldWound) ? InjuryStage.OldWound : InjuryStage.Healed;
        }

        /// <summary>The slower it healed, the likelier.</summary>
        public float ChanceOfOldWound => Math.Min(Tuning.MostOldWoundChance, Tuning.OldWoundChance * Days / FullDays);

        internal bool WasOrIsOld => _old || Stage == InjuryStage.OldWound;
        internal float Strength => Stage == InjuryStage.Healing ? Tuning.HealingStrength : Stage == InjuryStage.OldWound ? Tuning.OldWoundStrength : 1f;
    }

    /// <summary>What one hero still carries. At most one injury of each kind.</summary>
    public sealed class HeroInjuries
    {
        private readonly List<HeroInjury> _all = new List<HeroInjury>();
        public IReadOnlyList<HeroInjury> All => _all;

        /// <summary>After a battle he didn't walk away from. Injuries he walked away with heal with his health.</summary>
        public void Hurt(InjuryKind kind)
        {
            HeroInjury known = _all.FirstOrDefault(i => i.Kind == kind);
            if (known == null) _all.Add(new HeroInjury(kind)); else known.Reopen();
        }

        /// <summary>From a save. False when he already has one of that kind.</summary>
        internal bool Restore(HeroInjury injury)
        {
            if (_all.Any(i => i.Kind == injury.Kind)) return false;
            if (injury.Stage != InjuryStage.Healed) _all.Add(injury);
            return true;
        }

        public void Pass(float days, float care, Func<float> roll)
        {
            foreach (HeroInjury injury in _all)
                injury.Pass(days, care, _all.Count(i => i.WasOrIsOld) < Tuning.MostOldWounds, roll);
            _all.RemoveAll(i => i.Stage == InjuryStage.Healed);
        }

        /// <summary>Strength left for fighting, 1 = unhurt. For the module that owns the soldiers' stats, at the start of a battle.</summary>
        public float Arms => Left(InjuryKind.Arm);
        /// <summary>Speed left for moving on foot, 1 = unhurt.</summary>
        public float Legs => Left(InjuryKind.Leg);

        private float Left(InjuryKind limb)
        {
            float left = 1f;
            foreach (HeroInjury injury in _all) if (injury.Kind == limb || injury.Kind == InjuryKind.Internal) left *= injury.Strength;
            return Math.Max(Tuning.LeastStrength, left);
        }
    }
}
