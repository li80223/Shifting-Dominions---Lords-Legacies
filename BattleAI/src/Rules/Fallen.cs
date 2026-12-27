namespace OverhaulBattleAI.Rules
{
    /// <summary>What is known of a man on the ground.</summary>
    public readonly struct Lying
    {
        public readonly bool Down, Helpless;
        /// <summary><see cref="Exposure.DownLeft"/>.</summary>
        public readonly float? Left;

        private Lying(bool down, float? left, bool helpless) { Down = down; Left = left; Helpless = helpless; }

        /// <summary>Only that he is down or not, as before Contracts 0.3.10.</summary>
        public static Lying Only(bool down) => new Lying(down, null, false);

        /// <param name="left">Seconds until he starts to get up; while he rises, until he can act again.</param>
        public static Lying Told(bool down, float left, bool rising, bool helpless) =>
            !down ? default : helpless ? new Lying(true, null, true) : new Lying(true, left + (rising ? 0 : Tuning.RisesSeconds), false);
    }

    /// <summary>
    /// One man's blow at a man on the ground, for the log. Whether the other lay there is settled as the blow is let go: we are told how it ended
    /// a moment later, and by then a man it killed is gone.
    /// </summary>
    public sealed class DownBlow
    {
        private int _at = -1;

        /// <param name="lies">The man on the ground he strikes at; -1 = he strikes at nobody who lies there.</param>
        public void LetsGo(int lies) => _at = lies;

        /// <returns>True, once for each blow: it got through to the man on the ground.</returns>
        public bool GotThrough(int victim, bool hit)
        {
            if (_at < 0 || victim != _at) return false;
            _at = -1;
            return hit;
        }
    }
}
