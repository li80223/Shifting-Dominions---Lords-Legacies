using System;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>
    /// The arrows or bolts of one unit, as numbers by kind. In a battle each man starts with a share of them and what is shot is gone,
    /// apart from what is gathered on the field afterwards.
    /// </summary>
    public sealed class ArrowStock
    {
        private static readonly int Kinds = Enum.GetValues(typeof(ArrowKind)).Length;
        private readonly int[] _count = new int[Kinds];

        public int this[ArrowKind kind] => _count[(int)kind];
        public int Total => _count.Sum();

        public void Add(ArrowKind kind, int count) => _count[(int)kind] += Math.Max(0, count);

        /// <summary>Takes up to so many; returns how many there really were.</summary>
        public int Take(ArrowKind kind, int count)
        {
            int taken = Math.Max(0, Math.Min(count, _count[(int)kind]));
            _count[(int)kind] -= taken;
            return taken;
        }

        /// <summary>How many each man starts the battle with: his quivers full, or an even share of what there is.</summary>
        public int PerMan(int archers, int quiver) => archers <= 0 ? 0 : Math.Max(0, Math.Min(quiver, Total / archers));

        /// <summary>The arrows a man reaches for. Points against mail and better, broad heads against the rest, plain ones before the wrong kind, fire only on request.</summary>
        public ArrowKind? Best(bool armoured)
        {
            foreach (ArrowKind kind in armoured ? AgainstArmour : AgainstFlesh) if (this[kind] > 0) return kind;
            return null;
        }

        private static readonly ArrowKind[] AgainstArmour = { ArrowKind.Bodkin, ArrowKind.Plain, ArrowKind.Broadhead, ArrowKind.Fire };
        private static readonly ArrowKind[] AgainstFlesh = { ArrowKind.Broadhead, ArrowKind.Plain, ArrowKind.Bodkin, ArrowKind.Fire };

        /// <summary>
        /// What comes back after a battle, of one kind. Whoever holds the field looks for his own arrows and finds some of the enemy's;
        /// those that hit something break more often. The loser gets nothing.
        /// </summary>
        public static int Gathered(ArrowKind kind, int shot, float shareThatHit, bool holdsTheField)
        {
            if (!holdsTheField || shot <= 0 || kind == ArrowKind.Fire) return 0;
            float hit = PieceStats.Clamp(shareThatHit, 0f, 1f);
            return (int)(shot * (hit * Tuning.GatherHit + (1f - hit) * Tuning.GatherMissed) + 0.0001f);
        }

        /// <summary>How many battles of steady shooting the stock is good for, each man emptying his quiver.</summary>
        public float Battles(int archers, int quiver) => archers <= 0 || quiver <= 0 ? float.PositiveInfinity : (float)Total / (archers * quiver);
    }
}
