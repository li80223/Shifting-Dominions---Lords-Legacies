using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    public enum OrderKind { GiveSign, Begin, End, CallOff }

    /// <summary>Something the game side must now do. Under Off and Watch there are none for new events.</summary>
    public sealed class Order
    {
        public OrderKind Kind;
        public SteeringEvent Event;
        /// <summary>What to tell the player.</summary>
        public string Words;
    }

    public sealed class Week
    {
        public Diagnosis Wrong;
        public Decision Decision;
        public List<Order> Orders = new List<Order>();
    }

    /// <summary>The flow of an event: sign, event, aftermath, over. A prevented one is averted.</summary>
    public static class Flow
    {
        public static float LongestDays(Tool tool)
        {
            switch (tool)
            {
                case Tool.Unrest: return Tuning.UnrestDays;
                case Tool.RebelKingdom: return Tuning.RebelDays;
                case Tool.SaviourArmy: return Tuning.SaviourDays;
                case Tool.RealmHelp: return Tuning.RealmHelpDays;
                case Tool.CampSickness: return Tuning.CampDays;
                case Tool.Epidemic: return Tuning.EpidemicDays;
                default: return Tuning.RaidDays;
            }
        }

        /// <summary>Moves an event on by at most one stage. Returns what the game must do, or null.</summary>
        /// <param name="whyNot">Why the causes no longer hold, or null when they do.</param>
        /// <param name="inSight">The player would see it appear.</param>
        /// <param name="finished">The game says it is over: the raiders are beaten, nobody is ill.</param>
        public static Order Advance(SteeringEvent e, float day, string whyNot, bool inSight, bool finished)
        {
            string what = Names.Of(e.Tool, e.Plan);
            Order CallOff(string why)
            {
                e.Stage = Stage.Averted; e.EndDay = day;
                return new Order { Kind = OrderKind.CallOff, Event = e, Words = $"What was feared did not happen ({what}): {why}." };
            }
            switch (e.Stage)
            {
                case Stage.Sign:
                    if (day < e.StartDay) return null;
                    if (whyNot != null) return CallOff(whyNot);
                    if (inSight) return day < e.StartDay + Tuning.LongestWait ? null : CallOff("the moment passed");
                    e.Stage = Stage.Event; e.BeganDay = day;
                    return new Order { Kind = OrderKind.Begin, Event = e, Words = $"It has come to {what}{(e.Place == null ? "" : " at " + e.Place)}: {e.Cause}." };
                case Stage.Event:
                    if (!finished && day < e.BeganDay + LongestDays(e.Tool)) return null;
                    e.Stage = Stage.Aftermath; e.EndDay = day;
                    return new Order { Kind = OrderKind.End, Event = e, Words = $"It is over: {what}{(e.Place == null ? "" : " at " + e.Place)}." };
                case Stage.Aftermath:
                    if (day >= e.EndDay + Tuning.QuietAfter) e.Stage = Stage.Over;
                    return null;
                default: return null;
            }
        }
    }

    /// <summary>
    /// The manager itself: once a week it reads, judges, moves its events on and perhaps starts one.
    /// It never touches the game. It returns orders, and whoever called it carries them out.
    /// </summary>
    public sealed class Director
    {
        public Setting Setting;
        public Choosing Way = Choosing.Weighted;
        /// <summary>Tools it may use. Null = all.</summary>
        public HashSet<Tool> Allowed;
        /// <summary>Days between sign and event, see <see cref="Calendar.Warning"/>.</summary>
        public float Warning = Tuning.Warning;
        public uint Seed;

        public readonly List<SteeringEvent> Events = new List<SteeringEvent>();
        public readonly List<WorldReading> World = new List<WorldReading>();
        public readonly List<PlayerReading> Player = new List<PlayerReading>();
        public readonly List<RealmReading> Realms = new List<RealmReading>();
        /// <summary>What it did and what it thought of, for the shared history.</summary>
        public readonly List<LoggedEvent> Log = new List<LoggedEvent>();

        public Director(uint seed, Setting setting) { Seed = seed; Setting = setting; }

        /// <param name="finished">Whether the game says an event is over. Null: each lasts its full time.</param>
        public Week Look(Snapshot now, Func<SteeringEvent, bool> finished = null)
        {
            var week = new Week();
            // Switched off: nothing new and nothing recorded, but what is already on the map runs its course.
            week.Wrong = Setting != Setting.Off ? Measure(now) : Diagnosis.Of(World, Player, Realms, now.Story.ExpectedPowers);
            foreach (SteeringEvent e in Events) Advance(e, now, week, finished);
            if (Setting == Setting.Off) return week;

            bool imagined = Setting == Setting.Watch;
            List<SteeringEvent> past = Events.Where(e => e.Imagined == imagined || !e.Imagined).ToList();
            List<Idea> ideas = Catalogue.Ideas(now, week.Wrong, Pacing.MenAllowance(now, past));
            if (Allowed != null) foreach (Idea idea in ideas.Where(i => !Allowed.Contains(i.Tool))) idea.Refused = "not allowed in this campaign";
            week.Decision = Chooser.Pick(ideas, now, Setting, past, Seed, Way);
            if (week.Decision.Chosen != null) Start(week.Decision.Chosen, now, week, imagined);
            Events.RemoveAll(e => (e.Stage == Stage.Over || e.Stage == Stage.Averted) && e.Judged && now.Day - e.SignDay > Tuning.FreshAgain);
            return week;
        }

        /// <summary>Only reads and judges. The recorder uses nothing else.</summary>
        public Diagnosis Measure(Snapshot now)
        {
            Record(now);
            return Diagnosis.Of(World, Player, Realms, now.Story.ExpectedPowers);
        }

        private void Record(Snapshot now)
        {
            World.RemoveAll(r => now.Day - r.Day > 2 * Tuning.Year);
            Player.RemoveAll(r => now.Day - r.Day > Tuning.Year);
            Realms.RemoveAll(r => now.Day - r.Day > Tuning.Year);
            World.Add(now.Read());
            if (now.Player?.Reading != null) Player.Add(now.Player.Reading);
            foreach (Realm realm in now.Realms)
            {
                float land = now.LandOf(realm.Id);
                List<RealmReading> before = Realms.Where(r => r.Id == realm.Id).ToList();
                Realms.Add(new RealmReading(now.Day, realm.Id, land, realm.Strength,
                    before.Select(r => r.Land).DefaultIfEmpty(0).Max(), before.Select(r => r.Strength).DefaultIfEmpty(0).Max()));
            }
        }

        private void Advance(SteeringEvent e, Snapshot now, Week week, Func<SteeringEvent, bool> finished)
        {
            string whyNot = null;
            if (e.Stage == Stage.Sign && now.Day >= e.StartDay)
            {
                bool switchedAway = Setting == Setting.Off || Setting == Setting.Watch != e.Imagined;
                if (switchedAway) whyNot = "the manager was switched";
                // The event's own men are in the season's sum already, so they are left out of it here.
                else Catalogue.StillTrue(e, now, week.Wrong, Pacing.MenAllowance(now, Events.Where(o => o != e && (e.Imagined || !o.Imagined))), out whyNot);
            }
            bool inSight = e.Tool != Tool.CampSickness && e.Tool != Tool.SaviourArmy && now.Place(e.Place)?.NearPlayer == true;
            Order order = Flow.Advance(e, now.Day, whyNot, inSight, !e.Imagined && e.Stage == Stage.Event && finished?.Invoke(e) == true);
            if (order != null) Tell(order, now, week);

            if (e.Judged || e.EndDay == null || now.Day < e.EndDay + Tuning.Season || World.Count == 0) return;
            e.Judged = true;
            if (e.Stage == Stage.Averted) return;
            // What followed, which isn't the same as what it caused.
            float change = World[World.Count - 1].EffectivePowers - e.PowersBefore;
            Write(now.Day, e, "event.outcome", change, $"a season after {Names.Of(e.Tool, e.Plan)}, the number of real powers had changed by {Text.N(change)}");
        }

        private void Start(Idea idea, Snapshot now, Week week, bool imagined)
        {
            var e = new SteeringEvent(idea.Tool, idea.Cause, idea.Place, now.Day, now.Day + Warning)
            {
                Plan = idea.Plan, Against = idea.Against, For = idea.For, Leader = idea.Leader, Partner = idea.Partner, PeaceWith = idea.PeaceWith,
                Sign = idea.Sign, Price = idea.Price, Men = idea.Men, NewMen = idea.NewMen, Severity = idea.Severity, Cost = idea.Cost,
                Imagined = imagined, PowersBefore = week.Wrong.Now?.EffectivePowers ?? 0
            };
            Events.Add(e);
            Tell(new Order { Kind = OrderKind.GiveSign, Event = e, Words = idea.Sign }, now, week);
        }

        private void Tell(Order order, Snapshot now, Week week)
        {
            string kind = order.Kind == OrderKind.GiveSign ? "event.sign" : order.Kind == OrderKind.Begin ? "event.begun"
                : order.Kind == OrderKind.End ? "event.ended" : "event.averted";
            // The log keeps the true cause from the start; the player first hears only the sign.
            Write(now.Day, order.Event, kind, order.Event.Men,
                order.Kind == OrderKind.GiveSign ? $"{Names.Of(order.Event.Tool, order.Event.Plan)}, because {order.Event.Cause}" : order.Words);
            if (!order.Event.Imagined) week.Orders.Add(order);
        }

        private void Write(float day, SteeringEvent e, string kind, float amount, string details) => Log.Add(new LoggedEvent
        {
            Day = day, Module = "OverhaulCampaignManager", Kind = e.Imagined ? "imagined." + kind : kind, Place = e.Place, Actor = e.Leader,
            Target = e.For ?? e.Against, Amount = amount, Landmark = !e.Imagined && Limits.IsLarge(e.Tool) && kind == "event.begun", Details = details
        });
    }
}
