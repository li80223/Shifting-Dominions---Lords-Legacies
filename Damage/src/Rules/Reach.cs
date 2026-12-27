using System;

namespace OverhaulDamage.Rules
{
    /// <summary>Where along the weapon a melee hit landed, and how much room it had.</summary>
    public struct Contact
    {
        /// <summary>Metres from the grip to the spot that hit, to where the edge or head begins, and to the tip.</summary>
        public float AlongM, EdgeFromM, LengthM;
        /// <summary>For a thrust: the point hit, not the shaft or the flat.</summary>
        public bool Point;
        /// <summary>The engine's own figure for AlongM, for the report only.</summary>
        public float ReportedM;
        /// <summary>Metres from the attacker's shoulder to the hit; 0 = not known, or doesn't matter (riders).</summary>
        public float RoomM;
        /// <summary>Metres between the middles of the two men; 0 = not known, then it counts as close.</summary>
        public float ApartM;
    }

    /// <summary>
    /// Long weapons do poorly up close. Only decides what kind of hit it is and how well the edge or point bites: the force
    /// itself already fits the spot that hit (StrikeModel for swings, the game for thrusts), so it is never reduced here.
    /// </summary>
    public static class Reach
    {
        public static void Settle(ref Strike strike, in Contact contact)
        {
            // A blunt weapon's shaft needs no rule of its own: so close to the hand there is hardly any force behind it.
            bool shaft = strike.Kind != DamageKind.Blunt && (strike.Thrust ? !contact.Point : contact.AlongM < contact.EdgeFromM - Tuning.HeadGraceM);
            if (shaft)
            {
                strike.Kind = DamageKind.Blunt;
                strike.Sharpness = 0f;
                strike.Shaft = true;
                // The force fits the spot, but an arm without room has less of it to give.
                if (!strike.Thrust) strike.AngleLoss = Near(contact.ApartM) * (1f - SwingBite(contact.RoomM, contact.LengthM));
                return;
            }
            float cramped = Near(contact.ApartM) * (1f - (strike.Thrust ? ThrustBite(contact.RoomM, contact.AlongM) : SwingBite(contact.RoomM, contact.LengthM)));
            strike.AngleLoss = strike.Kind == DamageKind.Cut && !strike.Thrust ? Math.Max(cramped, 1f - EdgeBite(contact.AlongM, contact.LengthM)) : cramped;
        }

        /// <summary>1 = close quarters, 0 = room enough for every weapon.</summary>
        public static float Near(float apartM) =>
            apartM <= 0f ? 1f : Math.Max(0f, Math.Min(1f, (Tuning.CloseEndsM - apartM) / (Tuning.CloseEndsM - Tuning.CloseFullM)));

        /// <summary>Share of a swing that a cramped arm still delivers. The longer the weapon, the more room it wants, wherever along it the hit lands.</summary>
        public static float SwingBite(float roomM, float lengthM) =>
            roomM <= 0f || lengthM <= 0f ? 1f
                : Rise((roomM / (Tuning.ArmM + Tuning.CutFullBiteAt * lengthM) - Tuning.SwingNoBiteAt) / (Tuning.SwingFullBiteAt - Tuning.SwingNoBiteAt), Tuning.SwingLeastBite);

        /// <summary>Share of a cut that still bites. Close to the grip, the edge meets the body flat and slowly.</summary>
        public static float EdgeBite(float alongM, float lengthM) =>
            lengthM <= 0f ? 1f : Rise(alongM / lengthM / Tuning.CutFullBiteAt, Tuning.CutLeastBite);

        /// <summary>Share of a stab that still bites. Someone closer than the weapon is long can only be reached at a slant.</summary>
        public static float ThrustBite(float roomM, float alongM)
        {
            float wants = alongM * Math.Min(1f, (alongM - Tuning.ThrustShortM) / (Tuning.ThrustLongM - Tuning.ThrustShortM));
            return roomM <= 0f || wants <= 0f ? 1f
                : Rise((roomM / wants - Tuning.ThrustNoBiteAt) / (Tuning.ThrustFullBiteAt - Tuning.ThrustNoBiteAt), Tuning.ThrustLeastBite);
        }

        /// <summary>1 for a dagger, 0 from a sword's length on.</summary>
        public static float ShortPoint(float lengthM) => lengthM <= 0f ? 0f : Math.Max(0f, Math.Min(1f, (Tuning.ThrustLongM - lengthM) / (Tuning.ThrustLongM - Tuning.ThrustShortM)));

        private static float Rise(float x, float least)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return least + (1f - least) * x * x * (3f - 2f * x);
        }
    }
}
