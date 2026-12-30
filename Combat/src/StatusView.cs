using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>The keys as they are bound now, in words.</summary>
    public static class Keys
    {
        public static string Attack => Game(CombatHotKeyCategory.CategoryId, CombatHotKeyCategory.Attack, "Left mouse");
        public static string Block => Game(CombatHotKeyCategory.CategoryId, CombatHotKeyCategory.Defend, "Right mouse");
        public static string Jump => Game(CombatHotKeyCategory.CategoryId, CombatHotKeyCategory.Jump, "Space");
        public static string Forward => Game(GenericGameKeyContext.CategoryId, GenericGameKeyContext.Up, "W");
        public static string Grapple => Display.KeyName(PlayerControls.GrappleKey.ToString());

        private static string Game(string category, int key, string usual)
        {
            InputKey? bound = null;
            // It throws when nobody has made that group of keys yet.
            try { bound = HotKeyManager.GetCategory(category)?.GetGameKey(key)?.KeyboardKey?.InputKey; }
            catch (KeyNotFoundException) { }
            string name = bound == null ? "" : Display.KeyName(bound.Value.ToString());
            return name == "" ? usual : name;
        }
    }

    /// <summary>What GUI\Prefabs\OverhaulCombatStatus.xml shows.</summary>
    public sealed class StatusVM : ViewModel
    {
        public const float Width = 180f;

        private readonly Dictionary<string, float> _numbers = new Dictionary<string, float>();
        private readonly Dictionary<string, bool> _flags = new Dictionary<string, bool>();
        private readonly Dictionary<string, string> _words = new Dictionary<string, string>();

        private void Set(string name, float value) { if (_numbers.TryGetValue(name, out float old) && old == value) return; _numbers[name] = value; OnPropertyChangedWithValue(value, name); }
        private void Set(string name, bool value) { if (Is(name) == value) return; _flags[name] = value; OnPropertyChangedWithValue(value, name); }
        private void Set(string name, string value) { if (Word(name) == value) return; _words[name] = value; OnPropertyChangedWithValue(value, name); }
        private float Number(string name) => _numbers.TryGetValue(name, out float value) ? value : 0f;
        private bool Is(string name) => _flags.TryGetValue(name, out bool value) && value;
        private string Word(string name) => _words.TryGetValue(name, out string value) ? value : "";

        [DataSourceProperty] public bool IsShown => Is(nameof(IsShown));
        [DataSourceProperty] public bool IsStaminaShown => Is(nameof(IsStaminaShown));
        [DataSourceProperty] public bool IsGuardShown => Is(nameof(IsGuardShown));
        [DataSourceProperty] public bool IsWinded => Is(nameof(IsWinded));
        [DataSourceProperty] public bool IsFresh => Is(nameof(IsFresh));
        [DataSourceProperty] public bool IsGuardGiving => Is(nameof(IsGuardGiving));
        [DataSourceProperty] public bool IsGuardGood => Is(nameof(IsGuardGood));
        [DataSourceProperty] public bool IsDigging => Is(nameof(IsDigging));
        [DataSourceProperty] public bool IsOpen => Is(nameof(IsOpen));
        [DataSourceProperty] public bool IsRight => Is(nameof(IsRight));
        [DataSourceProperty] public bool IsWrong => Is(nameof(IsWrong));
        [DataSourceProperty] public bool HasLine => Is(nameof(HasLine));
        [DataSourceProperty] public float BreathWidth => Number(nameof(BreathWidth));
        [DataSourceProperty] public float LostWidth => Number(nameof(LostWidth));
        [DataSourceProperty] public float StaminaWidth => Number(nameof(StaminaWidth));
        [DataSourceProperty] public float GuardWidth => Number(nameof(GuardWidth));
        [DataSourceProperty] public float OpenWidth => Number(nameof(OpenWidth));
        [DataSourceProperty] public float BreathAlpha => Number(nameof(BreathAlpha));
        [DataSourceProperty] public float StaminaAlpha => Number(nameof(StaminaAlpha));
        [DataSourceProperty] public float GuardAlpha => Number(nameof(GuardAlpha));
        [DataSourceProperty] public string State => Word(nameof(State));
        [DataSourceProperty] public string BlockSaid => Word(nameof(BlockSaid));
        [DataSourceProperty] public string Line => Word(nameof(Line));

        public void Hide() => Set(nameof(IsShown), false);

        /// <param name="breath">0 to 1 of a fresh man's, like the others.</param>
        /// <param name="guard">1 = it can take the most; below 0: he has none.</param>
        public void Bars(float breath, float cap, float tired, bool winded, bool stamina, float guard, bool guardGives, float breathAlpha, float staminaAlpha, float guardAlpha, float dug)
        {
            Set(nameof(IsShown), true);
            Set(nameof(IsStaminaShown), stamina);
            Set(nameof(IsGuardShown), guard >= 0f);
            bool weak = winded || tired > 0f;
            Set(nameof(IsWinded), weak);
            Set(nameof(IsFresh), !weak);
            Set(nameof(IsGuardGiving), guardGives);
            Set(nameof(IsGuardGood), !guardGives);
            Set(nameof(BreathWidth), Width * Blocking.Clamp01(breath));
            Set(nameof(LostWidth), stamina ? Width * (1f - Blocking.Clamp01(cap)) : 0f);
            Set(nameof(StaminaWidth), Width * Blocking.Clamp01(cap));
            Set(nameof(GuardWidth), Width * Blocking.Clamp01(guard));
            Set(nameof(BreathAlpha), breathAlpha);
            Set(nameof(StaminaAlpha), staminaAlpha);
            Set(nameof(GuardAlpha), guardAlpha);
            Set(nameof(IsDigging), stamina && dug >= 0.5f);
            // In words too, for whoever can't tell the colours apart.
            Set(nameof(State), stamina && dug >= 0.5f ? "no breath: stamina -" + Math.Round(dug).ToString("0") : guardGives ? "guard almost broken" : winded || tired >= 0.5f ? "exhausted" : tired > 0f ? "tired" : "");
        }

        /// <param name="open">1 to 0, 0: he isn't.</param>
        public void Says(float open, BlockWord word, string line)
        {
            Set(nameof(IsOpen), open > 0f);
            Set(nameof(OpenWidth), 100f * open);
            Set(nameof(BlockSaid), Display.Say(word));
            Set(nameof(IsRight), word != BlockWord.None && Display.Good(word));
            Set(nameof(IsWrong), word != BlockWord.None && !Display.Good(word));
            Set(nameof(Line), line);
            Set(nameof(HasLine), line != "");
        }
    }

    /// <summary>The player's own state in one place, just below the middle of the screen: on foot, always there. On horseback the bars at the bottom stay.</summary>
    public sealed class StatusView : OwnDisplay
    {
        public const string Movie = "OverhaulCombatStatus";

        private sealed class Met { public BlockWord Word; public float At; }

        private static volatile Met _met;
        private static readonly Dictionary<int, bool> Falls = new Dictionary<int, bool>();

        private readonly OpenMark _open = new OpenMark();
        private readonly Fade _breath = new Fade(), _stamina = new Fade(), _guard = new Fade();
        public override string Name => "on foot";

        private StatusVM _data;

        /// <summary>Seconds on foot after which the bars at the bottom come back, when this display doesn't.</summary>
        private const float Patience = 1.5f;

        private static bool _drawn, _saidMissing;
        private static float _missing;

        private static bool Stands(Agent player) => Features.Status && player != null && player.MountAgent == null;

        /// <summary>It takes the place of the bars at the bottom, but only once it is really there: until 0.16.4 they stayed away whatever became of it.</summary>
        public static bool TakesOver(Agent player, float dt)
        {
            if (!Stands(player)) { _missing = 0f; return false; }
            if (_drawn) return true;
            _missing += dt;
            if (_missing < Patience) return true;
            if (!_saidMissing) { _saidMissing = true; TestLog.Write("the display on foot didn't come up within " + Patience + " s; the two bars at the bottom are back"); }
            return false;
        }

        /// <summary>What became of the player's block. Any thread.</summary>
        public static void Told(BlockWord word, float now) { if (word != BlockWord.None) _met = new Met { Word = word, At = now }; }

        protected override void Update(float dt)
        {
            Agent player = Agent.Main;
            string hidden = player == null || !player.IsActive() ? "nobody to show" : !Stands(player) ? "on horseback or switched off" : !PlayerControls.On || !Features.Breath ? "Combat switched off" : DotView.CoveredBy(MissionScreen, Mission);
            Screens.Count(Name, hidden, dt);
            if (hidden != "") { _data?.Hide(); return; }
            if (_data == null)
            {
                // Only built when it is needed, so a fault in it can't touch a battle without it.
                _met = null;
                _data = new StatusVM();
                Build("OverhaulCombatStatus", 10, layer => layer.LoadMovie(Movie, _data), Display.Size);
            }
            Show(player, Mission.CurrentTime, dt);
        }

        protected override void Failed(Exception e) => Features.TurnOff(ref Features.StatusDisplay, "the display on foot", e);

        private void Show(Agent player, float now, float dt)
        {
            bool all = Features.Exhaustion;
            float breath = Exertion.BreathLeft / Tuning.BreathFull, cap = all ? Exertion.Cap / Tuning.BreathFull : 1f, guard = -1f;
            bool gives = false;
            if (all && Fighter.HasMeleeInHand(player))
            {
                GuardWear wear = Men.WearOf(player);
                guard = wear.Broken(now) ? 0f : 1f - Blocking.Clamp01(wear.At(now));
                gives = guard <= 0f || wear.AboutToBreak(now);
            }
            _drawn = true;
            _data.Bars(breath, cap, Exertion.Tired, Exertion.Winded, all, guard, gives,
                _breath.Update(breath, dt), _stamina.Update(cap, dt), _guard.Update(guard, dt), all ? BreathBarView.Dug(now) : 0f);
            string line = Hooks.Fallen?.Invoke(player.Index) is GroundState lies ? Grounds.Line.Say(lies, IsFalling(player), Grounds.CanRise(player) ? Keys.Jump : "", now)
                : Grounds.Line.Say(Hooks.IsDown(player.Index), IsFalling(player), now);
            if (line == "") line = Grappling.LineFor(player.Index);
            if (line == "") line = RiderSeizing.LineFor(player.Index, now);
            Met met = _met;
            bool fresh = met != null && now >= met.At && now - met.At < Display.WordStays;
            _data.Says(_open.Left(Men.HelplessUntil(player, now), now), fresh ? met.Word : BlockWord.None, line);
        }

        /// <summary>The game plays a fall, whose name is all that tells it from other hits.</summary>
        private static bool IsFalling(Agent man)
        {
            ActionIndexCache action = man.GetCurrentAction(0);
            if (!Falls.TryGetValue(action.Index, out bool falls)) Falls[action.Index] = falls = action.GetName()?.StartsWith("act_strike_fall_", StringComparison.Ordinal) == true;
            return falls;
        }

        public override void Hide() => _data?.Hide();

        protected override void Gone()
        {
            _drawn = false;
            _data?.OnFinalize();
            _data = null;
        }

        /// <summary>A new battle.</summary>
        public StatusView()
        {
            _drawn = _saidMissing = false;
            _missing = 0f;
        }
    }
}
