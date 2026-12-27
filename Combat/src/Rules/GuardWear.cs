using System;

namespace OverhaulCombat
{
    /// <summary>
    /// How worn a man's held guard is: 0 fresh, 1 broken. Every blow it stops adds to it, by the strain; a pause takes it away again. The blow
    /// that fills it goes through itself, because the engine asks us about each blow at that moment and shows the break on it.
    /// It belongs to the man, so turning the guard changes nothing. Safe on any thread.
    /// </summary>
    public sealed class GuardWear
    {
        private readonly object _gate = new object();
        private float _wear, _at = float.NegativeInfinity, _last, _brokenUntil = float.NegativeInfinity;
        private int _by = -1;

        /// <summary>What a blow of this strain adds when the same man strikes again.</summary>
        public static float Adds(float strain, bool shield) =>
            strain > Tuning.GuardLimit ? 1f : (Tuning.WearBase + Tuning.WearPerStrain * Math.Max(0f, strain)) * Choices.GuardWears * (shield ? Choices.ShieldWears : 1f);

        /// <summary>A blow the guard would hold.</summary>
        /// <returns>True: this one breaks it.</returns>
        /// <param name="share">The part of it that counts: a short block has already worn him when it began.</param>
        public bool Takes(int attacker, float strain, bool shield, float now, float share = 1f)
        {
            lock (_gate)
            {
                float wear = Now(now), adds = Adds(strain, shield) * share;
                // Two men who take turns wear it hardly faster than one: many against one must stay possible.
                if (_by != attacker && _by >= 0 && wear > 0f) adds *= Choices.WearFromAnother;
                _by = attacker;
                _at = now;
                _last = adds;
                _wear = wear + adds;
                if (_wear < 0.999f) return false;
                _brokenUntil = now + Choices.BrokenOpens;
                Clear();
                return true;
            }
        }

        /// <summary>A block begun, with a weapon. What it stops adds the rest; see Takes.</summary>
        public void Pressed(float now)
        {
            lock (_gate)
            {
                // Never broken by his own pressing.
                _wear = Math.Max(Now(now), Math.Min(0.9f, Now(now) + Choices.BlockWears));
                _at = now;
            }
        }

        /// <summary>A parry in time takes most of it away.</summary>
        public void Parried(float now) { lock (_gate) { _wear = Now(now) * Tuning.WearAfterParry; } }

        /// <summary>It has just been broken: whatever he still holds up stops nothing.</summary>
        public bool Broken(float now) { lock (_gate) return now < _brokenUntil && _brokenUntil - now <= Choices.BrokenOpens; }

        public float At(float now) { lock (_gate) return Now(now); }

        /// <summary>One more blow like the last would break it.</summary>
        public bool AboutToBreak(float now) { lock (_gate) { float wear = Now(now); return wear > 0f && wear + _last >= 0.999f; } }

        private float Now(float now) => now < _at ? 0f : Math.Max(0f, _wear - Tuning.WearRecovers * Math.Max(0f, now - _at - Choices.WearRests));

        private void Clear() { _wear = 0f; _by = -1; _last = 0f; }
    }

    /// <summary>What a blow costs the man who strikes it, and how the breath he has left shows in his swings.</summary>
    public static class Swings
    {
        public static float Cost(in Weapon weapon, bool stab) =>
            (Tuning.SwingBase + Tuning.SwingPerKg * weapon.WeightKg * (weapon.TwoHanded ? Tuning.LoadTwoHanded : 1f)) * (stab ? Tuning.StabCosts : 1f);

        /// <summary>How strongly he moves his weapon with this much breath: full above a point, then less and less. What a guard feels, and squared the harm.</summary>
        public static float Strength(float left) => 1f - (1f - Choices.SwingAtZero) * Spent(left);

        /// <summary>How fast, with this much breath. Less is lost here than in strength: tiredness costs more before and after the swing, see Drag.</summary>
        public static float Speed(float left) => 1f - (1f - Choices.SwingTired) * Spent(left);

        /// <summary>His wind-up and his recovery take so many times longer with this much breath.</summary>
        public static float Drag(float left) => 1f + Choices.TiredStarts * Spent(left);

        private static float Spent(float left) => Blocking.Clamp01(1f - left / Choices.SwingSlowsFrom);

        /// <summary>The swing itself, fresh, in times the game's own speed: by how hard the weapon is to turn, and a little by skill.</summary>
        public static float Quick(in Weapon weapon, float skill)
        {
            float heavy = Blocking.Clamp01((GuardSpeed.Turning(weapon) - Tuning.SwingLight) / (Tuning.SwingHeavy - Tuning.SwingLight));
            return (Choices.SwingFaster + (Choices.SwingFasterHeavy - Choices.SwingFaster) * heavy) * (1f + Choices.SwingSkill * (2f * Blocking.Clamp01(skill / 300f) - 1f));
        }

        /// <summary>Seconds from letting go to the contact, at this speed.</summary>
        public static float Arrives(float speed) => Tuning.BlowArrives / Math.Max(0.5f, speed);


        /// <summary>
        /// How strong his blow is with this much breath, 1 = fresh. A slower weapon has less energy, by the square of its speed. What wears a guard
        /// down goes by the speed already, so this is for the harm alone.
        /// </summary>
        public static float Force(float left) { float strength = Strength(InSteps(left)); return strength * strength; }

        /// <summary>In tenths of his breath, so that his stats in the game need not be worked out again for every bit of it.</summary>
        public static float InSteps(float left) => (float)Math.Round(left / 10f) * 10f;

        /// <summary>Blows he can let go in a row and still have breath when the last of them meets nothing: so far a burst costs only what comes back.</summary>
        public static int Good(float left, float cost, float skill = 200f)
        {
            if (!(cost > 0f)) return 0;
            int blows = 0;
            for (float paid = 0f; blows < 12; blows++)
            {
                float next = cost * (1f + Choices.HasteCosts * Tempo.Beyond(blows + 1, skill));
                if (left - paid - next - cost * Math.Max(0f, Choices.MissCosts - 1f) <= 0f) break;
                paid += next;
            }
            return blows;
        }
    }
}
