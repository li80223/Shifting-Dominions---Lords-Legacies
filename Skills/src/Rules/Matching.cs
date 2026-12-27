using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulSkills.Rules
{
    /// <summary>Which numbers soldiers get: the game's own, moved to the new weapon skills, or those also brought into line with our combat.</summary>
    public enum SoldierNumbers { Converted, Matched }

    /// <summary>What a soldier fights as.</summary>
    public enum Job { Line, TwoHands, Archer, Crossbow, Shock, Scout }

    /// <summary>What we know of a soldier type before we match it.</summary>
    public struct Recruit
    {
        public SkillSet Skills;
        public int Level, Athletics, Riding;
        public float ArmourKg;
        public bool Horse;
        /// <summary>Every kind of weapon in his sets, each way it can be used.</summary>
        public ICollection<string> Carried;
    }

    /// <summary>
    /// Brings soldiers into line with our combat. Each rank has a band for his main weapon, and each job a share of that band for everything
    /// else. Who is inside keeps his number; who is outside is moved most of the way to the nearer edge. So with the main
    /// weapon nobody overtakes a man of his own rank and job, and what made a line special is still there, only smaller.
    /// </summary>
    public static class Matching
    {
        /// <summary>The game's own tiers, 0 to 6, by level.</summary>
        public static int Rank(int level) => Math.Max(0, Math.Min(Tuning.MainBand.Length - 1, (int)Math.Ceiling((level - 5) / 5.0)));

        /// <summary>From his gear. Only a rider with javelins needs his (converted) skills too: he is a scout when he throws as well as he fights.</summary>
        public static Job JobOf(Recruit man)
        {
            ICollection<string> carried = man.Carried;
            bool bow = carried.Contains("Bow"), crossbow = carried.Contains("Crossbow");
            if (man.Horse)
            {
                List<WeaponSkill> has = Has(carried);
                SkillSet skills = man.Skills;
                return bow || crossbow || has.Contains(WeaponSkill.Thrown) && has.All(s => skills[s] <= skills[WeaponSkill.Thrown]) ? Job.Scout : Job.Shock;
            }
            return bow ? Job.Archer : crossbow ? Job.Crossbow : !carried.Any(WeaponSkills.IsShield) && TwoHanded(carried) ? Job.TwoHands : Job.Line;
        }

        /// <summary>From the game's own numbers to the ones he fights with, as Tuning.Soldiers says. The list and the game both use this.</summary>
        public static Recruit Soldier(Recruit today)
        {
            today.Skills = Conversion.Soldier(today.Skills, today.Carried);
            return Tuning.Soldiers == SoldierNumbers.Matched ? Match(today) : today;
        }

        /// <summary>His strength branch, from what Soldier made of him.</summary>
        public static float Strength(Recruit now) =>
            Branches.OfSoldier(now.Athletics, 0f, new Kit { ArmourKg = now.ArmourKg }, Tuning.Soldiers == SoldierNumbers.Matched ? LeastStrength(JobOf(now)) : 0f).Strength;

        /// <summary>The soldier with matched numbers. Skills for weapons he doesn't carry stay as they are, and so does riding on foot.</summary>
        public static Recruit Match(Recruit man)
        {
            Job job = JobOf(man);
            JobRow row = Tuning.Jobs[(int)job];
            int rank = Rank(man.Level);
            var skills = new SkillSet(man.Skills);
            List<WeaponSkill> has = Has(man.Carried);
            WeaponSkill main = MainOf(job, man.Skills, man.Carried, has);
            // An archer who also carries a greatsword or a pole blade is meant to use it.
            float side = (job == Job.Archer || job == Job.Crossbow || job == Job.Scout) && TwoHanded(man.Carried) ? Tuning.SideOfHybrid : row.Side;
            foreach (WeaponSkill skill in has)
                // A weapon he knows as well as his main one is a main one too.
                skills[skill] = Into(man.Skills[skill], rank, skill == main || !Ranged(main) && !Ranged(skill) && man.Skills[skill] == man.Skills[main] ? 1f : side);
            man.Skills = skills;
            man.Athletics = Math.Max(Into(man.Athletics, rank, row.Athletics), (int)Math.Round(Math.Min(Tuning.FullSkill, man.ArmourKg * row.AthleticsPerKg)));
            if (man.Horse) man.Riding = Into(man.Riding, rank, row.Riding);
            return man;
        }

        /// <summary>The least of his Athletics branch that is strength, whatever he wears: a heavy bow or a great axe needs it.</summary>
        public static float LeastStrength(Job job) => Tuning.Jobs[(int)job].LeastStrength;

        /// <summary>The weapon he is there for.</summary>
        public static WeaponSkill MainOf(Recruit man) =>
            MainOf(JobOf(man), man.Skills, man.Carried, Has(man.Carried));

        /// <summary>The skills of what he carries. A shield isn't one of them: it goes by the weapon beside it.</summary>
        private static List<WeaponSkill> Has(ICollection<string> carried) => WeaponSkills.AllOf(carried).ToList();

        private static WeaponSkill MainOf(Job job, SkillSet skills, ICollection<string> carried, List<WeaponSkill> has)
        {
            if (carried.Contains("Bow") && (job == Job.Archer || job == Job.Scout)) return WeaponSkill.Bow;
            if (carried.Contains("Crossbow") && (job == Job.Crossbow || job == Job.Scout)) return WeaponSkill.Crossbow;
            if (job == Job.Scout) return WeaponSkill.Thrown;
            IEnumerable<WeaponSkill> choice = has.Where(s => !Ranged(s));
            if (job == Job.TwoHands) choice = carried.Where(k => IsTwoHanded(k, carried)).Select(WeaponSkills.Ours).Distinct();
            // The best; between equals the lance for a rider, else the order of the skills, so that the order of his gear doesn't matter.
            return choice.OrderByDescending(s => skills[s]).ThenBy(s => job == Job.Shock && s == WeaponSkill.Spears ? 0 : 1).ThenBy(s => s).FirstOrDefault();
        }

        private static int Into(int own, int rank, float share)
        {
            (int low, int high) = Tuning.MainBand[rank];
            float from = low * share, to = high * share;
            float now = own < from ? from - (from - own) * Tuning.KeptOutside : own > to ? to + (own - to) * Tuning.KeptOutside : own;
            return (int)Math.Round(now);
        }

        private static bool Ranged(WeaponSkill skill) => skill >= WeaponSkill.Bow;
        private static bool TwoHanded(ICollection<string> carried) => carried.Any(k => IsTwoHanded(k, carried));

        /// <summary>A spear can be held in both hands too; that doesn't make it a two-handed weapon.</summary>
        private static bool IsTwoHanded(string kind, ICollection<string> carried) =>
            WeaponSkills.UseOf(kind) == Use.TwoHands && (WeaponSkills.Ours(kind) != WeaponSkill.Spears || !carried.Contains("OneHandedPolearm"));
    }
}
