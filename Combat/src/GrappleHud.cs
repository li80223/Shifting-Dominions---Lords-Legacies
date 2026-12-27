using System;
using Overhaul.GrappleUI;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>What the display says at each moment of a hold. Only values of the contest that is going on.</summary>
    public static class GrappleWords
    {
        public const string Follow = "HIS ESCAPE - MOUSE", Away = "YOURS - WASD";

        public static string Title(in ContestSight s) =>
            s.Mounted ? s.OnTop ? s.Falling ? "YOU BRING HIM DOWN" : "ON TOP OF HIM" : s.Falling ? "HE BRINGS YOU DOWN" : "HE IS ON TOP OF YOU"
            : s.Own == Tier.Two ? "YOU CONTROL HIM" : s.Own == Tier.One ? "YOU HAVE THE UPPER HAND"
            : s.His == Tier.Two ? "HE CAN BRING YOU DOWN" : s.His == Tier.One ? "HE HAS THE UPPER HAND" : "FIGHT FOR CONTROL";

        public static string Hint(in ContestSight s)
        {
            if (s.Mounted) return !s.OnTop ? "he strikes until his breath is gone" : s.Falling ? "" : Blows(s) + "   " + Keys.Grapple + ": get off";
            if (s.Own == Tier.None) return s.His == Tier.None ? "follow the gold arrow with the mouse   " + Keys.Grapple + ": let go" : "follow the gold arrow with the mouse to win it back";
            return (s.Own == Tier.Two ? "Middle: bring him down   " : "") + Blows(s) + (s.CanWrench ? "   " + Keys.Block + ": his weapon" : "");
        }

        private static string Blows(in ContestSight s) =>
            s.Slash == CloseBlow.Punch ? Keys.Attack + ": punch" : s.Slash == CloseBlow.HeadStrike ? Keys.Attack + ": strike his head" : s.Stab == CloseBlow.Stab ? Keys.Attack + ": cut   Wheel up: stab" : Keys.Attack + ": cut";
    }

    /// <summary>The Assets agent's display (GrappleHudVM.cs and OverhaulGrapple.xml, copies of Assets/U7-grapple/bannerlord), fed from the player's hold.</summary>
    public sealed class GrappleHudView : OwnDisplay
    {
        public override string Name => "the hold";

        private GrappleHudVM _data;

        protected override void Update(float dt)
        {
            Agent player = Agent.Main;
            ContestSight sight = default;
            bool shown = Features.GrappleHud && Features.Contest && player != null && player.IsActive() && PlayerControls.On && !MissionScreen.IsPhotoModeEnabled && Grappling.TrySee(player.Index, out sight);
            if (!shown) { _data?.Hide(); return; }
            if (_data == null)
            {
                // Only built when it is needed, like the breath bar.
                _data = new GrappleHudVM();
                Build("OverhaulCombatGrapple", 11, layer => _data.Load(layer));
            }
            _data.Show(sight.Mounted, Contest.OnMeter(sight.Control), sight.Breath, sight.ToFollow, sight.Track, sight.Escape,
                GrappleWords.Title(sight), GrappleWords.Hint(sight), GrappleWords.Follow, GrappleWords.Away);
        }

        protected override void Failed(Exception e) => Features.TurnOff(ref Features.GrappleHud, "the grapple display", e);

        public override void Hide() => _data?.Hide();

        protected override void Gone()
        {
            _data?.OnFinalize();
            _data = null;
        }
    }
}
