using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulUnits
{
    /// <summary>One step in a unit tree: what a unit needs to become a better one.</summary>
    public sealed class TreeStep
    {
        public string From, To;
        /// <summary>0 to 1.</summary>
        public float Training;
        public int GearTier;
        public bool Horses;
        /// <summary>Only where a place can raise the noble troops.</summary>
        public bool Noble;
        /// <summary>The unit must have fought first.</summary>
        public bool Battle;
    }

    /// <summary>The steps of all units. The first trees use the game's own troops; later ones only need other steps.</summary>
    public sealed class UnitTree
    {
        private readonly Dictionary<string, List<TreeStep>> _from = new Dictionary<string, List<TreeStep>>();

        public IReadOnlyList<TreeStep> Next(string troopId) => _from.TryGetValue(troopId, out List<TreeStep> steps) ? steps : (IReadOnlyList<TreeStep>)new TreeStep[0];

        /// <summary>Adds a step, or replaces the one between the same two troops.</summary>
        public void Add(TreeStep s)
        {
            if (!_from.TryGetValue(s.From, out List<TreeStep> steps)) _from.Add(s.From, steps = new List<TreeStep>());
            steps.RemoveAll(x => x.To == s.To);
            steps.Add(s);
        }

        /// <summary>The tree the game's troops give: from each troop to those it upgrades to, by the training rules used today.</summary>
        public static UnitTree OfTroops(IEnumerable<string> troopIds, ITroops troops, Func<string, bool> needsHorse = null)
        {
            var tree = new UnitTree();
            List<string> all = troopIds.ToList();
            foreach (string from in all)
                foreach (string to in all)
                {
                    TroopInfo a = troops.Find(from), b = troops.Find(to);
                    if (a == null || b == null || !troops.Upgrades(from, to)) continue;
                    tree.Add(new TreeStep { From = from, To = to, Training = UnitRules.TrainingFor(a.Tier, b.Tier), GearTier = b.Tier, Horses = needsHorse?.Invoke(to) ?? false,
                        Battle = UnitRules.StyleOf(a.CultureId, a.Hired) == UnitStyle.Warband });
                }
            return tree;
        }

        /// <summary>What is wrong with the tree, for tests and for whoever writes one: circles, impossible training, steps downwards.</summary>
        public List<string> Faults(ITroops troops)
        {
            var wrong = new List<string>();
            foreach (TreeStep s in _from.Values.SelectMany(x => x))
            {
                TroopInfo a = troops.Find(s.From), b = troops.Find(s.To);
                if (a == null || b == null) wrong.Add($"{s.From} to {s.To}: unknown troop");
                if (!(s.Training >= 0 && s.Training <= 1)) wrong.Add($"{s.From} to {s.To}: training {s.Training}");
                var seen = new HashSet<string>();
                var open = new Stack<string>(new[] { s.To });
                while (open.Count > 0)
                {
                    string at = open.Pop();
                    if (at == s.From) { wrong.Add($"{s.From} to {s.To}: leads back to itself"); break; }
                    if (seen.Add(at)) foreach (TreeStep n in Next(at)) open.Push(n.To);
                }
            }
            return wrong;
        }
    }

    /// <summary>Arms for a promotion, with the same two questions as the contracts' IUnitArms. Gear answers them once it keeps stocks per unit; until then there are always enough.</summary>
    public interface IArms
    {
        /// <summary>How many of these men could be armed as the new troop now, 0 to men.</summary>
        int CanEquip(string unitId, string troopId, int men);
        /// <summary>Hands the arms out. False = not enough after all, and nothing is taken.</summary>
        bool TryEquip(string unitId, string troopId, int men);
    }

    public sealed class EnoughArms : IArms
    {
        public static readonly EnoughArms Always = new EnoughArms();
        public int CanEquip(string unitId, string troopId, int men) => men;
        public bool TryEquip(string unitId, string troopId, int men) => true;
    }

    /// <summary>What a party has to offer its units.</summary>
    public sealed class Means
    {
        public IArms Arms = EnoughArms.Always;
        /// <summary>Gold beyond what is kept for wages, and the price for one man. Until Gear exists the price stands for his arms.</summary>
        public int Gold = int.MaxValue, PriceEach;
        /// <summary>Horses not locked.</summary>
        public int Horses;
        /// <summary>The party stands in a place that has horses to sell or can raise nobles (ISettlementSupply); false when not known.</summary>
        public bool HorsesHere, NoblesHere;
    }

    /// <summary>What to do when there are not enough arms, horses or gold for everybody who is ready.</summary>
    public enum WhenShort
    {
        /// <summary>The whole unit waits.</summary>
        Wait,
        /// <summary>As many rise as can be fitted out, in a unit of their own.</summary>
        Some
    }

    public sealed class Advance
    {
        /// <summary>Men who can rise now; 0 = nobody yet.</summary>
        public int Men;
        /// <summary>The unit rises as it stands. Otherwise the caller lets these men step out first: <see cref="UnitStore.Split"/>, then promote the part.</summary>
        public bool Whole;
        public int Gold, Horses;
        /// <summary>What is missing, for the player.</summary>
        public readonly List<string> Missing = new List<string>();
    }

    /// <summary>
    /// Whether a unit can take a step, with every need looked at: training, battle, arms, horses, gold, place. Only works it out.
    /// The game side still uses <see cref="UnitStore.RiseOf"/>; this is what may take its place once Gear and Technology answer.
    /// </summary>
    public static class Advancement
    {
        /// <summary>Drilled, levied and hired units keep together; warbands are used to small groups going ahead.</summary>
        public static WhenShort Habit(UnitStyle style) => style == UnitStyle.Warband ? WhenShort.Some : WhenShort.Wait;

        public static Advance Look(UnitView u, UnitStyle style, TreeStep step, Means means, WhenShort whenShort)
        {
            var a = new Advance();
            if (u.TroopId != step.From) { a.Missing.Add("another troop"); return a; }
            if (u.Training < step.Training) a.Missing.Add($"training ({u.Training:0.00} of {step.Training:0.00})");
            if (step.Battle && !u.Blooded) a.Missing.Add("a battle");
            if (step.Noble && !means.NoblesHere) a.Missing.Add("a place that raises nobles");
            if (a.Missing.Count > 0) return a;

            // Who is ready: everybody, or a warband's proven men, who must be healthy.
            bool part = style == UnitStyle.Warband && u.Men > UnitRules.SmallBand;
            int ready = part ? UnitRules.Proven(u.Men) : u.Men;
            if (part && ready > u.Men - u.Wounded) { a.Missing.Add("healthy men"); return a; }

            int men = ready;
            void Limit(int most, string what)
            {
                if (most >= ready) return;
                a.Missing.Add($"{what} for {ready - Math.Max(0, most)} more");
                men = Math.Min(men, Math.Max(0, most));
            }
            Limit(means.Arms.CanEquip(u.Id, step.To, ready), "arms");
            if (step.Horses && !means.HorsesHere) Limit(means.Horses, "horses");
            if (means.PriceEach > 0) Limit(Math.Max(0, means.Gold) / means.PriceEach, "gold");
            if (men < ready)
            {
                // Those who go ahead must be healthy, since the wounded stay with the rest, and enough to stand together.
                men = Math.Min(men, u.Men - u.Wounded);
                if (whenShort == WhenShort.Wait || men < UnitRules.FewestProven) return a;
            }
            a.Men = men;
            a.Whole = men == u.Men;
            a.Gold = men * Math.Max(0, means.PriceEach);
            a.Horses = step.Horses ? Math.Min(men, means.Horses) : 0;
            return a;
        }

        /// <summary>
        /// Better arms from loot, without a new troop type (the recommended way for warbands): the gear tier the unit now fights at.
        /// tier and shareArmed are IUnitArms' answer; without one it is the troop's own tier.
        /// </summary>
        public static float GearTier(int troopTier, float? tier, float shareArmed)
        {
            if (tier == null) return troopTier;
            float share = Math.Max(0, Math.Min(1, shareArmed));
            return Math.Max(0, tier.Value * share);
        }
    }
}
