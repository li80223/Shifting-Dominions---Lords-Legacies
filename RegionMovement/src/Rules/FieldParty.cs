using System;

namespace RegionMovement
{
    /// <summary>A party as the planned rules see it: a snapshot with no game types. An army counts as one party.</summary>
    public sealed class FieldParty
    {
        public string Id;
        public PartyTraits Traits = new PartyTraits();
        public int Block;
        public double HoursInBlock;
        public double Speed = RegionMap.BaseSpeed;
        /// <summary>Fighting strength; 0 = as many as it has men.</summary>
        public double Strength;
        public double Morale = 50;
        /// <summary>The game's own state after a landing, a raid or a rout.</summary>
        public bool Disorganised;
        public bool Moving;

        public int Men => Traits.Men;
        public double Power => Strength > 0 ? Strength : Traits.Men;

        /// <summary>Whether this party has found another: the same test the running mod uses.</summary>
        public bool Sees(RegionMap map, FieldParty other, bool night) =>
            ScoutingRules.Sees(map, Traits, Block, HoursInBlock, night, other.Traits, other.Block);
    }

    /// <summary>Chance, with the random number passed in, so that every result can be repeated.</summary>
    public static class Dice
    {
        public static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

        /// <summary>A whole number that is <paramref name="amount"/> on average.</summary>
        /// <param name="roll">0 up to, not including, 1.</param>
        public static int Whole(double amount, double roll)
        {
            if (amount <= 0) return 0;
            int whole = (int)amount;
            return roll < amount - whole ? whole + 1 : whole;
        }

        /// <summary>A number from 0 to 1 that is always the same for the same words: for guesses that must not flicker.</summary>
        public static double Fixed(string a, string b, int salt = 0)
        {
            uint h = 2166136261 ^ (uint)salt;
            foreach (char c in (a ?? "") + "|" + (b ?? "")) h = unchecked((h ^ c) * 16777619);
            h ^= h >> 15; h = unchecked(h * 2246822519); h ^= h >> 13;
            return h / 4294967296.0;
        }
    }
}
