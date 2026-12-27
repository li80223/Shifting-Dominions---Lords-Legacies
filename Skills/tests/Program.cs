using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulSkills.Rules;
using static OverhaulSkills.Rules.WeaponSkill;

class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;

    static readonly string[] Melee = { "Dagger", "OneHandedSword", "TwoHandedSword", "Mace", "TwoHandedMace", "OneHandedAxe", "TwoHandedAxe", "OneHandedPolearm", "TwoHandedPolearm" };

    static int Main()
    {
        List();
        Soldiers();
        Heroes();
        BranchesOfHeroes();
        BranchesOfSoldiers();
        TheField();
        Perks();
        EffectTable();
        Fighters();
        PerksAndEffects();
        Switches();
        Matched();
        Files();
        Lessons();
        Contract();
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    static void List()
    {
        Check(new[] { "Dagger", "OneHandedSword", "TwoHandedSword" }.All(k => WeaponSkills.Ours(k) == Blades), "user: daggers, swords and greatswords are blades");
        Check(new[] { "Mace", "TwoHandedMace", "OneHandedAxe", "TwoHandedAxe" }.All(k => WeaponSkills.Ours(k) == Blunt), "user: maces, hammers and axes are blunt");
        Check(new[] { "OneHandedPolearm", "TwoHandedPolearm", "LowGripPolearm" }.All(k => WeaponSkills.Ours(k) == Spears), "user: spears, lances and bladed polearms are spears");
        Check(new[] { "Bow", "Crossbow", "Javelin", "ThrowingAxe", "ThrowingKnife", "Sling" }.All(k => WeaponSkills.Ours(k) == WeaponSkills.Today(k)), "bow, crossbow and thrown stay where they were");
        Check(WeaponSkills.Kinds.Where(k => WeaponSkills.Ours(k) != WeaponSkills.Today(k)).OrderBy(k => k).SequenceEqual(new[] { "Mace", "OneHandedAxe", "TwoHandedSword" }),
            "only three kinds move: greatswords, one-handed maces and one-handed axes");
        Check(WeaponSkills.Ours("Banner") == None && WeaponSkills.Ours(null) == None && WeaponSkills.Ours("Halberd2000") == None, "a kind we don't know is left to the game");
        Check(Enumerable.Range(WeaponSkills.First, WeaponSkills.Count - 1).Select(i => WeaponSkills.Slot((WeaponSkill)i)).Distinct().Count() == 6, "each skill has a slot of its own");
        Check(WeaponSkills.InHand("Mace", "LargeShield") == Blunt, "a mace with a shield fights with blunt");
        Check(WeaponSkills.InHand("OneHandedPolearm", "SmallShield") == Spears && WeaponSkills.InHand("OneHandedSword", null) == Blades, "a shield follows the weapon beside it");
        Check(WeaponSkills.InHand(null, "LargeShield") == Blades && WeaponSkills.InHand("LargeShield", null) == Blades, "a shield alone uses blades, the slot the game gives it");
        Check(WeaponSkills.InHand(null, null) == None, "bare hands have no weapon skill");
        Check(WeaponSkills.InHand(null, "Dagger") == Blades && WeaponSkills.InHand("Mace", "Dagger") == Blunt, "two weapons: the main hand counts, the other one when it is empty");
        Check(WeaponSkills.InHand("Banner", "LargeShield") == Blades && WeaponSkills.InHand("Banner", null) == None, "a banner has no skill and doesn't hide the shield");

        // Weapons with several uses: the use in hand decides, and the first one when nobody holds it. In the game's order.
        string[] bastard = { "OneHandedSword", "TwoHandedSword", "OneHandedSword" }, axe = { "ThrowingAxe", "OneHandedAxe" }, knife = { "ThrowingKnife", "Dagger" },
            javelin = { "Javelin", "OneHandedPolearm" }, spear = { "OneHandedPolearm", "TwoHandedPolearm", "Javelin" }, greatAxe = { "OneHandedAxe", "TwoHandedAxe" };
        Check(WeaponSkills.AllOf(bastard).SequenceEqual(new[] { Blades }) && WeaponSkills.AllOf(greatAxe).SequenceEqual(new[] { Blunt }), "changing the grip never changes the skill");
        Check(WeaponSkills.OfItem(axe) == Thrown && WeaponSkills.InHand("OneHandedAxe", "SmallShield") == Blunt, "a throwing axe is thrown as an item, blunt in the hand");
        Check(WeaponSkills.AllOf(knife).SequenceEqual(new[] { Thrown, Blades }) && WeaponSkills.AllOf(javelin).SequenceEqual(new[] { Thrown, Spears }), "a throwing knife is also blades, a javelin also spears");
        Check(WeaponSkills.OfItem(spear) == Spears, "a spear that can be thrown is still a spear");
        Check(WeaponSkills.OfItem(new[] { "LargeShield" }) == None && WeaponSkills.OfItem(null) == None, "a shield on its own belongs to no skill");

        Check(WeaponSkills.HeadOf("TwoHandedPolearm", true, true) == ShaftHead.Blade && WeaponSkills.HeadOf("TwoHandedPolearm", false, false) == ShaftHead.Point
            && WeaponSkills.HeadOf("TwoHandedPolearm", true, false) == ShaftHead.Hammer, "glaive, pike and pole hammer are told apart by their swing");
        Check(WeaponSkills.HeadOf("TwoHandedAxe", true, true) == ShaftHead.NoShaft && WeaponSkills.HeadOf("Javelin", false, false) == ShaftHead.NoShaft, "an axe is no polearm, nor is a javelin in flight");
        Check(WeaponSkills.Kinds.All(k => WeaponSkills.UseOf(k) != Use.None) && WeaponSkills.UseOf("Halberd2000") == Use.None, "every kind in the table has a use");
        Check(WeaponSkills.Level(-5) == 0 && Near(WeaponSkills.Level(150), 0.5f) && WeaponSkills.Level(330) == 1, "skill is told as 0 to 1");
    }

    static void Soldiers()
    {
        var maceMan = new SkillSet(130, 20, 60, 5, 5, 10);
        SkillSet now = Conversion.Soldier(maceMan, new[] { "Mace", "LargeShield" });
        Check(now[Blunt] == 130, "a mace man with 130 one-handed and 20 two-handed keeps his 130");
        Check(now[Blades] == 130, "his shield, and what the game reads with a shield, stay at 130");
        Check(now[Spears] == 60 && now[Bow] == 5 && now[Crossbow] == 5 && now[Thrown] == 10, "nothing else about him changes");

        now = Conversion.Soldier(new SkillSet(40, 150, 60), new[] { "TwoHandedSword" });
        Check(now[Blades] == 150 && now[Blunt] == 150, "a greatsword man takes his two-handed skill along");
        now = Conversion.Soldier(new SkillSet(90, 30, 60), new[] { "TwoHandedSword", "OneHandedSword" });
        Check(now[Blades] == 90, "a bastard sword takes the better of its two old skills");
        now = Conversion.Soldier(new SkillSet(130, 100, 60), new[] { "OneHandedSword", "TwoHandedAxe", "SmallShield" });
        Check(now[Blades] == 130 && now[Blunt] == 100, "sword and great axe: both stay as they were");
        now = Conversion.Soldier(new SkillSet(70, 20, 120, 160), new[] { "Bow", "Arrow", "OneHandedAxe" });
        Check(now[Blunt] == 70 && now[Bow] == 160, "an archer keeps his bow, and his side axe stays usable");
        now = Conversion.Soldier(new SkillSet(70, 20, 120), new[] { "Javelin", "OneHandedPolearm" });
        Check(now.Same(new SkillSet(70, 20, 120)), "a javelin man doesn't change");
        Check(Conversion.Soldier(new SkillSet(70, 20, 120), new string[0]).Same(new SkillSet(70, 20, 120)), "no weapons, no change");

        // Whatever he carries, nobody fights worse than before, and nobody fights better than his best old skill.
        var random = new Random(3);
        bool worse = false, tooGood = false, twice = false;
        for (int i = 0; i < 20000; i++)
        {
            var old = new SkillSet(random.Next(300), random.Next(300), random.Next(300));
            string[] carried = Enumerable.Range(0, random.Next(1, 5)).Select(_ => Melee[random.Next(Melee.Length)]).ToArray();
            now = Conversion.Soldier(old, carried);
            foreach (string kind in carried)
            {
                worse |= now[WeaponSkills.Ours(kind)] < old[WeaponSkills.Today(kind)];
                tooGood |= now[WeaponSkills.Ours(kind)] > Math.Max(old[Blades], Math.Max(old[Blunt], old[Spears]));
            }
            twice |= new[] { Blades, Blunt, Spears }.Any(s => now[s] < old[s] && !carried.Any(k => WeaponSkills.Ours(k) == s));
        }
        Check(!worse, "20,000 random soldiers: none is worse with anything he carries");
        Check(!tooGood, "... none is better than his best old skill");
        Check(!twice, "... no skill for weapons he doesn't carry goes down");
    }

    static void Heroes()
    {
        SkillSet now = Conversion.Hero(new SkillSet(120, 200, 80), new[] { "TwoHandedSword" });
        Check(now[Blades] == 200 && now[Blunt] == 120, "a lord with a greatsword: his 200 becomes blades, his 120 blunt");
        now = Conversion.Hero(new SkillSet(200, 50, 80), new[] { "Mace", "LargeShield" });
        Check(now[Blunt] == 200 && now[Blades] == 50, "a lord with a mace: his 200 becomes blunt, his 50 blades");
        now = Conversion.Hero(new SkillSet(200, 50, 80), new[] { "OneHandedSword", "LargeShield", "OneHandedPolearm" });
        Check(now.Same(new SkillSet(200, 50, 80)), "a lord with a sword doesn't change");
        now = Conversion.Hero(new SkillSet(200, 50, 80, 150), new[] { "Bow", "Arrow", "TwoHandedPolearm" });
        Check(now.Same(new SkillSet(200, 50, 80, 150)), "a lord with neither doesn't change");
        now = Conversion.Hero(new SkillSet(150, 40, 80), new[] { "OneHandedSword", "Mace" });
        Check(now[Blades] == 150 && now[Blunt] == 150, "sword and mace: he was good with both and stays so");

        var random = new Random(4);
        bool worse = false, gained = false;
        for (int i = 0; i < 20000; i++)
        {
            var old = new SkillSet(random.Next(300), random.Next(300), random.Next(300));
            string[] carried = Enumerable.Range(0, random.Next(1, 3)).Select(_ => Melee[random.Next(Melee.Length)]).ToArray();
            now = Conversion.Hero(old, carried);
            foreach (string kind in carried) worse |= now[WeaponSkills.Ours(kind)] < old[WeaponSkills.Today(kind)];
            bool both = carried.Any(k => WeaponSkills.Ours(k) == Blades) && carried.Any(k => WeaponSkills.Ours(k) == Blunt);
            gained |= !both && now[Blades] + now[Blunt] != old[Blades] + old[Blunt];
        }
        Check(!worse, "20,000 random heroes: none is worse with what he carries");
        Check(!gained, "... and none gains skill, unless he carries blades and blunt weapons both");
    }

    static string[] Of(Branch branch) => PerkPlan.All.Where(p => p.Branch == branch).Select(p => p.Id).ToArray();
    static string Last(GameSkill skill) => PerkPlan.LastOf(skill).Id;

    static void BranchesOfHeroes()
    {
        Standing none = Branches.OfHero(new string[0]);
        Check(none.Strength == 0 && none.Agility == 0 && none.Shock == 0 && none.Scout == 0, "no perks, no branch");
        Standing strong = Branches.OfHero(Of(Branch.Strength).Append(Last(GameSkill.Athletics)).ToArray());
        Check(Near(strong.Strength, 1) && strong.Agility == 0, "every strength perk and the last one: all the way");
        Standing scout = Branches.OfHero(Of(Branch.Scout).Append(Last(GameSkill.Riding)).ToArray());
        Check(Near(scout.Scout, 1) && scout.Shock == 0 && scout.Strength == 0, "the same for scout, and it says nothing about strength");
        string[] mixed = Of(Branch.Strength).Take(4).Concat(Of(Branch.Agility).Skip(4)).ToArray();
        Standing mix = Branches.OfHero(mixed);
        Check(Near(mix.Strength, 4 / 8f) && Near(mix.Agility, 3 / 8f), "mixing pair by pair is allowed");
        mix = Branches.OfHero(mixed.Append(Last(GameSkill.Athletics)).ToArray());
        Check(Near(mix.Strength, 5 / 8f) && Near(mix.Agility, 3 / 8f), "the last perk follows the branch with more picks");
        Standing even = Branches.OfHero(Of(Branch.Shock).Take(2).Concat(Of(Branch.Scout).Skip(2)).Append(Last(GameSkill.Riding)).ToArray());
        Check(Near(even.Shock, even.Scout) && Near(even.Shock + even.Scout, 1), "when both are level it is split");
        Check(Branches.Leading(mixed, GameSkill.Athletics) == Branch.Strength && Branches.Leading(new string[0], GameSkill.Riding) == Branch.None, "which branch leads can be asked");
        Check(Branches.OfHero(null).Strength == 0, "no list of perks is no perks");
    }

    static void TheField()
    {
        var field = new Lineup<string>();
        string archer = new string("archer".ToCharArray()), other = new string("archer".ToCharArray());
        Check(!field.TryGet(7, out _) && !field.TryGet(-1, out _), "nobody is found on an empty field");
        field.Enter(7, archer, true);
        Check(field.TryGet(7, out string found) && ReferenceEquals(found, archer), "a man is found by his number");
        field.Enter(8, "horse", false);
        Check(!field.TryGet(8, out _), "a horse isn't");
        field.Enter(7, other, true);
        field.Leave(7, archer);
        Check(field.TryGet(7, out found) && ReferenceEquals(found, other), "when a number is given out again, the man who had it can't take the new one off");
        field.Leave(7, other);
        Check(!field.TryGet(7, out _), "a man who is gone isn't found");
        field.Enter(9, archer, true);
        field.Enter(9, "horse", false);
        Check(!field.TryGet(9, out _), "a horse that gets a dead man's number doesn't get his strength");
        field.Enter(3, archer, true);
        field.Clear();
        Check(!field.TryGet(3, out _), "after the battle nobody is left");
        Check(Near(Branches.OfSoldier(130, 0, new Kit { ArmourKg = 12 }).Strength, Branches.OfSoldier(130, 250, new Kit { ArmourKg = 12, Horse = true, BowOrCrossbow = true, Spear = true }).Strength), "his strength depends on athletics and armour alone, not on horse or weapons");
        Check(Near(Branches.OfSoldier(0, 0, new Kit { ArmourKg = 40 }).Strength, 0) && Near(Branches.OfSoldier(200, 0, new Kit()).Strength, 0), "no athletics or no armour: no strength");
    }

    static void BranchesOfSoldiers()
    {
        Standing plate = Branches.OfSoldier(150, 40, new Kit { ArmourKg = 30 });
        Check(Near(plate.Strength, 0.5f) && plate.Agility == 0, "user: heavy armour is strength");
        Standing cloth = Branches.OfSoldier(150, 40, new Kit { ArmourKg = 3 });
        Check(cloth.Strength == 0 && Near(cloth.Agility, 0.5f), "user: light armour is agility");
        Check(plate.Shock == 0 && plate.Scout == 0, "a man on foot has no riding branch");
        Standing mail = Branches.OfSoldier(150, 40, new Kit { ArmourKg = (Tuning.LightArmourKg + Tuning.HeavyArmourKg) / 2 });
        Check(Near(mail.Strength, mail.Agility) && Near(mail.Strength + mail.Agility, 0.5f), "between them he is some of each");
        Standing lancer = Branches.OfSoldier(100, 240, new Kit { ArmourKg = 20, Horse = true, Spear = true });
        Check(Near(lancer.Shock, 0.8f) && lancer.Scout == 0, "a lancer is shock");
        Standing archer = Branches.OfSoldier(100, 240, new Kit { ArmourKg = 8, Horse = true, BowOrCrossbow = true });
        Check(Near(archer.Scout, 0.8f) && archer.Shock == 0, "a mounted archer is scout");
        Standing guard = Branches.OfSoldier(100, 240, new Kit { ArmourKg = 20, Horse = true, BowOrCrossbow = true, Spear = true });
        Check(guard.Scout > guard.Shock && guard.Shock > 0, "a mounted archer with a spear is mostly scout");
        Standing javelins = Branches.OfSoldier(100, 240, new Kit { ArmourKg = 8, Horse = true, Thrown = true });
        Check(Near(javelins.Scout, javelins.Shock), "javelin cavalry is half and half");
        Check(Near(Branches.OfSoldier(900, 0, new Kit { ArmourKg = 40 }).Strength, 1), "nobody goes past 1");

        // The same scale for both: a soldier of middling skill and a hero who took every perk open to him are about as far along.
        float hero = Branches.OfHero(Of(Branch.Strength).Where(id => PerkPlan.All.First(p => p.Id == id).Tier * 25 <= 150).ToArray()).Strength;
        Check(Math.Abs(hero - plate.Strength) <= 0.13f, $"at Athletics 150 soldier and hero stand close together ({plate.Strength:0.00} and {hero:0.00})");
    }

    static void Perks()
    {
        int Count(GameSkill s) => PerkPlan.All.Count(p => p.Skill == s);
        Check(Count(GameSkill.Athletics) == 21 && Count(GameSkill.Riding) == 20, "every perk of Athletics (21) and Riding (20) is in the plan");
        Check(Count(GameSkill.Blades) == 21 && Count(GameSkill.Blunt) == 18 && Count(GameSkill.Spears) == 21, "every melee perk is in the plan (21, 18, 21)");
        Check(PerkPlan.All.Select(p => p.Id).Distinct().Count() == PerkPlan.All.Count, "no perk twice");

        var pairs = PerkPlan.All.GroupBy(p => (p.Skill, p.Tier)).ToList();
        Check(pairs.All(g => g.Count() <= 2), "at most two perks per tier");
        var opposite = new Dictionary<Branch, Branch> { [Branch.Strength] = Branch.Agility, [Branch.Agility] = Branch.Strength, [Branch.Shock] = Branch.Scout, [Branch.Scout] = Branch.Shock };
        Check(pairs.All(g => g.All(p => p.Branch == Branch.None) || g.Count() == 2 && g.First().Branch == opposite[g.Last().Branch]), "each pair is one branch against the other, or neither");
        Check(PerkPlan.StepsIn(Branch.Strength) == 7 && PerkPlan.StepsIn(Branch.Agility) == 7, "seven steps of strength, seven of agility");
        Check(PerkPlan.StepsIn(Branch.Shock) == 4 && PerkPlan.StepsIn(Branch.Scout) == 4, "four steps of shock, four of scout");
        Check(PerkPlan.All.Where(p => p.Branch != Branch.None).All(p => p.Plan != Plan.Keep), "a perk with a branch says so in its text");
        Check(PerkPlan.All.Where(p => p.Instead != Knack.None).All(p => p.Plan == Plan.Replace || p.Plan == Plan.ReplaceSecond), "a knack always takes the place of an old effect");
        Check(PerkPlan.All.Where(p => p.Plan == Plan.Replace).All(p => p.Instead != Knack.None || p.Branch != Branch.None || p == PerkPlan.LastOf(p.Skill)), "no perk is left empty: each gives a knack or a step");
        Check(PerkPlan.All.Count(p => p.Skill < GameSkill.Athletics && p.Plan == Plan.Replace) == 15, "fifteen melee perks only add damage");

        string[] duelist = { "OneHandedDuelist", "OneHandedDeadlyPurpose", "PolearmGuards" };
        Check(PerkPlan.Knacks(duelist, Blades) == (Knack.Parry | Knack.Gaps), "knacks count with the weapon they belong to");
        Check(PerkPlan.Knacks(duelist, Spears) == Knack.Gaps && PerkPlan.Knacks(duelist, Blunt) == Knack.None, "... and not with another");
        Check(PerkPlan.Knacks(duelist, Bow) == Knack.None && PerkPlan.Knacks(null, Blades) == Knack.None, "none for bows, none without perks");
    }

    static readonly Effect[] AllEffects = Enum.GetValues(typeof(Effect)).Cast<Effect>().Where(e => e != Effect.None).ToArray();
    static Fighter Hero(float riding, params string[] perks) => Fighter.Hero(new SkillSet(150, 150, 150, 150, 150, 150), 150, riding, perks);
    static float Sum(float a, float b) => a + b;

    static void EffectTable()
    {
        Check(Effects.All.Select(r => r.Effect).OrderBy(e => e).SequenceEqual(AllEffects.OrderBy(e => e)), "every effect stands in the table once, so it has one owner");
        Knack[] knacks = Enum.GetValues(typeof(Knack)).Cast<Knack>().Where(k => k != Knack.None).ToArray();
        Check(knacks.All(k => Effects.All.Count(r => r.Knack == k) == 1), "each knack gives exactly one effect");
        Check(Effects.All.Where(r => r.Knack != Knack.None).All(r => (r.Owner == Owner.Combat) == (r.Knack <= Knack.Breath)), "Combat applies the knacks from parry to breath, Damage the rest, as in the contract");
        Check(Effects.All.All(r => r.Branch != Branch.None && r.FromBranch != 0 || r.Knack != Knack.None && r.FromKnack != 0), "no effect is empty");
        Check(new[] { Branch.Strength, Branch.Agility, Branch.Shock, Branch.Scout }.All(b => Effects.All.Count(r => r.Branch == b) >= 3), "every branch gives at least three things");
        Check(Effects.SaddleLoss(0) == 1 && Near(Effects.SaddleLoss(100), 0.5f) && Effects.SaddleLoss(200) == 0 && Effects.SaddleLoss(300) == 0, "control in the saddle is learned until riding 200");
        Check(Near(Effects.SaddleSpeed(1), 0.7f) && Effects.SaddleSpeed(0) == 1 && Effects.SaddleDamage(1) == 1, "a poor rider strikes slower; his blow isn't weakened a second time");
    }

    static void Fighters()
    {
        var sword = new Moment { Weapon = "OneHandedSword", Health = 1, HitKind = HitKind.Swing };
        Fighter plain = Hero(150), strong = Hero(150, Of(Branch.Strength).Append(Last(GameSkill.Athletics)).ToArray()), quick = Hero(150, Of(Branch.Agility).Append(Last(GameSkill.Athletics)).ToArray());
        Check(AllEffects.All(e => plain.Change(e, sword) == 0), "a man without perks gets nothing: everything else is the owners' own rule");
        Check(Near(strong.Change(Effect.GuardStrength, sword), 0.10f) && strong.Change(Effect.GuardSpeed, sword) == 0, "user: a strong man has the stronger guard");
        Check(Near(quick.Change(Effect.GuardSpeed, sword), 0.10f) && quick.Change(Effect.PushForce, sword) == 0 && quick.Change(Effect.SprintSpeed, sword) > 0, "user: an agile man has the faster guard and sprint");
        Check(strong.Change(Effect.DrawWeight, sword) == 0 && strong.Change(Effect.DrawWeight, new Moment { Weapon = "Bow" }) > 0 && strong.Change(Effect.ThrownPower, new Moment { Weapon = "Javelin" }) > 0, "heavy bows only with a bow, harder throws with a javelin");

        Check(Near(strong.Change(Effect.ThrownPower, new Moment { Weapon = "OneHandedSword" }), 0.10f) && Near(strong.Change(Effect.ThrownPower, new Moment()), 0.10f), "a javelin keeps its force when it lands after he drew his sword");
        string[] shockPerks = Of(Branch.Shock).Append(Last(GameSkill.Riding)).ToArray(), scoutPerks = Of(Branch.Scout).Append(Last(GameSkill.Riding)).ToArray();
        Fighter shock = Hero(100, shockPerks), scout = Hero(100, scoutPerks), rider = Hero(100);
        Moment lance = new Moment { Weapon = "OneHandedPolearm", Mounted = true, Health = 1 }, bow = new Moment { Weapon = "Bow", Mounted = true, Health = 1 }, javelin = new Moment { Weapon = "Javelin", Mounted = true, Health = 1 };
        Check(Near(rider.SaddleLoss(Effect.SaddleStrike, lance), 0.5f) && Near(shock.SaddleLoss(Effect.SaddleStrike, lance), 0.25f) && Near(scout.SaddleLoss(Effect.SaddleStrike, lance), 0.5f), "user: shock halves what a rider loses with melee weapons");
        Check(Near(scout.SaddleLoss(Effect.SaddleAim, bow), 0.25f) && Near(scout.SaddleLoss(Effect.SaddleReload, bow), 0.25f) && Near(shock.SaddleLoss(Effect.SaddleAim, bow), 0.5f), "user: scout does the same for bow and crossbow");
        Check(Near(shock.SaddleLoss(Effect.SaddleAim, javelin), 0.25f) && Near(scout.SaddleLoss(Effect.SaddleAim, javelin), 0.25f), "javelins are helped by either");
        lance.Mounted = false;
        Check(shock.Change(Effect.HorseSpeed, lance) == 0 && shock.SaddleLoss(Effect.SaddleStrike, lance) == 0, "on foot a riding branch does nothing");

        Fighter fencer = Hero(150, "OneHandedDuelist", "OneHandedDeadlyPurpose");
        Check(Near(fencer.Change(Effect.ParryWindow, sword), 0.03f), "a duelist's parry window is 0.03 s wider");
        sword.OffHand = "SmallShield";
        Check(fencer.Change(Effect.ParryWindow, sword) == 0 && fencer.Change(Effect.GapChance, sword) > 0, "... not behind a shield; his other knack stays");
        Check(fencer.Change(Effect.GapChance, new Moment { Weapon = "Mace", HitKind = HitKind.Swing }) == 0, "... and not with a mace");
        Fighter wild = Hero(150, "TwoHandedBerserker"), sure = Hero(150, "TwoHandedConfidence");
        Moment axe = new Moment { Weapon = "TwoHandedAxe", Health = 0.4f }, fresh = new Moment { Weapon = "TwoHandedAxe", Health = 0.95f };
        Check(wild.Change(Effect.AttackBreath, axe) < 0 && wild.Change(Effect.AttackBreath, fresh) == 0 && sure.Change(Effect.GuardStrength, fresh) > 0 && sure.Change(Effect.GuardStrength, axe) == 0, "one knack for the wounded, one for the unhurt");
        Fighter both = Hero(150, Of(Branch.Agility).Append(Last(GameSkill.Athletics)).Append("TwoHandedBladeMaster").ToArray());
        Check(Near(both.Change(Effect.GuardSpeed, fresh), 0.20f), "branch and knack are added, not multiplied");
        Fighter knight = Hero(100, shockPerks.Append("PolearmCavalry").ToArray());
        lance.Mounted = true;
        Check(Near(knight.SaddleLoss(Effect.SaddleStrike, lance), 0.125f), "a shock rider with the saddle knack keeps a quarter of the loss");

        Fighter soldier = Fighter.Soldier(new SkillSet(60, 90, 30), 150, 0, new Kit { ArmourKg = 30 });
        Check(soldier.Skill(axe) == 90 && soldier.Knacks(axe) == Knack.None && Near(soldier.Change(Effect.PushForce, axe), 0.10f), "a soldier has skill and branch, no knacks");

        // Whatever he picks, at any moment, no effect runs away.
        var random = new Random(5);
        string[] kinds = WeaponSkills.Kinds.ToArray();
        string[][] pairs = PerkPlan.All.GroupBy(p => (p.Skill, p.Tier)).Select(g => g.Select(p => p.Id).ToArray()).ToArray();   // one of each pair, as in the game
        bool wildly = false;
        for (int i = 0; i < 5000; i++)
        {
            Fighter f = Hero(random.Next(300), pairs.Where(_ => random.Next(4) > 0).Select(g => g[random.Next(g.Length)]).ToArray());
            var now = new Moment { Weapon = kinds[random.Next(kinds.Length)], Mounted = random.Next(2) == 0, Running = random.Next(2) == 0, HitKind = (HitKind)random.Next(8), Health = (float)random.NextDouble() };
            foreach (EffectRow row in Effects.All)
            {
                float c = f.Change(row.Effect, now), most = Math.Abs(Sum(row.FromBranch, row.FromKnack)) + 0.001f;
                wildly |= Math.Abs(c) > most || c * (row.FromBranch + row.FromKnack) < 0 || f.SaddleLoss(row.Effect, now) > 1;
            }
        }
        Check(!wildly, "5,000 random heroes: no effect beyond its own two gifts, none the wrong way round");
    }

    static void PerksAndEffects()
    {
        Effect all = AllEffects.Aggregate((a, b) => a | b);
        Check(PerkPlan.All.All(p => PerkPlan.Remains(p, Effect.None) == (true, true)), "alone, every perk works as in the game");
        Check(PerkPlan.All.All(p => PerkPlan.Remains(p, all) == (p.Plan != Plan.Replace, p.Plan != Plan.ReplaceSecond)), "with everything given, exactly the planned effects go");
        Check(PerkPlan.All.All(p => (p.Plan == Plan.Replace || p.Plan == Plan.ReplaceSecond) == (p.InItsPlace != Effect.None)), "every effect that goes has something in its place, no other perk does");
        Check(PerkPlan.All.Where(p => p.Branch != Branch.None && p.InItsPlace != Effect.None).All(p => Effects.All.Where(r => (r.Effect & p.InItsPlace) != 0).All(r => r.Branch == p.Branch)), "what replaces a branch perk comes from that same branch");
        Effect combat = Effects.All.Where(r => r.Owner == Owner.Combat).Select(r => r.Effect).Aggregate((a, b) => a | b);
        Perk arms = PerkPlan.All.First(p => p.Id == "AthleticsStrongArms"), fury = PerkPlan.All.First(p => p.Id == "AthleticsFury");
        Check(PerkPlan.Remains(arms, combat).First && !PerkPlan.Remains(fury, combat).First && !PerkPlan.Remains(arms, all).First, "with Combat alone, harder throws stay the perk's and the faster guard is the branch's");
        Check(PerkPlan.Remains(arms, all & ~Effect.ThrownPower).First && !PerkPlan.Remains(arms, Effect.ThrownPower).First, "Strong Arms keeps the game's bonus until Damage claims harder throws, and loses it for that claim alone");
        Check(PerkPlan.Remains(arms, Effect.ThrownPower).Second, "... its gift to the captain's men stays either way");
        Check(Effects.VigorInThrow(Effect.None) && Effects.VigorInThrow(all & ~Effect.HoldForce) && !Effects.VigorInThrow(Effect.HoldForce), "Vigor counts in throwing a man until Combat claims that force, and not after");
        Check(PerkPlan.All.Where(p => p.Instead != Knack.None).All(p => p.When == When.Always || p.When != (When.OnFoot | When.Mounted)), "no knack asks for the impossible");
    }

    static void Contract()
    {
        bool Same<A, B>() where A : struct, Enum where B : struct, Enum =>
            Enum.GetValues<A>().Select(v => v + "=" + Convert.ToInt32(v)).SequenceEqual(Enum.GetValues<B>().Select(v => v + "=" + Convert.ToInt32(v)));
        Check(Same<Effect, Overhaul.Contracts.SkillEffect>(), "contract: every effect has the same name and value");
        Check(Same<Knack, Overhaul.Contracts.Knack>() && Same<WeaponSkill, Overhaul.Contracts.SkillGroup>(), "contract: so have knacks and weapon groups");
        Check(Same<HitKind, Overhaul.Contracts.SkillMoment>(), "contract: so have the moments only the caller knows");

        // Each condition, through what the contract lets the caller say.
        float Ask(string perk, Effect effect, string weapon, HitKind blow, bool mounted = false, bool running = false) =>
            Hero(100, perk).Change(effect, new Moment { Weapon = weapon, Health = 0.7f, HitKind = blow, Mounted = mounted, Running = running });
        Check(Ask("OneHandedToBeBlunt", Effect.EdgeLoss, "Dagger", HitKind.Swing) < 0 && Ask("OneHandedToBeBlunt", Effect.EdgeLoss, "Dagger", HitKind.Stab) == 0, "the edge knack asks for a swing");
        Check(Ask("PolearmCleanThrust", Effect.WindUp, "OneHandedPolearm", HitKind.Stab) < 0 && Ask("PolearmCleanThrust", Effect.WindUp, "OneHandedPolearm", HitKind.Swing) == 0, "the shorter wind-up asks for a stab");
        Check(Ask("TwoHandedHeadBasher", Effect.KnockDown, "Mace", HitKind.Swing | HitKind.HeadHit) > 0 && Ask("TwoHandedHeadBasher", Effect.KnockDown, "Mace", HitKind.Swing) == 0
            && Ask("PolearmGuards", Effect.GapChance, "OneHandedPolearm", HitKind.Stab | HitKind.HeadHit) > 0, "two knacks ask for a hit to the head");
        Check(Ask("PolearmLancer", Effect.EdgeLoss, "TwoHandedPolearm", HitKind.Stab, true, true) < 0 && Ask("PolearmLancer", Effect.EdgeLoss, "TwoHandedPolearm", HitKind.Stab, true) == 0, "a couched lance is a stab, and only at speed");
        Check(Ask("TwoHandedRecklessCharge", Effect.GuardBreaking, "Mace", HitKind.None, false, true) > 0 && Ask("TwoHandedRecklessCharge", Effect.GuardBreaking, "Mace", HitKind.None, true, true) == 0, "guard breaking asks for a run on foot, which Skills sees itself");
        Check(Ask("OneHandedDeadlyPurpose", Effect.GapChance, "OneHandedSword", HitKind.HeadHit) == 0, "an arrow that lands after he drew his sword gets nothing from the sword");
        Check(Hero(100, "PolearmLancer").KnacksWith(Spears) == Knack.Edge && Hero(100, "PolearmLancer").KnacksWith(Blades) == Knack.None, "the list of knacks shows what he has, whatever the moment");
    }

    static void Lessons()
    {
        Check(Learning.Share(Lesson.Hit, 9) == 1, "a hit teaches what the game says, however often");
        Check(Learning.Share(Lesson.GuardHeld, 0) < Learning.Share(Lesson.Parry, 0) && Learning.Share(Lesson.Parry, 0) < Learning.Share(Lesson.Sweep, 0) && Learning.Share(Lesson.Sweep, 0) <= 1, "the harder the defence, the more it teaches, never more than a hit");
        Check(Enumerable.Range(0, 1000).Sum(i => Learning.Share(Lesson.Sweep, i)) <= 2.001f, "a thousand sweeps against one man teach no more than two hits");
        Check(Learning.Goes(Lesson.Parry, "Mace", "LargeShield") == Blunt && Learning.Goes(Lesson.Throw, "Mace", null) == None, "a guard teaches the weapon, a throw Athletics");
    }

    static Recruit Man(int level, SkillSet skills, float kg, bool horse, params string[] carried) =>
        new Recruit { Level = level, Skills = skills, Athletics = 70, Riding = 40, ArmourKg = kg, Horse = horse, Carried = carried };

    static void Matched()
    {
        Check(new[] { 1, 5, 6, 10, 11, 16, 21, 26, 31, 40 }.Select(Matching.Rank).SequenceEqual(new[] { 0, 0, 1, 1, 2, 3, 4, 5, 6, 6 }), "ranks follow the game's tiers");
        Check(Enumerable.Range(1, Tuning.MainBand.Length - 1).All(i => Tuning.MainBand[i].Low < Tuning.MainBand[i].High && Tuning.MainBand[i].High > Tuning.MainBand[i - 1].High && Tuning.MainBand[i].Low > Tuning.MainBand[i - 1].Low), "every rank's band lies above the one before");
        Check(Tuning.Jobs.Length == Enum.GetValues(typeof(Job)).Length, "every job has a line in the table");

        Job Of(params string[] carried) => Matching.JobOf(Man(16, new SkillSet(80, 80, 80, 80, 80, 40), 5, false, carried));
        Check(Of("Mace", "LargeShield") == Job.Line && Of("OneHandedSword") == Job.Line && Of("TwoHandedAxe") == Job.TwoHands && Of("Bow", "TwoHandedSword") == Job.Archer && Of("Crossbow", "LargeShield") == Job.Crossbow, "jobs on foot follow the gear");
        Check(Of("OneHandedPolearm", "TwoHandedPolearm") == Job.Line, "a spear that can also be held in both hands is no two-handed weapon");
        Job Rider(int thrown, params string[] carried) => Matching.JobOf(Man(16, new SkillSet(80, 80, 80, 80, 80, thrown), 5, true, carried));
        Check(Rider(40, "Bow", "OneHandedSword") == Job.Scout && Rider(40, "OneHandedSword", "Javelin") == Job.Shock && Rider(90, "OneHandedSword", "Javelin") == Job.Scout, "a rider with javelins is a scout only when he throws as well as he fights");

        Recruit inside = Matching.Match(Man(16, new SkillSet(80, 20, 70, 5, 5, 10), 5, false, "OneHandedSword", "OneHandedPolearm", "LargeShield"));
        Check(inside.Skills.Same(new SkillSet(80, 20, 70, 5, 5, 10)) && inside.Athletics == 70 && inside.Riding == 40, "who is inside his band keeps every number");
        Recruit weak = Matching.Match(Man(26, new SkillSet(110, 20, 30, 5, 5, 10), 5, false, "OneHandedSword", "OneHandedPolearm", "LargeShield"));
        Check(weak.Skills[Blades] == 140 && weak.Skills[Spears] > 100 && weak.Skills[Spears] < weak.Skills[Blades], "a weak veteran is raised, his spare less than his sword");
        Check(weak.Skills[Blunt] == 20 && weak.Skills[Bow] == 5 && weak.Skills[Thrown] == 10 && weak.Riding == 40, "what he doesn't carry, and riding on foot, stay");
        Check(Matching.Match(Man(16, new SkillSet(180, 20, 20), 5, false, "OneHandedSword")).Skills[Blades] == 120, "a master of low rank keeps a quarter of what is above");
        Check(Matching.Match(Man(16, new SkillSet(80, 20, 20), 30, false, "OneHandedSword")).Athletics == 120, "armour of 30 kg asks for athletics 120 on foot");
        Recruit fian = Matching.Match(Man(31, new SkillSet(220, 220, 50, 220), 37, false, "Bow", "TwoHandedSword"));
        Check(fian.Skills[Bow] == 220 && fian.Skills[Blades] >= 200, "an archer with a greatsword stays a master of both");

        var random = new Random(5);
        string[] kinds = Melee.Concat(new[] { "Bow", "Crossbow", "Javelin", "LargeShield" }).ToArray();
        bool order = true, ranks = true, outside = true;
        for (int i = 0; i < 20000; i++)
        {
            string[] carried = Enumerable.Range(0, random.Next(1, 5)).Select(_ => kinds[random.Next(kinds.Length)]).ToArray();
            int N() => random.Next(300);
            Recruit a = Man(1 + random.Next(31), new SkillSet(N(), N(), N(), N(), N(), N()), random.Next(40), random.Next(2) == 0, carried);
            Recruit now = Matching.Match(a), turned = a, higher = a;
            turned.Carried = carried.Reverse().ToArray(); higher.Level += 5;
            order &= Matching.Match(turned).Skills.Same(now.Skills);
            Recruit up = Matching.Match(higher);
            for (int s = 1; s <= 6; s++)
            {
                ranks &= up.Skills[(WeaponSkill)s] >= now.Skills[(WeaponSkill)s];
                outside &= WeaponSkills.AllOf(carried).Contains((WeaponSkill)s) || now.Skills[(WeaponSkill)s] == a.Skills[(WeaponSkill)s];
            }
        }
        Check(order, "the order of his gear doesn't matter");
        Check(ranks, "the same man a rank higher is never worse with anything");
        Check(outside, "only what he carries ever changes");

        Recruit mace = Man(26, new SkillSet(130, 20, 20), 5, false, "Mace", "LargeShield"), archer = Man(16, new SkillSet(70, 20, 20, 80), 2, false, "Bow");
        try
        {
            Tuning.Soldiers = SoldierNumbers.Converted;
            Check(Matching.Soldier(mace).Skills.Same(new SkillSet(130, 130, 20)) && Matching.Strength(Matching.Soldier(archer)) == 0, "switch: converted only, as in 0.2.0");
            Tuning.Soldiers = SoldierNumbers.Matched;
            Check(Matching.Soldier(mace).Skills[Blunt] == 145 && Matching.Strength(Matching.Soldier(archer)) > 0.1f, "switch: matched, with some strength for every archer");
        }
        finally { Tuning.Soldiers = SoldierNumbers.Matched; }
    }

    static void Files()
    {
        var first = new DateTime(2026, 12, 30, 23, 50, 0);
        string[] ours = Enumerable.Range(0, 25).Select(i => BattleFiles.NameFor(first.AddMinutes(i))).ToArray();
        string[] others = { "battle.csv", "soldiers.csv", "error.txt", "battle-mine.csv", "battle-2026-12-30_23-50-00 copy.csv", "battle-9999-99-99_99-99-99.csv" };
        Check(BattleFiles.TooMany(ours.Reverse().Concat(others), 20).OrderBy(n => n).SequenceEqual(ours.Take(5)), "the five oldest of 25 battles go, and no file that isn't ours");
        Check(BattleFiles.TooMany(ours.Take(20), 20).Count == 0, "twenty battles all stay");
    }

    static void Switches()
    {
        string[] mixed = Of(Branch.Strength).Take(4).Concat(Of(Branch.Agility).Skip(4)).ToArray();
        try
        {
            Tuning.MixBranches = false;
            Standing one = Branches.OfHero(mixed);
            Check(Near(one.Strength, 0.5f) && one.Agility == 0, "switch: without mixing only the leading branch counts");
            Tuning.SoldiersByGear = false;
            Check(Near(Branches.OfSoldier(300, 0, new Kit { ArmourKg = 30 }).Agility, 0.5f), "switch: soldiers half and half, whatever they wear");
            Tuning.KnacksForDamage = false;
            Perk duelist = PerkPlan.All.First(p => p.Id == "OneHandedDuelist");
            Check(PerkPlan.Remains(duelist, Effect.ParryWindow).First && Hero(0, "OneHandedDuelist").Change(Effect.ParryWindow, new Moment { Weapon = "Dagger" }) == 0, "switch: no knacks, and the perks keep their damage");
            Tuning.TopHealthGoes = false;
            Check(PerkPlan.Remains(PerkPlan.LastOf(GameSkill.Athletics), Effect.GuardStrength | Effect.GuardSpeed).Second, "switch: the health at the top of Athletics stays");
        }
        finally { Tuning.MixBranches = Tuning.SoldiersByGear = Tuning.KnacksForDamage = Tuning.TopHealthGoes = true; }
    }
}
