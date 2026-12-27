using System;
using System.Collections.Generic;

namespace OverhaulSkills.Rules
{
    /// <summary>
    /// The six weapon skills. Each lives in one of the game's own six slots, so saves, screens and learning keep working:
    /// Blades in One Handed, Blunt in Two Handed, Spears in Polearm, the rest where they were.
    /// </summary>
    public enum WeaponSkill { None, Blades, Blunt, Spears, Bow, Crossbow, Thrown }

    /// <summary>How a kind of weapon is used. Grip is no skill (the user's list has none for it), but guard, reach and perks ask for it.</summary>
    public enum Use { None, OneHand, TwoHands, Shoot, Ammunition, Throw, Shield }

    public enum ShaftHead { NoShaft, Point, Blade, Hammer }

    public static class WeaponSkills
    {
        /// <summary>The first and the last skill, for loops.</summary>
        public const int First = 1, Count = 7;

        /// <summary>The game's name for the slot a skill lives in.</summary>
        public static string Slot(WeaponSkill skill)
        {
            switch (skill)
            {
                case WeaponSkill.Blades: return "OneHanded";
                case WeaponSkill.Blunt: return "TwoHanded";
                case WeaponSkill.Spears: return "Polearm";
                case WeaponSkill.Bow: return "Bow";
                case WeaponSkill.Crossbow: return "Crossbow";
                case WeaponSkill.Thrown: return "Throwing";
                default: return null;
            }
        }

        /// <summary>
        /// The one place that says which weapon belongs to which skill. Kinds have the names of the game's weapon classes.
        /// Today = the slot the game uses, Ours = the slot we want. Axes with blunt and bladed polearms with spears: the user, 2026-12-23.
        /// A kind that isn't listed keeps whatever the game says.
        /// </summary>
        private static readonly Dictionary<string, (WeaponSkill Today, WeaponSkill Ours, Use Use)> Table = new Dictionary<string, (WeaponSkill, WeaponSkill, Use)>
        {
            ["Dagger"] = (WeaponSkill.Blades, WeaponSkill.Blades, Use.OneHand),
            ["OneHandedSword"] = (WeaponSkill.Blades, WeaponSkill.Blades, Use.OneHand),
            ["TwoHandedSword"] = (WeaponSkill.Blunt, WeaponSkill.Blades, Use.TwoHands),

            ["Mace"] = (WeaponSkill.Blades, WeaponSkill.Blunt, Use.OneHand),
            ["TwoHandedMace"] = (WeaponSkill.Blunt, WeaponSkill.Blunt, Use.TwoHands),
            ["OneHandedAxe"] = (WeaponSkill.Blades, WeaponSkill.Blunt, Use.OneHand),
            ["TwoHandedAxe"] = (WeaponSkill.Blunt, WeaponSkill.Blunt, Use.TwoHands),

            // The game has no class of its own for bladed polearms: a glaive is a two-handed polearm that can swing. See HeadOf.
            ["OneHandedPolearm"] = (WeaponSkill.Spears, WeaponSkill.Spears, Use.OneHand),
            ["TwoHandedPolearm"] = (WeaponSkill.Spears, WeaponSkill.Spears, Use.TwoHands),
            ["LowGripPolearm"] = (WeaponSkill.Spears, WeaponSkill.Spears, Use.TwoHands),

            ["Bow"] = (WeaponSkill.Bow, WeaponSkill.Bow, Use.Shoot),
            ["Arrow"] = (WeaponSkill.Bow, WeaponSkill.Bow, Use.Ammunition),
            ["Crossbow"] = (WeaponSkill.Crossbow, WeaponSkill.Crossbow, Use.Shoot),
            ["Bolt"] = (WeaponSkill.Crossbow, WeaponSkill.Crossbow, Use.Ammunition),

            ["Javelin"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Throw),
            ["ThrowingAxe"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Throw),
            ["ThrowingKnife"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Throw),
            ["Sling"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Shoot),
            ["SlingStone"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Ammunition),
            ["Stone"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Throw),
            ["Boulder"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Throw),
            ["BallistaBoulder"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Ammunition),
            ["BallistaStone"] = (WeaponSkill.Thrown, WeaponSkill.Thrown, Use.Ammunition),

            // A shield has no skill of its own. In a fight the weapon in the other hand counts; where the game knows only the shield, this does.
            ["SmallShield"] = (WeaponSkill.Blades, WeaponSkill.Blades, Use.Shield),
            ["LargeShield"] = (WeaponSkill.Blades, WeaponSkill.Blades, Use.Shield),
        };

        public static IEnumerable<string> Kinds => Table.Keys;

        /// <summary>How a weapon of this kind is used; None for a kind we don't know.</summary>
        public static Use UseOf(string kind) => Table.TryGetValue(kind ?? "", out var row) ? row.Use : Use.None;

        public static bool IsShield(string kind) => UseOf(kind) == Use.Shield;

        /// <summary>Struck or stabbed with, in one hand or two.</summary>
        public static bool IsMelee(string kind) { Use use = UseOf(kind); return use == Use.OneHand || use == Use.TwoHands; }

        /// <summary>The slot the game uses for this kind today; None when the game gives it no skill.</summary>
        public static WeaponSkill Today(string kind) => Table.TryGetValue(kind ?? "", out var row) ? row.Today : WeaponSkill.None;

        /// <summary>The skill we give this kind; None means: leave it to the game.</summary>
        public static WeaponSkill Ours(string kind) => Table.TryGetValue(kind ?? "", out var row) ? row.Ours : WeaponSkill.None;

        /// <summary>
        /// The skill a man guards and strikes with when he holds these two, each by the use in hand. A shield follows the weapon beside it,
        /// and with two weapons the main hand counts. The game reads One Handed for everyone with a two-handed-slot weapon and a shield;
        /// under our list that would be wrong for a mace.
        /// </summary>
        public static WeaponSkill InHand(string weapon, string offHand)
        {
            WeaponSkill main = Held(weapon), off = Held(offHand);
            return main != WeaponSkill.None ? main : off != WeaponSkill.None ? off : IsShield(weapon) || IsShield(offHand) ? WeaponSkill.Blades : WeaponSkill.None;
        }

        private static WeaponSkill Held(string kind) => IsShield(kind) ? WeaponSkill.None : Ours(kind);

        /// <summary>
        /// The skill an item belongs to when nobody holds it (shops, spares, loot): its first use that has one, in the game's order. So a
        /// javelin is thrown, though it can stab, and a bastard sword is blades both ways. A shield alone is None: any skill can use it.
        /// </summary>
        public static WeaponSkill OfItem(IEnumerable<string> uses)
        {
            if (uses != null) foreach (string kind in uses) if (Held(kind) != WeaponSkill.None) return Held(kind);
            return WeaponSkill.None;
        }

        /// <summary>Every skill an item can call on. Two for a throwing axe or knife and a javelin, one for nearly all others.</summary>
        public static IReadOnlyList<WeaponSkill> AllOf(IEnumerable<string> uses)
        {
            var all = new List<WeaponSkill>();
            if (uses != null) foreach (string kind in uses) if (Held(kind) != WeaponSkill.None && !all.Contains(Held(kind))) all.Add(Held(kind));
            return all;
        }

        /// <summary>
        /// What sits on a shaft, from what its swing does. It changes no skill, all of them are spears; it is for texts and for perks that ask
        /// for a swing. The kind of damage always stays the weapon's own: an axe cuts, though it is learned with the maces.
        /// </summary>
        public static ShaftHead HeadOf(string kind, bool swings, bool swingCuts) =>
            !IsMelee(kind) || Ours(kind) != WeaponSkill.Spears ? ShaftHead.NoShaft : !swings ? ShaftHead.Point : swingCuts ? ShaftHead.Blade : ShaftHead.Hammer;

        /// <summary>A skill as others read it: 0 to 1, where 1 is skill 300. The same scale for all six.</summary>
        public static float Level(float skill) => Math.Max(0f, Math.Min(1f, skill / Tuning.FullSkill));
    }

    /// <summary>A man's six weapon skills, 0 to about 330. Read and written by skill.</summary>
    public sealed class SkillSet
    {
        private readonly int[] _values = new int[WeaponSkills.Count];

        public SkillSet() { }

        public SkillSet(int first, int second, int polearm, int bow = 0, int crossbow = 0, int thrown = 0)
        {
            _values[1] = first; _values[2] = second; _values[3] = polearm; _values[4] = bow; _values[5] = crossbow; _values[6] = thrown;
        }

        public SkillSet(SkillSet from) => Array.Copy(from._values, _values, _values.Length);

        public int this[WeaponSkill skill]
        {
            get => _values[(int)skill];
            set { if (skill != WeaponSkill.None) _values[(int)skill] = value; }
        }

        public bool Same(SkillSet other)
        {
            for (int i = 0; i < _values.Length; i++) if (_values[i] != other._values[i]) return false;
            return true;
        }

        public override string ToString() => string.Join(" ", _values);
    }
}
