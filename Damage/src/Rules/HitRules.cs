using System;
using System.Collections.Generic;

namespace OverhaulDamage.Rules
{
    /// <summary>Works out what a hit does. Changes nothing: Commit applies the armour's wear, BodyState the injuries.</summary>
    public static class HitRules
    {
        /// <param name="armour">Outermost piece first.</param>
        /// <param name="armourStrength">1 normally; less when the attacker's perks weaken armour, more when the victim's strengthen it.</param>
        /// <param name="roll">Random numbers from 0 to 1.</param>
        /// <param name="into">A result to use again, made for that; the answer is the same object. Null: a new one.</param>
        public static HitResult Resolve(in Strike strike, IReadOnlyList<ArmourPiece> armour, float armourStrength, Func<float> roll, HitResult into = null)
        {
            HitResult result = into ?? new HitResult();
            if (into != null) result.Clear();
            result.Part = strike.Part; result.Kind = strike.Kind;
            if (strike.Defence == Defence.Blocked || strike.Defence == Defence.Parried || strike.EnergyJ <= 0f) return result;

            result.EnergyJ = strike.EnergyJ; result.MassKg = strike.MassKg;
            // A guard that was overpowered has already taken its share: see ShareThroughGuard.
            float energy = strike.EnergyJ;
            // Heavy and fast: mass decides how much of the energy arrives as a blow, speed how much energy there is.
            float blow = energy * strike.MassKg / (strike.MassKg + Tuning.BodyKg) * Tuning.BlowShare[(int)strike.Kind];
            // A cramped hammer has no edge to lose, so it loses force; and so does the weight behind an edge.
            if (strike.Kind == DamageKind.Blunt || !strike.Thrust) blow *= 1f - strike.AngleLoss;
            float edge = 0f;
            if (strike.Kind != DamageKind.Blunt)
                edge = energy * strike.Sharpness * (1f - Tuning.WorstAngleLoss * roll() * (1f - 0.5f * strike.Skill)) * (1f - strike.AngleLoss);

            bool heavyEdge = strike.Kind == DamageKind.Cut && strike.MassKg >= Tuning.HeavyEdgeFromKg, metMetal = false;
            int count = armour?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                ArmourPiece piece = armour[i];
                if (!Counts(piece)) continue;
                float met = blow;
                // Even beside a gap the body wears the whole piece, so it always spreads the blow.
                blow *= 1f - piece.Absorb(armourStrength);
                bool metal = heavyEdge && piece.Material >= ArmourMaterial.Mail;
                if (metal && !metMetal) { blow *= Tuning.HeavyEdgeBlow[(int)Tuning.HeavyEdges]; metMetal = true; }
                // A blunt weapon always meets the piece, and so does the weight of an edge that an outer piece has stopped.
                if (edge <= 0f) { Wears(i, piece, 0f, 0f, met); continue; }

                if (roll() < GapChance(in strike, piece))
                {
                    // Squeezing past a piece that covers nearly everything costs most of the hit; missing a small one costs nothing.
                    float kept = strike.Kind == DamageKind.Cut ? Tuning.CutGapShare : Tuning.PierceGapShare;
                    edge *= 1f - piece.Cover * (1f - kept);
                    if (piece.Cover > 0.5f) result.FoundGap = true;
                    // The edge misses the piece, but the weight behind it still lands on it.
                    Wears(i, piece, 0f, 0f, met);
                    continue;
                }

                float resist = piece.ResistJ(strike.Kind, strike.MassKg) * armourStrength * (metal ? Tuning.HeavyEdgeResist[(int)Tuning.HeavyEdges] : 1f);
                Wears(i, piece, edge, resist, met);
                edge -= resist;
                if (edge <= 0f) { edge = 0f; result.StoppedBy = piece.Material; }
            }

            void Wears(int i, ArmourPiece piece, float edgeJ, float resist, float blowJ)
            {
                float wear = ArmourWear.From(piece, result.Kind, edgeJ, resist, blowJ);
                if (wear <= 0f) return;
                if (result.Wear == null) result.MakeWear(count);
                result.WornPieces[i] = piece;
                result.Wear[i] = wear;
            }

            int part = (int)strike.Part;
            if (edge > 0f)
                result.Wound = Tuning.WoundByPart[part] * (1f + strike.ExtraWound) * (strike.Kind == DamageKind.Cut
                    ? Tuning.HandCutScale * (float)Math.Pow(edge, Tuning.HandCutPower)
                    : ArmourPiece.InHand(strike.Kind, strike.MassKg) ? Tuning.HandPierceScale * (float)Math.Pow(edge, Tuning.HandPiercePower)
                    : Tuning.PierceWoundScale * (float)Math.Pow(edge, Tuning.PierceWoundPower));

            result.Blow = blow;
            result.Bruise = blow * Tuning.BruiseByPart[part];
            float toughness = strike.Toughness > 0f ? strike.Toughness : 1f;
            if (strike.Part == BodyPart.Head)
            {
                result.KnockDownPower = blow / (Tuning.KnockDownBlow * toughness);
                result.KnockDownSeconds = Math.Min(Tuning.KnockDownMostSeconds,
                    Tuning.KnockDownSeconds + Math.Max(0f, blow - Tuning.KnockDownBlow) * Tuning.KnockDownSecondsPerJoule);
            }
            else if (strike.Part == BodyPart.Chest || strike.Part == BodyPart.Abdomen)
                result.Internal = blow >= Tuning.InternalBlow * toughness;
            // Armour that spreads each blow doesn't take away what they add up to.
            if (blow >= Tuning.ShakesFrom && strike.Part != BodyPart.Arms && strike.Part != BodyPart.Legs)
            {
                float shock = (strike.Shaken + blow) / (Tuning.ShakenDown * toughness);
                if (shock >= 1f && result.KnockDownPower < 1f) { result.KnockDownPower = shock; result.KnockDownSeconds = Tuning.KnockDownSeconds; }
            }
            result.Staggers = result.Internal || result.Wound >= Tuning.StaggerWound || blow >= Tuning.StaggerBlow;
            return result;
        }

        /// <summary>
        /// Before Commit: what the hit takes off the armour of the spot it met, as a share of its condition when new, and what is left after it (1 = as
        /// new, 0 = ruined). Several pieces over one spot count by their armour points, so a thin cape says little about the scale below. Null when
        /// nothing covers the spot.
        /// </summary>
        public static (float lost, float left)? WearOf(HitResult hit, IReadOnlyList<ArmourPiece> armour)
        {
            float points = 0f, took = 0f, had = 0f, limit = Tuning.OldWear ? Tuning.MaxWear : 1f;
            for (int i = 0; i < (armour?.Count ?? 0); i++)
            {
                ArmourPiece piece = armour[i];
                if (!Counts(piece)) continue;
                points += piece.Value; had += piece.Value * (1f - piece.Wear);
                if (hit.Wear != null) for (int w = 0; w < hit.Wear.Length; w++) if (ReferenceEquals(hit.WornPieces[w], piece)) took += piece.Value * Math.Min(hit.Wear[w], Math.Max(0f, limit - piece.Wear));
            }
            return points <= 0f ? ((float, float)?)null : (took / points, (had - took) / points);
        }

        /// <summary>A piece that has anything to say about a hit.</summary>
        internal static bool Counts(ArmourPiece piece) => piece.Value > 0f && piece.Material != ArmourMaterial.None;

        /// <summary>How likely an edge or point finds its way past this piece. Can be more than 1.</summary>
        internal static float GapChance(in Strike strike, ArmourPiece piece)
        {
            float seeking = strike.Kind == DamageKind.Cut ? Tuning.CutGapSeeking : strike.Thrust ? Tuning.ThrustGapSeeking : 1f;
            if (strike.Kind == DamageKind.Cut || strike.Thrust)
                seeking *= 1f + strike.Skill + strike.GapSeek * (strike.Thrust && strike.GapSeek > 0f ? 1f + Tuning.ShortPointSeek * strike.ShortPoint : 1f);
            return (1f - piece.Cover) * seeking;
        }

        /// <summary>The game's damage factor without its flat rise for skill. The game adds that rise to 1 along with perks, so taking it off leaves the rest as it was.</summary>
        public static float WithoutSkillBonus(float gameFactor, float perPoint, float skillPoints) => Math.Max(0f, gameFactor - perPoint * Math.Max(0f, skillPoints));

        /// <summary>What to multiply an attack's force with to take out the game's bonus for a full wind-up. Only that bonus puts the share left above 1.</summary>
        public static float WithoutWindUp(float shareLeft) => !Tuning.GameWindUpForce && shareLeft > 1.001f ? 1f / Math.Min(shareLeft, Tuning.GameWindUpBonus) : 1f;

        /// <summary>What to multiply the force of a swing or stab by hand with, for the breath behind it. Nobody knows, or a senseless answer: 1.</summary>
        public static float BlowStrength(float? told) =>
            !Tuning.TiredBlows || told == null || float.IsNaN(told.Value) ? 1f : Math.Max(0f, Math.Min(1f, told.Value));

        /// <summary>How open a man is who can't answer for so many seconds more: 0 = ready, 1 = wholly.</summary>
        public static float Openness(float seconds) => seconds > 0f ? Math.Min(1f, seconds / Tuning.OpenFullyAt) : 0f;

        /// <summary>
        /// How open he was before this blow. Combat opens a man whose block came at the wrong moment while the blow that got past it is still landing,
        /// so that blow would find an opening it made itself. The opening is for the next one.
        /// </summary>
        /// <param name="lastTick">What Combat said a tick ago. Null: it didn't know him yet.</param>
        public static float? OpenBefore(float? now, float? lastTick) => now == null ? (float?)null : Math.Min(now.Value, lastTick ?? 0f);

        /// <summary>Strike.GapSeek of a swing or stab by hand: a man who is ready turns his armour to it, one who is open can't.</summary>
        /// <param name="told">Combat: 0 = the victim is ready, 1 = wholly open. Null when nobody knows; then the rule is silent, also about a man who is down.</param>
        /// <param name="helpless">He is down, or the blow comes from behind.</param>
        public static float Opening(float? told, bool helpless)
        {
            if (!Tuning.OpeningsDecide || told == null || float.IsNaN(told.Value)) return 0f;
            float open = helpless ? 1f : Math.Max(0f, Math.Min(1f, told.Value));
            return Tuning.ReadyGapSeek + (Tuning.OpenGapSeek - Tuning.ReadyGapSeek) * open;
        }

        /// <summary>Share of a hit's force left after it broke through a guard. The guard takes what it can hold; the rest goes on.</summary>
        /// <param name="strain">The attack's load divided by the guard's strength; 1 = the guard only just holds.</param>
        public static float ShareThroughGuard(float strain) =>
            strain > 1f ? Math.Max(Tuning.LeastThroughGuard, Math.Min(Tuning.MostThroughGuard, 1f - 1f / strain)) : Tuning.LeastThroughGuard;

        /// <summary>Applies the wear once the hit has really happened.</summary>
        public static void Commit(HitResult result)
        {
            if (result?.Wear == null) return;
            for (int i = 0; i < result.Wear.Length; i++)
                if (result.WornPieces[i] != null)
                    result.WornPieces[i].Wear = Math.Min(Tuning.OldWear ? Tuning.MaxWear : 1f, result.WornPieces[i].Wear + result.Wear[i]);
            result.Wear = null;
        }
    }
}
