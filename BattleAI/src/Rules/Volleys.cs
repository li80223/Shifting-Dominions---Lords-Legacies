using System;

namespace OverhaulBattleAI.Rules
{
    public enum Missile { Bow, Crossbow, Thrown }

    /// <summary>How likely a shot hits. Follows the table in Combat's design, section 15; if that changes, change <see cref="Tuning.BowHalfM"/> and the rest.</summary>
    public static class Odds
    {
        private static readonly float[] Skills = { 30, 100, 200, 300 };

        /// <summary>Metres at which a standing man is hit half the time.</summary>
        public static float HalfAt(Missile kind, float skill)
        {
            float[] m = kind == Missile.Bow ? Tuning.BowHalfM : kind == Missile.Crossbow ? Tuning.CrossbowHalfM : Tuning.ThrownHalfM;
            if (skill <= Skills[0]) return m[0];
            for (int i = 1; i < Skills.Length; i++)
                if (skill <= Skills[i]) return Num.Lerp(m[i - 1], m[i], (skill - Skills[i - 1]) / (Skills[i] - Skills[i - 1]));
            return m[m.Length - 1];
        }

        /// <summary>One arrow at one man who stands free.</summary>
        public static float Man(Missile kind, float skill, float metres) => Hit(Spread(kind, skill, metres), 0.5f, 1.75f);

        /// <summary>One arrow into a dense block: whoever it hits. An arrow coming down finds a deeper target, but half of it is gaps.</summary>
        public static float Block(Missile kind, float skill, float metres, float widthM = 10) => 0.5f * Hit(Spread(kind, skill, metres), widthM, 2.5f);

        private static float Spread(Missile kind, float skill, float metres) => Math.Max(0.01f, metres * Tuning.SpreadAtHalf / HalfAt(kind, skill));

        private static float Hit(float spread, float width, float height) => Inside(width / 2 / spread) * Inside(height / 2 / spread);

        /// <summary>Share of a normal spread within so many times its width, after Abramowitz and Stegun 7.1.26.</summary>
        private static float Inside(float sigmas)
        {
            double x = sigmas / Math.Sqrt(2), t = 1 / (1 + 0.47047 * x);
            return (float)(1 - t * (0.3480242 + t * (-0.0958798 + t * 0.7478556)) * Math.Exp(-x * x));
        }
    }

    public enum Fire { Hold, Volley, AtWill }

    public enum Because { Clear, NoAmmunition, NotOrdered, TooFar, FriendsInTheWay, SavingTheLast }

    /// <summary>What a shooting unit sees of one target.</summary>
    public struct Aim
    {
        public Missile Kind;
        /// <summary>0 to 300, the average man's.</summary>
        public float Skill;
        public float Training, Discipline;
        /// <summary>What is left of the arrows, 0 to 1.</summary>
        public float Ammunition;
        public float ReloadSeconds;
        /// <summary>Metres, and metres per second at which the target comes; 0 = it doesn't.</summary>
        public float Gap, ComesAt;
        /// <summary>The target stands close together.</summary>
        public bool Dense;
        /// <summary>Share of the target behind shields that face us.</summary>
        public float Shields;
        /// <summary>Of all men in and around the target, the share that is ours: 0 = no melee there, 0.5 = an even fight.</summary>
        public float FriendsThere;
        /// <summary>Friends stand between us and it.</summary>
        public bool FriendsBetween;
        /// <summary>The commander wants the arrows kept for now.</summary>
        public bool ToldToHold;
    }

    public static class Volleys
    {
        /// <summary>Hits per arrow that count: past shields, and on enemies.</summary>
        public static float Worth(in Aim a) =>
            (a.Dense ? Math.Max(Odds.Man(a.Kind, a.Skill, a.Gap), Odds.Block(a.Kind, a.Skill, a.Gap)) : Odds.Man(a.Kind, a.Skill, a.Gap)) * (1 - Tuning.ShieldsStop * a.Shields);

        /// <summary>Of the arrows that hit anyone in a fight, the share that hits a friend. Good archers at short range pick their man.</summary>
        public static float FriendRisk(in Aim a)
        {
            float man = Odds.Man(a.Kind, a.Skill, a.Gap), stray = (1 - man) * 0.5f;
            return a.FriendsThere <= 0 ? 0 : stray * a.FriendsThere / (man + stray);
        }

        public static Fire Choose(in Aim a, out Because why)
        {
            why = Because.NoAmmunition;
            if (a.Ammunition <= 0) return Fire.Hold;
            bool upon = a.ComesAt > 0 && a.Gap <= Tuning.LastShotsM;
            why = Because.NotOrdered;
            // Raw men who are told to wait shoot anyway once the enemy is near.
            if (a.ToldToHold && !upon && a.Discipline >= Tuning.HoldsFireFrom) return Fire.Hold;
            why = Because.FriendsInTheWay;
            if (a.FriendsBetween && a.Gap < Tuning.LobsFromM) return Fire.Hold;
            if (FriendRisk(a) > (Choices.Ruthless ? Tuning.FriendRiskRuthless : Tuning.FriendRisk)) return Fire.Hold;
            why = Because.TooFar;
            if (!upon && Worth(a) < Needed(a)) return Fire.Hold;
            why = Because.SavingTheLast;
            if (a.Ammunition <= Tuning.LastArrows && a.ComesAt <= 0 && a.Training >= Tuning.DrillFrom) return Fire.Hold;
            why = Because.Clear;
            float time = a.ComesAt > 0 ? a.Gap / a.ComesAt : float.MaxValue;
            bool volley = a.Dense && a.Kind != Missile.Thrown && a.Discipline >= Tuning.VolleysFrom && a.Gap >= Tuning.VolleyLeastM && time >= a.ReloadSeconds;
            return volley ? Fire.Volley : Fire.AtWill;
        }

        /// <summary>Hits per arrow the unit wants before it shoots: more when arrows run low, less when it is raw and opens too early.</summary>
        public static float Needed(in Aim a) => Tuning.WorthShot * (1 + (1 - a.Ammunition)) * Num.Lerp(Tuning.OpensEarly, 1, a.Training / Tuning.DrillFrom);

        /// <summary>
        /// From how far this target is worth shooting at, in metres. Where a unit stands to shoot, and riders circle: otherwise it stops
        /// shooting as its arrows run low and stays where it is.
        /// </summary>
        public static float ShootsFrom(Aim a)
        {
            for (float m = Tuning.ShootsFromMost; m > Tuning.ShootsFromLeast; m -= 5) { a.Gap = m; if (Worth(a) >= Needed(a)) return m; }
            return Tuning.ShootsFromLeast;
        }

        /// <summary>Slow weapons shoot by ranks, so that something is always in the air. Needs drill.</summary>
        public static int Ranks(in Aim a, int ranksDeep) =>
            a.Training < Tuning.DrillFrom ? 1 : Math.Max(1, Math.Min(ranksDeep, Math.Min(3, (int)Math.Ceiling(a.ReloadSeconds / Tuning.RankEvery))));

        /// <summary>A volley frightens when enough of it hits at once (<see cref="Shock.Volley"/>).</summary>
        public static bool Frightens(int hits, int menInTarget) => menInTarget > 0 && hits >= Tuning.VolleyFrightens * menInTarget;
    }
}
