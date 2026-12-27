# Units: recruitment, lasting units and advancement

Module id `OverhaulUnits`, folder `Units/`. Core module: works on the normal game alone.
Status 2026-12-24: sections 1, 2, 3 and 6 describe what is built, except where they say "later" or "logic". Sections 4 and 5 are logic, tested offline and not joined to the game except where they say so. Section 9 lists what the user has decided, section 10 what is still open.
Claims about the game come from reading the decompiled v1.5.7 code. Nothing here has been run in game yet.

## 1. The foundation: a lasting unit

### What the game has
- A party's `TroopRoster` is a list of (troop type, men, wounded, xp). Two groups of the same troop type are one line. Men have no identity.
- Well over a hundred places in the game change rosters directly: battles, recruiting, desertion, incidents, quests, garrisons, the party screen. Many raise no event.

### The rule
**The game's roster is always right about how many men there are. The unit store is right about who they are.**
The store never changes a roster to suit itself. It reads the roster and brings its units into line ("reconciling"). When Units wants to change the men, it changes the roster through the game's own methods and brings the store into line in the same step. Today only promotion does this.

This way a missed event, a new quest or another mod can blur a unit's history, but can never create or lose men.

### A unit

| Field | Meaning |
|---|---|
| Id | `u1`, `u2`... never reused in a campaign |
| Name | Kept for life; the troop type is shown beside it, not inside it |
| Party | The game's own party id |
| Culture, troop | One troop type per unit. Mixed parties are several units |
| Men, wounded | Always add up to the roster line, per troop type |
| Full strength | Set by culture when the unit is formed: 30 for the Empire, 25 for Vlandia, Aserai, Sturgia and Nords, 20 for Battania and Khuzait, 15 for bandits (*decided*) |
| Training | 0 raw to 1 best |
| Gear tier | The troop's tier until Gear exists |
| Away | Men who left alive and may return (quest detachments, an untracked garrison) |
| Since | The day men last left; decides when an empty unit is forgotten |
| Path | The troop it is to become, where its own can go two ways |
| Blooded | It has fought since any of its men last rose |

Heroes (the player, companions, lords) are never in units. They stay as the game has them.

### Reconciling
Parties that may have swapped men are reconciled together. For each party and troop type the store compares its men with the roster, then works in this order:

1. **Known battle losses.** In a played battle every soldier is given a unit when he appears, so the store knows which unit each dead man came from.
2. **Upgrades.** Men missing from one type and extra in a type it upgrades to are the same men. If a whole unit changed, it keeps its id, name and history. If only some did, they join an under-strength unit of the new type or form a new, small one.
3. **Transfers.** Men missing in one party and extra in another are the same men. Whole units move first; otherwise a detachment splits off.
4. **Other losses** are shared out by size. After a battle they count as dead or fled; otherwise as away.
5. **Gains.** First men who were away return to their unit. Then under-strength units fill up, the fullest first. The rest form new units. Fresh men dilute a unit's training.
6. **Wounds** are matched last: known casualties first, then shared out.

Every step is limited to what the roster shows, so a wrong hint does no harm. The result is the same every time for the same input.

### Situations

| Situation | What happens |
|---|---|
| Battle, played | Not touched while the party is in a battle; afterwards steps 1 to 6 |
| Battle, simulated | No soldier-level record; losses are shared out by size |
| Routed men | The game removes them from the roster, so they are losses |
| Wounded, healed | Step 6 |
| Our men taken prisoner | Losses. If they return, they return as newcomers |
| Prisoners recruited | Gains |
| Garrison, new clan party | Transfer, when both parties are tracked |
| Player splits or merges units | `Split` and `Merge` in the store; the roster does not change |
| Desertion, dismissal | Marked away. If nobody returns within 20 days, forgotten |
| Unit wiped out | Kept empty for 20 days so it can be refilled under its name, then removed (*decided*) |
| Promotion | Roster and store change together, for exactly the unit that earned it |
| Party destroyed or disbanded | Its units are removed; men who went to another tracked party were transferred first |
| Player character changes | The new main party is reconciled with the old one, so units follow |

### Saving
- The store is saved as a list of short text lines inside the game's own save, using only a container type the game already saves for itself (`List<string>`). No new types are registered.
- Later versions add fields at the end of a line, so older saves still load. Path and Blooded were added this way.
- The first line holds a format version. A damaged line is skipped, and the next reconcile rebuilds units for those men.
- **Removing the mod:** the save should still load, because it contains no unknown types and the game ignores data for a missing behaviour. The next save drops the unit data. Troops, gold and hired companions stay; the game may show its usual warning about changed modules. Unit names, training and history are lost for good, companion prices return to normal, and companions over the normal limit stay but no more can be hired.
- **Adding the mod to a running campaign** works: the first reconcile forms units from the rosters as they stand.
- Loading without the mod needs a test in game before we rely on it.

### Parties we track, and cost
1. **Player** (built): the main party, clan parties and garrisons of the player's settlements. Reconciled when the roster's version number changes. That check is one integer per party.
2. **AI lords and garrisons** (built, **off by default**, never run in the game): kept in the store too, checked once a day per party on the game's own spread-out daily tick, and after battles. A lord in a town is looked at together with its garrison, so men he leaves there keep their unit. They train and fold by our rules, but the game still promotes them. Switching it off drops their units at the next load.
   - Measured offline with 520 made-up parties of 14 troop types (8,081 units): the first look at all of them takes 0.6 s, one campaign day 50 ms in all, the longest single party 17 ms. The save grows by about **770 KB** of text before the game packs it. Real parties and a real save may differ; `overhaul_units.size` in the console shows the real figures.
   - Names are unique within the player's parties, and within each other party.
3. **Everyone else** (bandits, caravans, villagers, militia): no stored units. When Battle AI or Auto-resolve asks, units can be worked out from the roster on the spot, the same way every time, and thrown away (`UnitSketch`, logic only; ids like `party/1`). A bandit gang that earns a name can be promoted to stored.

Changes happen only on the main thread. Readers get a finished, unchanging snapshot, so AI worker threads can ask at any time.

### Settings
`settings.txt` in the module's folder, one per line, read when a campaign starts. Without the file, all are off.

| Line | What it does |
|---|---|
| `lord_units = on` | Units for AI lords' parties and all garrisons |
| `regroup = on` | In the player's own party, scattered men of broken warbands return and men join after victories (§5) |

## 2. Contract

`IUnits` is published from a small separate library, `OverhaulUnits.Bridge.dll`, which the main library loads by name and may fail to load. If the contracts library is missing or loads badly, Units still runs and only the publishing is lost. Nothing in the main library mentions the contracts.

- `InParty` returns the units with men in a party we track. `OfAgent` returns the unit of a soldier in the current battle.
- `ILossShares` (read, once someone publishes it): after a simulated battle its shares are the **weights** for dividing the dead the roster really lost, limited to the men each unit has. They never remove a man by themselves: without real losses nothing happens. Shares that are all zero or missing leave it to size.
  - *Undecided:* men gone as **prisoners or runaways** are divided by size, because the shares are about the dead only, and the game counts its dead apart (`DiedInBattle`). The other way, everyone gone by the same weights, would let units that fought hardest also lose most prisoners.
  - A party with soldier-level losses fought in person, so it isn't asked about.
- `IUnitChanges` (published beside `IUnits`): `MenMoved` tells from which unit how many men went to which, at a split, a merge or fold, a promotion of part of a unit, and when a detachment turns up in another party. It is raised once the units can be read as they now are; the first unit may be gone by then. A unit that moves or rises **as a whole** stays itself, so nothing is told: its troop or party has changed in `IUnits`. Newcomers, losses and men who come back are not told either. A listener that fails is passed over.
  - **Counts are always those after the change,** the same for splits, merges and promotions. One change can bring several moves; all are told once all are done.
  - **Telling a promotion from a split:** after a promotion of part of a unit the two units have different troop types; after a split or merge they have the same. For a promotion of our own, Units is to call `TryEquip` for the old unit, the new troop and the men right before it, once it is joined to Gear. Where the game promoted (lords' parties), nothing was asked. If a unit first splits and the part then rises whole, that is a split, then `TryEquip` for the part, without a second move.
  - `TryGetWounded` is false for an emptied or unknown unit.
- `IUnitArms`: the promotion logic (§6) asks its two questions, `CanEquip` and `TryEquip`, with the number of men. Nothing in the game asks yet.
- `ICare.DaysToRecover`: `DepotStore.Care` takes its answer once a day, for light and serious wounds apart, infinity included. Logic only, so nobody asks yet. No contract says how many of a unit's wounded are serious; until one does, all count as light.
- `CampaignLog`: `unit.wiped_out` is reported for the player's units (actor the unit, target the party, amount the most men it ever had). Promotions are not reported one by one.
- Later modules will probably need: a "units changed" event, wounded men, and a way for Gear to set the gear tier. We will ask when there is a user for each.

## 3. Followers: the early game

"Followers" means the game's companions: named people with skills. That fits "individuals working together" in small battles.

Built in the first slice:
- **Find followers** in the town, castle and village menus lists every wanderer for hire, nearest first, with place, best skills, price and travel time. No tavern visits.
- Someone in the same town joins at once. Someone further away is paid now and travels to you using the game's own delayed travel, which it saves itself.
- **Price** starts at 35% of normal and rises by 10 points per clan tier, up to the normal price.
- **Limit** is 5 above normal: 8 at clan tier 0 instead of 3 (*decided*).

Later:
- *Follower events*, using the game's own incident system: a deserter asks for shelter, a rescued captive offers their sword, a villager's son wants to leave.
- *Follower quests*: win someone over by helping them rather than paying.
- **Built as logic for these, not joined to the game** (`FollowerLogic.cs`; numbers *undecided*, in `UnitRules.cs`, *Followers*). Only one part shows in the game: the follower list says what each person is best at.
  - *Search by role* (captain, scout, surgeon, quartermaster, engineer, trader, fighter, archer, rogue): by skill, counting for half at 4 days' travel. It can leave out those you can't pay.
  - *Events*: a table of seven chance meetings with costs and choices. At least 4 days between two, 40 before the same one again, three times likelier after a battle or with prisoners. A small clan on the road and in towns meets about 6 per 100 days, a great house fewer than 2.
  - *Favours* instead of a price: win two battles, defeat 20 of someone's enemies, bring goods, carry a message, or pay their debt (half as much again as hiring). 30 days, two open at once. The same person always asks the same thing. Whoever is won over this way starts out loyal.
  - *Options for price and limit* (by skill; shrinking with tier; a list that reaches further with renown) are there as unused rules.
- *Followers lead units*: each companion can be given a unit to captain. Needs Battle AI to matter in combat.

## 4. Escalation

What a party may raise grows with renown and clan tier, so that followers give way to units.

| Clan tier | Feel | New ways to get men |
|---|---|---|
| 0 | A handful of friends | Cheap followers; volunteers one by one |
| 1 | A band | Small bands offer to join after a won battle |
| 2 | A company | Recruit whole units at reduced strength; hire a mercenary company |
| 3 to 4 | A warlord | Culture's own route in full (below) |
| 5 and up | A house | Standing units with depots; clan parties raise their own |

By culture:

| Style | Cultures | How units come |
|---|---|---|
| **Drilled** | Empire | Raise a unit at a town or castle: pay, wait while it trains, collect it at full strength |
| **Levied** | Vlandia, Aserai | Call up a unit from lords' and notables' lands; quicker than drill, less trained |
| **Warband** | Sturgia, Battania, Khuzait, Nords, bandits | Units come to you: chance rises with renown and after big victories, falls after defeats. They may arrive below full strength |
| **Hired** | Mercenaries of any culture | Whole companies at a price, at once, at any tier from 2; they leave if unpaid |

A won battle's pull depends on its size and the odds. There is a cooldown, so small fights can't be farmed.

**Built as logic, not joined to the game** (`Recruiting.cs`, `Luck.cs`; tested offline only). Numbers are *undecided* and in `UnitRules.cs`, *Ways to raise men*.

| Rule | Suggested |
|---|---|
| Ways by clan tier | Bands from 1; whole units and companies from 2; full strength from 3; standing units from 5, with land |
| Mercenaries | Companies from tier 1, at 15 days' wages a man instead of 25. No levies |
| Levies | Need land, one's own or one's lord's |
| Raising a unit | Half strength at tier 2, whole from 3. One at a time, then two from tier 4 and three from 6. Troop tier up to clan tier - 1, at most 4, and what the place can equip. The order is a depot order for a new unit (§5) |
| Fame | 20 per 100 enemies fallen in a hard fight, at most 40 a battle and 100 in all. Under 15 fallen, nothing. Halves in 20 days. A defeat costs up to 60% of it, by the men lost |
| Bands | After a victory, up to 80% chance; otherwise a small one each day. Settled peoples draw far fewer. At least 6 days between two; an offer stands 3 days |
| Who comes | Among free peoples, theirs. Elsewhere the leader's own people if they are one, or outlaws |
| Price | A quarter of the recruiting price for a leader of a free people, the full price for others |

In a long simulated campaign with a fair victory every ten days, a Sturgian clan of tier 3 is offered 5.4 bands per 100 days (1.8 in peace), one of tier 6 gets 6.3, an imperial one of tier 3 gets 1.9.

Chance comes from the campaign, the day and the question (`Luck`), so loading a save again doesn't change it. A battle in several stages must be counted once.

## 5. Replenishment (*undecided*, options in §10)

- Drilled and levied: a unit below strength keeps its name and asks for men. Replacements gather at **depots** (own or friendly towns and castles) and join when the party stops there. Resting there also heals faster. Without a depot the unit stays weak.
- Warband: units don't wait. When a unit falls below a third of its strength it folds into another of the same kind. After a victory, men drift in.
- Hired: the company refills itself slowly while paid.

Built and running: gains fill weak units first, and weak warband units of the same type fold together once a day.

**Built as logic.** Only returning and joining warband men are joined to the game, behind `regroup`, which is off (`Depots.cs`, `Regroup.cs`; tested offline only). All numbers are suggestions and *undecided*; they are in `UnitRules.cs`, *Refilling losses*.

| Rule | Suggested |
|---|---|
| Who sends men | Own places; friendly ones of the unit's culture. Own land of another culture gives a third. Villages send levies only |
| Men a place has | Prosperity / 100 in a town, / 60 in a castle, hearths / 25 in a village. Used up by orders, back after 40 days. Devastation lowers it |
| Time | Drilled: 3 men a day, each ready after 2 + 2 x tier days. Levied: 5 a day, 1 + tier days. 5 days more per tier the place can't equip |
| Price | The game's recruiting price; 60% for levies; a quarter off at own places. Men at a depot cost half their wage |
| Waiting | They drill at the depot rate. Uncollected for 40 days, they go home |
| Wounded left behind | Fit after 5 days on average, the last after 10, until Aftermath gives its figure. If nobody recovers there (its figure is infinite) they wait, without a date, and those already fit can be fetched. Later they go on from where they stopped |
| Trainees left behind | Drill at the depot rate; can be fetched at any time |
| Siege or raid | Time stands still. If the place falls, half of the healthy men there get away to a refuge; the wounded are lost |
| Broken warband | Scattered men return after 3 quiet days, up to half the most the unit ever had: 0.5 a day, more with clan tier, half as many again in its homeland |
| After a victory | 4 men per 100 enemies fallen in a hard fight, more with clan tier, into weak warband units up to tier 3 |
| Hired | One man every 2 paid days. Unpaid: no new men after 3 days, gone after 7 |

`Place.TroopTier` and `Place.Devastation` are shaped for `ISettlementSupply`; without it, prosperity decides. A unit remembers the most men it ever had (`Peak`), so that splitting units doesn't breed men.

## 6. Advancement

Click-to-upgrade is gone for the player's troops: the main party, the clan's parties and garrisons of the clan's settlements. Units rise by themselves (*decided*). AI lords, caravans and everyone else keep the game's own upgrades for now.

There are two separate gates: **training** and **equipment**.

### Training
A unit is ready when it is as well trained as men hired at the next tier: 25% for tier 2, 35% for tier 3, then 45%, 55% and 65%. Newcomers of its own tier start one step below that and pull the average down.

| Rising to tier | Drilled: days in the field / at a depot | Levied: field / depot | Warband: hard fights | Others: hard fights without drill |
|---|---|---|---|---|
| 2 | 13 / 5 | 34 / 14 | 2 | 4 |
| 3 | 17 / 7 | 51 / 21 | 2 | 4 |
| 4 | 26 / 10 | 110 / 44 | 3 | 5 |
| 5 | 55 / 22 | battle needed | 3 | 5 |
| 6 | battle needed | battle needed | 4 | 7 |

Drill and battle add up. "Hard" means the enemy lost at least as many men as the party has; smaller fights count for less. All of this is a first guess to be tuned in play.

### Who rises
- **Drilled, levied and hired** units change as a whole, wounded included. The unit keeps its name, history and training.
- **Warbands** rise only after a battle. A fifth of the men, at least 3 and all healthy, step out as a new small unit of the better type. If an earlier such unit has room, they join it. They are a little better trained than the rest, and the rest are left with that much less, so no experience appears from nowhere. A band of 5 or fewer rises as one.

### Price, until Gear exists
- The game's own price in gold, paid by the same person as in the game. The player's purse keeps 5 days of the main party's wages; a promotion that would cut into that waits.
- In the player's own party, one horse per man where the game asks for horses. Locked horses are never taken; the cheapest go first. Clan parties and garrisons don't need horses, as in the game itself.
- Bandits become honest troops only under a leader with the game's Veterans' Respect perk. A party with a wage limit stays within it.
- It is all or nothing: a unit that can't be paid for waits, and says once what it is waiting for.

### Choices
- The player is asked only where a unit in their own party is ready and can go two ways. The unit remembers the answer until it changes troop. "Later" brings the question back after 5 days.
- *Review your units* shows what comes next for each unit and what it is waiting for. Picking a unit there chooses or changes its way ahead.
- In clan parties and garrisons the captain picks, by the game's own preference for that leader.

### How it is done
- Training changes once a day and after battles. Promotions follow on the next hour of campaign time. Time stands still in battles, the party screen and conversations, so nothing else is holding the rosters then.
- The roster line changes by the game's own methods; men and wounded move together.
- The player still gets the usual Leadership or Roguery experience, and the game's "player upgraded troops" event is raised, so the *Train Troops* quest should still work.
- `UpgradeModel` tells the game's daily upgrades that nothing in these parties can be upgraded, and passes everything else on.
- The party screen doesn't ask that model, so two Harmony patches on `PartyScreenLogic` close its buttons. `Initialize` sets the screen's own "upgrades disabled" switch, which the game itself uses in some quests. `ValidateCommand` refuses an upgrade that is sent anyway.
- If the patches fail to load, or Units stops after an error, promotion stops and the game's own upgrades come back, so the player is never left with neither.

Not known until seen in game: whether the party screen hides the buttons or greys them out. The battle report may still mark men as "ready to upgrade" by the game's own experience, which no longer decides anything.

### Built as logic, not joined to the game
`Advancement.cs`, tested offline only; numbers *undecided*. The game side still promotes by the rules above. With nothing published by Gear or Technology both give the same answer, which a test checks on 3,000 random units.

- **Every need in one place:** training, a battle, arms, horses, gold, and a place that raises nobles. It says what is missing and for how many men.
- **When something is short,** drilled, levied and hired units wait. Warbands let as many go ahead as can be fitted out, at least 3 healthy men. For a unit that would rise whole, they step out with `Split`, then the part is promoted.
- **Arms** come through `IArms`, which asks `CanEquip` and `TryEquip` as `IUnitArms` does. Until then there are always enough and gold pays for them.
- **Training places** run from 0 (field) over 1 (depot, as now) to 2: a town that can equip high tiers, with a training ground. The best drill half as fast again and a little further. A captain's Leadership adds up to half.
- **Unit trees** are lists of steps (from, to, training, gear tier, horses, nobles, battle). The first is made from the game's own troops. A check finds circles and impossible steps.
- *Unused options:* idle units getting rusty.

### Later
- Better equipment lifts a whole warband unit (needs Gear).
- **Unit trees.** Each culture gets a tree of whole units (for example Levy spearmen, then Legion infantry or Legion crossbows). A node names the troop type, needed training, gear tier and horses. The first trees use the game's troops as nodes, so no new art or troops are needed.
- The same rules for AI lords, once their units are stored.

## 7. What waits for other modules

| Part | Waits for | Until then |
|---|---|---|
| Equipment gate, gear tier | Gear | Gold plus the game's own horse requirement; tier taken from the troop |
| Which units a town can raise | Technology | Town prosperity |
| Units fighting as units, captains | Battle AI | Nothing in battle changes |
| Unequal losses in simulated battles | Auto-resolve | Shared out by size |
| Lasting wounds | Damage, Aftermath | The game's wounded count |

## 8. Code

| File | Role | Game types? |
|---|---|---|
| `src/Unit.cs`, `UnitStore.cs`, `UnitSave.cs` | Units, reconciling, saving | No |
| `src/BattleRoll.cs` | Which unit each soldier in a battle belongs to | No |
| `src/Depots.cs`, `Regroup.cs` | Refilling losses: logic only (§5) | No |
| `src/Advancement.cs` | All needs of a promotion, unit trees: logic only (§6) | No |
| `src/FollowerLogic.cs` | Search by role, events, favours: logic only, except "best as" in the list (§3) | No |
| `src/Recruiting.cs`, `Luck.cs` | Ways to raise men, fame, warbands: logic only (§4) | No |
| `src/UnitSketch.cs`, `Switches.cs` | Units for parties we don't keep; what is switched on | No |
| `src/UnitRules.cs` | All tuning numbers and culture styles | No |
| `src/UnitTracker.cs`, `UnitsBehavior.cs`, `UnitsMission.cs` | Reads rosters, listens to events and battles, saves | Yes |
| `src/UnitsNow.cs`, `UnitsConsole.cs` | Read access for other code; console commands | Yes |
| `src/Promotions.cs` | Carries out promotions, their price, and the question at forks | Yes |
| `src/UpgradeControl.cs` | Closes the game's own upgrades for the player's troops | Yes |
| `src/Followers.cs`, `FollowerModels.cs` | Follower menu, price and limit; the unit list | Yes |
| `bridge/` | Publishes `IUnits` | Contracts only |
| `tests/` | Offline tests, including a long random run | No |
| `tools/game-check.ps1` | Loads the built module against the game's own libraries without starting the game | Yes |

Game models this module wraps: `CompanionHiringPriceCalculationModel`, `ClanTierModel` (companion limit only) and `PartyTroopUpgradeModel`. Each wraps whatever model is already active, including the one from War Sails.

Harmony patches: `PartyScreenLogic.Initialize` and `PartyScreenLogic.ValidateCommand`, nothing else. Harmony (`Bannerlord.Harmony`) is now required, as it already is for Map and Combat.

`PartyUpgraderCampaignBehavior` is left as it is; it asks the model first.

### Building and checking
Commands, in order, are in [AGENTS.md](AGENTS.md). Installing means copying `SubModule.xml` to `Modules/OverhaulUnits/` and both libraries to its `bin/Win64_Shipping_Client/`. Not done yet.

### First test in game
In a new sandbox campaign, with Map switched off so that a fault can be traced to one module. Never `save001`.

1. Open a town menu: *Find followers* is there. Hire someone here and someone far away. Recruit some volunteers; *Review your units* appears once the party has soldiers.
2. Console: `overhaul_units.list`, then `overhaul_units.check` should say "Units and rosters agree."
3. Open the party screen: the upgrade buttons do nothing, or are gone.
4. Console: `overhaul_units.train 0.11`, then let an hour pass. (0.1 can miss the mark by a rounding error.) Units of drilled and levied cultures change whole; in warband units of more than 5 a few men step out. Where there are two ways you are asked. Run the check.
5. Fight a battle, recruit and dismiss men; run the check after each.
6. Save under a new name, load, and check again.
7. When a unit's next step asks for horses: let it wait, buy them, and see it happen the next day. Lock some horses and see that they stay.
8. When the clan has a second party or a settlement: move men there and run the check.
9. Last: copy the test save, switch the module off and load the copy.

### Order of work
1. Foundation, player units, follower menu (built).
2. Automatic promotion for the player's parties (built).
3. Player test in game: saving, loading, battles, garrisons, promotions.
4. AI lords' units, and worked-out units for everyone else. Built, off by default; turn it on after step 3 has worked.
5. Warband arrivals and mercenary companies; follower events.
6. Unit trees; depots; the same promotion rules for AI lords.

## 9. Decided by the user (2026-12-23)

1. **Unit sizes** as built: 30 for the Empire, 20 to 25 for other cultures, 15 for bandits.
2. **Followers:** 8 at clan tier 0.
3. **A wiped-out unit's name** is kept for 20 days, so it can be refilled under it; after that it is gone.
4. **Promotions are automatic.** The player chooses only where a troop can go two ways, and the unit remembers the choice.

Still open: everything in section 10.

## 10. Options

Every choice here is **undecided** unless it says *decided*. The recommendation is what the logic uses, or will use. "Logic" means tested offline and not joined to the game.

### Refilling losses (logic, §5)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **R1. How drilled and levied units refill** | **A. Depots:** order men at a town or castle, come back for them. Losses cost time and tie you to a region. **B. Instant:** pay and have them at any friendly town; simple, but losses hardly hurt. **C. By messenger:** as A, but men travel to you; less riding, less reason to hold land | A | R2, R3, raising new units |
| **R2. Where the men come from** | **A. A pool per place,** by prosperity, that runs dry and regrows in 40 days. Wealthy land is worth holding. **B. The game's volunteers:** no second source of men, but a unit empties every village. **C. No limit:** only gold counts | A | Balance with ordinary volunteers, which stay as they are; Technology's devastation |
| **R3. What tier replacements have** | **A. The unit's own tier,** with a longer wait where the place can't equip it. Units stay whole. **B. Raw men,** who form a second unit and rise later; more realistic, many small units. **C. The place's best tier only:** high units must go to great towns | A | `ISettlementSupply.TroopTier` |
| **R4. Wounded** | **A. May be left at a depot** to heal and be fetched. **B. Always travel with the party,** as in the game | A | Aftermath's healing speed |
| **R5. A depot falls** | **A. Half of the healthy get away,** the wounded are lost. **B. All are lost.** **C. All get away** | A | Prisoners, with Aftermath |
| **R6. Broken warbands** | **A. Scattered men return** by themselves, to half the unit's old strength; victories bring more. **B. They only fold together** (as now): losses last until you recruit. **C. They return to full strength:** raiders never really lose | A | Recruitment F1 |
| **R7. Hired companies** | **A. Refill slowly while paid,** leave after 7 unpaid days. **B. Never refill;** hire a new company. **C. Refill at once for a fee** | A | Wages |

### Units for AI lords (§1)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **L1. Who gets lasting units** | **A. Lords and garrisons:** enemies have units with names and history, and Battle AI and Auto-resolve can treat both sides alike. **B. Lords only:** smaller saves, sieges against nameless garrisons. **C. Nobody; units are worked out on the spot:** nothing saved, no history. **D. Only lords the player has fought** | A in the end; C until a real save and load has worked | Battle AI, Auto-resolve, save size. Off by default |
| **L2. How often they are checked** | **A. Once a day and after battles.** **B. Whenever a roster changes,** as for the player: exact, dearer, and nobody sees the difference | A | Speed |
| **L3. Whose promotion rules they follow** | **A. The game's, for now.** Player and lords improve at different speeds. **B. Ours:** fair, but wars and economy need new balancing | A now, B after the player's rules have been tuned | Balance, Campaign manager's warning about snowballing |
| **L4. What is saved** | **A. Every unit.** **B. Only units with a history worth keeping,** the rest worked out anew. Much smaller, but a unit may change its name after loading | A; B if saves turn out too big | Save size |

### Recruitment (logic, §4)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **F1. How warbands come** | **A. By fame:** victories raise it, defeats lower it, it fades. Bands turn up after big battles and sometimes by chance. **B. By clan tier alone:** steady and predictable. **C. Only after battles** | A, with some days between bands | Balance of early growth |
| **F2. Whose culture decides the ways** | **A. The player's clan** decides how men come, the place who they are. **B. The place:** an outlaw in the Empire drills like the Empire. **C. The kingdom served** | A | Choice of culture at the start |
| **F3. Mercenary service** | **A. A way of its own:** companies are cheaper and come a tier earlier, but there are no levies, which belong to landholders. **B. Only a discount.** **C. No difference** | A | Kingdom rules |
| **F4. Volunteers one by one** | **A. Stay at every tier.** **B. End once units can be raised:** cleaner, but strands anyone far from home. **C. Come only as small bands** | A | `VolunteerModel`, which has no owner yet |
| **F5. The steps** | **A. Clan tier opens each way** (table in §4). **B. Renown in small steps,** without thresholds. **C. Everything open at a price** | A | Pace of the whole game |

### Followers (§3)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **C1. Finding them** | **A. A list of everyone,** nearest first (built; it also names what each is best at). **B. The list reaches further with renown:** more to discover, harder at the start, when followers matter most. **C. As A, and it can be searched by role** (scout, surgeon, captain...) | C | Nothing |
| **C2. Price** | **A. 35% at tier 0, rising to the normal price** (built). **B. By skill:** beginners almost free, masters at full price. **C. A share of loot instead of gold** | A; B if good followers prove too cheap | Early gold |
| **C3. Limit** | **A. 5 above normal at every tier** (8 at tier 0 is *decided*). **B. The extra shrinks with tier,** as units take over. **C. No limit, but each asks a wage** | A | The follower's role later in the game |
| **C4. Events** | **A. Rare chance meetings,** at most one every few days, likelier for small clans. **B. Only at fixed moments** (after a battle, in a village). **C. None** | A, with B's moments making them likelier | The game's incident system |
| **C5. Quests** | **A. A favour instead of gold:** the follower joins free and starts loyal. **B. Gold and a favour.** **C. None** | A | Writing and quest screens; the largest piece of work here |

### Promotion (§6)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **P1. Who rises** | Automatic, asking only at forks (*decided*). Drilled units rise whole, warbands by small groups (built) | As built | Everything below |
| **P2. When arms are short** | **A. The whole unit waits.** **B. As many rise as can be armed,** and the unit splits. **C. All rise with poor arms** | A for drilled and levied units, B for warbands | `IUnitArms`; until Gear publishes it, gold and horses decide |
| **P3. Places to train** | **A. By place:** castle and town drill faster than the field, better places faster still. **B. A training ground to build and pay for.** **C. Everywhere the same** | A, with B later through Technology | Depots, `ISettlementSupply` |
| **P4. Warbands with better arms** | **A. Better arms lift a unit's gear but not its troop type.** **B. They lift the troop type too:** loot makes champions. **C. No effect** | A | Gear's stocks per unit |
| **P5. Unit trees** | **A. The game's troops as steps,** each with its needs. **B. New trees with new troops:** what was asked for in the end, but needs art and balance. **C. No trees** | A first, then B | Technology, Gear, Assets |
| **P6. Decline** | **A. None:** training never falls except through newcomers. **B. Idle units get rusty.** **C. A unit that sinks far below its gear tier drops a tier** | A | Upkeep of large standing armies |

**Decide first:** R1 (depots or instant), L1 (lasting units for lords) and F1 (how warbands come). Most of the rest follows from them.
