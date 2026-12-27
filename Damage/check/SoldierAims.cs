using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>
/// Soldiers without Combat's spread (CombatAimsSoldiers off): every stat must be what it is with archery switched off, whoever else is connected.
/// With it, as by default, only how far his shots stray may differ.
/// </summary>
static class SoldierAims
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly PropertyInfo[] Named = typeof(AgentDrivenProperties).GetProperties().Where(x => x.PropertyType == typeof(float) && x.CanRead && x.GetIndexParameters().Length == 0).OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
    static readonly string[] Straying = { "WeaponInaccuracy", "WeaponMaxUnsteadyAccuracyPenalty", "WeaponRotationalAccuracyPenaltyInRadians" };
    static float Of(float[] stats, string name) => stats[Array.FindIndex(Named, x => x.Name == name)];

    /// <param name="who">What is connected, for the text.</param>
    /// <param name="alone">Nobody has a figure at all.</param>
    /// <param name="combat">Null: a stand-in that has a spread for everyone. Otherwise the real Combat, told of its archers here.</param>
    public static void Run(string who, Action<int> combat = null, bool alone = false)
    {
        AgentStatCalculateModel model = MissionGameModels.Current.AgentStatCalculateModel;
        FieldInfo current = typeof(Mission).GetField("_current", Any); object outside = current.GetValue(null);
        var battle = (Mission)RuntimeHelpers.GetUninitializedObject(typeof(Mission)); GC.SuppressFinalize(battle); current.SetValue(null, battle);
        Func<int, float?> aim = Hooks.Aim; Func<int, Pace?> pace = Hooks.Pace; var speeds = Hooks.RangedPace; bool archery = Tuning.CombatAims, soldiers = Tuning.CombatAimsSoldiers;
        int asked = 0; float says = 0.03f;
        if (alone) Hooks.Aim = null;
        else if (combat == null) Hooks.Aim = _ => { asked++; return says; };
        try
        {
            string differs = "", strays = ""; int figures = 0; var all = new List<float>(); int cases = 0;
            foreach (WeaponClass type in new[] { WeaponClass.Bow, WeaponClass.Crossbow, WeaponClass.Javelin })
            {
                MissionWeapon weapon = Checks.Weapon(type, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce);
                Checks.Set(weapon.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon);
                foreach (bool wounded in new[] { false, true })
                    foreach (float swing in new[] { 1f, 0.7f })
                    {
                        Tuning.CombatAimsSoldiers = false; asked = 0; // making him updates his stats too
                        Agent archer = RealCombat.Armed(61, weapon); WithCombat.Forget(archer);
                        if (wounded) Soldiers.Of(archer).Body.Hit(new HitResult { Kind = DamageKind.Cut, Part = BodyPart.Arms, Wound = 20 }, 20, false, 0);
                        combat?.Invoke(61);
                        if (combat != null && !(Hooks.Aim(61) > 0f)) differs += " (Combat has no figure for him, so this shows nothing)";
                        Hooks.RangedPace = (_, _, _, _) => new ShotSpeeds(0.9f, 0.8f, 0.7f); // Gear
                        Hooks.Pace = _ => new Pace(1f, swing, 1f);
                        float[] Stats()
                        {
                            var p = new AgentDrivenProperties { WeaponMaxUnsteadyAccuracyPenalty = 0.3f, WeaponMaxMovementAccuracyPenalty = 0.2f, WeaponRotationalAccuracyPenaltyInRadians = 0.1f };
                            model.UpdateAgentStats(archer, p);
                            return Named.Select(x => (float)x.GetValue(p)).Append(model.GetWeaponInaccuracy(archer, weapon.CurrentUsageItem, 100)).ToArray();
                        }
                        Tuning.CombatAimsSoldiers = false;
                        Tuning.CombatAims = true; float[] now = Stats();
                        Tuning.CombatAims = false; float[] game = Stats(); int silent = asked;
                        // As by default: the figure Combat gives, with the game's extras, and nothing else changes.
                        Tuning.CombatAims = Tuning.CombatAimsSoldiers = true; float[] both = Stats(); float? told = Hooks.Aim?.Invoke(61); asked = silent;
                        for (int i = 0; i < both.Length; i++) if (both[i] != game[i] && i < Named.Length && !Straying.Contains(Named[i].Name)) strays += $" {type} {Named[i].Name}";
                        if (told > 0f ? !(Math.Abs(both[^1] - told.Value) < 0.00001f) || Of(both, "WeaponMaxUnsteadyAccuracyPenalty") != 0f || Of(both, "WeaponMaxMovementAccuracyPenalty") != Of(game, "WeaponMaxMovementAccuracyPenalty") : !both.SequenceEqual(game)) strays += $" {type} {both[^1]:0.0000} for {told:0.0000}";
                        if (told > 0f) figures++;
                        cases++; all.AddRange(now);
                        if (!now.SequenceEqual(game)) differs += $" {type}{(wounded ? ", wounded" : "")}{(swing < 1f ? ", tired" : "")}";
                        WithCombat.Forget(archer);
                    }
            }
            Tuning.CombatAims = true;
            // FNV over the bits, so that two builds of Damage can be compared by their output.
            uint print = 2166136261; foreach (float f in all) print = (print ^ (uint)BitConverter.SingleToInt32Bits(f)) * 16777619;
            Checks.Check(differs == "" && asked == 0 && all.Count > cases * 20, $"{who}: a soldier's {all.Count / cases} stats with bow, crossbow and javelin, sound or wounded, fresh or tired, are those without Combat's archery, and it isn't asked about him ({print:x8})" + differs);
            Checks.Check(strays == "" && figures == (alone ? 0 : cases), alone ? $"{who}: nothing changes for soldiers when they are to have it" : $"{who}: with it, as by default, only how far his shots stray changes, to its figure" + strays);
            Tuning.CombatAimsSoldiers = false;
            if (combat != null || alone) return;

            // The same man once he is the player, and once he no longer is.
            MissionWeapon bow = Checks.Weapon(WeaponClass.Bow, 1f, 100, 0.1f, 0.5f, 0f, 2.8f, DamageTypes.Pierce); Checks.Set(bow.CurrentUsageItem, "WeaponFlags", WeaponFlags.RangedWeapon);
            Agent man = RealCombat.Armed(62, bow); WithCombat.Forget(man); says = 0f;
            float Strays() { var p = new AgentDrivenProperties(); model.UpdateAgentStats(man, p); return p.WeaponInaccuracy; }
            float soldier = Strays(); Checks.Set(battle, "_mainAgent", man); float player = Strays(); Checks.Set(battle, "_mainAgent", null); float again = Strays();
            Checks.Check(soldier > 0f && player == 0f && again == soldier, $"{who}: the player's hidden spread is nothing while his aim sways, and a man he takes over or leaves has the game's own aim");
            WithCombat.Forget(man);
        }
        finally { Hooks.Aim = aim; Hooks.Pace = pace; Hooks.RangedPace = speeds; Tuning.CombatAims = archery; Tuning.CombatAimsSoldiers = soldiers; current.SetValue(null, outside); typeof(StatModel).GetMethod("ForgetAll", Any)?.Invoke(null, null); }
    }
}
