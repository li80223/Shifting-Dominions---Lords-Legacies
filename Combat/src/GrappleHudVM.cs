using System;
using TaleWorlds.Library;
using TaleWorlds.Engine.GauntletUI;

namespace Overhaul.GrappleUI
{
    // Display only. Combat supplies the authoritative state and localized prompts.
    public sealed class GrappleHudVM : ViewModel
    {
        public const string Movie = "OverhaulGrapple";
        public GauntletMovieIdentifier Load(GauntletLayer layer) => layer.LoadMovie(Movie, this);

        private const float Diagonal = 0.70710678f;
        private static readonly float[] X = { 0, Diagonal, 1, Diagonal, 0, -Diagonal, -1, -Diagonal };

        [DataSourceProperty] public bool Visible { get; private set; }
        [DataSourceProperty] public bool Dials { get; private set; }
        [DataSourceProperty] public bool Target { get; private set; }
        [DataSourceProperty] public bool Tracking { get; private set; }
        [DataSourceProperty] public bool Defending { get; private set; }
        [DataSourceProperty] public bool Leading { get; private set; }
        [DataSourceProperty] public bool Trailing { get; private set; }
        [DataSourceProperty] public bool Mounted { get; private set; }
        [DataSourceProperty] public string Title { get; private set; } = "";
        [DataSourceProperty] public string Hint { get; private set; } = "";
        [DataSourceProperty] public string LeftLabel { get; private set; } = "";
        [DataSourceProperty] public string RightLabel { get; private set; } = "";
        [DataSourceProperty] public float FillWidth { get; private set; }
        [DataSourceProperty] public float FillCenter { get; private set; }
        [DataSourceProperty] public float NeedleX { get; private set; }
        [DataSourceProperty] public float AimX { get; private set; }
        [DataSourceProperty] public float AimY { get; private set; }
        [DataSourceProperty] public float DefenseX { get; private set; }
        [DataSourceProperty] public float DefenseY { get; private set; }
        [DataSourceProperty] public float TipX { get; private set; }
        [DataSourceProperty] public float TipY { get; private set; }
        [DataSourceProperty] public float HeadLX { get; private set; }
        [DataSourceProperty] public float HeadLY { get; private set; }
        [DataSourceProperty] public float HeadRX { get; private set; }
        [DataSourceProperty] public float HeadRY { get; private set; }
        [DataSourceProperty] public float ShaftX { get; private set; }
        [DataSourceProperty] public float ShaftY { get; private set; }
        [DataSourceProperty] public float TailX { get; private set; }
        [DataSourceProperty] public float TailY { get; private set; }
        [DataSourceProperty] public float WingLX { get; private set; }
        [DataSourceProperty] public float WingLY { get; private set; }
        [DataSourceProperty] public float WingRX { get; private set; }
        [DataSourceProperty] public float WingRY { get; private set; }
        [DataSourceProperty] public float EndX { get; private set; }
        [DataSourceProperty] public float EndY { get; private set; }

        private static float Clamp(float value, float min) =>
            float.IsNaN(value) ? 0 : Math.Min(1, Math.Max(min, value));

        public void Hide()
        {
            if (!Visible) return;
            Visible = false;
            OnPropertyChanged(nameof(Visible));
        }

        // Directions are clockwise from up (0..7). Any other value means neutral.
        // Control is signed, relative to the local player. Mount uses remaining stamina.
        public void Show(bool mounted, float control, float stamina, int opponentEscape,
                         int mouse, int defense, string title, string hint,
                         string leftLabel, string rightLabel)
        {
            bool entering = !Visible;
            bool modeChange = mounted != Mounted || entering;
            bool active = !mounted;
            if (modeChange)
            {
                Mounted = mounted;
                Dials = active;
                OnPropertyChanged(nameof(Mounted));
                OnPropertyChanged(nameof(Dials));
            }
            float value = mounted ? Clamp(stamina, 0) : Clamp(control, -1);
            float end = mounted ? 468 * value - 234 : 234 * value;
            if (modeChange || NeedleX != end)
            {
                NeedleX = end;
                FillWidth = mounted ? 468 * value : Math.Abs(end);
                FillCenter = mounted ? (end - 234) / 2 : end / 2;
                Leading = active && value > 0;
                Trailing = active && value < 0;
                OnPropertyChanged(nameof(NeedleX));
                OnPropertyChanged(nameof(FillWidth));
                OnPropertyChanged(nameof(FillCenter));
                OnPropertyChanged(nameof(Leading));
                OnPropertyChanged(nameof(Trailing));
            }
            if (active)
            {
                Aim(opponentEscape, mouse, defense);
            }
            if (Title != title) { Title = title ?? ""; OnPropertyChanged(nameof(Title)); }
            if (Hint != hint) { Hint = hint ?? ""; OnPropertyChanged(nameof(Hint)); }
            if (LeftLabel != leftLabel) { LeftLabel = leftLabel ?? ""; OnPropertyChanged(nameof(LeftLabel)); }
            if (RightLabel != rightLabel) { RightLabel = rightLabel ?? ""; OnPropertyChanged(nameof(RightLabel)); }
            if (entering)
            {
                Visible = true;
                OnPropertyChanged(nameof(Visible));
            }
        }

        private int _opponent = -1, _mouse = -1, _defense = -1;

        private void Aim(int opponent, int mouse, int defense)
        {
            if (_opponent != opponent)
            {
                _opponent = opponent;
                Target = (uint)opponent < 8;
                OnPropertyChanged(nameof(Target));
                if (Target)
                {
                    float x = X[opponent], y = X[(opponent + 6) % 8];
                    TipX = 32*x; TipY = 32*y;
                    HeadLX = 26*x + 6*y; HeadLY = 26*y - 6*x;
                    HeadRX = 26*x - 6*y; HeadRY = 26*y + 6*x;
                    WingLX = 20*x + 12*y; WingLY = 20*y - 12*x;
                    WingRX = 20*x - 12*y; WingRY = 20*y + 12*x;
                    ShaftX = 24*x; ShaftY = 24*y;
                    TailX = 16*x; TailY = 16*y;
                    EndX = 8*x; EndY = 8*y;
                    OnPropertyChanged(nameof(WingLX));
                    OnPropertyChanged(nameof(WingLY));
                    OnPropertyChanged(nameof(WingRX));
                    OnPropertyChanged(nameof(WingRY));
                    OnPropertyChanged(nameof(EndX));
                    OnPropertyChanged(nameof(EndY));
                    OnPropertyChanged(nameof(TipX));
                    OnPropertyChanged(nameof(TipY));
                    OnPropertyChanged(nameof(HeadLX));
                    OnPropertyChanged(nameof(HeadLY));
                    OnPropertyChanged(nameof(HeadRX));
                    OnPropertyChanged(nameof(HeadRY));
                    OnPropertyChanged(nameof(ShaftX));
                    OnPropertyChanged(nameof(ShaftY));
                    OnPropertyChanged(nameof(TailX));
                    OnPropertyChanged(nameof(TailY));
                }
            }
            if (_mouse != mouse)
            {
                _mouse = mouse;
                Tracking = (uint)mouse < 8;
                OnPropertyChanged(nameof(Tracking));
                if (Tracking)
                {
                    AimX = 46 * X[mouse]; AimY = 46 * X[(mouse + 6) % 8];
                    OnPropertyChanged(nameof(AimX));
                    OnPropertyChanged(nameof(AimY));
                }
            }
            if (_defense != defense)
            {
                _defense = defense;
                Defending = (uint)defense < 8;
                OnPropertyChanged(nameof(Defending));
                if (Defending)
                {
                    DefenseX = 46 * X[defense]; DefenseY = 46 * X[(defense + 6) % 8];
                    OnPropertyChanged(nameof(DefenseX));
                    OnPropertyChanged(nameof(DefenseY));
                }
            }
        }
    }
}
