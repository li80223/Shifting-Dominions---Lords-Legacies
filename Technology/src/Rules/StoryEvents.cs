using System;
using System.Collections.Generic;

namespace OverhaulTechnology.Rules
{
    public enum PlacePick { BestCraft, WorstCraft, MostRuined, Richest, OfLargestRealm, NotOfLargestRealm }

    public enum EffectKind { LoyaltyPerDay, ProsperityPerDay, OutputShare, Devastate, Rediscover, Learn, Forget }

    /// <summary>What an event does to its place. Never more than that: realms and parties are the campaign manager's.</summary>
    public readonly struct Effect
    {
        public readonly EffectKind Kind;
        public readonly float Amount;
        public readonly int Days;
        /// <summary>Null = all crafts.</summary>
        public readonly CraftField? Field;
        public Effect(EffectKind kind, float amount, int days = 0, CraftField? field = null) { Kind = kind; Amount = amount; Days = days; Field = field; }
    }

    public enum RequestKind { NewPower, FewerPowers, Raiders, Claimant }

    /// <summary>Something only the campaign manager may do. It decides whether and when; without it nothing happens.</summary>
    public readonly struct StoryRequest
    {
        public readonly RequestKind Kind;
        public readonly string Place, Reason;
        public StoryRequest(RequestKind kind, string place, string reason) { Kind = kind; Place = place; Reason = reason; }
    }

    /// <summary>One answer the player can give, when the place is theirs. The first one costs nothing and is what AI owners do.</summary>
    public sealed class StoryChoice
    {
        public readonly string Text;
        public readonly int Gold;
        public readonly IReadOnlyList<Effect> Effects;
        public StoryChoice(string text, int gold, params Effect[] effects) { Text = text; Gold = gold; Effects = effects; }
    }

    public sealed class StoryEvent
    {
        public string Id, Title, Text;
        public Branch Branch;
        /// <summary>Days after the branch was chosen.</summary>
        public int After;
        public PlacePick Where;
        /// <summary>Null = always.</summary>
        public Func<WorldMeasure, bool> When;
        public IReadOnlyList<StoryChoice> Choices;
        public RequestKind? Asks;
        /// <summary>The story needs this place for so many days: the campaign manager should leave it alone.</summary>
        public int ProtectDays;
    }

    /// <summary>What the story has to know about a town or castle.</summary>
    public sealed class StoryPlace
    {
        public SettlementState State;
        public string Realm;
        public float Prosperity;
    }

    public sealed class Told
    {
        public StoryEvent Event;
        public string Place;
        public StoryRequest? Request;
    }

    /// <summary>
    /// Tells the written events of the present branch, one at a time, in their order. Nothing here is random:
    /// the same world gets the same story.
    /// </summary>
    public sealed class StoryTeller
    {
        private readonly HashSet<string> _done = new HashSet<string>();
        private readonly Dictionary<string, int> _protected = new Dictionary<string, int>();
        private int _today;

        public int BranchDay { get; private set; }
        public int LastDay { get; private set; } = -Tuning.StoryPause;
        public IEnumerable<string> Done => _done;
        public IEnumerable<KeyValuePair<string, int>> Protected => _protected;

        public StoryTeller() { }
        public StoryTeller(int branchDay, int lastDay) { BranchDay = branchDay; LastDay = lastDay; }
        public void Remember(string eventId) => _done.Add(eventId);
        public void Protect(string place, int untilDay) => _protected[place] = untilDay;
        public bool Protects(string place) => place != null && _protected.TryGetValue(place, out int until) && _today < until;

        /// <summary>Call when a review has chosen a branch, also when it is the same one as before: told events aren't told again.</summary>
        public void BranchChosen(int day) { BranchDay = day; }

        /// <summary>The event due today, or null. It counts as told; Apply carries it out.</summary>
        public Told Day(int day, Branch branch, WorldMeasure world, IReadOnlyList<StoryPlace> places)
        {
            _today = day;
            if (day - LastDay < Tuning.StoryPause || places.Count == 0) return null;
            foreach (StoryEvent e in StoryBook.All)
            {
                if (e.Branch != branch || _done.Contains(e.Id) || day < BranchDay + e.After) continue;
                if (e.When != null && !e.When(world)) continue;
                string place = Pick(e.Where, places);
                if (place == null) continue;
                _done.Add(e.Id);
                LastDay = day;
                if (e.ProtectDays > 0) _protected[place] = day + e.ProtectDays;
                return new Told { Event = e, Place = place, Request = e.Asks.HasValue ? new StoryRequest(e.Asks.Value, place, e.Title) : (StoryRequest?)null };
            }
            return null;
        }

        /// <summary>The gold is taken by whoever calls this.</summary>
        public static void Apply(Told told, int choice, SettlementState place, Pressures pressures)
        {
            IReadOnlyList<StoryChoice> all = told.Event.Choices;
            foreach (Effect e in all[choice >= 0 && choice < all.Count ? choice : 0].Effects)
                switch (e.Kind)
                {
                    case EffectKind.LoyaltyPerDay: pressures.Change(place.Id, Pressures.Loyalty, e.Amount, e.Days, told.Event.Title); break;
                    case EffectKind.ProsperityPerDay: pressures.Change(place.Id, Pressures.Prosperity, e.Amount, e.Days, told.Event.Title); break;
                    case EffectKind.OutputShare: pressures.Change(place.Id, Pressures.Output, e.Amount, e.Days, told.Event.Title); break;
                    case EffectKind.Devastate: place.Devastate(e.Amount); break;
                    default:
                        for (int i = 0; i < SettlementState.Fields; i++)
                        {
                            var field = (CraftField)i;
                            if (e.Field.HasValue && e.Field.Value != field) continue;
                            if (e.Kind == EffectKind.Rediscover) place.Rediscover(field, e.Amount);
                            else if (e.Kind == EffectKind.Learn) place.Learn(field, e.Amount);
                            else place.Forget(field, e.Amount);
                        }
                        break;
                }
        }

        /// <summary>The realm holding the most places; ties go to the first name, so that the answer is always the same.</summary>
        public static string LargestRealm(IReadOnlyList<StoryPlace> places, out float share)
        {
            var count = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (StoryPlace p in places) if (p.Realm != null) count[p.Realm] = count.TryGetValue(p.Realm, out int n) ? n + 1 : 1;
            string best = null;
            foreach (KeyValuePair<string, int> one in count) if (best == null || one.Value > count[best]) best = one.Key;
            share = best == null ? 0f : count[best] / (float)places.Count;
            return best;
        }

        /// <summary>The state of the map as the story sees it, from towns and castles.</summary>
        public static WorldMeasure Measure(IReadOnlyList<StoryPlace> places)
        {
            if (places.Count == 0) return default;
            LargestRealm(places, out float share);
            float ruins = 0f, craft = 0f, origin = 0f;
            foreach (StoryPlace p in places) { ruins += p.State.Devastation; craft += p.State.Craft; origin += p.State.Origin; }
            return new WorldMeasure(share, ruins / places.Count, origin > 0f ? Math.Max(0f, 1f - craft / origin) : 0f);
        }

        private string Pick(PlacePick pick, IReadOnlyList<StoryPlace> places)
        {
            string largest = LargestRealm(places, out _);
            StoryPlace best = null;
            float bestScore = 0f;
            foreach (StoryPlace p in places)
            {
                if (Protects(p.State.Id)) continue; // already in the middle of a story
                if (pick == PlacePick.OfLargestRealm && p.Realm != largest || pick == PlacePick.NotOfLargestRealm && p.Realm == largest) continue;
                float score = pick == PlacePick.WorstCraft ? -p.State.Craft : pick == PlacePick.MostRuined ? p.State.Devastation
                    : pick == PlacePick.BestCraft ? p.State.Craft : p.Prosperity;
                if (best == null || score > bestScore || score == bestScore && string.CompareOrdinal(p.State.Id, best.State.Id) < 0) { best = p; bestScore = score; }
            }
            return best?.State.Id;
        }
    }

    /// <summary>The written events. Ids are saved: never rename one. Texts are first drafts.</summary>
    public static class StoryBook
    {
        private static Effect Loyalty(float a, int days) => new Effect(EffectKind.LoyaltyPerDay, a, days);
        private static Effect Wealth(float a, int days) => new Effect(EffectKind.ProsperityPerDay, a, days);
        private static Effect Output(float a, int days) => new Effect(EffectKind.OutputShare, a, days);
        private static Effect Ruin(float a) => new Effect(EffectKind.Devastate, a);
        private static Effect Regain(float a, CraftField? f = null) => new Effect(EffectKind.Rediscover, a, 0, f);
        private static Effect Learn(float a, CraftField? f = null) => new Effect(EffectKind.Learn, a, 0, f);
        private static Effect Forget(float a, CraftField? f = null) => new Effect(EffectKind.Forget, a, 0, f);
        private static StoryChoice Do(string text, params Effect[] effects) => new StoryChoice(text, 0, effects);
        private static StoryChoice Pay(int gold, string text, params Effect[] effects) => new StoryChoice(text, gold, effects);

        public static readonly StoryEvent[] All =
        {
            // Contest: strong realms arm against each other
            new StoryEvent { Id = "contest_arsenal", Branch = Branch.Contest, After = 20, Where = PlacePick.OfLargestRealm, Title = "The arsenal",
                Text = "The realm wants swords, and wants them now. The smiths work through the night, and little else gets made.",
                Choices = new[] { Do("Let them work.", Learn(0.2f, CraftField.Smithing), Wealth(-1f, 60)), Pay(5000, "Pay for more hands.", Learn(0.4f, CraftField.Smithing)) } },
            new StoryEvent { Id = "contest_tolls", Branch = Branch.Contest, After = 70, Where = PlacePick.Richest, Title = "War tolls",
                Text = "Every lord on the road takes his share, and the merchants begin to look for other towns.",
                Choices = new[] { Do("The war must be paid for.", Wealth(-2f, 60)), Pay(3000, "Pay the merchants' tolls.", Wealth(1f, 60)) } },
            new StoryEvent { Id = "contest_poached", Branch = Branch.Contest, After = 130, Where = PlacePick.BestCraft, Title = "The stolen master",
                Text = "A rival has offered the best armourer in town a house and a title. The cart was gone by morning.",
                Choices = new[] { Do("Let the traitor go.", Forget(0.4f, CraftField.Armour)), Pay(8000, "Offer more.", Loyalty(0.2f, 30)) } },
            new StoryEvent { Id = "contest_levies", Branch = Branch.Contest, After = 200, Where = PlacePick.NotOfLargestRealm, Title = "One levy too many",
                Text = "The third call to arms this year. The fields stand unploughed, and people have started to talk.",
                Choices = new[] { Do("The levy stands.", Loyalty(-1f, 40), Output(-0.2f, 60)), Pay(4000, "Hire men instead.", Loyalty(0.5f, 40)) } },
            new StoryEvent { Id = "contest_claimant", Branch = Branch.Contest, After = 300, Where = PlacePick.NotOfLargestRealm, Title = "A forgotten heir",
                Text = "Someone in the market swears to be the last of an old line, and has papers to show for it.", Asks = RequestKind.Claimant, ProtectDays = 60,
                When = w => w.LargestShare >= 0.25f, Choices = new[] { Do("Listen, and wait.", Loyalty(-0.5f, 40)) } },

            // Dark age: what is lost, and what can be saved
            new StoryEvent { Id = "dark_guild", Branch = Branch.DarkAge, After = 15, Where = PlacePick.WorstCraft, Title = "The last guild closes",
                Text = "Three old men lock the guild house and hand the key to the watch. Nobody has asked for an apprenticeship in years.",
                Choices = new[] { Do("Take the key.", Forget(0.5f)), Pay(10000, "Pay for ten apprentices.", Learn(0.2f)) } },
            new StoryEvent { Id = "dark_winter", Branch = Branch.DarkAge, After = 60, Where = PlacePick.MostRuined, Title = "The hungry winter",
                Text = "The granary burned with the rest of the town. People boil leather and sell their looms for bread.",
                Choices = new[] { Do("Pray for spring.", Wealth(-3f, 40), Output(-0.3f, 60)), Pay(6000, "Buy grain abroad.", Loyalty(1f, 30)) } },
            new StoryEvent { Id = "dark_master", Branch = Branch.DarkAge, After = 120, Where = PlacePick.BestCraft, Title = "The last master", ProtectDays = 168,
                Text = "There is one smith left who still knows the old way to harden a plate, and who fears it will die in this forge.",
                Choices = new[] { Do("Let the master find a pupil.", Regain(0.3f, CraftField.Armour)), Pay(15000, "Build a school around the forge.", Regain(1f, CraftField.Armour), Regain(1f, CraftField.Smithing)) } },
            new StoryEvent { Id = "dark_raiders", Branch = Branch.DarkAge, After = 190, Where = PlacePick.MostRuined, Title = "Smoke on the horizon",
                Text = "Riders without a banner have been seen three valleys away. They know that the walls here have a gap.", Asks = RequestKind.Raiders,
                When = w => w.Devastation >= 0.10f, Choices = new[] { Do("Bar the gates.", Loyalty(-0.5f, 30)), Pay(5000, "Close the gap.", Learn(0.2f, CraftField.Building)) } },
            new StoryEvent { Id = "dark_embers", Branch = Branch.DarkAge, After = 330, Where = PlacePick.WorstCraft, Title = "Embers",
                Text = "In a cellar under the ruins someone has found the old guild's pattern books, damp but whole.",
                Choices = new[] { Do("Have them copied.", Regain(0.7f)), Pay(8000, "Bring in teachers to read them.", Regain(0.7f), Learn(0.4f)) } },

            // Unification: order, at a price
            new StoryEvent { Id = "union_workshops", Branch = Branch.Unification, After = 20, Where = PlacePick.OfLargestRealm, Title = "The great workshops",
                Text = "By order of the crown the great workshops open again. Masters from every province are told to come, and to teach.",
                Choices = new[] { Do("Let them teach.", Regain(0.5f), Wealth(1f, 84)), Pay(10000, "Add a hall for armourers.", Regain(0.5f), Regain(0.5f, CraftField.Armour)) } },
            new StoryEvent { Id = "union_roads", Branch = Branch.Unification, After = 80, Where = PlacePick.Richest, Title = "One coin, one road",
                Text = "For the first time in a generation a cart crosses the land and pays a single toll.",
                Choices = new[] { Do("Good.", Wealth(2f, 84), Output(0.1f, 84)) }, Asks = RequestKind.FewerPowers },
            new StoryEvent { Id = "union_governor", Branch = Branch.Unification, After = 160, Where = PlacePick.WorstCraft, Title = "The crown's governor",
                Text = "The new governor speaks no word of the town's language, and has doubled the tax on hearths.",
                Choices = new[] { Do("The crown must be obeyed.", Loyalty(-1f, 60)), Pay(5000, "Buy the governor's patience.", Loyalty(0.3f, 60)) } },
            new StoryEvent { Id = "union_revolt", Branch = Branch.Unification, After = 280, Where = PlacePick.OfLargestRealm, Title = "Old banners",
                Text = "Somebody has hung the old province's banner from the bell tower. It took the watch a day to dare take it down.", Asks = RequestKind.NewPower,
                When = w => w.LargestShare >= 0.55f, Choices = new[] { Do("Find out who.", Loyalty(-1f, 40)) } },

            // Breakup: every province for itself
            new StoryEvent { Id = "breakup_tolls", Branch = Branch.Breakup, After = 20, Where = PlacePick.Richest, Title = "A gate at every bridge",
                Text = "There are eleven borders now between here and the sea, and a toll at each.",
                Choices = new[] { Do("Raise our own.", Wealth(-2f, 84)), Pay(5000, "Buy free passage.", Wealth(0.5f, 84)) } },
            new StoryEvent { Id = "breakup_lord", Branch = Branch.Breakup, After = 80, Where = PlacePick.OfLargestRealm, Title = "A lord of our own", Asks = RequestKind.NewPower,
                Text = "The elders have asked, politely and with armed men at the door, why the town should have a master who lives so far away.",
                Choices = new[] { Do("Hear them out.", Loyalty(-1f, 40)), Pay(6000, "Give gifts to the elders.", Loyalty(0.5f, 40)) } },
            new StoryEvent { Id = "breakup_secrets", Branch = Branch.Breakup, After = 160, Where = PlacePick.BestCraft, Title = "Guild secrets",
                Text = "The guild no longer lets strangers into its halls. What is known here stays here.",
                Choices = new[] { Do("Wise of them.", Learn(0.3f), Wealth(-1f, 60)) } },
            new StoryEvent { Id = "breakup_mills", Branch = Branch.Breakup, After = 260, Where = PlacePick.WorstCraft, Title = "Nobody's mill",
                Text = "Two lords claim the dam, and neither repairs it. This spring it gave way.",
                Choices = new[] { Do("Let them argue.", Ruin(0.15f), Output(-0.2f, 60)), Pay(4000, "Repair it yourself.", Learn(0.2f, CraftField.Building)) } }
        };
    }
}
