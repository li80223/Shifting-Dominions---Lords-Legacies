using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OverhaulSkills.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulSkills
{
    /// <summary>Files in Modules\OverhaulSkills\Reports: soldiers.csv, one battle-(time).csv for each battle, and error.txt after a mistake.</summary>
    internal static class Report
    {
        /// <summary>Same numbers as the offline list; Skills\check compares the two.</summary>
        internal static void Soldiers(IEnumerable<NewSkills.Row> rows)
        {
            var text = new StringBuilder("id,kind,one_handed,two_handed,polearm,blades,blunt,spears,strength,bow,crossbow,thrown,athletics,riding" + Environment.NewLine);
            foreach (NewSkills.Row r in rows.OrderBy(r => r.Id, StringComparer.Ordinal))
                text.AppendLine(string.Join(",", r.Id, r.Hero ? "hero" : "soldier", r.Old[WeaponSkill.Blades], r.Old[WeaponSkill.Blunt], r.Old[WeaponSkill.Spears], r.New[WeaponSkill.Blades], r.New[WeaponSkill.Blunt], r.New[WeaponSkill.Spears], r.Strength.ToString("0.00", CultureInfo.InvariantCulture), r.New[WeaponSkill.Bow], r.New[WeaponSkill.Crossbow], r.New[WeaponSkill.Thrown], r.Athletics, r.Riding));
            Write("soldiers.csv", text.ToString());
        }

        internal static void Error(Exception e, string so = "the game's own skills are used")
        {
            Write("error.txt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + e);
            InformationManager.DisplayMessage(new InformationMessage("Skills: an error happened, so " + so + " (see Reports\\error.txt)", Colors.Red));
        }

        /// <summary>A file of its own for every battle; the oldest go once there are more than Tuning.BattlesKept.</summary>
        internal static void Battle(string text)
        {
            Write(BattleFiles.NameFor(DateTime.Now), text);
            try
            {
                foreach (string old in BattleFiles.TooMany(Directory.GetFiles(Folder).Select(Path.GetFileName), Tuning.BattlesKept)) File.Delete(Path.Combine(Folder, old));
            }
            catch (Exception)
            {
                // An old report that is open somewhere stays until next time.
            }
        }

        private static string Folder => Path.Combine(BasePath.Name, "Modules", "OverhaulSkills", "Reports");

        internal static void Write(string name, string text)
        {
            try
            {
                string folder = Folder;
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, name), text);
            }
            catch (Exception)
            {
                // Nothing more can be done about a report that can't be written.
            }
        }
    }

    /// <summary>Which skill each weapon really used in a battle, and which men guarded with a blunt weapon beside a shield.</summary>
    internal sealed class BattleReport : MissionLogic
    {
        private static readonly ConcurrentDictionary<string, int> Seen = new ConcurrentDictionary<string, int>();
        /// <summary>How many of each type came into the battle.</summary>
        private static readonly ConcurrentDictionary<string, int> Men = new ConcurrentDictionary<string, int>();

        public override void AfterStart()
        {
            base.AfterStart();
            Seen.Clear();
            Men.Clear();
            int changed = NewSkills.Rows.Count(r => !r.New.Same(r.Old));
            InformationManager.DisplayMessage(new InformationMessage($"Skills {SubModule.Version}: Blades, Blunt and Spears in use. {changed} of {NewSkills.Rows.Count} characters have new numbers."));
        }

        public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow, in AttackCollisionData attackCollisionData)
        {
            WeaponComponentData weapon = affectorWeapon.IsEmpty ? null : affectorWeapon.CurrentUsageItem;
            if (weapon == null || affectorAgent?.Character == null) return;
            SkillObject skill = weapon.RelevantSkill;
            if (skill != null) Count("hit", affectorAgent, weapon.WeaponClass, Ours(skill), MissionGameModels.Current.AgentStatCalculateModel.GetEffectiveSkillForWeapon(affectorAgent, weapon));
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            base.OnAgentBuild(agent, banner);
            if (agent.IsHuman && agent.Character?.StringId != null) Men.AddOrUpdate(agent.Character.StringId, 1, (_, n) => n + 1);
        }

        /// <summary>Called from the stat models, on any thread.</summary>
        internal static void Guarded(Agent agent, WeaponClass weapon, int skill)
        {
            if (agent?.Character != null) Count("guard with shield", agent, weapon, WeaponSkill.Blunt, skill);
        }

        protected override void OnEndMission()
        {
            // Strength as we offer it to the others; what they make of it stands in their own reports.
            IEnumerable<string> men = Men.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => $"in battle,{m.Key},,,,{m.Value},{Strength(m.Key)}");
            IEnumerable<string> used = Seen.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key + "," + s.Value + "," + Strength(s.Key.Split(',')[1]));
            Report.Battle("what,id,weapon,skill,number,times,strength" + Environment.NewLine + string.Join(Environment.NewLine, men.Concat(used)) + Environment.NewLine);
            base.OnEndMission();
        }

        private static string Strength(string id) => NewSkills.StrengthOf(id).ToString("0.00", CultureInfo.InvariantCulture);

        private static void Count(string what, Agent man, WeaponClass weapon, WeaponSkill skill, int number) =>
            Seen.AddOrUpdate(string.Join(",", what, man.Character.StringId, weapon, skill, number), 1, (_, n) => n + 1);

        private static WeaponSkill Ours(SkillObject skill)
        {
            for (int i = WeaponSkills.First; i < WeaponSkills.Count; i++) if (NewSkills.Slot((WeaponSkill)i) == skill) return (WeaponSkill)i;
            return WeaponSkill.None;
        }
    }
}
