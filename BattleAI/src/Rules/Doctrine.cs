using System;
using System.Collections.Generic;

namespace OverhaulBattleAI.Rules
{
    /// <summary>How a unit fights when nobody tells it anything.</summary>
    public enum Habit { Hold, Charge, Evade, Shoot }

    /// <summary>What the commander can ask of a unit.</summary>
    public enum Job
    {
        /// <summary>Hold the middle, advance together.</summary>
        Line,
        /// <summary>Fix the enemy so that the hammer can fall.</summary>
        Anvil,
        /// <summary>Wait out of sight or out of reach, then strike the side or back of an enemy who is fixed.</summary>
        Hammer,
        /// <summary>Charge first and break a hole.</summary>
        Vanguard,
        /// <summary>Stay out of reach, wear them down, strike only the weak.</summary>
        Harass,
        GuardFlank, Shoot, Reserve
    }

    /// <summary>What a culture changes. The user has only spoken about steppe horsemen; the rest is a suggestion.</summary>
    public sealed class CultureWay
    {
        /// <summary>Men in a worked-out unit. The same sizes as the Units module gives its own.</summary>
        public readonly int UnitSize;
        /// <summary>Added to a unit's discipline.</summary>
        public readonly float Discipline;
        /// <summary>Light riders keep away and pick their moment instead of charging.</summary>
        public readonly bool RidersEvade;
        /// <summary>What foot soldiers do once they forget the plan.</summary>
        public readonly Habit OffPlan;

        private CultureWay(int unitSize, float discipline, bool ridersEvade, Habit offPlan)
        {
            UnitSize = unitSize; Discipline = discipline; RidersEvade = ridersEvade; OffPlan = offPlan;
        }

        private static readonly CultureWay Other = new CultureWay(25, 0, false, Habit.Hold);
        private static readonly CultureWay Bandits = new CultureWay(15, -0.1f, true, Habit.Charge);

        private static readonly Dictionary<string, CultureWay> All = new Dictionary<string, CultureWay>
        {
            ["empire"] = new CultureWay(30, 0.1f, false, Habit.Hold),
            ["vlandia"] = new CultureWay(25, 0, false, Habit.Hold),
            ["aserai"] = new CultureWay(25, 0, true, Habit.Hold),
            ["sturgia"] = new CultureWay(25, 0, false, Habit.Charge),
            ["nord"] = new CultureWay(25, 0, false, Habit.Charge),
            ["battania"] = new CultureWay(20, -0.1f, false, Habit.Charge),
            ["khuzait"] = new CultureWay(20, 0, true, Habit.Hold),
            ["looters"] = Bandits, ["deserters"] = Bandits, ["sea_raiders"] = Bandits, ["mountain_bandits"] = Bandits,
            ["forest_bandits"] = Bandits, ["desert_bandits"] = Bandits, ["steppe_bandits"] = Bandits, ["southern_pirates"] = Bandits,
        };

        public static CultureWay Of(string cultureId) => cultureId != null && All.TryGetValue(cultureId, out CultureWay way) ? way : Other;
    }

    /// <summary>The standards a unit goes by in captain mode, from what it is and where it comes from.</summary>
    public sealed class Doctrine
    {
        public readonly Habit Habit;
        /// <summary>What it does once it forgets the plan.</summary>
        public readonly Habit OffPlan;
        /// <summary>How weak an enemy must look before it attacks of its own accord: 0 = attacks anyone, 1 = only the helpless.</summary>
        public readonly float StrikesAt;
        /// <summary>The jobs it is fit for, best first. The commander may still give it another.</summary>
        public readonly IReadOnlyList<Job> Jobs;

        private Doctrine(Habit habit, Habit offPlan, float strikesAt, params Job[] jobs)
        {
            Habit = habit; OffPlan = offPlan; StrikesAt = strikesAt; Jobs = jobs;
        }

        public static Doctrine For(UnitKind kind, string cultureId)
        {
            CultureWay way = CultureWay.Of(cultureId);
            switch (kind)
            {
                case UnitKind.HeavyCavalry: return new Doctrine(Habit.Charge, Habit.Charge, 0.2f, Job.Vanguard, Job.Hammer, Job.Reserve);
                case UnitKind.HorseArchers: return new Doctrine(Habit.Evade, Habit.Evade, 0.6f, Job.Harass, Job.GuardFlank);
                case UnitKind.LightCavalry:
                    return way.RidersEvade
                        ? new Doctrine(Habit.Evade, Habit.Evade, 0.5f, Job.Harass, Job.Hammer, Job.GuardFlank)
                        : new Doctrine(Habit.Hold, Habit.Charge, 0.35f, Job.GuardFlank, Job.Hammer);
                case UnitKind.Archers: return new Doctrine(Habit.Shoot, Habit.Shoot, 0.8f, Job.Shoot);
                case UnitKind.Skirmishers: return new Doctrine(Habit.Shoot, way.OffPlan, 0.5f, Job.Shoot, Job.GuardFlank);
                case UnitKind.Spears: return new Doctrine(Habit.Hold, way.OffPlan, 0.4f, Job.Anvil, Job.GuardFlank, Job.Line);
                case UnitKind.Shock: return new Doctrine(Habit.Charge, way.OffPlan, 0.25f, Job.Line, Job.Reserve);
                case UnitKind.Line: return new Doctrine(Habit.Hold, way.OffPlan, 0.4f, Job.Line, Job.Anvil, Job.Reserve);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }

    /// <summary>How an enemy unit looks to one of ours, each from 0 to 1.</summary>
    public struct Weakness
    {
        public float TurnedAway, Busy, Loose, Shaken, Outnumbered;

        public float Sum => Tuning.WeakTurnedAway * TurnedAway + Tuning.WeakBusy * Busy + Tuning.WeakLoose * Loose
            + Tuning.WeakShaken * Shaken + Tuning.WeakOutnumbered * Outnumbered;

        /// <summary>Whether a unit of its own accord would attack an enemy who looks like this.</summary>
        public bool Tempts(Doctrine doctrine) => Sum >= doctrine.StrikesAt;
    }
}
