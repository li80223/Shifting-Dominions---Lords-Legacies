namespace OverhaulTechnology.Rules
{
    /// <summary>Never speed: that belongs to Map.</summary>
    public enum LongRoadAnswer { None, BiggerLoads, MoreCaravans }

    /// <summary>
    /// The open design questions as switches, so that they can be compared in the simulation and settled later.
    /// The defaults are our suggestions, all UNDECIDED by the user: DESIGN.md, "Options", says what each one changes.
    /// </summary>
    public sealed class Options
    {
        /// <summary>Undecided: each craft falls and returns on its own. Off = one number for all of a settlement's crafts.</summary>
        public bool SplitCrafts = true;
        /// <summary>Undecided: the part of every loss that can't be learned again by itself. 0 = all comes back, 1 = nothing does.</summary>
        public float LostForGood = 0.5f;
        /// <summary>Undecided: a place slowly learns from the better places it trades with.</summary>
        public bool TradeTeaches = true;
        /// <summary>Undecided: the player may pay a master to teach a settlement.</summary>
        public bool MastersForHire = true;
        /// <summary>Undecided: the map must have moved this far past a branch's border before a review leaves that branch. 0 = none.</summary>
        public float StoryMargin = 0.03f;
        /// <summary>The game's own rule for gear prices, 0.8 to 1.3 times the value, instead of ours, 0.5 to 3. For comparison.</summary>
        public bool NarrowGearPrices = false;
        /// <summary>The game's hidden artisans, who make gear of every grade in every town out of nothing. For comparison.</summary>
        public bool FreeArtisans = false;
        /// <summary>Undecided: how trade answers Map's longer roads.</summary>
        public LongRoadAnswer LongRoads = LongRoadAnswer.BiggerLoads;
    }
}
