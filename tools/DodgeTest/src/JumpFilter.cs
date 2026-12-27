using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDodgeTest
{
    // Mission-local only. The trial polls Source directly for the physical dodge key.
    internal sealed class JumpFilter : IInputContext
    {
        internal readonly IInputContext Source;
        public JumpFilter(IInputContext source) => Source = source;

        public bool IsGameKeyDown(int id) => id != CombatHotKeyCategory.Jump && Source.IsGameKeyDown(id);
        public bool IsGameKeyDownImmediate(int id) => id != CombatHotKeyCategory.Jump && Source.IsGameKeyDownImmediate(id);
        public bool IsGameKeyPressed(int id) => id != CombatHotKeyCategory.Jump && Source.IsGameKeyPressed(id);
        public bool IsGameKeyReleased(int id) => id != CombatHotKeyCategory.Jump && Source.IsGameKeyReleased(id);
        public bool IsKeyDown(InputKey key) => key != InputKey.Space && Source.IsKeyDown(key);
        public bool IsKeyPressed(InputKey key) => key != InputKey.Space && Source.IsKeyPressed(key);
        public bool IsKeyReleased(InputKey key) => key != InputKey.Space && Source.IsKeyReleased(key);
        public Vec2 GetKeyState(InputKey key) => key == InputKey.Space ? Vec2.Zero : Source.GetKeyState(key);

        public int GetPointerX() => Source.GetPointerX();
        public int GetPointerY() => Source.GetPointerY();
        public System.Numerics.Vector2 GetPointerPosition() => Source.GetPointerPosition();
        public float GetGameKeyAxis(string axis) => Source.GetGameKeyAxis(axis);
        public bool IsHotKeyDown(string key) => Source.IsHotKeyDown(key);
        public bool IsHotKeyReleased(string key) => Source.IsHotKeyReleased(key);
        public bool IsHotKeyPressed(string key) => Source.IsHotKeyPressed(key);
        public bool IsHotKeyDoublePressed(string key) => Source.IsHotKeyDoublePressed(key);
        public float GetMouseMoveX() => Source.GetMouseMoveX();
        public float GetMouseMoveY() => Source.GetMouseMoveY();
        public Vec2 GetControllerRightStickState() => Source.GetControllerRightStickState();
        public Vec2 GetControllerLeftStickState() => Source.GetControllerLeftStickState();
        public float GetDeltaMouseScroll() => Source.GetDeltaMouseScroll();
        public bool GetIsControllerConnected() => Source.GetIsControllerConnected();
        public bool GetIsMouseActive() => Source.GetIsMouseActive();
        public Vec2 GetMousePositionRanged() => Source.GetMousePositionRanged();
        public Vec2 GetMousePositionPixel() => Source.GetMousePositionPixel();
        public float GetMouseSensitivity() => Source.GetMouseSensitivity();
        public bool IsControlDown() => Source.IsControlDown();
        public bool IsShiftDown() => Source.IsShiftDown();
        public bool IsAltDown() => Source.IsAltDown();
        public InputKey[] GetClickKeys() => Source.GetClickKeys();
    }
}
