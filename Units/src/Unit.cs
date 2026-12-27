using System;
using System.Collections.Generic;

namespace OverhaulUnits
{
    /// <summary>A lasting body of men of one troop type inside a party. Only <see cref="UnitStore"/> changes it, on the main thread.</summary>
    public sealed class Unit
    {
        public int Number { get; internal set; }
        public string Name { get; internal set; }
        public string PartyId { get; internal set; }
        public string CultureId { get; internal set; }
        public string TroopId { get; internal set; }
        public int Men { get; internal set; }
        public int Wounded { get; internal set; }
        public int FullStrength { get; internal set; }
        /// <summary>0 = raw, 1 = the best trained.</summary>
        public float Training { get; internal set; }
        public int GearTier { get; internal set; }
        /// <summary>Men who left alive and may still return to this unit.</summary>
        public int Away { get; internal set; }
        /// <summary>The campaign day men last left or fell.</summary>
        public double SinceDay { get; internal set; }
        /// <summary>The troop this unit is to become, where its own can go two ways; empty when nobody has chosen.</summary>
        public string Path { get; internal set; } = "";
        /// <summary>The men have fought since any of them last rose.</summary>
        public bool Blooded { get; internal set; }
        /// <summary>The most men it has ever had. A broken warband gathers its scattered men again only up to a share of this.</summary>
        public int Peak { get; internal set; }

        public string Id => IdOf(Number);
        public int Healthy => Men - Wounded;
        public int Missing => Math.Max(0, FullStrength - Men);

        public static string IdOf(int number) => "u" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A finished, unchanging picture of a unit. Safe to read on any thread.</summary>
    public sealed class UnitView
    {
        public readonly int Number, Men, Wounded, FullStrength, GearTier;
        public readonly string Id, Name, PartyId, CultureId, TroopId, Path;
        public readonly float Training;
        public readonly bool Blooded;

        public UnitView(Unit u)
        {
            Number = u.Number; Id = u.Id; Name = u.Name; PartyId = u.PartyId; CultureId = u.CultureId; TroopId = u.TroopId;
            Men = u.Men; Wounded = u.Wounded; FullStrength = u.FullStrength; Training = u.Training; GearTier = u.GearTier;
            Path = u.Path; Blooded = u.Blooded;
        }

        /// <summary>The same picture under another id, for units that are not kept.</summary>
        internal UnitView(UnitView u, int number, string id)
        {
            Number = number; Id = id; Name = u.Name; PartyId = u.PartyId; CultureId = u.CultureId; TroopId = u.TroopId;
            Men = u.Men; Wounded = u.Wounded; FullStrength = u.FullStrength; Training = u.Training; GearTier = u.GearTier;
            Path = u.Path; Blooded = u.Blooded;
        }
    }

    /// <summary>One line of a party's roster: how many men of a troop type. Heroes are left out.</summary>
    public readonly struct RosterLine
    {
        public readonly string TroopId;
        public readonly int Men, Wounded;

        public RosterLine(string troopId, int men, int wounded = 0) { TroopId = troopId; Men = men; Wounded = wounded; }
    }

    /// <summary>What the game says a party holds right now.</summary>
    public sealed class PartyRoster
    {
        public string PartyId;
        public readonly List<RosterLine> Lines = new List<RosterLine>();
        /// <summary>The party has fought since the last reconcile, so men who are missing fell or fled.</summary>
        public bool AfterBattle;
        /// <summary>How many of those missing are dead, by troop type; the others were taken or ran. Null when that isn't known.</summary>
        public Dictionary<string, int> Dead;
        /// <summary>Units of parties with the same owner never share a name. Empty for the player's; other parties count for themselves.</summary>
        public string Owner = "";

        public PartyRoster(string partyId) { PartyId = partyId; }
    }

    /// <summary>What the store needs to know about a troop type.</summary>
    public sealed class TroopInfo
    {
        public string CultureId = "";
        public int Tier = 1;
        public bool Hired;
    }

    public interface ITroops
    {
        /// <summary>Null when the troop type is unknown.</summary>
        TroopInfo Find(string troopId);

        /// <summary>Whether <paramref name="to"/> is a direct upgrade of <paramref name="from"/>.</summary>
        bool Upgrades(string from, string to);
    }

    /// <summary>Men of one unit who are ready for a better troop type.</summary>
    public sealed class Rise
    {
        public readonly int Number, Men, Wounded;
        public readonly string From, To;
        /// <summary>The unit changes as it stands. Otherwise these men, all healthy, step out of it.</summary>
        public readonly bool Whole;

        public Rise(int number, string from, string to, int men, int wounded, bool whole)
        {
            Number = number; From = from; To = to; Men = men; Wounded = wounded; Whole = whole;
        }
    }

    /// <summary>What is known to have happened to a unit's men in a played battle.</summary>
    public struct UnitLosses
    {
        public int Killed, Routed, Wounded;
    }
}
