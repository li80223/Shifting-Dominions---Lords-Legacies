using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    public enum BattleType { Field, Siege, Raid, Sea }

    /// <summary>OPTIONAL and off: which battles are ours. For all others the game's own rules answer.</summary>
    public static class Scope
    {
        public static bool Ours(BattleType type) => type == BattleType.Field || type == BattleType.Siege && Tuning.OwnSieges
            || type == BattleType.Raid && Tuning.OwnRaids || type == BattleType.Sea && Tuning.OwnSeaBattles;
    }

    /// <summary>
    /// OPTIONAL. An assault: first on the walls, where ladders, ram, towers and breaches decide how many can fight, then in the streets.
    /// The defenders can't run; the attackers may give up and aren't pursued.
    /// </summary>
    public sealed class SiegeAssault : ISpecialBattle
    {
        private readonly int _level, _towers, _breaches, _engines; private readonly bool _ram;
        private double _start = -1;
        public bool InTheStreets { get; private set; }

        /// <param name="wallLevel">1 to 3.</param>
        /// <param name="engines">The attackers' catapults and the like.</param>
        public SiegeAssault(int wallLevel, bool ram = false, int towers = 0, int breaches = 0, int engines = 0)
        {
            _level = Math.Max(1, Math.Min(3, wallLevel)); _ram = ram; _towers = Most(towers); _breaches = Most(breaches); _engines = Most(engines);
        }

        private static int Most(int n) => Math.Max(0, Math.Min(10, n));

        public void Prepare(Situation at, Side defender, Side attacker)
        {
            at.Charge = false; at.Defender.OnFoot = at.Attacker.OnFoot = true;
            if (_start < 0) _start = defender.Men;
            if (_start > 0 && defender.Men <= _start * (1 - Math.Max(0.05, Tuning.WallHeld - _breaches * Tuning.BreachHurries))) InTheStreets = true;
            if (InTheStreets)
            {
                at.Ground = Ground.Village; at.Defender.HandMost = at.Attacker.HandMost = Tuning.StreetMen; at.Defender.Hand = Tuning.AtHome;
                return;
            }
            at.Ground = Ground.Open;
            double ladders = Tuning.LadderMen, gate = _ram ? Tuning.GateMen : 0, towers = _towers * Tuning.TowerMen, holes = _breaches * Tuning.BreachMen, ways = ladders + gate + towers + holes;
            at.Attacker.HandMost = ways;
            // Defenders can bring as many to each spot, and stand better.
            at.Defender.HandMost = ways;
            at.Attacker.Hand = (float)((ladders * Tuning.OnLadder + towers * Tuning.OffTower + (gate + holes) * Tuning.InBreach) / ways);
            at.Defender.Hand = 1f + Tuning.WallLevelHelps * _level;
            at.Defender.Cover = Math.Max(Tuning.LeastWallCover, Tuning.WallCover - _engines * Tuning.EngineOpens); at.Attacker.Cover = Tuning.ShelterCover;
        }

        public void After(Situation at, Side defender, Side attacker, out double defenderLost, out double attackerLost) => defenderLost = attackerLost = 0;
        public bool CanRun(Who who) => who == Who.Attacker;
        public int Pursuit => 0;
    }

    /// <summary>OPTIONAL. Raiders against a village's militia. What they carry off is Technology's.</summary>
    public sealed class VillageRaid : ISpecialBattle
    {
        public void Prepare(Situation at, Side defender, Side attacker) { at.Ground = Ground.Village; at.Defender.Hand = at.Defender.Shots = Tuning.VillageHelps; }
        public void After(Situation at, Side defender, Side attacker, out double defenderLost, out double attackerLost) => defenderLost = attackerLost = 0;
        public bool CanRun(Who who) => true;
        public int Pursuit => 1;

        /// <summary>Whether the villagers fight at all, or let the raiders have it.</summary>
        public static bool Resists(Side militia, Side raiders, IBlows blows) => militia != null && militia.Men > 0 && Strength.Chance(militia, raiders, blows, Ground.Village) >= Tuning.ResistsFrom;
    }

    public sealed class ShipState
    {
        /// <summary>1 light, 2 medium, 3 heavy.</summary>
        public int Size = 2;
        public int Crew = 30, Engines;
        public bool Ram;
        /// <summary>1 = whole, 0 = sunk.</summary>
        public double Hull = 1;
    }

    /// <summary>
    /// OPTIONAL. Ships shoot while they close, ram once, then lie side by side; the rail decides how many can fight. A sunken ship
    /// takes part of its men with it. Averages only: hulls break evenly, one ship after the other.
    /// </summary>
    public sealed class SeaBattle : ISpecialBattle
    {
        private readonly List<ShipState> _defender, _attacker;

        /// <summary>Copies the ships. A side without any is given one plain ship, so that its men aren't nowhere.</summary>
        public SeaBattle(IEnumerable<ShipState> defender, IEnumerable<ShipState> attacker) { _defender = Fleet(defender); _attacker = Fleet(attacker); }

        private static List<ShipState> Fleet(IEnumerable<ShipState> ships)
        {
            var fleet = new List<ShipState>();
            if (ships != null)
                foreach (ShipState s in ships)
                    if (s != null && s.Hull > 0 && s.Crew > 0) fleet.Add(new ShipState { Size = Math.Max(1, Math.Min(3, s.Size)), Crew = s.Crew, Engines = Math.Max(0, s.Engines), Ram = s.Ram, Hull = Math.Min(1, s.Hull) });
            if (fleet.Count == 0) fleet.Add(new ShipState());
            return fleet;
        }

        public int Afloat(Who who) => (who == Who.Attacker ? _attacker : _defender).Count;

        public void Prepare(Situation at, Side defender, Side attacker)
        {
            at.Ground = Ground.Open; at.Charge = false; at.Defender.OnFoot = at.Attacker.OnFoot = true; at.Defender.Cover = at.Attacker.Cover = Tuning.ShipCover;
            if (at.Stage != Stage.Pursuit && at.Round < Tuning.ClosingRounds) { at.Stage = Stage.Skirmish; return; }
            // Ships pair off; each pair meets along the rail of the smaller one.
            double rail = 0;
            for (int i = 0; i < Math.Min(_defender.Count, _attacker.Count); i++) rail += Tuning.RailMen * Math.Min(_defender[i].Size, _attacker[i].Size);
            at.Defender.HandMost = Math.Min(rail, Room(_defender)); at.Attacker.HandMost = Math.Min(rail, Room(_attacker));
        }

        private static double Room(List<ShipState> fleet) { double n = 0; foreach (ShipState s in fleet) n += s.Crew; return n; }

        public void After(Situation at, Side defender, Side attacker, out double defenderLost, out double attackerLost)
        {
            bool ramming = at.Round == Tuning.ClosingRounds - 1;
            double onA = at.Fleeing == Who.Defender ? 0 : Force(_defender, ramming), onD = at.Fleeing == Who.Attacker ? 0 : Force(_attacker, ramming);
            defenderLost = Break(_defender, onD); attackerLost = Break(_attacker, onA);
        }

        private static double Force(List<ShipState> fleet, bool ramming)
        {
            double force = 0; foreach (ShipState s in fleet) force += s.Engines * Tuning.EngineBreaks + (ramming && s.Ram ? Tuning.RamBreaks * s.Size / 2 : 0);
            return force;
        }

        /// <returns>The share of the side's men lost with the ships that sank. The last ship stays afloat: its men decide the battle.</returns>
        private static double Break(List<ShipState> fleet, double force)
        {
            double lost = 0, room = Room(fleet);
            while (force > 0 && fleet.Count > 1)
            {
                ShipState worst = fleet[0]; foreach (ShipState s in fleet) if (s.Hull * s.Size < worst.Hull * worst.Size) worst = s;
                double left = worst.Hull * worst.Size / 2;
                if (force < left) { worst.Hull -= force * 2 / worst.Size; break; }
                force -= left; fleet.Remove(worst); lost += worst.Crew / room * Tuning.Drowned;
            }
            return lost;
        }

        public bool CanRun(Who who) => true;
        public int Pursuit => 1;
    }
}
