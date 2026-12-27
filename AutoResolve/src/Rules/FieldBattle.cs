using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>Men who join later, from a region nearby.</summary>
    public sealed class Arrival { public Who Who; public int Round; public Side Men; }

    /// <summary>How a battle comes about: what Map would tell us. The defaults are an ordinary battle, as without Map.</summary>
    public sealed class BattlePlan
    {
        public Ground Ground = Ground.Open;
        /// <summary>Who was caught unprepared, for how many rounds, and the morale he loses at once, in the game's points of 0 to 100. As they stand, nothing.</summary>
        public Who Surprised = Who.Nobody;
        public int SurpriseRounds;
        public float MoraleLoss;
        /// <summary>Share of each side's men ready at the start, above 0. Doesn't need a surprise.</summary>
        public float DefenderReady = 1f, AttackerReady = 1f;
        /// <summary>Rounds from the start until everyone on that side is ready; null when not known.</summary>
        public float? DefenderAllReady, AttackerAllReady;
        /// <summary>Rounds already fought, when this is a later stage of a battle. Surprise counts from its start.</summary>
        public int RoundsBefore;
        /// <summary>Who is fleeing already: then there is only a pursuit.</summary>
        public Who Fleeing = Who.Nobody;
        public int SkirmishRounds = Tuning.SkirmishRounds;
        /// <summary>Whether a side may go away after the skirmish instead of fighting on.</summary>
        public bool DefenderMayLeave, AttackerMayLeave;
        /// <summary>How well anyone can shoot: less in rain, wind or the dark.</summary>
        public float Shooting = 1f;
        /// <summary>For a surprise that is known without a setting from Map. Never for a plan that Map's setting has filled: its numbers stand alone.</summary>
        public BattlePlan Caught(Who who)
        {
            Surprised = who; SurpriseRounds = Tuning.PlainSurpriseRounds; SkirmishRounds = 0;
            if (who == Who.Defender) DefenderReady = Tuning.PlainSurpriseReady; else if (who == Who.Attacker) AttackerReady = Tuning.PlainSurpriseReady;
            return this;
        }
        public readonly List<Arrival> Arrivals = new List<Arrival>();
        /// <summary>A siege, raid or sea battle; null for a battle in the field.</summary>
        public ISpecialBattle Special;
    }

    /// <summary>What makes a siege or a sea battle different. Holds the state of one battle, so use a new one each time.</summary>
    public interface ISpecialBattle
    {
        /// <summary>Before each round: sets the ground, the stage and each side's terms.</summary>
        void Prepare(Situation at, Side defender, Side attacker);
        /// <summary>After each round: the share of each side's men that the place itself took, such as those of a sunken ship.</summary>
        void After(Situation at, Side defender, Side attacker, out double defenderLost, out double attackerLost);
        /// <summary>Whether this side can run. If not, it fights to the end.</summary>
        bool CanRun(Who who);
        /// <summary>Rounds in which those who give up are pursued.</summary>
        int Pursuit { get; }
    }

    public enum Ending { Nothing, WipedOut, GaveUp, LeftAfterSkirmish, TimeRanOut }

    public sealed class GroupResult
    {
        public string Id, PartyId, TroopId;
        public Who Who;
        /// <summary>Before = Killed + KnockedOut + Wounded + Standing. Ran: of those standing, men whose unit broke.</summary>
        public double Before, Killed, KnockedOut, Wounded, Standing, Ran;
        public double Lost => Killed + KnockedOut + Wounded;
    }

    public sealed class BattleResult
    {
        public Who Winner;
        public Ending Ending;
        /// <summary>All rounds, and those of them that were skirmish and pursuit.</summary>
        public int Rounds, Skirmish, Pursuit;
        public float Hours => Rounds * Tuning.HoursPerRound;
        public float DefenderMorale, AttackerMorale;
        public readonly List<GroupResult> Groups = new List<GroupResult>();

        public double Before(Who who) => Sum(who, g => g.Before);
        public double Lost(Who who) => Sum(who, g => g.Lost);
        public double Killed(Who who) => Sum(who, g => g.Killed);
        public double KnockedOut(Who who) => Sum(who, g => g.KnockedOut);
        public double LostShare(Who who) { double n = Before(who); return n > 0 ? Lost(who) / n : 0; }
        private double Sum(Who who, Func<GroupResult, double> of) { double n = 0; foreach (GroupResult g in Groups) if (g.Who == who) n += of(g); return n; }
    }

    /// <summary>Our own dice, so that a seed gives the same battle on every runtime.</summary>
    public sealed class Dice
    {
        private ulong _state;
        public Dice(int seed) { _state = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 1); }

        public double Next()
        {
            ulong z = _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL); z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            return ((z ^ (z >> 31)) >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>How many of so many men, each with this chance.</summary>
        public int Of(int men, double chance)
        {
            if (men <= 0 || !(chance > 0)) return 0;
            if (chance >= 1) return men;
            int n = 0;
            for (int i = 0; i < men; i++) if (Next() < chance) n++;
            return n;
        }
    }

    /// <summary>
    /// A battle from the first arrow to the end of the pursuit, for forecasts, for AI lords and for tests. In the game the same rounds
    /// are answered one by one through <see cref="HitPlan"/>, and the game decides when a side gives up.
    /// </summary>
    public static class FieldBattle
    {
        private sealed class Band
        {
            public Group Group; public GroupResult Result; public bool Ran;
            public double Survives;
        }

        private sealed class Army
        {
            public Side Side; public double Start, Lost;
            public readonly List<Band> Bands = new List<Band>();
            public double LostShare => Start > 0 ? Lost / Start : 0;
            public double Fighting { get { double n = 0; foreach (Band b in Bands) if (!b.Ran) n += b.Group.Men; return n; } }
        }

        /// <param name="blows">Damage's answers, or null for the game's own armour rule.</param>
        /// <param name="plan">Null for an ordinary battle.</param>
        /// <param name="seed">Null for the average battle, in fractions of men. With a seed, whole men and luck; the same seed gives the same battle.</param>
        public static BattleResult Fight(Side defender, Side attacker, IBlows blows = null, BattlePlan plan = null, int? seed = null)
        {
            plan = Inputs.Clean(plan);
            var safe = blows as SafeBlows ?? new SafeBlows(blows);
            Dice dice = seed.HasValue ? new Dice(seed.Value) : null;
            var result = new BattleResult();
            Army d = Muster(Inputs.Clean(defender, Who.Defender), result, dice != null), a = Muster(Inputs.Clean(attacker, Who.Attacker), result, dice != null);
            var arrivals = new List<Arrival>(plan.Arrivals);
            int skirmish = plan.Special != null ? 0 : plan.SkirmishRounds, pursuit = 0, round = 0;
            Who fleeing = plan.Fleeing;
            if (fleeing != Who.Nobody) { pursuit = Tuning.PursuitRounds; result.Ending = Ending.GaveUp; }
            if (plan.Surprised != Who.Nobody) { Side s = plan.Surprised == Who.Defender ? d.Side : a.Side; s.Morale = Math.Max(0f, s.Morale - plan.MoraleLoss); }
            int most = Tuning.LongestHours > 0f ? Math.Min(Tuning.MostRounds, Math.Max(1, (int)(Tuning.LongestHours / Tuning.HoursPerRound))) : Tuning.MostRounds;
            for (; round < most; round++)
            {
                for (int i = arrivals.Count - 1; i >= 0; i--)
                    if (arrivals[i].Round <= round) { Join(arrivals[i].Who == Who.Defender ? d : a, Inputs.Clean(arrivals[i].Men, arrivals[i].Who), result, dice != null); arrivals.RemoveAt(i); }
                if (Over(d, a, arrivals, fleeing, dice != null ? 0 : 0.5, result)) break;
                if (fleeing != Who.Nobody && pursuit-- <= 0) break;

                if (round == skirmish && round > 0 && fleeing == Who.Nobody && (plan.DefenderMayLeave || plan.AttackerMayLeave))
                {
                    double chance = Strength.Chance(d.Side, a.Side, safe, plan.Ground);
                    if (plan.AttackerMayLeave && 1 - chance < Tuning.LeaveBelow) fleeing = Who.Attacker;
                    else if (plan.DefenderMayLeave && chance < Tuning.LeaveBelow) fleeing = Who.Defender;
                    if (fleeing != Who.Nobody) { pursuit = Tuning.LeavingRounds; result.Ending = Ending.LeftAfterSkirmish; if (pursuit-- <= 0) break; }
                }

                var at = new Situation { Ground = plan.Ground, Surprised = plan.Surprised, SurpriseRounds = plan.SurpriseRounds, Round = round + plan.RoundsBefore,
                    DefenderReady = BattleRules.ReadyIn(round + plan.RoundsBefore, plan.DefenderReady, plan.Surprised == Who.Defender, plan.SurpriseRounds, plan.DefenderAllReady),
                    AttackerReady = BattleRules.ReadyIn(round + plan.RoundsBefore, plan.AttackerReady, plan.Surprised == Who.Attacker, plan.SurpriseRounds, plan.AttackerAllReady),
                    Fleeing = fleeing };
                at.Stage = fleeing != Who.Nobody ? Stage.Pursuit : round < skirmish ? Stage.Skirmish : Stage.Main;
                at.Charge = at.Stage == Stage.Main && round < skirmish + Tuning.ChargeRounds && plan.RoundsBefore == 0;
                plan.Special?.Prepare(at, d.Side, a.Side);
                at.Defender.Shots *= plan.Shooting; at.Attacker.Shots *= plan.Shooting;
                if (at.Stage == Stage.Skirmish) result.Skirmish++;
                if (at.Stage == Stage.Pursuit) result.Pursuit++;

                Exchange onA = BattleRules.Strike(d.Side, a.Side, at, safe), onD = BattleRules.Strike(a.Side, d.Side, at, safe);
                double lostD = 0, lostA = 0;
                plan.Special?.After(at, d.Side, a.Side, out lostD, out lostA);
                double fellD = TakeOff(d, onD, lostD, dice), fellA = TakeOff(a, onA, lostA, dice);
                if (fleeing != Who.Nobody) continue;

                Waver(d, a, fellD, fellA, plan.Special?.CanRun(Who.Defender) ?? true); Waver(a, d, fellA, fellD, plan.Special?.CanRun(Who.Attacker) ?? true);
                if (round + 1 < Tuning.LeastRounds) continue;
                bool dOut = d.Side.Morale <= Tuning.BreakMorale && (plan.Special?.CanRun(Who.Defender) ?? true), aOut = a.Side.Morale <= Tuning.BreakMorale && (plan.Special?.CanRun(Who.Attacker) ?? true);
                // Both at once: the one with less heart left goes.
                if (dOut && aOut) { dOut = d.Side.Morale < a.Side.Morale; aOut = !dOut; }
                if (dOut || aOut)
                {
                    fleeing = dOut ? Who.Defender : Who.Attacker; result.Ending = Ending.GaveUp; pursuit = plan.Special?.Pursuit ?? Tuning.PursuitRounds;
                    Rejoin(dOut ? d : a);
                }
            }
            result.Rounds = round;
            if (fleeing != Who.Nobody) result.Winner = fleeing == Who.Defender ? Who.Attacker : Who.Defender;
            else if (round >= most) result.Ending = Ending.TimeRanOut;
            result.DefenderMorale = d.Side.Morale; result.AttackerMorale = a.Side.Morale;
            foreach (Army army in new[] { d, a }) foreach (Band b in army.Bands) { b.Result.Standing = b.Group.Men; b.Result.Ran = b.Ran ? b.Group.Men : 0; }
            return result;
        }

        private static Army Muster(Side men, BattleResult result, bool whole)
        {
            var army = new Army { Side = new Side { Who = men.Who, Morale = men.Morale, Advantage = men.Advantage, Surgeon = men.Surgeon } };
            Join(army, men, result, whole);
            return army;
        }

        /// <summary>Newcomers bring their own morale, by their numbers. The dead and beaten don't come back into the average.</summary>
        private static void Join(Army army, Side men, BattleResult result, bool whole)
        {
            double had = army.Side.Men, come = men.Men;
            if (come <= 0) return;
            army.Side.Morale = (float)((army.Side.Morale * had + men.Morale * come) / (had + come));
            foreach (Group g in men.Groups)
            {
                if (whole) g.Men = Math.Round(g.Men);
                if (g.Men <= 0) continue;
                var line = new GroupResult { Id = g.Id, PartyId = g.PartyId, TroopId = g.Troop.Id, Who = men.Who, Before = g.Men };
                result.Groups.Add(line); army.Side.Groups.Add(g); army.Start += g.Men;
                army.Bands.Add(new Band { Group = g, Result = line, Survives = Survives(g.Troop, men.Surgeon) });
            }
        }

        /// <summary>The chance that a man felled by an edge or a point lives, by the game's own rule. For blunt blows and knock-outs it is 1.</summary>
        public static double Survives(Troop troop, float surgeon) => 1 - 1 / (1 + Tuning.SurvivalPerLevel * (1 + 5 * Math.Max(0, troop.Tier)) + surgeon);

        /// <returns>The share of the army that fell this round.</returns>
        private static double TakeOff(Army army, Exchange e, double swallowed, Dice dice)
        {
            double fell = 0; int g = 0;
            foreach (Group group in army.Side.Groups)
            {
                Band band = null; foreach (Band b in army.Bands) if (b.Group == group) { band = b; break; }
                double losses = e.LossesOf(g), spared = losses > 0 ? e.SparedOf(g) / losses : 0; group.Wounds = e.Wounds[g++];
                double gone = Math.Max(0, Math.Min(1, swallowed)), men = group.Men, lost, out_, killed, drowned;
                if (dice == null)
                {
                    lost = Math.Min(men, losses); drowned = (men - lost) * gone;
                    out_ = lost * spared; killed = (lost - out_) * (1 - band.Survives);
                }
                else
                {
                    lost = dice.Of((int)men, losses / men); drowned = dice.Of((int)(men - lost), gone);
                    out_ = dice.Of((int)lost, spared); killed = dice.Of((int)(lost - out_), 1 - band.Survives);
                }
                band.Result.KnockedOut += out_; band.Result.Killed += killed + drowned; band.Result.Wounded += lost - out_ - killed;
                group.Men = men - lost - drowned; fell += lost + drowned;
            }
            army.Side.Groups.RemoveAll(x => x.Men <= 0);
            army.Lost += fell;
            return army.Start > 0 ? fell / army.Start : 0;
        }

        /// <summary>Units that lost too many run; the side loses heart over the fallen and the runaways, and gains it from the enemy's fallen.</summary>
        private static void Waver(Army army, Army enemy, double fell, double enemyFell, bool canRun)
        {
            double ran = 0;
            foreach (Band b in army.Bands)
            {
                if (!canRun || b.Ran || b.Group.Men <= 0) continue;
                if (1 - b.Group.Men / b.Result.Before < BreaksAt(b.Group.Training, army.Side.Morale, army.LostShare < enemy.LostShare)) continue;
                b.Ran = true; ran += b.Group.Men; army.Side.Groups.Remove(b.Group);
            }
            double morale = army.Side.Morale - Tuning.LossPain * fell - Tuning.PanicPain * ran / Math.Max(1, army.Start) + Tuning.KillGain * enemyFell;
            army.Side.Morale = (float)Math.Max(0, Math.Min(100, morale));
        }

        /// <summary>The share of its men a unit loses before it runs.</summary>
        public static double BreaksAt(float training, float morale, bool winning) => Math.Max(0.1, Math.Min(0.95,
            Tuning.UnitBreaks + Tuning.UnitBreaksTrained * training + Tuning.UnitBreaksMorale * (morale - 50f) / 50f + (winning ? Tuning.WinningHolds : 0f)));

        /// <summary>When the whole side runs, those who ran before are caught up with too.</summary>
        private static void Rejoin(Army army) { foreach (Band b in army.Bands) if (b.Ran && b.Group.Men > 0) { b.Ran = false; army.Side.Groups.Add(b.Group); } }

        private static bool Over(Army d, Army a, List<Arrival> arrivals, Who fleeing, double nobody, BattleResult result)
        {
            bool dGone = d.Fighting <= nobody, aGone = a.Fighting <= nobody;
            if (!dGone && !aGone) return false;
            foreach (Arrival x in arrivals) if (fleeing == Who.Nobody && (x.Who == Who.Defender && dGone && !aGone || x.Who == Who.Attacker && aGone && !dGone) && x.Round - result.Skirmish < Tuning.MostRounds) return false;
            if (fleeing != Who.Nobody) return true;
            result.Winner = dGone && aGone ? Who.Nobody : dGone ? Who.Attacker : Who.Defender;
            Army loser = dGone ? d : a; bool ran = false; foreach (Band b in loser.Bands) ran |= b.Ran && b.Group.Men > nobody;
            result.Ending = d.Start <= 0 || a.Start <= 0 ? Ending.Nothing : ran ? Ending.GaveUp : Ending.WipedOut;
            return true;
        }
    }
}
