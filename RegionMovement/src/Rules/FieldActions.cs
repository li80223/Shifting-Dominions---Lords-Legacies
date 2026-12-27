using System;

namespace RegionMovement
{
    public enum SurpriseLevel { None, Half, Full }

    /// <summary>What being surprised does to the target. Passed on to whoever fights the battle.</summary>
    public struct Surprise
    {
        public SurpriseLevel Level;
        public int Rounds;
        public double MoraleLoss;
        /// <summary>Share of the target's men ready to fight when it starts.</summary>
        public double Ready;
    }

    /// <summary>How a fight came about.</summary>
    public enum EncounterKind
    {
        /// <summary>They ran into each other.</summary>
        Meeting,
        /// <summary>One side chose it and the other saw it coming, or could have.</summary>
        Attack,
        Ambush,
        /// <summary>The target was trying to get away.</summary>
        Pursuit
    }

    public struct AttackPlan
    {
        /// <summary>Hours until contact: 0 in the same block, else the crossing into the target's.</summary>
        public double Hours;
        /// <summary>The target sees it coming before contact, so it has that long to leave, form up or call for help.</summary>
        public bool Warned;
    }

    public struct HarassResult
    {
        public int Raiders, TargetLosses, RaiderLosses;
        /// <summary>The target's speed while this goes on: 1 = not slowed.</summary>
        public double TargetSpeed;
        public double MoraleLoss;
        /// <summary>The raiders were caught and must fight the target's guards.</summary>
        public bool Pinned;
    }

    public enum FieldAction { None, Ambush, Attack, Harass }

    /// <summary>
    /// Ambush, attack and harass: when they are allowed and what they do. The caller checks war, battles, settlements and the sea,
    /// as <see cref="InteractAction"/> does. No game types, no state, safe on worker threads.
    /// </summary>
    public static class FieldActions
    {
        // ---- Ambush ----

        /// <summary>
        /// The actor knows of a target that doesn't know of it, in the same block, with cover. A target still a block away can be
        /// waited for: ask again when it arrives.
        /// </summary>
        public static bool CanAmbush(RegionMap map, FieldParty actor, FieldParty target, bool night, out string reason, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            reason = null;
            if (actor.Block != target.Block) reason = "not in your block";
            else if (actor.Disorganised) reason = "your men are disorganised";
            else if (!actor.Sees(map, target, night)) reason = "you haven't found them";
            else if (target.Sees(map, actor, night)) reason = "they have seen you";
            else if (map.Regions[actor.Block].Cover < (target.Disorganised ? s.AmbushCoverDisorganised : s.AmbushCover) - 1e-6) reason = "not enough cover here";
            else if (s.AmbushNeedsHiding && (actor.Traits.Stance != PartyStance.Hiding || actor.HoursInBlock < s.AmbushSetHours)) reason = "your men aren't lying in wait";
            return reason == null;
        }

        /// <summary>Chance that the target is fully surprised.</summary>
        public static double SurpriseChance(RegionMap map, FieldParty actor, FieldParty target, bool night, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            Region r = map.Regions[actor.Block];
            double hidden = ScoutingRules.Stealth(actor.Traits, r.Cover, ScoutingRules.HomeShare(r, actor.Traits.Culture))
                            / Math.Max(0.01, ScoutingRules.Detection(target.Traits, 0, target.HoursInBlock, night));
            double chance = s.AmbushBase + s.AmbushHidden * Dice.Clamp(hidden - 1, 0, 1) - StanceRules.Alert(target.Traits.Stance, s);
            if (actor.Traits.Stance == PartyStance.Hiding) chance += s.AmbushPrepared * Dice.Clamp(actor.HoursInBlock / s.AmbushPreparedHours, 0, 1);
            if (target.Disorganised) chance += s.AmbushDisorganised;
            return Dice.Clamp(chance, 0.05, 0.95);
        }

        public static Surprise Ambush(RegionMap map, FieldParty actor, FieldParty target, bool night, double roll, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            double full = SurpriseChance(map, actor, target, night, s);
            if (s.AmbushWithoutDice) return Effect(full >= 0.5 ? SurpriseLevel.Full : full >= 0.25 ? SurpriseLevel.Half : SurpriseLevel.None, s);
            return Effect(roll < full ? SurpriseLevel.Full : roll < full + (1 - full) * s.AmbushHalf ? SurpriseLevel.Half : SurpriseLevel.None, s);
        }

        public static Surprise Effect(SurpriseLevel level, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (level == SurpriseLevel.Full) return new Surprise { Level = level, Rounds = s.FullSurpriseRounds, MoraleLoss = s.FullSurpriseMorale, Ready = s.FullSurpriseReady };
            if (level == SurpriseLevel.Half) return new Surprise { Level = level, Rounds = s.HalfSurpriseRounds, MoraleLoss = s.HalfSurpriseMorale, Ready = s.HalfSurpriseReady };
            return new Surprise { Ready = 1 };
        }

        // ---- Attack ----

        /// <summary>
        /// In the same block, or from the next one with a screen that reaches the target. As in play today, a weaker target
        /// that has seen the attacker slips away unless the attacker is fast enough.
        /// </summary>
        public static bool CanAttack(RegionMap map, FieldParty actor, FieldParty target, bool night, out string reason, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            reason = null;
            int apart = ScoutingRules.BlocksApart(map, actor.Block, target.Block);
            int reach = actor.Traits.Stance == PartyStance.Screening && actor.Traits.Scouts > 0 ? s.ScreeningAttackReach : 0;
            if (actor.Traits.Stance == PartyStance.Camped) reason = "you are camped";
            else if (apart < 0 || apart > reach) reason = apart == 1 ? "only a screening party can attack the next block" : "out of reach";
            else if (apart > 0 && RegionRouteStep(map, actor.Block, target.Block) == null) reason = "no way there on foot";
            else if (!actor.Sees(map, target, night)) reason = "you haven't found them";
            else if (!CanPin(map, actor, target, night)) reason = "they slip away";
            return reason == null;
        }

        /// <summary>The rule of <see cref="PartyStates.CanCatch"/>, on snapshots.</summary>
        public static bool CanPin(RegionMap map, FieldParty chaser, FieldParty quarry, bool night) =>
            ScoutingRules.CanCatch(chaser.Speed, chaser.Men, quarry.Speed, quarry.Men) || quarry.Power >= chaser.Power || !quarry.Sees(map, chaser, night);

        public static AttackPlan PlanAttack(RegionMap map, FieldParty actor, FieldParty target, bool night)
        {
            var plan = new AttackPlan { Warned = target.Sees(map, actor, night) };
            if (actor.Block != target.Block)
                plan.Hours = RegionRoute.StepHours(map.Regions[actor.Block], map.Regions[target.Block]) * RegionMap.BaseSpeed / Math.Max(0.5, actor.Speed);
            return plan;
        }

        private static Link RegionRouteStep(RegionMap map, int from, int to)
        {
            Link l = map.Regions[from]?.LinkTo(to);
            return l != null && l.CrossEdge > 0 ? l : null;
        }

        /// <summary>What to call a fight, once it is known who had seen whom beforehand.</summary>
        public static EncounterKind Label(SurpriseLevel surprise, bool attackerSaw, bool targetSaw, bool targetLeaving)
        {
            if (surprise != SurpriseLevel.None) return EncounterKind.Ambush;
            if (attackerSaw && targetSaw && targetLeaving) return EncounterKind.Pursuit;
            return attackerSaw ? EncounterKind.Attack : EncounterKind.Meeting;
        }

        // ---- Harass ----

        /// <summary>Men a party could send to harass.</summary>
        public static int Raiders(PartyTraits t, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return (int)Math.Min(t.Men * s.HarassMaxShare, Math.Max(t.Scouts, t.Mounted / 2));
        }

        public static bool CanHarass(RegionMap map, FieldParty actor, FieldParty target, bool night, out string reason, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            reason = null;
            int apart = ScoutingRules.BlocksApart(map, actor.Block, target.Block);
            int reach = actor.Traits.Stance == PartyStance.Screening ? s.HarassReach : 0;
            if (actor.Traits.Stance == PartyStance.Camped) reason = "you are camped";
            else if (actor.Disorganised) reason = "your men are disorganised";
            else if (apart < 0 || apart > reach) reason = apart == 1 ? "only a screening party can harass the next block" : "out of reach";
            else if (apart > 0 && RegionRouteStep(map, actor.Block, target.Block) == null) reason = "no way there on foot";
            else if (Raiders(actor.Traits, s) < s.HarassMinRaiders) reason = "too few scouts or horsemen";
            else if (!actor.Sees(map, target, night)) reason = "you haven't found them";
            return reason == null;
        }

        /// <summary>
        /// One spell of harassing: raiders pick off a few men, slow the target and wear its nerves, and never bring on a battle
        /// unless they are pinned. Good guards (scouts and horsemen) turn it around.
        /// </summary>
        /// <param name="driveOff">The target halts and goes after them.</param>
        public static HarassResult Harass(FieldParty actor, FieldParty target, double hours, bool driveOff, double rollTarget, double rollRaiders, double rollPinned, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            PartyTraits a = actor.Traits, t = target.Traits;
            double raiders = Raiders(a, s);
            if (raiders <= 0 || t.Men <= 0) return new HarassResult { TargetSpeed = 1 };
            double guards = (t.Scouts * ScoutingRules.StanceFactor(t.Stance) + t.Mounted * s.HarassHorseGuards) * (driveOff ? s.HarassDriveOff : 1);
            double free = raiders / (raiders + guards), work = Math.Sqrt(raiders) * hours;
            // On foot raiders are easily ridden down.
            double riding = Dice.Clamp((a.Mounted + a.SpareMounts) / raiders, 0, 1);
            double chased = Dice.Clamp((t.Mounted + t.SpareMounts) / Math.Max(1, guards), 0, 1);
            double pinRate = s.HarassPinned * (1 - free) * (1 + chased * (1 - riding) * 2);
            return new HarassResult
            {
                Raiders = (int)raiders,
                TargetLosses = Math.Min(t.Men, Dice.Whole(s.HarassHurt * work * free, rollTarget)),
                RaiderLosses = Math.Min((int)raiders, Dice.Whole(s.HarassRisk * work * (1 - free), rollRaiders)),
                TargetSpeed = driveOff ? 0 : 1 - s.HarassSlow * free * Math.Min(1, raiders / (t.Men * s.HarassFullShare)),
                MoraleLoss = s.HarassMorale * free * hours,
                Pinned = rollPinned < 1 - Math.Exp(-pinRate * hours)
            };
        }

        // ---- The AI's pick ----

        /// <summary>Ambush if it can, attack if it is clearly stronger, else harass if it has the men and the legs for it.</summary>
        /// <param name="aggressiveness">1 = normal; higher accepts worse odds.</param>
        public static FieldAction Choose(RegionMap map, FieldParty actor, FieldParty target, bool night, double aggressiveness = 1, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (aggressiveness <= 0) return FieldAction.None;
            double odds = actor.Power / Math.Max(1, target.Power) * aggressiveness;
            if (odds >= s.AiAmbushStrength && CanAmbush(map, actor, target, night, out _, s)) return FieldAction.Ambush;
            if (odds >= s.AiAttackStrength && CanAttack(map, actor, target, night, out _, s)) return FieldAction.Attack;
            if (odds >= s.AiHarassStrength && actor.Speed > target.Speed && CanHarass(map, actor, target, night, out _, s)) return FieldAction.Harass;
            return FieldAction.None;
        }
    }
}
