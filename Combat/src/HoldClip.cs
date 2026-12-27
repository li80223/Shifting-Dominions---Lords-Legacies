using System;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The two-man hold A10 as a real animation, for one man of the pair. It comes in a module of its own, OverhaulAnimations (animations/README.md);
    /// without it, or for a man whose actions don't have it, HoldPose goes on with the hands alone. Main thread only.
    /// </summary>
    internal sealed class HoldClip
    {
        private static readonly string[] Names = { "act_ovh_hold_a", "act_ovh_hold_b" };
        private static readonly ActionIndexCache[] Actions = new ActionIndexCache[2];
        private static bool _looked;

        /// <summary>He is in the animation now.</summary>
        public bool On { get; private set; }
        /// <summary>How often it began, was refused, and was taken away by something else of the engine's.</summary>
        public int Begun { get; private set; }
        public int Refused { get; private set; }
        public int Lost { get; private set; }
        private float _next;

        /// <summary>Both men can play their half; one alone would hold on to nothing.</summary>
        public static bool Has(Agent a, Agent b) => Has(a, 0) && Has(b, 1);

        private static bool Has(Agent agent, int half)
        {
            if (!_looked)
            {
                for (int i = 0; i < Names.Length; i++) Actions[i] = ActionIndexCache.Create(Names[i]);
                _looked = true;
            }
            return Actions[half].Index >= 0 && Actions[half] != ActionIndexCache.act_none && agent.ActionSet.IsValid
                && MBActionSet.CheckActionAnimationClipExists(agent.ActionSet, Actions[half]);
        }

        /// <param name="half">0 for the man who took hold, 1 for the other.</param>
        /// <param name="free">His body belongs to a blow of his, or to one that hits him.</param>
        /// <param name="with">The other man's clip: whoever comes back joins in where it is.</param>
        public void Tick(Agent agent, int half, bool free, HoldClip with, Agent other, float now)
        {
            if (free) { Clear(agent); return; }
            bool plays = agent.GetCurrentAction(0) == Actions[half];
            if (On && plays) return;
            if (On) { On = false; Lost++; }
            if (now < _next) return;
            _next = now + 0.25f;
            float at = with.On ? other.GetCurrentActionProgress(0) : 0f;
            if (agent.SetActionChannel(0, Actions[half], ignorePriority: true, blendInPeriod: Tuning.HoldBlend, startProgress: Math.Max(0f, Math.Min(0.99f, at)))) { On = true; Begun++; }
            else Refused++;
        }

        public void Clear(Agent agent)
        {
            if (!On) return;
            On = false;
            if (agent.IsActive() && (agent.GetCurrentAction(0) == Actions[0] || agent.GetCurrentAction(0) == Actions[1]))
                agent.SetActionChannel(0, ActionIndexCache.act_none, ignorePriority: true, blendInPeriod: Tuning.HoldBlend);
        }
    }
}
