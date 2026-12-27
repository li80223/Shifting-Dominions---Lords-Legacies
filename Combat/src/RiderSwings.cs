using System.Collections.Concurrent;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>A rider's swing also goes by itself (Rules/OneSwing.cs). His look stays free, because it steers the horse too.</summary>
    public static class RiderSwings
    {
        private sealed class Ride
        {
            public Swing Last;
            public float BackAt = float.NaN;
            /// <summary>For his input, on the engine's threads.</summary>
            public volatile bool Winds;
            public volatile float Ends;
            public Flags Attack;
        }

        private static readonly ConcurrentDictionary<int, Ride> All = new ConcurrentDictionary<int, Ride>();
        private static int _begun, _went, _back;

        /// <summary>Main thread, each tick, the player too. What he pays for his blows is seen to elsewhere.</summary>
        public static void See(Agent rider, float now)
        {
            bool counts = Choices.SwingsGo && Fighter.HasMeleeInHand(rider) && !Fighter.Couches(rider);
            Swing swing = counts ? Fighter.SwingOf(rider) : Swing.None;
            if (!All.TryGetValue(rider.Index, out Ride ride))
            {
                if (swing == Swing.None) return;
                All[rider.Index] = ride = new Ride();
            }
            if (!counts || rider.IsInBeingStruckAction) { ride.Winds = false; ride.Last = Swing.None; ride.BackAt = float.NaN; return; }
            if (swing == Swing.Ready && ride.Last != Swing.Ready)
            {
                Back(rider, ride, now);
                Agent.UsageDirection from = rider.GetCurrentActionDirection(Fighter.UpperBody);
                ride.Attack = Committing.FlagOf(from);
                ride.Ends = now + Committing.WindUpFor(rider, Fighter.IsStab(rider, from), now);
                ride.Winds = true;
                _begun++;
            }
            else if (swing != Swing.Ready && ride.Last == Swing.Ready) { ride.Winds = false; if (swing == Swing.None) ride.BackAt = now; }
            if (swing == Swing.Release && ride.Last != Swing.Release) { ride.BackAt = float.NaN; _went++; }
            if (now - ride.BackAt >= OneSwing.Sure) Back(rider, ride, now);
            ride.Last = swing;
        }

        private static void Back(Agent rider, Ride ride, float now)
        {
            if (float.IsNaN(ride.BackAt)) return;
            ride.BackAt = float.NaN;
            _back++;
            Men.TakesBack(rider, now);
        }

        /// <summary>A soldier's input, on any thread.</summary>
        public static Flags Input(int rider, Flags flags, float now) =>
            All.TryGetValue(rider, out Ride ride) && ride.Winds ? Committing.GoesByItself(flags, ride.Attack, now < ride.Ends) : flags;

        public static void Forget(int agent) => All.TryRemove(agent, out _);

        public static void Reset()
        {
            if (_begun > 0) TestLog.Write("riders' swings: begun " + _begun + ", went " + _went + ", taken back " + _back);
            All.Clear();
            _begun = _went = _back = 0;
        }
    }
}
