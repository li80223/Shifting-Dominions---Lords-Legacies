using System;

namespace OverhaulCombat
{
    /// <summary>How a soldier met an attack. The same four answers as the shared contract, kept apart so the rules stand alone.</summary>
    public enum Defence { Open, Blocked, Parried, Overpowered }

    /// <summary>What the rules need to know about a weapon.</summary>
    public readonly struct Weapon
    {
        public readonly float WeightKg, LengthM;
        /// <summary>0 = all the weight in the hand, 1 = all of it at the tip.</summary>
        public readonly float Balance;
        public readonly bool TwoHanded;
        /// <summary>One in each hand, such as double daggers.</summary>
        public readonly bool Paired;
        public readonly bool Shield;
        /// <summary>False for weapons that can never hold a guard: bare hands, bows, a dagger held backwards.</summary>
        public readonly bool HasGuard;
        /// <summary>Its harm sits at the end: an axe, a mace, a hammer. See OneSwing.HeadAtEnd.</summary>
        public readonly bool Head;

        public Weapon(float weightKg, float lengthM, float balance, bool twoHanded = false, bool paired = false, bool shield = false, bool hasGuard = true, bool head = false)
        {
            WeightKg = weightKg; LengthM = lengthM; Balance = balance;
            TwoHanded = twoHanded; Paired = paired; Shield = shield; HasGuard = hasGuard; Head = head;
        }
    }

    /// <summary>An attack that found a guard in its way.</summary>
    public struct Meeting
    {
        public bool Thrust, Shield;
        /// <summary>A timed click, or the engine's own parry.</summary>
        public bool Parried;
        /// <summary>Met with the same attack at the same moment.</summary>
        public bool Chambered;
        public float Strain;
        /// <summary>See GuardMove; a shield covers as soon as it is up. For soldiers, TurnsStab is a matter of chance.</summary>
        public bool Covers, Halfway, TurnsStab;
        /// <summary>Which rules are switched on: moving a guard takes time, and a held guard doesn't stop stabs.</summary>
        public bool TurnRule, StabRule;
        /// <summary>Our own block: the side counts, and we don't take the engine's word for anything. Not for riders.</summary>
        public bool SideRule;
        /// <summary>His guard is on the side the blow comes from.</summary>
        public bool RightSide;
        /// <summary>In the middle of his own blow, or being struck.</summary>
        public bool Helpless;
        /// <summary>His guard was beaten down a moment ago; the engine may still see a raised weapon. A parry still works.</summary>
        public bool Broken;
        /// <summary>Cosine of the angle between his look and the attacker.</summary>
        public float Facing;
    }

    public static class Blocking
    {
        /// <summary>How hard an attack is to stop, from the moving part of its weight and its speed on impact (m/s).</summary>
        public static float Load(in Weapon attack, float speed, bool thrust)
        {
            float moving = thrust
                ? attack.WeightKg * Tuning.LoadThrust
                : attack.WeightKg * (Tuning.LoadWeightInHand + (1f - Tuning.LoadWeightInHand) * Clamp01(attack.Balance));
            return moving * Math.Max(0f, speed) * (attack.TwoHanded ? Tuning.LoadTwoHanded : 1f);
        }

        /// <summary>How much a held guard can stop. Fitness is 1 unhurt, 0 unable to fight.</summary>
        public static float Strength(in Weapon guard, float skill, float fitness = 1f)
        {
            if (!guard.HasGuard) return 0f;
            float man = (0.85f + 0.30f * Clamp01(skill / 300f)) * Clamp01(fitness);
            if (guard.Shield) return Tuning.GuardShield * man;
            float hands = guard.TwoHanded ? Tuning.GuardTwoHanded : guard.Paired ? Tuning.GuardPaired : 1f;
            float reach = Math.Min(1f, guard.LengthM / Tuning.GuardFullLength);
            return Tuning.GuardGrip * hands * (Tuning.GuardBase + Tuning.GuardPerKg * guard.WeightKg) * reach * man;
        }

        /// <summary>Load over strength. Up to 1 the guard holds easily, up to the limit it is strained, above that it is beaten.</summary>
        public static float Strain(in Weapon attack, float speed, bool thrust, in Weapon guard, float skill, float fitness = 1f)
        {
            float strength = Strength(guard, skill, fitness);
            return strength <= 0f ? float.PositiveInfinity : Load(attack, speed, thrust) / strength;
        }

        /// <summary>
        /// Settles an attack that met a guard or a parry. A parry in time turns any hand weapon aside, which is how weapons
        /// that can't block survive; a held guard only stops what it is strong enough for.
        /// </summary>
        public static Defence Settle(bool guarding, bool parried, float strain)
        {
            if (parried) return Defence.Parried;
            if (!guarding) return Defence.Open;
            return strain <= Tuning.GuardLimit ? Defence.Blocked : Defence.Overpowered;
        }

        /// <summary>A shield on another side still catches what comes from straight ahead, with more trouble.</summary>
        private static bool CaughtAside(in Meeting m) =>
            m.SideRule && m.Shield && !m.Thrust && !m.RightSide && (Choices.Shield == ShieldCover.Front || Choices.Shield == ShieldCover.Ahead && m.Facing >= Tuning.ShieldAhead);

        /// <summary>The strain that counts, also for what it costs him.</summary>
        public static float StrainOf(in Meeting m) => CaughtAside(m) && Choices.Shield == ShieldCover.Ahead ? m.Strain * Tuning.ShieldOffSide : m.Strain;

        /// <summary>
        /// The one place that says what a guard does to a blow, from what the two men are doing. With SideRule it doesn't matter what the engine
        /// thought; without it, the engine has already said that something was in the way.
        /// </summary>
        public static Defence Meet(in Meeting m) => Meet(m, out _);

        /// <param name="why">Why it went past him; empty when it didn't.</param>
        public static Defence Meet(in Meeting m, out string why)
        {
            why = "";
            // Struck with the same blow at the same moment: he needs no guard for that.
            if (m.Chambered) return Defence.Parried;
            if (m.SideRule)
            {
                bool shieldStab = m.Shield && m.Thrust;
                if (m.Helpless) why = "he couldn't guard";
                else if (m.Facing < (m.Shield ? Tuning.ShieldFront : Tuning.GuardFront)) why = "from behind his guard";
                else if (!m.RightSide && !shieldStab && !(m.Thrust && m.StabRule) && !CaughtAside(m)) why = "wrong side";
                if (why != "") return Defence.Open;
            }
            Defence met = MeetFromFront(m);
            if (m.Broken && met != Defence.Parried && met != Defence.Open) { why = "it was broken"; return Defence.Open; }
            if (met == Defence.Open) why = m.StabRule && m.Thrust && !m.Shield ? "a stab past a held weapon" : NotThere;
            return met;
        }

        /// <summary>For a guard that is moved. A short block says more: ShortBlock.Why.</summary>
        public const string NotThere = "it wasn't there yet";

        private static Defence MeetFromFront(in Meeting m)
        {
            // A weapon that is just held up doesn't stop a stab, whatever its strength; a shield does.
            if (m.StabRule && m.Thrust && !m.Shield) return m.TurnsStab ? Defence.Parried : Defence.Open;
            if (m.Parried && (!m.SideRule || m.RightSide || m.Thrust) && (!m.TurnRule || m.Halfway)) return Defence.Parried;
            if (m.TurnRule && !m.Covers) return Defence.Open;
            return Settle(true, false, StrainOf(m));
        }

        /// <summary>The attack goes on to the body although the engine saw a guard.</summary>
        public static bool Passes(Defence defence) => defence == Defence.Overpowered || defence == Defence.Open;

        internal static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>
    /// Right click: a parry counts only for a short time after the press, and pressing again too soon doesn't count.
    /// Safe on any thread: two attacks may land at once, and only one of them gets the parry.
    /// </summary>
    public sealed class Parry
    {
        private readonly object _gate = new object();
        private float _pressed = float.NegativeInfinity;
        private bool _valid, _forgiven;

        public static float Window(float skill) => Tuning.ParryWindow + Tuning.ParryWindowSkill * Blocking.Clamp01(skill / 300f);

        public void Press(float now)
        {
            lock (_gate)
            {
                _valid = now - _pressed >= Tuning.ParryCooldown;
                _pressed = now;
                _forgiven = false;
            }
        }

        public float Since(float now) { lock (_gate) return now - _pressed; }

        /// <summary>Would the last press parry a hit landing now?</summary>
        public bool Covers(float now, float skill) { lock (_gate) return Covering(now, skill); }

        /// <summary>Parries the hit landing now, if the last press still can. One press turns aside one hit.</summary>
        /// <param name="window">Shorter for an exhausted man: this part of it.</param>
        public bool Take(float now, float skill, float window = 1f)
        {
            lock (_gate)
            {
                bool covers = Covering(now, skill, window);
                if (covers) _valid = false;
                return covers;
            }
        }

        /// <summary>The player sweeps his guard instead: this press neither parries nor counts as missed.</summary>
        public void Cancel() { lock (_gate) _valid = false; }

        /// <summary>The press also moved the guard: it may still parry, but if it meets nothing it was no missed parry.</summary>
        public void Forgive() { lock (_gate) _forgiven = true; }

        /// <summary>True once when a press ran out without turning anything aside.</summary>
        public bool Missed(float now, float skill, float window = 1f)
        {
            lock (_gate)
            {
                bool missed = _valid && now - _pressed > Window(skill) * window;
                if (missed) _valid = false;
                return missed && !_forgiven;
            }
        }

        public void Reset() { lock (_gate) { _valid = false; _pressed = float.NegativeInfinity; } }

        private bool Covering(float now, float skill, float window = 1f) => _valid && now >= _pressed && now - _pressed <= Window(skill) * window;
    }
}
