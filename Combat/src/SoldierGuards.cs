using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>
    /// The guards of soldiers on foot, by our own block. The main thread sees who strikes at whom and lets each man pick his side (SoldierEyes);
    /// his input, which the engine asks us about, then carries that side. The engine still decides when he strikes. Whether it obeys a guard it
    /// didn't plan itself, only the game can show, so the log counts it.
    /// </summary>
    public static class SoldierGuards
    {
        private sealed class Watch
        {
            public readonly SoldierEyes Eyes = new SoldierEyes();
            /// <summary>Only his own input touches it.</summary>
            public readonly GuardHold Hold = new GuardHold();
            /// <summary>For his input: he wants his guard up, on which side for the engine, where it shows it, and whether his enemy stands open.</summary>
            public volatile bool Alert, EnemyOpen = true, Asked;
            /// <summary>An enemy on foot is near enough to strike him. Otherwise, against riders and arrows, his guard stays the engine's.</summary>
            public volatile bool Near;
            public volatile int Side = (int)OverhaulCombat.Side.Up, Shown;
            public volatile int Intent;
            public volatile float IntentEnds = float.NegativeInfinity, IntentBegan = float.NegativeInfinity;
            public float ShownAt = float.NegativeInfinity, AskedAt = float.NaN;
            public int Attacker = -1;
            public Side Attack;
            public float How, Which;
            public bool Counted;

            // ---- Short blocks ----
            /// <summary>He has a weapon and no shield, so he doesn't stand behind it; a rider comes at him, whom he meets the engine's way.</summary>
            public volatile bool Short, Rider;
            /// <summary>His weapon is up for a block; he will block in a moment, and begins no blow before that.</summary>
            public volatile bool Blocking, Soon;
            public int LetGoBy = -1;
            public float PressAt = float.PositiveInfinity, LetGoAt, Weighed = float.NaN;

            // ---- Battle AI's choice of enemy ----
            public volatile int Enemy = -1, FocusIntent;
            public volatile float FocusEnds = float.NegativeInfinity;
            public volatile bool Face, OnEnemy;
            public GuardIntent Now(float now) => now < FocusEnds ? (GuardIntent)FocusIntent : now < IntentEnds ? (GuardIntent)Intent : GuardIntent.None;
        }

        private struct Threat { public Agent Attacker; public float Score; public int Foes; public bool Near, Rider; }

        private static readonly ConcurrentDictionary<int, Watch> All = new ConcurrentDictionary<int, Watch>();
        private static readonly Dictionary<int, Threat> Threats = new Dictionary<int, Threat>();
        private static int _focused, _tried, _asked, _shown, _defends, _struckAnyway;

        /// <summary>His guard is ours to turn: a soldier on foot with something to guard with.</summary>
        public static bool Fits(Agent man) => Features.OwnBlock && !man.IsMainAgent && man.IsHuman && man.IsActive() && man.MountAgent == null && Fighter.HasMeleeInHand(man);

        /// <summary>An enemy on foot is within melee threat range of this soldier. Safe on any thread.</summary>
        public static bool IsNearEnemy(int agent) => All.TryGetValue(agent, out Watch w) && w.Near;

        // ---- For other modules, main thread ----

        /// <returns>False when Combat can't steer him now.</returns>
        public static bool Wish(int agent, GuardIntent intent, float seconds)
        {
            Agent man = Mission.Current?.FindAgentWithIndex(agent);
            if (man == null || !Fits(man) || Grappling.Binds(agent) || !(seconds > 0f)) return false;
            Watch w = Of(agent);
            float now = Mission.Current.CurrentTime;
            if (w.Intent != (int)intent || now >= w.IntentEnds) { w.IntentBegan = now; if (intent == GuardIntent.DefendFirst) _defends++; }
            w.IntentEnds = now + Math.Min(seconds, Tuning.IntentMost);
            w.Intent = (int)intent;
            return true;
        }

        /// <summary>Whom he fights for the next moments, and how. Takes the place of a wish.</summary>
        public static bool Focus(int agent, int enemy, GuardIntent intent, bool face, float seconds)
        {
            Agent man = Mission.Current?.FindAgentWithIndex(agent), other = Mission.Current?.FindAgentWithIndex(enemy);
            if (man == null || other == null || !Fits(man) || !other.IsActive() || !other.IsEnemyOf(man) || Grappling.Binds(agent) || !(seconds > 0f)) return false;
            Watch w = Of(agent);
            float now = Mission.Current.CurrentTime;
            if (now >= w.FocusEnds || w.Enemy != enemy || w.FocusIntent != (int)intent)
            {
                w.IntentBegan = now;
                if (intent == GuardIntent.DefendFirst) _defends++;
                w.OnEnemy = ReferenceEquals(man.GetTargetAgent(), other);
                if (_focused++ < 200) TestLog.Write("focus: " + agent + " on " + enemy + ", " + intent + (face ? ", faces him" : ""));
            }
            w.Enemy = enemy;
            w.FocusIntent = (int)intent;
            w.Face = face;
            w.EnemyOpen = IsOpen(other);
            w.FocusEnds = now + Math.Min(seconds, Tuning.IntentMost);
            return true;
        }

        /// <summary>He was told only to defend.</summary>
        public static bool Defends(int agent, float now) => All.TryGetValue(agent, out Watch w) && w.Now(now) == GuardIntent.DefendFirst;

        public static void Unfocus(int agent) { if (All.TryGetValue(agent, out Watch w)) w.FocusEnds = float.NegativeInfinity; }

        /// <summary>He means to strike this man, by what Battle AI told him.</summary>
        public static bool Means(int agent, int enemy, float now) =>
            All.TryGetValue(agent, out Watch w) && now < w.FocusEnds && w.Enemy == enemy && (w.FocusIntent == (int)GuardIntent.Attack || w.FocusIntent == (int)GuardIntent.Threaten);

        /// <summary>He strikes at this man now, stands near enough to, or means to and is near.</summary>
        public static bool Attacks(Agent attacker, Agent victim, float now) => Foes.Counts((victim.Position - attacker.Position).Length,
            Fighter.Describe(attacker.WieldedWeapon, Fighter.WeaponOf(attacker)).LengthM, Fighter.Attacks(attacker), Means(attacker.Index, victim.Index, now));

        private static bool IsOpen(Agent enemy) => !Men.TryGetOpening(enemy.Index, out float open, out _) || open >= Tuning.IntentOpening;

        // ---- The engine's threads ----

        /// <summary>No kick and no bash: he should only defend, or his enemy isn't open yet. Only from Battle AI's focus.</summary>
        public static bool NoKick(int agent, float now) => All.TryGetValue(agent, out Watch w) && now < w.FocusEnds
            && (w.FocusIntent == (int)GuardIntent.DefendFirst || w.FocusIntent == (int)GuardIntent.Threaten && !w.EnemyOpen);

        /// <summary>What a soldier may do with his weapon now. He is in no blow of his own.</summary>
        /// <returns>False: his guard isn't ours.</returns>
        public static bool Input(Agent man, ref Flags flags, float now)
        {
            if (!Features.OwnBlock || !All.TryGetValue(man.Index, out Watch w)) return false;
            GuardIntent intent = w.Now(now);
            // Only the man he was given.
            if (now < w.FocusEnds && !w.OnEnemy) flags &= ~Flags.AttackMask;
            if (w.Short) { flags = ShapeShort(flags, intent, w.EnemyOpen, w.Blocking, w.Soon, w.Rider, (Side)w.Side); w.Asked = w.Blocking; return true; }
            flags = Shape(flags, intent, w.EnemyOpen, w.Alert, out bool guards);
            guards &= w.Near;
            w.Asked = guards;
            bool up = w.Hold.Ask(guards, (Side)w.Side, (Side)w.Shown, now);
            if (guards) flags = up ? (flags & ~Flags.DefendMask) | Flag((Side)w.Side) : flags & ~(Flags.DefendMask | Flags.DefendBlock);
            return true;
        }

        /// <summary>The guard he shows when he takes a swing back.</summary>
        public static Flags GuardOf(int agent) => Flag(All.TryGetValue(agent, out Watch w) ? (Side)w.Side : OverhaulCombat.Side.Up);

        /// <summary>
        /// Main thread. Does he take back the swing that he is drawing? Only when his enemy is no longer the man he was given, or when he has seen a blow let go at him
        /// that he can still block. A wish to defend, or the engine's to guard, stops the next swing and not this one.
        /// </summary>
        public static bool Breaks(Agent man, float now, out string why)
        {
            why = "";
            if (!Features.OwnBlock || !All.TryGetValue(man.Index, out Watch w)) return false;
            if (now < w.FocusEnds && !w.OnEnemy) { why = "the wrong man"; return true; }
            if (!w.Short || !w.Soon || w.LetGoBy < 0 || w.Weighed == w.LetGoAt) return false;
            w.Weighed = w.LetGoAt;
            why = "a blow comes from " + w.LetGoBy;
            return OneSwing.GivesWay(Fighter.SkillOf(man, Fighter.WeaponOf(man)), TaleWorlds.Core.MBRandom.RandomFloat);
        }

        /// <summary>Main thread: a soldier begins a swing. Written down when he was asked to defend only.</summary>
        public static void Strikes(Agent man, float now)
        {
            if (!All.TryGetValue(man.Index, out Watch w) || w.Now(now) != GuardIntent.DefendFirst) return;
            if (++_struckAnyway <= 60) TestLog.Write("defend first: " + man.Index + " begins a swing all the same, " + (now - w.IntentBegan).ToString("0.00") + " s after he was asked; it goes through");
        }

        /// <summary>Attack or guard, by what the engine wants, what he sees coming, and what others wish.</summary>
        public static Flags Shape(Flags flags, GuardIntent intent, bool enemyOpen, bool alert, out bool guards)
        {
            if (intent == GuardIntent.DefendFirst || intent == GuardIntent.Threaten && !enemyOpen) flags &= ~Flags.AttackMask;
            bool strikes = (flags & Flags.AttackMask) != 0;
            guards = !strikes && ((flags & (Flags.DefendMask | Flags.DefendBlock)) != 0 || alert && intent != GuardIntent.Attack);
            return flags;
        }

        /// <summary>The same without a standing guard: the engine's own is taken away, and only a block in time is shown. Against a rider it keeps its way.</summary>
        public static Flags ShapeShort(Flags flags, GuardIntent intent, bool enemyOpen, bool blocking, bool soon, bool rider, Side side)
        {
            if (intent == GuardIntent.DefendFirst || intent == GuardIntent.Threaten && !enemyOpen || blocking || soon && intent != GuardIntent.Attack) flags &= ~Flags.AttackMask;
            if (blocking) return (flags & ~(Flags.DefendMask | Flags.DefendBlock)) | Flag(side);
            return rider ? flags : flags & ~(Flags.DefendMask | Flags.DefendBlock);
        }

        private static Flags Flag(Side side) => side == Side.Left ? Flags.DefendLeft : side == Side.Right ? Flags.DefendRight : side == Side.Down ? Flags.DefendDown : Flags.DefendUp;

        // ---- Main thread ----

        private static Watch Of(int agent) => All.GetOrAdd(agent, _ => new Watch());

        public static void Tick(Mission mission)
        {
            if (!Features.OwnBlock) { if (!All.IsEmpty) All.Clear(); return; }
            float now = mission.CurrentTime;
            Threats.Clear();
            foreach (Agent attacker in mission.Agents)
            {
                if (!attacker.IsHuman || !attacker.IsActive() || Features.LeavesOut("soldiers' guards", attacker.Index)) continue;
                try { Threaten(attacker, now); }
                catch (Exception e) { Features.Skip("soldiers' guards", attacker.Index, e); }
            }
            foreach (var one in All)
            {
                try
                {
                    Agent man = mission.FindAgentWithIndex(one.Key);
                    if (man == null || !Fits(man) || Features.LeavesOut("soldiers' guards", one.Key)) { All.TryRemove(one.Key, out _); continue; }
                    See(man, one.Value, Threats.TryGetValue(one.Key, out Threat threat) ? threat : default, now);
                }
                catch (Exception e) { Features.Skip("soldiers' guards", one.Key, e); }
            }
        }

        /// <summary>Whom he strikes at, or may.</summary>
        private static void Threaten(Agent attacker, float now)
        {
                if (attacker.MountAgent != null)
                {
                    Agent prey = attacker.IsMainAgent ? PlayerControls.Facing : attacker.GetTargetAgent();
                    if (prey == null || !Fits(prey) || !prey.IsEnemyOf(attacker) || (prey.Position - attacker.Position).Length > RiderFar) return;
                    Threats.TryGetValue(prey.Index, out Threat ridden);
                    ridden.Rider = true;
                    Threats[prey.Index] = ridden;
                    return;
                }
                if (!Fighter.HasMeleeInHand(attacker)) return;
                if (Fits(attacker)) Of(attacker.Index);
                Agent victim = attacker.IsMainAgent ? PlayerControls.Facing : attacker.GetTargetAgent();
                if (victim == null || !Fits(victim) || !victim.IsEnemyOf(attacker)) return;
                float gap = (victim.Position - attacker.Position).Length;
                if (gap > Tuning.EyesFar) return;
                Threats.TryGetValue(victim.Index, out Threat threat);
                threat.Near = true;
                if (Attacks(attacker, victim, now)) threat.Foes++;
                Agent.ActionStage stage = attacker.GetCurrentActionStage(Fighter.UpperBody);
                bool lets = stage == Agent.ActionStage.AttackRelease;
                if (lets || stage == Agent.ActionStage.AttackReady || stage == Agent.ActionStage.AttackQuickReady)
                {
                    // A blow on its way matters more than one that is only drawn, and a near one more than a far one.
                    float score = (lets ? 0f : 10f) + gap;
                    if (threat.Attacker == null || score < threat.Score) { threat.Attacker = attacker; threat.Score = score; }
                }
                Threats[victim.Index] = threat;
        }

        /// <summary>Metres within which a rider's target meets him the engine's way.</summary>
        private const float RiderFar = 12f;

        /// <summary>A soldier's block: once for each blow that is let go at him, begun when he judges it will meet it.</summary>
        private static void Time(Agent man, Watch w, in Threat threat, bool stab, float now)
        {
            bool goes = threat.Attacker != null && threat.Attacker.GetCurrentActionStage(Fighter.UpperBody) == Agent.ActionStage.AttackRelease;
            if (!goes) { w.LetGoBy = -1; if (now > w.LetGoAt + 1f) w.PressAt = float.PositiveInfinity; }
            else if (w.LetGoBy != threat.Attacker.Index)
            {
                w.LetGoBy = threat.Attacker.Index;
                w.LetGoAt = now;
                float skill = Fighter.SkillOf(man, Fighter.WeaponOf(man)), tired = Men.TiredOf(man), wear = Men.WearOf(man).At(now);
                float quick = Hooks.FitnessOf(man.Index) * Exhaustion.GuardSpeed(tired);
                w.PressAt = SoldierTiming.Begins(now + Swings.Arrives(Men.SwingSpeedOf(threat.Attacker)), Fighter.GuardOf(man), skill, quick, wear, tired, Math.Max(1, threat.Foes),
                    TaleWorlds.Core.MBRandom.RandomFloat, TaleWorlds.Core.MBRandom.RandomFloat, stab);
            }
            bool near = threat.Attacker != null && Attacks(threat.Attacker, man, now) && (threat.Attacker.Position - man.Position).Length
                <= StepIn.Reach(Fighter.Describe(threat.Attacker.WieldedWeapon, Fighter.WeaponOf(threat.Attacker)).LengthM) + Tuning.FoeSpare;
            if (now >= w.PressAt && w.Alert && near && Fighter.SwingOf(man) == Swing.None && !man.IsInBeingStruckAction && !Men.IsOpen(man.Index, now) && !Grappling.Binds(man.Index) && !Sprints.Is(man.Index))
            {
                // Against a stab he has to move it aside; whoever sees it wrong lifts it.
                Side side = !stab ? w.Eyes.Side : w.Which < SoldierEyes.Right(Fighter.SkillOf(man, Fighter.WeaponOf(man)), Men.TiredOf(man), Math.Max(1, threat.Foes)) ? Side.Left : Side.Up;
                if (TimedBlocks.Press(man, side, now)) _tried++;
                w.PressAt = float.PositiveInfinity;
            }
            w.Soon = w.Alert && near && w.PressAt - now < Tuning.BlockSoon;
            ShortBlock block = TimedBlocks.Of(man, now);
            w.Blocking = block != null && block.Shows(now);
            // The engine meets a stab only on the stab's own side.
            if (w.Blocking) w.Side = (int)(stab && w.Alert ? w.Attack : block.Side);
        }

        /// <summary>Battle AI wants him to look at his enemy; a blow from someone else comes first.</summary>
        private static void Turn(Agent man, Watch w, in Threat threat, float now)
        {
            Agent enemy = Mission.Current.FindAgentWithIndex(w.Enemy);
            if (enemy == null || !enemy.IsActive()) { w.FocusEnds = float.NegativeInfinity; return; }
            w.OnEnemy = ReferenceEquals(man.GetTargetAgent(), enemy);
            w.EnemyOpen = IsOpen(enemy);
            if (!w.Face || Grappling.Binds(man.Index) || Committing.Frozen(man, out _) || threat.Attacker != null && !ReferenceEquals(threat.Attacker, enemy)) return;
            Vec3 to = enemy.Position - man.Position;
            if (to.Normalize() > 0.1f && Vec3.DotProduct(man.LookDirection, to) < FaceFrom) man.LookDirection = to;
        }

        /// <summary>Cosine: he looks at him well enough.</summary>
        private const float FaceFrom = 0.9f;

        private static void See(Agent man, Watch w, in Threat threat, float now)
        {
            bool stab = false;
            w.Short = TimedBlocks.For(man);
            w.Rider = threat.Rider;
            Side attack = Side.None;
            if (threat.Attacker != null)
            {
                Agent.UsageDirection direction = threat.Attacker.GetCurrentActionDirection(Fighter.UpperBody);
                attack = GuardDirection.ToSide(direction);
                stab = Fighter.IsStab(threat.Attacker, direction);
                if (w.Attacker != threat.Attacker.Index || w.Attack != attack || !w.Alert)
                {
                    w.Attacker = threat.Attacker.Index;
                    w.Attack = attack;
                    w.How = TaleWorlds.Core.MBRandom.RandomFloat;
                    w.Which = TaleWorlds.Core.MBRandom.RandomFloat;
                }
                w.Eyes.See(threat.Attacker.Index, attack, stab, Fighter.SkillOf(man, Fighter.WeaponOf(man)), Men.TiredOf(man), Math.Max(1, threat.Foes), w.How, w.Which, now);
            }
            w.Alert = w.Eyes.Alert(now);
            w.Near = threat.Near;
            // The engine meets a stab only on the stab's own side; whether it is turned aside, our rule says.
            w.Side = (int)(w.Eyes.SeesStab(now) && attack != Side.None ? attack : w.Eyes.Side);
            if (now < w.FocusEnds) Turn(man, w, threat, now);
            else if ((GuardIntent)w.Intent == GuardIntent.Threaten && now < w.IntentEnds) w.EnemyOpen = !(man.GetTargetAgent() is Agent enemy) || IsOpen(enemy);
            if (w.Short) Time(man, w, threat, stab, now); else w.Blocking = w.Soon = false;

            Agent.ActionStage stage = man.GetCurrentActionStage(Fighter.UpperBody);
            bool shows = stage == Agent.ActionStage.Defend || stage == Agent.ActionStage.DefendParry;
            w.Shown = (int)(shows ? GuardDirection.ToGuard(man.GetCurrentActionDirection(Fighter.UpperBody)) : Side.None);
            if (shows) w.ShownAt = now;
            // Did the engine raise the guard we asked for?
            if (!w.Asked) { w.AskedAt = float.NaN; w.Counted = false; }
            else if (float.IsNaN(w.AskedAt)) w.AskedAt = now;
            else if (!w.Counted && (shows || now - w.AskedAt > 0.4f)) { w.Counted = true; _asked++; if (shows) _shown++; }

            // What counts is his own side, but only while one sees him guard; letting go for a moment to turn it doesn't lower it.
            if (w.Short) { GuardMoves.Soldier(man, w.Blocking ? TimedBlocks.Of(man, now)?.Side ?? Side.None : w.Rider ? (Side)w.Shown : Side.None, now); return; }
            bool up = shows || w.Asked && now - w.ShownAt < Tuning.GuardUnseen;
            GuardMoves.Soldier(man, !up ? Side.None : w.Near ? w.Eyes.Side : (Side)w.Shown, now);
        }

        public static void Forget(int agent) => All.TryRemove(agent, out _);

        public static void Reset()
        {
            if (_asked > 0) TestLog.Write("soldiers' guards: asked for " + _asked + ", the engine showed " + _shown);
            All.Clear();
            Threats.Clear();
            if (_defends > 0) TestLog.Write("defend first: asked for " + _defends + " times, swings begun all the same: " + _struckAnyway);
            if (_tried > 0) TestLog.Write("soldiers' short blocks: " + _tried);
            _tried = _focused = _asked = _shown = _defends = _struckAnyway = 0;
        }
    }
}
