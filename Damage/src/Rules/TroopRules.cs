using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulDamage.Rules
{
    /// <summary>One set of equipment a troop can come with: the hits he deals with it and the armour he wears.</summary>
    public sealed class TroopKit
    {
        /// <summary>Hits with full force; Part and Toughness are filled in when they land. One that is listed twice is dealt twice as often.</summary>
        public readonly List<Strike> Hand = new List<Strike>(), Shots = new List<Strike>();
        /// <summary>By BodyPart, outermost piece first.</summary>
        public readonly List<ArmourPiece>[] Armour = Enumerable.Range(0, 7).Select(_ => new List<ArmourPiece>(3)).ToArray();
        public float Toughness = 1f;
    }

    public struct TroopFigures
    {
        /// <summary>Hits until a man is out for any reason; infinite when he never is. Spread: standard deviation / mean.</summary>
        public float ToFell, Spread;
        /// <summary>Always 0 since 0.20.1: blows add up until a man goes down, so no fixed chance per hit describes a knock-out. It is in ToFell.</summary>
        public float KnockOut;
        /// <summary>Share of all who fall that live for certain: knocked out, fainted, or felled by a blunt blow.</summary>
        public float Spared;
    }

    /// <summary>One troop against another, for battles nobody plays: strikes man after man by the ordinary rules until he is out.</summary>
    public static class TroopRules
    {
        private static readonly (BodyPart part, float share)[] Aim =
            { (BodyPart.Head, 0.15f), (BodyPart.Neck, 0.03f), (BodyPart.Chest, 0.27f), (BodyPart.Abdomen, 0.15f), (BodyPart.Shoulders, 0.13f), (BodyPart.Arms, 0.14f), (BodyPart.Legs, 0.13f) };

        /// <summary>How often a hit lands on this part.</summary>
        internal static float ShareOf(BodyPart part)
        {
            for (int i = 0; i < Aim.Length; i++) if (Aim[i].part == part) return Aim[i].share;
            return 0f;
        }

        private static BodyPart Pick(float r)
        {
            foreach (var (part, share) in Aim) if ((r -= share) < 0f) return part;
            return BodyPart.Chest;
        }

        /// <summary>The same kits always give the same figures. False when the striker has no such weapon.</summary>
        public static bool TryMeasure(IReadOnlyList<TroopKit> strikers, IReadOnlyList<TroopKit> struck, bool shot, out TroopFigures figures)
        {
            figures = default;
            List<List<Strike>> arms = strikers.Select(k => shot ? k.Shots : k.Hand).Where(s => s.Count > 0).ToList();
            if (arms.Count == 0 || struck.Count == 0) return false;
            // At most one new defender index is reached for each full round of attacker kits.
            // Clone each reached kit on demand, so unused kits in a large list cost nothing.
            int kitsUsed = Math.Min(struck.Count, Tuning.TroopTrials <= 0 ? 0 : 1 + (Tuning.TroopTrials - 1) / arms.Count);
            var armourByKit = new List<ArmourPiece>[kitsUsed][];
            var random = new Random(5);
            Func<float> roll = () => (float)random.NextDouble();
            var hitResult = new HitResult(true);
            var body = new BodyState();
            int hits = 0, fallen = 0, spared = 0;
            double squares = 0;
            for (int i = 0; i < Tuning.TroopTrials; i++)
            {
                // Every pairing of kits comes up equally often.
                List<Strike> with = arms[i % arms.Count];
                int kit = i / arms.Count % struck.Count;
                TroopKit worn = struck[kit];
                List<ArmourPiece>[] armour = armourByKit[kit];
                if (armour == null) armour = armourByKit[kit] = worn.Armour.Select(part => part.Select(piece => piece.AsNew()).ToList()).ToArray();
                foreach (List<ArmourPiece> part in armour)
                    foreach (ArmourPiece piece in part) piece.Wear = 0f;
                body.ResetForTroopTrial();
                float health = 100f;
                int n = 0;
                bool fainted = false, blunt = false;
                while (n < Tuning.TroopMostHits && health >= 1f && body.Phase != Phase.Unconscious)
                {
                    n++;
                    Strike strike = with[(int)(roll() * with.Count)];
                    strike.Part = Pick(roll());
                    strike.Toughness = worn.Toughness;
                    strike.EnergyJ *= 0.5f + 0.5f * roll();
                    strike.Shaken = body.Shaken;
                    HitResult hit = HitRules.Resolve(strike, armour[(int)strike.Part], 1f, roll, hitResult);
                    HitRules.Commit(hit);
                    body.Hit(hit, hit.Damage, hit.KnockDownPower >= 1f, hit.KnockDownSeconds);
                    health -= hit.Damage;
                    if (health < 1f) { blunt = hit.Kind == DamageKind.Blunt; break; }
                    // Long waits in bigger steps: bleeding changes slowly.
                    float step = Math.Max(0.2f, (shot ? Tuning.TroopShotEvery : Tuning.TroopHitEvery) / 16f);
                    for (float t = 0f; body.Phase != Phase.Unconscious && t < (shot ? Tuning.TroopShotEvery : body.IsHelpless ? Tuning.TroopHitEveryDown : Tuning.TroopHitEvery); t += step)
                    {
                        health -= body.Pass(step);
                        if (health < 1f) fainted = body.Collapse();
                    }
                }
                hits += n;
                squares += (double)n * n;
                if (health >= 1f && body.Phase != Phase.Unconscious) continue;
                fallen++;
                if (health >= 1f || fainted || blunt) spared++;
            }
            if (fallen == 0) { figures.ToFell = float.PositiveInfinity; return true; }
            figures.Spared = (float)spared / fallen;
            // Hits per man who fell: right also when some outlast the count.
            figures.ToFell = Math.Max(1f, (float)hits / fallen);
            double mean = (double)hits / Tuning.TroopTrials;
            // Many who outlast the count make it look too even.
            figures.Spread = Tuning.TroopTrials - fallen > Tuning.TroopTrials / 50 ? 1f : (float)(Math.Sqrt(Math.Max(0.0, squares / Tuning.TroopTrials - mean * mean)) / mean);
            return true;
        }
    }
}
