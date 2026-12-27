using System;

namespace OverhaulCombat
{
    /// <summary>What Damage says about a man on the ground. The default: he stands.</summary>
    public struct GroundState
    {
        public bool Down, Helpless, Rising, MayAct;
        /// <summary>Until he gets up by himself; while he rises, until he can act.</summary>
        public float Seconds;
    }

    /// <summary>When a fallen soldier gets up early. Numbers UNDECIDED.</summary>
    public sealed class RiseMind
    {
        /// <summary>He keeps something to fight with: below this share of his breath he stays down and rests.</summary>
        public const float BreathFrom = 0.35f;
        /// <summary>With less time left than this it isn't worth the breath.</summary>
        public const float WorthIt = 0.5f;

        private float _from = float.NaN;
        private bool _willing;

        public static float Chance(float athletics) => 0.35f + 0.6f * Blocking.Clamp01(athletics / 300f);
        /// <summary>Seconds before he has his wits together.</summary>
        public static float Wait(float athletics) => 0.7f - 0.5f * Blocking.Clamp01(athletics / 300f);

        /// <param name="roll">0 to 1; only the first one of a fall counts.</param>
        /// <param name="threatened">Someone strikes at him now: rising, he would be wide open.</param>
        public bool Wants(in GroundState state, float athletics, float breath, bool threatened, float roll, float now)
        {
            if (!state.Down || state.Rising || state.Helpless || !state.MayAct) return false;
            if (float.IsNaN(_from)) { _from = now + Wait(athletics); _willing = roll < Chance(athletics); }
            return _willing && now >= _from && !threatened && breath >= BreathFrom && state.Seconds >= WorthIt;
        }
    }
}
