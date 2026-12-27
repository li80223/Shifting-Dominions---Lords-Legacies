using System;

namespace OverhaulCombat
{
    /// <summary>How a blow ended. The same five as the shared contract.</summary>
    public enum BlowEnding { Missed, Hit, Blocked, Parried, GuardBroken }

    /// <summary>
    /// What a man's blows cost him, one after another. A burst of a few is what he pays for; whoever goes on without a pause pays more for each,
    /// and draws back longer. How the blow ended is settled afterwards: hitting nothing, a guard, or a parry costs extra, a hit gives a little back.
    /// Nothing is ever refused. Main thread only.
    /// </summary>
    public sealed class Tempo
    {
        private float _last = float.NegativeInfinity, _cost;
        private int _row;

        /// <summary>His skill with the weapon in hand: how many blows he can link. As he began the last blow or draw.</summary>
        public float Skill = 200f;

        /// <summary>Blows beyond the free ones, if he struck now. 0: no haste.</summary>
        public int Haste(float now) =>
            now < _last || now - _last > Choices.Pause ? 0 : Beyond(_row + 1, Skill);

        /// <summary>How far the blow with this number in a row is beyond a burst.</summary>
        public static int Beyond(int number, float skill = 200f) => Math.Min(Tuning.HasteMost, Math.Max(0, number - Links(skill)));

        /// <summary>So many blows in a row are a burst for him.</summary>
        public static int Links(float skill) => Choices.BurstBlows + (int)(Choices.BurstSkill * Blocking.Clamp01(skill / 300f) + 0.001f);

        /// <summary>His next wind-up takes so many times longer.</summary>
        public static float WindUp(int haste) => 1f + Choices.HasteWindsUp * haste;

        /// <summary>He lets go of a blow.</summary>
        /// <param name="cost">The weapon's usual cost.</param>
        /// <returns>The breath he pays now.</returns>
        public float Strikes(float cost, float now)
        {
            int haste = Haste(now);
            _row = now < _last || now - _last > Choices.Pause ? 1 : _row + 1;
            _last = now;
            _cost = cost;
            return cost * (1f + Choices.HasteCosts * haste);
        }

        /// <summary>What the blow he let go last costs more, now that it is over; below zero he gets breath back. Counts once.</summary>
        public float Ends(BlowEnding how)
        {
            float cost = _cost * Extra(how);
            _cost = 0f;
            return cost;
        }

        public static float Extra(BlowEnding how) =>
            how == BlowEnding.Missed ? Choices.MissCosts - 1f : how == BlowEnding.Blocked ? Choices.BlockedCosts - 1f : how == BlowEnding.Parried ? Choices.ParriedCosts - 1f : -Choices.HitReturns;
    }

    /// <summary>One side's blows in a battle, for the report: how many, how they ended, what they cost, and how fast they really were.</summary>
    public sealed class BlowTally
    {
        private readonly int[] _ends = new int[5];
        private int _blows, _hasty, _fresh, _slow;
        private float _paid, _left, _least = 100f, _first, _last, _freshTook, _slowTook, _freshEngine, _slowEngine;

        /// <param name="left">His breath before it.</param>
        public void Strikes(float now, float left, float paid, int haste)
        {
            if (_blows == 0) _first = now;
            _blows++;
            _last = now;
            _left += left;
            _least = Math.Min(_least, left);
            _paid += paid;
            if (haste > 0) _hasty++;
        }

        public void Ends(BlowEnding how, float extra) { _ends[(int)how]++; _paid += extra; }

        /// <summary>Only blows that met nothing, as they alone run their whole way.</summary>
        /// <param name="pace">What we asked for, 1 = fresh.</param>
        /// <param name="engine">The engine's own figure for his swings.</param>
        public void Took(float seconds, float pace, float engine)
        {
            if (pace >= 0.97f) { _fresh++; _freshTook += seconds; _freshEngine += engine; }
            else if (pace <= 0.9f) { _slow++; _slowTook += seconds; _slowEngine += engine; }
        }

        public void Clear()
        {
            System.Array.Clear(_ends, 0, _ends.Length);
            _blows = _hasty = _fresh = _slow = 0;
            _paid = _left = _first = _last = _freshTook = _slowTook = _freshEngine = _slowEngine = 0f;
            _least = 100f;
        }

        public string Tell(string who)
        {
            if (_blows == 0) return "";
            string Part(BlowEnding how) => (_ends[(int)how] * 100f / Math.Max(1, _ends[0] + _ends[1] + _ends[2] + _ends[3] + _ends[4])).ToString("0") + "%";
            string line = who + ": " + _blows + " blows let go" + (_last - _first > 5f ? ", " + ((_blows - 1) * 60f / (_last - _first)).ToString("0") + " a minute" : "") + "; missed " + Part(BlowEnding.Missed)
                + ", hit " + Part(BlowEnding.Hit) + ", blocked " + Part(BlowEnding.Blocked) + ", parried " + Part(BlowEnding.Parried) + ", broke a guard " + Part(BlowEnding.GuardBroken)
                + "; breath before a blow " + (_left / _blows).ToString("0") + " on average, " + _least.ToString("0") + " at least, " + (_paid / _blows).ToString("0.0") + " paid for each; without a pause: " + _hasty;
            if (_fresh > 0) line += "; a fresh swing that met nothing took " + (_freshTook / _fresh).ToString("0.00") + " s (engine's speed " + (_freshEngine / _fresh).ToString("0.00") + ", " + _fresh + " of them)";
            if (_slow > 0) line += "; a tired one " + (_slowTook / _slow).ToString("0.00") + " s (" + (_slowEngine / _slow).ToString("0.00") + ", " + _slow + ")";
            return line;
        }
    }
}
