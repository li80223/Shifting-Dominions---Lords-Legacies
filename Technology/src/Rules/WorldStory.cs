namespace OverhaulTechnology.Rules
{
    /// <summary>The road the world is on. Chosen from the state of the map at fixed times, and kept until the next one.</summary>
    public enum Branch
    {
        /// <summary>The start: plenty of gear and troops.</summary>
        GoldenAge,
        /// <summary>Several strong realms and no winner.</summary>
        Contest,
        Unification, Breakup, DarkAge
    }

    /// <summary>The few numbers of the map that decide the story.</summary>
    public readonly struct WorldMeasure
    {
        /// <summary>The largest realm's share of all towns and castles, 0 to 1.</summary>
        public readonly float LargestShare;
        /// <summary>Average devastation of towns and castles, 0 to 1.</summary>
        public readonly float Devastation;
        /// <summary>The share of the world's craft at the start that is gone, 0 to 1.</summary>
        public readonly float CraftLost;

        public WorldMeasure(float largestShare, float devastation, float craftLost)
        {
            LargestShare = largestShare; Devastation = devastation; CraftLost = craftLost;
        }
    }

    public sealed class WorldStory
    {
        public Branch Branch { get; private set; }
        /// <summary>How many of the fixed reviews have passed.</summary>
        public int Reviews { get; private set; }

        public WorldStory() { }
        public WorldStory(Branch branch, int reviews) { Branch = branch; Reviews = reviews < 0 ? 0 : reviews; }

        public bool ReviewDue(float yearsSinceStart) => Reviews < Tuning.ReviewYears.Length && yearsSinceStart >= Tuning.ReviewYears[Reviews];

        /// <summary>
        /// Chooses the branch when a review is due; returns whether one was. A module added to a running campaign has missed reviews:
        /// they count as one, made now.
        /// </summary>
        public bool Review(float yearsSinceStart, WorldMeasure world)
        {
            if (!ReviewDue(yearsSinceStart)) return false;
            while (ReviewDue(yearsSinceStart)) Reviews++;
            Branch = Choose(world, Branch);
            return true;
        }

        /// <summary>Like Choose, but the present branch keeps a world that has only just left it.</summary>
        public static Branch Choose(WorldMeasure world, Branch now)
        {
            float margin = Tuning.Choice.StoryMargin;
            Branch next = Choose(world);
            bool stays = now == Branch.DarkAge && (world.Devastation >= Tuning.DarkDevastation - margin || world.CraftLost >= Tuning.DarkCraftLost - margin)
                || next != Branch.DarkAge && (now == Branch.Unification && world.LargestShare >= Tuning.UnifiedShare - margin
                    || now == Branch.Breakup && world.LargestShare <= Tuning.BrokenShare + margin);
            return stays ? now : next;
        }

        /// <summary>A ruined world is a dark age whoever rules it.</summary>
        public static Branch Choose(WorldMeasure world) =>
            world.Devastation >= Tuning.DarkDevastation || world.CraftLost >= Tuning.DarkCraftLost ? Branch.DarkAge
            : world.LargestShare >= Tuning.UnifiedShare ? Branch.Unification
            : world.LargestShare <= Tuning.BrokenShare ? Branch.Breakup
            : Branch.Contest;
    }
}
