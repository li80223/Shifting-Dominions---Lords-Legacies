using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Men on the ground: getting up early. Damage says who lies there and decides what it means; we have the key, the breath and the soldiers' wish.
    /// Without its word (Hooks.Fallen) nothing here does anything. Main thread, but for May.
    /// </summary>
    public static class Grounds
    {
        public static readonly GroundLine Line = new GroundLine();

        private const float LookEvery = 0.1f, ThreatWithin = 3.5f;
        private static readonly Dictionary<int, RiseMind> Minds = new Dictionary<int, RiseMind>();
        private static Mission _mission;
        private static float _next;
        private static int _told;

        /// <summary>For Damage: this man can get up early by his own choice, so he may lie longer.</summary>
        public static bool May(int agent)
        {
            if (!Features.EarlyRise) return false;
            Agent man = Mission.Current?.FindAgentWithIndex(agent);
            if (man == null || !man.IsHuman || !man.IsActive()) return false;
            return man.IsMainAgent ? PlayerControls.On : Choices.SoldiersRise;
        }

        /// <summary>Combat brought a man down for so long, and Damage can't tell the time itself.</summary>
        public static void Fell(int agent, float seconds) { if (Mission.Current != null && Agent.Main?.Index == agent) Line.Fell(seconds, Mission.Current.CurrentTime); }

        /// <summary>He lies there and Damage tells more about it.</summary>
        public static bool Lies(Agent man) => Hooks.Fallen?.Invoke(man.Index)?.Down ?? false;

        /// <summary>He could get up now, and nobody holds him.</summary>
        public static bool CanRise(Agent man) => Features.EarlyRise && !Grappling.Binds(man.Index) && Hooks.Fallen?.Invoke(man.Index) is GroundState s && s.Down && s.MayAct;

        /// <summary>The player pressed the key. Without the breath it costs him stamina, like everything.</summary>
        public static void Press(Agent player, float now)
        {
            if (CanRise(player) && Rise(player, now)) TestLog.Write("you get up early");
        }

        private static bool Rise(Agent man, float now)
        {
            if (Hooks.Rise?.Invoke(man.Index) != true) return false;
            if (man.IsMainAgent) Exertion.Spend(Choices.RiseCost, now); else Men.Spend(man, Choices.RiseCost, now);
            return true;
        }

        public static void Tick(Mission mission)
        {
            if (!ReferenceEquals(mission, _mission)) { _mission = mission; _next = 0f; _told = 0; Minds.Clear(); }
            float now = mission.CurrentTime;
            if (now < _next || Hooks.Fallen == null || !Features.EarlyRise || !Choices.SoldiersRise) return;
            _next = now + LookEvery;
            try
            {
                foreach (Agent man in mission.Agents)
                {
                    if (!man.IsHuman || man.IsMainAgent || !man.IsActive() || Features.LeavesOut("getting up early", man.Index)) continue;
                    try { if (!Thinks(mission, man, now)) return; }
                    catch (Exception e) { Features.Skip("getting up early", man.Index, e); }
                }
            }
            catch (Exception e) { Features.TurnOff(ref Features.GetUp, "getting up early", e); }
        }

        /// <returns>False: Damage tells nothing about anybody.</returns>
        private static bool Thinks(Mission mission, Agent man, float now)
        {
                    if (!(Hooks.Fallen(man.Index) is GroundState state)) return false;
                    if (!state.Down) { Minds.Remove(man.Index); return true; }
                    if (!state.MayAct || Grappling.Binds(man.Index)) return true;
                    if (!Minds.TryGetValue(man.Index, out RiseMind mind)) Minds[man.Index] = mind = new RiseMind();
                    Men.TryGetStamina(man.Index, out float breath, out _, out _);
                    if (!mind.Wants(state, Fighter.AthleticsOf(man), breath, Grappling.IsStruckAt(mission, man, ThreatWithin), MBRandom.RandomFloat, now) || !Rise(man, now)) return true;
                    if (_told++ < 60) TestLog.Write(man.Index + " gets up early, breath " + (breath * 100f).ToString("0") + ", " + state.Seconds.ToString("0.0") + " s before his time");
                    return true;
        }
    }
}
