using System;

namespace OverhaulCombat
{
    /// <summary>
    /// Decided by the owner, 2026-12-26: "a swing is a swing, not an endless hold". One press gives one swing, which goes by itself at the end of
    /// its wind-up. Hand weapons only, on foot and mounted; bows, crossbows, thrown weapons and a couched lance keep their way.
    /// </summary>
    public static class OneSwing
    {
        /// <summary>UNDECIDED. The part of a blow's breath that taking it back in the wind-up costs.</summary>
        public static float TakenBackCosts = 0.5f;

        /// <summary>UNDECIDED. A soldier begins his swing when his enemy will be in reach as it lands, give or take so many metres. Riders pass beside their man, so they need more.</summary>
        public static float Spare = 0.2f, RiderSpare = 0.6f;

        /// <summary>UNDECIDED, from 0.16.5. Seconds after a swing taken back until he can begin another, everyone. A block doesn't have to wait.</summary>
        public static float TakenBackRests = 0.6f;

        /// <summary>UNDECIDED, from 0.16.5. How often a soldier of skill 300 takes his own swing back because he has seen a blow let go at him; a beginner 0.3 of that. The others go through with it.</summary>
        public static float SeenTakesBack = 0.7f;

        /// <param name="roll">0 to 1, once for each blow that comes at him.</param>
        public static bool GivesWay(float skill, float roll) => roll < SeenTakesBack * (0.3f + 0.7f * Blocking.Clamp01(skill / 300f));

        /// <summary>Seconds without a wind-up or a release before we say that he took it back.</summary>
        public const float Sure = 0.1f;

        /// <summary>
        /// The engine lets a soldier raise his weapon far off and wait with it. As his swing no longer waits, he mustn't begin it too early.
        /// </summary>
        /// <param name="gap">Middle to middle.</param>
        /// <param name="closing">Metres per second at which the two come together; below 0 they part.</param>
        /// <param name="step">The longest step he can take with it.</param>
        /// <param name="speed">Of his swing: Swings.Quick, and how tired he is.</param>
        public static bool Begins(float gap, float reach, float closing, float windUp, float step, bool rides, float speed = 1f) =>
            gap - step - Math.Max(0f, closing) * (windUp + Swings.Arrives(speed)) <= reach + (rides ? RiderSpare : Spare);

        /// <summary>The harm of an axe, a mace or a hammer sits at its end. By the weapon's own measures, not by its name.</summary>
        /// <param name="edgeFrom">Metres from the grip to where the edge or head begins; NaN when the game doesn't say.</param>
        /// <param name="balance">Where its weight sits: 0 in the hand, 1 at the tip.</param>
        public static bool HeadAtEnd(float lengthM, float edgeFrom, float balance, bool swings) =>
            swings && (float.IsNaN(edgeFrom) ? balance >= 0.55f : edgeFrom >= 0.5f * lengthM);
    }

    /// <summary>How long soldiers really hold a drawn weapon, against what their skill and weapon ask. For the log: it proves that nobody waits with it.</summary>
    public sealed class DrawTally
    {
        /// <summary>Seconds beyond its planned end from which it counts as held: a few ticks, and the engine's own delay.</summary>
        public const float Late = 0.12f;

        private readonly int[] _ends = new int[3];
        private int _held;
        private float _sum, _planned, _longest, _worst;

        public int Held => _held;

        /// <param name="how">0 it went, 1 he took it back, 2 he was struck, or it ended otherwise.</param>
        public void Add(float planned, float took, int how)
        {
            _ends[how]++;
            _sum += took;
            _planned += planned;
            _longest = System.Math.Max(_longest, took);
            _worst = System.Math.Max(_worst, took - planned);
            if (took - planned > Late) _held++;
        }

        public void Clear() { System.Array.Clear(_ends, 0, 3); _held = 0; _sum = _planned = _longest = _worst = 0f; }

        public override string ToString()
        {
            int all = _ends[0] + _ends[1] + _ends[2];
            return all == 0 ? "" : all + " wind-ups: " + _ends[0] + " went, " + _ends[1] + " taken back, " + _ends[2] + " cut short; " + (_sum / all).ToString("0.00") + " s on average, planned "
                + (_planned / all).ToString("0.00") + "; the longest " + _longest.ToString("0.00") + "; held longer than planned: " + _held + ", at worst by " + System.Math.Max(0f, _worst).ToString("0.00") + " s";
        }
    }
}
