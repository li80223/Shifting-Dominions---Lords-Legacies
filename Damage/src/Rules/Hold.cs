using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace OverhaulDamage.Rules
{
    /// <summary>How many stabs a man has made in the same hold. Starts again after a pause. Main thread only.</summary>
    public sealed class HoldCount
    {
        private readonly Dictionary<(int victim, int attacker), (int stabs, float last)> _holds = new Dictionary<(int, int), (int, float)>();

        /// <summary>1 for the first stab.</summary>
        public int Next(int victim, int attacker, float time)
        {
            int before = _holds.TryGetValue((victim, attacker), out var hold) && time >= hold.last && time - hold.last <= Tuning.HoldPause ? hold.stabs : 0;
            _holds[(victim, attacker)] = (before + 1, time);
            return before + 1;
        }

        /// <summary>He is out of the fight, or somebody new has his number.</summary>
        public void Forget(int agent)
        {
            foreach (var pair in new List<(int victim, int attacker)>(_holds.Keys)) if (pair.victim == agent || pair.attacker == agent) _holds.Remove(pair);
        }

        public void Clear() => _holds.Clear();
    }

    /// <summary>
    /// Sees to it that a blow in a hold counts once: Combat asks the engine for the attack and, when no hit comes, us. An engine hit that comes after
    /// ours is ignored; one that came before, but that armour stopped so that Combat didn't notice, stands for ours.
    /// </summary>
    public sealed class HoldOnce
    {
        private readonly ConcurrentDictionary<(int victim, int attacker), float> _ours = new ConcurrentDictionary<(int, int), float>(), _stopped = new ConcurrentDictionary<(int, int), float>();

        public void Dealt(int victim, int attacker, float time) => _ours[(victim, attacker)] = time;

        /// <summary>We have just dealt this blow. The same answer all through one hit.</summary>
        public bool ComesLate(int victim, int attacker, float time) =>
            _ours.TryGetValue((victim, attacker), out float at) && time >= at && time - at <= Tuning.HoldEngineLate;

        /// <summary>The engine's own hit in a hold took no health.</summary>
        public void Stopped(int victim, int attacker, float time) => _stopped[(victim, attacker)] = time;

        /// <summary>True once for such a hit.</summary>
        public bool WasStopped(int victim, int attacker, float time) =>
            _stopped.TryRemove((victim, attacker), out float at) && time >= at && time - at <= Tuning.HoldEngineEarly;

        public void Forget(int agent)
        {
            foreach (var times in new[] { _ours, _stopped })
                foreach (var pair in times.Keys) if (pair.victim == agent || pair.attacker == agent) times.TryRemove(pair, out _);
        }

        public void Clear() { _ours.Clear(); _stopped.Clear(); }
    }

    /// <summary>Blows against a man who is held, for when the engine's own attacks don't work so close. Everything after the strike follows the ordinary rules.</summary>
    public static class Hold
    {
        /// <param name="full">The weapon's ordinary stab: kind, joules, mass, sharpness and skill.</param>
        /// <param name="stab">1 = the first in this hold. Whoever keeps stabbing works his way to a gap.</param>
        /// <param name="gapM">Metres between the two men; 0 = as close as can be.</param>
        /// <returns>False when the weapon can't stab here.</returns>
        public static bool TryStab(in Strike full, float lengthM, BodyPart part, bool face, int stab, out Strike strike, float gapM = 0f)
        {
            strike = full;
            if (!full.Thrust || full.EnergyJ <= 0f || lengthM <= 0f || lengthM > LongestStab(gapM)) return false;
            strike.Part = part;
            strike.EnergyJ *= Tuning.HoldStabForce;
            strike.ShortPoint = Reach.ShortPoint(lengthM);
            strike.GapSeek = Math.Min(Tuning.HoldGapMost, Tuning.HoldGapFirst + Tuning.HoldGapEach * (Math.Max(1, stab) - 1)) + (face ? Tuning.HoldGapFace : 0f);
            return true;
        }

        /// <summary>A short swing. The nearest spot that can reach him hits, so a long weapon only bumps him with its shaft.</summary>
        /// <param name="full">The weapon's swing as it would be with that spot (see SwingSpot) and at full speed.</param>
        public static bool TrySwing(in Strike full, float lengthM, float edgeFromM, BodyPart part, out Strike strike, float gapM = 0f)
        {
            strike = full;
            if (full.Thrust || full.EnergyJ <= 0f || lengthM <= 0f) return false;
            strike.Part = part;
            strike.EnergyJ *= Tuning.HoldSwingForce;
            // HoldSwingForce stands for the lack of room, so Reach isn't asked about it as well.
            Reach.Settle(ref strike, new Contact { AlongM = SwingSpot(lengthM, gapM) * lengthM, EdgeFromM = edgeFromM, LengthM = lengthM });
            return true;
        }

        /// <summary>Share of the weapon's length that hits: the usual spot of a short weapon, near the hand on a long one.</summary>
        public static float SwingSpot(float lengthM, float gapM = 0f) => Math.Min(Tuning.TroopSwingAt, Room(gapM) / Math.Max(0.01f, lengthM));

        public static float LongestStab(float gapM) => Math.Max(Tuning.HoldLongestStab, gapM - Tuning.HoldBodiesM);

        private static float Room(float gapM) => Math.Max(Tuning.HoldRoomM, gapM - Tuning.HoldBodiesM);

        /// <summary>With the bare hand.</summary>
        public static Strike Punch(BodyPart part) => new Strike { Part = part, Kind = DamageKind.Blunt, EnergyJ = Tuning.PunchJ, MassKg = Tuning.ArmKg, Toughness = 1f };
    }
}
