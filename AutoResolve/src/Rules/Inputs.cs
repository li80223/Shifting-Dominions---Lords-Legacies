using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>
    /// Damage's answers when there are any and they make sense, otherwise the game's own armour rule, pair by pair.
    /// Answers are kept, so Damage is asked once for a pair. One battle, one thread.
    /// </summary>
    public sealed class SafeBlows : IBlows
    {
        private readonly IBlows _damage, _plain = new PlainBlows();
        private readonly Dictionary<(Troop, Troop, bool), Blows> _known = new Dictionary<(Troop, Troop, bool), Blows>();

        /// <summary>Pairs that Damage didn't answer, or answered with nonsense.</summary>
        public int FellBack { get; private set; }

        /// <param name="damage">Null without the Damage module.</param>
        public SafeBlows(IBlows damage) { _damage = damage; }

        public Blows Of(Troop striker, Troop struck, bool shot)
        {
            var pair = (striker, struck, shot);
            if (_known.TryGetValue(pair, out Blows blows)) return blows;
            bool good = false;
            if (_damage != null)
            {
                try { blows = _damage.Of(striker, struck, shot); good = Sound(blows); } catch (Exception) { }
            }
            if (!good) { FellBack++; blows = _plain.Of(striker, struck, shot); if (!Sound(blows)) blows = Harmless; }
            if (Tuning.LuckyHit > 0f) blows = Lucky(blows, Tuning.LuckyHit);
            return _known[pair] = blows;
        }

        /// <summary>
        /// Adds a chance that any hit fells the man outright. Such hits come all at once, not bit by bit, so the more of the falling
        /// is theirs, the more it differs from man to man (spread 1).
        /// </summary>
        public static Blows Lucky(Blows b, float chance)
        {
            float wounds = 1f / b.ToFell, all = Math.Min(1f, wounds + chance), share = Math.Min(1f, wounds / all);
            return new Blows(1f / all, (float)Math.Sqrt(share * b.Spread * b.Spread + 1f - share), b.KnockOut, b.Spared * share);
        }

        private static readonly Blows Harmless = new Blows(float.PositiveInfinity, Tuning.PlainSpread, 0f, 0f);

        /// <summary>Endless hits to fell a man are fine: that weapon does nothing to him. A default Blows is not.</summary>
        public static bool Sound(Blows b) => b.ToFell >= 1f && b.Spread >= 0f && b.Spread < 10f && b.KnockOut >= 0f && b.KnockOut <= 1f && b.Spared >= 0f && b.Spared <= 1f;
    }

    /// <summary>What Units says about one unit; IUnitInfo without the contract.</summary>
    public struct UnitRecord { public string Id; public int Men; public float Training; }

    /// <summary>Puts whatever the other modules and the game say into shape. Nothing here throws, and nobody's data is changed.</summary>
    public static class Inputs
    {
        /// <summary>
        /// The groups for one line of a party's roster. The roster is always right about how many men there are, Units about who they
        /// are. Without units, or for men they don't cover, a group of the usual training for the tier.
        /// </summary>
        /// <param name="men">Healthy men on the roster line.</param>
        /// <param name="units">Units' records of this troop type in this party. Null or empty without the module, and for AI lords today.</param>
        public static List<Group> Groups(string party, Troop troop, int men, IReadOnlyList<UnitRecord> units)
        {
            var groups = new List<Group>();
            if (troop == null || men <= 0) return groups;
            int counted = 0; var seen = new HashSet<string>();
            if (units != null)
                foreach (UnitRecord u in units)
                {
                    if (u.Men <= 0 || string.IsNullOrEmpty(u.Id) || !seen.Add(u.Id)) continue;
                    groups.Add(new Group { Id = u.Id, PartyId = party, Troop = troop, Men = u.Men, Training = Share(u.Training, UsualTraining(troop)) });
                    counted += u.Men;
                }
            // More men in units than on the roster: some are wounded or gone. Everyone shrinks alike.
            if (counted > men) foreach (Group g in groups) g.Men *= (double)men / counted;
            else if (counted < men) groups.Add(new Group { Id = party + "/" + troop.Id, PartyId = party, Troop = troop, Men = men - counted, Training = UsualTraining(troop) });
            return groups;
        }

        public static float UsualTraining(Troop troop) => Tuning.TrainingByTier[Math.Max(0, Math.Min(Tuning.TrainingByTier.Length - 1, troop.Tier))];

        /// <summary>A copy of a side with nothing impossible in it. Fresh men, no wounds.</summary>
        public static Side Clean(Side side, Who who)
        {
            var clean = new Side { Who = who };
            if (side == null) return clean;
            clean.Morale = Finite(side.Morale) ? Math.Max(0f, Math.Min(100f, side.Morale)) : 50f;
            clean.Advantage = Finite(side.Advantage) && side.Advantage >= 0f ? side.Advantage : 1f;
            clean.Surgeon = Finite(side.Surgeon) && side.Surgeon >= 0f ? side.Surgeon : 0f;
            foreach (Group g in side.Groups)
            {
                if (g?.Troop == null || !(g.Men > 0) || double.IsInfinity(g.Men)) continue;
                clean.Groups.Add(new Group { Id = g.Id ?? g.PartyId + "/" + g.Troop.Id, PartyId = g.PartyId ?? "", Troop = Clean(g.Troop), Men = g.Men, Training = Share(g.Training, UsualTraining(g.Troop)) });
            }
            return clean;
        }

        private static Troop Clean(Troop t)
        {
            bool good = t.Arm >= Arm.Foot && t.Arm <= Arm.HorseShooter && Positive(t.Armour) && Positive(t.HandDamage) && Positive(t.ShotDamage) && t.Blunt >= 0f && t.Pierce >= 0f && t.Blunt + t.Pierce <= 1.001f;
            return good ? t : new Troop
            {
                Id = t.Id, Shield = t.Shield, Spear = t.Spear, Tier = t.Tier, Arm = t.Arm >= Arm.Foot && t.Arm <= Arm.HorseShooter ? t.Arm : Arm.Foot,
                Armour = Positive(t.Armour) ? t.Armour : 0f, HandDamage = Positive(t.HandDamage) ? t.HandDamage : 0f, ShotDamage = Positive(t.ShotDamage) ? t.ShotDamage : 0f
            };
        }

        /// <summary>Map's word about the place, or an ordinary battle where it says nothing or something we don't know.</summary>
        public static BattlePlan Clean(BattlePlan plan)
        {
            var clean = new BattlePlan();
            if (plan == null) return clean;
            clean.Ground = plan.Ground >= Ground.Open && plan.Ground <= Ground.Village ? plan.Ground : Ground.Open;
            clean.Surprised = plan.Surprised == Who.Defender || plan.Surprised == Who.Attacker ? plan.Surprised : Who.Nobody;
            clean.SurpriseRounds = Math.Max(0, plan.SurpriseRounds);
            clean.DefenderReady = Ready(plan.DefenderReady); clean.AttackerReady = Ready(plan.AttackerReady);
            clean.DefenderAllReady = plan.DefenderAllReady; clean.AttackerAllReady = plan.AttackerAllReady;
            clean.RoundsBefore = Math.Max(0, Math.Min(1000000, plan.RoundsBefore));
            clean.Fleeing = plan.Fleeing == Who.Defender || plan.Fleeing == Who.Attacker ? plan.Fleeing : Who.Nobody;
            clean.MoraleLoss = Finite(plan.MoraleLoss) ? Math.Max(0f, Math.Min(100f, plan.MoraleLoss)) : 0f;
            clean.SkirmishRounds = Math.Max(0, Math.Min(Tuning.MostRounds, plan.SkirmishRounds));
            clean.DefenderMayLeave = plan.DefenderMayLeave; clean.AttackerMayLeave = plan.AttackerMayLeave;
            clean.Shooting = Finite(plan.Shooting) ? Math.Max(0f, Math.Min(2f, plan.Shooting)) : 1f;
            clean.Special = plan.Special;
            foreach (Arrival a in plan.Arrivals) if (a?.Men != null && (a.Who == Who.Defender || a.Who == Who.Attacker)) clean.Arrivals.Add(a);
            return clean;
        }

        /// <summary>None ready is what an empty setting says, not a real answer: everyone is, then.</summary>
        private static float Ready(float x) => Finite(x) && x > 0f ? Math.Min(1f, x) : 1f;
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private static bool Positive(float x) => Finite(x) && x >= 0f;
        private static float Share(float x, float otherwise) => Finite(x) ? Math.Max(0f, Math.Min(1f, x)) : otherwise;
    }
}
