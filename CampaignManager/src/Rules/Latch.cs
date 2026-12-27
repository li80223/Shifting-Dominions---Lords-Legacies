using System.Collections.Generic;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>One look at something that can be wrong. Skip: this look says nothing either way.</summary>
    public enum Look { Good, Between, Bad, Skip }

    /// <summary>
    /// Turns single looks into a lasting verdict, so that one bad week raises no alarm and one good week ends none.
    /// Bad must last to raise it, Good must last to end it. Between does neither, so a value near the limit doesn't flicker.
    /// </summary>
    public static class Latch
    {
        /// <param name="looks">Oldest first. Replayed each time, so nothing but the readings has to be saved.</param>
        public static bool Holds(IEnumerable<KeyValuePair<float, Look>> looks, float daysToRaise, float daysToEnd)
        {
            bool raised = false;
            float run = 0, lastDay = 0;
            Look last = Look.Skip;
            foreach (KeyValuePair<float, Look> look in looks)
            {
                if (look.Value != Look.Skip)
                {
                    Look awaited = raised ? Look.Good : Look.Bad;
                    if (look.Value != awaited) run = 0;
                    else
                    {
                        if (last == awaited) run += look.Key - lastDay;
                        if (run >= (raised ? daysToEnd : daysToRaise)) { raised = !raised; run = 0; }
                    }
                }
                last = look.Value;
                lastDay = look.Key;
            }
            return raised;
        }
    }
}
