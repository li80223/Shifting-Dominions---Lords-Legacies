using System;

namespace OverhaulGear.Rules
{
    public enum ConditionState { Sound, Worn, Damaged, Broken }

    /// <summary>What a weapon just did. Order matters: Tuning uses it.</summary>
    public enum Use { HitBody, HitArmour, HitShield, HitWorld, GuardHeld, GuardBeaten, Shot }

    /// <summary>
    /// How one weapon is holding up. Use wears it from Sound to Worn to Damaged. The more worn it is, the likelier each
    /// further use breaks it, and a freak load may break even a sound one. Care and repair bring it back. Broken stays broken: it is replaced or made anew.
    /// </summary>
    public struct Condition
    {
        /// <summary>0 = as new, 1 = broken. Never outside that.</summary>
        public float Wear { get; private set; }

        public Condition(float wear) => Wear = float.IsNaN(wear) ? 0f : PieceStats.Clamp(wear, 0f, 1f);

        public ConditionState State =>
            Wear >= 1f ? ConditionState.Broken : Wear >= Tuning.DamagedFrom ? ConditionState.Damaged : Wear >= Tuning.WornFrom ? ConditionState.Worn : ConditionState.Sound;

        /// <summary>1 = as new, 0 = broken, as the contracts count it.</summary>
        public float Left => 1f - Wear;

        /// <summary>
        /// One use. Load 1 is an ordinary hit; for a guard it is Combat's strain. Roll is a random number from 0 up to 1.
        /// True when the weapon broke just now.
        /// </summary>
        public bool Suffer(Use use, float load, WeaponStats weapon, float roll)
        {
            float frailty = Tuning.FamilyWear[(int)weapon.Family] * Frailty(weapon.Quality);
            if (State == ConditionState.Broken || frailty <= 0f || !(load > 0f)) return false;
            load = Math.Min(load, Tuning.HighestLoad);

            float past = Math.Max(0f, Wear - Tuning.WornFrom) / (1f - Tuning.WornFrom);
            float snap = Tuning.SnapAtLimit * past * past * load;
            if (load >= Tuning.FreakLoad) snap += Tuning.SnapByFreak * load / Tuning.FreakLoad;
            Wear = roll < snap * frailty ? 1f : Tire(Tuning.WearPerUse[(int)use] * load * frailty);
            return State == ConditionState.Broken;
        }

        /// <summary>Days in the field, looked after or not. Care cleans and whets; it doesn't mend a damaged weapon. Neglect alone never breaks one.</summary>
        public void Pass(float days, bool caredFor)
        {
            if (State == ConditionState.Broken || !(days > 0f)) return;
            if (!caredFor) Wear = Tire(Tuning.NeglectPerDay * days);
            else if (State != ConditionState.Damaged) Wear = Math.Max(0f, Wear - Tuning.FieldCarePerDay * days);
        }

        /// <summary>A smith's work. False when it can't be done: a broken weapon has to be made anew.</summary>
        public bool Repair(int weaponTier, int smithTier)
        {
            if (State == ConditionState.Broken || smithTier <= 0) return false;
            Wear = Math.Min(Wear, smithTier >= weaponTier ? 0f : Tuning.PoorRepairLeaves);
            return true;
        }

        private float Tire(float wear) => Math.Max(Wear, Math.Min(Tuning.WearLimit, Wear + wear));

        private static float Frailty(float quality) => Tuning.FragileAtWorst + (Tuning.FragileAtBest - Tuning.FragileAtWorst) * PieceStats.Clamp(quality, 0f, 1f);
    }
}
