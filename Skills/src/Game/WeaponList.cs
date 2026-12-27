using System;
using HarmonyLib;
using OverhaulSkills.Rules;
using TaleWorlds.Core;

namespace OverhaulSkills
{
    /// <summary>Which skill a weapon uses. The game asks this one function for every weapon, crafted ones and those of other mods too.</summary>
    public static class WeaponList
    {
        /// <summary>By weapon class: the skill of a kind that moves, null for the rest. The whole array is null while we are off. Battles read it from several threads.</summary>
        private static volatile SkillObject[] _moved;

        public static void Apply(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(WeaponComponentData), nameof(WeaponComponentData.GetRelevantSkillFromWeaponClass)) ?? throw new MissingMethodException("GetRelevantSkillFromWeaponClass"),
                prefix: new HarmonyMethod(typeof(WeaponList), nameof(Before)));

        internal static bool On => _moved != null;

        internal static void SwitchOn()
        {
            var moved = new SkillObject[(int)WeaponClass.NumClasses];
            foreach (string kind in WeaponSkills.Kinds)
                if (WeaponSkills.Ours(kind) != WeaponSkills.Today(kind)) moved[(int)Enum.Parse(typeof(WeaponClass), kind)] = NewSkills.Slot(WeaponSkills.Ours(kind));
            _moved = moved;
        }

        internal static void SwitchOff() => _moved = null;

        private static bool Before(WeaponClass weaponClass, ref SkillObject __result)
        {
            SkillObject[] moved = _moved;
            if (moved == null || (uint)weaponClass >= (uint)moved.Length || moved[(int)weaponClass] == null) return true;
            __result = moved[(int)weaponClass];
            return false;
        }
    }
}
