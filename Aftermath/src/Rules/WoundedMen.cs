using System;

namespace OverhaulAftermath.Rules
{
    /// <summary>What Damage says about a felled man, with the same values as Injury in Contracts.</summary>
    [Flags]
    public enum Wounds { None = 0, KnockedDown = 1, Bleeding = 2, WeakArm = 4, WeakLeg = 8, Internal = 16, Unconscious = 32 }

    /// <summary>
    /// The wounded soldiers of one party. The game's roster is always right about how many there are; we only remember
    /// how many of them are badly hurt. That is an expected number, so it isn't whole.
    /// </summary>
    public sealed class WoundedMen
    {
        public int Total { get; private set; }
        public float Serious { get; private set; }
        public float Light => Total - Serious;

        public WoundedMen() { }
        public WoundedMen(int total, float serious)
        {
            Total = Math.Max(0, total);
            Serious = Within(serious);
        }

        /// <summary>An open wound, a weakened limb or an internal injury is serious. A man who was only knocked out isn't.</summary>
        public static bool IsSerious(bool bleeding, bool weakLimb, bool internalInjury) => bleeding || weakLimb || internalInjury;

        /// <summary>By what Damage reports of him.</summary>
        public static bool IsSerious(Wounds wounds) => (wounds & (Wounds.Bleeding | Wounds.WeakArm | Wounds.WeakLeg | Wounds.Internal)) != 0;

        /// <summary>Men whose wounds we know, after a battle that was played out.</summary>
        public void Add(int light, int serious)
        {
            Total += Math.Max(0, light) + Math.Max(0, serious);
            Serious = Within(Serious + Math.Max(0, serious));
        }

        /// <summary>Badly wounded men who leave the list for another reason than healing: died, left behind or left at a depot. Returns how many there were to take.</summary>
        public int TakeSerious(int men)
        {
            int taken = Math.Max(0, Math.Min(men, (int)Math.Round(Serious)));
            Total -= taken;
            Serious = Within(Serious - taken);
            return taken;
        }

        /// <summary>The same for lightly wounded men.</summary>
        public int TakeLight(int men)
        {
            int taken = Math.Max(0, Math.Min(men, Total - (int)Math.Round(Serious)));
            Total -= taken;
            Serious = Within(Serious);
            return taken;
        }

        /// <summary>Men the game has healed. Returns how many of them had been badly wounded, as an expected number.</summary>
        public float Recover(int men)
        {
            float before = Serious;
            Match(Total - Math.Max(0, Math.Min(men, Total)));
            return before - Serious;
        }

        /// <summary>
        /// Brings us into line with the roster. Newly wounded we know nothing about are split by a fixed share.
        /// Men who are gone from the list have healed, the lightly wounded sooner.
        /// </summary>
        public void Match(int rosterWounded)
        {
            rosterWounded = Math.Max(0, rosterWounded);
            int change = rosterWounded - Total;
            if (change > 0) Serious += change * Tuning.SeriousShareUnknown;
            else if (change < 0)
            {
                float light = Light / Tuning.LightDays, serious = Serious / Tuning.SeriousDays;
                Serious += change * serious / (light + serious);
            }
            Total = rosterWounded;
            Serious = Within(Serious);
        }

        private float Within(float serious) => serious > 0f ? Math.Min(serious, Total) : 0f;
    }
}
