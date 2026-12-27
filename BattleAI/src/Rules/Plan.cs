using System;
using System.Collections.Generic;

namespace OverhaulBattleAI.Rules
{
    /// <summary>The idea of the battle. The commander picks one before it starts.</summary>
    public enum Strategy
    {
        /// <summary>Everyone forward. What a commander without skill does.</summary>
        AllForward,
        /// <summary>Heavy cavalry breaks in first, the line follows into the hole.</summary>
        Vanguard,
        /// <summary>The line fixes the enemy, then cavalry strikes from the side or behind.</summary>
        HammerAndAnvil,
        /// <summary>Take good ground, shoot, and let them come.</summary>
        HoldAndShoot,
        /// <summary>Stay out of reach, wear them down, draw units out and strike those.</summary>
        HarassAndDraw
    }

    public enum Phase { Deploy, Approach, Fix, Strike, Pursue }

    /// <summary>One unit's part in the plan.</summary>
    public sealed class Order
    {
        public readonly BattleUnit Unit;
        public readonly Job Job;
        /// <summary>The unit waits for this phase before it commits itself. A hammer waits for Strike.</summary>
        public readonly Phase CommitsIn;

        public Order(BattleUnit unit, Job job, Phase commitsIn) { Unit = unit; Job = job; CommitsIn = commitsIn; }
    }

    public sealed class BattlePlan
    {
        public readonly Strategy Strategy;
        public readonly IReadOnlyList<Order> Orders;

        public BattlePlan(Strategy strategy, IReadOnlyList<Order> orders) { Strategy = strategy; Orders = orders; }
    }

    /// <summary>What can make a unit forget the plan.</summary>
    public enum Temptation { EnemyRunsBeforeThem, ShotAtWithoutAnswer, TargetLooksHelpless, FriendsRunBesideThem, CaptainFalls }

    public static class Obedience
    {
        /// <summary>0 = does as it likes, 1 = never leaves the plan.</summary>
        public static float Discipline(float training, string cultureId, bool captainWithThem) =>
            Math.Max(0, Math.Min(1, Tuning.DisciplineBase + Tuning.DisciplineFromTraining * training + CultureWay.Of(cultureId).Discipline
                + (captainWithThem ? Tuning.CaptainSteadies : 0)));

        /// <summary>The discipline it takes to stand it.</summary>
        public static float Needed(Temptation temptation)
        {
            switch (temptation)
            {
                case Temptation.EnemyRunsBeforeThem: return 0.4f;
                case Temptation.ShotAtWithoutAnswer: return 0.45f;
                case Temptation.TargetLooksHelpless: return 0.5f;
                case Temptation.FriendsRunBesideThem: return 0.55f;
                case Temptation.CaptainFalls: return 0.6f;
                default: throw new ArgumentOutOfRangeException(nameof(temptation));
            }
        }

        /// <param name="mood">Drawn once per unit and battle, about -0.1 to 0.1, so that equal units don't all break at the same moment.</param>
        public static bool KeepsToPlan(float discipline, Temptation temptation, float mood = 0) => discipline + mood >= Needed(temptation);
    }
}
