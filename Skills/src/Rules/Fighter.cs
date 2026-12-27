using System;
using System.Collections.Generic;

namespace OverhaulSkills.Rules
{
    /// <summary>When a knack counts. All of the conditions named must be met.</summary>
    [Flags]
    public enum When { Always = 0, NoShield = 1, Mounted = 2, OnFoot = 4, Hurt = 8, Fresh = 16, Running = 32, Stab = 64, Swing = 128, Head = 256 }

    /// <summary>
    /// What only the one who asks can know: the contract's SkillMoment, same names and values. Swing and Stab are blows with the weapon in
    /// hand, a couched lance is a stab. An arrow or javelin that lands, a kick and a horse's charge are neither.
    /// </summary>
    [Flags]
    public enum HitKind { None = 0, Swing = 1, Stab = 2, HeadHit = 4 }

    /// <summary>What he is doing at the moment an effect is asked for.</summary>
    public struct Moment
    {
        /// <summary>Kinds, as in WeaponSkills: the use in hand.</summary>
        public string Weapon, OffHand;
        public bool Mounted, Running;
        public HitKind HitKind;
        /// <summary>0 to 1.</summary>
        public float Health;

        public bool Meets(When when) =>
            ((when & When.NoShield) == 0 || !WeaponSkills.IsShield(OffHand) && !WeaponSkills.IsShield(Weapon)) && ((when & When.Mounted) == 0 || Mounted) && ((when & When.OnFoot) == 0 || !Mounted)
            && ((when & When.Hurt) == 0 || Health < Tuning.HurtBelow) && ((when & When.Fresh) == 0 || Health > Tuning.FreshAbove)
            && ((when & When.Running) == 0 || Running) && ((when & When.Stab) == 0 || (HitKind & HitKind.Stab) != 0) && ((when & When.Swing) == 0 || (HitKind & HitKind.Swing) != 0) && ((when & When.Head) == 0 || (HitKind & HitKind.HeadHit) != 0);
    }

    /// <summary>A man as other modules see him. Worked out once and never changed, so battle threads may share it.</summary>
    public sealed class Fighter
    {
        private readonly Perk[] _knacks;
        public readonly SkillSet Skills;
        public readonly float Athletics, Riding;
        public readonly Standing Standing;

        private Fighter(SkillSet skills, float athletics, float riding, Standing standing, Perk[] knacks)
        {
            Skills = skills; Athletics = athletics; Riding = riding; Standing = standing; _knacks = knacks;
        }

        public static Fighter Hero(SkillSet skills, float athletics, float riding, ICollection<string> perks)
        {
            var knacks = new List<Perk>();
            if (perks != null && Tuning.KnacksForDamage) foreach (Perk perk in PerkPlan.All) if (perk.Instead != Knack.None && perks.Contains(perk.Id)) knacks.Add(perk);
            return new Fighter(skills, athletics, riding, Branches.OfHero(perks), knacks.ToArray());
        }

        public static Fighter Soldier(SkillSet skills, float athletics, float riding, Kit kit) =>
            new Fighter(skills, athletics, riding, Branches.OfSoldier(athletics, riding, kit), new Perk[0]);

        /// <summary>With what he holds, in the game's points, 0 to about 330: the number everyone else gets from the game too.</summary>
        public float Skill(in Moment now) => Skills[WeaponSkills.InHand(now.Weapon, now.OffHand)];

        /// <summary>Every knack he has with this weapon, whether or not it counts now. For screens and reports; effects go through Change.</summary>
        public Knack KnacksWith(WeaponSkill inHand)
        {
            Knack all = Knack.None;
            foreach (Perk perk in _knacks) if (PerkPlan.WeaponOf(perk.Skill) == inHand) all |= perk.Instead;
            return all;
        }

        /// <summary>The knacks that count at this moment, with this weapon.</summary>
        public Knack Knacks(in Moment now)
        {
            WeaponSkill inHand = WeaponSkills.InHand(now.Weapon, now.OffHand);
            Knack all = Knack.None;
            foreach (Perk perk in _knacks) if (PerkPlan.WeaponOf(perk.Skill) == inHand && now.Meets(perk.When)) all |= perk.Instead;
            return all;
        }

        /// <summary>
        /// What branch and knack together change, for the owner of the effect to apply once, beside his own rule for skill. A share, or seconds
        /// for the two windows; 0 = nothing. The owner multiplies his figure by 1 + this share, or adds the seconds. Less than 0 = less of a time or
        /// a loss. Branch and knack are added, not multiplied, so that no pile of small gifts grows by itself.
        /// </summary>
        public float Change(Effect effect, in Moment now)
        {
            EffectRow row = Effects.Of(effect);
            if (row == null || row.NeedsHorse && !now.Mounted || !Fits(effect, now)) return 0f;
            float change = row.FromBranch * Share(row, now);
            if (row.Knack != Knack.None && (Knacks(now) & row.Knack) != 0) change += row.FromKnack;
            return change;
        }

        /// <summary>The game's loss of control in the saddle that is left for him, 0 to 1: 1 = all of it. For SaddleStrike, SaddleAim and SaddleReload.</summary>
        public float SaddleLoss(Effect effect, in Moment now) =>
            now.Mounted && (effect & Saddle) != 0 && Fits(effect, now) ? Effects.SaddleLoss(Riding) * Math.Max(0f, 1f + Change(effect, now)) : 0f;

        private const Effect Saddle = Effect.SaddleStrike | Effect.SaddleAim | Effect.SaddleReload;

        private static bool Fits(Effect effect, in Moment now)
        {
            WeaponSkill inHand = WeaponSkills.InHand(now.Weapon, now.OffHand);
            switch (effect)
            {
                // Without a blow by the weapon in hand it is an arrow that lands after he has drawn his sword, or a kick: no weapon's knack.
                case Effect.EdgeLoss: case Effect.GapChance: case Effect.KnockDown: case Effect.CloseLoss: return (now.HitKind & (HitKind.Swing | HitKind.Stab)) != 0;
                case Effect.DrawWeight: return inHand == WeaponSkill.Bow;
                case Effect.SaddleStrike: return inHand >= WeaponSkill.Blades && inHand <= WeaponSkill.Spears;
                case Effect.SaddleAim: case Effect.SaddleReload: return inHand >= WeaponSkill.Bow;
                default: return true;
            }
        }

        private float Share(EffectRow row, in Moment now)
        {
            // Javelins belong to neither riding branch, so both count for them.
            if ((row.Effect == Effect.SaddleAim || row.Effect == Effect.SaddleReload) && WeaponSkills.InHand(now.Weapon, now.OffHand) == WeaponSkill.Thrown)
                return Standing.Scout + Tuning.ShockForThrown * Standing.Shock;
            return Standing.Of(row.Branch);
        }
    }
}
