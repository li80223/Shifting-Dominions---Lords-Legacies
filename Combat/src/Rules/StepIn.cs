using System;

namespace OverhaulCombat
{
    /// <summary>The step a man takes with his blow, so that he can stand at a safe distance and still reach.</summary>
    public static class StepIn
    {
        /// <summary>From middle to middle, how far a weapon of this length reaches: the arm and the depth of a body come on top. The shortest reaches a man it touches.</summary>
        public static float Reach(float weaponM) => Math.Max(Tuning.StepInLeast, weaponM + Tuning.StepInArm);

        /// <summary>Where the step ends: within reach with something to spare, but never closer than bodies get.</summary>
        public static float EndsAt(float weaponM, bool head = false) => Math.Max(Tuning.StepInLeast, !head ? Reach(weaponM) * Choices.StepEndsAt
            : Math.Max(Reach(weaponM) * Choices.StepEndsAtHead, Math.Min(Choices.HeadKeepsOff, Reach(weaponM) - 0.05f)));

        /// <summary>His feet carry him no closer than this while he swings: a head that is past the enemy hits him with the handle. 0: as close as he likes.</summary>
        public static float KeepsOff(float weaponM, bool head) => head && Choices.HeadKeepsOff > 0f ? Math.Min(Choices.HeadKeepsOff, EndsAt(weaponM, true)) : 0f;

        /// <summary>He must stop walking now, or he comes too close: a man who runs needs a moment to stand.</summary>
        /// <param name="closing">Metres per second at which he himself comes nearer.</param>
        public static bool Holds(float gap, float closing, float weaponM, bool head) => KeepsOff(weaponM, head) is float off && off > 0f && gap - Math.Max(0f, closing) * 0.1f <= off;

        /// <summary>UNDECIDED. Metres from the shoulder down to the middle of a man on the ground.</summary>
        public static float DownBelow = 1.1f;

        /// <summary>How far away, over the ground, he still reaches a man who lies there: his arm and weapon point down at him.</summary>
        public static float ReachDown(float weaponM) => (float)Math.Sqrt(Math.Max(0f, Reach(weaponM) * Reach(weaponM) - DownBelow * DownBelow));

        /// <summary>The step to a man on the ground ends closer, as far as bodies let him.</summary>
        public static float EndsAtDown(float weaponM) => Math.Max(Tuning.BodiesEnemy, ReachDown(weaponM) * Choices.StepEndsAt);

        /// <summary>The longest he can take; shorter when he is exhausted.</summary>
        public static float Most(float tired) => Math.Max(0f, Choices.StepIn) * Exhaustion.Step(tired);

        /// <summary>
        /// How far he steps with this blow. Nothing when he reaches without, when the step wouldn't bring the enemy into reach, or
        /// when he isn't going for him.
        /// </summary>
        public static float Length(float gap, float weaponM, float tired, float facing, bool comes, bool head = false, bool down = false)
        {
            float ends = down ? EndsAtDown(weaponM) : EndsAt(weaponM, head), most = Most(tired);
            if (!comes || facing < Tuning.GrabFacing || gap <= ends + Tuning.StepInWorth || gap - most > (down ? Math.Max(ends, ReachDown(weaponM)) : Reach(weaponM))) return 0f;
            return Math.Min(most, gap - ends);
        }

        // The step is over before the blow is let go: a blow during which we moved the body never touched anybody in the game.

        /// <summary>Seconds from the first movement of the step until he may let go.</summary>
        public static float Takes => Tuning.StepInTime + Tuning.StepInSettles;

        /// <summary>He wants to let go: is it time to decide about the step? Early enough that it costs no time when the wind-up is long.</summary>
        public static bool Decides(float windUpEnds, float now) => now >= windUpEnds - Takes;

        /// <summary>Why a blow with a step touched nobody, as far as we can tell from outside.</summary>
        /// <param name="gap">Middle to middle as the blow ended.</param>
        /// <param name="facing">Cosine between his look and the enemy.</param>
        public static string WhyNothing(float gap, float weaponM, float facing, bool placedInBlow) =>
            placedInBlow ? "the engine let go before the step was over"
            : gap > Reach(weaponM) ? "he was out of reach"
            : facing < Tuning.GrabFacing ? "it went past him"
            : "IN REACH AND IN FRONT, BUT THE ENGINE REPORTED NO CONTACT";
    }

    /// <summary>What came of blows, with a step and without, so that one battle shows whether the step spoils them.</summary>
    public sealed class StepCount
    {
        private int _stepTouched, _stepNothing, _touched, _nothing;

        public void Add(bool step, bool touched)
        {
            if (step) { if (touched) _stepTouched++; else _stepNothing++; }
            else if (touched) _touched++;
            else _nothing++;
        }

        public void Clear() => _stepTouched = _stepNothing = _touched = _nothing = 0;

        public bool Any => _stepTouched + _stepNothing + _touched + _nothing > 0;

        public override string ToString() => "with a step " + _stepTouched + " touched somebody and " + _stepNothing + " nothing; without one " + _touched + " and " + _nothing;
    }

    /// <summary>How often a sprint was asked for, and why it was refused. One line for the whole battle.</summary>
    public sealed class SprintCount
    {
        private sealed class Reason { public int Times; public float First, Last; }

        private readonly System.Collections.Generic.SortedDictionary<string, Reason> _why = new System.Collections.Generic.SortedDictionary<string, Reason>();
        private int _asked;

        /// <param name="why">Empty: he may.</param>
        public bool Add(string why, float now)
        {
            _asked++;
            if (why == "") return true;
            if (!_why.TryGetValue(why, out Reason reason)) _why[why] = reason = new Reason { First = now };
            reason.Times++;
            reason.Last = now;
            return false;
        }

        public void Clear() { _why.Clear(); _asked = 0; }

        public override string ToString()
        {
            if (_asked == 0) return "";
            string line = "soldiers' sprints asked for: " + _asked;
            foreach (var one in _why) line += "; refused, " + one.Key + ": " + one.Value.Times + " (" + one.Value.First.ToString("0") + " to " + one.Value.Last.ToString("0") + " s)";
            return line;
        }
    }

    /// <summary>When a soldier's sprint goes on. Whoever asked for it has to ask again, or it runs out.</summary>
    public struct SprintRun
    {
        public float Until, NotBefore;

        /// <returns>False: not now.</returns>
        public bool Ask(float seconds, float now)
        {
            if (now < NotBefore || !(seconds > 0f)) return false;
            Until = now + Math.Min(seconds, Tuning.SprintAskMost);
            return true;
        }

        public void Hit(float now) { Until = float.NegativeInfinity; NotBefore = now + Tuning.SprintAfterHit; }

        public bool Goes(float now) => now < Until;
    }
}
