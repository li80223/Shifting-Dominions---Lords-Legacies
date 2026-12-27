using System;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace OverhaulCombat
{
    /// <summary>What GUI\Prefabs\OverhaulCombatDot.xml shows: one of three looks, or nothing.</summary>
    public sealed class DotVM : ViewModel
    {
        private bool _isNobody, _isEnemy, _isLocked;

        [DataSourceProperty]
        public bool IsNobody
        {
            get => _isNobody;
            set { if (value != _isNobody) { _isNobody = value; OnPropertyChangedWithValue(value, nameof(IsNobody)); } }
        }

        [DataSourceProperty]
        public bool IsEnemy
        {
            get => _isEnemy;
            set { if (value != _isEnemy) { _isEnemy = value; OnPropertyChangedWithValue(value, nameof(IsEnemy)); } }
        }

        [DataSourceProperty]
        public bool IsLocked
        {
            get => _isLocked;
            set { if (value != _isLocked) { _isLocked = value; OnPropertyChangedWithValue(value, nameof(IsLocked)); } }
        }

        private Side _side;
        private bool _up;

        /// <summary>The side of his guard: pale while it is down or on its way, bright once it is there.</summary>
        [DataSourceProperty] public bool IsLeft => _side == Side.Left && !_up;
        [DataSourceProperty] public bool IsRight => _side == Side.Right && !_up;
        [DataSourceProperty] public bool IsTop => _side == Side.Up && !_up;
        [DataSourceProperty] public bool IsLeftUp => _side == Side.Left && _up;
        [DataSourceProperty] public bool IsRightUp => _side == Side.Right && _up;
        [DataSourceProperty] public bool IsTopUp => _side == Side.Up && _up;

        public void Guard(Side side, bool up)
        {
            if (side == _side && up == _up) return;
            _side = side;
            _up = up;
            OnPropertyChangedWithValue(IsLeft, nameof(IsLeft)); OnPropertyChangedWithValue(IsRight, nameof(IsRight)); OnPropertyChangedWithValue(IsTop, nameof(IsTop));
            OnPropertyChangedWithValue(IsLeftUp, nameof(IsLeftUp)); OnPropertyChangedWithValue(IsRightUp, nameof(IsRightUp)); OnPropertyChangedWithValue(IsTopUp, nameof(IsTopUp));
        }

        public void Show(DotSign sign)
        {
            IsNobody = sign == DotSign.Nobody;
            IsEnemy = sign == DotSign.Enemy;
            IsLocked = sign == DotSign.Locked;
        }
    }

    /// <summary>
    /// The dot in the middle of the screen, which shows whom Q would lock on to. The game's own crosshair is drawn for shooting and
    /// moves with its error, so this is one of our own, and it stays away while the game's may be there. Lock-on doesn't need it.
    /// </summary>
    public sealed class DotView : OwnDisplay
    {
        public const string Movie = "OverhaulCombatDot";

        public override string Name => "the dot";

        private DotVM _data;

        /// <summary>The player has a dot to aim with. Without one, Q looks further around.</summary>
        public static bool Shown { get; private set; }

        protected override void Update(float dt)
        {
            if (!Features.Dot) return;
            DotSign sign = Sign();
            Screens.Count(Name, sign != DotSign.Hidden ? "" : Agent.Main != null && Covered(MissionScreen, Mission) ? CoveredBy(MissionScreen, Mission) is string by && by != "" ? by : "cursor or another camera" : "nothing to aim at", dt);
            if (_data == null)
            {
                if (sign == DotSign.Hidden) return;
                _data = new DotVM();
                Build("OverhaulCombatDot", 10, layer => layer.LoadMovie(Movie, _data));
            }
            _data.Show(sign);
            Side side = GuardDirection.Shown(Mission.CurrentTime, out bool up);
            _data.Guard(sign == DotSign.Hidden ? Side.None : side, up);
            Shown = sign != DotSign.Hidden;
        }

        protected override void Failed(Exception e) => Features.TurnOff(ref Features.Dot, "the dot", e);

        private DotSign Sign()
        {
            Agent player = Agent.Main;
            MissionMode mode = Mission.Mode;
            bool fights = mode == MissionMode.Battle || mode == MissionMode.Duel || mode == MissionMode.Stealth || mode == MissionMode.Tournament || mode == MissionMode.StartUp;
            if (!fights || player == null || !player.IsActive() || Covered(MissionScreen, Mission)) return DotSign.Hidden;
            return PlayerControls.SignFor(MissionScreen, Mission, player);
        }

        /// <summary>Something else has the middle of the screen. A cursor means a menu of some kind.</summary>
        internal static bool Covered(TaleWorlds.MountAndBlade.View.Screens.MissionScreen screen, Mission mission) => CoveredBy(screen, mission) != ""
            || screen.IsCheatGhostMode || screen.CustomCamera != null || ScreenManager.GetMouseVisibility();

        /// <summary>Only what is surely in the way. Empty: nothing.</summary>
        internal static string CoveredBy(TaleWorlds.MountAndBlade.View.Screens.MissionScreen screen, Mission mission) =>
            mission.IsOrderMenuOpen ? "order menu" : mission.IsInPhotoMode || screen.IsPhotoModeEnabled ? "photo mode" : screen.IsRadialMenuActive ? "weapon wheel"
            : screen.IsConversationActive ? "conversation" : screen.IsDeploymentActive ? "deployment" : "";

        public override void Hide() { _data?.Show(DotSign.Hidden); _data?.Guard(Side.None, false); Shown = false; }

        protected override void Gone()
        {
            Shown = false;
            _data?.OnFinalize();
            _data = null;
        }
    }
}
