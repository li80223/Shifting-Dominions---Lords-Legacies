using System;
using OverhaulBattleAI.Rules;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulBattleAI
{
    /// <summary>
    /// Sits on one soldier and carries out what <see cref="CarefulSoldiers"/> decided, when the engine shows us his input. Changes his step
    /// and his pace and nothing else: attack and guard pass through untouched. No speed limit: the game sets that one for its formations and
    /// Damage for men who are down. The engine may ask from any thread, so it only reads one object
    /// that is swapped as a whole. Must be added when the soldier appears (see <see cref="CarefulSoldiers.OnAgentBuild"/>).
    /// </summary>
    internal sealed class Feet : AgentComponent
    {
        private sealed class Decision
        {
            public Footing Footing;
            public Pace Pace;
            public Vec2 ToEnemy;
            public float Until;
        }

        private const Flags Steps = Flags.Forward | Flags.Backward | Flags.StrafeLeft | Flags.StrafeRight;

        private volatile Decision _decision;
        // Only the engine's call for this soldier uses these.
        private float _haste = 1, _last;
        private bool _walks;

        /// <summary>For the log: that the engine asks at all, and what it wanted before we changed anything.</summary>
        public volatile bool Asked;
        public Vec2 Wanted { get; private set; }
        /// <summary>For the log: what we gave back.</summary>
        public Vec2 Given { get; private set; }

        public Feet(Agent agent) : base(agent) { }

        public Footing Now(float time) { Decision d = _decision; return d == null || time > d.Until ? Footing.Free : d.Footing; }

        /// <summary>The pace he is held to right now.</summary>
        public Pace Going(float time) { Decision d = _decision; return d == null || time > d.Until ? Pace.AsTheGame : d.Pace; }

        /// <param name="toEnemy">On the ground, of length 1.</param>
        public void Decide(Footing footing, Pace pace, Vec2 toEnemy, float until) =>
            _decision = footing == Footing.Free && pace == Pace.AsTheGame ? null : new Decision { Footing = footing, Pace = pace, ToEnemy = toEnemy, Until = until };

        public void LetGo() => _decision = null;

        public override void OnAIInputSet(ref Agent.EventControlFlag eventFlag, ref Flags movementFlag, ref Vec2 inputVector)
        {
            try
            {
                Asked = true;
                bool byFlags = inputVector.Length < 0.1f && (movementFlag & Steps) != 0;
                Vec2 input = byFlags ? new Vec2(Axis(movementFlag, Flags.StrafeRight, Flags.StrafeLeft), Axis(movementFlag, Flags.Forward, Flags.Backward)) : inputVector;
                Wanted = input;
                Given = input;
                Decision d = _decision;
                Mission mission = Mission.Current;
                float now = mission == null ? 0 : mission.CurrentTime;
                if (mission == null || (d != null && now > d.Until)) d = null;
                // Let go, he gets his full pace back by himself.
                Pace pace = d == null ? Pace.AsTheGame : d.Pace;
                _haste = Paces.Toward(_haste, Choices.WalksBy == WalksBy.Input ? pace : Pace.AsTheGame, now - _last);
                _last = now;
                Switch(pace == Pace.CombatWalk && Choices.WalksBy == WalksBy.WalkSwitch, ref eventFlag);
                if (d == null && _haste >= 1) return;

                float x = input.x, y = input.y;
                if (d != null && d.Footing != Footing.Free)
                {
                    Vec2 look = Agent.LookDirection.AsVec2;
                    if (look.Normalize() < 0.01f) return;
                    Steering.ToOwnFrame(d.ToEnemy.x, d.ToEnemy.y, look.x, look.y, out float right, out float forward);
                    Steering.Apply(d.Footing, ref x, ref y, right, forward);
                }
                Paces.Limit(_haste, ref x, ref y);
                if (x == input.x && y == input.y) return;
                Given = new Vec2(x, y);
                inputVector = new Vec2(x, y);
                // The engine may use either way to say it; they mustn't contradict each other.
                if ((movementFlag & Steps) != 0)
                    movementFlag = (movementFlag & ~Steps) | (y > 0.1f ? Flags.Forward : y < -0.1f ? Flags.Backward : 0) | (x > 0.1f ? Flags.StrafeRight : x < -0.1f ? Flags.StrafeLeft : 0);
            }
            catch (Exception e) { CareLog.Error(e); }
        }

        /// <summary>The engine's own walking. Whoever we made walk is told to run again; whoever walked already is left alone.</summary>
        private void Switch(bool walk, ref Agent.EventControlFlag events)
        {
            if (walk == _walks || (walk && Agent.WalkMode)) return;
            events = (events & ~(Agent.EventControlFlag.Walk | Agent.EventControlFlag.Run)) | (walk ? Agent.EventControlFlag.Walk : Agent.EventControlFlag.Run);
            _walks = walk;
        }

        private static float Axis(Flags flags, Flags plus, Flags minus) => ((flags & plus) != 0 ? 1f : 0f) - ((flags & minus) != 0 ? 1f : 0f);
    }
}
