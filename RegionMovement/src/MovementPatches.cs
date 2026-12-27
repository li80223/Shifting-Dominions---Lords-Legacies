using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace RegionMovement
{
    /// <summary>
    /// The Harmony patches that put parties on region crossings:
    /// - after the game works out how far a party moves this tick, RegionMover decides the distance instead;
    /// - while a crossing is under way, the party's movement target is the crossing's point, whatever its orders say.
    /// Both run on the game's worker threads, one party per thread.
    /// </summary>
    public static class MovementPatches
    {
        private static ConditionalWeakTable<MobileParty, PartyMoveState> _states = new ConditionalWeakTable<MobileParty, PartyMoveState>();
        [ThreadStatic] private static PartyPath _path;
        [ThreadStatic] private static AiAwareness.DangerSense _danger;

        /// <summary>The first error raised on a worker thread, for the main thread to report.</summary>
        public static volatile string LastError;

        public static bool TryGetState(MobileParty party, out PartyMoveState state) => _states.TryGetValue(party, out state);

        public static void Reset() => _states = new ConditionalWeakTable<MobileParty, PartyMoveState>();

        public static void Apply(Harmony harmony)
        {
            Type t = typeof(MobileParty);
            var transpiler = new HarmonyMethod(typeof(MovementPatches), nameof(MoveDistanceTranspiler));
            harmony.Patch(Required(t, "ComputeNextMoveDistance"), transpiler: transpiler);
            harmony.Patch(Required(t, "ComputeNextMoveDistanceForArmyLeader"), transpiler: transpiler);
            harmony.Patch(Required(t, "GetTargetCampaignPosition"), postfix: new HarmonyMethod(typeof(MovementPatches), nameof(TargetPostfix)));
        }

        private static MethodInfo Required(Type t, string name) =>
            AccessTools.Method(t, name) ?? throw new MissingMethodException(t.Name, name);

        /// <summary>Before each return: AdjustMoveDistance(this, ref variables.NextMoveDistance).</summary>
        private static IEnumerable<CodeInstruction> MoveDistanceTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            Type cached = AccessTools.Inner(typeof(MobileParty), "CachedPartyVariables") ?? throw new MissingMemberException("MobileParty.CachedPartyVariables");
            FieldInfo field = AccessTools.Field(cached, "NextMoveDistance") ?? throw new MissingFieldException("CachedPartyVariables", "NextMoveDistance");
            MethodInfo adjust = AccessTools.Method(typeof(MovementPatches), nameof(AdjustMoveDistance));
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Ret)
                {
                    var first = new CodeInstruction(OpCodes.Ldarg_0);
                    ins.MoveLabelsTo(first); // jumps to the return now run the call first
                    yield return first;
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldflda, field);
                    yield return new CodeInstruction(OpCodes.Call, adjust);
                }
                yield return ins;
            }
        }

        public static void AdjustMoveDistance(MobileParty party, ref float distance)
        {
            RegionMap map = SubModule.Map;
            if (map == null || distance <= 0f) return;
            try
            {
                if (party.IsCurrentlyAtSea || party.IsTransitionInProgress || party.MapEvent != null || party.CurrentSettlement != null
                    || party.BesiegedSettlement != null || party.AttachedTo != null)
                {
                    if (_states.TryGetValue(party, out PartyMoveState idle)) idle.Transit = null;
                    return;
                }

                bool hasTarget = false, isPoint = false;
                Vec2 target = default;
                if (party.PartyMoveMode == MoveModeType.Point)
                {
                    // Trips to the water's edge are the game's: a crossing's points are always on land.
                    CampaignVec2 point = party.MoveTargetPoint;
                    target = point.ToVec2();
                    hasTarget = isPoint = point.IsOnLand;
                }
                else if (party.PartyMoveMode == MoveModeType.Party && party.MoveTargetParty != null && party.MoveTargetParty.Party.IsValid)
                {
                    target = party.MoveTargetParty.Position.ToVec2();
                    hasTarget = !party.MoveTargetParty.IsCurrentlyAtSea;
                }

                PartyMoveState state = _states.GetOrCreateValue(party);
                if (!state.HasSeed)
                {
                    state.Seed = StableHash(party.StringId);
                    state.HasSeed = true;
                }
                PartyPath path = _path ?? (_path = new PartyPath());
                path.Party = party;
                // Parties on their way to a place steer around enemies they have seen. The player picks their own road.
                AiAwareness.DangerSense danger = null;
                if (isPoint && !party.IsMainParty)
                {
                    danger = _danger ?? (_danger = new AiAwareness.DangerSense());
                    danger.Party = party;
                }
                Vec2 pos = party.Position.ToVec2();
                if (RegionMover.Step(map, state, state.Seed, pos.x, pos.y, party.CurrentNavigationFace.FaceIndex, hasTarget, target.x, target.y, isPoint,
                                     distance, path, out double move, danger))
                    distance = (float)move;
                path.Party = null;
            }
            catch (Exception e)
            {
                if (LastError == null) LastError = party.Name + ": " + e;
            }
        }

        /// <summary>The same number for the same party every session (string.GetHashCode can change between runs).</summary>
        private static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                if (s != null) foreach (char c in s) h = (h ^ c) * 16777619;
                return (int)h;
            }
        }

        private static void TargetPostfix(MobileParty __instance, ref CampaignVec2 finalTargetPosition, ref bool forceNoPathMode)
        {
            if (SubModule.Map == null || !_states.TryGetValue(__instance, out PartyMoveState state)) return;
            Transit t = state.Transit;
            if (t == null) return;
            finalTargetPosition = new CampaignVec2(new Vec2((float)t.WX, (float)t.WY), true);
            forceNoPathMode = false;
        }

        /// <summary>Walking length along the game's current path when it leads to the point, else the straight line.</summary>
        private sealed class PartyPath : IPathLength
        {
            public MobileParty Party;

            public double RemainingTo(double x, double y)
            {
                Vec2 pos = Party.Position.ToVec2();
                NavigationPath path = Party.Path;
                int begin = Party.PathBegin;
                if (path != null && path.Size > 0 && begin < path.Size)
                {
                    Vec2 last = path[path.Size - 1];
                    if ((last.x - x) * (last.x - x) + (last.y - y) * (last.y - y) < 0.25)
                    {
                        double length = 0;
                        Vec2 prev = pos;
                        for (int i = begin; i < path.Size; i++)
                        {
                            length += (path[i] - prev).Length;
                            prev = path[i];
                        }
                        return length;
                    }
                }
                return Math.Sqrt((pos.x - x) * (pos.x - x) + (pos.y - y) * (pos.y - y));
            }
        }
    }
}
