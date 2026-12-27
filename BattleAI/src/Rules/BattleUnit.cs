using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    public enum UnitKind { Line, Spears, Shock, Skirmishers, Archers, LightCavalry, HeavyCavalry, HorseArchers }

    /// <summary>What we need to know about one soldier when he appears.</summary>
    public sealed class Soldier
    {
        public int Agent;
        public string PartyId, TroopId, CultureId;
        public int Tier;
        /// <summary>The player, companions and lords: captains, or on their own, but never part of a worked-out unit.</summary>
        public bool Hero;
        public bool Mounted, Shield, Polearm, Throwing;
        /// <summary>Carries a bow or crossbow.</summary>
        public bool Shoots;
        /// <summary>0 = none, 1 = the best in the game.</summary>
        public float Armour;

        public UnitKind Kind =>
            Mounted ? Shoots ? UnitKind.HorseArchers : Armour >= Tuning.HeavyArmour ? UnitKind.HeavyCavalry : UnitKind.LightCavalry
            : Shoots ? UnitKind.Archers
            : Shield ? UnitKind.Line
            : Throwing ? UnitKind.Skirmishers
            : Polearm ? UnitKind.Spears
            : UnitKind.Shock;
    }

    /// <summary>What the men of a unit carry, each as a share from 0 to 1.</summary>
    public struct Outfit
    {
        public float Shields, Polearms, Missiles;
        /// <summary>The average man's, 1 = the best in the game.</summary>
        public float Armour;

        public static Outfit Of(IReadOnlyCollection<Soldier> men) => men.Count == 0 ? default : new Outfit
        {
            Shields = men.Count(s => s.Shield) / (float)men.Count,
            Polearms = men.Count(s => s.Polearm) / (float)men.Count,
            Missiles = men.Count(s => s.Shoots || s.Throwing) / (float)men.Count,
            Armour = men.Average(s => s.Armour)
        };
    }

    /// <summary>A unit as the battle sees it: from the Units module when that knows the men, otherwise worked out from the soldiers.</summary>
    public sealed class BattleUnit
    {
        /// <summary>Id in the Units module; null for a worked-out unit, which only exists in this battle.</summary>
        public string LastingId;
        public string PartyId, TroopId, CultureId;
        public UnitKind Kind;
        /// <summary>0 = raw, 1 = the best trained.</summary>
        public float Training;
        public Outfit Outfit;
        public readonly List<int> Agents = new List<int>();

        /// <summary>Training of men we know nothing about but their tier.</summary>
        public static float TrainingOf(int tier) => Math.Max(0, Math.Min(1, Tuning.TrainingBase + Tuning.TrainingPerTier * tier));

        /// <summary>
        /// Units for soldiers nobody has units for: enemies, allies and everyone in a custom battle. Men of one party and troop type stand
        /// together, in as many equal units as come closest to their culture's size. The same soldiers in the same order give the same units.
        /// </summary>
        public static List<BattleUnit> WorkOut(IEnumerable<Soldier> soldiers)
        {
            var units = new List<BattleUnit>();
            foreach (var same in soldiers.Where(s => !s.Hero).GroupBy(s => (s.PartyId, s.TroopId)))
            {
                List<Soldier> men = same.ToList();
                Soldier first = men[0];
                int count = Math.Max(1, (int)Math.Round(men.Count / (double)CultureWay.Of(first.CultureId).UnitSize, MidpointRounding.AwayFromZero));
                // One troop type can carry different sets of gear, so the most common kind speaks for all its units.
                UnitKind kind = men.GroupBy(s => s.Kind).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
                for (int i = 0; i < count; i++)
                {
                    var unit = new BattleUnit { PartyId = first.PartyId, TroopId = first.TroopId, CultureId = first.CultureId, Kind = kind, Training = TrainingOf(first.Tier) };
                    int from = i * men.Count / count;
                    List<Soldier> own = men.GetRange(from, (i + 1) * men.Count / count - from);
                    unit.Agents.AddRange(own.Select(s => s.Agent));
                    unit.Outfit = Outfit.Of(own);
                    units.Add(unit);
                }
            }
            return units;
        }
    }
}
