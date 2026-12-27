using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulUnits
{
    public enum Role { None, Captain, Scout, Surgeon, Quartermaster, Engineer, Trader, Fighter, Archer, Rogue }

    /// <summary>Someone who could be hired, as far as a search cares.</summary>
    public sealed class Candidate
    {
        public string Id;
        public int Price;
        public double Days;
        /// <summary>Best skill per role, 0 to 300. The game side fills it, asking the game which skills there are.</summary>
        public readonly Dictionary<Role, int> Skills = new Dictionary<Role, int>();
    }

    public static class FollowerSearch
    {
        /// <summary>What someone is best at; None when they are good at nothing yet. Rare trades win a tie against fighting.</summary>
        public static Role BestAs(IEnumerable<KeyValuePair<Role, int>> skills)
        {
            KeyValuePair<Role, int> best = skills.Where(s => s.Key != Role.None).OrderByDescending(s => s.Value).ThenBy(s => s.Key).FirstOrDefault();
            return best.Value >= UnitRules.RoleSkill ? best.Key : Role.None;
        }

        /// <summary>
        /// Those worth asking, best first. With a role: by skill in it, less for those far away. Without: nearest first.
        /// purse: leave out who costs more; negative = show all.
        /// </summary>
        public static List<Candidate> Find(IEnumerable<Candidate> all, Role role, int purse)
        {
            IEnumerable<Candidate> fit = all.Where(c => purse < 0 || c.Price <= purse);
            if (role == Role.None) return fit.OrderBy(c => c.Days).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
            return fit.Where(c => Skill(c, role) >= UnitRules.RoleSkill)
                .OrderByDescending(c => Skill(c, role) / (1 + Math.Max(0, c.Days) / UnitRules.SearchHalfDays)).ThenBy(c => c.Price).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        }

        private static int Skill(Candidate c, Role role) => c.Skills.TryGetValue(role, out int s) ? s : 0;
    }

    [Flags]
    public enum Moment { None = 0, Victory = 1, Defeat = 2, Village = 4, Town = 8, Road = 16, Prisoners = 32 }

    /// <summary>What a choice in an event costs and brings. The game side carries it out.</summary>
    public sealed class EventChoice
    {
        public string Text;
        public int Gold, Men;
        /// <summary>Somebody joins, best in this role.</summary>
        public Role Joins;
        /// <summary>How they feel about the leader from the start, and how the place or their old lord does.</summary>
        public int Loyalty, OthersMind;
    }

    public sealed class FollowerEvent
    {
        public string Id, Text;
        /// <summary>When it can happen; any of these is enough.</summary>
        public Moment When;
        public int MostTier = 6;
        public EventChoice[] Choices;
    }

    /// <summary>Chance meetings that can bring a follower. A table to add to; one a day at most is picked.</summary>
    public static class FollowerEvents
    {
        private static EventChoice No(string text, int mind = 0) => new EventChoice { Text = text, OthersMind = mind };

        public static readonly FollowerEvent[] All =
        {
            new FollowerEvent { Id = "deserter", When = Moment.Road | Moment.Village, Text = "A deserter asks for shelter. Men are looking for him.", Choices = new[] {
                new EventChoice { Text = "Take him in", Joins = Role.Fighter, Loyalty = 10, OthersMind = -5 }, new EventChoice { Text = "Pay off his pursuers", Gold = 300, Joins = Role.Fighter, Loyalty = 25 }, No("Hand him over", 5) } },
            new FollowerEvent { Id = "captive", When = Moment.Victory | Moment.Prisoners, Text = "A captive you freed offers you their sword.", Choices = new[] {
                new EventChoice { Text = "Accept", Joins = Role.Fighter, Loyalty = 20 }, No("Send them home with thanks", 5) } },
            new FollowerEvent { Id = "villager", When = Moment.Village, MostTier = 3, Text = "A villager's child wants to see the world.", Choices = new[] {
                new EventChoice { Text = "Take them along", Joins = Role.Scout, Loyalty = 15, OthersMind = -2 }, new EventChoice { Text = "Take them, and leave something for the parents", Gold = 150, Joins = Role.Scout, Loyalty = 25, OthersMind = 5 }, No("They are needed here", 2) } },
            new FollowerEvent { Id = "surgeon", When = Moment.Defeat | Moment.Town, Text = "A surgeon out of favour offers to look after your wounded.", Choices = new[] {
                new EventChoice { Text = "Hire them", Gold = 400, Joins = Role.Surgeon, Loyalty = 10 }, No("Not now") } },
            new FollowerEvent { Id = "gambler", When = Moment.Town, Text = "Someone quick with their fingers owes money to the wrong people.", Choices = new[] {
                new EventChoice { Text = "Pay the debt", Gold = 500, Joins = Role.Rogue, Loyalty = 15 }, No("Walk on") } },
            new FollowerEvent { Id = "old_soldier", When = Moment.Victory | Moment.Town, Text = "An old sergeant has heard how you fight and wants one more campaign, with a few friends.", Choices = new[] {
                new EventChoice { Text = "Welcome them all", Gold = 250, Men = 4, Joins = Role.Captain, Loyalty = 15 }, new EventChoice { Text = "Only the sergeant", Joins = Role.Captain, Loyalty = 5 }, No("Let them rest") } },
            new FollowerEvent { Id = "builder", When = Moment.Town | Moment.Road, Text = "A builder without work follows the army's road.", Choices = new[] {
                new EventChoice { Text = "Take them on", Gold = 200, Joins = Role.Engineer, Loyalty = 10 }, No("No walls to build here") } },
        };
    }

    public enum FavourKind
    {
        /// <summary>Win battles.</summary>
        Prove,
        /// <summary>Defeat men of one culture or band.</summary>
        Avenge,
        /// <summary>Bring goods to where they are.</summary>
        Bring,
        /// <summary>Pay what they owe, more than hiring, but for a firm friend.</summary>
        Debt,
        /// <summary>Visit a settlement with a message.</summary>
        Message
    }

    public enum FavourState { Open, Done, Failed }

    /// <summary>A favour that wins someone over instead of a price.</summary>
    public sealed class Favour
    {
        public string Hero, Target = "";
        public FavourKind Kind;
        public int Needed, Got;
        public double Until;
        public FavourState State;
        /// <summary>How they feel about the leader when won over like this.</summary>
        public int Loyalty => 15 + (Kind == FavourKind.Avenge || Kind == FavourKind.Debt ? 10 : 0);
    }

    /// <summary>Which events have happened and which favours are open. Main thread only.</summary>
    public sealed class FollowerBook
    {
        private readonly SortedDictionary<string, double> _last = new SortedDictionary<string, double>(StringComparer.Ordinal);
        private readonly List<Favour> _favours = new List<Favour>();

        public IReadOnlyList<Favour> Favours => _favours;

        /// <summary>
        /// The event of the day, or null. Call it once a day with everything that applied since yesterday, and with two lucks from 0 to 1.
        /// room: followers there is still room for; without any, nobody asks.
        /// </summary>
        public FollowerEvent Today(Moment now, int clanTier, int room, double day, double luckAny, double luckWhich)
        {
            if (room <= 0 || (_last.Count > 0 && day - _last.Values.Max() < UnitRules.EventRest)) return null;
            List<FollowerEvent> can = FollowerEvents.All.Where(e => (e.When & now) != 0 && clanTier <= e.MostTier
                && (!_last.TryGetValue(e.Id, out double last) || day - last >= UnitRules.SameEventRest)).ToList();
            bool moment = (now & (Moment.Victory | Moment.Defeat | Moment.Prisoners)) != 0;
            if (can.Count == 0 || luckAny >= UnitRules.EventChance(clanTier, moment)) return null;
            FollowerEvent e2 = can[Math.Min(can.Count - 1, (int)(luckWhich * can.Count))];
            _last[e2.Id] = day;
            return e2;
        }

        /// <summary>The favour someone would ask, always the same one: from who they are, not from chance at the moment of asking.</summary>
        public static Favour Ask(string campaign, string hero, int price, string enemy, string goods, string place, double day)
        {
            var kinds = new List<FavourKind> { FavourKind.Prove, FavourKind.Debt };
            if (!string.IsNullOrEmpty(enemy)) kinds.Add(FavourKind.Avenge);
            if (!string.IsNullOrEmpty(goods)) kinds.Add(FavourKind.Bring);
            if (!string.IsNullOrEmpty(place)) kinds.Add(FavourKind.Message);
            kinds.Sort();
            FavourKind k = kinds[(int)(Luck.Of(campaign, 0, "favour " + hero) * kinds.Count)];
            return new Favour
            {
                Hero = hero, Kind = k, Until = day + UnitRules.FavourDays,
                Target = k == FavourKind.Avenge ? enemy : k == FavourKind.Bring ? goods : k == FavourKind.Message ? place : "",
                Needed = k == FavourKind.Prove ? 2 : k == FavourKind.Avenge ? 20 : k == FavourKind.Bring ? 5 : k == FavourKind.Debt ? Math.Max(100, price * 3 / 2) : 1
            };
        }

        /// <summary>False when too many are open, or one of theirs is.</summary>
        public bool Take(Favour f)
        {
            if (_favours.Count >= UnitRules.FavoursAtOnce || _favours.Any(x => x.Hero == f.Hero)) return false;
            _favours.Add(f);
            return true;
        }

        /// <summary>Something happened that may count. target: who was beaten, what was brought, where. Returns the favours this finished; they are closed.</summary>
        public List<Favour> Count(FavourKind kind, string target, int amount, double day)
        {
            foreach (Favour f in _favours.Where(f => f.Kind == kind && (f.Target.Length == 0 || f.Target == target) && day <= f.Until && amount > 0))
            {
                f.Got = (int)Math.Min(f.Needed, (long)f.Got + amount);
                if (f.Got == f.Needed) f.State = FavourState.Done;
            }
            return Close(FavourState.Done);
        }

        /// <summary>Favours that ran out, or whose asker is no longer free; they are closed.</summary>
        public List<Favour> Lapsed(double day, Func<string, bool> stillFree)
        {
            foreach (Favour f in _favours.Where(f => day > f.Until || !stillFree(f.Hero))) f.State = FavourState.Failed;
            return Close(FavourState.Failed);
        }

        private List<Favour> Close(FavourState state)
        {
            List<Favour> over = _favours.Where(f => f.State == state).ToList();
            _favours.RemoveAll(f => f.State == state);
            return over;
        }

        public List<string> Write()
        {
            string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            return _last.Select(e => string.Join("\t", "E", e.Key, N(e.Value)))
                .Concat(_favours.Select(f => string.Join("\t", "Q", f.Hero, (int)f.Kind, f.Target, f.Needed, f.Got, N(f.Until)))).ToList();
        }

        /// <summary>Replaces everything. Returns how many lines could not be read.</summary>
        public int Read(IEnumerable<string> lines)
        {
            _last.Clear(); _favours.Clear();
            int bad = 0;
            foreach (string line in lines ?? new string[0])
            {
                string[] f = (line ?? "").Split('\t');
                double day = 0;
                bool D(string t) => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out day) && !double.IsNaN(day);
                if (f[0] == "E" && f.Length >= 3 && D(f[2])) _last[f[1]] = day;
                else if (f[0] == "Q" && f.Length >= 7 && D(f[6]) && int.TryParse(f[2], out int kind) && Enum.IsDefined(typeof(FavourKind), kind)
                    && int.TryParse(f[4], out int needed) && int.TryParse(f[5], out int got) && needed > got && got >= 0)
                    _favours.Add(new Favour { Hero = f[1], Kind = (FavourKind)kind, Target = f[3], Needed = needed, Got = got, Until = day });
                else bad++;
            }
            return bad;
        }
    }
}
