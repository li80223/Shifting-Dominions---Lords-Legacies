using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulDamage.Rules;

class Program
{
    static int _failed, _passed;
    internal static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    /// <summary>The same hit many times on fresh armour: averages and shares.</summary>
    static (double damage, double wound, double pastArmour, double gaps, double down, double inside, double blow) Many(Attack attack, BodyPart part, Func<Armoured> armour, float skill = 0.3f, int n = 4000)
    {
        var random = new Random(7);
        Func<float> roll = () => (float)random.NextDouble();
        double damage = 0, wound = 0, past = 0, gaps = 0, down = 0, inside = 0, blow = 0;
        for (int i = 0; i < n; i++)
        {
            HitResult r = HitRules.Resolve(attack.At(part, skill), armour()[part], 1f, roll);
            damage += r.Damage; wound += r.Wound; blow += r.Blow;
            if (r.Wound > 0) past++;
            if (r.FoundGap) gaps++;
            if (r.KnockDownPower >= 1) down++;
            if (r.Internal) inside++;
        }
        return (damage / n, wound / n, past / n, gaps / n, down / n, inside / n, blow / n);
    }

    static readonly Func<Armoured> Bare = () => new Armoured();

    static void Main()
    {
        if (Environment.GetCommandLineArgs().Contains("--table")) { Table(); return; }
        if (Environment.GetCommandLineArgs().Contains("--reach")) { Distance.Tables(); return; }

        Console.WriteLine("1. Heavy, fast head swings");
        Check(Many(Troops.Mace, BodyPart.Head, Bare).down == 1, "a mace to the bare head knocks down");
        Check(Many(Troops.Mace, BodyPart.Head, Troops.Legionary).down == 1, "a full mace swing knocks down through a tier 5 helmet");
        Check(Many(Troops.Hammer, BodyPart.Head, Troops.Legionary).down == 1, "so does a two-handed hammer");
        var slow = new Attack { Kind = DamageKind.Blunt, Weapon = Troops.Mace.Weapon, Speed = 40, Factor = 3 };
        Check(Many(slow, BodyPart.Head, Troops.Legionary).down == 0, "the same mace swung slowly doesn't");
        Check(Many(Troops.Cut5, BodyPart.Head, Troops.Legionary).down == 0, "a fast but light sword doesn't");
        Check(Many(Troops.HeavyCrossbow, BodyPart.Head, Troops.Legionary).down == 0, "a very fast but tiny bolt doesn't");
        Check(Many(Troops.Mace, BodyPart.Legs, Bare).down == 0, "a leg hit doesn't, by these rules");
        {
            HitResult r = HitRules.Resolve(Troops.Mace.At(BodyPart.Head), Troops.Legionary()[BodyPart.Head], 1f, () => 0.5f);
            var body = new BodyState();
            body.Hit(r, r.Damage, r.KnockDownPower >= 1, r.KnockDownSeconds);
            Check(body.Phase == Phase.KnockedDown && r.KnockDownSeconds >= 4 && r.Damage < 60, $"he is down for {r.KnockDownSeconds:0.0} s and alive ({r.Damage:0} damage)");
            body.Pass(3); Check(body.IsHelpless && body.Fitness == 0, "still helpless after 3 s");
            HitResult light = HitRules.Resolve(Troops.Cut5.At(BodyPart.Chest), Troops.Legionary()[BodyPart.Chest], 1f, () => 0.99f);
            var up = new BodyState(); up.Hit(r, r.Damage, true, r.KnockDownSeconds); up.Pass(10); up.Hit(light, light.Damage, false, 0);
            Check(up.Phase == Phase.Standing, "after getting up, a light hit doesn't knock him out");
            body.Hit(light, light.Damage, false, 0);
            Check(body.Phase == Phase.Unconscious && body.Injuries.HasFlag(Injuries.Unconscious), "another hit while down knocks him unconscious, even a light one");
            var blocked = new BodyState(); blocked.Hit(r, r.Damage, true, 5);
            Strike met = Troops.Cut5.At(BodyPart.Chest); met.Defence = Defence.Blocked;
            HitResult none = HitRules.Resolve(met, null, 1f, () => 0); blocked.Hit(none, none.Damage, false, 0);
            Check(none.Damage == 0 && blocked.Phase == Phase.KnockedDown, "a blocked hit does nothing");
            met.Defence = Defence.Open; float open = HitRules.Resolve(met, null, 1f, () => 0).Damage;
            met.Defence = Defence.Overpowered; float over = HitRules.Resolve(met, null, 1f, () => 0).Damage;
            Check(over == open, "an overpowered guard is not taken off the hit a second time");
            float Through(float strain) => HitRules.ShareThroughGuard(strain);
            Check(Math.Abs(Through(1.25f) - 0.2f) < 0.001f && Through(2) == 0.5f && Math.Abs(Through(3.2f) - 0.6875f) < 0.001f, "the harder a guard is overpowered, the more gets through: 20% at strain 1.25, 50% at 2, 69% at 3.2");
            Check(Through(1) == Tuning.LeastThroughGuard && Through(0) == Tuning.LeastThroughGuard && Through(float.NaN) == Tuning.LeastThroughGuard && Through(float.PositiveInfinity) == Tuning.MostThroughGuard, "but never less than 10% or more than 90%");
            var pushed = new BodyState();
            Check(pushed.Push(3) && pushed.Phase == Phase.KnockedDown && pushed.BleedPerSecond == 0 && pushed.BloodLost == 0, "a push knocks down without a wound");
            Check(!pushed.Push(3) && pushed.Phase == Phase.KnockedDown, "a second push while down does nothing");
            pushed.Pass(3.1f); Check(pushed.Phase == Phase.Standing && pushed.Fitness == 1, "and he gets up unhurt");
            pushed.Push(99); pushed.Pass(Tuning.KnockDownMostSeconds + 0.1f); Check(pushed.Phase == Phase.Standing, "a push can't keep him down for ever");
            Fallen();
            pushed.Push(float.NaN); Check(pushed.IsHelpless, "nor for no time at all"); pushed.Rest(1.1f); Check(pushed.Phase == Phase.Standing, "he also gets up when nobody can be hurt any more");
        }

        Console.WriteLine("2. Heavy, fast body swings");
        Check(Many(Troops.Hammer, BodyPart.Chest, Troops.Swordsman).inside == 1 && Many(Troops.Hammer, BodyPart.Chest, Troops.Legionary).inside == 0, "a two-handed hammer injures internally through mail, not through the heaviest scale");
        Check(Many(Troops.Mace, BodyPart.Chest, Troops.Legionary).inside == 0, "a one-handed mace doesn't beat that plate");
        var ridden = new Attack { Kind = DamageKind.Blunt, Weapon = Troops.Mace.Weapon, Speed = 82, Factor = 3, Closing = 11, Joules = Troops.Mace.Joules };
        Check(Many(ridden, BodyPart.Chest, Troops.Infantryman).inside == 1 && Many(Troops.Mace, BodyPart.Chest, Troops.Infantryman).inside == 0, "against light armour the same mace injures inside only from a galloping horse");
        Check(Many(Troops.Cut5, BodyPart.Chest, Bare).inside == 0, "a sword never does, even on bare skin");
        {
            HitResult r = HitRules.Resolve(Troops.Hammer.At(BodyPart.Chest), Troops.Swordsman()[BodyPart.Chest], 1f, () => 0.5f);
            var body = new BodyState(); body.Hit(r, r.Damage, false, 0);
            Check(body.Phase == Phase.Disabled && body.Fitness == 0 && r.Damage < 90, $"he is disabled, not dead ({r.Damage:0} damage)");
            body.Pass(Tuning.DisabledSeconds + 1);
            Check(body.Phase == Phase.Standing && body.Fitness > 0 && body.Fitness <= 0.4f, $"back on his feet he can barely fight (fitness {body.Fitness:0.00})");
            float left = 100 - r.Damage, t = 0; while (left >= 1 && t < 600) { left -= body.Pass(1); t++; }
            Check(t < 300 && body.Collapse(), $"internal bleeding makes him faint after {t:0} s, not die");
        }

        {
            // How many quick full blows to the chest until he is down, 1.6 s apart.
            int Falls(Attack by, Func<Armoured> worn, float every = 1.6f)
            {
                var body = new BodyState(); var on = worn()[BodyPart.Chest];
                for (int i = 1; i <= 40; i++)
                {
                    Strike s = by.At(BodyPart.Chest); s.Shaken = body.Shaken; HitResult r = HitRules.Resolve(s, on, 1f, () => 0.5f); HitRules.Commit(r);
                    body.Hit(r, r.Damage, r.KnockDownPower >= 1f, r.KnockDownSeconds); if (body.IsHelpless) return i; body.Pass(every);
                }
                return 99;
            }
            Check(Falls(Troops.Hammer, Troops.Legionary) == 2 && Falls(Troops.Mace, Troops.Legionary) is int mace && mace >= 3 && mace <= 5, "blows add up: two of a hammer, or a few of a mace, bring down a man in the heaviest scale");
            Check(Falls(Troops.Cut5, Troops.Infantryman) == 99, "a sword's never do, in any armour");
            Check(Falls(Troops.Mace, Troops.Legionary, 30f) > Falls(Troops.Mace, Troops.Legionary), "and he gets over them when they come slowly");
        }

        Console.WriteLine("3. Slicing full heavy plate");
        var plate = Many(Troops.Cut5, BodyPart.Chest, Troops.Legionary); var bare = Many(Troops.Cut5, BodyPart.Chest, Bare);
        Check(plate.damage < 0.15 * bare.damage, $"mostly ineffective: {plate.damage:0.0} damage on average against {bare.damage:0} on bare skin");
        Check(plate.pastArmour > 0.01 && plate.pastArmour < 0.15 && plate.pastArmour <= plate.gaps, $"but {plate.pastArmour:P0} of cuts find an exposed section");
        Check(Many(Troops.Cut5, BodyPart.Chest, Troops.Legionary, 0.9f).gaps > plate.gaps, "a skilled swordsman finds them more often");
        {
            var worn = Troops.Legionary()[BodyPart.Chest];
            for (int i = 0; i < 50; i++) HitRules.Commit(HitRules.Resolve(Troops.Cut5.At(BodyPart.Chest), worn, 1f, () => 0.99f));
            Check(worn.All(p => p.Value < 20 || p.Wear < 0.02f), "fifty sword cuts leave the armour as good as new");
        }

        Console.WriteLine("4. Slicing weaker armour");
        {
            var coat = new List<ArmourPiece> { new ArmourPiece(ArmourSlot.Body, BodyPart.Chest, ArmourMaterial.Leather, 36) };
            var wounds = new List<float>(); int through = 0;
            for (int i = 1; i <= 12; i++)
            {
                HitResult r = HitRules.Resolve(Troops.Cut2.At(BodyPart.Chest), coat, 1f, () => 0.5f);
                HitRules.Commit(r); wounds.Add(r.Wound);
                if (through == 0 && r.Wound > 0) through = i;
            }
            Check(wounds[0] == 0 && coat[0].Wear > 0, "a stiff leather coat stops the first cut but is damaged");
            Check(through > 1 && through <= 6, $"cut number {through} goes through");
            Check(wounds[11] > wounds[through - 1], "later cuts go deeper");
        }
        Check(Many(Troops.Cut2, BodyPart.Chest, Troops.Recruit).pastArmour == 1, "a recruit's tunic never stops a sword");
        {
            var hole = Troops.Legionary()[BodyPart.Chest]; foreach (var p in hole) p.Wear = 0.8f;
            Check(hole[0].Cover < Troops.Legionary()[BodyPart.Chest][0].Cover, "worn armour also exposes more");
            var arm = Troops.Swordsman(); HitRules.Commit(HitRules.Resolve(Troops.GreatAxe.At(BodyPart.Chest), arm[BodyPart.Chest], 1f, () => 0.9f));
            Check(arm[BodyPart.Chest][0].Wear > 0 && arm[BodyPart.Legs][0].Wear == 0, "armour wears where it is hit, not everywhere");
        }

        Console.WriteLine("5. Piercing");
        var light5 = Many(Troops.HuntingBow, BodyPart.Abdomen, Troops.Swordsman); var war = Many(Troops.Longbow, BodyPart.Abdomen, Troops.Swordsman); var heavy = Many(Troops.HeavyCrossbow, BodyPart.Abdomen, Troops.Swordsman);
        Check(light5.pastArmour < war.pastArmour && war.pastArmour <= heavy.pastArmour && light5.wound < war.wound && war.wound < heavy.wound, $"through a mail shirt, power decides: hunting bow {light5.pastArmour:P0}, longbow {war.pastArmour:P0}, heavy crossbow {heavy.pastArmour:P0}");
        // Solid plate is a helmet: what the game calls plate on the body is mostly scale.
        Check(Many(Troops.HeavyCrossbow, BodyPart.Head, Troops.Legionary).pastArmour < 0.2, "heavy plate stops even the crossbow, gaps aside");
        Check(Many(Troops.HeavyCrossbow, BodyPart.Abdomen, Troops.Legionary).wound < 0.35 * heavy.wound, "heavy scale lets some bolts through, but takes most of their force");
        Check(Many(Troops.HuntingBow, BodyPart.Abdomen, Troops.Legionary).wound < 0.1 * Many(Troops.HuntingBow, BodyPart.Abdomen, Bare).wound, "and a hunting bow is almost useless against it");
        var lance = Many(Troops.Lance, BodyPart.Chest, Troops.Legionary);
        Check(lance.pastArmour == 1 && lance.wound > 80, $"a lance at the gallop goes through heavy plate ({lance.wound:0} damage)");
        Check(Many(Troops.Spear, BodyPart.Head, Troops.Legionary).pastArmour < 0.25 && Many(Troops.Spear, BodyPart.Abdomen, Troops.Legionary).wound < 0.15 * lance.wound, "a thrust on foot doesn't, gaps aside, and does little through heavy scale");
        Check(Many(Troops.Stab5, BodyPart.Abdomen, Troops.Legionary).pastArmour > Many(Troops.Cut5, BodyPart.Abdomen, Troops.Legionary).pastArmour, "a stab finds gaps more often than a cut");
        Check(Many(Troops.Stab5, BodyPart.Arms, Troops.Legionary).pastArmour > Many(Troops.Stab5, BodyPart.Abdomen, Troops.Legionary).pastArmour, "arms are more exposed than the body");

        Console.WriteLine("Bleeding and weakness");
        {
            HitResult cut = HitRules.Resolve(Troops.Cut2.At(BodyPart.Chest), Troops.Recruit()[BodyPart.Chest], 1f, () => 0.5f);
            var body = new BodyState(); body.Hit(cut, cut.Damage, false, 0);
            float first = body.BleedPerSecond, fit = body.Fitness, lost = 0; for (int i = 0; i < 30; i++) lost += body.Pass(1);
            Check(body.Injuries.HasFlag(Injuries.Bleeding) && lost > 5 && lost < cut.Damage, $"a {cut.Damage:0}-point cut costs {lost:0} more in 30 s");
            Check(body.Fitness < fit && body.BleedPerSecond < first, "he weakens while the bleeding slows");
            for (int i = 0; i < 300; i++) body.Pass(1);
            Check(!body.Injuries.HasFlag(Injuries.Bleeding), "a single wound closes in the end");
            var bruised = new BodyState(); HitResult b = HitRules.Resolve(Troops.Mace.At(BodyPart.Legs), Troops.Legionary()[BodyPart.Legs], 1f, () => 0.5f); bruised.Hit(b, b.Damage, false, 0);
            Check(bruised.BleedPerSecond == 0, "a blunt hit doesn't bleed");
            var arm = new BodyState(); HitResult a = HitRules.Resolve(Troops.Cut2.At(BodyPart.Arms), Bare()[BodyPart.Arms], 1f, () => 0.5f); arm.Hit(a, a.Damage, false, 0);
            Check(arm.Injuries.HasFlag(Injuries.WeakArm) && arm.ArmStrength < arm.LegStrength, "a cut arm weakens the arm, not the legs");
            var half = new BodyState(); half.Hit(cut, cut.Damage / 2, false, 0);
            Check(Math.Abs(half.BleedPerSecond - first / 2) < 0.01, "easier difficulty settings halve the bleeding with the damage");
            var twice = new BodyState(); HitResult inside = HitRules.Resolve(Troops.Hammer.At(BodyPart.Chest), Troops.Swordsman()[BodyPart.Chest], 1f, () => 0.5f);
            twice.Hit(inside, inside.Damage, false, 0); twice.Pass(30); twice.Hit(inside, inside.Damage, false, 0);
            Check(twice.Phase == Phase.Unconscious, "a second internal injury knocks out");
        }

        Choices();
        Shots();
        Arrows();
        WindUp();
        Tired();
        Stopped();
        Openings();
        AgainstTroops();
        Held();
        WornOut();

        Console.WriteLine("6. Reach");
        {
            float At(Armed m, float metres) => Distance.Worth(m, metres, Troops.Infantryman);
            Armed[] byLength = { Distance.Dagger, Distance.Sword, Distance.Longsword, Distance.GreatAxe };
            Console.WriteLine("      damage at 1.15 m: " + string.Join(", ", byLength.Select(m => $"{m.Name} {At(m, Distance.Inside):0}")) + $", spear {At(Distance.Spear, Distance.Inside):0}");
            Check(byLength.Zip(byLength.Skip(1), (s, l) => At(s, Distance.Inside) >= At(l, Distance.Inside)).All(x => x), "inside, a shorter weapon does more than a longer one");
            Check(At(Distance.Dagger, Distance.Inside) >= 0.9f * At(Distance.Dagger, Distance.Dagger.Likes), "a dagger is at its best there");
            Check(At(Distance.Spear, Distance.Inside) < 0.05f * At(Distance.Spear, Distance.Far) && At(Distance.GreatAxe, Distance.Inside) < 0.05f * At(Distance.GreatAxe, Distance.Normal), "a spear or a great axe is close to useless");
            float inHold = At(Distance.Dagger, Distance.Hold);
            Check(inHold >= 0.9f * At(Distance.Dagger, Distance.Dagger.Likes) && Distance.All.Where(m => m != Distance.Dagger).All(m => At(m, Distance.Hold) < 0.25f * inHold), "in a grapple the dagger is at its best and everything else close to useless");
            Check(At(Distance.Sword, Distance.Inside) < 0.6f * At(Distance.Sword, Distance.Normal), "a sword loses about half");
            foreach (Armed longer in new[] { Distance.Sword, Distance.Longsword, Distance.GreatAxe, Distance.Spear })
                Check(Distance.Fight(Distance.Dagger, longer, Troops.Infantryman, 600, Distance.Inside).wins > 0.85, $"inside, a dagger beats a {longer.Name}");
            Check(Distance.Fight(Distance.Sword, Distance.Dagger, Troops.Infantryman, 600, Distance.Normal).wins > 0.95, "at a sword's distance, the sword beats the dagger");
            Check(Distance.Fight(Distance.Spear, Distance.Sword, Troops.Infantryman, 600, Distance.Far).wins > 0.95, "far out, the spear beats the sword");
            double easy = Distance.Fight(Distance.Spear, Distance.Sword, Troops.Infantryman, 1500, forward: Distance.Easy).wins, hard = Distance.Fight(Distance.Spear, Distance.Sword, Troops.Infantryman, 1500, forward: Distance.Hard).wins;
            Console.WriteLine($"      free to move, a spear beats a sword in {easy:P0} of fights when closing in is easy, {hard:P0} when it is hard");
            Check(hard > easy, "how hard it is to close in decides between them");

            Strike cut = Troops.Cut5.At(BodyPart.Chest);
            var hilt = new Contact { AlongM = 0.2f, EdgeFromM = 0.1f, LengthM = 1f, RoomM = 1.3f }; Strike s = cut; Reach.Settle(ref s, hilt);
            Check(s.Kind == DamageKind.Cut && s.EnergyJ == cut.EnergyJ && s.AngleLoss > 0.5f, "a cut that lands near the hilt keeps its force but hardly bites");
            Check(HitRules.Resolve(s, null, 1f, () => 0).Wound < 0.7f * HitRules.Resolve(cut, null, 1f, () => 0).Wound, "so the wound is smaller");
            hilt.AlongM = 0.75f; s = cut; Reach.Settle(ref s, hilt); Check(s.AngleLoss == 0f, "a cut from a good distance loses nothing");
            hilt.RoomM = 0.6f; s = cut; Reach.Settle(ref s, hilt); Check(s.AngleLoss > 0.5f, "the same spot on the blade bites badly when the arm is cramped");
            Strike chop = Troops.GreatAxe.At(BodyPart.Chest); var haft = new Contact { AlongM = 0.4f, EdgeFromM = 0.95f, LengthM = 1.2f }; Reach.Settle(ref chop, haft);
            Check(chop.Kind == DamageKind.Blunt && chop.Shaft && chop.AngleLoss == 0f, "an axe's haft gives a blunt blow, without a second loss");
            Strike stab = Troops.Spear.At(BodyPart.Chest); float force = stab.EnergyJ; Reach.Settle(ref stab, new Contact { AlongM = 1.2f, LengthM = 2.6f, RoomM = 0.7f });
            Check(stab.Kind == DamageKind.Blunt && stab.EnergyJ == force, "a spear that misses with its point only bumps; the game has already taken off the force");
            Strike rider = Troops.Stab5.At(BodyPart.Chest); Reach.Settle(ref rider, new Contact { AlongM = 1f, LengthM = 1f, Point = true }); Check(rider.AngleLoss == 0f, "a stab from the saddle isn't judged by distance");
            Strike maul = Troops.Hammer.At(BodyPart.Head); float before = HitRules.Resolve(maul, null, 1f, () => 0).Blow; Reach.Settle(ref maul, new Contact { AlongM = 1f, LengthM = 1.2f, RoomM = 0.7f });
            Check(HitRules.Resolve(maul, null, 1f, () => 0).Blow < 0.5f * before, "a two-handed hammer without room strikes softly");
        }

        Clean();
        Forecasts.Run(Check);
        AsUpTo019(Gear);

        Console.WriteLine("Duels (equal opponents, same guard at every tier)");
        var low = Report("recruits, pitchforks", new Fighter { Armour = Troops.Recruit, Attacks = new[] { Troops.Pitchfork }, Skill = 20 / 300f });
        var second = Report("tier 2, swords", new Fighter { Armour = Troops.Infantryman, Attacks = new[] { Troops.Cut2, Troops.Cut2, Troops.Stab2 }, Skill = 40 / 300f });
        var mid = Report("tier 4, swords", new Fighter { Armour = Troops.Swordsman, Attacks = new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, Skill = 100 / 300f });
        var high = Report("tier 5, swords", new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, Skill = 130 / 300f });
        var maces = Report("tier 5, maces and spears", new Fighter { Armour = Troops.Sergeant, Attacks = new[] { Troops.Mace, Troops.Mace, Troops.Spear }, Skill = 130 / 300f });
        var axes = Report("tier 5, two-handed axes", new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.GreatAxe }, Skill = 130 / 300f });
        // Until 0.19 the plan was "few low-tier fights end within two hits" (under 10%). The owner, 2026-12-26: one or two clean, full hits put a man in
        // light armour down. Only half the hits here come near full force.
        Check(low.WithinTwoHits > 0.2 && second.WithinTwoHits > 0.2, $"many low-tier fights end within two hits ({low.WithinTwoHits:P0} and {second.WithinTwoHits:P0})");
        Check(low.MedianHitsTaken <= 3 && second.MedianHitsTaken <= 3, "low-tier fights end in a few hits");
        Check(second.MedianSeconds < mid.MedianSeconds && mid.MedianSeconds < high.MedianSeconds, "each tier of sword fight lasts longer than the one below");
        // 2.9 since scale is weaker than solid plate; 3.1 before. With Combat's figures below it is still 3.
        Check(high.MedianSeconds >= 2.8 * second.MedianSeconds, $"tier 5 sword fights last {high.MedianSeconds / second.MedianSeconds:0.0} times as long as tier 2");
        Check(second.CutShare + second.PierceShare > 0.8 && low.PierceShare > 0.8, "low-tier damage is cutting and piercing");
        Check(maces.MedianSeconds < 0.6 * high.MedianSeconds, "at high tier, maces do the work swords can't");
        Check(maces.MedianSeconds > second.MedianSeconds && axes.MedianSeconds > second.MedianSeconds, "even with the right weapons, high-tier fights outlast low-tier ones");
        Check(new[] { low, second, mid, high, maces, axes }.All(d => d.Unfinished < 0.02), "no fight drags on for ten minutes");

        // Combat 0.4.0: how often a soldier with a sword or spear turns a stab, estimated for the skills used here from its figures for 50 and 150 (14% and 32%).
        Console.WriteLine("Duels with Combat's own chance to turn a stab, by skill");
        DuelStats Skilled(string name, float turns, Fighter f) { float same = Duels.StabGuard; Duels.StabGuard = turns; DuelStats d = Report(name, f); Duels.StabGuard = same; return d; }
        var raw = Skilled("recruits, 11% of stabs", 0.11f, new Fighter { Armour = Troops.Recruit, Attacks = new[] { Troops.Pitchfork }, Skill = 20 / 300f });
        var plain = Skilled("tier 2, 13%", 0.13f, new Fighter { Armour = Troops.Infantryman, Attacks = new[] { Troops.Cut2, Troops.Cut2, Troops.Stab2 }, Skill = 40 / 300f });
        var best = Skilled("tier 5, 28%", 0.28f, new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, Skill = 130 / 300f });
        Check(raw.WithinTwoHits > 0.2 && plain.WithinTwoHits > 0.2 && best.MedianSeconds >= 3 * plain.MedianSeconds, $"with those, many low-tier fights end within two hits and tier 5 lasts {best.MedianSeconds / plain.MedianSeconds:0.0} times as long");

        UnhorseTests.Run();
        Reports.Run();
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        Environment.Exit(_failed == 0 ? 0 : 1);
    }

    /// <summary>The average chest hit on one piece of body armour and nothing else, by a man with skill 100: the figures in Gear's design, section 13.</summary>
    static double On(Strike strike, ArmourMaterial material, float value, bool blowOnly = false)
    {
        var random = new Random(7); Func<float> roll = () => (float)random.NextDouble();
        var armour = new List<ArmourPiece> { new ArmourPiece(ArmourSlot.Body, BodyPart.Chest, material, value) };
        double sum = 0;
        for (int i = 0; i < 20000; i++) { HitResult hit = HitRules.Resolve(strike, armour, 1f, roll); sum += blowOnly ? hit.Blow : Math.Min(100f, hit.Damage); }
        return sum / 20000;
    }

    /// <summary>
    /// The figures from Gear's list were taken with the wounds of 0.19. They still show that everything else about armour is as it was, so they are
    /// worked out with those numbers; what blades and hammers do now is in Clean.
    /// </summary>
    static void AsUpTo019(Action test)
    {
        var now = (Tuning.HandCutScale, Tuning.HandCutPower, Tuning.HandPierceScale, Tuning.HandPiercePower, Tuning.ThinBelow, Tuning.AbsorbMost, Tuning.BruiseByPart, Tuning.HeavyEdgeResist);
        (Tuning.HandCutScale, Tuning.HandCutPower, Tuning.HandPierceScale, Tuning.HandPiercePower, Tuning.ThinBelow) = (Tuning.CutWoundScale, Tuning.CutWoundPower, Tuning.PierceWoundScale, Tuning.PierceWoundPower, 0f);
        Tuning.AbsorbMost = new[] { 0f, 0.5f, 0.45f, 0.35f, 0.75f, 0.75f }; Tuning.BruiseByPart = new[] { 0.22f, 0.20f, 0.10f, 0.10f, 0.09f, 0.07f, 0.07f }; Tuning.HeavyEdgeResist = new[] { 0.7f, 1f, 1.5f };
        test();
        (Tuning.HandCutScale, Tuning.HandCutPower, Tuning.HandPierceScale, Tuning.HandPiercePower, Tuning.ThinBelow, Tuning.AbsorbMost, Tuning.BruiseByPart, Tuning.HeavyEdgeResist) = now;
    }

    /// <summary>
    /// The owner's plan of 2026-12-26: how many clean, full hits, spread over the body, bring a man down. Down = on the ground, unconscious or dead.
    /// The limits are the targets given for it; where a figure lies outside, the comment says so.
    /// </summary>
    static void Clean()
    {
        Console.WriteLine("Clean, full hits to bring a man down");
        Func<Armoured> leather = () => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Leather, head: 15).Add(ArmourSlot.Body, ArmourMaterial.Leather, body: 20, arms: 6, legs: 8).Add(ArmourSlot.Boots, ArmourMaterial.Leather, legs: 8);
        Func<Armoured> lightMail = () => new Armoured().Add(ArmourSlot.Head, ArmourMaterial.Leather, head: 15).Add(ArmourSlot.Body, ArmourMaterial.Mail, body: 16, arms: 7, legs: 8).Add(ArmourSlot.Boots, ArmourMaterial.Leather, legs: 8);
        Attack[][] with = { new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, new[] { Troops.DaggerStab }, new[] { Troops.Spear }, new[] { Troops.GreatAxe }, new[] { Troops.Hammer }, new[] { Troops.Mace } };
        int[] Row(string name, Func<Armoured> worn, float seek)
        {
            int[] row = with.Select(w => Hits(w, worn, seek)).ToArray();
            Console.WriteLine($"      {name,-28} sword {row[0]}, dagger {row[1]}, spear {row[2]}, two-handed axe {row[3]}, hammer {row[4]}, mace {row[5]}");
            return row;
        }
        int Hits(Attack[] attacks, Func<Armoured> worn, float seek)
        {
            var random = new Random(3); Func<float> roll = () => (float)random.NextDouble(); var counts = new List<int>();
            for (int i = 0; i < 2000; i++)
            {
                Armoured on = worn(); var body = new BodyState(); float health = 100; int n = 0;
                while (n < 200 && health >= 1f && body.Phase == Phase.Standing)
                {
                    n++; Strike s = attacks[(int)(roll() * attacks.Length)].At(Duels.Pick(roll()), 130 / 300f); s.GapSeek = seek; s.Shaken = body.Shaken;
                    HitResult r = HitRules.Resolve(s, on[s.Part], 1f, roll); HitRules.Commit(r); body.Hit(r, r.Damage, r.KnockDownPower >= 1f, r.KnockDownSeconds); health -= r.Damage;
                    if (body.Phase == Phase.Standing) health -= body.Pass(Duels.AttackEvery);
                }
                counts.Add(n);
            }
            counts.Sort(); return counts[1000];
        }
        foreach (var (name, worn) in new[] { ("cloth 15", (Func<Armoured>)Troops.Infantryman), ("leather 20", leather), ("light mail 16", lightMail) })
        {
            int[] light = Row(name, worn, 0f);
            Check(light[0] <= 2 && light[1] <= 2 && light[2] <= 2 && light[3] == 1 && light[4] == 1 && light[5] <= 2, $"in {name}, one or two of anything");
        }
        int[] mail = Row("mail 25", Troops.Swordsman, 0f), good = Row("mail 34 and scale cape", Troops.Sergeant, 0f), ready = Row("scale 48, ready", Troops.Legionary, Tuning.ReadyGapSeek), open = Row("scale 48, open or down", Troops.Legionary, Tuning.OpenGapSeek);
        // Wanted for the axe and the hammer on mail: 2. They need one.
        Check(mail[0] >= 3 && mail[0] <= 4 && mail[1] == 3 && mail[2] >= 2 && mail[2] <= 3 && mail[3] <= 2 && mail[4] <= 2, "in ordinary mail, three or four of a sword, three of a dagger, two or three of a spear");
        Check(good.Zip(mail, (a, b) => a >= b).All(x => x), "better mail never takes fewer");
        Check(ready[0] >= 10 && ready[1] >= 8 && ready[2] >= 6 && ready[2] <= 9 && ready[3] >= 3 && ready[3] <= 5 && ready[4] >= 2 && ready[4] <= 3, "in the heaviest scale blades hardly count while he is ready, and axes and hammers work through it");
        Check(open[0] >= 3 && open[0] <= 4 && open[1] == 2 && open[2] <= 4 && open[3] <= 3 && open[4] <= 2, "but once he is open, held or down a dagger needs two and a sword three or four");
        float Wound(float share, Func<Armoured> worn) { Strike s = Troops.Cut5.At(BodyPart.Chest); s.EnergyJ *= share; return HitRules.Resolve(s, worn()[BodyPart.Chest], 1f, () => 0.99f).Damage; }
        Check(Wound(0.5f, Troops.Infantryman) < 0.55f * Wound(1f, Troops.Infantryman) && Wound(0.5f, leather) < 0.35f * Wound(1f, leather), $"a tired or rushed cut with half the force does {Wound(0.5f, Troops.Infantryman):0} instead of {Wound(1f, Troops.Infantryman):0} in cloth, {Wound(0.5f, leather):0} instead of {Wound(1f, leather):0} in leather");
        Check(HitRules.Resolve(Troops.Longbow.At(BodyPart.Chest), null, 1f, () => 0f).Wound is float arrow && Math.Abs(arrow - Tuning.PierceWoundScale * MathF.Pow(107.2f, Tuning.PierceWoundPower)) < 0.5f, "arrows and bolts wound as they did");
    }

    /// <summary>What a blow does to the armour it meets, and what broken armour still does.</summary>
    static void WornOut()
    {
        Console.WriteLine("Damaged armour");
        ArmourPiece Coat(ArmourMaterial material = ArmourMaterial.Scale, float value = 48, float wear = 0) => new ArmourPiece(material, value, 0.95f) { Wear = wear };
        float Lost(Attack by, ArmourPiece from, int times = 1) { for (int i = 0; i < times; i++) HitRules.Commit(HitRules.Resolve(by.At(BodyPart.Chest), new[] { from }, 1f, () => 0.5f)); return from.Wear; }
        Attack[] all = { Troops.Cut5, Troops.Stab5, Troops.Spear, Troops.HeavyCrossbow, Troops.Mace, Troops.GreatAxe, Troops.Hammer, Troops.Lance };
        foreach (var (m, v) in new[] { (ArmourMaterial.Leather, 20f), (ArmourMaterial.Mail, 25f), (ArmourMaterial.Scale, 48f), (ArmourMaterial.Plate, 47f) })
            Console.WriteLine($"      one full hit takes off {m} {v}: " + string.Join(", ", all.Select(a => $"{a.Name} {Lost(a, Coat(m, v)):P0}")));
        Check(Lost(Troops.Cut2, Coat(), 50) < 0.02f && Lost(Troops.Cut5, Coat(), 1) < 0.06f, "fifty cuts of a plain sword do nothing to heavy scale, one of a good sword next to nothing");
        Check(Lost(Troops.Mace, Coat()) is float mace && mace > 0.05f && Lost(Troops.GreatAxe, Coat()) > 2 * mace && Lost(Troops.Hammer, Coat()) > 2 * mace, "a mace breaks it, a two-handed axe and a hammer more than twice as fast");
        Check(Lost(Troops.Hammer, Coat(), 9) == 1f, "a spot is never worse than ruined");
        Check(Lost(Troops.HeavyCrossbow, Coat()) is float bolt && bolt > 0f && bolt < 0.1f && Lost(Troops.Lance, Coat()) > 0.25f, "a strong bolt breaks a few scales, a couched lance many");
        Check(Lost(Troops.Mace, Coat(ArmourMaterial.Cloth, 15)) == 0f, "cloth has nothing for a mace to break");
        ArmourPiece whole = Coat(), broken = Coat(wear: 0.6f), mail = Coat(ArmourMaterial.Mail, 34), torn = Coat(ArmourMaterial.Mail, 34, 0.6f);
        float Edges(ArmourPiece p) => p.ResistJ(DamageKind.Pierce, 4f); float Blows(ArmourPiece p) => p.Absorb(1f);
        Check(Edges(broken) / Edges(whole) < 0.5f && Blows(broken) / Blows(whole) > 0.75f, $"scale that is 60% broken keeps {Edges(broken) / Edges(whole):P0} against edges and points, but {Blows(broken) / Blows(whole):P0} against blows");
        Check(Math.Abs(Edges(Coat(wear: 1f)) / Edges(whole) - 0.1f) < 0.001f && Math.Abs(Edges(Coat(ArmourMaterial.ScaleOverMail, wear: 1f)) / Edges(Coat(ArmourMaterial.ScaleOverMail)) - 0.4f) < 0.001f, "ruined scale keeps a tenth, and with mail under it four tenths");
        ArmourPiece cape = Coat(value: 16), under = Coat(ArmourMaterial.Mail, 34);
        HitRules.Commit(HitRules.Resolve(Troops.Cut2.At(BodyPart.Shoulders), new[] { cape, under }, 1f, () => 0.99f));
        float thin = under.Wear; HitRules.Commit(HitRules.Resolve(Troops.Hammer.At(BodyPart.Shoulders), new[] { Coat(value: 16), under }, 1f, () => 0.99f));
        Check(thin == 0f && under.Wear > 0f && under.Wear < Lost(Troops.Hammer, Coat(ArmourMaterial.Mail, 34)), "the inner of two pieces wears only by what the outer one lets through");
        ArmourPiece Gap(Attack by) { ArmourPiece gap = Coat(); HitRules.Commit(HitRules.Resolve(by.At(BodyPart.Chest), new[] { gap }, 1f, () => 0f)); return gap; }
        Check(Gap(Troops.Stab5).Wear == 0f && Gap(Troops.GreatAxe).Wear > 0f && Gap(Troops.GreatAxe).Wear < Lost(Troops.GreatAxe, Coat()), "through a gap a stab leaves the piece alone, and a heavy axe harms it only by its weight");
        ArmourPiece gears = Coat(); gears.Toughness = new ArmourToughness(new ArmourLimit(0, 1e9f), new ArmourLimit(0, 1e9f), new ArmourLimit(100, 1000), ArmourFailure.Dents, 0.5f);
        Check(Math.Abs(Lost(Troops.Mace, gears) - (HitRules.Resolve(Troops.Mace.At(BodyPart.Chest), null, 1f, () => 0.5f).Blow - 100) / 1000) < 0.001f && gears.AsNew().Wear == 0f && gears.AsNew().Toughness.Keeps == 0.5f, "with Gear's figures for the piece, those count");
        Tuning.OldWear = true;
        Check(Lost(Troops.Hammer, Coat(), 9) == 0f && Math.Abs(Lost(Troops.Stab5, Coat(ArmourMaterial.Leather, 20)) - 0.08f) < 0.001f, "OldWear brings back the rule up to 0.19");
        Tuning.OldWear = false;
    }

    /// <summary>What the user hasn't decided yet: every alternative works, and today's setting is the one named first.</summary>
    static void Choices()
    {
        Console.WriteLine("Open choices");
        Check(Tuning.Mounted == MountedRule.StrongBlow, "as set: a man held down in a mount is knocked out only by a strong blow");
        var was = (Tuning.InternalInjury, Tuning.Player, Tuning.HeavyEdges, Tuning.Pushed);
        void Back() => (Tuning.InternalInjury, Tuning.Player, Tuning.HeavyEdges, Tuning.Pushed) = was;
        Check(was == (InternalRule.Recovers, PlayerRule.Same, HeavyEdgeRule.Middle, PushedRule.HeadOnly), "as set: he recovers from an internal injury, the player is like everybody, axes in the middle, a pushed man is finished only by a blow to the head");
        HitResult inside = HitRules.Resolve(Troops.Hammer.At(BodyPart.Chest), Troops.Swordsman()[BodyPart.Chest], 1f, () => 0.5f);
        HitResult light = HitRules.Resolve(Troops.Cut2.At(BodyPart.Arms), Troops.Recruit()[BodyPart.Arms], 1f, () => 0.5f), face = HitRules.Resolve(Troops.Cut2.At(BodyPart.Head), Troops.Recruit()[BodyPart.Head], 1f, () => 0.5f);
        HitResult mace = HitRules.Resolve(Troops.Mace.At(BodyPart.Head), Troops.Legionary()[BodyPart.Head], 1f, () => 0.5f);
        BodyState Hurt(HitResult by, bool player = false) { var b = new BodyState { IsPlayer = player }; b.Hit(by, by.Damage, by.KnockDownPower >= 1, by.KnockDownSeconds); return b; }
        BodyState Pushed(bool player = false) { var b = new BodyState { IsPlayer = player }; b.Push(3f); return b; }

        Tuning.InternalInjury = InternalRule.StaysDown; BodyState down = Hurt(inside);
        float health = 100 - inside.Damage, t = 0; while (health >= 1 && t < 600) { health -= down.Pass(1); t++; }
        Check(down.Phase == Phase.Disabled && down.Fitness == 0 && down.Collapse(), $"StaysDown: he never gets up, and faints after {t:0} s");
        down = Hurt(inside); down.Hit(light, light.Damage, false, 0); Check(down.Phase == Phase.Unconscious, "and any hit still finishes him");
        Tuning.InternalInjury = InternalRule.KnockedOut; down = Hurt(inside); Check(down.Phase == Phase.Unconscious && down.Internal, "KnockedOut: he is out at once");
        Back(); down = Hurt(inside); down.Hit(mace, 0.1f, true, 1f); down.Pass(5); Check(down.Phase == Phase.Disabled, "being knocked over as well doesn't get a disabled man up sooner");

        BodyState he = Hurt(mace, true); he.Pass(mace.KnockDownSeconds * 0.6f); Check(he.IsHelpless, "Same: the player lies as long as anybody");
        Tuning.Player = PlayerRule.UpSooner; he = Hurt(mace, true); BodyState other = Hurt(mace); he.Pass(mace.KnockDownSeconds * 0.6f); other.Pass(mace.KnockDownSeconds * 0.6f);
        Check(!he.IsHelpless && other.IsHelpless, "UpSooner: the player is up in half the time, a soldier isn't");
        he = Hurt(mace, true); he.Hit(light, light.Damage, false, 0); Check(he.Phase == Phase.Unconscious, "but he can still be finished");
        he = Hurt(inside, true); he.Pass(Tuning.DisabledSeconds * 0.6f); Check(he.Phase == Phase.Standing && he.Internal, "it counts for internal injuries too");
        Tuning.Player = PlayerRule.NotFinished; he = Hurt(mace, true); other = Hurt(mace); he.Hit(light, light.Damage, false, 0); other.Hit(light, light.Damage, false, 0);
        Check(he.Phase == Phase.KnockedDown && he.BleedPerSecond > 0 && other.Phase == Phase.Unconscious, "NotFinished: a hit while he is down only wounds him, a soldier is finished");
        he = Hurt(inside, true); he.Pass(30); he.Hit(inside, inside.Damage, false, 0); Check(he.Phase == Phase.Unconscious, "a second internal injury is too much for him as well");
        Back();

        foreach (PushedRule rule in Enum.GetValues<PushedRule>())
        {
            Tuning.Pushed = rule; BodyState arm = Pushed(), head = Pushed(), kick = Pushed();
            arm.Hit(light, light.Damage, false, 0); head.Hit(face, face.Damage, false, 0); kick.Hit(null, 3f, false, 0, BodyPart.Head);
            bool a = arm.Phase == Phase.Unconscious, h = head.Phase == Phase.Unconscious;
            Check(a == (rule == PushedRule.AnyHit) && h == (rule != PushedRule.Never) && h == (kick.Phase == Phase.Unconscious), $"{rule}: a pushed man is knocked out by a cut to the arm: {(a ? "yes" : "no")}, to the head or a kick to it: {(h ? "yes" : "no")}");
            BodyState struck = Hurt(mace); struck.Hit(light, light.Damage, false, 0); Check(struck.Phase == Phase.Unconscious, "  while a man knocked down by a blow is finished by any hit");
        }
        Back(); BodyState both = Pushed(); both.Hit(mace, mace.Damage * 0f, true, 5f); both.Hit(light, light.Damage, false, 0);
        Check(both.Phase == Phase.Unconscious, "a pushed man who is then really knocked down counts as knocked down");

        var pace = new List<double>(); var swords = new List<double>(); var bare = new List<float>();
        foreach (HeavyEdgeRule rule in Enum.GetValues<HeavyEdgeRule>())
        {
            Tuning.HeavyEdges = rule;
            pace.Add(Duels.Run(new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.GreatAxe }, Skill = 130 / 300f }, 3000, 11).MedianSeconds);
            swords.Add(Duels.Run(new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, Skill = 130 / 300f }, 1000, 11).MedianSeconds);
            bare.Add(HitRules.Resolve(Troops.GreatAxe.At(BodyPart.Chest), Troops.Infantryman()[BodyPart.Chest], 1f, () => 0.5f).Damage);
        }
        Back();
        Console.WriteLine("      tier 5 fights with two-handed axes, fast, middle, slow: " + string.Join(", ", pace.Select(x => $"{x:0.0} s")));
        Check(pace[0] < 0.85 * pace[1] && pace[2] > 1.25 * pace[1], "the three settings for heavy edges are clearly apart");
        Check(swords.Distinct().Count() == 1 && bare.Distinct().Count() == 1, "swords, and axes on cloth, don't notice them");
    }

    /// <summary>Our half of archery, with made-up figures from Combat: its own rule for them is Combat's to test.</summary>
    static void Shots()
    {
        Console.WriteLine("Archery");
        Check(Tuning.CombatAims && Tuning.CombatAimsSoldiers, "Combat's spread is on by default, for the player and for soldiers");
        Check(Archery.Believed(0.0145f) == 0.0145f && Archery.Believed(0f) == 0f && Archery.Believed(5f) == Tuning.MostSpread, "its figure is taken as it is, a wild one is held back");
        Check(new float?[] { null, float.NaN, -1f, float.PositiveInfinity }.All(odd => Archery.Believed(odd) == null), "no answer or a senseless one leaves the game's aim");

        var game = new AimStats { Inaccuracy = 0.5f, MovingPenalty = 0.2f, UnsteadyPenalty = 0.3f, TurningPenalty = 0.1f };
        AimStats soldier = Archery.Settle(game, 0.02f, Archery.Extras(0.5f, 0.4f), false), player = Archery.Settle(game, 0f, 1f, true);
        Check(Math.Abs(soldier.Inaccuracy - 0.016f) < 0.0001f && soldier.MovingPenalty == 0.2f && soldier.UnsteadyPenalty == 0 && soldier.TurningPenalty == 0, "a soldier gets Combat's figure with his perks on top (x 0.8), and keeps the penalty for moving");
        Check(player.Inaccuracy == 0 && player.MovingPenalty == 0 && player.UnsteadyPenalty == 0 && player.TurningPenalty == 0, "nothing hidden is left for the player");
        Check(Archery.Extras(0f, 1f) == 1f && Archery.Extras(1f, 100f) == Tuning.MostAimExtras && Archery.Extras(1f, 0.01f) == Tuning.LeastAimExtras, "the game's extras stay within limits");
        // Combat's design, section 15: skill 100, 50 m, a man of 0.5 x 1.75 m is hit by about one arrow in five.
        var random = new Random(3); double Normal() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        double spread = 0.83 * Math.PI / 180; int hits = 0; for (int i = 0; i < 40000; i++) if (Math.Abs(Normal() * spread * 50) < 0.25 && Math.Abs(Normal() * spread * 50) < 0.875) hits++;
        Check(hits > 0.18 * 40000 && hits < 0.25 * 40000, $"Combat's 0.83 degrees at skill 100 hit a man at 50 m {hits / 40000.0:P0} of the time, as its table says (21%)");
    }

    /// <summary>Gear's kinds of arrows: how sharp the head is, and what it does to the wound.</summary>
    static void Arrows()
    {
        Console.WriteLine("Arrow heads");
        Strike shot = Troops.Longbow.At(BodyPart.Chest);
        HitResult On(Strike s, params ArmourPiece[] worn) => HitRules.Resolve(s, worn, 1f, () => 0.5f);
        HitResult plain = On(shot), same = On(shot.With(new ArrowPoint(1f, 1f))), broad = On(shot.With(new ArrowPoint(1f, 1.3f))), sharp = On(shot.With(new ArrowPoint(1.2f, 0.85f)));
        Check(same.Wound == plain.Wound && same.Bruise == plain.Bruise, "a plain head changes nothing");
        Check(Math.Abs(broad.Wound / plain.Wound - 1.3f) < 0.0001f && broad.Bruise == plain.Bruise && broad.Blow == plain.Blow, "a wound factor of 1.3 makes the wound 30% bigger, once, and leaves the bruise alone");
        Check(Math.Abs(sharp.Wound / plain.Wound - 0.85f * MathF.Pow(1.2f, Tuning.PierceWoundPower)) < 0.0001f && sharp.Bruise == plain.Bruise, "sharpness counts before the wound is worked out, the wound factor after it");
        var mail = new ArmourPiece(ArmourMaterial.Mail, 20, 1f);
        HitResult hard = On(shot, mail), bodkin = On(shot.With(new ArrowPoint(1.2f, 0.85f)), mail), wide = On(shot.With(new ArrowPoint(0.7f, 1.3f)), mail), blunt = On(shot.With(new ArrowPoint(0f, 1f)));
        Check(bodkin.Wound > hard.Wound && hard.Wound > wide.Wound, $"on mail a bodkin wounds most and a broad head least ({bodkin.Wound:0} / {hard.Wound:0} / {wide.Wound:0})");
        Check(blunt.Wound == 0f && blunt.Bruise == plain.Bruise, "a blunt head only bruises");
        BodyState Bled(HitResult r) { var body = new BodyState(); body.Hit(r, r.Damage, false, 0); return body; }
        float Loss(HitResult r) => Bled(r).BleedPerSecond;
        Check(Math.Abs(Loss(broad) / Loss(plain) - 1.3f) < 0.001f, "bleeding follows the bigger wound, and the factor isn't counted a second time");
        // A man too weak for his bow: its arrows are slower, and the game squares that.
        var slow = new ShotSpeeds(MathF.Sqrt(0.43f), 0.66f, 1f); Strike weak = shot; weak.EnergyJ *= slow.Energy;
        Check(Math.Abs(weak.EnergyJ / shot.EnergyJ - 0.43f) < 0.0001f && On(weak).Wound < plain.Wound && new ShotSpeeds(0f, float.NaN, -1f).Energy == 1f, $"half drawn, an arrow does less ({plain.Damage:0} to {On(weak).Damage:0} on a bare chest)");
        Check(Math.Abs(HitRules.WithoutSkillBonus(1.11f, Tuning.GameBowPerSkill, 100) - 1f) < 0.0001f && Math.Abs(HitRules.WithoutSkillBonus(1.33f + 0.08f, Tuning.GameBowPerSkill, 300) - 1.08f) < 0.0001f && HitRules.WithoutSkillBonus(1f, Tuning.GameBowPerSkill, -5) == 1f, "only the game's rise with skill is taken out; what comes on top stays");
        foreach (float odd in new[] { float.NaN, -1f, float.PositiveInfinity }) if (new ArrowPoint(odd, odd).Sharpness != 1f || new ArrowPoint(odd, odd).Wound != 1f) shot.EnergyJ = 0;
        Check(shot.EnergyJ > 0, "a senseless factor counts as 1");
    }

    /// <summary>What counts as a blow that armour stopped.</summary>
    static void Stopped()
    {
        Console.WriteLine("Stopped blows");
        HitResult On(Strike s, params ArmourPiece[] worn) => HitRules.Resolve(s, worn, 1f, () => 0.5f);
        var plate = new ArmourPiece(ArmourMaterial.Plate, 50, 1f); var cloth = new ArmourPiece(ArmourMaterial.Cloth, 3, 1f);
        HitResult cut = On(Troops.Cut5.At(BodyPart.Head), plate);
        Check(cut.Stopped && cut.Wound == 0f && cut.Bruise > 0f, "a cut that plate stops is stopped, though it bruises");
        Check(!On(Troops.Cut5.At(BodyPart.Head)).Stopped && !On(Troops.Cut5.At(BodyPart.Head), cloth).Stopped, "one that wounds isn't");
        Strike shaft = Troops.GreatAxe.At(BodyPart.Head); shaft.Kind = DamageKind.Blunt; shaft.Shaft = true;
        Check(!On(Troops.Mace.At(BodyPart.Head), plate).Stopped && !On(shaft, plate).Stopped, "a mace and an axe's shaft never are");
        Strike spent = Troops.Cut5.At(BodyPart.Head); spent.EnergyJ = 0f; Check(!On(spent, plate).Stopped, "nor is one with no force left");
    }

    static void Tired()
    {
        Console.WriteLine("Tired blows");
        Check(Tuning.TiredBlows && HitRules.BlowStrength(0.56f) == 0.56f && HitRules.BlowStrength(1f) == 1f && HitRules.BlowStrength(0f) == 0f, "a blow has the share of its force Combat gives");
        Check(HitRules.BlowStrength(null) == 1f && HitRules.BlowStrength(float.NaN) == 1f && HitRules.BlowStrength(3f) == 1f && HitRules.BlowStrength(-1f) == 0f, "no answer or a senseless one counts as 1, and it never adds");
        Tuning.TiredBlows = false; Check(HitRules.BlowStrength(0.5f) == 1f, "switched off, nothing changes"); Tuning.TiredBlows = true;
        Strike mace = Troops.Mace.At(BodyPart.Head), weak = mace; weak.EnergyJ *= 0.56f;
        float fresh = HitRules.Resolve(mace, Troops.Legionary()[BodyPart.Head], 1f, () => 0.5f).KnockDownPower, tired = HitRules.Resolve(weak, Troops.Legionary()[BodyPart.Head], 1f, () => 0.5f).KnockDownPower;
        Check(Math.Abs(tired / fresh - 0.56f) < 0.001f, $"a tired mace to the head knocks down that much less easily ({fresh:0.00} to {tired:0.00})");
    }

    /// <summary>A man who is ready turns his armour to the blow; one who is open can't.</summary>
    static void Openings()
    {
        Console.WriteLine("Openings");
        Check(Tuning.OpeningsDecide && HitRules.Opening(0f, false) == Tuning.ReadyGapSeek && HitRules.Opening(1f, false) == Tuning.OpenGapSeek && HitRules.Opening(9f, false) == Tuning.OpenGapSeek, "ready and open are the two ends");
        Check(HitRules.Openness(0f) == 0f && HitRules.Openness(0.25f) == 0.5f && HitRules.Openness(3f) == 1f && HitRules.Openness(float.NaN) == 0f, "half a second without an answer is wholly open");
        Check(HitRules.Opening(0f, true) == Tuning.OpenGapSeek, "from behind, or when he is down, he is open");
        Check(HitRules.Opening(null, true) == 0f && HitRules.Opening(float.NaN, false) == 0f && Tuning.ReadyGapSeek > -1f, "when nobody knows, nothing changes");
        Tuning.OpeningsDecide = false; Check(HitRules.Opening(1f, false) == 0f, "nor when switched off"); Tuning.OpeningsDecide = true;
        (float gap, float damage) Try(Attack attack, float? open, BodyPart part = BodyPart.Chest)
        {
            var random = new Random(5); Func<float> roll = () => (float)random.NextDouble(); int gaps = 0; float sum = 0f; const int n = 20000;
            for (int i = 0; i < n; i++) { Strike s = attack.At(part); s.GapSeek = HitRules.Opening(open, false); HitResult r = HitRules.Resolve(s, Troops.Legionary()[part], 1f, roll); if (r.FoundGap) gaps++; sum += r.Damage; }
            return ((float)gaps / n, sum / n);
        }
        foreach (Attack attack in new[] { Troops.Cut5, Troops.Stab5 })
        {
            var ready = Try(attack, 0f); var now = Try(attack, null); var open = Try(attack, 1f);
            Check(ready.gap < 0.7f * now.gap && open.gap > 1.5f * now.gap && ready.damage < now.damage && now.damage < open.damage, $"{attack.Name} on a legionary's chest finds a gap in {ready.gap:P0} when he is ready, {open.gap:P0} when open, {now.gap:P0} without the rule; damage {ready.damage:0.0}, {open.damage:0.0}, {now.damage:0.0}");
        }
        Check(Try(Troops.Mace, 0f, BodyPart.Head).damage == Try(Troops.Mace, 1f, BodyPart.Head).damage && Try(Troops.Hammer, 0f).damage == Try(Troops.Hammer, null).damage, "maces and hammers don't notice");
        Strike shot = Troops.Longbow.At(BodyPart.Chest), seeks = shot; seeks.GapSeek = Tuning.OpenGapSeek;
        float Shot(Strike s) { var random = new Random(5); Func<float> roll = () => (float)random.NextDouble(); float sum = 0f; for (int i = 0; i < 5000; i++) sum += HitRules.Resolve(s, Troops.Legionary()[BodyPart.Chest], 1f, roll).Damage; return sum; }
        Check(Shot(shot) == Shot(seeks), "arrows don't either");

        // The plan for their fights must stand at the share of hits that meet an open man. It was 0.35, a guess, until 0.19.0; at that share tier 5
        // lasts only 2.6 times as long as tier 2 with ReadyGapSeek -0.4. Now it is what the model of whole duels measured with Combat 0.14.0, two men
        // alike who fight in bursts: 0.225 for tier 2 and 0.220 for tier 5 (0.237 for tier 4), a hit that broke a guard counted with the effect it has
        // (DESIGN.md, q). The "open" column of the next real battle must confirm it. Nearer a third, ReadyGapSeek goes back towards -0.7.
        const float OpenTwo = 0.225f, OpenFive = 0.220f;
        Fighter two = new Fighter { Armour = Troops.Infantryman, Attacks = new[] { Troops.Cut2, Troops.Cut2, Troops.Stab2 }, Skill = 40 / 300f }, five = new Fighter { Armour = Troops.Legionary, Attacks = new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }, Skill = 130 / 300f };
        double Lasts(Fighter f, float? share) { Duels.OpenShare = share; double s = Duels.Run(f, 3000, 11).MedianSeconds; Duels.OpenShare = null; return s; }
        double two0 = Lasts(two, null), five0 = Lasts(five, null), two1 = Lasts(two, OpenTwo), five1 = Lasts(five, OpenFive);
        Console.WriteLine("      share of hits on an open man, and how long tier 2 and tier 5 last: " + string.Join("; ", new[] { 0f, 0.1f, 0.25f, 0.35f, 0.5f, 0.9f }.Select(x => $"{x:P0} {Lasts(two, x):0.0} s, {Lasts(five, x):0.0} s")));
        Check(Math.Abs(two1 / two0 - 1) < 0.2 && Math.Abs(five1 / five0 - 1) < 0.2 && five1 >= 2.8 * two1, $"with the measured share of hits on open men (about a fifth), tier 2 lasts {two1:0.0} s (without the rule {two0:0.0}), tier 5 {five1:0.0} s ({five0:0.0}), {five1 / two1:0.0} times as long");
    }

    /// <summary>A man who may choose how he gets up.</summary>
    static void Fallen()
    {
        HitResult mace = HitRules.Resolve(Troops.Mace.At(BodyPart.Head), Troops.Recruit()[BodyPart.Head], 1f, () => 0.5f);
        BodyState Man(bool choices = true) => new BodyState { Choices = choices };
        BodyState he = Man(), old = Man(false);
        Check(he.Why == FallReason.None && he.LiesFor == 0f && !he.RiseEarly(), "a man who stands isn't down and can't get up");
        he.Push(9f, FallReason.Thrown); old.Push(9f, FallReason.Thrown);
        Check(he.Why == FallReason.Thrown && he.LiesFor == Tuning.FallenSeconds && old.LiesFor == 9f && !old.RiseEarly(), $"thrown, he lies {he.LiesFor} s if he may choose, and as long as before if not");
        BodyState blow = Man(), push = Man(), late = Man(); blow.Hit(mace, 1f, true, mace.KnockDownSeconds); push.Push(9f);
        Check(blow.Why == FallReason.KnockedDown && blow.LiesFor == Tuning.FallenSeconds && push.Why == FallReason.Pushed && push.LiesFor == Tuning.FallenPushSeconds, "the same after a blow, shorter after a push, and he knows why");
        he.Lie(1f); bool early = he.RiseEarly(); bool open = he.RisesEarly && he.Phase == Phase.Standing; he.Stands();
        Check(early && open && !he.RisesEarly && !he.IsSteady, "he gets up early and is open until he stands; one fall doesn't make him steady");
        he.Lie(1f); bool second = he.Push(2f, FallReason.Thrown); he.Lie(Tuning.FallenSeconds + 0.1f); bool steady = he.IsSteady, third = he.Push(2f);
        he.Hit(mace, 1f, true, 4f); bool stands = he.Phase == Phase.Standing; he.Lie(Tuning.SteadySeconds); bool again = he.Push(2f);
        Check(second && steady && !third && stands && again, $"after two falls in a row neither a push nor a mace brings him down for {Tuning.SteadySeconds} s, then again");
        late.Push(2f); late.Lie(2.1f); late.Lie(Tuning.FallAgainWithin + 1f); late.Push(2f); late.Lie(2.1f);
        Check(!late.IsSteady, "falls far apart don't count as in a row");
        for (int i = 0; i < 2; i++) { old.Lie(9.1f); old.Push(9f); } old.Lie(9.1f);
        Check(!old.IsSteady && old.Push(2f), "without the choice there is no such rule");
        foreach (bool choice in new[] { true, false })
        {
            var under = new BodyState { Choices = choice };
            for (int i = 0; i < 2; i++) { under.Push(2f, FallReason.Thrown); under.Lie(Tuning.FallenSeconds + 0.1f); }
            bool mounted = under.IsSteady == choice && under.Push(10f, FallReason.Thrown, true); under.Pinned = true;
            for (int i = 0; i < 600; i++) under.Lie(0.05f);
            bool stays = under.IsHelpless && under.Why == FallReason.Helpless && !under.RiseEarly(); under.Pinned = false;
            under.Lie(Tuning.PinnedLeast - 0.1f); bool still = under.IsHelpless && under.Why == FallReason.Thrown; under.Lie(0.2f);
            Check(mounted && stays && still && !under.IsHelpless, $"a man under another one stays there for all of 30 s, two falls before it don't help him, and {Tuning.PinnedLeast} s after it he gets up{(choice ? "" : ", also without the choice")}");
        }
        BodyState held = Man(); held.Push(9f, FallReason.Thrown); held.Pinned = true;
        Check(held.Why == FallReason.Helpless && !held.RiseEarly(), "a man who is held down is helpless and can't get up early");
        BodyState hurt = Man(); hurt.Hit(HitRules.Resolve(Troops.Hammer.At(BodyPart.Chest), Troops.Recruit()[BodyPart.Chest], 1f, () => 0.5f), 1f, true, 4f);
        Check(hurt.Phase == Phase.Disabled && hurt.Why == FallReason.Helpless && !hurt.RiseEarly(), "nor can one who is hurt inside");
    }

    static void WindUp()
    {
        Console.WriteLine("The game's 15% for a full wind-up");
        bool Same(float share, float result) => Math.Abs(HitRules.WithoutWindUp(share) - result) < 0.0001f;
        Check(Tuning.GameWindUpForce && Same(1.15f, 1f) && Same(0.5f, 1f), "it stays unless switched off");
        Tuning.GameWindUpForce = false;
        Check(Same(1.15f, 1f / 1.15f) && Same(1.1f, 1f / 1.1f) && Same(1.3f, 1f / 1.15f) && Same(1f, 1f) && Same(0.6f, 1f) && Same(0f, 1f), "off, only what stands above a whole attack goes, and never more than the bonus");
        Tuning.GameWindUpForce = true;
    }

    /// <summary>What Auto-resolve is told about one troop against another.</summary>
    static void AgainstTroops()
    {
        Console.WriteLine("Troop against troop");
        TroopKit Kit(Func<Armoured> armour, int skill, Attack[] hand, params Attack[] shots)
        {
            var kit = new TroopKit { Toughness = (0.4f + 0.3f * skill / 300f) / Tuning.AverageResistance };
            for (int i = 0; i < 7; i++) kit.Armour[i].AddRange(armour().Parts[i]);
            kit.Hand.AddRange(hand.Select(a => a.At(BodyPart.Chest, skill / 300f))); kit.Shots.AddRange(shots.Select(a => a.At(BodyPart.Chest, skill / 300f)));
            return kit;
        }
        TroopKit recruit = Kit(Troops.Recruit, 20, new[] { Troops.Pitchfork }), soldier = Kit(Troops.Infantryman, 60, new[] { Troops.Cut2, Troops.Cut2, Troops.Stab2 }, Troops.HuntingBow),
            legionary = Kit(Troops.Legionary, 130, new[] { Troops.Cut5, Troops.Cut5, Troops.Stab5 }), sergeant = Kit(Troops.Sergeant, 130, new[] { Troops.Mace }), crossbow = Kit(Troops.Swordsman, 100, new[] { Troops.Cut2 }, Troops.HeavyCrossbow);
        TroopFigures F(TroopKit by, TroopKit on, bool shot = false) { TroopRules.TryMeasure(new[] { by }, new[] { on }, shot, out TroopFigures f); return f; }
        void Say(string what, TroopFigures f) => Console.WriteLine($"      {what,-34} {f.ToFell:0.0} hits until he is out (spread {f.Spread:0.00}), {f.Spared:P0} of the fallen live");
        double OneByOne(TroopKit by, TroopKit on)
        {
            var random = new Random(99); Func<float> roll = () => (float)random.NextDouble(); int n = 0; const int Men = 3000;
            for (int m = 0; m < Men; m++)
            {
                var worn = on.Armour.Select(p => p.Select(x => x.AsNew()).ToList()).ToArray(); var body = new BodyState(); float health = 100f;
                while (health >= 1f && body.Phase != Phase.Unconscious)
                {
                    n++; Strike s = by.Hand[random.Next(by.Hand.Count)]; s.Part = Duels.Pick(roll()); s.Toughness = on.Toughness; s.EnergyJ *= 0.5f + 0.5f * roll(); s.Shaken = body.Shaken;
                    HitResult r = HitRules.Resolve(s, worn[(int)s.Part], 1f, roll); HitRules.Commit(r); body.Hit(r, r.Damage, r.KnockDownPower >= 1f, r.KnockDownSeconds); health -= r.Damage;
                    for (float t = 0f; health >= 1f && t < (body.IsHelpless ? Tuning.TroopHitEveryDown : Tuning.TroopHitEvery); t += 0.2f) health -= body.Pass(0.2f);
                }
            }
            return (double)n / Men;
        }
        TroopFigures sword = F(legionary, legionary), mace = F(sergeant, legionary), weak = F(recruit, legionary), even = F(recruit, recruit), bow = F(soldier, legionary, true), bolt = F(crossbow, legionary, true);
        // A reused trial body must start exactly like a new one, even after bleeding, weakness and a fall.
        var reset = new BodyState { IsPlayer = true, Pinned = true, Choices = true };
        HitResult oldHit = new HitResult { Part = BodyPart.Arms, Kind = DamageKind.Cut, Wound = 20f, Blow = 80f };
        reset.Hit(oldHit, oldHit.Damage, true, 4f);
        reset.Pass(1f);
        reset.ResetForTroopTrial();
        var fresh = new BodyState();
        Check(reset.Phase == fresh.Phase && reset.BloodLost == fresh.BloodLost && reset.Shaken == fresh.Shaken && reset.Internal == fresh.Internal
            && reset.Injuries == fresh.Injuries && reset.Fitness == fresh.Fitness && reset.Why == fresh.Why && reset.LiesFor == fresh.LiesFor
            && reset.IsPlayer == fresh.IsPlayer && reset.Pinned == fresh.Pinned && reset.Choices == fresh.Choices,
            "a reused troop body begins like a fresh one after injuries and a fall");
        float originalWear = legionary.Armour[(int)BodyPart.Chest][0].Wear;
        legionary.Armour[(int)BodyPart.Chest][0].Wear = 0.8f;
        TroopFigures fromWornTemplate = F(legionary, legionary);
        legionary.Armour[(int)BodyPart.Chest][0].Wear = originalWear;
        Check(fromWornTemplate.Equals(sword) && legionary.Armour[(int)BodyPart.Chest][0].Wear == originalWear,
            "troop trials use fresh private armour and leave the kit untouched");
        TroopKit Synthetic(float force, ArmourMaterial material, float points, float wear)
        {
            var kit = new TroopKit();
            kit.Hand.Add(new Strike { Kind = DamageKind.Cut, EnergyJ = force, MassKg = 1.2f, Sharpness = 1f, Skill = 0.5f, Toughness = 1f });
            kit.Shots.Add(new Strike { Kind = DamageKind.Pierce, EnergyJ = force * 0.7f, MassKg = 0.05f, Sharpness = 1f, Skill = 0.5f, Toughness = 1f });
            if (points > 0f) for (int part = 0; part < 7; part++) kit.Armour[part].Add(new ArmourPiece(material, points, 0.8f) { Wear = wear });
            return kit;
        }
        var attackers = new[] { Synthetic(120f, ArmourMaterial.Mail, 30f, 0f), Synthetic(90f, ArmourMaterial.None, 0f, 0f) };
        var defenders = new[] { Synthetic(60f, ArmourMaterial.Mail, 30f, 0.7f), Synthetic(60f, ArmourMaterial.Scale, 40f, 0.2f), Synthetic(60f, ArmourMaterial.Leather, 15f, 0.6f) };
        TroopRules.TryMeasure(attackers, defenders, false, out TroopFigures multiHand);
        TroopRules.TryMeasure(attackers, defenders, true, out TroopFigures multiShot);
        // Recorded from the original per-trial cloning code; each defender starts with pre-worn template pieces.
        Check(Math.Abs(multiHand.ToFell - 9.782666f) < 0.00001f && Math.Abs(multiHand.Spread - 0.4790778f) < 0.00001f && multiHand.Spared == 0f
            && Math.Abs(multiShot.ToFell - 11.316f) < 0.00001f && Math.Abs(multiShot.Spread - 0.6502377f) < 0.00001f && multiShot.Spared == 0f
            && defenders[0].Armour[0][0].Wear == 0.7f,
            "multiple pre-worn defender kits give the same figures as before, without changing the templates");
        int trialsBefore = Tuning.TroopTrials;
        try
        {
            Tuning.TroopTrials = 4;
            var manyDefenders = new TroopKit[10000];
            manyDefenders[0] = defenders[0]; manyDefenders[1] = defenders[1];
            Check(TroopRules.TryMeasure(attackers, manyDefenders, false, out _),
                "troop trials do not clone defender kits they cannot reach");
        }
        finally { Tuning.TroopTrials = trialsBefore; }
        Say("recruit on recruit", even); Say("recruit on legionary", weak); Say("legionary on legionary", sword); Say("sergeant's mace on legionary", mace); Say("hunting bow on legionary", bow); Say("heavy crossbow on legionary", bolt);
        // An arrow does to fresh armour what it did up to 0.19. What changed: it no longer opens the armour for the next one so much.
        Strike[] flying = { Troops.HuntingBow.At(BodyPart.Chest), Troops.Longbow.At(BodyPart.Chest), Troops.HeavyCrossbow.At(BodyPart.Chest) };
        (float first, float took) Shots(Strike s, Func<Armoured> on, bool old)
        {
            Tuning.OldWear = old; var random = new Random(8); Func<float> roll = () => (float)random.NextDouble(); float first = 0f, took = 0f;
            for (int i = 0; i < 4000; i++) { var worn = on()[BodyPart.Chest]; HitResult r = HitRules.Resolve(s, worn, 1f, roll); first += r.Damage / 4000f; took += HitRules.WearOf(r, worn).Value.lost / 4000f; }
            Tuning.OldWear = false; return (first, took);
        }
        bool same = true;
        foreach (var (name, on) in new[] { ("mail 25", (Func<Armoured>)Troops.Swordsman), ("scale 48", Troops.Legionary) })
            foreach (var (shot, i) in new[] { "hunting bow", "noble longbow", "heavy crossbow" }.Select((n, i) => (n, i)))
            {
                var (now, takes) = Shots(flying[i], on, false); var (then, took) = Shots(flying[i], on, true); same &= now == then;
                Console.WriteLine($"      {shot} on fresh {name}: {now:0.0} damage, {then:0.0} up to 0.19; takes {takes:P1} off the armour, {took:P1} then");
            }
        Check(same, "an arrow or bolt does to fresh armour exactly what it did before the new wear");
        float slow = Tuning.TroopShotEvery; Tuning.TroopShotEvery = Tuning.TroopHitEvery;
        TroopFigures quickBow = F(soldier, legionary, true), quickBolt = F(crossbow, legionary, true), quickRecruit = F(soldier, recruit, true); Tuning.TroopShotEvery = slow; TroopFigures slowRecruit = F(soldier, recruit, true);
        Console.WriteLine($"      shots {Tuning.TroopHitEvery} s or {slow} s apart: hunting bow on legionary {quickBow.ToFell:0.0} or {bow.ToFell:0.0}, on recruit {quickRecruit.ToFell:0.0} or {slowRecruit.ToFell:0.0}; heavy crossbow on legionary {quickBolt.ToFell:0.0} or {bolt.ToFell:0.0}");
        Check(bow.ToFell <= quickBow.ToFell && bolt.ToFell <= quickBolt.ToFell && slowRecruit.ToFell <= quickRecruit.ToFell, "the further apart shots land, the more he bleeds between them, and the fewer it takes");
        Check(F(legionary, legionary).Equals(sword) && F(soldier, legionary, true).Equals(bow), "the same two troops always give the same figures");
        Check(!TroopRules.TryMeasure(new[] { legionary }, new[] { recruit }, true, out _), "a troop without bow or javelins has no figures for shots");
        Check(even.ToFell < weak.ToFell && F(legionary, recruit).ToFell < sword.ToFell && bolt.ToFell < bow.ToFell, "better armour takes more hits, better weapons need fewer");
        // Until 0.20.0 this worked with a fixed chance of a knock-out for each hit. Blows add up, so knock-outs come late: that made maces look half as quick again.
        Check(mace.ToFell < 0.85f * sword.ToFell && mace.Spared > 0.9f && sword.Spared == 0f && mace.KnockOut == 0f, "maces bring down the armoured sooner, and spare the lives of those they fell");
        Check(Math.Abs(mace.ToFell / OneByOne(sergeant, legionary) - 1) < 0.05 && Math.Abs(sword.ToFell / OneByOne(legionary, legionary) - 1) < 0.05, "striking other men one by one, with other dice, gives the same");
        Check(new[] { even, weak, sword, mace, bow, bolt }.All(f => f.ToFell >= 1f && f.Spread >= 0f && f.Spread < 3f && f.KnockOut >= 0f && f.KnockOut < 1f && f.Spared >= 0f && f.Spared <= 1f), "all figures are within the limits of the contract");
        TroopRules.TryMeasure(new[] { legionary, sergeant }, new[] { legionary }, false, out TroopFigures mixed);
        Check(mixed.ToFell < sword.ToFell && mixed.ToFell > mace.ToFell && mixed.Spared > 0f && mixed.Spared < mace.Spared, "a troop that comes with two kinds of equipment lies in between");
        Check(legionary.Armour.All(p => p.All(x => x.Wear == 0f)), "nobody's kit wears out from it");
        // The book: asked from many threads and in any order, each pair is worked out once and always gives the same.
        var all = new Dictionary<string, TroopKit> { ["recruit"] = recruit, ["soldier"] = soldier, ["legionary"] = legionary, ["sergeant"] = sergeant, ["broken"] = new TroopKit { Hand = { new Strike() } } };
        for (int i = 0; i < 7; i++) all["broken"].Armour[i] = null;
        TroopFigureBook Book() => new TroopFigureBook(id => all.TryGetValue(id, out TroopKit k) ? new List<TroopKit> { k } : null);
        var pairs = new[] { "recruit", "soldier", "legionary", "sergeant" }.SelectMany(a => new[] { "recruit", "soldier", "legionary", "sergeant" }.Select(b => (a, b))).ToList();
        void Wait(TroopFigureBook b) { for (int i = 0; i < 2000 && b.Busy; i++) System.Threading.Thread.Sleep(5); }
        TroopFigureBook one = Book(), two = Book(); one.TryGet("recruit", "nobody", false, out _);
        var held = System.Diagnostics.Stopwatch.StartNew(); bool early = one.TryGet("legionary", "legionary", false, out _); double first = held.Elapsed.TotalMilliseconds;
        System.Threading.Tasks.Parallel.For(0, 400, i => one.TryGet(pairs[i % 16].a, pairs[i % 16].b, false, out _)); foreach (var (a, b) in Enumerable.Reverse(pairs)) two.TryGet(a, b, false, out _);
        Wait(one); Wait(two);
        Check(!early && one.TryGet("legionary", "legionary", false, out TroopFigures kept) && kept.Equals(sword), $"the first time he says not yet (after {first:0.00} ms), later the kept answer, the same as worked out directly");
        Check(one.Measured == 16 && two.Measured == 16 && pairs.All(p => one.TryGet(p.a, p.b, false, out TroopFigures x) && two.TryGet(p.a, p.b, false, out TroopFigures y) && x.Equals(y)), "400 questions from many threads: each of 16 pairs worked out once, and the order makes no difference");
        for (int i = 0; i < 3; i++) { one.TryGet("legionary", "broken", false, out _); Wait(one); }
        Check(one.Measured == 17 && one.TakeError() != null && one.TakeError() == null && !one.TryGet("legionary", "broken", false, out _) && one.TryGet("recruit", "recruit", false, out _), "a pair that goes wrong is reported once, isn't tried again, and harms no other");
        TroopFigureBook closed = Book(); foreach (var (a, b) in pairs) closed.TryGet(a, b, false, out _); closed.Close(); System.Threading.Thread.Sleep(60); Check(closed.Measured < 16 && !closed.TryGet("recruit", "sergeant", true, out _), "a new game stops the old one's work");
        var straw = new TroopKit(); straw.Hand.Add(new Strike { Kind = DamageKind.Cut, EnergyJ = 1f, MassKg = 0.1f, Sharpness = 0.1f });
        TroopFigures never = F(straw, legionary); Check(float.IsPositiveInfinity(never.ToFell) || never.ToFell > 200f, "a weapon that does nothing never fells him");
    }

    /// <summary>Held down on the ground: light blows cost health and add up, only a strong one ends it at once.</summary>
    static void Mounted()
    {
        HitResult On(Attack a, Func<Armoured> armour, BodyPart part) => HitRules.Resolve(a.At(part), armour()[part], 1f, () => 0.99f);
        HitResult light = On(Troops.Cut2, Troops.Recruit, BodyPart.Head), strong = On(Troops.Mace, Troops.Recruit, BodyPart.Head), inside = On(Troops.Hammer, Troops.Swordsman, BodyPart.Chest);
        HitResult punch = HitRules.Resolve(Hold.Punch(BodyPart.Head), Troops.Recruit()[BodyPart.Head], 1f, () => 0.99f);
        Check(!light.IsStrong && !punch.IsStrong && !punch.Staggers && punch.Damage > 1f && strong.IsStrong && inside.IsStrong, $"a punch to a bare face costs {punch.Damage:0.0} health and is no strong blow; a full mace on the head and a hammer on the chest are");
        BodyState Down(bool player, bool pinned) { var b = new BodyState { IsPlayer = player }; b.Push(9f); b.Pinned = pinned; return b; }
        bool Out(BodyState b, HitResult hit, bool down = false) { b.Hit(hit, hit.Damage, down, hit.KnockDownSeconds); return b.Phase == Phase.Unconscious; }
        foreach (bool player in new[] { false, true })
        {
            BodyState man = Down(player, true); bool ended = false; for (int i = 0; i < 10; i++) ended |= Out(man, light) | Out(man, punch);
            Check(!ended && man.IsHelpless && man.BleedPerSecond > 0f, $"{(player ? "the player" : "a soldier")} in a mount isn't knocked out by light blows to the head; they wound him");
            Check(Out(Down(player, true), strong, true) && Out(Down(player, true), inside, true), "but by one that would knock down a standing man, or hurt him inside");
        }
        Check(Out(Down(false, false), light) && !Out(new BodyState(), light), "any other man on the ground still is by a light one, a standing man not");
        BodyState real = new BodyState(); real.Hit(strong, strong.Damage, true, 9f); real.Pinned = true; bool held = !Out(real, light); real.Pinned = false;
        Check(held && Out(real, light), "it holds for a man who was really knocked down before, and ends with the mount");
        BodyState lies = Down(false, true); lies.Hit(null, 3f, true, Tuning.GameKnockDownSeconds, BodyPart.Head); lies.Pinned = false; lies.Rest(8f); bool still = lies.IsHelpless; lies.Rest(1.1f);
        Check(still && lies.Phase == Phase.Standing, "a light blow that the game calls a knock-down doesn't let him up sooner");
        Tuning.Mounted = MountedRule.AsOthers; bool others = Out(Down(false, true), light); Tuning.Mounted = MountedRule.StrongBlow;
        Check(others, "AsOthers: he is finished like any man on the ground");
    }

    /// <summary>Never both the engine's hit and ours for the same blow.</summary>
    static void Once()
    {
        var once = new HoldOnce();
        Check(!once.ComesLate(1, 2, 10f) && !once.WasStopped(1, 2, 10f), "the engine's hit counts when we dealt nothing");
        once.Dealt(1, 2, 10f);
        Check(once.ComesLate(1, 2, 10f) && once.ComesLate(1, 2, 10f + Tuning.HoldEngineLate - 0.01f) && !once.ComesLate(1, 2, 10.01f + Tuning.HoldEngineLate) && !once.ComesLate(2, 1, 10.1f) && !once.ComesLate(1, 3, 10.1f), "just after ours it is ignored, only from the same man on the same man");
        once.Stopped(1, 2, 20f);
        Check(!once.WasStopped(2, 1, 20.5f) && once.WasStopped(1, 2, 20.5f) && !once.WasStopped(1, 2, 20.5f), "one of its hits that armour stopped stands for one of ours, once");
        once.Stopped(1, 2, 30f); bool old = once.WasStopped(1, 2, 30.1f + Tuning.HoldEngineEarly); once.Stopped(1, 2, 40f); once.Dealt(1, 2, 40f); once.Forget(2);
        Check(!old && !once.WasStopped(1, 2, 40.1f) && !once.ComesLate(1, 2, 40.1f), "but no old one, nor one of a man who is gone");
        Check(Hold.LongestStab(0f) == Tuning.HoldLongestStab && Hold.LongestStab(1.2f) >= 1f && Hold.LongestStab(1.2f) < 1.3f && Hold.SwingSpot(1f, 1.2f) > Hold.SwingSpot(1f), "at the 1.2 m of Combat's hold a sword can stab, a spear can't, and a swing lands further out");
    }

    /// <summary>Blows against a man who is held. The dagger is the middle one for sale (Distance.cs).</summary>
    static void Held()
    {
        Console.WriteLine("In a hold");
        Check(Tuning.HoldHits, "it is on: Combat has grapples");
        Mounted(); Once();
        var count = new HoldCount();
        Check(count.Next(1, 2, 10f) == 1 && count.Next(1, 2, 10.35f) == 2 && count.Next(1, 2, 10.7f) == 3 && count.Next(1, 3, 10.7f) == 1 && count.Next(2, 1, 10.7f) == 1, "stabs are counted for each pair of men");
        Check(count.Next(1, 2, 10.7f + Tuning.HoldPause + 0.1f) == 1, $"after {Tuning.HoldPause} s without one it is a new hold");
        count.Next(1, 2, 13f); count.Forget(2); Check(count.Next(1, 2, 13.3f) == 1, "and when either of them is out of the fight");
        count.Next(1, 2, 13.5f); count.Clear(); Check(count.Next(1, 2, 13.6f) == 1 && count.Next(1, 2, 1f) == 1, "and in the next battle");

        Strike dagger = new Attack { Kind = DamageKind.Pierce, Thrust = true, Weapon = new Weapon(0.62f, 0.54f, 0.21f), Speed = 98, Factor = 3.6f }.At(BodyPart.Chest, 100 / 300f);
        Check(Hold.TryStab(dagger, 0.54f, BodyPart.Chest, false, 1, out Strike first) && Math.Abs(first.EnergyJ - dagger.EnergyJ * Tuning.HoldStabForce) < 0.01f, $"a dagger stabs with {first.EnergyJ:0} of its {dagger.EnergyJ:0} J");
        Check(!Hold.TryStab(Troops.Stab5.At(BodyPart.Chest), 1f, BodyPart.Chest, false, 1, out _) && !Hold.TryStab(Troops.Cut5.At(BodyPart.Chest), 0.5f, BodyPart.Chest, false, 1, out _), "a sword is too long, and what only cuts can't stab");

        (double damage, double gaps) Stabs(Func<Armoured> armour, BodyPart part, int stab, bool face = false)
        {
            Hold.TryStab(dagger, 0.54f, part, face, stab, out Strike s); var random = new Random(4); double damage = 0; int gaps = 0; const int n = 20000;
            for (int i = 0; i < n; i++) { HitResult h = HitRules.Resolve(s, armour()[part], 1f, () => (float)random.NextDouble()); damage += h.Damage; if (h.FoundGap) gaps++; }
            return (damage / n, (double)gaps / n);
        }
        foreach (var (name, armour) in new (string, Func<Armoured>)[] { ("recruit", Troops.Recruit), ("mail", Troops.Swordsman), ("lamellar and plate", Troops.Legionary) })
            Console.WriteLine($"      {name,-20} chest, 1st, 4th, 8th stab: " + string.Join(", ", new[] { 1, 4, 8 }.Select(i => $"{Stabs(armour, BodyPart.Chest, i).damage:0.0} ({Stabs(armour, BodyPart.Chest, i).gaps:P0} gaps)")) + $"; face {Stabs(armour, BodyPart.Head, 1, true).damage:0.0}, {Stabs(armour, BodyPart.Head, 8, true).damage:0.0}");
        double p1 = Stabs(Troops.Legionary, BodyPart.Chest, 1).gaps, p4 = Stabs(Troops.Legionary, BodyPart.Chest, 4).gaps, p8 = Stabs(Troops.Legionary, BodyPart.Chest, 8).gaps, p99 = Stabs(Troops.Legionary, BodyPart.Chest, 99).gaps;
        Check(p4 > 1.2 * p1 && p8 > p4 && p99 < 0.9 && p99 >= p8 - 0.02, "whoever keeps stabbing finds gaps in heavy armour more often, up to a limit");
        Check(Stabs(Troops.Legionary, BodyPart.Chest, 1).damage < 0.5 * Stabs(Troops.Recruit, BodyPart.Chest, 1).damage && Stabs(Troops.Legionary, BodyPart.Head, 1, true).damage > Stabs(Troops.Legionary, BodyPart.Head, 1).damage, "armour still counts, and the face is the weak spot");

        // A whole hold: 4 s, a stab every 0.35 s, all to the chest or all to the face.
        double Out(Func<Armoured> armour, BodyPart part, bool face)
        {
            var random = new Random(6); Func<float> roll = () => (float)random.NextDouble(); int done = 0; const int n = 3000;
            for (int i = 0; i < n; i++)
            {
                Armoured worn = armour(); var body = new BodyState(); float health = 100f;
                for (int stab = 1; stab <= 11 && health >= 1f && body.Phase != Phase.Unconscious; stab++)
                { Hold.TryStab(dagger, 0.54f, part, face, stab, out Strike s); HitResult h = HitRules.Resolve(s, worn[part], 1f, roll); HitRules.Commit(h); body.Hit(h, h.Damage, h.KnockDownPower >= 1f, h.KnockDownSeconds); health -= h.Damage + body.Pass(0.35f); }
                if (health < 1f || body.Phase == Phase.Unconscious) done++;
            }
            return (double)done / n;
        }
        double chest = Out(Troops.Legionary, BodyPart.Chest, false), headOn = Out(Troops.Legionary, BodyPart.Head, true), soft = Out(Troops.Recruit, BodyPart.Chest, false), chain = Out(Troops.Swordsman, BodyPart.Chest, false);
        Console.WriteLine($"      out of the fight after a whole hold of 11 stabs: recruit {soft:P0}, mail {chain:P0}, lamellar {chest:P0}, plate helmet by the face {headOn:P0}");
        Check(soft > 0.95 && chest < chain && headOn > chest, "a full hold ends a man in cloth or mail, about every second one in lamellar, more by the face");

        Strike Swing(Attack a, float length, float edge) { Hold.TrySwing(a.At(BodyPart.Head, 0.4f, 1f, Hold.SwingSpot(length)), length, edge, BodyPart.Head, out Strike s); return s; }
        float Does(Strike s, Func<Armoured> armour) => HitRules.Resolve(s, armour()[BodyPart.Head], 1f, () => 0.99f).Damage;
        Strike mace = Swing(Troops.Mace, 0.72f, 0.5f), sword = Swing(Troops.Cut5, 1f, 0.15f), axe = Swing(Troops.GreatAxe, 1.2f, 1f);
        Console.WriteLine($"      swings at a recruit's face: mace {Does(mace, Troops.Recruit):0}, sword {Does(sword, Troops.Recruit):0}, great axe {Does(axe, Troops.Recruit):0}; a full mace swing {Does(Troops.Mace.At(BodyPart.Head, 0.4f), Troops.Recruit):0}");
        Check(axe.Shaft && axe.Kind == DamageKind.Blunt && mace.Kind == DamageKind.Blunt && sword.Kind == DamageKind.Cut && !sword.Shaft, "a great axe only bumps him with its shaft, a mace and a sword stay what they are");
        Check(Does(mace, Troops.Recruit) < 0.6f * Does(Troops.Mace.At(BodyPart.Head, 0.4f), Troops.Recruit) && !Hold.TrySwing(dagger, 0.54f, 0.1f, BodyPart.Head, out _), "a short swing does far less than a full one");
    }

    static void Gear()
    {
        Console.WriteLine("7. What the armour and the weapon are");
        bool Near(double a, double b, double by = 0.6) => Math.Abs(a - b) <= by;
        Strike Shot(float joules) => new Strike { Kind = DamageKind.Pierce, Part = BodyPart.Chest, EnergyJ = joules, MassKg = 0.05f, Sharpness = 1f, Skill = 1 / 3f, Toughness = 1f };
        ArmourMaterial Kind(ArmourSlot slot, ArmourMaterial filed) => new ArmourPiece(slot, BodyPart.Chest, filed, 20f).Material;
        Check(Kind(ArmourSlot.Body, ArmourMaterial.Plate) == ArmourMaterial.Scale && Kind(ArmourSlot.Cape, ArmourMaterial.Plate) == ArmourMaterial.Scale, "plate on body and shoulders counts as scale");
        Check(new[] { ArmourSlot.Head, ArmourSlot.Gloves, ArmourSlot.Boots }.All(s => Kind(s, ArmourMaterial.Plate) == ArmourMaterial.Plate) && Kind(ArmourSlot.Body, ArmourMaterial.Mail) == ArmourMaterial.Mail, "helmets, gloves and greaves stay plate, and mail stays mail");
        ArmourMaterial Listed(ArmourSlot slot, ArmourMaterial known) => new ArmourPiece(slot, BodyPart.Chest, known, 20f, true).Material;
        Check(Listed(ArmourSlot.Body, ArmourMaterial.Plate) == ArmourMaterial.Plate && Listed(ArmourSlot.Cape, ArmourMaterial.Mail) == ArmourMaterial.Mail && new ArmourPiece(ArmourSlot.Body, BodyPart.Chest, ArmourMaterial.Plate, 42f, true).ResistJ(DamageKind.Cut) == 840f, "a piece whose material is known is taken as it is: solid plate stays plate on the body");
        double bolt = On(Shot(165), ArmourMaterial.Plate, 48), arrow = On(Shot(90), ArmourMaterial.Plate, 48);
        Check(Near(bolt, 12) && Near(arrow, 2), $"light lamellar: the best crossbow does {bolt:0}, a middling bow {arrow:0}");
        {
            float share = Tuning.MailShareAboveFull;
            double[] Shots(float mail) => new[] { 67f, 137f, 165f }.Select(j => On(Shot(j), ArmourMaterial.Mail, mail)).ToArray();
            double[] now = Shots(32), light = Shots(25); Tuning.MailShareAboveFull = 1f; double[] was = Shots(32), lightWas = Shots(25); Tuning.MailShareAboveFull = share;
            Console.WriteLine($"      on mail 32, before and now: hunting bow {was[0]:0.0}, {now[0]:0.0}; strong long bow {was[1]:0.0}, {now[1]:0.0}; best crossbow {was[2]:0.0}, {now[2]:0.0}");
            Check(Near(lightWas[2], 39) && Near(light[2], 42) && now[1] > 1.5 * was[1] && now[2] > 1.3 * was[2], "strong bows and crossbows get through good mail");
            Check(now[0] < was[0] + 0.5 && now[0] < 6 && light[0] < 9, "and a weak bow still doesn't");
        }
        float[] Stops(ArmourMaterial material, float value) { var piece = new ArmourPiece(material, value, 0.95f); return new[] { piece.ResistJ(DamageKind.Cut), piece.ResistJ(DamageKind.Pierce) }; }
        bool Stop(ArmourMaterial material, float value, float edge, float point) => Near(Stops(material, value)[0], edge, 0.1) && Near(Stops(material, value)[1], point, 0.1);
        Check(Stop(ArmourMaterial.Scale, 25, 325, 90) && Stop(ArmourMaterial.Scale, 48, 624, 131.4f), "scale's armour points above 25 count half against points, in full against edges");
        Check(new[] { 10f, 30f, 46f, 60f }.All(v => Stops(ArmourMaterial.Scale, v)[0] > Stops(ArmourMaterial.Mail, v)[0]), "scale stops an edge better than mail of the same value, however high");
        // Gear's list: Fine Steel Menavlion in both hands, 551 J; the best throwing spear, 227 J.
        double menavlion = On(new Strike { Kind = DamageKind.Cut, Part = BodyPart.Chest, EnergyJ = 551.3f, MassKg = new Weapon(1.81f, 2.08f, 0.473f).MassBehindSwing(0.78f), Sharpness = 1.25f, Skill = 1 / 3f, Toughness = 1f }, ArmourMaterial.Plate, 48);
        Check(Near(menavlion, 18, 1), $"light lamellar: the hardest cut for sale does {menavlion:0}");
        Check(Stop(ArmourMaterial.Cloth, 48, 144, 76.8f) && Stop(ArmourMaterial.Leather, 48, 240, 115.2f) && Stop(ArmourMaterial.Plate, 48, 960, 312), "cloth, leather and solid plate count in full, however high");
        float Pierced(ArmourMaterial m, float v, float kg) => new ArmourPiece(m, v, 0.95f).ResistJ(DamageKind.Pierce, kg);
        Check(Stop(ArmourMaterial.Mail, 20, 200, 68) && Stop(ArmourMaterial.Mail, 53, 530, 124.1f) && new[] { 0.3f, 1.57f, 4.5f, 22f }.All(kg => Near(Pierced(ArmourMaterial.Mail, 53, kg), 180.2, 0.1)), "mail's points above 20 count half against arrows and bolts, in full against edges, spears, blades and lances");
        Check(Enumerable.Range(1, 100).All(v => Pierced(ArmourMaterial.Scale, v, 0.05f) > Pierced(ArmourMaterial.Mail, v, 0.05f)), "scale stops an arrow better than mail of the same value, however high");
        {
            ArmourPiece Made(ArmourMaterial m, float v) => new ArmourPiece(m, v, 0.95f);
            bool AsGood(float v) { var both = Made(ArmourMaterial.ScaleOverMail, v); return new[] { ArmourMaterial.Scale, ArmourMaterial.Mail }.All(m => { var one = Made(m, v); return both.ResistJ(DamageKind.Cut) >= one.ResistJ(DamageKind.Cut) && new[] { 0.05f, 2f, 22f }.All(kg => both.ResistJ(DamageKind.Pierce, kg) >= one.ResistJ(DamageKind.Pierce, kg)) && both.Absorb(1f) >= one.Absorb(1f); }); }
            float same = Tuning.SecondLayer; bool never = true;
            foreach (float share in new[] { 0f, 0.25f, 1f }) { Tuning.SecondLayer = share; for (float v = 1; v <= 100; v++) never &= AsGood(v) && Made(ArmourMaterial.ScaleOverMail, v).Absorb(1f) < 0.81f; }
            Tuning.SecondLayer = same;
            Check(never, "scale over mail never stops an edge, a point or a blow worse than either layer alone, whatever the second layer adds");
            Check(Stop(ArmourMaterial.ScaleOverMail, 53, 689, 140.4f) && Near(Pierced(ArmourMaterial.ScaleOverMail, 53, 2f), 180.2, 0.1), "Luxury Brigandine (53): scale's 689 J against edges and 140 J against arrows, mail's 180 J against spears");
            var worn = Made(ArmourMaterial.ScaleOverMail, 50); HitResult dent = HitRules.Resolve(Shot(200), new[] { worn }, 1f, () => 0.99f); HitRules.Commit(dent);
            Check(worn.Wear > 0f && worn.Wear < 0.05f && worn.ResistJ(DamageKind.Cut) < 650f, "it wears like the scale on top");
        }
        {
            // From Gear's list: joules, sharpness, and the mass behind the point.
            Strike Point(float joules, float sharp, float kg, bool thrust) => new Strike { Kind = DamageKind.Pierce, Thrust = thrust, Part = BodyPart.Chest, EnergyJ = joules, MassKg = kg, Sharpness = sharp, Skill = 1 / 3f, Toughness = 1f };
            var heavyPoints = new (string name, Strike hit, double was)[]
            {
                ("two-hander's stab", Point(191.8f, 1.143f, 4.54f, true), 36), ("best throwing spear", Point(227.2f, 1f, 1.57f, false), 37), ("Scythe", Point(564.4f, 0.464f, 2f, false), 50),
                ("Highland Spiked Club", Point(281.6f, 0.811f, 1.2f, false), 38), ("Spiked Mace", Point(277.7f, 0.739f, 1.2f, false), 29), ("Spiked Club", Point(248.3f, 0.739f, 1.2f, false), 20),
            };
            float now = Tuning.WidePointOnScale; double[] With(float factor) { Tuning.WidePointOnScale = factor; double[] all = heavyPoints.Select(p => On(p.hit, ArmourMaterial.Plate, 48)).Append(On(Shot(165), ArmourMaterial.Plate, 48)).Append(On(Shot(90), ArmourMaterial.Plate, 48)).Append(On(Troops.Lance.At(BodyPart.Chest), ArmourMaterial.Plate, 48)).ToArray(); Tuning.WidePointOnScale = now; return all; }
            double[] off = With(1f), on = With(now), most = With(1.5f);
            for (int i = 0; i < heavyPoints.Length; i++) Console.WriteLine($"      {heavyPoints[i].name,-22} on light lamellar: {off[i]:0} without the rule, {With(1.1f)[i]:0} at 1.1, {on[i]:0} at {now}, {With(1.35f)[i]:0} at 1.35, {most[i]:0} at 1.5");
            Check(heavyPoints.Select((p, i) => Near(off[i], p.was, 2)).All(x => x), "without the rule, wide points do what Gear's list says");
            Check(Enumerable.Range(0, 6).All(i => on[i] < 0.75 * off[i] && on[i] > 5) && most.Zip(on, (a, b) => a <= b).All(x => x), "scale takes more off every wide point, but doesn't stop them");
            Check(off[6] == on[6] && off[7] == on[7] && Near(on[6], 12) && Near(on[7], 2), $"arrows and bolts are as they were: best crossbow {on[6]:0}, middling bow {on[7]:0}");
            Check(off[8] == on[8] && on[8] > 60, $"and so is a couched lance ({on[8]:0})");
            Check(new[] { ArmourMaterial.Plate, ArmourMaterial.Leather, ArmourMaterial.Cloth }.All(m => new ArmourPiece(m, 40f, 1f).ResistJ(DamageKind.Pierce, 3f) == new ArmourPiece(m, 40f, 1f).ResistJ(DamageKind.Pierce)), "other armour meets them as before");
        }
        Strike hammer = Troops.Hammer.At(BodyPart.Chest); var solid = new ArmourPiece(ArmourMaterial.Plate, 48f, 0.95f); var scale = new ArmourPiece(ArmourMaterial.Scale, 48f, 0.95f);
        Check(solid.Absorb(1f) == scale.Absorb(1f) && Near(On(hammer, ArmourMaterial.Plate, 48, true), HitRules.Resolve(hammer, new[] { solid }, 1f, () => 0.5f).Blow, 1), "but blows meet scale as they met plate, with its full value");

        // The middle ones for sale: Highland Dagger, Pointy Warsword, Wide Leaf Spear. Joules by the game's own formula.
        Strike Stab(float kg, float joules, float sharp, bool two, bool now) => new Strike { Kind = DamageKind.Pierce, Thrust = true, Part = BodyPart.Chest, EnergyJ = joules * (now ? new Weapon(kg, 1f, 0.3f).StabShare(two) : 1f), MassKg = kg + Tuning.ArmKg, Sharpness = sharp, Skill = 1 / 3f, Toughness = 1f };
        double dagger = On(Stab(0.62f, 115, 1.25f, false, true), ArmourMaterial.Mail, 25), daggerWas = On(Stab(0.62f, 115, 1.25f, false, false), ArmourMaterial.Mail, 25);
        double spear = On(Stab(2.02f, 124, 0.893f, true, true), ArmourMaterial.Mail, 25), spearWas = On(Stab(2.02f, 124, 0.893f, true, false), ArmourMaterial.Mail, 25);
        Check(Near(daggerWas, 38, 1) && Near(dagger, 22, 1), $"on mail a dagger's stab does {dagger:0}; it did {daggerWas:0}");
        Check(Near(spearWas, 25, 1) && Near(spear, 40, 1), $"a spear in both hands does {spear:0}; it did {spearWas:0}");
        var any = new Weapon(2f, 2f, 0.3f);
        Check(Math.Abs(any.StabShare(true) / any.StabShare(false) - 1.25f) < 0.001f && new Weapon(0.4f, 0.4f, 0.3f).StabShare(false) < new Weapon(0.8f, 0.4f, 0.3f).StabShare(false) && new Weapon(0f, 1f, 0.3f).StabShare(true) == 0f, "both hands push a quarter harder, and a heavier weapon carries more of it");
        Check(Near(Troops.Lance.At(BodyPart.Chest).EnergyJ, 1007, 1), "a couched lance keeps all its force");

        var sword = new Weapon(1.5f, 1f, 0.3f);
        Strike Cut(Workmanship made) => new Strike { Kind = DamageKind.Cut, Part = BodyPart.Chest, EnergyJ = 254, MassKg = 0.5f, Sharpness = sword.Sharpness(DamageKind.Cut, 3.8f, made), Skill = 1 / 3f, Toughness = 1f };
        double[] cuts = Enum.GetValues<Workmanship>().Select(m => On(Cut(m), ArmourMaterial.Mail, 25)).ToArray();
        Check(Near(cuts[0], 21, 1) && Near(cuts[2], 24, 1) && Near(cuts[5], 33, 1) && cuts.Zip(cuts.Skip(1), (a, b) => a < b).All(x => x), "a sword's cut on mail, poor to legendary: " + string.Join(", ", cuts.Select(c => c.ToString("0"))));
        Check(sword.Sharpness(DamageKind.Pierce, 9f, Workmanship.Legendary) > Tuning.MaxSharpness && sword.Sharpness(DamageKind.Cut, 3.6f) == 1f, "it shows on the sharpest weapons too, and a plain piece is as it was");
        Check(sword.Sharpness(DamageKind.Blunt, 3f, Workmanship.Legendary) == 0f, "a mace has no edge to improve");
        foreach (Armed other in new[] { Distance.Sword, Distance.Longsword, Distance.LongSpear, Distance.GreatAxe })
        {
            double wins = Distance.Fight(Distance.Dagger, other, Troops.Infantryman, 600, Distance.Hold).wins;
            Check(wins > 0.95, $"in a grapple a dagger still beats a {other.Name} ({wins:P0})");
        }
    }

    static DuelStats Report(string name, Fighter f)
    {
        DuelStats d = Duels.Run(f, 3000, 11);
        Console.WriteLine($"      {name,-26} {d.MedianSeconds,5:0} s {d.MedianHitsTaken,4:0} hits on the loser   cut {d.CutShare:P0} pierce {d.PierceShare:P0} blunt {d.BluntShare:P0}   knocked out {d.KnockedOut:P0}, bled out {d.BledOut:P0}, over within two hits {d.WithinTwoHits:P0}");
        return d;
    }

    static void Table()
    {
        var armours = new (string, Func<Armoured>)[] { ("bare", Bare), ("recruit", Troops.Recruit), ("tier 2", Troops.Infantryman), ("tier 4", Troops.Swordsman), ("sergeant", Troops.Sergeant), ("legionary", Troops.Legionary) };
        foreach (BodyPart part in new[] { BodyPart.Head, BodyPart.Chest, BodyPart.Arms })
        {
            Console.WriteLine($"\n{part}: average damage (share past the armour) [blow]\n{"",-20}{string.Concat(armours.Select(a => a.Item1.PadLeft(18)))}");
            foreach (Attack a in new[] { Troops.Pitchfork, Troops.Cut2, Troops.Stab2, Troops.Cut5, Troops.Stab5, Troops.Spear, Troops.GreatAxe, Troops.Mace, Troops.Hammer, Troops.HuntingBow, Troops.Longbow, Troops.HeavyCrossbow, Troops.Lance })
            {
                Strike s = a.At(part);
                Console.WriteLine($"{a.Name,-20}" + string.Concat(armours.Select(x => { var m = Many(a, part, x.Item2, 0.3f, 1000); return $"{m.damage:0} ({m.pastArmour:P0}) [{m.blow:0}]".PadLeft(18); })) + $"   {s.EnergyJ:0} J, {s.MassKg:0.0} kg");
            }
        }
    }
}
