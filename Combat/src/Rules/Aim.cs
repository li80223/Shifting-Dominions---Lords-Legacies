using System;
using System.Collections.Concurrent;

namespace OverhaulCombat
{
    public enum Shot { Bow, Crossbow, Thrown }

    public enum Footing { Standing, Walking, Running, HorseStanding, HorseTrot, HorseGallop }

    /// <summary>
    /// What Gear says about this man with this bow, as plain numbers. A strong bow for a weak man tires and shakes him. Leave it
    /// out for crossbows and thrown weapons, and when Gear isn't there.
    /// </summary>
    public readonly struct BowFeel
    {
        /// <summary>1 = at the limit of his strength.</summary>
        public readonly float Shake;
        public readonly float SteadySeconds, BreathPerShot, BreathHolding;
        /// <summary>Part of the shake that is added per second after the steady moment.</summary>
        public readonly float ShakeGrowth;

        public BowFeel(float shake, float steadySeconds, float breathPerShot, float breathHolding, float shakeGrowth)
        {
            Shake = shake; SteadySeconds = steadySeconds; BreathPerShot = breathPerShot; BreathHolding = breathHolding; ShakeGrowth = shakeGrowth;
        }
    }

    /// <summary>What decides how far a man's shots stray.</summary>
    public struct Shooter
    {
        public Shot Shot;
        /// <summary>With this weapon, in the game's points, as Skills and Gear count too: 0 to about 330. Above 300 nothing gets better.</summary>
        public float Skill;
        /// <summary>From Gear. Replaces our own steady time and breath, and SkillNeeded.</summary>
        public BowFeel? Bow;
        /// <summary>Only without Bow: the skill it takes to manage this weapon fully. 0 = anyone can.</summary>
        public float SkillNeeded;
        public Footing Footing;
        /// <summary>0 to 1: how much of the horse's unrest he takes away. Riding now, the scout branch later.</summary>
        public float Riding;
        /// <summary>1 unhurt, 0 unable to fight. The only place where wounds count for shooting.</summary>
        public float Fitness;
        public bool Winded;
        /// <summary>How exhausted he is, 0 to 1, while his stamina for the battle is kept.</summary>
        public float Tired;
        /// <summary>Crouching, or standing still for a second.</summary>
        public bool Settled;
    }

    /// <summary>
    /// How wildly an arrow moves on the string, in radians each way (one standard deviation). One formula for the player, who
    /// sees it move, and for soldiers, whose shots the game scatters by it.
    /// </summary>
    public static class Aim
    {
        /// <summary>At best: the steady moment of a man who stands, is unhurt and can manage his weapon.</summary>
        public static float Base(Shot shot, float skill) => Tuning.AimHalfWidth / HalfDistance(shot, skill);

        /// <summary>The distance at which he hits a standing man half the time.</summary>
        public static float HalfDistance(Shot shot, float skill) => BySkill(
            shot == Shot.Bow ? Tuning.BowHalf : shot == Shot.Crossbow ? Tuning.CrossbowHalf : Tuning.ThrownHalf, skill);

        /// <summary>With everything that makes it worse, still in the steady moment.</summary>
        public static float Spread(in Shooter s)
        {
            float spread = Steadiest(s) * Moving(s)
                * (s.Winded ? Tuning.AimWinded : Exhaustion.Shake(s.Tired)) / Math.Max(Tuning.AimFitnessLeast, Blocking.Clamp01(s.Fitness))
                * (s.Settled && s.Footing == Footing.Standing ? Tuning.AimSettled : 1f);
            // Also when a figure from outside is not a number.
            return spread < Tuning.AimWorst ? spread : Tuning.AimWorst;
        }

        /// <summary>
        /// For soldiers: one figure for as long as skill, weapon, horse, wounds and exhaustion step stay the same. Walking isn't in it,
        /// because the game's own penalty for that stays. On a horse he counts as trotting, since nobody asks again at every change of pace.
        /// </summary>
        public static float SoldierSpread(Shooter s)
        {
            s.Footing = s.Footing >= Footing.HorseStanding ? Footing.HorseTrot : Footing.Standing;
            s.Settled = false;
            s.Tired = Exhaustion.InSteps(s.Tired);
            return Spread(s);
        }

        /// <summary>
        /// Skill and bow. Gear's shake grows with the weight of the bow against what he can draw, and hardly with skill itself,
        /// so it is only a factor on ours. Skill makes heavy bows lighter there, hence the limits: it must not count twice.
        /// </summary>
        private static float Steadiest(in Shooter s)
        {
            if (s.Shot != Shot.Bow || s.Bow == null || Choices.Shake == ShakeFrom.Skill)
                return Base(s.Shot, s.Skill) * (1f + Tuning.AimTooHeavy * TooHeavy(s.Skill, s.SkillNeeded));
            return (Choices.Shake == ShakeFrom.Bow ? Tuning.AimBowShake : Base(s.Shot, s.Skill)) * BowShake(s.Bow.Value);
        }

        /// <summary>What we make of Gear's shake in the steady moment. The limits are for this alone, not for how it grows afterwards.</summary>
        internal static float BowShake(in BowFeel bow) =>
            Choices.Shake == ShakeFrom.Skill ? 1f
            : Choices.Shake == ShakeFrom.Bow ? Math.Max(0f, bow.Shake)
            : Math.Max(Tuning.AimBowLeast, Math.Min(Tuning.AimBowMost, bow.Shake));

        /// <summary>0 = he manages it, 1 = far too heavy for him.</summary>
        public static float TooHeavy(float skill, float needed) => Blocking.Clamp01((needed - skill) / Tuning.AimHeavySkill);

        private static float Moving(in Shooter s)
        {
            float worse;
            switch (s.Footing)
            {
                case Footing.Walking: return s.Shot == Shot.Bow ? 1.5f : s.Shot == Shot.Crossbow ? 1.3f : 1.2f;
                // Throwing on the run is normal.
                case Footing.Running: return s.Shot == Shot.Thrown ? 1.2f : 2.5f;
                case Footing.HorseStanding: worse = 0.1f; break;
                case Footing.HorseTrot: worse = 0.5f; break;
                case Footing.HorseGallop: worse = 1.2f; break;
                default: return 1f;
            }
            return 1f + worse * (1f - Tuning.AimRiding * Blocking.Clamp01(s.Riding));
        }

        /// <summary>Between the skills of <see cref="Tuning.AimSkills"/> in a straight line.</summary>
        internal static float BySkill(float[] values, float skill)
        {
            float[] at = Tuning.AimSkills;
            if (!(skill > at[0])) return values[0];
            for (int i = 1; i < at.Length; i++)
                if (skill < at[i]) return values[i - 1] + (values[i] - values[i - 1]) * (skill - at[i - 1]) / (at[i] - at[i - 1]);
            return values[values.Length - 1];
        }
    }

    /// <summary>Where a shot is between the hand on the string and the arrow in the air.</summary>
    public enum DrawPhase { None, Drawing, Settling, Steady, Fading }

    public struct DrawOutput
    {
        public DrawPhase Phase;
        /// <summary>Where the arrow points, away from where he aims, in radians: to the right and up. Never a second error on top.</summary>
        public float Right, Up;
        /// <summary>It flies now, exactly where it points.</summary>
        public bool Loosed;
        /// <summary>1 = the full draw. Less only when letting go early is allowed.</summary>
        public float Power;
    }

    /// <summary>
    /// The player's live arrow: it moves from the moment it is on the string, settles, is steady for a moment, and grows wild
    /// again as his arms tire. The same seed and the same inputs give the same movement.
    /// </summary>
    public sealed class LiveArrow
    {
        private const int Waves = 4;
        /// <summary>None is a multiple of another, so the movement never repeats in a way he could learn. Around 1.</summary>
        private static readonly float[] Pitch = { 0.61f, 0.87f, 1.13f, 1.39f };

        private readonly float[] _right = new float[Waves], _up = new float[Waves];
        private float _since, _size;

        public DrawPhase Phase { get; private set; }

        public LiveArrow(int seed)
        {
            for (int i = 0; i < Waves; i++)
            {
                _right[i] = 2f * (float)Math.PI * GuardSpeed.Roll(seed, i, 1f);
                _up[i] = 2f * (float)Math.PI * GuardSpeed.Roll(seed, i, 2f);
            }
        }

        /// <summary>Seconds until the shake has sunk, counted from the full draw.</summary>
        public static float SettleTime(float skill) => Tuning.SettleTime - Tuning.SettleTimeSkill * Blocking.Clamp01(skill / 300f);

        public static float SteadyTime(in Shooter s) => s.Bow?.SteadySeconds ?? Aim.BySkill(Tuning.SteadyTime, s.Skill);

        /// <summary>Breath per second at full draw.</summary>
        public static float HoldCost(in Shooter s) =>
            s.Shot == Shot.Crossbow ? 0f : s.Shot == Shot.Bow && s.Bow != null ? s.Bow.Value.BreathHolding
            : (s.Shot == Shot.Thrown ? Tuning.ThrownHoldCost : Aim.BySkill(Tuning.DrawHoldCost, s.Skill)) * Heavy(s);

        /// <summary>For each shot, when he starts to draw or throw.</summary>
        public static float DrawCost(in Shooter s) =>
            s.Shot == Shot.Crossbow ? 0f : s.Shot == Shot.Thrown ? Tuning.ThrownCost : s.Bow != null ? s.Bow.Value.BreathPerShot : Tuning.DrawCost * Heavy(s);

        /// <summary>For spanning a crossbow, on each reload.</summary>
        public static float SpanCost(bool heavy) => heavy ? Tuning.SpanCost : 0f;

        private static float Heavy(in Shooter s) => 1f + Tuning.DrawTooHeavy * Aim.TooHeavy(s.Skill, s.SkillNeeded);

        /// <summary>How much wilder than in the steady moment.</summary>
        /// <param name="since">Seconds since the full draw; below 0 while he still draws.</param>
        public static float Wildness(in Shooter s, float since)
        {
            if (s.Shot == Shot.Crossbow) return 1f;
            // A thrown weapon settles during the wind-up and then stays.
            if (s.Shot == Shot.Thrown) return since < 0f ? Tuning.DrawWild : 1f;
            if (since < 0f) return Tuning.DrawWild;
            float settle = SettleTime(s.Skill), steady = SteadyTime(s);
            if (since < settle) return Tuning.DrawWild + (1f - Tuning.DrawWild) * since / settle;
            float over = since - settle - steady;
            if (over <= 0f) return 1f;
            if (s.Bow != null)
            {
                // As in Gear: shake x (1 + growth x seconds), and the whole of it ends at the most.
                float shake = Aim.BowShake(s.Bow.Value), grown = Math.Min(Tuning.AimBowGrown, shake * (1f + s.Bow.Value.ShakeGrowth * over));
                return shake > 0f ? Math.Max(1f, grown / shake) : 1f;
            }
            return 1f + (Tuning.FadeWild - 1f) * Math.Min(1f, over / Tuning.FadeTime);
        }

        /// <param name="held">The attack button is down.</param>
        /// <param name="cancel">Right mouse: the arrow comes off the string, the breath is gone.</param>
        /// <param name="drawTime">Seconds to the full draw, from the game and Gear.</param>
        public DrawOutput Step(in Shooter s, bool held, bool cancel, float drawTime, Breath breath, float now, float dt)
        {
            var o = new DrawOutput();
            if (Phase == DrawPhase.None)
            {
                if (!held || cancel) return o;
                Phase = DrawPhase.Drawing;
                _since = now;
                _size = 0f;
                breath?.Spend(DrawCost(s), now);
            }
            else if (cancel) { Phase = DrawPhase.None; return o; }

            float full = now - _since - Math.Max(0f, drawTime);
            Phase = PhaseAt(s, full);
            if (held && full >= 0f) breath?.Spend(HoldCost(s) * dt, now);

            var shooter = s;
            if (breath != null)
            {
                breath.Read(now, out _, out _, out float tired);
                shooter.Winded |= breath.Winded;
                shooter.Tired = Math.Max(shooter.Tired, tired);
            }
            float wanted = Aim.Spread(shooter) * Wildness(s, full);
            // He doesn't become calm or wild from one tick to the next.
            _size = _size <= 0f ? wanted : _size + (wanted - _size) * Math.Min(1f, dt / Tuning.ShakeFollows);
            Move(_right, s.Skill, dt, out o.Right);
            Move(_up, s.Skill, dt, out o.Up);
            o.Phase = Phase;
            if (held) return o;

            o.Loosed = full >= 0f || Choices.LooseEarly && drawTime > 0f;
            o.Power = !o.Loosed ? 0f : full >= 0f ? 1f : Blocking.Clamp01((now - _since) / drawTime);
            Phase = DrawPhase.None;
            return o;
        }

        private static DrawPhase PhaseAt(in Shooter s, float full)
        {
            if (full < 0f) return DrawPhase.Drawing;
            if (s.Shot != Shot.Bow) return DrawPhase.Steady;
            float settled = full - SettleTime(s.Skill);
            return settled < 0f ? DrawPhase.Settling : settled <= SteadyTime(s) ? DrawPhase.Steady : DrawPhase.Fading;
        }

        /// <summary>Several slow waves on top of each other; together they stray by exactly the wanted figure on average.</summary>
        private void Move(float[] phases, float skill, float dt, out float to)
        {
            float speed = 2f * (float)Math.PI * Aim.BySkill(Tuning.SwayPerSecond, skill) * dt, sum = 0f;
            for (int i = 0; i < Waves; i++)
            {
                phases[i] = (float)Math.IEEERemainder(phases[i] + speed * Pitch[i], 2 * Math.PI);
                sum += (float)Math.Sin(phases[i]);
            }
            to = sum * _size * (float)Math.Sqrt(2f / Waves);
        }
    }

    /// <summary>What is shot at, as it looks from the shooter.</summary>
    public readonly struct Mark
    {
        public readonly float WidthM, HeightM;
        /// <summary>The part of that surface which is men and not gaps.</summary>
        public readonly float Filled;

        public Mark(float widthM, float heightM, float filled = 1f) { WidthM = widthM; HeightM = heightM; Filled = filled; }

        public static readonly Mark Man = new Mark(0.5f, 1.75f), Rider = new Mark(0.9f, 2.4f, 0.8f), Block = new Mark(10f, 2.5f, 0.5f);

        /// <summary>One rank, shoulder to shoulder with this much from man to man.</summary>
        public static Mark Line(int men, float spacing) => new Mark(men * spacing, 1.75f, Math.Min(1f, 0.5f / spacing));
    }

    /// <summary>
    /// How often shots hit, for tables, tests and soldiers' judgement. For a mark that stands still, a distance judged correctly,
    /// and nobody behind a shield, so a battle is worse than this.
    /// </summary>
    public static class Shooting
    {
        public static float HitChance(float spread, in Mark mark, float metres)
        {
            float stray = Math.Max(1e-6f, spread * Math.Max(0f, metres));
            return mark.Filled * Within(mark.WidthM * 0.5f / stray) * Within(mark.HeightM * 0.5f / stray);
        }

        /// <summary>Average hits when this many men each shoot once.</summary>
        public static float Hits(float spread, in Mark mark, float metres, int archers) => archers * HitChance(spread, mark, metres);

        /// <summary>That at least one of them hits.</summary>
        public static float AnyHit(float spread, in Mark mark, float metres, int archers) =>
            1f - (float)Math.Pow(1f - HitChance(spread, mark, metres), Math.Max(0, archers));

        /// <summary>
        /// The furthest a soldier should shoot at this, for Battle AI, which decides. A full quiver may be spent on poor chances,
        /// the last arrows are kept for good ones.
        /// </summary>
        /// <param name="arrowsLeft">0 to 1 of what he started with.</param>
        /// <param name="most">How far the weapon carries.</param>
        public static float WorthRange(float spread, in Mark mark, float arrowsLeft, float most)
        {
            float least = Tuning.WorthLast + (Tuning.WorthFull - Tuning.WorthLast) * Blocking.Clamp01(arrowsLeft);
            if (HitChance(spread, mark, most) >= least) return most;
            float near = 0f, far = most;
            for (int i = 0; i < 24; i++)
            {
                float middle = (near + far) * 0.5f;
                if (HitChance(spread, mark, middle) >= least) near = middle; else far = middle;
            }
            return near;
        }

        /// <summary>How likely a normally spread figure stays within so many standard deviations (Abramowitz and Stegun 7.1.26).</summary>
        internal static float Within(float deviations)
        {
            double x = Math.Abs(deviations) / Math.Sqrt(2), t = 1 / (1 + 0.3275911 * x);
            return (float)(1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x));
        }
    }

    /// <summary>The figures told to Damage, by agent. Written on the main thread when something changes, read on any.</summary>
    public sealed class SpreadBook
    {
        private readonly ConcurrentDictionary<int, float> _spread = new ConcurrentDictionary<int, float>();

        public void Soldier(int agent, in Shooter shooter) => _spread[agent] = Aim.SoldierSpread(shooter);

        /// <summary>The player's arrow already moves before his eyes. While that is off, the game's own aim stays.</summary>
        public void Player(int agent, bool arrowMoves) { if (arrowMoves) _spread[agent] = 0f; else Forget(agent); }

        /// <summary>Also when he takes a weapon in hand that doesn't shoot.</summary>
        public void Forget(int agent) => _spread.TryRemove(agent, out _);

        public void Clear() => _spread.Clear();

        /// <summary>False: keep the game's own aim.</summary>
        public bool TryGet(int agent, out float radians) => _spread.TryGetValue(agent, out radians);
    }
}
