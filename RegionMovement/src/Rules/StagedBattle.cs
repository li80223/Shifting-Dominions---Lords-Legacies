using System;
using System.Collections.Generic;

namespace RegionMovement
{
    public enum FightStage { Skirmish, Main, Pursuit, Over }

    /// <summary>Same order as BattleSide in the contracts.</summary>
    public enum FightSide { None, Defender, Attacker }

    public enum FightOrder { Hold, Press, Withdraw }

    public enum FightEnd
    {
        None,
        /// <summary>One side left during the skirmish: no pursuit, still in good order.</summary>
        Disengaged,
        /// <summary>Neither wanted the main fight, or both withdrew at once.</summary>
        Standoff,
        /// <summary>One side withdrew from the main fight in order.</summary>
        Withdrew,
        /// <summary>One side broke and ran.</summary>
        Routed,
        Destroyed
    }

    /// <summary>Men on their way to a battle or in it.</summary>
    public sealed class Contingent
    {
        public string PartyId;
        public double Foot, Shooters, Horse;
        /// <summary>Hours after the battle began.</summary>
        public double Arrives;
        public double Men => Foot + Shooters + Horse;
    }

    public sealed class FightForce
    {
        public readonly List<string> Parties = new List<string>();
        public readonly List<Contingent> Coming = new List<Contingent>();
        public double Foot, Shooters, Horse;
        public double Morale = 50;
        /// <summary>Share of the men ready when the battle starts; the rest come up over <see cref="TailHours"/>.</summary>
        public double Ready = 1;
        public double TailHours;
        public FightOrder Order = FightOrder.Hold;
        /// <summary>Whether it goes after a beaten enemy.</summary>
        public bool Pursues = true;
        /// <summary>All who ever joined, for judging losses.</summary>
        public double Joined;
        public double Lost;
        public double Men => Foot + Shooters + Horse;

        public FightForce Add(Contingent c)
        {
            Parties.Add(c.PartyId);
            Foot += c.Foot; Shooters += c.Shooters; Horse += c.Horse; Joined += c.Men;
            return this;
        }
    }

    /// <summary>Who falls in a round. The game or Auto-resolve decides that in play; <see cref="PlainRound"/> stands in for tests.</summary>
    public interface IRoundLosses
    {
        /// <param name="roll">0 to 1; 0.5 = average luck for both.</param>
        void Of(StagedBattle battle, double roll, out double defenderLosses, out double attackerLosses);
    }

    /// <summary>
    /// One battle from first contact to the end of the pursuit (DESIGN.md 2.6). It keeps one id throughout, so that whoever counts battles
    /// counts one. It decides stages, who may leave and who joins; not who falls. Main thread only.
    /// </summary>
    public sealed class StagedBattle
    {
        public readonly string Id;
        public readonly int Block;
        public readonly FightForce Defender, Attacker;
        public readonly EncounterKind Kind;
        public readonly FightSide Surprised;
        public readonly Surprise Surprise;
        public FightStage Stage { get; private set; }
        /// <summary>Rounds fought in all, and in this stage.</summary>
        public int Rounds { get; private set; }
        public int StageRounds { get; private set; }
        /// <summary>Hours since contact, nights without fighting included.</summary>
        public double Hours { get; private set; }
        public FightEnd End { get; private set; }
        /// <summary>Who left, ran or was destroyed; nobody after a standoff.</summary>
        public FightSide Loser { get; private set; }
        /// <summary>The fleeing side has nowhere to go: see <see cref="StageRules.RetreatBlock"/>.</summary>
        public bool Trapped;

        private readonly PlanSettings _s;

        public StagedBattle(string id, int block, FightForce defender, FightForce attacker, EncounterKind kind = EncounterKind.Attack,
                            FightSide surprised = FightSide.None, Surprise surprise = default, PlanSettings s = null)
        {
            _s = s ?? PlanSettings.Current;
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Block = block; Defender = defender; Attacker = attacker; Kind = kind;
            Surprised = surprise.Level == SurpriseLevel.None ? FightSide.None : surprised;
            Surprise = Surprised == FightSide.None ? FieldActions.Effect(SurpriseLevel.None, _s) : surprise;
            if (Surprised != FightSide.None)
            {
                FightForce caught = Of(Surprised);
                caught.Morale = Math.Max(0, caught.Morale - Surprise.MoraleLoss);
                caught.Ready = Math.Min(caught.Ready, Surprise.Ready);
            }
            // An ambush is a full fight from the first moment.
            Stage = _s.SkirmishStage && Surprised == FightSide.None ? FightStage.Skirmish : FightStage.Main;
        }

        public FightForce Of(FightSide side) => side == FightSide.Attacker ? Attacker : side == FightSide.Defender ? Defender : null;

        public static FightSide Other(FightSide side) =>
            side == FightSide.Attacker ? FightSide.Defender : side == FightSide.Defender ? FightSide.Attacker : FightSide.None;

        public FightSide Fleeing => Stage == FightStage.Pursuit ? Loser : FightSide.None;

        public bool StillSurprised(FightSide side) => side != FightSide.None && side == Surprised && Rounds < Surprise.Rounds;

        /// <summary>Share of a side's men that fights in the coming round. The first round is fought with those ready at the start.</summary>
        public double ReadyNow(FightSide side)
        {
            FightForce f = Of(side);
            if (StillSurprised(side)) return f.Ready;
            return Math.Min(1, f.Ready + Math.Max(0, Hours - WaitRounds(side) * _s.RoundHours) / Math.Max(_s.RoundHours, f.TailHours));
        }

        /// <summary>Rounds before more men start to come up: the surprised first have to get over it.</summary>
        private int WaitRounds(FightSide side) => side == Surprised ? Math.Max(0, Surprise.Rounds - 1) : 0;

        /// <summary>
        /// Rounds after the start of the battle until all of a side's men are ready. Up to then the share rises evenly from
        /// <see cref="FightForce.Ready"/>; for the surprised it starts to rise with the last round of surprise.
        /// </summary>
        public double AllReadyRounds(FightSide side)
        {
            FightForce f = Of(side);
            return f.Ready >= 1 ? 0 : WaitRounds(side) + (1 - f.Ready) * Math.Max(1, f.TailHours / _s.RoundHours);
        }

        /// <summary>Whether a side may order a withdrawal now. In the skirmish always; in the main fight only after some rounds; never while surprised.</summary>
        public bool MayWithdraw(FightSide side) =>
            !StillSurprised(side) && (Stage == FightStage.Skirmish || Stage == FightStage.Main && StageRounds >= _s.MainRounds);

        /// <summary>Someone joins. Nobody joins a side that is running, or a battle that is over.</summary>
        public bool Join(FightSide side, Contingent c)
        {
            if (Stage == FightStage.Over || side == FightSide.None || side == Fleeing || c.Men <= 0) return false;
            Of(side).Coming.Add(c);
            return true;
        }

        /// <summary>Plays the next half hour: orders, arrivals, one round of fighting, and what follows from it.</summary>
        public void Step(IRoundLosses losses, double roll, bool night = false)
        {
            if (Stage == FightStage.Over) return;
            Arrive(Defender); Arrive(Attacker);
            Obey();
            if (Stage == FightStage.Over) return;
            if (_s.PauseAtNight && night && Stage != FightStage.Pursuit && !StillSurprised(Surprised)) { Hours += _s.RoundHours; return; }

            losses.Of(this, roll, out double d, out double a);
            double lostD = Lose(Defender, d), lostA = Lose(Attacker, a);
            Defender.Morale = Dice.Clamp(Defender.Morale - _s.MoralePerLoss * (lostD - _s.MoraleWonBack * lostA), 0, 100);
            Attacker.Morale = Dice.Clamp(Attacker.Morale - _s.MoralePerLoss * (lostA - _s.MoraleWonBack * lostD), 0, 100);
            Rounds++; StageRounds++;
            Hours += _s.RoundHours;

            bool noD = Defender.Men < 0.5, noA = Attacker.Men < 0.5;
            if (noD || noA) { Finish(FightEnd.Destroyed, noD && noA ? FightSide.None : noD ? FightSide.Defender : FightSide.Attacker); return; }
            if (Stage == FightStage.Pursuit) { if (StageRounds >= _s.PursuitRounds) Stage = FightStage.Over; return; }
            bool breakD = Defender.Morale <= _s.BreakMorale, breakA = Attacker.Morale <= _s.BreakMorale;
            if (breakD || breakA) Leave(FightEnd.Routed, breakD && (!breakA || Defender.Morale <= Attacker.Morale) ? FightSide.Defender : FightSide.Attacker);
        }

        private void Obey()
        {
            if (Stage == FightStage.Pursuit) { if (!Of(Other(Loser)).Pursues) Stage = FightStage.Over; return; }
            if (Defender.Order == FightOrder.Withdraw && Attacker.Order == FightOrder.Withdraw && MayWithdraw(FightSide.Defender) && MayWithdraw(FightSide.Attacker))
            {
                Finish(FightEnd.Standoff, FightSide.None); // both leave: nobody lost
                return;
            }
            foreach (FightSide side in new[] { FightSide.Defender, FightSide.Attacker })
                if (Of(side).Order == FightOrder.Withdraw && MayWithdraw(side))
                {
                    if (Stage == FightStage.Skirmish) Finish(FightEnd.Disengaged, side); else Leave(FightEnd.Withdrew, side);
                    return;
                }
            if (Stage != FightStage.Skirmish) return;
            if (Defender.Order == FightOrder.Press || Attacker.Order == FightOrder.Press) { Stage = FightStage.Main; StageRounds = 0; }
            else if (StageRounds >= _s.SkirmishRounds) Finish(FightEnd.Standoff, FightSide.None);
        }

        private void Leave(FightEnd end, FightSide loser)
        {
            End = end; Loser = loser; StageRounds = 0;
            Stage = Of(Other(loser)).Pursues ? FightStage.Pursuit : FightStage.Over;
        }

        private void Finish(FightEnd end, FightSide loser)
        {
            // Men destroyed during a pursuit were already beaten.
            End = end; Loser = loser; Stage = FightStage.Over;
        }

        private void Arrive(FightForce f)
        {
            for (int i = f.Coming.Count - 1; i >= 0; i--)
                if (f.Coming[i].Arrives <= Hours + 1e-9) { f.Add(f.Coming[i]); f.Coming.RemoveAt(i); }
        }

        /// <summary>Takes men off, arm by arm in proportion, and returns the share lost of all who joined.</summary>
        private static double Lose(FightForce f, double men)
        {
            double had = f.Men;
            men = Dice.Clamp(men, 0, had);
            if (had <= 0 || men <= 0) return 0;
            double keep = 1 - men / had;
            f.Foot *= keep; f.Shooters *= keep; f.Horse *= keep; f.Lost += men;
            return men / Math.Max(1, f.Joined);
        }
    }

    /// <summary>A stand-in close to the game's pace of losses (men to the power 0.6 per round).</summary>
    public sealed class PlainRound : IRoundLosses
    {
        private readonly PlanSettings _s;
        public PlainRound(PlanSettings s = null) => _s = s ?? PlanSettings.Current;

        public void Of(StagedBattle b, double roll, out double defenderLosses, out double attackerLosses)
        {
            double luck = _s.PlainLuck * (2 * roll - 1);
            defenderLosses = By(b, FightSide.Attacker) * (1 + luck);
            attackerLosses = By(b, FightSide.Defender) * (1 - luck);
        }

        /// <summary>Men felled by one side.</summary>
        private double By(StagedBattle b, FightSide side)
        {
            if (side == b.Fleeing) return 0;
            FightForce f = b.Of(side);
            double men = b.Stage == FightStage.Skirmish ? f.Shooters + f.Horse + f.Foot * _s.SkirmishFoot
                       : b.Stage == FightStage.Pursuit ? f.Horse + (f.Foot + f.Shooters) * _s.PursuitFoot : f.Men;
            double hits = _s.PlainLosses * Math.Pow(men * b.ReadyNow(side), _s.PlainPower);
            if (b.Stage == FightStage.Skirmish) hits *= _s.SkirmishLosses;
            if (b.Stage == FightStage.Pursuit) hits *= _s.PursuitLosses * (b.Trapped ? _s.TrappedLosses : 1);
            return b.StillSurprised(side) ? hits * _s.SurprisedStrikes : hits;
        }
    }

    public static class StageRules
    {
        /// <summary>Share of a party's men ready when a battle starts: a long column or a landing isn't, surprised or not.</summary>
        /// <param name="warnedHours">How long ago it saw this coming.</param>
        public static double ReadyAtStart(FieldParty p, double warnedHours = 0, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            return BigArmyRules.Ready(p.Traits, p.Moving, warnedHours, s) * (p.Disorganised ? s.DisorganisedReady : 1);
        }

        /// <summary>Hours until a party in a neighbouring block can join, or -1 if it can't. One in the same block joins at once.</summary>
        public static double JoinHours(RegionMap map, FieldParty p, int battleBlock, PlanSettings s = null)
        {
            if (p.Block == battleBlock) return 0;
            if (!(s ?? PlanSettings.Current).JoinFromNextBlock) return -1;
            Link l = map.Regions[p.Block]?.LinkTo(battleBlock);
            if (l == null || l.CrossEdge <= 0) return -1;
            return RegionRoute.StepHours(map.Regions[p.Block], map.Regions[battleBlock]) * RegionMap.BaseSpeed / Math.Max(0.5, p.Speed)
                   + BigArmyRules.CrossingDelay(p.Traits, l.CrossEdge, s);
        }

        /// <summary>
        /// The block a beaten side falls back to: no enemies in it, not where the winner came from if there is a choice, friends or
        /// cover preferred. 0 = trapped.
        /// </summary>
        public static int RetreatBlock(RegionMap map, int from, int winnerCameFrom, ICollection<int> enemies, ICollection<int> friends)
        {
            int best = 0;
            double bestScore = double.MinValue;
            foreach (Link l in map.Regions[from].Links)
            {
                Region r = map.Regions[l.To];
                if (l.CrossEdge <= 0 || !r.IsLand || r.SpotFaces.Length == 0 || enemies.Contains(l.To)) continue;
                double score = (friends.Contains(l.To) ? 2 : 0) - (l.To == winnerCameFrom ? 3 : 0) + r.Cover;
                if (score > bestScore) { bestScore = score; best = l.To; }
            }
            return best;
        }

        /// <summary>What an AI side orders, from its odds: own strength against the enemy's, as far as it knows it.</summary>
        /// <param name="helpComing">Friends who will arrive make it worth holding on.</param>
        public static FightOrder Suggest(FightStage stage, double odds, bool helpComing, PlanSettings s = null)
        {
            s = s ?? PlanSettings.Current;
            if (stage == FightStage.Main) return odds < s.AiGiveUp && !helpComing ? FightOrder.Withdraw : FightOrder.Press;
            if (helpComing) return FightOrder.Hold;
            return odds >= s.AiPress ? FightOrder.Press : odds < s.AiWithdraw ? FightOrder.Withdraw : FightOrder.Hold;
        }

        /// <summary>What the beaten side carries away: after a main fight it is disorganised, after a skirmish it isn't.</summary>
        public static bool LeavesDisorganised(StagedBattle b) => b.End == FightEnd.Withdrew || b.End == FightEnd.Routed;
    }

    /// <summary>What other modules may know of a battle. The same fields as BattleSetting in the contracts.</summary>
    public sealed class BattleView
    {
        public string BattleId;
        /// <summary>0 open, 1 forest, 2 crossing, 3 village.</summary>
        public int Ground;
        public FightStage Stage;
        public FightSide Surprised, Fleeing;
        public float Surprise;
        public int SurpriseRounds;
        public float SurpriseMorale, DefenderReady = 1, AttackerReady = 1;
        /// <summary>See <see cref="StagedBattle.AllReadyRounds"/>. Always filled in together with the ready shares.</summary>
        public float DefenderAllReady, AttackerAllReady;

        /// <param name="crossing">The fight is at a ford or bridge.</param>
        public static BattleView Of(StagedBattle b, RegionMap map, bool crossing)
        {
            Region r = map.Regions[b.Block];
            return new BattleView
            {
                BattleId = b.Id, Stage = b.Stage, Surprised = b.Surprised, Fleeing = b.Fleeing,
                Ground = r.Villages.Count > 0 ? 3 : crossing ? 2 : r.ForestShare >= 0.5 ? 1 : 0,
                Surprise = b.Surprise.Level == SurpriseLevel.Full ? 1f : b.Surprise.Level == SurpriseLevel.Half ? 0.5f : 0f,
                SurpriseRounds = b.Surprise.Rounds, SurpriseMorale = (float)b.Surprise.MoraleLoss,
                DefenderReady = (float)b.Defender.Ready, AttackerReady = (float)b.Attacker.Ready,
                DefenderAllReady = (float)b.AllReadyRounds(FightSide.Defender), AttackerAllReady = (float)b.AllReadyRounds(FightSide.Attacker)
            };
        }
    }

    /// <summary>The battles others may ask about, by party. Any thread may read; only the main thread sets.</summary>
    public static class BattleBook
    {
        private static volatile Dictionary<string, BattleView> _byParty = new Dictionary<string, BattleView>();

        public static bool TryGet(string partyId, out BattleView view)
        {
            view = null;
            return partyId != null && PlanSettings.Current.PublishBattles && _byParty.TryGetValue(partyId, out view);
        }

        /// <summary>Sets or updates a battle for everyone in it. One that is over is taken out. Pass a new view each time.</summary>
        public static void Set(StagedBattle b, BattleView view)
        {
            var next = new Dictionary<string, BattleView>();
            foreach (KeyValuePair<string, BattleView> kv in _byParty) if (kv.Value.BattleId != b.Id) next[kv.Key] = kv.Value;
            if (b.Stage != FightStage.Over)
                foreach (FightForce f in new[] { b.Defender, b.Attacker }) foreach (string id in f.Parties) next[id] = view;
            _byParty = next;
        }

        public static void Clear() => _byParty = new Dictionary<string, BattleView>();
    }
}
