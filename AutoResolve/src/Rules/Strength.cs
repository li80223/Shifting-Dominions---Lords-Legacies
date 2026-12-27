using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>
    /// How strong a force is, by the rules that fight the battles, so that AI lords and the campaign manager judge as battles turn out.
    /// Three answers, from quick to exact: a number per party, the odds between two sides, and <see cref="FieldBattle.Fight"/> itself.
    /// </summary>
    public static class Strength
    {
        /// <summary>
        /// What one such man is worth: 1 = as good as the reference men are against each other. Only a number to compare parties by,
        /// as the game's own is. Work it out once per troop and training, and keep it.
        /// </summary>
        /// <param name="reference">A few usual troops, real ones, so that Damage can answer for them.</param>
        public static double PerMan(Troop troop, float training, IReadOnlyList<Troop> reference, IBlows blows)
        {
            if (troop == null || reference == null || reference.Count == 0) return 1;
            blows = blows as SafeBlows ?? new SafeBlows(blows);
            double sum = 0; int n = 0;
            foreach (Troop other in reference)
            {
                if (other == null) continue;
                Side us = One(Who.Defender, troop, training), them = One(Who.Attacker, other, Inputs.UsualTraining(other));
                sum += Math.Log(Ratio(us, them, blows, Ground.Open)); n++;
            }
            return n == 0 ? 1 : Math.Pow(Math.Exp(sum / n), Tuning.StrengthPower);
        }

        /// <summary>A party's strength: its healthy men by what each is worth, less at low morale, more under a good leader.</summary>
        public static double OfParty(Side party, Func<Troop, float, double> perMan)
        {
            Side side = Inputs.Clean(party, Who.Defender); double sum = 0;
            foreach (Group g in side.Groups) { double worth = perMan(g.Troop, g.Training); sum += g.Men * (worth >= 0 && !double.IsInfinity(worth) ? worth : 1); }
            return sum * Math.Sqrt(side.Advantage) * BattleRules.Courage(side.Morale);
        }

        /// <summary>The defender's chance to win, 0 to 1, without fighting the battle.</summary>
        public static double Chance(Side defender, Side attacker, IBlows blows = null, Ground ground = Ground.Open)
        {
            Side d = Inputs.Clean(defender, Who.Defender), a = Inputs.Clean(attacker, Who.Attacker);
            if (d.Men <= 0 || a.Men <= 0) return d.Men > 0 ? 1 : a.Men > 0 ? 0 : 0.5;
            double r = Math.Pow(Ratio(d, a, blows as SafeBlows ?? new SafeBlows(blows), ground), Tuning.OddsPower);
            return double.IsInfinity(r) ? 1 : r / (1 + r);
        }

        /// <summary>
        /// How many times stronger the first side is: which side loses its men, and its heart, faster in a round of the main fight.
        /// The men are taken to be worn already, since a fresh line hardly loses anyone at first. A square root, because a side twice
        /// as strong both strikes twice as hard and lasts twice as long.
        /// </summary>
        public static double Ratio(Side d, Side a, IBlows blows, Ground ground)
        {
            var at = new Situation { Ground = ground };
            Side dWorn = Worn(d), aWorn = Worn(a);
            Exchange onA = BattleRules.Strike(dWorn, aWorn, at, blows), onD = BattleRules.Strike(aWorn, dWorn, at, blows);
            double lostA = Lost(onA, a) / Holds(a) + 1e-6, lostD = Lost(onD, d) / Holds(d) + 1e-6;
            return Math.Sqrt(lostA / lostD);
        }

        private static double Lost(Exchange e, Side side) { double n = 0; for (int g = 0; g < side.Groups.Count; g++) n += e.LossesOf(g); return n / side.Men; }

        private static double Holds(Side side)
        {
            double n = 0; foreach (Group g in side.Groups) n += g.Men * FieldBattle.BreaksAt(g.Training, side.Morale, false);
            // A side gives up as a whole too, sooner the less heart it starts with.
            return Math.Max(0.02, Math.Min(n / side.Men, (side.Morale - Tuning.BreakMorale) / Tuning.LossPain));
        }

        private static Side Worn(Side side)
        {
            var even = new double[Tuning.WoundLevels]; for (int i = 0; i < even.Length; i++) even[i] = 1.0 / even.Length;
            var worn = new Side { Who = side.Who, Morale = side.Morale, Advantage = side.Advantage };
            foreach (Group g in side.Groups) worn.Groups.Add(new Group { Id = g.Id, PartyId = g.PartyId, Troop = g.Troop, Men = g.Men, Training = g.Training, Wounds = even });
            return worn;
        }

        private static Side One(Who who, Troop troop, float training)
        {
            var side = new Side { Who = who };
            side.Groups.Add(new Group { Id = troop.Id, PartyId = "", Troop = troop, Men = 50, Training = training });
            return side;
        }
    }
}
