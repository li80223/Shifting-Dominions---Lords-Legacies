using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>A damaged piece as a smith looks at it.</summary>
    public sealed class RepairJob
    {
        public WornPiece Piece;
        public string Wearer, Name;
        /// <summary>What the piece is worth, with its modifier.</summary>
        public int Price;
        /// <summary>Armour points by spot.</summary>
        public float[] Points;
        public int Tier;
    }

    /// <summary>One piece on the bill.</summary>
    public sealed class RepairLine
    {
        public readonly RepairJob Job;
        public readonly int Cost;
        /// <summary>The smith isn't good enough: light damage stays, which the field mends.</summary>
        public readonly bool InPart;
        internal RepairLine(RepairJob job, int cost, bool inPart) { Job = job; Cost = cost; InPart = inPart; }

        public override string ToString() =>
            $"{Job.Wearer}: {Job.Name}, {RepairBill.Damage(Job.Piece, Job.Points)}: {Cost}{(InPart ? " (only in part)" : "")}";
    }

    /// <summary>What came of a click on "Have armour mended".</summary>
    public enum Settled { Done, NothingToMend, PriceChanged, TooPoor }

    /// <summary>What a smith would do for a whole party, and for how much. It only lists pieces he can improve, so nobody pays for nothing.</summary>
    public sealed class RepairBill
    {
        private static readonly string[] SpotNames = { "head", "neck", "chest", "belly", "shoulders", "arms", "legs" };
        private readonly int _smithTier;

        public readonly IReadOnlyList<RepairLine> Lines;
        public int Total => Lines.Sum(l => l.Cost);
        public bool InPart => Lines.Any(l => l.InPart);

        public RepairBill(IEnumerable<RepairJob> jobs, int smithTier)
        {
            _smithTier = smithTier;
            Lines = jobs.Select(j => new RepairLine(j, Mending.Offer(j.Piece, j.Price, j.Points, j.Tier, smithTier), Mending.Leaves(j.Tier, smithTier) > 0f)).Where(l => l.Cost > 0).ToList();
        }

        /// <summary>
        /// The player clicked. Everything is mended first and paid after, so an error in between costs him nothing. If what he saw no longer holds, nothing happens.
        /// </summary>
        /// <param name="shown">The bill he saw when he clicked; null when he saw none.</param>
        public Settled Settle(ArmourBook book, RepairBill shown, int gold, Action<int> pay)
        {
            if (Lines.Count == 0) return Settled.NothingToMend;
            if (!Same(shown)) return Settled.PriceChanged;
            int total = Total;
            if (gold < total) return Settled.TooPoor;
            foreach (RepairLine line in Lines) book.Mend(line.Job.Piece, line.Job.Tier, _smithTier);
            pay(total);
            return Settled.Done;
        }

        private bool Same(RepairBill other) =>
            other != null && other._smithTier == _smithTier && other.Lines.Count == Lines.Count
            && Lines.Zip(other.Lines, (a, b) => ReferenceEquals(a.Job.Piece, b.Job.Piece) && a.Cost == b.Cost).All(same => same);

        /// <summary>For the menu: the pieces, and whatever he should know before he pays.</summary>
        public string Tooltip(int gold)
        {
            var text = new List<string>();
            if (gold < Total) text.Add($"You can't pay for this: it costs {Total} and you have {gold}.");
            if (InPart) text.Add("This smith isn't good enough for some pieces and mends them only in part. The light damage he leaves mends by itself in the field.");
            text.AddRange(Lines.Select(l => l.ToString()));
            return string.Join("\n", text);
        }

        /// <summary>"chest ruined, arms worn". Spots the piece doesn't guard are left out.</summary>
        public static string Damage(WornPiece piece, IReadOnlyList<float> points) =>
            string.Join(", ", Enumerable.Range(0, WornPiece.Spots).Where(i => piece.Wear[i] > 0f && points[i] > 0f)
                .Select(i => SpotNames[i] + (Ruined(piece.Wear[i]) ? " ruined" : piece.Wear[i] > Tuning.FieldMendsUpTo ? " torn" : " worn")));

        public static bool Ruined(float wear) => wear >= 0.995f;

        public static string SpotName(int spot) => SpotNames[spot];
    }
}
