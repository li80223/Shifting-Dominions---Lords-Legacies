using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

/// <summary>The battle report, through the game's own steps for a hit, and what the game leaves of an attack that landed.</summary>
static class BattleLog
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string Folder = Path.Combine(BasePath.Name, "Modules", "OverhaulDamage", "Reports");
    static bool Near(float a, float b, float by = 0.005f) => Math.Abs(a - b) <= by * Math.Max(1f, Math.Abs(b));

    static List<Dictionary<string, string>> Read(string kind)
    {
        string[] lines = File.ReadAllLines(Directory.GetFiles(Folder, kind + "2*.csv").OrderBy(f => f, StringComparer.Ordinal).Last());
        string[] names = lines[0].Split(',');
        return lines.Skip(1).Select(l => l.Split(',')).Select(cells => names.Select((n, i) => (n, cells[i])).ToDictionary(x => x.n, x => x.Item2)).ToList();
    }
    static float F(Dictionary<string, string> row, string name) => float.Parse(row[name], System.Globalization.CultureInfo.InvariantCulture);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run(MissionGameModels models)
    {
        Action done = WithRanged.Skills();
        if (Directory.Exists(Folder)) foreach (string f in Directory.GetFiles(Folder, "*.csv")) File.Delete(f);
        var clear = typeof(InjuryLogic).Assembly.GetType("OverhaulDamage.HitLog", true).GetMethod("Save", Any);
        clear.Invoke(null, null);
        foreach (string f in Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.csv") : new string[0]) File.Delete(f);

        var bareHead = new Equipment();
        Agent by = Checks.Person(61, new Equipment()), first = Checks.Person(62, bareHead), second = Checks.Person(63, bareHead);
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        Checks.Set(sword.CurrentUsageItem, "ThrustSpeed", 90); Checks.Set(sword.CurrentUsageItem, "ThrustDamageType", DamageTypes.Pierce);
        AgentApplyDamageModel damage = models.AgentApplyDamageModel;
        var logic = new InjuryLogic();
        var reactions = new List<MeleeCollisionReaction>();

        // The game's steps, in its order: force of the spot, times what is left, times its factor; our rules; what is left; the last word.
        int dealt = 0;
        float Contact(Agent victim, StrikeType strike, float contact, float share, bool point = true)
        {
            bool stab = strike == StrikeType.Thrust; DamageTypes type = stab ? DamageTypes.Pierce : DamageTypes.Cut;
            AttackCollisionData hit = Checks.Landing(sword, BoneBodyPartType.Head, strike, type, false, contact, point, 1.3f);
            var attack = (AttackInformation)Checks.Attack(victim, sword, BoneBodyPartType.Head, type, 0, by);
            // Asked twice, as the game does; the second time without the men's movement, which would be stronger here.
            float force = MissionCombatMechanicsHelper.CalculateBaseMeleeBlowMagnitude(in attack, in hit, strike, 1f, contact - Tuning.ContactOffsetM, 0f);
            MissionCombatMechanicsHelper.CalculateBaseMeleeBlowMagnitude(in attack, in hit, strike, 1f, contact - Tuning.ContactOffsetM, 3f);
            if (stab && !point) force *= 0.15f;
            force *= share * models.AgentStatCalculateModel.GetWeaponDamageMultiplier(by, sword.CurrentUsageItem);
            int done = Checks.Hit(victim, sword, BoneBodyPartType.Head, strike, type, force, 0, attacker: by, contact: contact, point: point).damage;
            hit.InflictedDamage = dealt = done;
            var blow = new Blow(by.Index) { InflictedDamage = done, StrikeType = strike };
            float left = damage.CalculateRemainingMomentum(share, in blow, in hit, by, victim, in sword, false);
            MissionCombatMechanicsHelper.DecideWeaponCollisionReaction(in blow, in hit, by, victim, in sword, false, false, left, out MeleeCollisionReaction reaction); reactions.Add(reaction);
            logic.OnMeleeHit(by, victim, false, hit);
            return left;
        }
        void Stopped(CombatCollisionResult how, Agent victim, bool shield = false)
        {
            AttackCollisionData hit = AttackCollisionData.GetAttackCollisionDataForDebugPurpose(shield, false, false, true, false, false, false, false, false, false, false, false, how, 0, 0, 0, 0, BoneBodyPartType.Chest, 0,
                Agent.UsageDirection.AttackLeft, -1, CombatHitResultFlags.NormalHit, 0.6f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f, Vec3.Up, Vec3.Forward, Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Up);
            var none = default(Blow);
            damage.CalculateRemainingMomentum(1f, in none, in hit, by, victim, in sword, false);
            logic.OnMeleeHit(by, victim, !shield, hit);
        }

        PlainStats.Everywhere = 100;
        float afterStab = Contact(first, StrikeType.Thrust, 1f, 1f), spent = Contact(second, StrikeType.Thrust, 1f, afterStab);
        float afterCut = Contact(first, StrikeType.Swing, 0.75f, 1f), half = Contact(second, StrikeType.Swing, 0.75f, 0.5f), hilt = Contact(first, StrikeType.Swing, 0.2f, 1f);
        Stopped(CombatCollisionResult.Blocked, first); Stopped(CombatCollisionResult.Parried, first); Stopped(CombatCollisionResult.StrikeAgent, second, shield: true);
        AttackCollisionData past = Checks.Landing(sword, BoneBodyPartType.None, StrikeType.Swing, DamageTypes.Cut, false, 0.75f, true, 1.3f); past.InflictedDamage = 9; var nothing = default(Blow);
        damage.CalculateRemainingMomentum(1f, in nothing, in past, by, second, in sword, true); logic.OnMeleeHit(by, second, false, past);
        logic.OnAgentRemoved(second, by, AgentState.Killed, default);
        logic.OnRemoveBehavior();

        List<Dictionary<string, string>> hits = Read("hits-"), events = Read("events-");
        Checks.Check(afterStab == 0f && afterCut == 0f && reactions[0] == MeleeCollisionReaction.SlicedThrough && reactions[2] == MeleeCollisionReaction.SlicedThrough && reactions[1] == MeleeCollisionReaction.Bounced,
            "in the game's own code a sword that landed has nothing left, yet goes on through; the next body it touches stops it");
        Checks.Check(hits.Count == 5 && F(hits[1], "joules") == 0 && F(hits[1], "share_given") == 0 && F(hits[1], "share_used") == 0 && F(hits[1], "force_whole") > 100 && hits[1]["cuts"] == "skill+spent" && hits[0]["attacker"] == hits[1]["attacker"] && hits[0]["victim"] != hits[1]["victim"],
            $"the report shows such a hit for what it is: {F(hits[1], "force_whole"):0} J if whole, share left {hits[1]["share_given"]}, cut by \"{hits[1]["cuts"]}\"");
        Checks.Check(hits.All(h => Near(F(h, "share_given"), F(h, "share_used"), 0.01f)) && F(hits[3], "share_used") == 0.5f, "what was left as the game says it is what our rules work with, to the last hit");
        Checks.Check(F(hits[0], "share_given") == 1 && F(hits[0], "share_next") == 0 && hits.All(h => Near(F(h, "force_used"), F(h, "joules"), 0.02f)), "and what the next body gets stands beside it");
        Checks.Check(hits[0]["cuts"] == "skill" && hits[0]["force_spot"] == hits[0]["force_game"], "a stab that had room and landed with the point names no other cut");
        Checks.Check(F(hits[4], "force_spot") < 0.7f * F(hits[4], "force_game") && hits[4]["cuts"].StartsWith("spot+skill"), $"close to the grip our own cut shows: {hits[4]["force_game"]} to {hits[4]["force_spot"]} J, by \"{hits[4]["cuts"]}\"");
        Checks.Check(hits.All(h => F(h, "factor_game") > 1.1f && F(h, "factor_ours") == 1f && h["cuts"].Contains("skill")), "so does the flat rise with skill that we take out");
        Checks.Check(hits.All(h => h["armour_lost"] == "" && h["armour_left"] == "") && string.Join(" ", hits[0].Keys.TakeLast(7)) == "down armour_points damage_rules difficulty hand_shoulder_m hand_spot_m hand_along_m" && hits.All(h => h["hand_spot_m"] == "") && hits.All(h => h["down"] == "" && h["armour_points"] == "0"), "bare heads have no armour to lose, so both columns stay empty, and who stood isn't called down");
        var helmet = new Equipment(); helmet[EquipmentIndex.Head] = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Leather, head: 15); Agent worn = Checks.Person(64, helmet); clear.Invoke(null, null);
        for (int i = 0; i < 12; i++) Contact(worn, StrikeType.Swing, 0.75f, 0.3f);
        // An easier setting: the game takes less, and the report still shows what the blow was worth.
        Checks.Difficulty = 0.3f; int eased = 0; for (int i = 0; i < 4; i++) { Contact(first, StrikeType.Swing, 0.75f, 1f); eased = Math.Max(eased, dealt); } Checks.Difficulty = 1f;
        logic.OnRemoveBehavior(); List<Dictionary<string, string>> bent = Read("hits-"); bool adds = true;
        List<Dictionary<string, string>> easy = bent.Skip(12).ToList(); bent = bent.Take(12).ToList();
        Checks.Check(easy.Count == 4 && bent.All(h => F(h, "difficulty") == 1f) && easy.All(h => F(h, "difficulty") == 0.3f && F(h, "damage_rules") > 20f) && eased > 0 && Math.Abs(eased - 0.3f * easy.Max(h => F(h, "damage_rules"))) <= 1.1f, $"at a setting that leaves 30%, the game takes {eased} and the report says {easy.Max(h => F(h, "damage_rules")):0.0} and 0.3");
        // Here every blow meets a cap as good as new: nothing keeps the wear without the game's own steps after a hit. A blow that finds a gap takes nothing.
        foreach (Dictionary<string, string> h in bent) adds &= Math.Abs(1f - F(h, "armour_lost") - F(h, "armour_left")) < 0.0021f;
        Checks.Check(bent.Count == 12 && adds && bent.Any(h => F(h, "armour_lost") > 0.01f) && bent.All(h => h["armour_points"] == "15"), $"a leather cap shows what each of twelve weak cuts took off it and what was left ({string.Join(", ", bent.Select(h => h["armour_lost"] + "/" + h["armour_left"]))})");
        Checks.Check(string.Join(" ", events.Select(e => e["what"])) == "blocked parried shield past guard killed" && events[0]["share_next"] == "0.000" && events[3]["damage"] == "" && F(events[3], "share_next") > 0f, "contacts that never reach our rules are written down too, and who fell");

        // The game's 15% for a full wind-up: it stays unless Tuning.GameWindUpForce is off, and then goes once.
        clear.Invoke(null, null);
        float shaftWas = ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.NonTipThrustHitDamageMultiplier); ManagedParameters.SetParameter(ManagedParametersEnum.NonTipThrustHitDamageMultiplier, 0.15f);
        float Crush(float share) => damage.CalculateRemainingMomentum(share, in nothing, in past, by, second, in sword, true);
        List<Dictionary<string, string>> Force()
        {
            foreach (float share in new[] { 1f, 1.15f, 0.6f }) { Contact(first, StrikeType.Swing, 0.75f, share); Contact(first, StrikeType.Thrust, 1f, share); Contact(first, StrikeType.Thrust, 1f, share, false); }
            logic.OnRemoveBehavior(); return Read("hits-");
        }
        float J(List<Dictionary<string, string>> rows, int share, int blow) => F(rows[share * 3 + blow], "joules");
        List<Dictionary<string, string>> with15 = Force(); float guard1 = Crush(1f), guard15 = Crush(1.15f);
        Tuning.GameWindUpForce = false; List<Dictionary<string, string>> without15 = Force(); float bare1 = Crush(1f), bare15 = Crush(1.15f), bare6 = Crush(0.6f);
        Checks.Check(Enumerable.Range(0, 3).All(b => Math.Abs(J(with15, 1, b) - 1.15f * J(with15, 0, b)) <= 1.1f) && Near(guard15, 1.15f * guard1), $"as set, a full wind-up brings the game's 15% ({string.Join(", ", Enumerable.Range(0, 3).Select(b => $"{J(with15, 0, b):0} to {J(with15, 1, b):0} J"))}; behind a broken guard {guard1:0.000} to {guard15:0.000})");
        Checks.Check(Enumerable.Range(0, 3).All(b => Near(J(without15, 1, b), J(without15, 0, b), 0.02f) && J(without15, 0, b) == J(with15, 0, b)) && F(without15[3], "share_given") == 1.15f && without15[3]["cuts"].Contains("windup"), $"switched off, swing, stab and a stab with the shaft lose just that ({J(with15, 1, 0):0} to {J(without15, 1, 0):0} J), and the report says so");
        Checks.Check(Enumerable.Range(0, 3).All(b => J(without15, 2, b) == J(with15, 2, b)) && !without15[6]["cuts"].Contains("windup"), "an attack that has less than all its force left loses nothing more");
        Checks.Check(bare15 == bare1 && bare1 == guard1 && Near(bare6, 0.6f * bare1), "behind a broken guard it goes once, not twice");
        float Average(float share) { float sum = 0f; for (int i = 0; i < 400; i++) { Contact(first, StrikeType.Swing, 0.35f, share); sum += dealt; } return sum / 400f; }
        Tuning.LogHits = false; float plain = Average(1f), taken = Average(1.15f); Tuning.GameWindUpForce = true; float kept = Average(1.15f); Tuning.LogHits = true;
        Checks.Check(Near(taken, plain, 0.03f) && kept > 1.05f * plain, $"it works without the report too: {kept:0.0} damage with the 15%, {taken:0.0} without, {plain:0.0} for an attack that never had it");
        ManagedParameters.SetParameter(ManagedParametersEnum.NonTipThrustHitDamageMultiplier, shaftWas); clear.Invoke(null, null);

        // A thousand men: nothing on the disk while they fight, and hardly any time.
        AttackCollisionData many = Checks.Landing(sword, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Cut, false, 0.75f, true, 1.3f);
        var info = (AttackInformation)Checks.Attack(first, sword, BoneBodyPartType.Head, DamageTypes.Cut, 0, by); WeaponComponentData usage = sword.CurrentUsageItem;
        double Seconds(bool log)
        {
            Tuning.LogHits = log; var watch = Stopwatch.StartNew();
            for (int i = 0; i < 20000; i++)
            {
                models.StrikeMagnitudeModel.CalculateStrikeMagnitudeForSwing(in info, in many, in sword, 20f, 0.75f, 0f);
                models.StrikeMagnitudeModel.CalculateAdjustedArmorForBlow(in info, in many, 0f, null, null, null, null, usage); models.StrikeMagnitudeModel.ComputeRawDamage(DamageTypes.Cut, 60f, 0f, 1f);
                logic.OnMeleeHit(by, first, false, many);
            }
            Tuning.LogHits = true; return watch.Elapsed.TotalSeconds;
        }
        Seconds(true); clear.Invoke(null, null); int files = Directory.GetFiles(Folder).Length;
        double without = Seconds(false), with = Seconds(true); bool quiet = Directory.GetFiles(Folder).Length == files;
        var save = Stopwatch.StartNew(); clear.Invoke(null, null); save.Stop();
        Checks.Check(quiet && (with - without) / 20000 < 20e-6, $"20,000 hits write no file while the battle lasts and cost {(with - without) / 20000 * 1e6:0.0} millionths of a second more each; the files take {save.Elapsed.TotalMilliseconds:0} ms at the end");

        // Files of thirty earlier battles, the old name and somebody's own copy.
        foreach (int day in Enumerable.Range(1, 30)) foreach (string kind in new[] { "hits-", "events-" }) File.WriteAllText(Path.Combine(Folder, $"{kind}2026-01-{day:00}_12-00-00.csv"), "old");
        File.WriteAllText(Path.Combine(Folder, "hits.csv"), "old"); File.WriteAllText(Path.Combine(Folder, "hits-my copy.csv"), "old");
        Contact(first, StrikeType.Swing, 0.75f, 1f); logic.OnRemoveBehavior();
        Checks.Check(Directory.GetFiles(Folder, "hits-2*.csv").Length == Tuning.BattlesKept && Directory.GetFiles(Folder, "events-2*.csv").Length == Tuning.BattlesKept && File.Exists(Path.Combine(Folder, "hits.csv")) && File.Exists(Path.Combine(Folder, "hits-my copy.csv"))
            && Read("hits-").Count == 1, $"the newest {Tuning.BattlesKept} battles are kept, this one among them; other files are left alone");
        logic.OnRemoveBehavior();
        foreach (Agent a in new[] { by, first, second }) WithCombat.Forget(a);
        done();
    }
}
