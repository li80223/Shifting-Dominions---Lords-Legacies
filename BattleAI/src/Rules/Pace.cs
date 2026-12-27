using System;

namespace OverhaulBattleAI.Rules
{
    /// <summary>How fast a soldier near an enemy goes. Only the choice; carrying it out is <see cref="Paces.Limit"/> and the game's side.</summary>
    public enum Pace
    {
        /// <summary>Nothing of ours: the block, or the way in, also in a charge.</summary>
        AsTheGame,
        /// <summary>Guard up: the ring, circling, closing in, giving ground.</summary>
        CombatWalk,
        /// <summary>Closing a longer gap, or getting away from a weapon.</summary>
        Run
    }

    /// <summary>What makes a soldier walk in the game.</summary>
    public enum WalksBy
    {
        /// <summary>A shorter step in the input the engine shows us. Not known yet whether the engine goes slower on it.</summary>
        Input,
        /// <summary>The engine's own switch between walking and running, about 1.8 m/s in every direction. To compare in the game.</summary>
        WalkSwitch
    }

    public static class Paces
    {
        public static Pace Choose(Cause why, in Surroundings s)
        {
            Facing man = s.Man;
            // Reckless in a charge: he runs, whatever keeps him off a friend's back.
            if (Distance.Reckless(man)) return Pace.AsTheGame;
            switch (why)
            {
                case Cause.NoEnemyNear: case Cause.BlockMovesOn: case Cause.OrderToCharge: return Pace.AsTheGame;
                // An enemy who draws away would never be reached at a walk.
                case Cause.ComingUp: return s.ClosesOnHim < -Tuning.DrawsAwayAt ? Pace.Run : Pace.CombatWalk;
                case Cause.GettingOut: case Cause.BackingOff: case Cause.Evades: return man.Gap < Distance.HisReach(man) ? Pace.Run : Pace.CombatWalk;
                // A man on the ground is up again soon, unless he can't get up.
                case Cause.SteppingIn: return s.Him.Down && !s.Him.Helpless ? Pace.Run : Pace.CombatWalk;
                default: return Pace.CombatWalk;
            }
        }

        /// <summary>
        /// The third pace, a short burst on top of the run: the last stretch of a charge, or for his life. Combat raises his speed and takes
        /// the breath. Whoever has little stamina left for the battle never gets to the breath it takes, and so runs.
        /// </summary>
        /// <param name="footing">What we do with his feet, and his pace: whoever is held, by a friend's back too, or walks doesn't sprint on the spot.</param>
        /// <param name="gap">To the nearest enemy.</param>
        /// <param name="breath">1 = fresh.</param>
        public static bool Sprints(bool already, bool charging, bool flees, Footing footing, Pace pace, float gap, float breath) =>
            footing == Footing.Free && pace == Pace.AsTheGame && (flees ? gap <= Tuning.SprintFleeM && breath >= (already ? Tuning.FleeStops : Tuning.FleeBreath)
            : charging && gap <= Tuning.SprintFromM && gap > Tuning.SprintToM && breath >= (already ? Tuning.SprintStops : Tuning.SprintBreath));

        /// <summary>0 = combat walk, 1 = a full run. Changes bit by bit, or men would jerk between the two.</summary>
        public static float Toward(float haste, Pace wanted, float seconds)
        {
            float to = wanted == Pace.CombatWalk ? 0 : 1, most = Tuning.HasteChanges * Math.Max(0, Math.Min(0.25f, seconds));
            return haste + Math.Max(-most, Math.Min(most, to - haste));
        }

        /// <summary>Shortens a step that is longer than the pace allows; never turns it or makes it longer. In his own frame: x right, y forward.</summary>
        public static void Limit(float haste, ref float x, ref float y)
        {
            if (haste >= 1) return;
            float side = x / Up(Tuning.WalkSideways, haste), along = y / Up(y > 0 ? Tuning.WalkForwards : Tuning.WalkBackwards, haste);
            float over = (float)Math.Sqrt(side * side + along * along);
            if (over > 1) { x /= over; y /= over; }
        }

        private static float Up(float walk, float haste) => walk + (1 - walk) * Math.Max(0, haste);
    }
}
