using System;
using System.Threading;
using OverhaulSkills.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace OverhaulSkills
{
    /// <summary>What other modules may ask about a man on the field, in custom battles only. Our bridge passes it on.</summary>
    public static class Fighters
    {
        private static readonly Lineup<Agent> Men = new Lineup<Agent>();
        private static Exception _error;

        /// <summary>
        /// The weapon in his hand, or the first he carries; his skill with it in the game's points; and his strength branch, 0 to 1.
        /// False outside custom battles, for horses and for a number nobody has. Any thread.
        /// </summary>
        public static bool TryGet(int number, out WeaponSkill group, out float skill, out float strength)
        {
            group = WeaponSkill.None; skill = 0f; strength = 0f;
            if (!NewSkills.On || !Men.TryGet(number, out Agent man)) return false;
            try
            {
                float branch = NewSkills.StrengthOf(man.Character?.StringId);
                WeaponComponentData weapon = Weapon(man);
                if (weapon != null)
                {
                    // The active model, so that every module's own changes to skill are in it.
                    skill = MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkillForWeapon(man, weapon);
                    group = WeaponSkills.Ours(weapon.WeaponClass.ToString());
                }
                strength = branch;
                return true;
            }
            catch (Exception e)
            {
                Interlocked.CompareExchange(ref _error, e, null);
                group = WeaponSkill.None; skill = 0f;
                return false;
            }
        }

        /// <summary>The skill an item belongs to; None for anything else, and outside custom battles.</summary>
        public static WeaponSkill OfItem(string id)
        {
            if (!NewSkills.On || id == null) return WeaponSkill.None;
            WeaponComponentData first = MBObjectManager.Instance?.GetObject<ItemObject>(id)?.PrimaryWeapon;
            return first == null || first.IsShield ? WeaponSkill.None : WeaponSkills.Ours(first.WeaponClass.ToString());
        }

        /// <summary>While he is being made he has no weapons yet.</summary>
        private static WeaponComponentData Weapon(Agent man)
        {
            if (man.Equipment == null) return null;
            MissionWeapon held = man.WieldedWeapon;
            if (!held.IsEmpty && Counts(held.CurrentUsageItem)) return held.CurrentUsageItem;
            for (EquipmentIndex i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumAllWeaponSlots; i++)
            {
                MissionWeapon carried = man.Equipment[i];
                if (!carried.IsEmpty && Counts(carried.CurrentUsageItem) && !carried.CurrentUsageItem.IsAmmo) return carried.CurrentUsageItem;
            }
            return null;
        }

        private static bool Counts(WeaponComponentData use) => use != null && !use.IsShield && WeaponSkills.Ours(use.WeaponClass.ToString()) != WeaponSkill.None;

        internal static void Clear() { Men.Clear(); Interlocked.Exchange(ref _error, null); }

        /// <summary>Keeps the list. He goes in before the game first works out his stats, and out before the engine forgets him.</summary>
        internal sealed class Logic : MissionLogic
        {
            private bool _reported;

            public override void OnCreated() { base.OnCreated(); Clear(); }

            public override void OnAgentCreated(Agent agent)
            {
                base.OnAgentCreated(agent);
                if (agent != null) Men.Enter(agent.Index, agent, agent.IsHuman);
            }

            public override void OnAgentDeleted(Agent affectedAgent)
            {
                if (affectedAgent != null) Men.Leave(affectedAgent.Index, affectedAgent);
                base.OnAgentDeleted(affectedAgent);
            }

            /// <summary>A mistake on a battle thread is told here, once.</summary>
            public override void OnMissionTick(float dt)
            {
                base.OnMissionTick(dt);
                if (_reported || !(Volatile.Read(ref _error) is Exception e)) return;
                _reported = true;
                Report.Error(e, "other modules may not get a man's skill and strength");
            }

            protected override void OnEndMission() { Clear(); base.OnEndMission(); }
            public override void OnRemoveBehavior() { Clear(); base.OnRemoveBehavior(); }
        }
    }
}
