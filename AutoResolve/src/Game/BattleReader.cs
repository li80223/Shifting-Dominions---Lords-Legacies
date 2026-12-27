using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulAutoResolve.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace OverhaulAutoResolve.Game
{
    /// <summary>
    /// Copies battles into plain data. It only reads. Don't ask the healing model for a chance to survive: that call also gives
    /// experience to surgeons. Heroes are left out on both sides of the comparison: Damage would have to work out every lord by himself.
    /// </summary>
    internal sealed class BattleReader
    {
        /// <summary>Troops by id, worked out once for a campaign.</summary>
        private readonly Dictionary<string, Troop> _troops = new Dictionary<string, Troop>();

        public Troop Anyone()
        {
            CharacterObject man = CharacterObject.All.FirstOrDefault(c => !c.IsHero && c.IsSoldier && c.Tier > 0);
            return man == null ? null : Of(man);
        }

        public WatchedBattle Start(MapEvent battle, HashSet<string> parties)
        {
            var copy = new WatchedBattle { Type = TypeOf(battle), Plan = new BattlePlan() };
            if (copy.Type != BattleType.Field) return copy;
            copy.Defender = Read(Who.Defender, battle.DefenderSide.Parties.Select(p => p.Party), battle.IsPlayerMapEvent, parties);
            copy.Attacker = Read(Who.Attacker, battle.AttackerSide.Parties.Select(p => p.Party), battle.IsPlayerMapEvent, parties);
            Campaign.Current.Models.CombatSimulationModel.GetBattleAdvantage(battle, out ExplainedNumber defender, out ExplainedNumber attacker);
            copy.Defender.Advantage = defender.ResultNumber; copy.Attacker.Advantage = attacker.ResultNumber;
            return copy;
        }

        public Arrival Late(MapEvent battle, PartyBase party)
        {
            Who who = party.MapEventSide == battle.AttackerSide ? Who.Attacker : Who.Defender;
            return new Arrival { Who = who, Round = Math.Max(0, (int)(battle.BattleStartTime.ElapsedHoursUntilNow / Tuning.HoursPerRound)), Men = Read(who, new[] { party }, battle.IsPlayerMapEvent, null) };
        }

        /// <summary>The game's losses. Final when it says the battle ended: they only grow while men fall, and the sides are cleared afterwards.</summary>
        public void Finish(MapEvent battle, WatchedBattle copy, HashSet<string> parties)
        {
            copy.GameWinner = battle.WinningSide == BattleSideEnum.Attacker ? Who.Attacker : battle.WinningSide == BattleSideEnum.Defender ? Who.Defender : Who.Nobody;
            foreach (MapEventParty p in battle.DefenderSide.Parties) { copy.DefenderDead += p.DiedInBattle.TotalRegulars; copy.DefenderWounded += p.WoundedInBattle.TotalRegulars; }
            foreach (MapEventParty p in battle.AttackerSide.Parties) { copy.AttackerDead += p.DiedInBattle.TotalRegulars; copy.AttackerWounded += p.WoundedInBattle.TotalRegulars; }
            if (copy.Type != BattleType.Field) return;
            var there = new HashSet<string>(battle.InvolvedParties.Select(p => p.Id));
            if (battle.IsPlayerMapEvent && !battle.IsPlayerSimulation) copy.Skip = "the player fought it or left it";
            // A party that leaves takes the count of its losses along.
            else if (!parties.IsSubsetOf(there)) copy.Skip = "a party left before the end";
            else if (copy.DefenderDead + copy.DefenderWounded + copy.AttackerDead + copy.AttackerWounded == 0) copy.Skip = "it ended without losses";
        }

        private Side Read(Who who, IEnumerable<PartyBase> parties, bool players, HashSet<string> seen)
        {
            var side = new Side { Who = who }; double all = 0, morale = 0, surgeon = 0;
            foreach (PartyBase party in parties)
            {
                seen?.Add(party.Id);
                int men = 0;
                foreach (TroopRosterElement line in party.MemberRoster.GetTroopRoster())
                {
                    int healthy = line.Number - line.WoundedNumber;
                    if (line.Character == null || line.Character.IsHero || healthy <= 0) continue;
                    side.Groups.AddRange(Inputs.Groups(party.Id, Of(line.Character), healthy, null)); men += healthy;
                }
                all += men; morale += men * (party.IsMobile ? party.MobileParty.Morale : side.Morale); surgeon += men * Surgeon(party, players);
            }
            if (all > 0) { side.Morale = (float)(morale / all); side.Surgeon = (float)(surgeon / all); }
            return side;
        }

        /// <summary>As in the game's rule for who survives: a quarter of the surgeon's worth in battles without the player.</summary>
        private static float Surgeon(PartyBase party, bool players)
        {
            CharacterObject man = party.IsMobile ? party.MobileParty.EffectiveSurgeon?.CharacterObject : null;
            SkillEffect effect = DefaultSkillEffects.SurgeonSurvivalBonus;
            return man == null ? 0f : effect.GetSkillEffectValue(man.GetSkillValue(effect.EffectedSkill)) * (players ? 1f : Tuning.SurgeonWithoutPlayer);
        }

        private static BattleType TypeOf(MapEvent battle)
        {
            if (battle.IsNavalMapEvent || battle.IsBlockade || battle.IsBlockadeSallyOut) return BattleType.Sea;
            if (battle.IsFieldBattle) return BattleType.Field;
            return battle.IsRaid || battle.IsForcingVolunteers || battle.IsForcingSupplies || battle.IsHideoutBattle ? BattleType.Raid : BattleType.Siege;
        }

        /// <summary>A troop from its equipment, averaged over its sets. The figures only matter where Damage has none.</summary>
        private Troop Of(CharacterObject man)
        {
            if (_troops.TryGetValue(man.StringId, out Troop known)) return known;
            double sets = 0, shields = 0, spears = 0, armour = 0, blows = 0, damage = 0, blunt = 0, pierce = 0, shots = 0, shot = 0;
            foreach (Equipment worn in man.BattleEquipments)
            {
                sets++; bool shield = false, spear = false; float ammo = 0, bow = 0;
                armour += Tuning.HeadPart * worn.GetHeadArmorSum() + Tuning.BodyPart * worn.GetHumanBodyArmorSum() + Tuning.ArmPart * worn.GetArmArmorSum() + Tuning.LegPart * worn.GetLegArmorSum();
                for (EquipmentIndex i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumAllWeaponSlots; i++)
                {
                    EquipmentElement held = worn[i]; WeaponComponentData use = held.Item?.PrimaryWeapon;
                    if (use == null) continue;
                    if (use.IsShield) shield = true;
                    else if (use.IsAmmo) ammo = Math.Max(ammo, held.GetModifiedMissileDamageForUsage(0));
                    else if (use.IsRangedWeapon) bow = Math.Max(bow, held.GetModifiedMissileDamageForUsage(0));
                    else if (use.IsMeleeWeapon)
                    {
                        spear |= use.IsPolearm && use.ThrustDamageType != DamageTypes.Invalid && use.ThrustDamage > 0;
                        void Blow(int hurt, DamageTypes kind, int times)
                        {
                            if (hurt <= 0 || kind == DamageTypes.Invalid) return;
                            blows += times; damage += times * hurt; if (kind == DamageTypes.Blunt) blunt += times; else if (kind == DamageTypes.Pierce) pierce += times;
                        }
                        // Two swings for each stab, as Damage counts them.
                        Blow(held.GetModifiedSwingDamageForUsage(0), use.SwingDamageType, 2); Blow(held.GetModifiedThrustDamageForUsage(0), use.ThrustDamageType, 1);
                    }
                }
                if (shield) shields++; if (spear) spears++; if (bow > 0) { shots++; shot += bow + ammo; }
            }
            sets = Math.Max(1, sets);
            bool shoots = man.IsRanged && shots > 0;
            return _troops[man.StringId] = new Troop
            {
                Id = man.StringId, Tier = Math.Max(0, man.Tier), Shield = shields * 2 >= sets && shields > 0, Spear = spears * 2 >= sets && spears > 0,
                Arm = man.IsMounted ? shoots ? Arm.HorseShooter : Arm.Horse : shoots ? Arm.Shooter : Arm.Foot,
                Armour = (float)(armour / sets), HandDamage = blows > 0 ? (float)(damage / blows) : 0f, ShotDamage = shoots ? (float)(shot / shots) : 0f,
                Blunt = blows > 0 ? (float)(blunt / blows) : 0f, Pierce = blows > 0 ? (float)(pierce / blows) : 0f
            };
        }
    }
}
