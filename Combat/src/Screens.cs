using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace OverhaulCombat
{
    /// <summary>
    /// One of our displays: a layer of its own on the battle screen. Until 0.16.5 they were the game's mission views, and the logs show that the game never ran them
    /// (DESIGN.md, section 6). Screens runs them now, from the same mission tick as everything else of ours. Main thread only.
    /// </summary>
    public abstract class OwnDisplay
    {
        private GauntletLayer _layer;
        private GauntletMovieIdentifier _movie;
        private int _ticks;
        private const int Settles = 10;

        /// <summary>For the log.</summary>
        public abstract string Name { get; }
        protected MissionScreen MissionScreen { get; private set; }
        protected Mission Mission { get; private set; }
        /// <summary>What it was doing, for when that fails.</summary>
        protected string Step = "deciding whether to show";

        /// <summary>Its layer is on the screen, whether or not there is something to show on it now.</summary>
        public bool IsUp => _layer != null && MissionScreen != null && MissionScreen.HasLayer(_layer);

        /// <summary>Decides whether there is something to show, builds the layer when it is needed first, and fills it.</summary>
        protected abstract void Update(float dt);
        /// <summary>An error came out of Update.</summary>
        protected abstract void Failed(Exception e);
        /// <summary>The layer is gone.</summary>
        protected abstract void Gone();
        /// <summary>Nothing on the screen for now.</summary>
        public abstract void Hide();

        public void Run(MissionScreen screen, Mission mission, float dt)
        {
            if (MissionScreen != null && !ReferenceEquals(screen, MissionScreen)) Remove();
            MissionScreen = screen;
            Mission = mission;
            Step = "deciding whether to show";
            try
            {
                Update(dt);
                // After so many ticks with something to show, the engine has measured it, if it draws it at all.
                if (_layer != null && _ticks < Settles && _movie.Movie.RootWidget.IsVisible && ++_ticks == Settles) { Step = "measuring"; Measure(); }
            }
            catch (Exception e)
            {
                Screens.Failed(this, Step, e);
                Failed(e);
                Remove();
            }
        }

        /// <summary>Once, when it is needed first, so that a fault in it can't touch a battle without it.</summary>
        protected void Build(string layer, int order, Func<GauntletLayer, GauntletMovieIdentifier> load, float size = 1f)
        {
            Step = "making its layer";
            var made = new GauntletLayer(layer, order);
            if (Math.Abs(size - 1f) > 0.01f) made.UIContext.ScaleModifier = size;
            Step = "loading its layout";
            _movie = load(made);
            if (_movie?.Movie?.RootWidget == null) throw new InvalidOperationException("the game gave back no layout");
            Step = "adding its layer to the battle screen";
            MissionScreen.AddLayer(made);
            _layer = made;
            _ticks = 0;
            if (!MissionScreen.HasLayer(made)) throw new InvalidOperationException("the battle screen didn't keep the layer");
            TestLog.Write("display " + Name + ": layout " + _movie.MovieName + " loaded, layer added");
            Step = "its first update";
        }

        private void Measure()
        {
            Widget root = _movie.Movie.RootWidget;
            // By name: its type is in a library that we don't build against.
            object size = typeof(Widget).GetProperty("Size").GetValue(root);
            float Of(string side) => (float)size.GetType().GetField(side).GetValue(size);
            float wide = Of("X"), high = Of("Y");
            TestLog.Write("display " + Name + ": updated; " + wide.ToString("0") + " x " + high.ToString("0") + " pixels, scale " + _layer.Scale.ToString("0.00") + ", layer " + (_layer.IsActive ? "active" : "NOT ACTIVE")
                + ", place " + _layer.ScreenOrderInLastFrame);
            if (!_layer.IsActive || wide < 1f || high < 1f) Screens.Doubt(Name + " has a layer that the game doesn't draw");
        }

        public void Remove()
        {
            GauntletLayer layer = _layer;
            MissionScreen screen = MissionScreen;
            _layer = null;
            _movie = null;
            MissionScreen = null;
            try { if (layer != null && screen != null && !screen.IsFinalized && screen.HasLayer(layer)) screen.RemoveLayer(layer); }
            catch (Exception e) { TestLog.Write("display " + Name + ": could not take its layer away: " + e); }
            try { Gone(); }
            catch (Exception e) { TestLog.Write("display " + Name + ": could not clean up: " + e); }
        }
    }

    /// <summary>Finds the battle screen, runs our displays on it, and says when none of them comes up. Main thread only.</summary>
    public static class Screens
    {
        /// <summary>Seconds in which the player's state should be on the screen and isn't, until he is told.</summary>
        private const float Patience = 3f;

        private static readonly List<OwnDisplay> Ours = new List<OwnDisplay>();
        private static readonly HashSet<string> Told = new HashSet<string>();
        private static readonly SortedDictionary<string, float> Seconds = new SortedDictionary<string, float>(StringComparer.Ordinal);
        private static StatusView _status;
        private static BreathBarView _bars;
        private static MissionScreen _screen;
        private static float _without;
        private static bool _said;
        private static string _why = "";

        /// <summary>A new battle.</summary>
        public static void Begin()
        {
            Clear();
            Ours.Add(_bars = new BreathBarView());
            Ours.Add(_status = new StatusView());
            Ours.Add(new DotView());
            Ours.Add(new GrappleHudView());
        }

        public static void Tick(Mission mission, float dt)
        {
            ScreenBase top = ScreenManager.TopScreen;
            if (top is MissionScreen screen)
            {
                if (!ReferenceEquals(screen, _screen)) { _screen = screen; Once("the battle screen is there: " + screen.GetType().Name); }
                foreach (OwnDisplay display in Ours) display.Run(screen, mission, dt);
            }
            else
            {
                _why = top == null ? "there is no screen" : "the screen is " + top.GetType().Name;
                Once("no battle screen for our displays: " + _why);
                HideAll();
            }
            Agent player = Agent.Main;
            bool should = player != null && player.IsActive() && PlayerControls.On && Features.Breath;
            _without = should && !_status.IsUp && !_bars.IsUp ? _without + dt : 0f;
            if (_said || _without < Patience) return;
            _said = true;
            TestLog.Show("the display of your breath and stamina didn't come up (" + (_why == "" ? "nothing asked for it" : _why) + "); see Reports\\combat-test.txt");
        }

        /// <summary>Each frame, also while the battle stands still: nothing of ours in a photo.</summary>
        public static void Frame() { if (_screen != null && !_screen.IsFinalized && _screen.IsPhotoModeEnabled) HideAll(); }

        internal static void Failed(OwnDisplay display, string step, Exception e)
        {
            _why = display.Name + " failed at " + step;
            Once("display " + _why + ": " + e);
        }

        internal static void Doubt(string what)
        {
            if (_said) { TestLog.Write(what); return; }
            _said = true;
            _why = what;
            TestLog.Show("a display may be missing: " + what + "; see Reports\\combat-test.txt");
        }

        /// <summary>Whether a display had something on the screen, or what kept it away; added up for the end of the log.</summary>
        internal static void Count(string name, string hidden, float dt)
        {
            string key = name + ": " + (hidden == "" ? "SHOWN" : "hidden, " + hidden);
            Seconds.TryGetValue(key, out float seconds);
            Seconds[key] = seconds + dt;
        }

        private static void HideAll() { foreach (OwnDisplay display in Ours) display.Hide(); }

        private static void Once(string line) { if (Told.Add(line)) TestLog.Write(line); }

        /// <summary>The battle is over.</summary>
        public static void Reset()
        {
            foreach (var one in Seconds) TestLog.Write("display " + one.Key + " " + one.Value.ToString("0.0") + " s");
            if (Seconds.Count == 0) TestLog.Write("our displays never ran" + (_why == "" ? "" : ": " + _why));
            Clear();
        }

        private static void Clear()
        {
            foreach (OwnDisplay display in Ours) display.Remove();
            Ours.Clear();
            Told.Clear();
            Seconds.Clear();
            _status = null;
            _bars = null;
            _screen = null;
            _without = 0f;
            _said = false;
            _why = "";
        }
    }
}
