using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulBattleAI
{
    /// <summary>A soldier's opponent, if he has one, and what he is to him.</summary>
    internal struct Opponent
    {
        public Agent Enemy;
        public OpponentRole Role;
        /// <summary>Without an opponent: whom he keeps an eye on. Null = nobody told us.</summary>
        public Agent Watches;
        /// <summary>Pairing said so, not the game's own target.</summary>
        public bool Paired;
    }

    /// <summary>
    /// The one place that says who a soldier's opponent is, and the only one that sets targets. With <see cref="Choices.PairsMen"/> it asks
    /// <see cref="Pairing"/>, else the game. One per battle, main thread.
    /// </summary>
    internal sealed class Opponents
    {
        private sealed class Held { public Agent Target; public float Since; }

        private readonly CareLog _log;
        private readonly Targeting _targeting = new Targeting();
        private readonly Dictionary<int, Held> _held = new Dictionary<int, Held>();
        private readonly Dictionary<int, Paired> _answers = new Dictionary<int, Paired>();
        private readonly Dictionary<Formation, MovementOrder.MovementOrderEnum> _orders = new Dictionary<Formation, MovementOrder.MovementOrderEnum>();
        private Pairing _pairing = new Pairing();
        private float _asked = float.NegativeInfinity;

        public Opponents(CareLog log) { _log = log; }

        public bool Due(float now) => now - _asked >= Tuning.PairsEvery;

        /// <summary>The game's own target, whoever chose it. A horse counts as its rider.</summary>
        public static Agent Real(Agent me)
        {
            Agent target = me.GetTargetAgent();
            return target != null && target.IsMount ? target.RiderAgent : target;
        }

        /// <summary>Whom he is after or watches, near or not. Cheap, asked every tick.</summary>
        public Agent Picked(Agent me) => _held.TryGetValue(me.Index, out Held h) ? h.Target : Real(me);

        /// <summary>
        /// Whether that man is at this enemy. In a crowd friends stand near him who fight someone else: counted too, two ranks would all wait
        /// for each other.
        /// </summary>
        public bool Fights(Agent man, Agent foe) => _answers.TryGetValue(man.Index, out Paired a) ? a.Opponent == foe.Index : !man.IsAIControlled || ReferenceEquals(Real(man), foe);

        /// <param name="around">Everyone near him. The game's target farther away is none yet: he is on his way there.</param>
        public Opponent Of(Agent me, MBReadOnlyList<Agent> around)
        {
            if (Choices.PairsMen && _answers.TryGetValue(me.Index, out Paired a))
            {
                Agent foe = a.Opponent < 0 ? null : Mission.Current.FindAgentWithIndex(a.Opponent), eyes = a.Watches < 0 ? null : Mission.Current.FindAgentWithIndex(a.Watches);
                // Down since the last answer: nobody, until the next one.
                if (foe != null && !foe.IsActive()) foe = null;
                if (eyes != null && !eyes.IsActive()) eyes = null;
                return new Opponent { Enemy = foe, Watches = foe == null ? eyes : null, Paired = true, Role = foe == null ? OpponentRole.Free : a.Role == PairRole.Helper ? OpponentRole.Helper : OpponentRole.Main };
            }
            Agent target = Real(me);
            bool near = target != null && target.IsHuman && target.IsActive() && target.IsEnemyOf(me) && around.Contains(target);
            return new Opponent { Enemy = near ? target : null, Role = near ? OpponentRole.Main : OpponentRole.Free };
        }

        /// <summary>
        /// Pairs everyone near the men we decide for, and gives them their targets. Whoever isn't among them any more, because he flees,
        /// rides, shoots, was sent away or is no longer near enough to the player, is given back to the game here.
        /// </summary>
        /// <param name="ours">Those we decide for: on foot, with a melee weapon, not fleeing.</param>
        /// <param name="see">Fills in what pairing wants to know about one of them.</param>
        public void Update(string mode, Mission mission, List<Agent> ours, Func<Agent, PairMan> see, float now)
        {
            _asked = now;
            if (!Choices.PairsMen || ours.Count == 0) { GiveAllBack(mission); return; }
            NewOrders(ours);

            var men = new List<PairMan>();
            var mine = new HashSet<int>();
            float left = float.MaxValue, right = float.MinValue, down = float.MaxValue, up = float.MinValue;
            foreach (Agent a in ours)
            {
                PairMan m = see(a);
                men.Add(m); mine.Add(a.Index);
                left = Math.Min(left, m.X); right = Math.Max(right, m.X); down = Math.Min(down, m.Y); up = Math.Max(up, m.Y);
            }
            foreach (Agent a in mission.Agents)
            {
                if (!a.IsHuman || !a.IsActive() || a.Team == null || mine.Contains(a.Index)) continue;
                Vec2 at = a.Position.AsVec2;
                if (at.x < left - AroundM || at.x > right + AroundM || at.y < down - AroundM || at.y > up + AroundM) continue;
                men.Add(Other(mission, a, at));
            }

            _answers.Clear();
            var wanted = new Dictionary<int, int>();
            foreach (Paired p in _pairing.Update(men, now))
            {
                _answers[p.Man] = p;
                wanted[p.Man] = p.Opponent >= 0 ? p.Opponent : p.Watches;
                _log.Paired(mode, p.Role, p.Changed, p.Ended, p.Began);
            }
            Carry(mission, _targeting.Next(wanted), now);
            foreach (Agent a in ours) Keeps(mode, a, now);
        }

        /// <summary>Notes it when the game chose someone else for a man of ours, and sets his target again.</summary>
        public void Keeps(string mode, Agent me, float now)
        {
            // Our own choice may take the engine a moment.
            if (!_held.TryGetValue(me.Index, out Held h) || now - h.Since < Tuning.PairsEvery || !h.Target.IsActive() || ReferenceEquals(Real(me), h.Target)) return;
            _log.Overruled(mode);
            me.SetTargetAgent(h.Target);
            h.Since = now;
        }

        /// <summary>Everyone chooses by the game again: switched off, another mode, an error, or the battle is over.</summary>
        public void GiveAllBack(Mission mission)
        {
            if (_answers.Count == 0 && _targeting.Count == 0) return;
            Carry(mission, _targeting.All(), 0);
            _answers.Clear(); _held.Clear(); _orders.Clear();
            _pairing = new Pairing();
        }

        public void Gone(int man) { _targeting.Forget(man); _held.Remove(man); _answers.Remove(man); }

        private void Carry(Mission mission, List<(int Man, int Target)> orders, float now)
        {
            foreach ((int man, int target) in orders)
            {
                Agent a = mission.FindAgentWithIndex(man), foe = target < 0 ? null : mission.FindAgentWithIndex(target);
                if (a == null || !a.IsActive()) { Gone(man); continue; }
                if (foe != null)
                {
                    a.SetAutomaticTargetSelection(false);
                    a.SetTargetAgent(foe);
                    _held[man] = new Held { Target = foe, Since = now };
                    continue;
                }
                _held.Remove(man);
                _targeting.Forget(man);
                // The game's own hunting party has set that switch for itself.
                if (!(a.Detachment is TaskForceDetachment)) a.SetAutomaticTargetSelection(true);
            }
        }

        /// <summary>A formation got another kind of order: its men look anew. Where they may go, their places say.</summary>
        private void NewOrders(List<Agent> ours)
        {
            foreach (IGrouping<Formation, Agent> f in ours.Where(a => a.Formation != null).GroupBy(a => a.Formation))
            {
                MovementOrder.MovementOrderEnum order = f.Key.GetReadonlyMovementOrderReference().OrderEnum;
                if (_orders.TryGetValue(f.Key, out MovementOrder.MovementOrderEnum was) && was != order) foreach (Agent a in f) _pairing.LetGo(a.Index);
                _orders[f.Key] = order;
            }
        }

        /// <summary>Someone we don't decide for: he counts for whom he fights.</summary>
        private static PairMan Other(Mission mission, Agent a, Vec2 at)
        {
            WeaponComponentData w = a.WieldedWeapon.IsEmpty ? null : a.WieldedWeapon.CurrentUsageItem;
            Agent foe = a.IsAIControlled ? Real(a) : Before(mission, a, at);
            return new PairMan
            {
                Id = a.Index, Side = (int)a.Team.Side, X = at.x, Y = at.y, Flees = a.IsRunningAway || a.IsRetreating(), Fit = a.HealthLimit > 0 ? Math.Min(1, a.Health / a.HealthLimit) : 1,
                ReachM = Distance.Reach(w == null || !w.IsMeleeWeapon ? 0 : w.WeaponLength / 100f), AttackedBy = -1, Fights = foe == null ? -1 : foe.Index
            };
        }

        /// <summary>Whom a player fights, only his look tells: the nearest enemy he faces.</summary>
        private static Agent Before(Mission mission, Agent me, Vec2 at)
        {
            Agent best = null;
            float least = PairingTuning.ContactM;
            Vec2 look = me.LookDirection.AsVec2;
            if (look.Normalize() < 0.01f) return null;
            foreach (Agent a in mission.Agents)
            {
                if (!a.IsHuman || !a.IsActive() || !a.IsEnemyOf(me)) continue;
                Vec2 to = a.Position.AsVec2 - at;
                float gap = to.Normalize();
                if (gap < least && Vec2.DotProduct(look, to) > 0.8f) { least = gap; best = a; }
            }
            return best;
        }

        /// <summary>Metres around our men within which everyone counts: farther than anybody gets before his opponent gives him up.</summary>
        private const float AroundM = 20f;
    }
}
