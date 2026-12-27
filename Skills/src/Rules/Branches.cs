using System;
using System.Collections.Generic;

namespace OverhaulSkills.Rules
{
    /// <summary>What a soldier wears and rides, for his branches.</summary>
    public struct Kit
    {
        /// <summary>Armour and helmet together.</summary>
        public float ArmourKg;
        public bool Horse, BowOrCrossbow, Thrown, Spear;
    }

    /// <summary>
    /// How far a man has come in each branch, 0 to 1. The two branches of a skill together never exceed 1.
    /// This, and a man's skills, is all other modules get from us; what a branch does is theirs to decide.
    /// </summary>
    public readonly struct Standing
    {
        public readonly float Strength, Agility, Shock, Scout;

        public Standing(float strength, float agility, float shock, float scout)
        {
            Strength = strength; Agility = agility; Shock = shock; Scout = scout;
        }

        public float Of(Branch branch) =>
            branch == Branch.Strength ? Strength : branch == Branch.Agility ? Agility : branch == Branch.Shock ? Shock : branch == Branch.Scout ? Scout : 0f;

        public override string ToString() => FormattableString.Invariant($"strength {Strength:0.00} agility {Agility:0.00} shock {Shock:0.00} scout {Scout:0.00}");
    }

    public static class Branches
    {
        /// <summary>
        /// A hero goes one step per perk of a branch. The last perk of the skill adds one more to whichever branch has more picks,
        /// and half a step to each when they are level. All steps of one branch and the last perk make 1.
        /// </summary>
        public static Standing OfHero(ICollection<string> perks)
        {
            Split(perks, Branch.Strength, Branch.Agility, GameSkill.Athletics, out float strength, out float agility);
            Split(perks, Branch.Shock, Branch.Scout, GameSkill.Riding, out float shock, out float scout);
            return new Standing(strength, agility, shock, scout);
        }

        /// <summary>A soldier has no perks: his skill says how far he is, his gear says which way.</summary>
        public static Standing OfSoldier(float athletics, float riding, Kit kit, float leastStrength = 0f)
        {
            float a = Full(athletics), r = kit.Horse ? Full(riding) : 0f, strong = Tuning.SoldiersByGear ? Math.Max(leastStrength, StrengthShare(kit.ArmourKg)) : 0.5f, scout = Tuning.SoldiersByGear ? ScoutShare(kit) : 0.5f;
            return new Standing(a * strong, a * (1f - strong), r * (1f - scout), r * scout);
        }

        public static float StrengthShare(float armourKg) =>
            Clamp01((armourKg - Tuning.LightArmourKg) / (Tuning.HeavyArmourKg - Tuning.LightArmourKg));

        public static float ScoutShare(Kit kit)
        {
            float scout = kit.BowOrCrossbow ? Tuning.ScoutWithBow : kit.Thrown ? Tuning.ScoutWithThrown : Tuning.ScoutWithNeither;
            return Clamp01(kit.Spear ? scout - Tuning.SpearTakesFromScout : scout);
        }

        /// <summary>Which branch the last perk of a skill follows; None when both have the same number of picks.</summary>
        public static Branch Leading(ICollection<string> perks, GameSkill skill)
        {
            Branch one = skill == GameSkill.Athletics ? Branch.Strength : Branch.Shock, other = skill == GameSkill.Athletics ? Branch.Agility : Branch.Scout;
            int a = Picks(perks, one), b = Picks(perks, other);
            return a > b ? one : b > a ? other : Branch.None;
        }

        private static void Split(ICollection<string> perks, Branch one, Branch other, GameSkill skill, out float first, out float second)
        {
            float a = Picks(perks, one), b = Picks(perks, other);
            if (Has(perks, PerkPlan.LastOf(skill).Id))
            {
                if (a > b) a++;
                else if (b > a) b++;
                else { a += 0.5f; b += 0.5f; }
            }
            if (!Tuning.MixBranches) { float lead = a - b; if (lead <= 0) a = 0; if (lead >= 0) b = 0; }
            float steps = PerkPlan.StepsIn(one) + 1;
            first = a / steps; second = b / steps;
        }

        private static int Picks(ICollection<string> perks, Branch branch)
        {
            int n = 0;
            foreach (Perk perk in PerkPlan.All) if (perk.Branch == branch && Has(perks, perk.Id)) n++;
            return n;
        }

        private static bool Has(ICollection<string> perks, string id) => perks != null && perks.Contains(id);

        private static float Full(float skill) => Clamp01(skill / Tuning.FullSkill);
        private static float Clamp01(float x) => Math.Max(0f, Math.Min(1f, x));
    }
}
