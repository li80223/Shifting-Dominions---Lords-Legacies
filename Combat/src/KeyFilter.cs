using System;
using HarmonyLib;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Changes what the game's own player controller sees of the keys, and only while that controller runs.
    /// Menus, orders and everything else read the real keys.
    /// </summary>
    public static class KeyFilter
    {
        /// <summary>The controller is reading keys now.</summary>
        public static bool Active;
        public static bool HideLockTarget, HideWheelUp, HideZoom, HideJump, HideAttack, HideKick;
        /// <summary>Null leaves the defend key alone; otherwise the controller sees it down or up.</summary>
        public static bool? Defend;

        public static void Apply(Harmony harmony)
        {
            foreach (string name in new[] { "IsGameKeyDown", "IsGameKeyDownImmediate", "IsGameKeyPressed", "IsGameKeyReleased" })
            {
                var method = AccessTools.Method(typeof(InputContext), name, new[] { typeof(int) }) ?? throw new MissingMethodException("InputContext", name);
                bool held = name.StartsWith("IsGameKeyDown", StringComparison.Ordinal);
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(KeyFilter), held ? nameof(HeldPostfix) : nameof(EdgePostfix)));
            }
        }

        public static void Clear()
        {
            Active = false;
            HideLockTarget = HideWheelUp = HideZoom = HideJump = HideAttack = HideKick = false;
            Defend = null;
        }

        /// <summary>The player may have moved the "next weapon" command to another key; then the wheel is free anyway.</summary>
        public static bool WheelUpChangesWeapon()
        {
            GameKey key = HotKeyManager.GetCategory(CombatHotKeyCategory.CategoryId)?.GetGameKey(CombatHotKeyCategory.EquipPrimaryWeapon);
            return key?.KeyboardKey != null && key.KeyboardKey.InputKey == InputKey.MouseScrollUp;
        }

        private static bool Hidden(int gameKey) =>
            (HideLockTarget && gameKey == CombatHotKeyCategory.LockTarget) || (HideWheelUp && gameKey == CombatHotKeyCategory.EquipPrimaryWeapon)
            || (HideZoom && gameKey == CombatHotKeyCategory.Zoom) || (HideJump && gameKey == CombatHotKeyCategory.Jump)
            || (HideAttack && gameKey == CombatHotKeyCategory.Attack) || (HideKick && gameKey == CombatHotKeyCategory.Kick);

        private static void HeldPostfix(int gameKey, ref bool __result)
        {
            if (!Active) return;
            if (Hidden(gameKey)) __result = false;
            else if (gameKey == CombatHotKeyCategory.Defend && Defend.HasValue) __result = Defend.Value;
        }

        private static void EdgePostfix(int gameKey, ref bool __result)
        {
            if (Active && Hidden(gameKey)) __result = false;
        }
    }
}
