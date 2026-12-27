namespace OverhaulBattleAI.Rules
{
    /// <summary>What the AI gives orders to.</summary>
    public enum Control
    {
        /// <summary>Each man finds his own way and looks after the men beside him.</summary>
        Men,
        /// <summary>Each unit is a formation of its own.</summary>
        Units,
        /// <summary>More units than formations: units with the same job share one.</summary>
        Wings
    }

    public static class Scale
    {
        /// <summary>1 = each man's own judgement leads, 0 = the unit's.</summary>
        /// <param name="men">Men his side has on the field.</param>
        public static float OwnJudgement(int men) => 1 - Num.Clamp01((men - Tuning.IndividualsBelow) / (float)(Tuning.UnitsLeadFrom - Tuning.IndividualsBelow));

        /// <summary>Each side answers for itself: a small band fights as individuals even against an army.</summary>
        /// <param name="men">Men the side still has, including those not yet on the field.</param>
        /// <param name="before">What it used so far; null at the start of the battle.</param>
        public static Control Of(int men, int units, Control? before = null)
        {
            int limit = Tuning.IndividualsBelow;
            if (before != null) limit += before == Control.Men ? Tuning.ScaleMargin : -Tuning.ScaleMargin;
            if (men < limit) return Control.Men;
            return units > Tuning.Formations ? Control.Wings : Control.Units;
        }
    }
}
