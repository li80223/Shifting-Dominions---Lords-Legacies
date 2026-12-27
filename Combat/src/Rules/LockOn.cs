using System;
using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>An enemy the player could lock on to, as seen from the player.</summary>
    public readonly struct TargetView
    {
        public readonly int Agent;
        public readonly float Distance;
        /// <summary>Angle away from where the player looks, either side, in radians.</summary>
        public readonly float Angle;
        public readonly bool Visible;
        public readonly bool AttackingPlayer;
        /// <summary>Angle between his outline and the dot in the middle of the screen, in radians; 0 = the dot is on him. See DotSight.</summary>
        public readonly float FromDot;

        public TargetView(int agent, float distance, float angle, bool visible, bool attackingPlayer, float fromDot = float.PositiveInfinity)
        {
            FromDot = fromDot;
            Agent = agent; Distance = distance; Angle = angle; Visible = visible; AttackingPlayer = attackingPlayer;
        }
    }

    /// <summary>
    /// The player's combat-ready stance and which enemy he is locked on to. He can enter the ready stance with nobody nearby
    /// (or with a ranged weapon, where aim stays free), and lock or cycle targets within reach without leaving stance.
    /// </summary>
    public sealed class LockOn
    {
        public const int None = -1;

        private readonly HashSet<int> _visited = new HashSet<int>();
        private float _hidden;

        /// <summary>In the combat-ready or shooting stance, with or without a locked enemy.</summary>
        public bool Ready { get; private set; }
        public int Target { get; private set; } = None;
        public bool Locked => Target != None;

        /// <summary>He has hold of this man: the camera stays on him.</summary>
        public void On(int agent) { Ready = true; if (Target != agent) { Target = agent; _hidden = 0f; } }

        /// <summary>
        /// Tap Q in stance mode: toggles the ready stance on or off. Entering with a melee weapon auto-locks the enemy under the dot
        /// (or the best one around when there is no dot); ranged weapons enter untargeted shooting stance.
        /// </summary>
        public bool Toggle(IReadOnlyList<TargetView> views, bool wide, bool canLockTarget = true)
        {
            if (Ready) { Release(); return true; }
            Ready = true;
            _hidden = 0;
            _visited.Clear();
            if (!canLockTarget) return true;
            int next = UnderDot(views, None);
            if (!Take(next) && wide) Acquire(views);
            return true;
        }

        /// <summary>
        /// Hold Q in stance mode: enters ready stance if needed and locks or cycles targets without leaving stance.
        /// With a ranged weapon, enters shooting stance with free aim and no target lock.
        /// </summary>
        public bool Hold(IReadOnlyList<TargetView> views, bool canLockTarget = true)
        {
            Ready = true;
            if (!canLockTarget) { DropTarget(); return false; }
            if (!Locked)
            {
                int under = UnderDot(views, None);
                return Take(under) || Acquire(views);
            }
            return Switch(views);
        }

        /// <summary>
        /// Tap on the lock-on key (middle mouse) in the stance: only the lock, never the stance. So one can fight on without a target; Q leaves the stance.
        /// </summary>
        /// <returns>False when there was nobody to lock on to.</returns>
        public bool TapLock(IReadOnlyList<TargetView> views, bool wide)
        {
            if (Locked) { DropTarget(); return true; }
            return Take(UnderDot(views, None)) || wide && Acquire(views);
        }

        /// <summary>Drops only the locked enemy and keeps the ready stance (e.g. target out of range or switching to a bow).</summary>
        public void DropTarget()
        {
            Target = None;
            _hidden = 0;
            _visited.Clear();
        }

        /// <summary>
        /// The key was tapped, and the dot decides (legacy non-stance mode). Not locked: the enemy under it, or nearest to it within a small angle.
        /// Locked: releases, unless the dot has left him and is on somebody else, whom it takes.
        /// </summary>
        /// <param name="wide">There is no dot to aim with: with nobody in the middle of the view, take the best one around it.</param>
        /// <returns>False when there was nobody to lock on to.</returns>
        public bool Tap(IReadOnlyList<TargetView> views, bool wide)
        {
            int next = UnderDot(views, Target);
            if (!Locked) return Take(next) || wide && Acquire(views);
            if (next == Target || next == None) { Release(); return true; }
            _visited.Clear();
            return Take(next);
        }

        /// <summary>Whom a tap would be about, None for nobody. The locked man comes first as long as the dot is near him, so that releasing him never takes another by mistake.</summary>
        public static int UnderDot(IReadOnlyList<TargetView> views, int locked)
        {
            int best = None;
            float nearest = 0f, off = 0f;
            for (int i = 0; i < views.Count; i++)
            {
                TargetView v = views[i];
                if (!(v.FromDot <= Choices.DotAngle)) continue;
                if (v.Agent == locked) return locked;
                if (!v.Visible || v.Distance > Tuning.LockRange || v.Angle > Tuning.LockHalfAngle) continue;
                // Of two under the dot, the one in front.
                if (best != None && (v.FromDot > off || v.FromDot == off && v.Distance >= nearest)) continue;
                best = v.Agent;
                off = v.FromDot;
                nearest = v.Distance;
            }
            return best;
        }

        /// <summary>Locks the best target; false when there is none.</summary>
        public bool Acquire(IReadOnlyList<TargetView> views)
        {
            _visited.Clear();
            return Take(Best(views, null));
        }

        /// <summary>Releases the target and takes the next one. With nobody else around the lock stays.</summary>
        public bool Switch(IReadOnlyList<TargetView> views)
        {
            if (!Locked) return Acquire(views);
            int current = Target;
            _visited.Add(current);
            int next = Best(views, _visited);
            if (next == None)
            {
                _visited.Clear();
                _visited.Add(current);
                next = Best(views, _visited);
            }
            return next != None && Take(next);
        }

        public void Release()
        {
            Ready = false;
            Target = None;
            _hidden = 0;
            _visited.Clear();
        }

        /// <summary>
        /// Call every tick with the current target, or null when it is dead or gone. False when the target lock just broke;
        /// in stance mode Ready stays true so the fighter drops into untargeted ready stance instead of losing his guard.
        /// </summary>
        public bool Keep(TargetView? target, float dt, bool keepStance = false)
        {
            if (!Locked) return true;
            if (target == null || target.Value.Distance > Tuning.LockBreakRange)
            {
                if (keepStance) DropTarget(); else Release();
                return false;
            }
            _hidden = target.Value.Visible ? 0 : _hidden + dt;
            if (_hidden <= Tuning.LockHiddenGrace) return true;
            if (keepStance) DropTarget(); else Release();
            return false;
        }

        private bool Take(int agent)
        {
            if (agent == None) return false;
            Ready = true;
            Target = agent;
            _hidden = 0;
            return true;
        }

        private static int Best(IReadOnlyList<TargetView> views, HashSet<int> skip)
        {
            int best = None;
            float bestScore = float.MaxValue;
            for (int i = 0; i < views.Count; i++)
            {
                TargetView v = views[i];
                if (!v.Visible || v.Distance > Tuning.LockRange || v.Angle > Tuning.LockHalfAngle) continue;
                if (skip != null && skip.Contains(v.Agent)) continue;
                float score = v.Distance + v.Angle * Tuning.MetresPerRadian - (v.AttackingPlayer ? Tuning.ThreatBonus : 0f);
                if (score >= bestScore) continue;
                best = v.Agent;
                bestScore = score;
            }
            return best;
        }
    }

    /// <summary>What the dot in the middle of the screen says: what a tap on the lock key would do.</summary>
    public enum DotSign { Hidden, Nobody, Enemy, Locked }

    /// <summary>Where the dot is on a man. A camera never leans sideways, so he stands upright in its view.</summary>
    public static class DotSight
    {
        /// <summary>Radians from the dot to his outline, 0 when it is on him. All in metres as the camera sees it: to the right, up, and ahead.</summary>
        public static float Off(float right, float feetUp, float feetAhead, float headUp, float headAhead)
        {
            float ahead = (feetAhead + headAhead) * 0.5f;
            if (!(ahead > 0.1f)) return float.PositiveInfinity;
            double aside = Math.Atan2(Math.Max(0f, Math.Abs(right) - Tuning.DotBodyHalfWidth), ahead);
            double feet = Math.Atan2(feetUp, Math.Max(0.1f, feetAhead)), head = Math.Atan2(headUp, Math.Max(0.1f, headAhead));
            double above = feet > 0 ? feet : head < 0 ? -head : 0;
            return (float)Math.Sqrt(aside * aside + above * above);
        }

        public static DotSign Sign(int locked, int under) => under != LockOn.None && under != locked ? DotSign.Enemy : locked != LockOn.None ? DotSign.Locked : DotSign.Nobody;
    }

    public enum KeyEvent { None, Tap, Hold }

    /// <summary>Tells a tap from a hold. A hold is reported once, while the key is still down.</summary>
    public sealed class HoldKey
    {
        private float _downFor = -1f;
        private bool _reported;

        public KeyEvent Update(bool down, float dt)
        {
            if (down)
            {
                _downFor = _downFor < 0f ? 0f : _downFor + dt;
                if (_reported || _downFor < Tuning.HoldTime) return KeyEvent.None;
                _reported = true;
                return KeyEvent.Hold;
            }
            bool tap = _downFor >= 0f && !_reported;
            _downFor = -1f;
            _reported = false;
            return tap ? KeyEvent.Tap : KeyEvent.None;
        }

        public void Reset() { _downFor = -1f; _reported = false; }
    }
}
