using System;
using System.Collections.Generic;

namespace OverhaulSkills.Rules
{
    /// <summary>
    /// From the game's One Handed, Two Handed and Polearm to Blades, Blunt and Spears. Input: a man's skills as the game wrote them, and
    /// the kinds of every weapon he may carry in battle, counting each way a weapon can be used (a bastard sword is two kinds).
    /// </summary>
    public static class Conversion
    {
        /// <summary>
        /// A soldier's slot changes only when he carries a weapon that used to belong to another slot. It then takes the best of the old
        /// skills for what he carries of that kind. So nobody gets worse with anything he carries, and nothing else about him changes.
        /// </summary>
        public static SkillSet Soldier(SkillSet game, IEnumerable<string> carried)
        {
            var result = new SkillSet(game);
            foreach (var best in Best(game, carried)) result[best.Key] = best.Value;
            return result;
        }

        /// <summary>
        /// A hero can change weapons, so he shouldn't get one training counted twice. What he carries is converted like a soldier's;
        /// when only one of Blades and Blunt is in his hands, the other gets the old number that is left over.
        /// </summary>
        public static SkillSet Hero(SkillSet game, IEnumerable<string> carried)
        {
            Dictionary<WeaponSkill, int> best = Best(game, carried);
            var result = new SkillSet(game);
            foreach (var one in best) result[one.Key] = one.Value;
            bool blades = best.ContainsKey(WeaponSkill.Blades), blunt = best.ContainsKey(WeaponSkill.Blunt);
            int both = game[WeaponSkill.Blades] + game[WeaponSkill.Blunt];
            if (blades && !blunt) result[WeaponSkill.Blunt] = both - result[WeaponSkill.Blades];
            if (blunt && !blades) result[WeaponSkill.Blades] = both - result[WeaponSkill.Blunt];
            return result;
        }

        private static Dictionary<WeaponSkill, int> Best(SkillSet game, IEnumerable<string> carried)
        {
            var best = new Dictionary<WeaponSkill, int>();
            foreach (string kind in carried)
            {
                WeaponSkill ours = WeaponSkills.Ours(kind);
                if (ours == WeaponSkill.None || WeaponSkills.IsShield(kind)) continue;
                int old = game[WeaponSkills.Today(kind)];
                best[ours] = best.TryGetValue(ours, out int so) ? Math.Max(so, old) : old;
            }
            return best;
        }
    }
}
