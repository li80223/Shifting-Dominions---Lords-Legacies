using System;
using System.Collections.Generic;

namespace OverhaulDamage.Rules
{
    /// <summary>A weapon in somebody's hand and how far away the other man is, for a guess before the blow.</summary>
    public struct Reaching
    {
        public float LengthM, EdgeFromM;
        /// <summary>Metres between the middles of the two men; 0 = distance doesn't matter (one of them rides).</summary>
        public float ApartM;

        /// <summary>Where on the weapon a swing lands, as a share of its length: the usual spot, nearer the hand when he is close.</summary>
        public float SwingSpot()
        {
            if (ApartM <= 0f || LengthM <= 0f) return Tuning.TroopSwingAt;
            float ahead = Math.Max(0f, RoomM - Tuning.ForecastHandAheadM), along = (float)Math.Sqrt(ahead * ahead + Tuning.ForecastHandAsideM * Tuning.ForecastHandAsideM);
            return Math.Min(Tuning.TroopSwingAt, along / LengthM);
        }

        /// <summary>From his shoulder to the other man's front.</summary>
        public float RoomM => ApartM <= 0f ? 0f : Math.Max(0.01f, ApartM - Tuning.ForecastChestM);

        /// <summary>The blow as it arrives from this distance. A swing's force must already be that of SwingSpot.</summary>
        public Strike At(Strike full)
        {
            var where = new Contact { LengthM = LengthM, EdgeFromM = EdgeFromM, RoomM = RoomM, ApartM = ApartM, Point = true };
            if (full.Thrust)
            {
                where.AlongM = LengthM;
                where.Point = ApartM <= 0f || Reach.Near(ApartM) <= 0f || Reach.ThrustBite(where.RoomM, LengthM) > Tuning.ThrustLeastBite;
                if (!where.Point) full.EnergyJ *= Tuning.ForecastShaftStab;
                full.ShortPoint = Reach.ShortPoint(LengthM);
            }
            else where.AlongM = SwingSpot() * LengthM;
            // Without a distance, what is known of the room is that there is enough.
            if (ApartM <= 0f) return full;
            Reach.Settle(ref full, in where);
            return full;
        }
    }

    /// <summary>
    /// About how many clean, full hits it still takes to bring this man down, by the same rules that work out real hits, without dice: every way a hit
    /// can go counts for as much as it is likely. Makes no garbage once it has run. For one thread at a time.
    /// </summary>
    public sealed class Forecast
    {
        /// <summary>More than this is as good as never.</summary>
        public const float Most = 100f;

        private const int Parts = 7, Pieces = 6;
        // Where the edge turns: two spots stand for all of them.
        private static readonly float[] Angles = { 0.5f };

        private readonly HitResult _hit = new HitResult(true);
        private readonly Func<float> _roll;
        private readonly float[] _chance = new float[Pieces];
        private readonly bool[] _gap = new bool[Pieces];
        private readonly float[,] _wears = new float[Parts, Pieces];
        private float _angle;
        private int _asked;
        private bool _angled;

        public Forecast()
        {
            _roll = () =>
            {
                if (!_angled) { _angled = true; return _angle; }
                return _gap[_asked++] ? 0f : 1f;
            };
        }

        /// <param name="armour">By BodyPart. Copies of his pieces: they are worn down here.</param>
        /// <param name="full">A clean hit with all its force. Part, Shaken and the like are filled in here.</param>
        public float Hits(in Strike full, List<ArmourPiece>[] armour, float health, BodyState body)
        {
            float n = Count(in full, armour, health, body);
            // Armour that gives way makes the later hits count for more: go by how it is halfway.
            for (int again = 0; again < 1 && n > 3f; again++)
            {
                float half = Math.Min(n, Most) / 2f;
                for (int part = 0; part < Parts; part++)
                    for (int i = 0; i < armour[part].Count && i < Pieces; i++) armour[part][i].Wear = Math.Min(1f, armour[part][i].Wear + _wears[part, i] * half);
                float worn = Count(in full, armour, health, body);
                for (int part = 0; part < Parts; part++)
                    for (int i = 0; i < armour[part].Count && i < Pieces; i++) armour[part][i].Wear = armour[part][i].WornBefore;
                n = worn;
            }
            return n;
        }

        /// <summary>Whether the way through a gap here, after what came before it, happens often enough to look at.</summary>
        private bool Likely(int piece)
        {
            float chance = _chance[piece];
            for (int i = 0; i < piece; i++) chance *= _gap[i] ? _chance[i] : 1f - _chance[i];
            return chance > Tuning.ForecastRarest;
        }

        private float Count(in Strike full, List<ArmourPiece>[] armour, float health, BodyState body)
        {
            float harm = 0f, squares = 0f, shakes = 0f, atOnce = 0f;
            Strike strike = full;
            strike.Shaken = body.Shaken;
            for (int p = 0; p < Parts; p++)
            {
                List<ArmourPiece> worn = armour[p];
                strike.Part = (BodyPart)p;
                for (int i = 0; i < Pieces; i++) _wears[p, i] = 0f;
                float share = TroopRules.ShareOf(strike.Part);
                bool edged = strike.Kind != DamageKind.Blunt && strike.Sharpness > 0f;
                int gaps = 0;
                if (edged)
                    for (int i = 0; i < worn.Count && gaps < Pieces; i++)
                        if (HitRules.Counts(worn[i])) _chance[gaps++] = Math.Max(0f, Math.Min(1f, HitRules.GapChance(in strike, worn[i])));
                int angles = edged ? Angles.Length : 1;
                for (int a = 0; a < angles; a++)
                {
                    _angle = Angles[a];
                    for (int i = 0; i < Pieces; i++) _gap[i] = false;
                    while (true)
                    {
                        _asked = 0; _angled = strike.Kind == DamageKind.Blunt;
                        HitResult hit = HitRules.Resolve(in strike, worn, 1f, _roll, _hit);
                        float weight = share / angles;
                        for (int i = 0; i < _asked; i++) weight *= _gap[i] ? _chance[i] : 1f - _chance[i];
                        if (weight > 0f)
                        {
                            float damage = Math.Min(health, hit.Damage);
                            harm += weight * damage; squares += weight * damage * damage;
                            // A man on the ground is out with the next hit that counts; one who stands is down with a strong one.
                            if (body.IsHelpless ? body.WouldKnockOut(hit.Damage, hit.Part, hit.IsStrong) : hit.IsStrong) atOnce += weight;
                            else if (hit.Blow >= Tuning.ShakesFrom && hit.Part != BodyPart.Arms && hit.Part != BodyPart.Legs) shakes += weight * hit.Blow;
                            if (hit.Wear != null) for (int i = 0; i < worn.Count && i < Pieces; i++) _wears[p, i] += weight * hit.Wear[i];
                        }
                        // The next way it can go: the last piece he was asked about that hasn't had its gap yet. What lies behind it starts anew.
                        int next = _asked - 1;
                        while (next >= 0 && (_gap[next] || !Likely(next))) { _gap[next] = false; next--; }
                        if (next < 0) break;
                        _gap[next] = true;
                    }
                }
            }
            // Hits of uneven weight waste some of it on a man who is nearly out.
            float hits = harm <= 0f ? Most : health / harm * (1f + Tuning.ForecastUneven * Math.Max(0f, squares / (harm * harm) - 1f) * Math.Min(1f, harm / health));
            if (shakes > 0f && !body.IsHelpless)
            {
                // Blows add up, and he gets over them in between.
                float left = (float)Math.Pow(0.5, Tuning.ForecastEvery / Tuning.ShakenHalfLife);
                float missing = 1f - Math.Max(0f, Tuning.ShakenDown * Math.Max(0.01f, full.Toughness) - body.Shaken) * (1f - left) / shakes;
                if (missing > 0f) hits = Math.Min(hits, Math.Max(1f, (float)(Math.Log(missing) / Math.Log(left))));
            }
            hits = Math.Max(1f, Math.Min(Most, hits));
            // Each hit may also be the one that brings him down at once.
            if (atOnce > 0.0001f) hits = atOnce >= 1f ? 1f : (1f - (float)Math.Pow(1f - atOnce, hits)) / atOnce;
            return Math.Max(1f, hits);
        }
    }
}
