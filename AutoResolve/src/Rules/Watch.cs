using System;
using System.Collections.Generic;
using System.Globalization;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>One finished battle as the game fought it, copied into plain data. Nothing here leads back to the game.</summary>
    public sealed class WatchedBattle
    {
        public string Id;
        public BattleType Type;
        /// <summary>As they were at the start.</summary>
        public Side Defender, Attacker;
        public BattlePlan Plan;
        /// <summary>Why it can't be compared; null when it can.</summary>
        public string Skip;
        public Who GameWinner;
        public int DefenderDead, DefenderWounded, AttackerDead, AttackerWounded;
    }

    /// <summary>
    /// Damage's figures for a whole battle, or the game's armour rule for a whole battle, never a mixture. Damage is only asked for a
    /// few new pairs in a tick, and good answers are kept for the session, so later battles between the same troops can use them.
    /// </summary>
    public sealed class BattleFigures
    {
        private readonly Dictionary<(string, string, bool), Blows> _known = new Dictionary<(string, string, bool), Blows>();
        /// <summary>Pairs of battles under way that Damage hasn't answered yet, and how often each was asked.</summary>
        private readonly Queue<(Troop s, Troop v, bool shot, int tries)> _wanted = new Queue<(Troop, Troop, bool, int)>();
        private readonly HashSet<(string, string, bool)> _queued = new HashSet<(string, string, bool)>();
        private int _left;
        public int Wanted => _wanted.Count;

        public void NewTick() => _left = Tuning.WatchPairsPerTick;

        /// <summary>Notes the pairs of a battle that has begun, so that Damage can work on them before it ends.</summary>
        public void Want(Side a, Side b, BattlePlan plan)
        {
            a = Everyone(a, Who.Defender, plan); b = Everyone(b, Who.Attacker, plan);
            if (a.Groups.Count + b.Groups.Count > Tuning.WatchMostGroups) return;
            foreach (var (s, v, shot) in Pairs(a, b)) Note(s, v, shot);
            foreach (var (s, v, shot) in Pairs(b, a)) Note(s, v, shot);
        }

        private void Note(Troop s, Troop v, bool shot)
        {
            var pair = (s.Id, v.Id, shot);
            if (!_known.ContainsKey(pair) && _queued.Add(pair)) _wanted.Enqueue((s, v, shot, 0));
        }

        /// <summary>Asks for the pairs noted, within the tick's limit. One without an answer goes to the back of the row, but not for ever.</summary>
        public void Ask(IBlows damage)
        {
            if (damage == null) return;
            for (int n = _wanted.Count; n > 0 && _left > 0; n--)
            {
                var (s, v, shot, tries) = _wanted.Dequeue();
                if (Known(s, v, shot, damage, out _) || tries + 1 >= Tuning.WatchMostTries) _queued.Remove((s.Id, v.Id, shot));
                else _wanted.Enqueue((s, v, shot, tries + 1));
            }
        }

        private bool Known(Troop s, Troop v, bool shot, IBlows damage, out Blows blows)
        {
            var pair = (s.Id, v.Id, shot);
            if (_known.TryGetValue(pair, out blows)) return true;
            if (_left <= 0) return false;
            _left--;
            try { blows = damage.Of(s, v, shot); } catch (Exception) { blows = default; }
            // No answer isn't remembered: Damage may have it later.
            if (!SafeBlows.Sound(blows)) return false;
            _known[pair] = blows;
            return true;
        }

        /// <summary>Who strikes whom, and how. A troop without that kind of weapon is left out: Damage would never have an answer.</summary>
        private static IEnumerable<(Troop, Troop, bool)> Pairs(Side strikers, Side struck)
        {
            foreach (Group s in strikers.Groups)
                foreach (Group v in struck.Groups)
                {
                    if (s.Troop.HandDamage > 0f) yield return (s.Troop, v.Troop, false);
                    if (s.Troop.ShotDamage > 0f && (s.Troop.Arm == Arm.Shooter || s.Troop.Arm == Arm.HorseShooter)) yield return (s.Troop, v.Troop, true);
                }
        }

        /// <returns>Damage's figures when every pair of this battle is known now; otherwise null, which means the fallback for all of it.</returns>
        /// <param name="plan">Its reinforcements count too: a battle must not change its figures when they arrive.</param>
        public IBlows For(Side a, Side b, IBlows damage, BattlePlan plan = null)
        {
            if (damage == null) return null;
            a = Everyone(a, Who.Defender, plan); b = Everyone(b, Who.Attacker, plan);
            var all = new Dictionary<(string, string, bool), Blows>();
            bool complete = Collect(a, b, damage, all) & Collect(b, a, damage, all);
            return complete ? new Fixed(all) : null;
        }

        private static Side Everyone(Side side, Who who, BattlePlan plan)
        {
            var all = Inputs.Clean(side, who);
            if (plan != null) foreach (Arrival late in plan.Arrivals) if (late != null && late.Who == who) all.Groups.AddRange(Inputs.Clean(late.Men, who).Groups);
            return all;
        }

        private bool Collect(Side strikers, Side struck, IBlows damage, Dictionary<(string, string, bool), Blows> all)
        {
            bool complete = true;
            foreach (var (s, v, shot) in Pairs(strikers, struck))
            {
                if (all.ContainsKey((s.Id, v.Id, shot))) continue;
                if (Known(s, v, shot, damage, out Blows blows)) all[(s.Id, v.Id, shot)] = blows; else complete = false;
            }
            return complete;
        }

        private sealed class Fixed : IBlows
        {
            private readonly Dictionary<(string, string, bool), Blows> _all;
            public Fixed(Dictionary<(string, string, bool), Blows> all) { _all = all; }
            /// <summary>Nothing for a troop without that kind of weapon: our own rule then says that it does no harm.</summary>
            public Blows Of(Troop striker, Troop struck, bool shot) => _all.TryGetValue((striker.Id, struck.Id, shot), out Blows b) ? b : default;
        }
    }

    /// <summary>
    /// Compares finished battles with our rules and writes one line for each. It only reads what it is given and has its own dice.
    /// One for each campaign: nothing of one campaign may reach the next. Game/BattleWatch.cs connects it.
    /// </summary>
    public sealed class Watch
    {
        private readonly Action<string> _log; private readonly IBlows _damage; private readonly BattleFigures _figures = new BattleFigures();
        private readonly Queue<(WatchedBattle, IBlows)> _waiting = new Queue<(WatchedBattle, IBlows)>();
        private int _lines, _thisTick, _number; private bool _failed;

        /// <param name="damage">Null without Damage.</param>
        public Watch(Action<string> log, IBlows damage = null) { _log = log; _damage = damage; }

        /// <summary>Whether another battle would be read.</summary>
        public bool Open => Tuning.WatchBattles && !_failed && _lines <= Tuning.WatchMostBattles;

        /// <summary>Runs a step so that nothing it throws reaches the game. The first error is logged and ends the watching.</summary>
        public void Try(Action step)
        {
            if (!Tuning.WatchBattles || _failed) return;
            try { step(); }
            catch (Exception e)
            {
                _failed = true; _waiting.Clear();
                try { _log("Auto-resolve watch stopped after an error: " + e.GetType().Name + ", " + e.Message); } catch (Exception) { }
            }
        }

        /// <summary>Damage's first answer of a session is slow, so it is asked while the campaign still loads.</summary>
        public void FirstQuestion(Func<Troop> anyone) => Try(() =>
        {
            if (_damage == null) return;
            Troop man = anyone();
            if (man != null) try { _damage.Of(man, man, false); } catch (Exception) { }
        });

        public void NewTick() => Try(() =>
        {
            _thisTick = 0; _figures.NewTick(); _figures.Ask(_damage);
            while (_waiting.Count > 0 && _thisTick < Tuning.WatchBattlesPerTick) { var (b, damage) = _waiting.Dequeue(); Compare(b, damage); }
        });

        /// <returns>The copy, for <see cref="Joined"/> and <see cref="Ended(WatchedBattle, Action{WatchedBattle})"/>; null when nothing was read.</returns>
        public WatchedBattle Started(Func<WatchedBattle> read)
        {
            WatchedBattle b = null;
            if (Open) Try(() => { b = read(); if (b == null) return; b.Id = b.Id ?? "#" + ++_number; Want(b); });
            return b;
        }

        /// <summary>A party that joins a battle under way.</summary>
        public void Joined(WatchedBattle b, Func<Arrival> read)
        {
            if (Open && b != null && b.Type == BattleType.Field) Try(() => { b.Plan = b.Plan ?? new BattlePlan(); b.Plan.Arrivals.Add(read()); Want(b); });
        }

        private void Want(WatchedBattle b) { if (_damage != null && b.Type == BattleType.Field) _figures.Want(b.Defender, b.Attacker, b.Plan); }

        /// <param name="b">Null when its start wasn't seen: it was under way when the campaign was loaded.</param>
        /// <param name="finish">Adds how the game's battle ended.</param>
        public void Ended(WatchedBattle b, Action<WatchedBattle> finish) =>
            Ended(() => { if (b == null) return new WatchedBattle { Id = "?", Skip = "under way before the watch began" }; finish(b); return b; }, _damage);

        /// <param name="read">Copies the battle. Not called when watching is off or the session's limit is reached.</param>
        /// <param name="damage">Null without Damage.</param>
        public void Ended(Func<WatchedBattle> read, IBlows damage)
        {
            if (Open) Try(() =>
            {
                if (_lines == Tuning.WatchMostBattles) { _lines++; _waiting.Clear(); _log("Auto-resolve watch: limit reached, no more battles are logged in this session"); return; }
                WatchedBattle b = read();
                if (b == null) return;
                _lines++;
                string skip = b.Type != BattleType.Field ? "not a field battle" : b.Skip;
                if (skip == null)
                {
                    Side d = Inputs.Clean(b.Defender, Who.Defender), a = Inputs.Clean(b.Attacker, Who.Attacker);
                    int late = 0; if (b.Plan != null) foreach (Arrival x in b.Plan.Arrivals) late += x?.Men?.Groups.Count ?? 0;
                    if (d.Groups.Count == 0 || a.Groups.Count == 0) skip = "a side without soldiers";
                    else if (d.Groups.Count + a.Groups.Count + late > Tuning.WatchMostGroups) skip = "too many kinds of troops";
                    else if (_waiting.Count >= Tuning.WatchMostWaiting) skip = "too many battles at once";
                }
                if (skip != null) _log($"Auto-resolve watch: {(b.Id == "?" ? "Battle" : b.Type.ToString())} {b.Id} skipped, {skip}");
                else if (_thisTick < Tuning.WatchBattlesPerTick) Compare(b, damage);
                else _waiting.Enqueue((b, damage));
            });
        }

        private void Compare(WatchedBattle b, IBlows damage)
        {
            _thisTick++;
            Side d = Inputs.Clean(b.Defender, Who.Defender), a = Inputs.Clean(b.Attacker, Who.Attacker);
            IBlows figures = _figures.For(d, a, damage, b.Plan);
            double defenders = d.Men, attackers = a.Men;
            if (b.Plan != null) foreach (Arrival late in b.Plan.Arrivals) { double men = Inputs.Clean(late?.Men, late?.Who ?? Who.Nobody).Men; if (late?.Who == Who.Defender) defenders += men; else attackers += men; }
            _log(Line(b, defenders, attackers, FieldBattle.Fight(d, a, figures, b.Plan, Seed(b.Id)), figures != null));
        }

        public static string Line(WatchedBattle b, double defenders, double attackers, BattleResult ours, bool damage) => string.Format(CultureInfo.InvariantCulture,
            "Auto-resolve watch: {0} {1}, {2:0} against {3:0}; game: {4} won, dead {5} and {6}, wounded {7} and {8}; ours: {9} won, dead {10:0} and {11:0}, wounded {12:0} and {13:0}, {14:0.0} h; figures: {15}",
            b.Type, b.Id, defenders, attackers, b.GameWinner, b.DefenderDead, b.AttackerDead, b.DefenderWounded, b.AttackerWounded,
            ours.Winner, ours.Killed(Who.Defender), ours.Killed(Who.Attacker), ours.Lost(Who.Defender) - ours.Killed(Who.Defender), ours.Lost(Who.Attacker) - ours.Killed(Who.Attacker), ours.Hours, damage ? "Damage" : "fallback");

        /// <summary>The same on every run, unlike the runtime's own hash of a text.</summary>
        private static int Seed(string id) { int h = 17; foreach (char c in id ?? "") h = unchecked(h * 31 + c); return h; }
    }
}
