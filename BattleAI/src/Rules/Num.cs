using System;

namespace OverhaulBattleAI.Rules
{
    internal static class Num
    {
        public static float Clamp01(float v) => Math.Max(0, Math.Min(1, v));

        public static float Lerp(float from, float to, float t) => from + (to - from) * Clamp01(t);
    }

    /// <summary>
    /// Luck that can be repeated: the same seed gives the same numbers. An opinion about something that lasts, such as how weak an enemy
    /// unit looks, comes from <see cref="Of"/>, so that looking again doesn't roll again until the answer is the wished one.
    /// </summary>
    public struct Dice
    {
        private uint _state;

        public Dice(int seed) { _state = Mix((uint)seed + 0x9E3779B9u); }

        /// <summary>One fixed luck for one unit about one thing, in one battle.</summary>
        public static Dice Of(int battle, int who, int about) => new Dice((int)Mix(Mix((uint)battle + 1u) ^ Mix((uint)who * 7919u + 3u) ^ Mix((uint)about * 104729u + 5u)));

        /// <summary>0 to just below 1.</summary>
        public float Next()
        {
            _state = unchecked(_state * 1664525u + 1013904223u);
            return (Mix(_state) >> 8) / 16777216f;
        }

        /// <summary>-1 to 1.</summary>
        public float Luck() => Next() * 2 - 1;

        private static uint Mix(uint v)
        {
            unchecked
            {
                v ^= v >> 16; v *= 0x85EBCA6Bu; v ^= v >> 13; v *= 0xC2B2AE35u; v ^= v >> 16;
                return v;
            }
        }
    }
}
