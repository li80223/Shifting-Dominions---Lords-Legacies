using System;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulSkills
{
    /// <summary>
    /// How well the AI guards and attacks. With a shield, the game reads One Handed for any weapon of the Two Handed slot. That slot is Blunt
    /// now, so a mace man with a shield would guard by his Blades. Here he uses the skill of the weapon in his hand.
    /// The method is only used inside the game's stat models, so this works below Damage's model as well.
    /// </summary>
    public static class GuardSkill
    {
        public static void Apply(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(AgentStatCalculateModel), "GetMeleeSkill") ?? throw new MissingMethodException("AgentStatCalculateModel.GetMeleeSkill"),
                prefix: new HarmonyMethod(typeof(GuardSkill), nameof(Before)));

        private static bool Before(AgentStatCalculateModel __instance, Agent agent, WeaponComponentData equippedItem, WeaponComponentData secondaryItem, ref int __result)
        {
            if (!WeaponList.On || equippedItem == null || secondaryItem == null || equippedItem.RelevantSkill != DefaultSkills.TwoHanded) return true;
            __result = __instance.GetEffectiveSkill(agent, DefaultSkills.TwoHanded);
            BattleReport.Guarded(agent, equippedItem.WeaponClass, __result);
            return false;
        }
    }
}
