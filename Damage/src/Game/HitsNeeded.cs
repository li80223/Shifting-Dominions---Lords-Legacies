using System;
using System.Collections.Generic;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>Same order as HitsAnswer in the contract.</summary>
    public enum HitsAnswer { CannotSay, NoWeapon, Known }

    /// <summary>
    /// Before a blow: about how many clean, full hits this man needs to bring that one down, as he stands now. For player and soldiers alike. Changes
    /// nothing, and makes no garbage after the first question about a man. Main thread only.
    /// </summary>
    public static class HitsNeeded
    {
        private static readonly Forecast Guess = new Forecast();

        /// <summary>The same by the game's numbers for the two men, for another module.</summary>
        public static HitsAnswer TryGet(int attacker, int victim, out float hits)
        {
            Mission mission = Mission.Current;
            if (mission != null) return TryGet(mission.FindAgentWithIndex(attacker), mission.FindAgentWithIndex(victim), out hits);
            hits = 0f;
            return HitsAnswer.CannotSay;
        }

        /// <param name="hits">1 to 100; 100 = as good as never. Only with Known.</param>
        public static HitsAnswer TryGet(Agent attacker, Agent victim, out float hits)
        {
            hits = 0f;
            try
            {
                if (attacker == null || victim == null || ReferenceEquals(attacker, victim) || !attacker.IsHuman || !victim.IsHuman || !attacker.IsActive() || !victim.IsActive()
                    || attacker.MountAgent != null || !Soldiers.CanBeInjured(victim)) return HitsAnswer.CannotSay;
                Soldier soldier = Soldiers.Of(victim);
                if (soldier.Gone || soldier.Body.Phase == Phase.Unconscious) return HitsAnswer.CannotSay;
                MissionWeapon held = attacker.WieldedWeapon;
                WeaponComponentData usage = held.IsEmpty ? null : held.CurrentUsageItem;
                if (usage == null || !usage.IsMeleeWeapon) return HitsAnswer.NoWeapon;
                bool swings = Weapons.Swings(usage), stabs = Weapons.Stabs(usage);
                if (!swings && !stabs) return HitsAnswer.NoWeapon;

                Weapon weapon = Weapons.Of(held.Item, usage, held.CurrentUsageIndex, attacker.Index, (int)attacker.GetPrimaryWieldedItemIndex());
                Workmanship made = Weapons.Made(held.ItemModifier);
                float skill = HitInput.SkillOf(attacker, usage), toughness = HitInput.ToughnessOf(victim);
                Vec3 between = attacker.Position - victim.Position;
                var reach = new Reaching { LengthM = usage.GetRealWeaponLength(), EdgeFromM = Weapons.EdgeFrom(held.Item, usage), ApartM = victim.MountAgent != null ? 0f : Math.Max(0.01f, between.Length) };
                soldier.IsPinned();
                // The next blow comes later than this moment, so what counts is how open he is now, not how open he was a tick ago.
                float? open = Tuning.OpeningsDecide ? Hooks.Open?.Invoke(victim.Index) : null;
                float seek = open == null ? 0f : HitRules.Opening(open, soldier.Body.IsHelpless || soldier.Body.RisesEarly || HitInput.Behind(between, victim));
                List<ArmourPiece>[] armour = soldier.ForGuess();

                hits = Forecast.Most;
                if (swings) hits = Math.Min(hits, Count(Weapons.Swing(weapon, usage, made, skill, reach.SwingSpot())));
                if (stabs) hits = Math.Min(hits, Count(Weapons.Stab(weapon, usage, made, skill)));
                return HitsAnswer.Known;

                float Count(Strike full)
                {
                    full.Toughness = toughness;
                    full.GapSeek = seek;
                    full = reach.At(full);
                    return Guess.Hits(in full, armour, Math.Max(1f, victim.Health), soldier.Body);
                }
            }
            catch (Exception e) { HitLog.Error(e); hits = 0f; return HitsAnswer.CannotSay; }
        }
    }
}
