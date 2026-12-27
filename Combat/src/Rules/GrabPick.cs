using System;
using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>One enemy, as the man who wants to take hold of someone sees him.</summary>
    public struct GrabTarget
    {
        public int Agent;
        /// <summary>Metres from middle to middle, and the cosine of how far he is off to the side.</summary>
        public float Gap, Facing;
    }

    /// <summary>Whom a grab goes for, from how far, and how it closes the distance.</summary>
    public static class Grabs
    {
        /// <summary>From how far a grab can start. With a lunge a little less than hands and lunge together, or one step back would always do.</summary>
        public static float From(bool lunges) => lunges && Choices.GrabLunge > 0f ? Math.Max(Tuning.GrabReach, Tuning.GrabArrives + Choices.GrabLunge) : Tuning.GrabReach;

        /// <summary>How far he lunges; decided at the start, so stepping back or aside helps against it.</summary>
        public static float Lunge(float gap, bool lunges) => lunges ? Math.Max(0f, Math.Min(Choices.GrabLunge, gap - Tuning.GrabArrives)) : 0f;

        /// <summary>From the start until the hands close: a longer way gives more warning.</summary>
        public static float Seconds(float lunge) => Tuning.GrabTime + Tuning.GrabLungeTime * Math.Max(0f, lunge);

        public static NoGrab Reach(float gap, float facing, bool lunges) =>
            gap > From(lunges) ? NoGrab.TooFar : facing < Tuning.GrabFacing ? NoGrab.NotInFront : NoGrab.None;

        /// <summary>
        /// The locked man if he can be reached, else the nearest who can. When nobody can: whom to tell the player about, the locked man
        /// first, then the nearest. -1 when there is nobody at all.
        /// </summary>
        public static int Pick(IReadOnlyList<GrabTarget> men, int locked, bool lunges)
        {
            int best = -1;
            bool bestReached = false;
            for (int i = 0; i < men.Count; i++)
            {
                bool reached = Reach(men[i].Gap, men[i].Facing, lunges) == NoGrab.None;
                if (best >= 0)
                {
                    if (reached != bestReached) { if (!reached) continue; }
                    else if (men[best].Agent == locked || men[i].Agent != locked && men[i].Gap >= men[best].Gap) continue;
                }
                best = i;
                bestReached = reached;
            }
            return best;
        }

        /// <summary>For the player, in plain words.</summary>
        public static string Say(NoGrab no, string name, float gap, bool lunges)
        {
            switch (no)
            {
                case NoGrab.NobodyThere: return "no enemy near you to grab";
                case NoGrab.TooFar: return name + " is " + (gap - From(lunges)).ToString("0.0") + " m too far away to grab";
                case NoGrab.NotInFront: return name + " isn't in front of you";
                case NoGrab.WrongWeapon: return "can't grab with this weapon in hand";
                case NoGrab.NotOnFoot: return "can't grab: both of you must be on foot";
                case NoGrab.Busy: return "can't grab yet: you are still busy";
                case NoGrab.Winded: return "too winded to grab";
                case NoGrab.Taken: return "can't grab: one of you is in a grapple already";
                case NoGrab.TooSoon: return "can't grab again so soon";
                default: return "";
            }
        }
    }
}
