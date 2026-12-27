using System;

namespace RegionMovement
{
    /// <summary>
    /// A party's stance over time. A new stance takes a while to count. Meanwhile the party has the good of neither:
    /// it counts as marching, or as camped while a camp is being pitched or struck.
    /// </summary>
    public sealed class StanceState
    {
        public PartyStance Stance = PartyStance.Marching, Next = PartyStance.Marching;
        public double ReadyHour;

        public bool Changing(double now) => Next != Stance && now < ReadyHour;

        /// <summary>The stance that counts now.</summary>
        public PartyStance At(double now)
        {
            if (Next == Stance || now >= ReadyHour) return Next;
            return Stance == PartyStance.Camped || Next == PartyStance.Camped ? PartyStance.Camped : PartyStance.Marching;
        }

        /// <summary>Orders a new stance. Camp can't be pitched halfway through a crossing: crossings are never called off.</summary>
        /// <param name="slowness">How much longer this party takes than a small one (<see cref="BigArmyRules.OrderSlowness"/>), 1 = no longer.</param>
        public bool Order(PartyStance to, double now, bool crossing, out string reason, double slowness = 1, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            reason = null;
            if (to == PartyStance.Camped && crossing) { reason = "on the move until the crossing ends"; return false; }
            if (now >= ReadyHour) Stance = Next;
            if (to == Next) return true;
            if (to == Stance) { Next = to; ReadyHour = now; return true; } // called off before it counted
            Next = to;
            ReadyHour = now + slowness * (StanceRules.SetHours(to, s) + (Stance == PartyStance.Camped ? s.StrikeCampHours : 0));
            return true;
        }
    }

    /// <summary>What the AI weighs up when it picks a stance.</summary>
    public struct StanceNeeds
    {
        public bool Bandit, Patrol, EnemyLand, Night;
        /// <summary>It has somewhere to be: a siege to join, an army to meet, someone to catch.</summary>
        public bool Urgent;
        /// <summary>It has seen a stronger enemy within two blocks, and whether it is fast enough to get away.</summary>
        public bool StrongerEnemySeen, CanOutrun;
        public double Cover, WoundedShare;
        public int Men;
    }

    /// <summary>What each stance costs and gives, beyond seeing and hiding, which are in <see cref="ScoutingRules"/>.</summary>
    public static class StanceRules
    {
        private static double Pick(PartyStance p, double march, double screen, double hide, double camp) =>
            p == PartyStance.Screening ? screen : p == PartyStance.Hiding ? hide : p == PartyStance.Camped ? camp : march;

        public static double Speed(PartyStance p, PlanSettings s = null) { s = s ?? PlanSettings.Current; return Pick(p, s.MarchSpeed, s.ScreenSpeed, s.HideSpeed, s.CampSpeed); }
        public static double Rest(PartyStance p, PlanSettings s = null) { s = s ?? PlanSettings.Current; return Pick(p, s.MarchRest, s.ScreenRest, s.HideRest, s.CampRest); }
        public static double Alert(PartyStance p, PlanSettings s = null) { s = s ?? PlanSettings.Current; return Pick(p, s.MarchAlert, s.ScreenAlert, s.HideAlert, s.CampAlert); }
        public static double SetHours(PartyStance p, PlanSettings s = null) { s = s ?? PlanSettings.Current; return Pick(p, s.MarchSetHours, s.ScreenSetHours, s.HideSetHours, s.CampSetHours); }

        /// <summary>The stance an AI party would take. The first line that applies wins.</summary>
        public static PartyStance Suggest(StanceNeeds n, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            bool canHide = n.Cover >= s.AiHideCover && n.Men <= s.AiHideMen;
            if (n.StrongerEnemySeen) return !n.CanOutrun && canHide ? PartyStance.Hiding : PartyStance.Marching;
            if (n.Bandit) return canHide ? PartyStance.Hiding : PartyStance.Marching;
            if (n.Patrol) return PartyStance.Screening;
            if (!n.Urgent && (n.Night || n.WoundedShare >= s.AiCampWounded)) return PartyStance.Camped;
            return n.EnemyLand ? PartyStance.Screening : PartyStance.Marching;
        }
    }
}
