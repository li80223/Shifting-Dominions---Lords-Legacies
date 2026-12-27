using System;
using System.Collections.Generic;

namespace OverhaulSkills.Rules
{
    public enum Owner { Combat, Damage, Gear }

    /// <summary>
    /// Everything a branch or a knack can change. Each has one owner, and only he applies it. What a weapon skill, Athletics or Riding does
    /// by itself is not in here: those rules are the owners' own.
    /// </summary>
    [Flags]
    public enum Effect
    {
        None = 0,
        ParryWindow = 1, SweepWindow = 2, GuardSpeed = 4, GuardStrength = 8, GuardBreaking = 16, WindUp = 32, Recovery = 64, AttackBreath = 128,
        PushForce = 1 << 8, HoldForce = 1 << 9, ArmourBurden = 1 << 10, DrawWeight = 1 << 11, SprintSpeed = 1 << 12, StepReach = 1 << 13,
        BreathReturn = 1 << 14, BreakFree = 1 << 15, SaddleAim = 1 << 16,
        EdgeLoss = 1 << 17, GapChance = 1 << 18, KnockDown = 1 << 19, CloseLoss = 1 << 20, ThrownPower = 1 << 21,
        HorseSpeed = 1 << 22, ChargeForce = 1 << 23, Manoeuvre = 1 << 24, SaddleStrike = 1 << 25, SaddleReload = 1 << 26
    }

    /// <summary>One effect: who applies it, which branch gives it and how much, which knack gives it and how much.</summary>
    public sealed class EffectRow
    {
        public readonly Effect Effect;
        public readonly Owner Owner;
        public readonly Branch Branch;
        /// <summary>For a full branch. A share: 0.1 = a tenth more, -0.1 = a tenth less.</summary>
        public readonly float FromBranch;
        public readonly Knack Knack;
        /// <summary>For having the knack. A share too, except for the two windows, where it is seconds.</summary>
        public readonly float FromKnack;

        public EffectRow(Effect effect, Owner owner, Branch branch = Branch.None, float fromBranch = 0f, Knack knack = Knack.None, float fromKnack = 0f)
        {
            Effect = effect; Owner = owner; Branch = branch; FromBranch = fromBranch; Knack = knack; FromKnack = fromKnack;
        }

        public bool InSeconds => Effect == Effect.ParryWindow || Effect == Effect.SweepWindow;
        /// <summary>Only in the saddle, or felt only there.</summary>
        public bool NeedsHorse => Effect >= Effect.HorseSpeed || Effect == Effect.SaddleAim;
    }

    public static class Effects
    {
        /// <summary>The one table of effects. DESIGN.md §10.</summary>
        public static readonly IReadOnlyList<EffectRow> All = new[]
        {
            new EffectRow(Effect.ParryWindow, Owner.Combat, knack: Knack.Parry, fromKnack: Tuning.KnackParrySeconds),
            new EffectRow(Effect.SweepWindow, Owner.Combat, knack: Knack.Sweep, fromKnack: Tuning.KnackSweepSeconds),
            new EffectRow(Effect.GuardSpeed, Owner.Combat, Branch.Agility, Tuning.AgilityGuardSpeed, Knack.GuardSpeed, Tuning.KnackGuardSpeed),
            new EffectRow(Effect.GuardStrength, Owner.Combat, Branch.Strength, Tuning.StrengthGuard, Knack.GuardStrength, Tuning.KnackGuardStrength),
            new EffectRow(Effect.GuardBreaking, Owner.Combat, knack: Knack.GuardBreaking, fromKnack: Tuning.KnackGuardBreaking),
            new EffectRow(Effect.WindUp, Owner.Combat, knack: Knack.WindUp, fromKnack: Tuning.KnackWindUp),
            new EffectRow(Effect.Recovery, Owner.Combat, Branch.Agility, Tuning.AgilityRecovery, Knack.Recovery, Tuning.KnackRecovery),
            new EffectRow(Effect.AttackBreath, Owner.Combat, knack: Knack.Breath, fromKnack: Tuning.KnackBreath),

            new EffectRow(Effect.PushForce, Owner.Combat, Branch.Strength, Tuning.StrengthPush),
            new EffectRow(Effect.HoldForce, Owner.Combat, Branch.Strength, Tuning.StrengthHold),
            new EffectRow(Effect.ArmourBurden, Owner.Combat, Branch.Strength, Tuning.StrengthArmourBurden),
            // How heavy a bow he can draw. Gear works out what a man makes of a bow, and takes the branch in there.
            new EffectRow(Effect.DrawWeight, Owner.Gear, Branch.Strength, Tuning.StrengthDraw),
            new EffectRow(Effect.SprintSpeed, Owner.Combat, Branch.Agility, Tuning.AgilitySprint),
            new EffectRow(Effect.StepReach, Owner.Combat, Branch.Agility, Tuning.AgilityStep),
            new EffectRow(Effect.BreathReturn, Owner.Combat, Branch.Agility, Tuning.AgilityBreath),
            new EffectRow(Effect.BreakFree, Owner.Combat, Branch.Agility, Tuning.AgilityBreakFree),
            // One formula works out the spread of every shot, and it is Combat's. So the horse's part in it is, too.
            new EffectRow(Effect.SaddleAim, Owner.Combat, Branch.Scout, Tuning.BranchSaddle),

            new EffectRow(Effect.EdgeLoss, Owner.Damage, knack: Knack.Edge, fromKnack: Tuning.KnackEdge),
            new EffectRow(Effect.GapChance, Owner.Damage, knack: Knack.Gaps, fromKnack: Tuning.KnackGaps),
            new EffectRow(Effect.KnockDown, Owner.Damage, knack: Knack.KnockDown, fromKnack: Tuning.KnackKnockDown),
            new EffectRow(Effect.CloseLoss, Owner.Damage, knack: Knack.CloseReach, fromKnack: Tuning.KnackCloseReach),
            // Asked for only when a thrown weapon hits. By then he may hold something else, so his hands don't matter here.
            new EffectRow(Effect.ThrownPower, Owner.Damage, Branch.Strength, Tuning.StrengthThrown),
            new EffectRow(Effect.HorseSpeed, Owner.Damage, Branch.Shock, Tuning.ShockSpeed),
            new EffectRow(Effect.ChargeForce, Owner.Damage, Branch.Shock, Tuning.ShockCharge),
            new EffectRow(Effect.Manoeuvre, Owner.Damage, Branch.Scout, Tuning.ScoutManoeuvre),
            new EffectRow(Effect.SaddleStrike, Owner.Damage, Branch.Shock, Tuning.BranchSaddle, Knack.Saddle, Tuning.KnackSaddle),
            new EffectRow(Effect.SaddleReload, Owner.Damage, Branch.Scout, Tuning.BranchSaddle),
        };

        public static EffectRow Of(Effect effect)
        {
            foreach (EffectRow row in All) if (row.Effect == effect) return row;
            return null;
        }

        /// <summary>
        /// Whether a hero's Vigor still counts when he throws a man out of a hold. Until Combat has claimed the force of holds and throws from
        /// strength it does, or strong heroes would only get weaker; from then on it would count twice, through the Strong perk.
        /// </summary>
        public static bool VigorInThrow(Effect claimed) => !Tuning.VigorLeavesThrow || (claimed & Effect.HoldForce) == 0;

        /// <summary>
        /// How much of the game's loss of control in the saddle is left, 1 = all of it, before a branch or knack. In the game it is gone at
        /// riding 100, which leaves nothing for a branch to take away.
        /// </summary>
        public static float SaddleLoss(float riding) => Math.Max(0f, Math.Min(1f, 1f - riding / Tuning.SaddleLossEndsAt));

        /// <summary>What the loss does to the speed of swings and stabs, to drawing back and to reloading: a factor.</summary>
        public static float SaddleSpeed(float loss) => 1f - Tuning.SaddleSpeedLoss * loss;

        /// <summary>The same for the game's separate loss of damage. Off by default: a slower blow already hits softer.</summary>
        public static float SaddleDamage(float loss) => 1f - Tuning.SaddleDamageLoss * loss;
    }
}
