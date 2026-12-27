using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulSkills.Rules
{
    public enum Branch { None, Strength, Agility, Shock, Scout }

    /// <summary>The five skills whose perks we touch, by the names the player will see.</summary>
    public enum GameSkill { Blades, Blunt, Spears, Athletics, Riding }

    public enum Plan
    {
        /// <summary>Effect and text stay the game's.</summary>
        Keep,
        /// <summary>The effect stays, the text changes: it names our weapons, or adds the step in a branch.</summary>
        Reword,
        /// <summary>
        /// The first effect goes, because a branch or a knack gives something in its place; the second one, for troops or a town, stays.
        /// Only when the module that gives the new effect is there. Without it the game's effect stays.
        /// </summary>
        Replace,
        /// <summary>The second effect goes, on the same condition; the first one stays.</summary>
        ReplaceSecond
    }

    /// <summary>
    /// What a melee perk gives instead of damage. A man either has it or he doesn't, and only with weapons of that skill in hand.
    /// How much it is worth is decided by the module that owns the effect.
    /// </summary>
    [Flags]
    public enum Knack
    {
        None = 0,
        // Applied by Combat
        Parry = 1, Sweep = 2, GuardSpeed = 4, GuardStrength = 8, GuardBreaking = 16, WindUp = 32, Recovery = 64, Breath = 128,
        // Applied by Damage. Edge: cuts and points lose less to a poor angle
        Edge = 256, Gaps = 512, KnockDown = 1024, CloseReach = 2048, Saddle = 4096
    }

    public sealed class Perk
    {
        /// <summary>The game's own id for it, spelling mistakes included.</summary>
        public readonly string Id;
        public readonly GameSkill Skill;
        /// <summary>1 to 11; needed skill is 25 times this. Two perks of one tier are a pair: one or the other.</summary>
        public readonly int Tier;
        public readonly Branch Branch;
        public readonly Plan Plan;
        public readonly Knack Instead;
        /// <summary>When the knack counts, beside having a weapon of this skill in hand.</summary>
        public readonly When When;
        /// <summary>What takes the place of the game's effect: of the knack, or of the branch. The game's effect goes once all of these are given.</summary>
        public readonly Effect InItsPlace;

        public Perk(string id, GameSkill skill, int tier, Plan plan, Branch branch, Knack instead, When when, Effect inItsPlace)
        {
            Id = id; Skill = skill; Tier = tier; Plan = plan; Branch = branch; Instead = instead; When = when; InItsPlace = inItsPlace;
        }
    }

    /// <summary>What happens to every perk of the five skills. Only a plan: nothing in the game reads it yet. Reasons: DESIGN.md §7 and §8.</summary>
    public static class PerkPlan
    {
        private const Plan Keep = Plan.Keep, Reword = Plan.Reword, Replace = Plan.Replace, ReplaceSecond = Plan.ReplaceSecond;

        public static readonly IReadOnlyList<Perk> All = Build();

        /// <summary>The perk at the top of a skill, which has no partner.</summary>
        public static Perk LastOf(GameSkill skill) => All.Where(p => p.Skill == skill).OrderByDescending(p => p.Tier).First();

        public static int StepsIn(Branch branch) => All.Count(p => p.Branch == branch);

        /// <summary>What his perks give him with the weapon in his hand.</summary>
        public static Knack Knacks(ICollection<string> perks, WeaponSkill inHand)
        {
            Knack all = Knack.None;
            if (perks == null || inHand < WeaponSkill.Blades || inHand > WeaponSkill.Spears) return all;
            var skill = (GameSkill)((int)inHand - 1);
            foreach (Perk perk in All) if (perk.Skill == skill && perk.Instead != Knack.None && perks.Contains(perk.Id)) all |= perk.Instead;
            return all;
        }

        /// <summary>The weapon skill a perk's knack belongs to; None for Athletics and Riding.</summary>
        public static WeaponSkill WeaponOf(GameSkill skill) =>
            skill == GameSkill.Blades ? WeaponSkill.Blades : skill == GameSkill.Blunt ? WeaponSkill.Blunt : skill == GameSkill.Spears ? WeaponSkill.Spears : WeaponSkill.None;

        /// <summary>
        /// Which of the game's two effects of a perk are still its own, when these effects are given by the modules that are there. With none
        /// given every perk is the game's; that is what keeps an effect from going missing or counting twice.
        /// </summary>
        public static (bool First, bool Second) Remains(Perk perk, Effect given)
        {
            bool replaced = perk.InItsPlace != Effect.None && (given & perk.InItsPlace) == perk.InItsPlace && (perk.Instead == Knack.None || Tuning.KnacksForDamage);
            if (perk.Id == TopOfAthletics && !Tuning.TopHealthGoes) replaced = false;
            return (!(replaced && perk.Plan == Plan.Replace), !(replaced && perk.Plan == Plan.ReplaceSecond));
        }

        private const string TopOfAthletics = "AthleticsMightyBlow";

        private static Effect GivenBy(Knack knack)
        {
            foreach (EffectRow row in Effects.All) if (knack != Knack.None && row.Knack == knack) return row.Effect;
            return Effect.None;
        }

        private static List<Perk> Build()
        {
            var all = new List<Perk>();
            void Add(GameSkill skill, string prefix, int tier, string name, Plan plan, Branch branch = Branch.None, Knack instead = Knack.None, When when = When.Always, Effect inItsPlace = Effect.None) =>
                all.Add(new Perk(prefix + name, skill, tier, plan, branch, instead, when, instead != Knack.None ? GivenBy(instead) : inItsPlace));

            // ---- Athletics: strength or agility ----
            void A(int tier, string name, Plan plan, Branch branch = Branch.None, Effect inItsPlace = Effect.None) =>
                Add(GameSkill.Athletics, "Athletics", tier, name, plan, branch, inItsPlace: inItsPlace);
            A(1, "WellBuilt", Reword, Branch.Strength);          A(1, "MorningExercise", Reword, Branch.Agility);
            A(2, "FormFittingArmor", Reword, Branch.Strength);   A(2, "Fury", Replace, Branch.Agility, Effect.GuardSpeed);
            A(3, "ImposingStature", Keep);                       A(3, "Stamina", Keep);
            A(4, "Powerful", Replace, Branch.Strength, Effect.PushForce | Effect.HoldForce);          A(4, "Sprint", Reword, Branch.Agility);
            A(5, "Braced", Reword, Branch.Strength);             A(5, "SurgingBlow", Replace, Branch.Agility, Effect.Recovery);
            A(6, "WalkItOff", Keep);                             A(6, "AGoodDaysRest", Keep);
            A(7, "Durable", Keep);                               A(7, "Energetic", Keep);
            A(8, "Strong", Reword, Branch.Strength);             A(8, "Steady", Reword, Branch.Agility);
            A(9, "StrongArms", Replace, Branch.Strength, Effect.ThrownPower);         A(9, "StrongLegs", Reword, Branch.Agility);
            A(10, "IgnorePain", Reword, Branch.Strength);        A(10, "Spartan", Reword, Branch.Agility);
            A(11, "MightyBlow", ReplaceSecond, Branch.None, Effect.GuardStrength | Effect.GuardSpeed);

            // ---- Riding: shock or scout ----
            void R(int tier, string name, Plan plan, Branch branch = Branch.None, Effect inItsPlace = Effect.None) =>
                Add(GameSkill.Riding, "Riding", tier, name, plan, branch, inItsPlace: inItsPlace);
            R(1, "FullSpeed", Replace, Branch.Shock, Effect.ChargeForce);            R(1, "NimbleStead", Replace, Branch.Scout, Effect.Manoeuvre);
            R(2, "WellStraped", Keep);                           R(2, "Veterinary", Keep);
            R(3, "NomadicTraditions", Keep);                     R(3, "DeeperSacks", Keep);
            R(4, "SweepingWind", Replace, Branch.Shock, Effect.HorseSpeed);         R(4, "Sagittarius", Replace, Branch.Scout, Effect.SaddleAim);
            R(5, "ReliefForce", Keep);
            R(6, "MountedWarrior", Replace, Branch.Shock, Effect.SaddleStrike);       R(6, "HorseArcher", Replace, Branch.Scout, Effect.SaddleAim | Effect.SaddleReload);
            R(7, "Shepherd", Keep);                              R(7, "Breeder", Keep);
            R(8, "ThunderousCharge", Reword, Branch.Shock);      R(8, "AnnoyingBuzz", Reword, Branch.Scout);
            R(9, "MountedPatrols", Keep);                        R(9, "CavalryTactics", Keep);
            R(10, "DauntlessSteed", Keep);                       R(10, "ToughSteed", Keep);
            R(11, "TheWayOfTheSaddle", Replace, Branch.None, Effect.ChargeForce | Effect.Manoeuvre);

            // ---- Blades, in the game's One Handed ----
            void B(int tier, string name, Plan plan, Knack instead = Knack.None, When when = When.Always) => Add(GameSkill.Blades, "OneHanded", tier, name, plan, Branch.None, instead, when);
            B(1, "WrappedHandles", Reword);                      B(1, "Basher", Keep);
            B(2, "ToBeBlunt", Replace, Knack.Edge, When.Swing);             B(2, "SwiftStrike", Reword);
            B(3, "Cavalry", Replace, Knack.Saddle, When.Mounted);              B(3, "ShieldBearer", Keep);
            B(4, "Trainer", Keep);                               B(4, "Duelist", Replace, Knack.Parry, When.NoShield);
            B(5, "ShieldWall", Keep);                            B(5, "ArrowCatcher", Keep);
            B(6, "MilitaryTradition", Keep);                     B(6, "CorpsACorps", Keep);
            B(7, "StandUnited", Keep);                           B(7, "LeadByExample", Keep);
            B(8, "SteelCoreShields", Keep);                      B(8, "FleetOfFoot", Keep);
            B(9, "DeadlyPurpose", Replace, Knack.Gaps);          B(9, "UnwaveringDefense", Keep);
            B(10, "Prestige", Reword);                           B(10, "ChinkInTheArmor", Keep);
            B(11, "WayOfTheSword", ReplaceSecond, Knack.Sweep);

            // ---- Blunt, in the game's Two Handed. It has a lone perk at tier 6 and ends at tier 10 ----
            void H(int tier, string name, Plan plan, Knack instead = Knack.None, When when = When.Always) => Add(GameSkill.Blunt, "TwoHanded", tier, name, plan, Branch.None, instead, when);
            H(1, "StrongGrip", Reword);                          H(1, "WoodChopper", Reword);
            H(2, "OnTheEdge", Reword);                           H(2, "HeadBasher", Replace, Knack.KnockDown, When.Head);
            H(3, "ShowOfStrength", Reword);                      H(3, "BaptisedInBlood", Reword);
            H(4, "BeastSlayer", Reword);                         H(4, "ShieldBreaker", Reword);
            H(5, "Berserker", Replace, Knack.Breath, When.Hurt);            H(5, "Confidence", Replace, Knack.GuardStrength, When.Fresh);
            H(6, "ProjectileDeflection", Keep);
            H(7, "Terror", Reword);                              H(7, "Hope", Reword);
            H(8, "RecklessCharge", Replace, Knack.GuardBreaking, When.OnFoot | When.Running); H(8, "ThickHides", Keep);
            H(9, "BladeMaster", Replace, Knack.GuardSpeed);      H(9, "Vandal", Keep);
            H(10, "WayOfTheGreatAxe", ReplaceSecond, Knack.Recovery);

            // ---- Spears, in the game's Polearm ----
            void S(int tier, string name, Plan plan, Knack instead = Knack.None, When when = When.Always) => Add(GameSkill.Spears, "Polearm", tier, name, plan, Branch.None, instead, when);
            S(1, "Pikeman", Replace, Knack.GuardStrength, When.OnFoot);       S(1, "Cavalry", Replace, Knack.Saddle, When.Mounted);
            S(2, "Braced", Reword);                              S(2, "KeepAtBay", Reword);
            S(3, "SwiftSwing", Reword);                          S(3, "CleanThrust", Replace, Knack.WindUp, When.Stab);
            S(4, "Footwork", Reword);                            S(4, "HardKnock", Reword);
            S(5, "SteadKiller", Reword);                         S(5, "Lancer", Replace, Knack.Edge, When.Mounted | When.Running);
            S(6, "Skewer", Keep);                                S(6, "Guards", Replace, Knack.Gaps, When.Head);
            S(7, "StandardBearer", Keep);                        S(7, "Phalanx", Reword);
            S(8, "HardyFrontline", Keep);                        S(8, "Drills", Keep);
            S(9, "SureFooted", Keep);                            S(9, "UnstoppableForce", Keep);
            S(10, "Counterweight", Reword);                      S(10, "SharpenTheTip", Replace, Knack.CloseReach);
            S(11, "WayOfTheSpear", ReplaceSecond, Knack.GuardSpeed);
            return all;
        }
    }
}
