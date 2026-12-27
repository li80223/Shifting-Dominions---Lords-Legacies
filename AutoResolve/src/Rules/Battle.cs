using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    public enum Arm { Foot, Shooter, Horse, HorseShooter }
    public enum Ground { Open, Forest, Crossing, Village }
    /// <summary>Pursuit: one side flees and no longer strikes; the game decides that.</summary>
    public enum Stage { Skirmish, Main, Pursuit }
    public enum Who { Nobody, Defender, Attacker }

    /// <summary>What the model needs to know about a troop type. Worked out once from its equipment and skills, then kept.</summary>
    public sealed class Troop
    {
        public string Id;
        public Arm Arm;
        public bool Shield;
        /// <summary>Carries a spear or another long weapon that stops horses.</summary>
        public bool Spear;
        /// <summary>The game's tier, 0 to 6. Only for guesses where nothing better is known: training, and who survives.</summary>
        public int Tier;
        /// <summary>In the game's own points, averaged over the body. Only for <see cref="PlainBlows"/>.</summary>
        public float Armour, HandDamage, ShotDamage;
        /// <summary>Share of its hand blows that are blunt, and that pierce; the others cut. Only for <see cref="PlainBlows"/>.</summary>
        public float Blunt, Pierce;
    }

    /// <summary>A unit, or, where a party has no lasting units, everyone of one troop type in it.</summary>
    public sealed class Group
    {
        public string Id, PartyId;
        public Troop Troop;
        public double Men;
        /// <summary>0 = raw, 1 = the best trained.</summary>
        public float Training;
        /// <summary>Wounds so far in this battle: the share of the men in front at each level of harm. Null while nobody is hurt.</summary>
        public double[] Wounds;
    }

    public sealed class Side
    {
        public Who Who;
        public readonly List<Group> Groups = new List<Group>();
        /// <summary>The game's party morale, 0 to 100.</summary>
        public float Morale = 50f;
        /// <summary>The leaders' tactics and perks, as the game works them out; 1 = none.</summary>
        public float Advantage = 1f;
        /// <summary>What its surgeon adds to the men's chance to live, as in the game's own rule; 0 = none.</summary>
        public float Surgeon;

        public double Men { get { double n = 0; foreach (Group g in Groups) n += g.Men; return n; } }
    }

    /// <summary>What the place or the kind of battle does to one side. The defaults change nothing.</summary>
    public sealed class Terms
    {
        /// <summary>At most this many of the side can fight hand to hand at once: a gate, a ladder, a ship's rail.</summary>
        public double HandMost = double.PositiveInfinity;
        /// <summary>How well its men fight by hand, and shoot.</summary>
        public float Hand = 1f, Shots = 1f;
        /// <summary>Share of the enemy's shots that never reach it: walls, trees, bulwarks.</summary>
        public float Cover;
        /// <summary>Horsemen fight on foot here.</summary>
        public bool OnFoot;
    }

    /// <summary>What the Map module would tell us. The defaults describe an ordinary battle.</summary>
    public sealed class Situation
    {
        public Ground Ground = Ground.Open;
        public Stage Stage = Stage.Main;
        /// <summary>Who was caught unprepared, and for how many rounds from the start. As they stand, no surprise.</summary>
        public Who Surprised = Who.Nobody;
        public int SurpriseRounds;
        /// <summary>Share of each side's men who are ready to fight in this round; see <see cref="BattleRules.ReadyIn"/>.</summary>
        public float DefenderReady = 1f, AttackerReady = 1f;
        public Who Fleeing = Who.Nobody;
        public int Round;
        /// <summary>The horsemen's first charge is on.</summary>
        public bool Charge;
        public Terms Defender = new Terms(), Attacker = new Terms();

        public Terms Of(Who who) => who == Who.Attacker ? Attacker : Defender;
    }

    /// <summary>How one troop's hits work on another, armour included. A hit that a guard stopped doesn't count.</summary>
    public readonly struct Blows
    {
        /// <summary>Hits it takes on average until a man is out of the fight, for any reason. Where KnockOut is above 0: until his wounds put him out.</summary>
        public readonly float ToFell;
        /// <summary>
        /// How much ToFell differs from man to man (standard deviation / mean). High where most hits do nothing and a few do a lot,
        /// as against plate. It decides how early the first men fall, and so what a victory costs.
        /// </summary>
        public readonly float Spread;
        /// <summary>Chance that one hit ends in a knock-out, on top of ToFell; such men always survive. Only Damage up to 0.20.0 gives one. 0 from 0.20.1 on and in our fallback: ToFell has it all.</summary>
        public readonly float KnockOut;
        /// <summary>Share of all who fall that survive for certain: knocked out, fainted, or felled by a blunt blow. Where KnockOut is above 0: only of those felled by their wounds.</summary>
        public readonly float Spared;

        public Blows(float toFell, float spread, float knockOut, float spared) { ToFell = Math.Max(1f, toFell); Spread = spread; KnockOut = knockOut; Spared = spared; }

        /// <summary>Hits that would fell a man if every hit did the same: ToFell with all its luck taken out.</summary>
        public float Telling => 1f / (1f / ToFell + Spread * Spread);
    }

    /// <summary>
    /// The one place where armour, weapons and wounds come in. It must answer with the rules that played battles use:
    /// Damage's when that module is there, the game's when it isn't.
    /// </summary>
    public interface IBlows
    {
        Blows Of(Troop striker, Troop struck, bool shot);
    }

    /// <summary>
    /// What we fall back on without the Damage module: the game's own armour rule, by kind of weapon. Where a troop uses several kinds,
    /// their average, and a wider spread.
    /// </summary>
    public sealed class PlainBlows : IBlows
    {
        public Blows Of(Troop striker, Troop struck, bool shot)
        {
            if (shot) return From(Through(striker.ShotDamage, struck.Armour, 1), 0f, 0f);
            float blunt = striker.Blunt, pierce = striker.Pierce, cut = Math.Max(0f, 1f - blunt - pierce);
            float c = Through(striker.HandDamage, struck.Armour, 0), p = Through(striker.HandDamage, struck.Armour, 1), b = Through(striker.HandDamage, struck.Armour, 2);
            float mean = cut * c + pierce * p + blunt * b;
            if (mean <= 0f) return From(0f, 0f, 0f);
            float squares = cut * c * c + pierce * p * p + blunt * b * b;
            return From(mean, Math.Max(0f, squares / (mean * mean) - 1f), blunt * b / mean);
        }

        /// <summary>Damage that gets through armour; kind 0 cuts, 1 pierces, 2 is blunt.</summary>
        public static float Through(float damage, float armour, int kind)
        {
            float softened = damage * Tuning.ArmourHalf / (Tuning.ArmourHalf + armour), always = Tuning.AlwaysThrough[kind];
            return softened * always + Math.Max(0f, softened - armour * Tuning.TakenPerPoint[kind]) * (1f - always);
        }

        private static Blows From(float damage, float mixed, float spared) => new Blows(damage <= 0f ? float.PositiveInfinity : Tuning.Health / damage,
            (float)Math.Sqrt(Tuning.PlainSpread * Tuning.PlainSpread + mixed), 0f, spared);
    }

    /// <summary>
    /// What one side did to the other in a round: men felled, by striking group (row) and struck group (column), and how many of
    /// them survive for certain. Whether the others live is for the game's healing rules to say.
    /// </summary>
    public sealed class Exchange
    {
        public readonly double[,] Felled, Spared;
        /// <summary>Each struck group's <see cref="Group.Wounds"/> after the round.</summary>
        public readonly double[][] Wounds;

        public Exchange(int strikers, int struck)
        {
            Felled = new double[strikers, struck]; Spared = new double[strikers, struck]; Wounds = new double[struck][];
        }

        public double LossesOf(int struck) => Column(Felled, struck);
        public double SparedOf(int struck) => Column(Spared, struck);

        private static double Column(double[,] m, int c)
        {
            double sum = 0;
            for (int r = 0; r < m.GetLength(0); r++) sum += m[r, c];
            return sum;
        }
    }
}
