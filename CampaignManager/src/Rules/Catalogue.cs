using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>Something that could happen now, with everything needed to judge and to carry it out.</summary>
    public sealed class Idea
    {
        public Tool Tool;
        public Plan Plan;
        public string Place, Against, For, Leader, Partner, PeaceWith;
        /// <summary>What in the world leads to it. Only true things.</summary>
        public List<string> Causes = new List<string>();
        public string Sign, Price;
        /// <summary>How strong the causes are, and how much it would help, 0 to 1.</summary>
        public float CauseWeight, Help;
        public int Men, NewMen;
        public float Severity, Cost;
        /// <summary>Why it can't be, or null.</summary>
        public string Refused;
        public float Weight;
        public string Verdict;

        public string Cause => string.Join(", and ", Causes);
        public string What => $"{Names.Of(Tool, Plan)}{(Place != null ? " at " + Place : "")}{(Against != null ? " against " + Against : "")}{(For != null ? " for " + For : "")}";
    }

    public static class Names
    {
        public static string Of(Tool tool, Plan plan)
        {
            switch (plan)
            {
                case Plan.FoundKingdom: return "a new kingdom";
                case Plan.RestoreKingdom: return "the return of a fallen kingdom";
                case Plan.OwnLevies: return "a last levy";
                case Plan.AllyAid: return "help from a neighbour";
                case Plan.Truce: return "a truce";
            }
            switch (tool)
            {
                case Tool.RebelKingdom: return "a rebel kingdom";
                case Tool.SaviourArmy: return "a rescue";
                case Tool.CampSickness: return "camp sickness";
                case Tool.Epidemic: return "an epidemic";
                case Tool.Raiders: return "raiders";
                case Tool.RealmHelp: return "help for a dying kingdom";
                default: return "unrest";
            }
        }
    }

    /// <summary>
    /// The tools: for each, what must be true, what causes it, whom it hits or helps, its signs, size and cost.
    /// Pauses, budget and the switch are not here but in <see cref="Pacing"/>.
    /// Each tool returns at least one idea, refused if need be, so the log can always say why nothing came of it.
    /// </summary>
    public static class Catalogue
    {
        /// <param name="menAllowance">Men that may still be added this season.</param>
        public static List<Idea> Ideas(Snapshot now, Diagnosis wrong, int menAllowance)
        {
            var ideas = new List<Idea>();
            ideas.AddRange(Unrest(now, wrong));
            ideas.AddRange(Kingdoms(now, wrong, menAllowance));
            ideas.AddRange(DyingRealms(now, wrong, menAllowance));
            ideas.Add(Saviour(now, wrong, menAllowance));
            ideas.Add(CampSickness(now, wrong));
            ideas.AddRange(Epidemics(now, wrong));
            ideas.AddRange(Raiders(now, wrong));
            foreach (Idea idea in ideas.Where(i => i.Refused == null)) idea.Refused = StorySays(idea, now.Story);
            return ideas;
        }

        /// <summary>Whether what led to an event is still so, now that its sign has been seen.</summary>
        public static bool StillTrue(SteeringEvent e, Snapshot now, Diagnosis wrong, int menAllowance, out string whyNot)
        {
            List<Idea> same = Ideas(now, wrong, menAllowance)
                .Where(i => i.Tool == e.Tool && i.Plan == e.Plan && (e.Tool == Tool.SaviourArmy || e.Tool == Tool.CampSickness || i.Place == e.Place)).ToList();
            whyNot = same.Count == 0 ? "what led to it is gone" : same.All(i => i.Refused != null) ? same[0].Refused : null;
            return whyNot == null;
        }

        private static string StorySays(Idea idea, StoryView story)
        {
            if (story.Forbidden.Contains(idea.Tool)) return "the story rules it out";
            if (idea.Against != null && story.Protected.Contains(idea.Against)) return "the story still needs " + idea.Against;
            if (idea.Place != null && idea.For == null && story.Protected.Contains(idea.Place)) return "the story still needs " + idea.Place;
            return null;
        }

        private static Idea No(Tool tool, string why, string place = null, Plan plan = Plan.None) =>
            new Idea { Tool = tool, Plan = plan, Place = place, Refused = why };

        private static float Clamp(float x) => Math.Max(0, Math.Min(1, x));

        // ---- The small push that comes before anything new is made ----

        private static IEnumerable<Idea> Unrest(Snapshot now, Diagnosis wrong)
        {
            string largest = wrong.Now?.Largest;
            if (wrong.State == WorldState.Open && !wrong.Snowball) return new[] { No(Tool.Unrest, "no realm is too large") };
            List<Place> conquered = now.Of(largest).Where(p => p.IsTown && p.Culture != now.Realm(largest)?.Culture
                && p.HeldDays >= Tuning.UnrestFrom && p.HeldDays <= Tuning.UnrestUntil).ToList();
            if (conquered.Count == 0) return new[] { No(Tool.Unrest, $"{largest} rules no freshly conquered foreign town") };
            return conquered.Select(p => new Idea
            {
                Tool = Tool.Unrest, Place = p.Id, Against = largest, Cost = Tuning.UnrestCost,
                Causes = { $"{largest} took {p.Id} {(int)p.HeldDays} days ago", "its people are not of the ruler's culture" },
                Sign = $"People in {p.Id} speak openly against their new lords.",
                CauseWeight = Clamp(1.3f - p.Loyalty / 100), Help = Tuning.UnrestHelp * wrong.Concern, Severity = wrong.Concern,
                Refused = p.Loyalty <= Tuning.AlreadyRising ? "the town is close to rising by itself" : null
            });
        }

        // ---- Kingdoms out of rebellions ----

        private static IEnumerable<Idea> Kingdoms(Snapshot now, Diagnosis wrong, int allowance)
        {
            List<Realm> rebels = now.Realms.Where(r => r.FromRebellion).ToList();
            if (rebels.Count == 0) return new[] { No(Tool.RebelKingdom, "nobody has risen") };
            return rebels.Select(r => Kingdom(r, now, wrong, allowance));
        }

        private static Idea Kingdom(Realm rebel, Snapshot now, Diagnosis wrong, int allowance)
        {
            Place seat = now.Of(rebel.Id).OrderByDescending(p => p.IsTown).ThenByDescending(p => p.Garrison).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
            if (seat == null) return No(Tool.RebelKingdom, $"{rebel.Id} holds no land, and a kingdom without land is dissolved");
            if (rebel.DaysSinceRising < Tuning.RebelsAccepted) return No(Tool.RebelKingdom, "the rebels have not held out long enough", seat.Id);

            FallenRealm old = now.Fallen.FirstOrDefault(f => f.Culture == rebel.Culture && f.Heir != null);
            Place partner = now.Places.Where(p => p.Owner != rebel.Id && p.Culture == rebel.Culture && p.Owner != null
                    && (now.Realm(p.Owner)?.FromRebellion == true || p.Loyalty <= Tuning.ReadyToRise && now.Realm(p.Owner)?.Culture != p.Culture))
                .OrderBy(p => p.Loyalty).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
            Plan plan = old != null ? Plan.RestoreKingdom : Plan.FoundKingdom;
            if (wrong.Concern <= 0) return No(Tool.RebelKingdom, "there are powers enough, so the rebels become an ordinary clan", seat.Id, plan);
            if (old == null && partner == null) return No(Tool.RebelKingdom, "no second town of the same people would join", seat.Id, plan);

            List<Realm> kingdoms = now.Realms.Where(r => !r.FromRebellion).ToList();
            float average = kingdoms.Count == 0 ? 0 : kingdoms.Average(r => r.Strength);
            int wanted = (int)Math.Max(Tuning.NewKingdomLeast, average * Tuning.NewKingdomStrength);
            int men = Math.Max(0, Math.Min(wanted - (int)rebel.Strength, allowance));
            // It inherits every war of its founder. One enemy less gives it a chance: the weakest, who has least to gain.
            string peace = rebel.Enemies.Count < 2 ? null
                : rebel.Enemies.OrderBy(e => now.Realm(e)?.Strength ?? 0).ThenBy(e => e, StringComparer.Ordinal).First();
            var idea = new Idea
            {
                Tool = Tool.RebelKingdom, Plan = plan, Place = seat.Id, Leader = old?.Heir ?? rebel.Leader, Partner = partner?.Id, PeaceWith = peace,
                For = rebel.Id, Against = partner != null && now.Realm(partner.Owner)?.FromRebellion == false ? partner.Owner : null,
                Causes = { $"{seat.Id} rose and has held out for {(int)rebel.DaysSinceRising} days" },
                Sign = partner != null ? $"Envoys ride between {seat.Id} and {partner.Id}." : $"In {seat.Id} the banner of {old.Id} has been seen again.",
                Men = men, NewMen = men, Cost = Tuning.RebelCost, Severity = wrong.Concern,
                Help = (old != null ? Tuning.RestoreHelp : Tuning.RebelHelp) * wrong.Concern,
                CauseWeight = old != null && partner != null ? 1 : 0.8f
            };
            if (old != null) idea.Causes.Add($"{old.Heir}, of the family that ruled {old.Id}, is alive");
            if (partner != null) idea.Causes.Add($"{partner.Id}, of the same people, " + (idea.Against == null ? "has risen too" : "is close to rising"));
            if (rebel.Strength + men < Tuning.NewKingdomLeast) idea.Refused = "too few men for a kingdom that could act";
            return idea;
        }

        // ---- Help for dying kingdoms ----

        private static IEnumerable<Idea> DyingRealms(Snapshot now, Diagnosis wrong, int allowance)
        {
            if (wrong.Fading.Count == 0) return new[] { No(Tool.RealmHelp, "no realm is close to extinction") };
            return wrong.Fading.SelectMany(id => Help(id, now, wrong, allowance));
        }

        private static IEnumerable<Idea> Help(string id, Snapshot now, Diagnosis wrong, int allowance)
        {
            Realm dying = now.Realm(id);
            Place seat = now.Of(id).OrderByDescending(p => p.Land).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
            if (dying == null || seat == null) { yield return No(Tool.RealmHelp, $"{id} holds no land to defend"); yield break; }
            if (now.Story.ExpectedPowers < 2) { yield return No(Tool.RealmHelp, "the story leads to one realm", seat.Id); yield break; }

            // A dying realm matters a little even in an open world: that is the cheapest time to save one.
            float help = Tuning.RealmHelp * Math.Max(0.35f, wrong.Concern);
            Idea New(Plan plan) => new Idea
            {
                Tool = Tool.RealmHelp, Plan = plan, Place = seat.Id, For = id, Cost = Tuning.RealmHelpCost, Help = help, Severity = wrong.Concern,
                Causes = { $"{id} has lost nearly everything" }
            };
            Realm largestEnemy = dying.Enemies.Select(now.Realm).Where(r => r != null).OrderByDescending(r => r.Strength).ThenBy(r => r.Id, StringComparer.Ordinal).FirstOrDefault();
            int wanted = Math.Max(Tuning.NewKingdomLeast / 2, (int)((now.Places.Count == 0 ? 0 : now.Realms.Average(r => r.Strength)) * Tuning.RealmHelpUpTo) - (int)dying.Strength);

            Idea levy = New(Plan.OwnLevies);
            int masterless = (int)(now.MasterlessMen * Tuning.RaidGather);
            levy.Men = Math.Min(wanted, masterless); // they exist already, as deserters, so none of them is new
            levy.Causes.Add($"{now.MasterlessMen} men without a lord roam the land");
            levy.Sign = $"{seat.Id} promises pardon and pay to every man who comes back to the banner.";
            levy.CauseWeight = Clamp(levy.Men / (float)Math.Max(1, wanted));
            if (levy.Men < Tuning.RaidLeast) levy.Refused = "too few masterless men to raise";
            yield return levy;

            Idea aid = New(Plan.AllyAid);
            Realm ally = largestEnemy == null ? null : now.Realms.Where(r => r.Id != id && r.Id != wrong.Now?.Largest && !r.FromRebellion
                    && r.Enemies.Contains(largestEnemy.Id) && !r.Enemies.Contains(id) && r.Strength >= dying.Strength * Tuning.AllyStronger)
                .OrderByDescending(r => r.Strength).ThenBy(r => r.Id, StringComparer.Ordinal).FirstOrDefault();
            if (ally == null) aid.Refused = "nobody else fights its enemy";
            else
            {
                aid.Leader = ally.Id;
                aid.Men = Math.Min(wanted, (int)(ally.Strength * Tuning.AllyGives)); // the ally's own men, so none is new
                aid.Causes.Add($"{ally.Id} fights {largestEnemy.Id} as well");
                aid.Sign = $"Riders of {ally.Id} have been seen on the road to {seat.Id}.";
                aid.CauseWeight = 0.8f;
            }
            yield return aid;

            Idea truce = New(Plan.Truce);
            if (dying.Enemies.Count < 2) truce.Refused = "it has no second enemy who could let go";
            else
            {
                string tired = dying.Enemies.OrderBy(e => now.Realm(e)?.Strength ?? 0).ThenBy(e => e, StringComparer.Ordinal).First();
                truce.PeaceWith = tired;
                truce.Causes.Add($"{tired} is the weakest of its {dying.Enemies.Count} enemies");
                truce.Sign = $"Heralds go between {id} and {tired}.";
                truce.CauseWeight = 0.6f;
            }
            yield return truce;
        }

        // ---- Saviours ----

        private static Idea Saviour(Snapshot now, Diagnosis wrong, int allowance)
        {
            if (now.Player?.Reading == null || !wrong.PlayerRuined) return No(Tool.SaviourArmy, "the player can still help themself");
            PlayerReading p = now.Player.Reading;
            int wanted = (int)(p.BestMen * Tuning.SaviourUpTo) - p.FitMen;
            foreach (Friend friend in now.Player.Friends.OrderBy(f => f.Kind).ThenByDescending(f => f.Men).ThenBy(f => f.Id, StringComparer.Ordinal))
            {
                // A lord gives men of his own; the others bring men who served nobody.
                int fresh = friend.Kind == FriendKind.GratefulLord ? 0 : Math.Min(friend.Men, wanted);
                int men = friend.Kind == FriendKind.GratefulLord ? Math.Min(friend.Men, wanted) : Math.Min(fresh, allowance);
                if (men < Tuning.SaviourLeast || string.IsNullOrWhiteSpace(friend.Why)) continue;
                return new Idea
                {
                    Tool = Tool.SaviourArmy, Place = now.Player.Near, For = "player", Leader = friend.Id, Men = men, NewMen = fresh == 0 ? 0 : men,
                    Causes = { "the player has lost nearly everything", friend.Why }, Price = PriceOf(friend.Kind),
                    Sign = $"Word reaches you that {friend.Id} is asking where you are.",
                    Cost = Tuning.SaviourCost, CauseWeight = 1, Help = 1, Severity = 1
                };
            }
            return No(Tool.SaviourArmy, "nobody has both a reason and the men to help");
        }

        /// <summary>Help is never free, and may be refused.</summary>
        public static string PriceOf(FriendKind kind)
        {
            switch (kind)
            {
                case FriendKind.GratefulLord: return "a season of service in his army when he calls";
                case FriendKind.OldCompanion: return "a promise: a place at your side, and a share of the first spoils";
                case FriendKind.EnemyOfEnemy: return "a contract against the common enemy, for a season";
                default: return "double pay, due within a season; unpaid, they take it";
            }
        }

        // ---- Disease ----

        private static Idea CampSickness(Snapshot now, Diagnosis wrong)
        {
            PlayerView p = now.Player;
            if (p?.Reading == null || p.Reading.Captive || p.Reading.FitMen < Tuning.CrowdedCamp) return No(Tool.CampSickness, "the player's party is too small for it");
            if (wrong.PlayerRuined) return No(Tool.CampSickness, "the player has trouble enough");
            var idea = new Idea { Tool = Tool.CampSickness, Place = p.Near, Cost = Tuning.CampCost, Help = Tuning.CampHelp, Sign = "Some of the men are feverish this morning." };
            void Add(bool holds, float weight, string cause) { if (holds) { idea.Causes.Add(cause); idea.CauseWeight += weight; } }
            Add(p.CampedDays >= Tuning.CampedLong, 0.5f, $"the camp has stood for {(int)p.CampedDays} days");
            Add(p.HungryDays >= Tuning.HungryLong, 0.4f, $"the men have gone hungry for {(int)p.HungryDays} days");
            Add(p.Untreated >= Tuning.ManyUntreated, 0.4f, "many wounded lie untreated");
            idea.CauseWeight = Clamp(idea.CauseWeight);
            idea.Severity = 0.2f + 0.5f * idea.CauseWeight;
            if (idea.Causes.Count == 0) idea.Refused = "the camp is healthy";
            return idea;
        }

        private static IEnumerable<Idea> Epidemics(Snapshot now, Diagnosis wrong)
        {
            if (now.WorldWealth < Tuning.TooPoor) return new[] { No(Tool.Epidemic, "the world is too poor already") };
            var ideas = new List<Idea>();
            foreach (Place p in now.Places)
            {
                bool rich = p.Owner == wrong.Now?.Largest;
                var idea = new Idea
                {
                    Tool = Tool.Epidemic, Place = p.Id, Against = p.Owner, Cost = Tuning.EpidemicCost, Severity = 0.3f + 0.4f * wrong.Concern,
                    Help = wrong.Concern * (rich ? Tuning.EpidemicHelpLargest : Tuning.EpidemicHelpOther),
                    Sign = $"Travellers avoid {p.Id}; they say people are dying there."
                };
                void Add(bool holds, float weight, string cause) { if (holds) { idea.Causes.Add(cause); idea.CauseWeight += weight; } }
                Add(p.BesiegedDays >= Tuning.SiegeLong, 0.6f, $"a siege camp has stood before {p.Id} for {(int)p.BesiegedDays} days");
                Add(p.FoodDays <= 0, 0.5f, $"{p.Id} is starving");
                Add(p.DaysSinceSack <= Tuning.SackRecent, 0.4f, $"{p.Id} was sacked");
                idea.CauseWeight = Clamp(idea.CauseWeight);
                if (idea.Causes.Count > 0) ideas.Add(idea);
            }
            if (ideas.Count == 0) ideas.Add(No(Tool.Epidemic, "no long siege, hunger or sack to breed one"));
            return ideas;
        }

        // ---- Raiders ----

        private static IEnumerable<Idea> Raiders(Snapshot now, Diagnosis wrong)
        {
            if (now.WorldWealth < Tuning.TooPoor) return new[] { No(Tool.Raiders, "the world is too poor already") };
            Realm largest = now.Realm(wrong.Now?.Largest);
            if (largest == null) return new[] { No(Tool.Raiders, "there is no realm to raid") };
            int men = (int)Math.Min(now.MasterlessMen * Tuning.RaidGather, largest.Strength * Tuning.RaidAgainst);
            if (men < Tuning.RaidLeast) return new[] { No(Tool.Raiders, "too few masterless men for a warband") };
            List<Place> land = now.Of(largest.Id).Where(p => !p.NearPlayer).ToList();
            if (land.Count == 0) return new[] { No(Tool.Raiders, $"{largest.Id} has no land out of the player's sight") };
            return land.Select(p => new Idea
            {
                Tool = Tool.Raiders, Place = p.Id, Against = largest.Id, Men = men, Cost = Tuning.RaidCost, Severity = wrong.Concern,
                Causes = { $"{now.MasterlessMen} men without a lord roam the land", $"{p.Id} {(p.Wealth >= Tuning.StillRich ? "is rich and " : "")}has {p.Garrison} men to guard it" },
                Sign = $"Burnt farms and refugees on the roads to {p.Id}.",
                Help = Tuning.RaidHelp * wrong.Concern,
                CauseWeight = Clamp(p.Wealth * men / (men + 2f * p.Garrison)) * (p.AtEdge ? 1 : Tuning.RaidInland)
            });
        }
    }
}
