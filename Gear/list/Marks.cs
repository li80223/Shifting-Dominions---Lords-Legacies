using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using D = OverhaulDamage.Rules;

/// <summary>Words in an item's name that say what it is made of.</summary>
static class Names
{
    const RegexOptions Any = RegexOptions.IgnoreCase;
    public static readonly Regex Scales = new Regex(@"lamell|scale|brigand", Any);
    static readonly (D.ArmourMaterial Material, Regex Words)[] Words =
    {
        (D.ArmourMaterial.Plate, new Regex(@"lamell|scale|brigand|plate|\biron\b|bronze|brass|helm|kettle|skullcap|cervelliere|spangen", Any)),
        (D.ArmourMaterial.Mail, new Regex(@"\bmail|ringmail|chain|hauberk|byrnie", Any)),
        (D.ArmourMaterial.Leather, new Regex(@"leather|hide\b|\bfur\b|kaunakes", Any)),
        (D.ArmourMaterial.Cloth, new Regex(@"cloth|robe|tunic|linen|wool|padded|gambeson|quilt|silk|dress|scarf|headwrap", Any)),
    };

    public static List<D.ArmourMaterial> Materials(string name) => Words.Where(w => w.Words.IsMatch(name)).Select(w => w.Material).ToList();
}

/// <summary>Marks what looks wrong in the game's data. It corrects nothing: a person decides.</summary>
static class Marks
{
    // ---- What counts as odd ----
    const float LowBalance = 0.2f, HighBalance = 0.8f;
    /// <summary>Weight per metre compared with the middle of its kind.</summary>
    const float Light = 0.5f, Heavy = 1.8f;
    /// <summary>Length compared with the middle of its kind.</summary>
    const float Short = 0.6f, Long = 1.7f;
    /// <summary>Armour points per kilo compared with the middle of its slot and material.</summary>
    const float FewPoints = 0.25f, ManyPoints = 5f;
    /// <summary>Armour value compared with the middle of its slot and material.</summary>
    const float HighValue = 3f;

    public static void Weapons(List<WeaponRow> rows)
    {
        foreach (var group in rows.Where(r => !r.Siege).GroupBy(r => r.UseName))
        {
            // Kinds with a handful of items have no middle worth comparing with.
            bool enough = group.Select(r => r.Item.Id).Distinct().Count() >= 6;
            float density = Rows.Median(group.Select(r => r.Kg / r.Length)), length = Rows.Median(group.Select(r => r.Length));
            foreach (WeaponRow r in group)
            {
                if (r.Melee && r.HasStats && !r.Item.Crafted) r.Marks.Add("balance is only a filler (always the middle)");
                else if (r.Melee && r.HasStats && (r.Balance < LowBalance || r.Balance > HighBalance)) r.Marks.Add($"extreme balance {r.Balance:0.00}");
                float weight = r.Kg / r.Length / density, reach = r.Length / length;
                if (enough && (weight < Light || weight > Heavy)) r.Marks.Add($"weight per metre is {weight:0.0} x the usual for its kind");
                if (enough && (reach < Short || reach > Long)) r.Marks.Add($"length is {reach:0.0} x the usual for its kind");
                if (r.Melee && r.HasStats && r.Swing == null && r.Thrust == null) r.Marks.Add("this use does no damage");
                if (r.Skill == OverhaulSkills.Rules.WeaponSkill.Blades && r.Melee && r.Swing?.Kind == D.DamageKind.Blunt && r.Thrust?.Kind != D.DamageKind.Pierce) r.Marks.Add("a blade that is blunt");
                if (r.Swing != null && Outside(r.Use.SwingDamageFactor, r.Swing.Kind)) r.Marks.Add($"edge factor {r.Use.SwingDamageFactor:0.0} is beyond Damage's limits");
                if (r.Thrust != null && Outside(r.Use.ThrustDamageFactor, r.Thrust.Kind)) r.Marks.Add($"point factor {r.Use.ThrustDamageFactor:0.0} is beyond Damage's limits");
            }
        }
        foreach (var twins in rows.GroupBy(r => r.Item.Id).Where(g => g.Select(r => r.Item).Distinct().Count() > 1))
            foreach (WeaponRow r in twins) r.Marks.Add("two items share this id");
    }

    static bool Outside(float factor, D.DamageKind kind)
    {
        if (kind == D.DamageKind.Blunt) return false;
        float sharp = factor / (kind == D.DamageKind.Cut ? D.Tuning.GoodEdgeFactor : D.Tuning.GoodPointFactor);
        return sharp < D.Tuning.MinSharpness || sharp > D.Tuning.MaxSharpness;
    }

    public static void Armours(List<ArmourRow> rows)
    {
        foreach (ArmourRow r in rows)
        {
            var named = Names.Materials(r.Item.Name);
            if (named.Count > 0 && !named.Contains(r.Material)) r.Marks.Add($"named like {string.Join(" and ", named).ToLowerInvariant()}, filed as {r.Material.ToString().ToLowerInvariant()}");
            string group = (r.Item.ModifierGroup ?? "").Replace("cloth_unarmoured", "cloth").Replace("chain", "mail");
            if (group != "" && group != r.Material.ToString().ToLowerInvariant()) r.Marks.Add($"quality names come from the {group} list, filed as {r.Material.ToString().ToLowerInvariant()}");
            if (r.Value <= 0f) r.Marks.Add("no armour where it is worn");
        }
        foreach (var group in rows.Where(r => r.Value > 0f).GroupBy(r => (r.Slot, r.Material)))
        {
            if (group.Count() < 6) continue;
            float value = Rows.Median(group.Select(r => r.Value)), points = Rows.Median(group.Select(r => r.Value / Math.Max(0.1f, r.Kg)));
            foreach (ArmourRow r in group)
            {
                if (r.Value > value * HighValue && r.Value >= 15f) r.Marks.Add($"value {r.Value:0}, usual for its slot and material {value:0}");
                float share = r.Value / Math.Max(0.1f, r.Kg) / points;
                if (r.Value >= 10f && (share < FewPoints || share > ManyPoints)) r.Marks.Add($"{r.Value:0} armour for {r.Kg:0.0} kg, {share:0.0} x the usual");
            }
        }
    }
}
