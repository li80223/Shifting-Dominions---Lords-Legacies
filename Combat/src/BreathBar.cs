using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>What GUI\Prefabs\OverhaulCombatBreath.xml shows.</summary>
    public sealed class BreathBarVM : ViewModel
    {
        private float _breath = Tuning.BreathFull;
        private float _stamina = Tuning.BreathFull, _lostWidth;
        private bool _isShown, _isWinded, _isStaminaShown, _isWorn;
        private string _state = "", _loss = "";
        private bool _isDigging;
        private const float Width = 176f;

        /// <summary>What he has now, how far it can come back, and how exhausted he is. Without a stamina there is only the breath.</summary>
        public void Show(float breath, float cap, float tired, bool winded, bool stamina, bool guardGives = false, bool blocks = false)
        {
            Breath = breath;
            Stamina = cap;
            IsStaminaShown = IsShown && stamina;
            LostWidth = stamina ? Width * (1f - cap / Tuning.BreathFull) : 0f;
            IsWorn = LostWidth >= 2f;
            IsWinded = winded || tired > 0f;
            // In words too, for whoever can't tell the colours apart.
            State = guardGives ? blocks ? "BLOCKS GETTING WEAK" : "GUARD BREAKING" : winded || tired >= 0.5f ? "EXHAUSTED" : tired > 0f ? "tired" : "";
        }

        /// <summary>He had no breath left for what he did, and it came out of his stamina: how much, for a moment. 0: nothing.</summary>
        public void Digs(float lost)
        {
            IsDigging = IsStaminaShown && lost >= 0.5f;
            Loss = IsDigging ? "NO BREATH  -" + Math.Round(lost).ToString("0") : "";
        }

        [DataSourceProperty]
        public bool IsDigging
        {
            get => _isDigging;
            set { if (value != _isDigging) { _isDigging = value; OnPropertyChangedWithValue(value, nameof(IsDigging)); } }
        }

        [DataSourceProperty]
        public string Loss
        {
            get => _loss;
            set { if (value != _loss) { _loss = value; OnPropertyChangedWithValue(value, nameof(Loss)); } }
        }

        [DataSourceProperty]
        public float Stamina
        {
            get => _stamina;
            set { if (value != _stamina) { _stamina = value; OnPropertyChangedWithValue(value, nameof(Stamina)); } }
        }

        [DataSourceProperty]
        public float LostWidth
        {
            get => _lostWidth;
            set { if (value != _lostWidth) { _lostWidth = value; OnPropertyChangedWithValue(value, nameof(LostWidth)); } }
        }

        [DataSourceProperty]
        public bool IsStaminaShown
        {
            get => _isStaminaShown;
            set { if (value != _isStaminaShown) { _isStaminaShown = value; OnPropertyChangedWithValue(value, nameof(IsStaminaShown)); } }
        }

        [DataSourceProperty]
        public bool IsWorn
        {
            get => _isWorn;
            set { if (value != _isWorn) { _isWorn = value; OnPropertyChangedWithValue(value, nameof(IsWorn)); } }
        }

        [DataSourceProperty]
        public string State
        {
            get => _state;
            set { if (value != _state) { _state = value; OnPropertyChangedWithValue(value, nameof(State)); } }
        }

        [DataSourceProperty]
        public float Breath
        {
            get => _breath;
            set { if (value != _breath) { _breath = value; OnPropertyChangedWithValue(value, nameof(Breath)); } }
        }

        [DataSourceProperty]
        public bool IsShown
        {
            get => _isShown;
            set { if (value != _isShown) { _isShown = value; OnPropertyChangedWithValue(value, nameof(IsShown)); } }
        }

        [DataSourceProperty]
        public bool IsWinded
        {
            get => _isWinded;
            set { if (value != _isWinded) { _isWinded = value; OnPropertyChangedWithValue(value, nameof(IsWinded)); } }
        }
    }

    /// <summary>On horseback, or without the display on foot (StatusView): the player's two bars at the bottom of the screen: his stamina for the battle, and his breath, which comes back no further than that.</summary>
    public sealed class BreathBarView : OwnDisplay
    {
        public const string Movie = "OverhaulCombatBreath";

        public override string Name => "the bars at the bottom";

        private BreathBarVM _data;
        private static Breath _whose;
        private static float _lostBefore;
        private static bool _said;

        protected override void Update(float dt)
        {
            Agent player = Agent.Main;
            bool shown = Features.BreathBar && Features.Breath && player != null && player.IsActive() && !StatusView.TakesOver(player, dt) && PlayerControls.On && !MissionScreen.IsPhotoModeEnabled && (Features.Exhaustion || !Exertion.AtRest(Mission.CurrentTime));
            if (_data == null)
            {
                // Only built when it is needed, so a fault in it can't touch battles without breath.
                if (!shown) return;
                _data = new BreathBarVM();
                Build("OverhaulCombatBreath", 10, layer => layer.LoadMovie(Movie, _data));
            }
            _data.IsShown = shown;
            _data.Show(Exertion.BreathLeft, Exertion.Cap, Exertion.Tired, Exertion.Winded, Features.Exhaustion,
                shown && Features.Exhaustion && Men.WearOf(player).AboutToBreak(Mission.CurrentTime), shown && TimedBlocks.For(player));
            _data.Digs(Features.Exhaustion ? Dug(Mission.CurrentTime) : 0f);
        }

        protected override void Failed(Exception e) => Features.TurnOff(ref Features.BreathBar, "the breath bar", e);

        /// <summary>What he lost since the flash began, for as long as it lasts.</summary>
        public static float Dug(float now)
        {
            Breath breath = Exertion.ActiveBreath;
            if (breath == null) return 0f;
            breath.Digs(out float at, out float lost);
            if (!ReferenceEquals(breath, _whose)) { _whose = breath; _lostBefore = lost; }
            if (now < at || now - at > Tuning.DigShows) { _lostBefore = lost; return 0f; }
            if (!_said && lost - _lostBefore >= 0.5f)
            {
                _said = true;
                TestLog.Show("no breath left for that: it came out of your stamina for this battle");
            }
            return lost - _lostBefore;
        }

        public override void Hide() { if (_data != null) { _data.IsShown = false; _data.IsStaminaShown = false; } }

        protected override void Gone()
        {
            _data?.OnFinalize();
            _data = null;
        }
    }
}
