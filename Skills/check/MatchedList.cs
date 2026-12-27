using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OverhaulSkills.Rules;

/// <summary>Soldiers' numbers in the game, converted, and matched to our combat (Matching.cs). Game data: goes into Skills\build, never into git.</summary>
static class MatchedList
{
    internal sealed class Line
    {
        public Troop Troop;
        public Job Job;
        public int Rank;
        public WeaponSkill Main;
        public Recruit Today, Converted, Now;
        public float StrengthBefore, StrengthNow;
        /// <summary>Weapon skills he carries something for, with how they moved from converted to matched.</summary>
        public List<(string name, int was, int now)> Moves = new List<(string, int, int)>();
    }

    internal static List<Line> Lines(GameData data)
    {
        var all = new List<Line>();
        SoldierNumbers chosen = Tuning.Soldiers;
        foreach (Troop t in Program.Soldiers(data))
        {
            Recruit today = Program.Today(t);
            var line = new Line { Troop = t, Today = today, Rank = Matching.Rank(today.Level) };
            Tuning.Soldiers = SoldierNumbers.Converted;
            line.Converted = Matching.Soldier(today); line.StrengthBefore = Matching.Strength(line.Converted);
            Tuning.Soldiers = SoldierNumbers.Matched;
            line.Now = Matching.Soldier(today); line.StrengthNow = Matching.Strength(line.Now);
            line.Job = Matching.JobOf(line.Converted); line.Main = Matching.MainOf(line.Converted);
            foreach (WeaponSkill s in WeaponSkills.AllOf(today.Carried)) line.Moves.Add((s.ToString().ToLowerInvariant(), line.Converted.Skills[s], line.Now.Skills[s]));
            line.Moves.Add(("athletics", line.Converted.Athletics, line.Now.Athletics));
            if (today.Horse) line.Moves.Add(("riding", line.Converted.Riding, line.Now.Riding));
            all.Add(line);
        }
        Tuning.Soldiers = chosen;
        return all;
    }

    public static void Check(GameData data)
    {
        List<Line> all = Lines(data);
        var by = all.ToDictionary(l => l.Troop.Id);
        var steps = all.SelectMany(l => l.Troop.Next.Where(by.ContainsKey).Select(n => (from: l, to: by[n]))).ToList();
        string[] Falls(Func<Line, int> of) => steps.Where(s => of(s.to) < of(s.from)).Select(s => s.from.Troop.Id + " > " + s.to.Troop.Id).ToArray();
        string[] Level(Func<Line, int> of) => steps.Where(s => of(s.to) <= of(s.from)).Select(s => s.from.Troop.Id + " > " + s.to.Troop.Id).ToArray();
        int before = Level(l => l.Converted.Skills[l.Main]).Length;
        string[] now = Level(l => l.Now.Skills[l.Main]);
        Console.WriteLine($"      {steps.Count} promotions: in {before} the skill with the main weapon didn't rise, in {Falls(l => l.Converted.Athletics).Length} athletics fell");
        Program.Check(steps.Count > 100 && now.Length == 0, "matched: every promotion raises the skill with the main weapon", string.Join(", ", now));
        string[] athletics = Falls(l => l.Now.Athletics).ToArray();
        Console.WriteLine($"      matched: athletics falls in {athletics.Length} promotions: {string.Join(", ", athletics.Take(8))}");
        int Weaker(Func<Line, Recruit> of) => all.Count(l => WeaponSkills.AllOf(l.Today.Carried).Any(s => of(l).Skills[s] > of(l).Skills[l.Main]));
        Console.WriteLine($"      a spare better than the main weapon: {Weaker(l => l.Converted)} before, {Weaker(l => l.Now)} matched");
        Program.Check(Weaker(l => l.Now) <= Weaker(l => l.Converted), "matched: no more soldiers than before are better with a spare");
        Console.WriteLine($"      armour over what athletics carries (4 kg^-1 on foot, 2.5 riding): {all.Count(l => l.Converted.Athletics + 0.5f < Math.Min(300, l.Today.ArmourKg * Tuning.Jobs[(int)l.Job].AthleticsPerKg))} before");
        Console.WriteLine($"      {all.Count(l => l.Moves.Any(m => m.was != m.now))} of {all.Count} change; {all.Count(l => l.Moves.Any(m => m.now < m.was))} lose something, {all.Count(l => l.Now.Skills[l.Main] < l.Converted.Skills[l.Main])} with their main weapon");
    }

    public static void Write(GameData data, string file, string where)
    {
        List<Line> all = Lines(data);
        var text = new StringBuilder("# Soldiers matched to our combat, " + where + "\n\nMade by `dotnet run --project Skills\\check -- --list` from the installed game's files. It holds the game's own numbers: keep it out of git.\n\n");
        text.AppendLine("Skills are blades / blunt / spears / bow / crossbow / thrown. **Game** has one-handed, two-handed and polearm in the first three places.\n");
        text.AppendLine("## By rank and job: middle soldier, before > now\n\n| Job | Rank | Types | Main weapon | Best other weapon | Athletics | Riding | Strength |\n|---|---|---|---|---|---|---|---|");
        foreach (var g in all.GroupBy(l => (l.Job, l.Rank)).OrderBy(g => g.Key.Job).ThenBy(g => g.Key.Rank))
        {
            string Mid(Func<Line, float?> was, Func<Line, float?> now, string format) { float?[] a = g.Select(was).Where(x => x.HasValue).OrderBy(x => x).ToArray(), b = g.Select(now).Where(x => x.HasValue).OrderBy(x => x).ToArray(); return a.Length == 0 ? "" : a[a.Length / 2].Value.ToString(format) + " > " + b[b.Length / 2].Value.ToString(format); }
            float? Other(Line l, Recruit r) { var o = WeaponSkills.AllOf(l.Today.Carried).Where(s => s != l.Main).Select(s => (float?)r.Skills[s]).ToArray(); return o.Length == 0 ? null : o.Max(); }
            text.AppendLine($"| {g.Key.Job} | {g.Key.Rank} | {g.Count()} | {Mid(l => l.Converted.Skills[l.Main], l => l.Now.Skills[l.Main], "0")} | {Mid(l => Other(l, l.Converted), l => Other(l, l.Now), "0")} | {Mid(l => l.Converted.Athletics, l => l.Now.Athletics, "0")} | {(g.Key.Job >= Job.Shock ? Mid(l => l.Converted.Riding, l => l.Now.Riding, "0") : "")} | {Mid(l => l.StrengthBefore, l => l.StrengthNow, "0.00")} |");
        }
        foreach (bool up in new[] { true, false })
        {
            text.AppendLine($"\n## Biggest {(up ? "gains" : "losses")}, with what he carries\n\n| Name | Rank | Job | What | Converted > matched |\n|---|---|---|---|---|");
            foreach (var (l, m) in all.SelectMany(l => l.Moves.Select(m => (l, m))).Where(x => up ? x.m.now > x.m.was : x.m.now < x.m.was).OrderByDescending(x => Math.Abs(x.m.now - x.m.was)).ThenBy(x => x.l.Troop.Id).Take(40))
                text.AppendLine($"| {l.Troop.Name} (`{l.Troop.Id}`) | {l.Rank} | {l.Job} | {m.name} | {m.was} > {m.now} ({m.now - m.was:+0;-0}) |");
        }
        text.AppendLine("\n## Everybody, biggest change first\n\n| Name | Rank | Job | Main | Game | Converted | Matched | Athletics | Riding | Armour kg | Strength |\n|---|---|---|---|---|---|---|---|---|---|---|");
        string Six(SkillSet s) => string.Join(" / ", Enumerable.Range(1, 6).Select(i => s[(WeaponSkill)i]));
        foreach (Line l in all.OrderByDescending(l => l.Moves.Max(m => Math.Abs(m.now - m.was))).ThenBy(l => l.Troop.Id))
            text.AppendLine($"| {l.Troop.Name} (`{l.Troop.Id}`) | {l.Rank} | {l.Job} | {l.Main} | {Six(l.Today.Skills)} | {Six(l.Converted.Skills)} | {Six(l.Now.Skills)} | {l.Today.Athletics} > {l.Now.Athletics} | {l.Today.Riding} > {l.Now.Riding} | {l.Today.ArmourKg:0.0} | {l.StrengthBefore:0.00} > {l.StrengthNow:0.00} |");
        string path = Path.GetFullPath(Path.Combine("Skills", "build", file));
        File.WriteAllText(path, text.ToString());
        Console.WriteLine("      matched list written to " + path);
    }
}
