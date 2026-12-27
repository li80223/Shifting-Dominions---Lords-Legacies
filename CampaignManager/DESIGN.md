# Campaign manager: keeping a campaign from converging

Module id `OverhaulCampaignManager`, folder `CampaignManager/`. Not to be confused with the manager session that coordinates the project.
Status 2026-12-24: the **decision rules are written and tested offline**. In the game it is still a skeleton: it loads, writes one log line and changes nothing. Only a watch-only recorder, off by default, connects some of the rules to the game (section 17). It has never run in the game.
Every choice below that the user has not made is **UNDECIDED**, also where code follows it. The choices with their alternatives are in section 15.
Claims about the game come from the approved decompiled v1.5.7 code. The StoryMode and SandBox libraries have not been read, so the main quest's own events are unknown here.

**If you own another module,** read section 7: it lists what to keep possible while your module is still being shaped.

## 1. What the user asked for

- It is the "dungeon master": it makes sure the state of the game doesn't become convergent.
- Factions that emerge from rebellions.
- "Saviour" armies that get the player out of states they can't recover from.
- Diseases on players.
- Sudden raiders tearing things apart.
- It is the most coupled and the hardest module, and waits for everything else.
- From Technology (6.2): events manage history so that it is relatively fixed, with a few story branches chosen by the state of the map. Emergent factions or unification can both happen, but the world should end up poorer.

Everything else in this file is **our suggestion**. The user has not discussed it.

## 2. Principles

The danger of a dungeon master is that events feel arbitrary, or feel aimed at the player for doing well. Six rules against that:

1. **Cause first.** Nothing happens without a reason that already exists in the world: hungry towns, beaten soldiers, a hated ruler, a siege camp that has stood too long. The manager only chooses among things that were already likely, and when.
2. **Sign, event, trace.** Every large event is foretold some days ahead (a rumour, a report, a quest), happens, and leaves something behind. A watchful player can prepare for it or prevent it.
3. **Nudge before you create.** First change a number a little. If that isn't enough, start something the game already does. Only then make something new.
4. **Same rules for everyone.** Whatever is created then marches, eats, is paid, loses and dies like the rest. Nothing appears within sight of the player.
5. **Aim at the imbalance, not at the player.** A strong player meets trouble because their realm is large, as any large realm would.
6. **Men come from somewhere.** Armies are raised from soldiers who fled, were let go or lost their lord, and from towns that rose. In any season the manager adds no more men than a share of those the world lost.

## 3. What the game does today

| Need | Already in the game | What is missing |
|---|---|---|
| **Rebellion** | A town with loyalty at 25 or less, and militia at least 1.4 times its garrison, rises with a 25% chance a day (50 and 50% with the "high rebellion" start option). It gets a new clan of four heroes, three parties, 50,000 gold and full stores. `RebellionsCampaignBehavior.StartRebellionEvent` is public | After 30 days (60) the rebels become an ordinary clan, which can join a kingdom. No rebel clan founds its own. So **a rebellion usually ends with the town back in some kingdom**. Castles don't rebel |
| **New kingdoms** | `KingdomManager.CreateKingdom` works mid-campaign, passes on the founder's wars, and even has a text for rebel founders | Only the player uses it. A kingdom without a single settlement is dissolved as soon as it loses its last one. One with strength 500 or less, or fewer than 2 parties, doesn't declare war |
| **Kingdoms that die** | `CanKingdomBeDiscontinuedEvent` lets a mod keep a landless kingdom alive | Nobody uses it |
| **Balance of power** | Kingdoms ally against a common threat, judged by neighbours and strength | At most two alliances, 84 days each, and how much stronger the threat is stops counting at three times. Whether that is enough is unmeasured |
| **Standstill** | `Kingdom.PoliticalStagnation` rises daily unless a kingdom is at war with one of some size | We found nothing that reads it except the code that updates it |
| **Raiders** | Up to 270 looter and deserter bands, of which 50 deserter bands. Deserters form from a beaten lord's routed and dead, 15 to 40 men, merging up to 120. A "risen bandits" start option makes bands larger | No named leader, no aim, no raid on a realm |
| **Invasion** | Start options "Invasion" and "Nord invasion" hand 60 to 70% of all towns and castles, or 10 to 13 more, to one kingdom | Only when a campaign is created |
| **Disease** | Some random incidents: lepers at the gate, horse plague, and scurvy in War Sails. They hurt or kill men or horses once. The player's own illness exists, but only as death from old age | No sickness that lasts or spreads |
| **Rescue** | Captivity ends by itself: the chance to escape grows at each check. Vassal and mercenary offers come at random. The player's clan and kingdom are never dissolved | Nothing helps a player who is free but ruined |
| **Telling the player** | Map notifications, quick messages, the incident window. A module can register its own incidents, but all incidents share one pause of 8 to 15 days | A rumour system for things about to happen |
| **History** | The game's own log | Most entries are deleted after 7 days, so we can't build on it |

## 4. Knowing when something is wrong

Few numbers, read **once a week**. One weekly line is saved, so a trend is visible and a balance test can be read afterwards.

**One bad week decides nothing** (`Latch.cs`). A verdict needs the bad reading to last: 3 weeks for the world and for realms, 2 for the player. To end it, things must be *clearly* better (10% past the limit) for 4 weeks, or 1 for the player. A value near the limit therefore doesn't flicker.

### The world

| Number | How | Why |
|---|---|---|
| **Effective powers** (the main one) | A kingdom's share is the average of its share of land (town 2, castle 1) and of strength. Effective powers = 1 / the sum of the squared shares. Six equal kingdoms give 6; one with half and five small ones give 3.3 | One number for "how many real powers are left". Tiny remnants hardly count |
| **Largest share** | The biggest of those shares, and whose | Names the one who is winning |
| **Trend** | Effective powers now against 12 weeks ago | A slow decline is history. A fast one is a snowball |
| **Movement** | Towns and castles that changed hands in 12 weeks | The other way to converge: many powers, and nothing ever happens |

| State | First guess |
|---|---|
| Open | At least as many effective powers as the era calls for (5 until Technology says otherwise) |
| Narrowing | Fewer than that |
| One-sided | Less than half of that, or one power holds more than half |

Two more findings: a **snowball** (a fifth of the powers gone within 12 weeks) and a **standstill** (at most one place changed hands in 12 weeks, for a season). Together with the state they give one number from 0 to 1, the *concern*, which scales what every tool may do. When the story calls for one realm, the concern is 0.

Independent clans that hold land count as powers. Allies are counted apart, because alliances end.

### A realm that can't recover
Its land or its strength is at a quarter or less of its best in the past year, for 3 weeks, and it once held at least 4 points of land. It has recovered at 40% of both.

### The player

"Can't recover" is not "lost a battle". All of this must hold for **14 days in a row**:
- they once had at least 30 men, so a new campaign is never "ruined";
- they now have less than a fifth of the best strength of the past year, counting only men fit to fight;
- they can't pay for even a quarter of what it costs to get back to half that strength;
- they hold no town or castle.

It ends when they have 35% of their best strength again, or half of the gold they need, for a week.

A captive is left to the game's own rules, which always let them out. The count pauses meanwhile.

### Before any of these are trusted
All thresholds are guesses. The first real step is a **recorder** that only watches. A few campaigns left to run show how fast the game converges by itself. Then we know what "wrong" looks like, and later whether an event helped.

## 5. The tools

### 5.1 Factions from rebellions
- **Cause:** low loyalty, hunger, a foreign or hated ruler, heavy loss of life, a recent conquest.
- **Builds on:** the game's rebellion, unchanged.
- **We add what comes after.** If a rebel clan still holds its town at the end of its 30 days, one of three things happens:
  1. If the world is open, the game's own way: it becomes a clan and may join someone.
  2. If the world is narrowing and a second town of the same people has risen or is close to it, both join under a **new kingdom**, with the stronger leader as founder. Discontented clans of that people may follow.
  3. If a dead kingdom's people rise, it comes back under a surviving member of its old family.
- **Sign:** unrest in the town, then envoys between the towns.
- **Traps:** a new kingdom must hold land from its first day. It inherits all its founder's wars, so it needs one peace or one ally, or it dies in a week. The rebels must become an ordinary clan first, because the game kills the heroes of a landless *rebel* clan.
- **Needs:** Technology (loyalty and its reasons), Units (men), Auto-resolve (rebels must be able to win a simulated siege).

### 5.2 Saviour armies
- **Cause:** the player can't recover (section 4), and **somebody has a reason to help**. In this order:
  1. a lord they once freed, helped or married into: men, or a place in his army;
  2. an old companion or a unit that remembers them: a small band finds them;
  3. a power that needs their enemy hurt: money and a contract;
  4. a free company that fights now and is paid later.
- **Never free.** Each brings a debt: gold, service or a promise, and refusing is always possible. Without a price, losing means nothing.
- It restores a chance, not the old position: up to about a third of the best strength.
- **Builds on:** lord parties (`MobilePartyHelper.SpawnLordParty`), relations, mercenary contracts, incidents.
- **For others too:** a kingdom about to vanish can call on the same kinds of help. That is a suggestion, and probably worth more against convergence than saving the player.
- **Needs:** Units (a band that joins as a unit), Map (a place out of sight, a route).

### 5.3 Disease
- **Cause:** many people in one place too long: a siege camp, a starved town, a big army in marsh or winter, many untreated wounded, a town after a sack.
- **First: camp sickness** in the player's own party. A sign (some men are feverish), a choice (rest, leave them behind, pay a healer, go on) and a course of a week or two.
- **Later: an epidemic** that moves between towns with caravans, villagers and armies. It hits the rich, crowded and warlike hardest, so it works against the strongest without being aimed at them. Closing gates or keeping away helps.
- **Limits:** the player can fall ill and be weak, but never dies of it. One epidemic at a time. It always burns out.
- **Who does what:** we decide where and when it starts, and how it spreads. Aftermath decides what it does to people, Technology what it does to towns.

### 5.4 Sudden raiders
- **Cause:** many deserters and masterless men after a great war, a weak border, or hunger beyond the map's edge.
- **What comes:** a warband with a named leader and a purpose. It comes from the sea, the steppe or the desert, raids villages, and goes home when it is loaded, beaten or leaderless. If it is never beaten, it may settle and become a small power.
- **Aim:** rich land, badly guarded, first of all in the strongest realm. Its size follows that realm's strength, not the player's.
- **Sign:** refugees and burnt villages at the edge, some days ahead.
- **Before any are added, count the bandits there are.** Map expects bandits to multiply because scouts keep them off their prey. It is better to gather existing bands under a leader than to add men.
- **Needs:** Map (where parties go), Technology (what a raid does), Units (men).

### 5.5 Help for dying kingdoms
Three ways, by what is true: **a last levy** of masterless men under a pardon, **help from a neighbour** who fights the same enemy (never the largest realm), or **a truce** with its weaker enemy. None adds men. A realm without land gets none; it may return through 5.1.

### 5.6 Unrest: the nudge
The smallest tool: loyalty sinks a little for four weeks in one freshly conquered foreign town of the largest realm. If that ends in a rebellion, it is the game's own.

### As written in code
| Tool | Causes it accepts | Whom | Size | Cost |
|---|---|---|---|---|
| Unrest | A foreign town taken 14 to 336 days ago | The largest realm | By concern | 0.5 |
| Rebel kingdom | Rebels who held out 30 days, and a second town of their people or a living heir of a fallen realm | Joins them; one enemy makes peace | At least 600 strength, within the season's men | 2.5 |
| Dying kingdom | As 5.5 | The dying realm | Up to 40% of an average realm; an ally gives 15% of its men | 1 |
| Saviour | A ruined player and a friend with a reason | The player | Up to a third of the best strength | 1, but never waits for the budget |
| Camp sickness | 14 days in one camp, 3 hungry days, or a quarter of the party wounded and untreated | The player's party of 60 or more | More causes, worse | 0.5 |
| Epidemic | A siege of 21 days, starvation, or a sack | That place, then along the roads | By concern | 2 |
| Raiders | At least 134 masterless men | The largest realm, best at a badly guarded edge | 60% of the masterless, at most 15% of the realm's strength | 2 |

Hunger beyond the map's edge is no cause in the code, because nothing can show that it is true.

### Choosing
As written: weight = help x strength of the causes x freshness, where a tool just used counts a quarter and is fresh again after four years. Doing nothing has a weight too. Every idea gets a verdict in words, also the refused ones. The roll depends only on the campaign's seed and the day.

Each week, only if something is wrong: list the events that have a cause, drop those the limits or the story forbid, and give each a weight for how much it would help. Pick one at random by weight, or none. Prefer what hasn't happened lately. The choice is saved at once, so loading an older save doesn't bring another roll. A season later the reading is compared with the one before the event, and the result goes into the log.

## 6. Limits on itself

| Limit | First guess |
|---|---|
| Large events (new kingdom, invasion, epidemic) | At most one in 42 days |
| The same tool again | Not within 84 days |
| At the same time | One large event |
| Start of a campaign | Nothing for the first 84 days, except help for a ruined player |
| Help for the player | At most one in 84 days |
| Warning | At least 5 days between sign and event |
| Near the player | Nothing appears within sight or half a day's ride |
| Men added per season | At most a quarter of those the world lost |
| The story says no | Then no |
| The world is already poor (Technology's dark age) | No raiders and no epidemic. A rebellion costs a town wealth and skill too, so weigh it |

Added in code:

| Limit | First guess |
|---|---|
| Budget | 1 point per 42 days (Harsh 2), at most 4 saved up |
| After a large event ends, or one of the story's | 21 quiet days |
| The same settlement | Not within 168 days |

**The flow:** sign, event, aftermath (21 days), over. When the event is due, its causes are checked again. If they are gone, for example because the player hunted down the deserters, it is **averted**, and the chronicle says so. If the player would see it appear, it waits up to 14 days and is then dropped.

In the game's fast mode a year has 24 days instead of 84. The rules count in days of a normal year and `Calendar` converts. A warning still lasts at least 3 real days there.

**A switch, at any time:** *Off*, *Watch* (records only), *Gentle* (default) or *Harsh* (half the pauses). What is already on the map stays when it is switched off. *Off* and *Watch* change nothing in the game. *Watch* thinks as *Gentle* would and marks its log lines as imagined. Because its events have no effect, it may repeat what a real event would have settled.

**What the player sees:** signs before, and a chronicle afterwards that says what happened and what led to it. The reasons are always true. The manager's own numbers are shown only on a page for those who look for it.

## 7. What we need from the others

**The rule that saves most work:** if the game raises an event for something, we listen to the game. Battles, sieges, raids, conquests, wars, peace, deaths, captures, rebellions and new or dead kingdoms all have one. **A module reports only what the game can't know.**

"Early" means cheap to allow for now and expensive to add later.

| Module | Report to the log | Offer, or keep possible | Early? |
|---|---|---|---|
| **Units** | Unit raised, wiped out, warband joined; weekly men raised per kingdom | **Units in parties others create**, and for lords besides the player. "Raise n men of this culture and quality in that party" | **Yes** |
| **Technology** | Technology lost or gained, a town's supply collapsing, story event, branch chosen | **Temporary changes with a reason and an end** for loyalty, prosperity and output, so a plague or a rising can be explained in its tooltip. The story's expectations (section 9) | **Yes** |
| **Aftermath** | Lasting injury of a named person; sickness begins, ends, deaths | **Sickness as a state of its own beside wounds**: party or town, how bad, cause. Its first draft has none | **Yes** |
| **Map** | Ambush or surprise (who, whom, where); weekly bandit bands and raids prevented | **Parties created mid-campaign must work** (block, scouting, stance). A goal for a party: "raid this area, then leave". Travel days between two places. A place to appear, out of sight | **Yes** |
| **Auto-resolve** | Whether a battle was simulated, the expected and the real outcome, and why | Odds of a battle without fighting it. Rebels, raiders and saviours need no special case | Somewhat |
| **Gear** | Weekly shortage per kingdom | Nothing: gear comes with the unit | No |
| **Battle AI** | Nothing | Nothing | No |
| **Damage, Combat** | Nothing: single hits are too small for history | Nothing | No |

**What the others already do to convergence:**
- Damage leaves more prisoners and fewer dead, so beaten lords come back sooner, but a winner fills up faster too.
- Units improves the player's troops by its rules and AI lords' troops by the game's. If that favours the player, it is a snowball of its own.
- Map makes journeys longer, which slows conquest and also slows help.
- Auto-resolve decides nearly every battle between lords. **Its rules matter more for convergence than anything here.** If the stronger side loses hardly any men, no dungeon master can keep up.

**Alone,** without the other modules, all of this works on the plain game: loyalty and militia are ordinary values, parties come from the game's own methods, and sickness wounds and kills like the game's own incidents. It is coarser, but nothing has to be missing.

### Contracts we would propose
`ISettlementPressure` (now also with `Devastate`) and `IStory` (now also with `BranchChosen`) **are in Contracts 0.3.0**. The others are still proposals. Each belongs to the module that carries it out and says no when it can't.

How the rules use them: unrest is `Change(town, "loyalty", ...)`, raiders and epidemics are `Devastate`. `ExpectedPowers` and `Protects` fill `StoryView`, and a story event reported with `Landmark` starts the quiet time. **Still missing in `IStory`:** a way to forbid a tool for a while, such as raiders in the dark age. Until then the rule on world wealth does that.

```csharp
public interface ISettlementPressure                        // Technology
{   // reason is shown to the player; false when refused
    bool Change(string settlementId, string what, float perDay, int days, string reason);
}
public interface ISickness                                  // Aftermath
{   bool Start(string partyOrSettlementId, float severity, string cause);
    float Severity(string partyOrSettlementId);
}
public interface IRaising                                   // Units
{   int Raise(string partyId, string cultureId, int men, float training, string reason);
}
public interface IPartyGoals                                // Map
{   bool RaidThenLeave(string partyId, string aroundSettlementId, int days);
    float TravelDays(string fromSettlementId, string toSettlementId);
}
public interface IStory                                     // Technology
{   string Branch { get; }
    float ExpectedPowers { get; }                           // how many powers the present era calls for
    bool Protects(string factionOrSettlementId);            // the story still needs it
}
```

## 8. The campaign log

**Settled in Contracts 0.3.0,** in the shape proposed here. The event is called `EventReported`; a listener that fails is announced by `ListenerFailed`. `Contracts/Contracts.cs` is the authority; the text below is why it looks like that.

### Proposed shape

```csharp
public sealed class CampaignEvent
{
    public string Module;    // "OverhaulUnits"
    public string Kind;      // "unit.wiped_out": a constant, never renamed
    public string Place;     // the game's own id of the settlement nearest or concerned, or null
    public string Actor;     // who did it: hero, clan, kingdom, party or unit; each kind says which
    public string Target;    // to whom
    public float Amount;     // the one number that matters: men, gold, levels
    public bool Landmark;    // worth remembering for good
    public string Details;   // text for people; no rule may read it
}

public static class CampaignLog
{
    public static event Action<CampaignEvent> Reported;
    public static void Report(CampaignEvent e);   // main thread; one listener's error stops nobody else
}

public interface ICampaignHistory                 // published by the campaign manager
{   // the day, the event; newest last
    IReadOnlyList<KeyValuePair<float, CampaignEvent>> Since(float day, string kind = null);
}
```

- **Fixed fields instead of a class per event.** New kinds need no change to the contract, and old saves stay readable.
- **The game's own ids, never names.** Names change and are translated.
- **The keeper adds the day,** because the contracts library doesn't know the game.
- **No event per hit, per man or per hour.** Many small things become one weekly sum.
- An event counts once. A battle in several stages is one battle.

### Keeping it
- The **campaign manager keeps the history** and saves it. Without it, nothing is kept: reports go nowhere and no module notices. A module that must remember something to work keeps that itself.
- Saved like Units does: one text line per event in a `List<string>`, which the game saves for itself too (its inventory locks, for example). No new types, so a save loads without the mod.
- The first line is a format version. New fields go at the end. A damaged line is skipped.
- **Size:** ordinary events stay for 84 days and are then folded into sums per season, kind and place. Landmarks stay for good. At most 5,000 single lines; at about 80 characters that is under half a megabyte.
- `Reported` is a static event, so whoever listens must stop listening when a campaign ends, or the next campaign is written into the last one's history.

`src/Rules/History.cs` has this shape and the text format, `HistoryStore.cs` keeps, folds and limits it, both with tests. A sum has the kind of its events plus `.sum`. The bridge that would publish it as `ICampaignHistory` is not written.

## 9. The line with Technology

Both steer history, so without a line they will fight: one unites the realm while the other splits it.

**Technology writes the script. The campaign manager directs.**

| | Technology | Campaign manager |
|---|---|---|
| Question | What era is this, and where is the world heading? | Is this campaign still alive? |
| Owns | The golden age and its decline, story branches, their events, wealth and technology of every settlement | Readings, history log, the choice and pacing of large events |
| Works | By plan, known ahead | By reaction, only when something is wrong |
| Factions | Says that a branch wants a new power or unification | Is the only one that **makes** kingdoms, warbands and epidemics |

- **One hand creates.** When a branch calls for a new faction, Technology asks for it here. So there is one set of limits, one list of what was made, and one place where it can go wrong.
- **The story wins.** Technology says how many powers the era calls for. If the branch leads to unification, that number falls and we stop resisting.
- Story events count towards the same pauses, so the two never strike in the same week.
- Without Technology, the number is fixed at 5. Without us, Technology's branches do without new factions.

### Where the two drafts collide today
Seen in Technology's first code on 2026-12-23, which may still change:

- It looks at the map after 1, 3 and 6 years and picks a branch. If one realm holds **40%** of all towns and castles, the branch is *Unification*, and every settlement recovers 1.5 times as fast.
- One realm at 40% among six small ones gives 4.5 effective powers, which is our *Narrowing*. So we would push against a realm just before the review, and let it go just after. The date would decide, not the world.
- Faster recovery then helps the winner most, so that branch speeds up convergence. That is right if the user wants unification to be an ending, and wrong if the campaign should go on.
- Its last review is after 6 years. From then on only we keep the world moving.

**To settle it:** each branch names its expected powers, for example 6 in the golden age, 5 in *Contest*, 7 in *Breakup*, 4 in a dark age and 1 in *Unification*. Both modules use the same measure of the largest realm. And the user decides whether an AI realm may unite the land at all, or only the player (section 12, question 1).

All of section 9 is our suggestion. Technology, the manager and the user still have to agree.

## 10. What this module would own

No game model and, as far as we can see, no Harmony patch.

- `CanKingdomBeDiscontinuedEvent`: whether a landless kingdom lives on.
- Creating kingdoms, clans and parties for its events, and what happens to them until they are ordinary.
- When a rebel clan becomes a kingdom. The rebellion itself stays the game's, and loyalty stays Technology's.
- The history log and the weekly readings.

## 11. Risks

1. **Tuning needs long campaigns,** and only the user can run them. Without the recorder it is guesswork.
2. **It covers up faults elsewhere.** If the world converges because simulated battles are too one-sided, fix that there. The recorder should show which it is.
3. **It feels unfair.** Most likely with raiders and disease. Hence causes, signs and the switch.
4. **Created factions are fragile.** The game was not made for kingdoms that appear halfway: missing heirs, banners, one clan only. Test each for a year of game time.
5. **Removing the mod:** kingdoms, clans and parties it made are ordinary game objects and should stay. Sickness and history vanish. Untested.
6. **Many events at once** from Technology, the game's incidents and us. Hence the shared pauses.
7. **The main quest** may count or need certain kingdoms. We haven't read that library, so test in a sandbox campaign first.

## 12. Questions for the user

All UNDECIDED. The code follows the suggestions. Section 15 has the alternatives.

| # | Question | We suggest |
|---|---|---|
| 1 | May the land be united in the end, by the player or by an AI realm? | The player: yes. It gets harder with size (unrest in conquered land, enemies joining up), but it can be won, and after that there is a realm to defend. An AI realm: only when Technology's story has chosen unification |
| 2 | Do saviours cost something? | Yes: a debt or a promise, and the player may refuse |
| 3 | How much should the player see? | Signs before and a chronicle after. The numbers only on a separate page. A switch: Off, Watch, Gentle, Harsh, starting at Gentle |
| 4 | May disease kill? | Soldiers yes, companions rarely, the player never |
| 5 | May the **recorder** come early, long before the rest? It changes nothing in the game and gives the numbers for tuning every module | Yes, once the first four modules have had their first test |
| 6 | Should kingdoms close to extinction get help too, or come back later? | Yes. It does more against convergence than saving the player |

## 13. Order of work

Each step can be tried in the game. Only step 1 makes sense before the other modules are done.

The rules of steps 1 to 8 are written. What is missing in each is the game side.

1. **Recorder:** weekly readings to a file and a console command. Nothing else. *Test: let a campaign run for a few years and look at the curve.*
2. **History:** the log kept and saved, with the new contract. *Test: save, load, and compare.*
3. **Signs and chronicle,** first for what the game does itself. *Test: a rebellion is foretold and explained.*
4. **Camp sickness** in the player's party: the smallest tool, and the player sees all of it.
5. **Raiders,** gathered from existing bands.
6. **Rebel kingdoms.** *Test: does one live for a year?*
7. **Saviours,** first for the player.
8. **Epidemics,** with Aftermath and Technology.
9. **Technology's story:** expected powers, protected factions, new factions on request.

## 14. Code now

Everything under `src/Rules` is free of game types and tested offline. **In the game only the recorder uses it,** and only to measure.

| File in `src/Rules` | Role |
|---|---|
| `Snapshot.cs` | What the rules may know of the campaign; the calendar |
| `World.cs`, `Player.cs`, `Latch.cs`, `Diagnosis.cs` | Readings, and what is wrong, judged over weeks |
| `Catalogue.cs` | The tools: causes, targets, signs, size, price, refusals |
| `Pacing.cs` | Budget, pauses, men allowed, and the three ways to choose |
| `Events.cs` | An event, and the hard limits |
| `Director.cs` | The weekly turn, the flow of an event, the switch, the orders for the game side |
| `Sickness.cs` | The course of camp sickness and of an epidemic |
| `GrowingPains.cs` | An alternative, unused |
| `History.cs`, `HistoryStore.cs`, `Save.cs`, `Text.cs` | History, its folding, and everything saved as text |
| `Tuning.cs` | Every number |

`src/SubModule.cs` loads, writes one log line and starts the recorder if it is on. `tests/` holds the tests and the toy campaign. `src/Game/` holds the recorder (section 17). There is no `bridge/`. Not written: anything that carries out an order or shows something. The player's texts are plain English and must become translatable strings then.

## 15. Options

Everything here is **UNDECIDED**. "Now" marks what the code does until the owner chooses. "Toy" figures come from the invented campaign of section 16. They show which way a rule pushes, never by how much in the real game.

| # | Choice | What each alternative changes in play | We recommend | What depends on it |
|---|---|---|---|---|
| A | **Where convergence is fought** | *Events only (now):* the world goes its way and something happens now and then. *Battle rules first:* stronger sides win less cheaply in simulated battles, so realms wear each other out. *Growing pains:* a large realm is always a little harder to hold (unrest, slower recruiting), every day, without events | Battle rules first, then growing pains, and events on top for the story. In the toy, how battles are decided mattered several times more than Harsh events, and growing pains without any event did about as much as Harsh. They are written as an alternative in `GrowingPains.cs`, unused | Auto-resolve (losses of winners), Technology (loyalty), and how strong our events must be |
| B | **May the land be united** | *Never:* the world pushes back until it splits; endless, but conquest feels pointless. *Player only:* an AI realm is always held back. *Whoever earns it:* campaigns can end | The player may. An AI realm only when Technology's story chose unification (now) | `IStory.ExpectedPowers`, Technology's 40% rule (section 9) |
| C | **What counts as "too few powers"** | *Effective powers (now):* sees many small ones die. *Largest share only:* simpler, but blind to two giants. *Against the campaign's own start:* fits any number of kingdoms, also with mods | Effective powers, with the limit set from the campaign's first reading instead of the fixed 5 once the recorder has shown real curves | `ExpectedPowers`, the recorder |
| D | **How it chooses** | *Weighted (now):* surprising, sometimes nothing. *Best:* strongest effect, soon predictable. *Smallest:* nudges first, large events are rare | Weighted. The three hardly differed in the toy, so choose by feel | Nothing: one setting, all three are written |
| E | **How it is paced** | *Budget and pauses (now):* large events at least half a season apart. *Fixed calendar:* a crisis every so often; easy to learn and to game. *Tension curve:* builds up, breaks, rests, following how pressed the player is | Budget and pauses. A tension curve suits a single hero's story better than a world, and aims at the player | Technology's story events share the pauses |
| F | **Who gets raiders** | *Largest realm (now):* works against convergence. *Weakest border anywhere:* more believable, but often kills the weak. *The player's lands:* exciting and unfair | Largest realm, chosen among its badly guarded edges | Map (a party goal "raid, then leave"), Technology (`Devastate`) |
| G | **Where raiders come from** | *Gathered deserters (now):* no men are added, and hunting deserters prevents it. *From beyond the map:* a true invasion, new men, a new culture | Gathered first; one great invasion per campaign at most, as a story event | Units (men), Technology's story |
| H | **What saves the player** | *Friends with a reason, at a price (now). Any passer-by:* safer, cheaper feeling. *Nothing:* ruin is ruin. *A new start:* play on as a companion or relative | Friends at a price. A player who made no friends finds only the free company | Units (a band joins as a unit), Map (a place out of sight) |
| I | **Dying kingdoms** | *Help while they live (now). Let them die, return later under an heir (now, through rebellions). Both off:* the map empties for good | Both. In the toy, help for the dying hardly changed how many died, so it may have to come earlier | `CanKingdomBeDiscontinuedEvent`; the game's own number of kingdoms |
| J | **What becomes of rebels** | *A kingdom needs two towns or an heir (now). One town is enough:* many more small powers, most die quickly. *Never a kingdom:* as the game does today | Two towns or an heir. If kingdoms turn out too rare, as in the toy, loosen the loyalty at which the second town joins | Technology (loyalty), Auto-resolve (rebels able to win a siege) |
| K | **Disease** | *Camp only:* the player's own management. *Epidemics too (now):* closed gates and avoided roads. *May kill named people:* harsher | Camp sickness first, epidemics later. Soldiers die, companions rarely, the player never | Aftermath (`ISickness`, not in the contracts yet) |
| L | **How much is shown** | *Signs and a chronicle (now). Everything, with numbers:* fair, but one plays the system. *Nothing:* events feel random | Signs and a chronicle; numbers on a page of their own | A rumour screen, which nobody owns yet |
| M | **The switch at first start** | *Off, Watch, Gentle, Harsh* | *Watch* while modules are being tuned, *Gentle* once released | The recorder (section 13, step 1) |

## 16. The toy campaign

`tests/Simulation.cs`: 48 places on a grid, six realms at war with their neighbours, week by week, with a rough stand-in for the player and for rebellions. **All its numbers are invented, so it says nothing certain about the real game.** It shows that the rules hang together and which way they push. 60 campaigns of 20 years each, run on 2026-12-24:

| How much strength decides battles | Setting | Real powers after 20 years | Largest share | Time one-sided |
|---|---|---|---|---|
| Hardly | Off | 2.6 | 49% | 13% |
| | Gentle / Harsh | 2.7 / 2.7 | 46 / 46% | 8 / 10% |
| | Growing pains only | 2.7 | 45% | 7% |
| Middling | Off | 1.8 | 69% | 40% |
| | Gentle / Harsh | 2.0 / 2.1 | 61 / 59% | 33 / 31% |
| | Growing pains only | 2.0 | 59% | 32% |
| Much, and winners lose hardly a man | Off | 1.3 | 86% | 57% |
| | Gentle / Harsh | 1.5 / 1.6 | 79 / 76% | 53 / 53% |
| | Growing pains only | 1.7 | 72% | 54% |

What it suggests:
- **The manager slows convergence a little and doesn't stop it.** In every world the powers still dwindle, and as many realms die.
- **Battle rules matter far more.** From the last world to the first is 1.3 more powers; Harsh adds 0.1 to 0.3.
- **Gentle is too busy for what it achieves:** 23 to 30 events in 20 years, mostly unrest (12) and raiders (11). Fewer and stronger ones may be better.
- **New kingdoms hardly ever happen** (0 to 0.3 in 20 years), because the toy has few rebellions. How often the real game has them must be measured.
- **Unrest** did most of all single tools, then raiders. Epidemics, dying-kingdom help and rebel kingdoms alone changed next to nothing.
- **Saviours** cut the weeks a player spends ruined from 23 to 19 when used alone.
- The world ends about 4% poorer under Gentle.

The tuning was not adjusted afterwards to make these figures look better.

## 17. The recorder (the owner chose to try it)

A first part of step 1 in section 13, written on 2026-12-24. The project's manager session picked it. On 2026-12-25 **the owner chose to install it for a test campaign**, which also answers question 5 for that test. Whether it stays is open until the result is in. It has not run in the game yet; the steps are in `TESTING.md`. To drop it: delete `src/Game/`, `src/Rules/Recording.cs`, `tests/RecorderTests.cs` and `OnGameInitializationFinished` in `SubModule.cs`.

- **Off by default.** It is on when a file named `recorder-on.txt` lies in the installed module's folder (`Modules/OverhaulCampaignManager`) while a campaign starts or loads. The content doesn't matter. Remove the file and load again to switch it off.
- **It only watches.** Once a week it copies the campaign into the snapshot, runs the measures of section 4 and adds a few lines to `Reports/campaign-<id>.txt`. It picks no events, writes to no game object, replaces no game model (it asks one, for the start date), patches nothing and registers no campaign behaviour, so nothing goes into the save.
- **The report is its memory.** After loading it reads its own file. If an older save was loaded, it leaves out what came later.
- **An error** is caught, written once to the game's log, and ends recording until the next load.

| Recorded each week | From |
|---|---|
| Real powers, largest realm and its share, state, trend, snowball, standstill, concern | Land and strength of kingdoms and independent clans with land |
| Places taken: which, from whom, by whom | Owners compared week by week |
| Dying realms; land and strength of every realm | As in section 4 |
| The player's fit men now and at best, purse, whether ruined | All their parties; the best only since recording began |
| Men in bandit parties, total prosperity | The game's own numbers |

**Not measured:** men the world lost, how long rebels have held out, hunger and camps, and conquests before recording began. The purse uses a guessed price of 150 gold per man. The report grows by roughly 15 lines a week and has no size limit.
