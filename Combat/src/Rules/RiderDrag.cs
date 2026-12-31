// Pure game-free rules for a foot soldier seizing and dragging a rider off horseback (paired with Damage's IRiderDrag).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OverhaulCombat
{
    /// <summary>Combat-side mirror of Overhaul.Contracts.RiderPull so src/Rules stays free of contract/game references.</summary>
    public enum DragOutcome { None, NotPossible, TooFast, HoldsOn, NeedsHelp, Off }

    /// <summary>Result returned by Damage's IRiderDrag (Pull or Ask) through Hooks.</summary>
    public readonly struct DragAnswer
    {
        public readonly DragOutcome Outcome;
        public readonly float Progress;

        public DragAnswer(DragOutcome outcome, float progress)
        {
            Outcome = outcome; Progress = progress;
        }
    }

    /// <summary>Why a rider drag could not begin or why an active drag ended.</summary>
    public enum DragEnd { None, Released, TooFar, TooFast, Winded, Struck, NotPossible, TimedOut, Unhorsed }

    /// <summary>One mounted enemy as seen by a footman considering seizing him.</summary>
    public struct DragTarget
    {
        public int Agent;
        /// <summary>Metres from middle to middle, cosine of how centered he is in front, and his mount's speed in m/s.</summary>
        public float Gap, Facing, HorseSpeed;
        /// <summary>How many footmen are already pulling at this rider.</summary>
        public int CurrentDraggers;
    }

    /// <summary>Outcome of one tick of an active rider drag.</summary>
    public readonly struct DragStepResult
    {
        public readonly bool Active;
        public readonly float BreathCost;
        public readonly DragOutcome Outcome;
        public readonly float Progress;
        public readonly DragEnd Ended;

        public DragStepResult(bool active, float breathCost, DragOutcome outcome, float progress, DragEnd ended)
        {
            Active = active; BreathCost = breathCost; Outcome = outcome; Progress = progress; Ended = ended;
        }
    }

    /// <summary>Stateless rules for picking a mounted target, scaling pull strength, AI joining, and formatting HUD text.</summary>
    public static class RiderDrag
    {
        /// <summary>Checks whether a footman may start dragging a rider right now. Returns DragEnd.None when allowed.</summary>
        public static DragEnd CanStart(float gap, float facing, float horseSpeed, float breath, int currentDraggers, bool busy, bool onCooldown)
        {
            if (busy || onCooldown || currentDraggers >= RiderDragTuning.MaxDraggersPerRider) return DragEnd.NotPossible;
            if (breath < RiderDragTuning.StartBreathMin) return DragEnd.Winded;
            if (gap > RiderDragTuning.StartReachM || facing < RiderDragTuning.FacingMin) return DragEnd.TooFar;
            if (horseSpeed > RiderDragTuning.MaxHorseSpeed) return DragEnd.TooFast;
            return DragEnd.None;
        }

        /// <summary>
        /// Picks the best mounted target to seize: the locked rider if eligible, otherwise the nearest eligible rider.
        /// Returns the index into riders, or -1 when nobody can be seized.
        /// </summary>
        public static int Pick(IReadOnlyList<DragTarget> riders, int locked)
        {
            if (riders == null) return -1;
            int best = -1;
            for (int i = 0; i < riders.Count; i++)
            {
                DragTarget r = riders[i];
                if (r.Gap > RiderDragTuning.StartReachM || r.Facing < RiderDragTuning.FacingMin
                    || r.HorseSpeed > RiderDragTuning.MaxHorseSpeed || r.CurrentDraggers >= RiderDragTuning.MaxDraggersPerRider)
                    continue;
                if (r.Agent == locked) return i;
                if (best < 0 || r.Gap < riders[best].Gap) best = i;
            }
            return best;
        }

        /// <summary>
        /// Pull strength passed to IRiderDrag.Pull (0 to 2; 1 = average fresh man).
        /// Combat accounts for breath and strength branch; Damage accounts for wounds.
        /// </summary>
        public static float Strength(float breathShare, float skillStrength = 0f)
        {
            float breath = Clamp01(breathShare);
            float skill = Clamp01(skillStrength);
            float tiredFactor = RiderDragTuning.StrengthTiredFloor + (1f - RiderDragTuning.StrengthTiredFloor) * breath;
            float raw = (RiderDragTuning.StrengthBase + RiderDragTuning.StrengthFromSkill * skill) * tiredFactor;
            return Math.Max(0f, Math.Min(RiderDragTuning.StrengthMax, raw));
        }

        /// <summary>
        /// The strength an AI soldier can count on before he takes hold: what he has left near the end of a long pull, not his first tug.
        /// Damage's answer assumes a steady pull, while Combat drains his breath and ends the pull after MaxHoldSeconds.
        /// </summary>
        public static float PlannedStrength(float breathShare, float skillStrength = 0f) =>
            Strength(Clamp01(breathShare) - RiderDragTuning.BreathPerSecond * RiderDragTuning.SoldierPlansForSeconds / Tuning.BreathFull, skillStrength);

        /// <summary>
        /// The strength to ask Damage about for a soldier who would be the first at a rider: his own and that of the men beside him who can join,
        /// up to MaxDraggersPerRider. At most StrengthMax, because Damage counts no more than that for one question.
        /// </summary>
        public static float TeamStrength(float own, IReadOnlyList<float> beside)
        {
            float all = own;
            for (int i = 0; beside != null && i < beside.Count && i < RiderDragTuning.MaxDraggersPerRider - 1; i++) all += beside[i];
            return Math.Max(0f, Math.Min(RiderDragTuning.StrengthMax, all));
        }

        /// <summary>Whether an AI foot soldier near a slow/halted rider should initiate or join a drag.</summary>
        /// <param name="askOutcome">For the first man, Damage's answer to TeamStrength: NeedsHelp then means that the men beside him don't suffice either.</param>
        public static bool SoldierShouldPull(DragOutcome askOutcome, float breathShare, int currentDraggers, bool allyPulling, bool weaponIneffective)
        {
            if (breathShare < RiderDragTuning.SoldierMinBreathShare || currentDraggers < 0 || currentDraggers >= RiderDragTuning.MaxDraggersPerRider)
                return false;
            if (askOutcome == DragOutcome.HoldsOn) return allyPulling || weaponIneffective;
            if (askOutcome == DragOutcome.NeedsHelp) return allyPulling || (weaponIneffective && currentDraggers > 0);
            return false;
        }

        /// <summary>
        /// Picks a mounted target for an AI foot soldier: prioritizes an eligible rider already being dragged (to pile on),
        /// otherwise falls back to an undragged eligible rider only when the soldier's weapon is ineffective against heavy riders.
        /// Returns the index into riders, or -1 when none qualifies.
        /// </summary>
        public static int PickForSoldier(IReadOnlyList<DragTarget> riders, int preferred, bool weaponIneffective)
        {
            if (riders == null) return -1;
            int bestHelper = -1, bestSolo = -1;
            for (int i = 0; i < riders.Count; i++)
            {
                DragTarget r = riders[i];
                if (r.Gap > RiderDragTuning.StartReachM || r.Facing < RiderDragTuning.FacingMin
                    || r.HorseSpeed > RiderDragTuning.MaxHorseSpeed || r.CurrentDraggers >= RiderDragTuning.MaxDraggersPerRider)
                    continue;
                if (r.CurrentDraggers > 0)
                {
                    if (bestHelper < 0 || (r.Agent == preferred && riders[bestHelper].Agent != preferred)
                        || (riders[bestHelper].Agent != preferred && r.Gap < riders[bestHelper].Gap))
                        bestHelper = i;
                }
                else if (weaponIneffective)
                {
                    if (bestSolo < 0 || (r.Agent == preferred && riders[bestSolo].Agent != preferred)
                        || (riders[bestSolo].Agent != preferred && r.Gap < riders[bestSolo].Gap))
                        bestSolo = i;
                }
            }
            return bestHelper >= 0 ? bestHelper : bestSolo;
        }

        /// <summary>Concise player-facing status text for an active or recently ended drag.</summary>
        public static string Say(bool active, DragOutcome outcome, float progress, DragEnd ended)
        {
            if (active)
            {
                int pct = (int)Math.Round(Clamp01(progress) * 100f);
                string pctText = pct.ToString(CultureInfo.InvariantCulture) + "%";
                switch (outcome)
                {
                    case DragOutcome.NeedsHelp: return "Needs help (" + pctText + ")";
                    case DragOutcome.TooFast: return "Horse pulling away";
                    case DragOutcome.HoldsOn: return "Pulling rider: " + pctText;
                    default: return "Seizing rider";
                }
            }
            switch (ended)
            {
                case DragEnd.Unhorsed: return "Unhorsed!";
                case DragEnd.TooFast: return "Horse broke free";
                case DragEnd.TooFar: return "Lost grip";
                case DragEnd.Winded: return "Too winded to hold on";
                case DragEnd.Struck: return "Grip broken";
                case DragEnd.TimedOut: return "Could not unhorse";
                default: return "";
            }
        }

        internal static float Clamp01(float value) => value <= 0f ? 0f : value >= 1f ? 1f : value;
    }

    /// <summary>Per-attacker state machine for seizing and dragging one mounted enemy over multiple ticks.</summary>
    public sealed class RiderDragSession
    {
        private float _tooFastSeconds;

        public bool Active { get; private set; }
        public int Rider { get; private set; } = -1;
        public float StartedAt { get; private set; } = float.NegativeInfinity;
        public float Progress { get; private set; }
        public DragOutcome LastOutcome { get; private set; }
        public DragEnd LastEnd { get; private set; }
        public float EndedAt { get; private set; } = float.NegativeInfinity;

        /// <summary>True while waiting out the post-drag cooldown. Resets cleanly if the mission clock restarts.</summary>
        public bool OnCooldown(float now)
        {
            if (float.IsNegativeInfinity(EndedAt)) return false;
            if (now < EndedAt) { Reset(); return false; }
            return now - EndedAt < RiderDragTuning.CooldownSeconds;
        }

        /// <summary>Attempts to begin dragging the given rider. Returns false and populates reason when refused.</summary>
        public bool TryStart(int rider, float gap, float facing, float horseSpeed, float breath, int currentDraggers, bool busy, float now, out DragEnd reason)
        {
            if (Active) { reason = DragEnd.NotPossible; return false; }
            reason = RiderDrag.CanStart(gap, facing, horseSpeed, breath, currentDraggers, busy, OnCooldown(now));
            if (reason != DragEnd.None) return false;
            Active = true;
            Rider = rider;
            StartedAt = now;
            Progress = 0f;
            LastOutcome = DragOutcome.None;
            LastEnd = DragEnd.None;
            _tooFastSeconds = 0f;
            return true;
        }

        /// <summary>Advances an active drag by one tick using the latest geometry, breath, and IRiderDrag.Pull outcome.</summary>
        public DragStepResult Step(float dt, float gap, float breath, DragOutcome outcome, float progress, float now)
        {
            if (!Active) return new DragStepResult(false, 0f, LastOutcome, Progress, DragEnd.None);
            if (now < StartedAt) { Reset(); return new DragStepResult(false, 0f, DragOutcome.None, 0f, DragEnd.NotPossible); }

            float step = Math.Max(0f, Math.Min(RiderDragTuning.MaxTickSeconds, dt));
            float cost = RiderDragTuning.BreathPerSecond * step;

            if (outcome == DragOutcome.Off)
            {
                Progress = 1f;
                LastOutcome = DragOutcome.Off;
                Finish(DragEnd.Unhorsed, now);
                return new DragStepResult(false, cost, DragOutcome.Off, 1f, DragEnd.Unhorsed);
            }
            if (outcome == DragOutcome.NotPossible)
            {
                Finish(DragEnd.NotPossible, now);
                return new DragStepResult(false, 0f, DragOutcome.NotPossible, Progress, DragEnd.NotPossible);
            }
            if (gap > RiderDragTuning.HoldBreakM)
            {
                Finish(DragEnd.TooFar, now);
                return new DragStepResult(false, cost, outcome, Progress, DragEnd.TooFar);
            }
            if (outcome == DragOutcome.TooFast)
            {
                _tooFastSeconds += step;
                LastOutcome = DragOutcome.TooFast;
                Progress = RiderDrag.Clamp01(progress);
                if (_tooFastSeconds >= RiderDragTuning.TooFastGraceSeconds)
                {
                    Finish(DragEnd.TooFast, now);
                    return new DragStepResult(false, cost, DragOutcome.TooFast, Progress, DragEnd.TooFast);
                }
            }
            else
            {
                _tooFastSeconds = 0f;
                LastOutcome = outcome;
                Progress = RiderDrag.Clamp01(progress);
            }

            if (breath - cost < RiderDragTuning.HoldBreathMin)
            {
                Finish(DragEnd.Winded, now);
                return new DragStepResult(false, cost, LastOutcome, Progress, DragEnd.Winded);
            }
            if (now - StartedAt >= RiderDragTuning.MaxHoldSeconds)
            {
                Finish(DragEnd.TimedOut, now);
                return new DragStepResult(false, cost, LastOutcome, Progress, DragEnd.TimedOut);
            }

            return new DragStepResult(true, cost, LastOutcome, Progress, DragEnd.None);
        }

        /// <summary>Ends an active drag because the attacker let go intentionally.</summary>
        public void Release(float now)
        {
            if (Active) Finish(DragEnd.Released, now);
        }

        /// <summary>Interrupts an active drag (e.g., attacker was struck or fell).</summary>
        public void Interrupt(DragEnd reason, float now)
        {
            if (Active) Finish(reason == DragEnd.None ? DragEnd.Struck : reason, now);
        }

        /// <summary>Returns the HUD status line while pulling or briefly after ending; empty otherwise.</summary>
        public string StatusLine(float now)
        {
            if (Active) return RiderDrag.Say(true, LastOutcome, Progress, DragEnd.None);
            if (LastEnd != DragEnd.None && now >= EndedAt && now - EndedAt < RiderDragTuning.StatusStaysSeconds)
                return RiderDrag.Say(false, LastOutcome, Progress, LastEnd);
            return "";
        }

        /// <summary>Clears all state for a new battle.</summary>
        public void Reset()
        {
            Active = false;
            Rider = -1;
            StartedAt = float.NegativeInfinity;
            Progress = 0f;
            LastOutcome = DragOutcome.None;
            LastEnd = DragEnd.None;
            EndedAt = float.NegativeInfinity;
            _tooFastSeconds = 0f;
        }

        private void Finish(DragEnd reason, float now)
        {
            Active = false;
            Rider = -1;
            LastEnd = reason;
            EndedAt = now;
            _tooFastSeconds = 0f;
        }
    }
}
