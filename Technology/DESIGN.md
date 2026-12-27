# Technology: settlements, economy and development

Module id `OverhaulTechnology`, folder `Technology/`. Core module: it must work on the normal game alone.
Status 2026-12-24, v0.0.1: the planned **rules are written and tested offline** (sections 4 to 7), but nothing uses them: in the game the module writes one log line. Section 14 lists the alternatives, section 15 what a ten-year simulation shows. Everything is our suggestion unless section 1 says the user asked for it.
Claims about the game come from the approved decompiled v1.5.7 code and the game's own data files. Nothing has been seen in the game.

## 1. What the user asked for

From `REQUEST.md`, items 6, 4.5, 5.3 and 7:

1. The world starts in "a little bit of a golden zone": lots of equipment, lots of troops.
2. War raises devastation and lowers prosperity and technology. Technology "will be lost".
3. Events manage this history, "so that it's relatively fixed". A few states of the map each lead to one story branch or another.
4. Emergent factions or unification can happen, but overall the world ends up poorer.
5. Technology is **per settlement**: it lets a place manufacture or repair things.
6. It decides which troop trees are open, and it is "a big determinant" of equipment.
7. Workshops stay, but are run from a UI instead of by walking in. They create demand, goods and consumption, which traders move.

## 2. In short

- Each settlement gets numbers the game doesn't have: **craft** and a **ceiling** on it in five fields, and **devastation**.
- War lowers craft. Peace brings half of it back; the other half is gone unless the story returns it.
- The game's own prosperity, hearths and loyalty stay the game's. We push them, and never replace them.
- Three times in a campaign the module looks at the map and picks a story branch.
- Workshops' needs start to count in prices. The game's caravans then follow by themselves.

## 3. What the game does today

**Prosperity and hearths**

| Fact | What it means for us |
|---|---|
| Towns start with 1,700 to 5,600 prosperity (half above 3,400), castles 420 to 1,100; villages with 100 to 825 hearths | The golden age needs no change here |
| Prosperity moves a few points a day: housing helps poor towns and holds back those above 6,000; food, loyalty, buildings, policies and perks do the rest | `SettlementProsperityModel` is the place to push |
| It also decides demand, food eaten, taxes, town gold, workshop prices and how much the AI wants a place. Dozens of quests change it directly | It is **wealth**. It can't also stand for technology: a good harvest would teach smiths |
| A full raid costs a village about 40% of its hearths. It then lies looted until it heals | There is no lasting scar |
| A captured town loses prosperity by the attackers' numbers: 12% for 300 men, 17% for 1,200. Mercy halves that, devastation adds half. It also loses loyalty (15 or 30) and some building levels | An event tells us which of the three it was, for AI lords too |
| The game has no devastation value | We need our own |

**Who makes gear**

- Every town has four workshops and a hidden fifth, the **artisans**. They already make all five grades of weapons, bows, shields and horse gear, and armour up to the best, in every town, all campaign long. This is the single biggest thing in the way of "technology per settlement".
- The smithy and the wood workshop make all five grades too.
- A town makes only items of its own culture or of none. If there are none, anything goes.
- Castles have no market and no workshops. Villages make raw goods and food.
- Making arms moves no money: the game pays workshops only when both input and output are trade goods. A smithy earns from its tools alone.

**Prices and trade**

- Price follows demand divided by stock. Trade goods range from 0.1 to 10 times their value, but **arms and armour only from 0.8 to 1.3**. Scarcity can hardly be felt.
- Demand comes from prosperity alone. A smithy doesn't raise the demand for iron; it only empties the shelf.
- Caravans pick towns by price differences, divided by days of travel. Villagers carry their village's goods to one town.
- A village stops producing when its store holds one and a half times what it should. So late villagers mean less production.

**Workshops and the player**

- In the code we may read, a workshop is bought, sold or changed **only by talking to someone**: its worker or its owner.
- The clan screen lists your workshops, uses the warehouse and has a *manage* button. What that button offers isn't known; its library hasn't been read. A town menu opens the warehouse.
- The actions behind it (buy, sell, change production) are public methods, so a UI can call them.

**Rebellion:** the game starts one when loyalty is very low and the militia is at least 1.4 times as strong as the garrison. Loyalty is the lever.

**Time:** a year has 84 days, or 24 in the game's fast mode.

## 4. Settlements: the first rules

All numbers are in `src/Rules/Tuning.cs` and are guesses.

### Craft
Craft is the gear tier a settlement's people know how to make, from 0 to 6. There are five: **smithing, armour, bows, horses and building** (undecided: or one for all). The table gives the average; a town's speciality starts half a tier higher.

| | At the start | By |
|---|---|---|
| Town | 4 to 6 | Prosperity; about half can make tier 5 |
| Castle | 3.5 to 4.5 | Prosperity |
| Village | 1 to 2 | Hearths |

What it can really make is craft reduced by devastation: a town with craft 5 and half in ruins makes tier 2. It can **mend one tier above** what it can make.

### War

| Blow | Devastation | Craft lost |
|---|---|---|
| Village raided to the end | +50% | 0.2 |
| Its town or castle | +5% | none |
| Besieged, but held | +10% | none |
| Taken, mercy shown | +15% | 0.1 |
| Taken and pillaged | +35% | 0.5 |
| Taken and devastated | +60% | 1.2 |
| Rebellion | +20% | 0.2 |

Percentages are of what still stands, so repeated blows never reach 100%. The loss is an average: raiders take mostly horses, a sack mostly armourers.

**Slow losses, per day:** hunger 0.004 tiers and a little devastation, trade below a quarter of the usual 0.001, more than half in ruins 0.002. They stop at tier 1.5; raids and sacks don't.

### What can come back
- **Devastation** is repaired in peace: a devastated town is whole again after about 90 days. Near the war it takes four times as long.
- **Craft** returns by about 0.4 tiers a year, only after 14 safe days in a row, below 25% devastation, and only up to the ceiling.
- **The ceiling** drops by half of every loss and never rises by itself. This is what makes the world poorer for good.
- **The story** can raise it (section 5). 
- **Trade** raises it too, by about 0.05 a year on a busy road: at most to a tier below the better town, and never above what the place knew at the start (undecided).
- **A hired master** raises it by half a tier in one craft for 5,000 to 45,000 gold, and may go beyond the start. He must know half a tier more than the pupils (undecided).

In the offline test, with 57 towns that each fall once in 2.5 years (a guess), average craft goes from 5.2 to 4.3 after 5 years and 3.6 after 10. The real number of sieges must be counted in a campaign first.

### What devastation does to the game's own numbers
For a place wholly in ruins; less in proportion:

| Number | Effect |
|---|---|
| Town prosperity | 4 less per day |
| Village hearths | No growth |
| Village production | Halved |
| Workshop speed | Stops |
| Building work | Halved |
| Loyalty | 1 less per day |

The game already takes its own share at the moment of a raid or a capture. We add only what lasts, and never take the same loss twice.

### The golden age
- Craft is high everywhere, and shops start full of good arms.
- We leave starting prosperity alone. More of it would only mean more mouths and hunger.

## 5. History: the story of the world

- **Golden age.** The first year is the same in every campaign.
- **Reviews** after 1, 3 and 6 years look at the map and choose a branch. It stays until the next review, so a lucky battle changes nothing at once.

| Branch | When | Recovery | Powers expected |
|---|---|---|---|
| **Contest** | None of the others | Normal | 5 |
| **Unification** | One realm holds 40% of all towns and castles | 1.5 times | 2 |
| **Breakup** | Nobody holds more than 15% | 0.75 times | 8 |
| **Dark age** | 30% average devastation, or 35% of all craft lost; whoever rules | Half | 4 |

A review leaves the present branch only when the map has moved 3 points past its border (undecided).

`src/Rules/StoryEvents.cs` holds the written events: five each for *Contest* and *Dark age*, four each for the others. They come in a fixed order, at least 20 days apart, and pick their place by rule, not by chance. Each can be answered for free, most also with gold. They change places only; a claimant, raiders or a new power is **asked of the campaign manager**. Nothing shows them in the game yet. Examples:
- *Unification:* the great workshops reopen; the largest realm's towns may relearn half a tier.
- *Breakup:* old provinces want their own lord; tolls grow, caravans shrink.
- *Dark age:* a guild dies out, a town is abandoned, a last master is looking for a pupil.

Player choices use the game's own incident windows, which allow a text, options and effects.
Whether Bannerlord's main quest, which also unites or breaks the Empire, would clash with this is **not known**: its library (StoryMode) hasn't been read. In sandbox mode there is no such quest.

### The line with Campaign manager
We read `CampaignManager/DESIGN.md` §9 and agree with it: **Technology writes the script, the campaign manager directs.**

| Technology owns | Campaign manager owns |
|---|---|
| Which era the world is in, the review dates and the branch | Whether this campaign is still alive and interesting |
| Everything about places: craft, devastation, prosperity, loyalty, output, prices | Everything about people and powers: new kingdoms, rebels, saviours, raiders, epidemics |
| Says that a branch wants a new power, or fewer | Is the only one that makes or helps one, and decides when |

- A simple test for doubtful cases: *does it change a place, or does it create a party or a realm?*
- The campaign manager changes places only through us, with a reason and an end date.
- Without the campaign manager, the game's own rebellions still happen, and our loyalty losses feed them.

## 6. What Units and Gear get

| Question | Answer | Who uses it |
|---|---|---|
| Highest gear tier made here | Craft after devastation | Gear |
| Highest tier mended here | One more | Gear, Aftermath |
| Highest troop tier equipped here | Same as the gear tier, but at least 1 | Units |
| Noble troop tree open? | From gear tier 3 | Units |
| Horses to be had? | A village bound to it breeds them and isn't looted | Units |

- Units decides who can be recruited and Gear what an item is. We only say what a place can supply.
- Today the game gives noble volunteers in villages that belong to **castles**. At the start every castle passes the test. A pillaged castle fails it until it has rebuilt. A poor castle that was devastated never passes again.
- Gear, on its own, works tiers out from prosperity: 3 for a middle town. With this module that town starts at 5. That jump is the golden age, but Gear should know of it.

The rules (`src/Rules/Supply.cs`) also give weapons, armour, bows and siege works apart, and **why** a number isn't higher: never known, craft lost, in ruins, under siege, no horse breeders or looted ones. Under siege, recruits and horses stop; smiths work on (undecided).

## 7. Workshops and trade

**Written as rules** (`Economy.cs`, `WorkshopTrade.cs`), for 20 groups of goods, gear in three grades: plain (tiers 1 and 2), good (3 and 4), fine (5 and 6).
- **Prices:** 20 days' stock gives the usual price, half of that 1.5 times. People buy less of what is dear.
- **Caravans** choose the road that pays best per day. They leave half the usual stock behind and know what others are bringing.
- **Workshops** have recipes with materials, labour and a needed tier. Orders come first, then the player's choice, then what pays best. They pay wages also when idle.
- **Wages:** upkeep every day, and piece wages that rise with the grade (undecided).
- **AI owners** change trade after a month of losses, or when another pays 100 gold a day more (2,000 gold), close without money, and shops reopen when a trade pays. The player's shops are never touched.
- **Craftsmen** stand in for the game's hidden artisans. They use materials and obey the town's tier.
- **The list** for a menu is plain data (`ShopRow`).

### Making only what the town can
A production line runs only if the town's tier reaches the grade it makes. Ordinary goods are never forbidden. This applies to the hidden artisans too.
The workshop model isn't told which line it is asked about, so this needs a patch (section 8).

### Demand that traders follow
The need of the workshops is added to the demand that **sets prices**, not to what the people **consume**. The game asks for these separately (`GetEstimatedDemandForCategory` and `GetDailyDemandForCategory`), so no patch is needed. Iron then costs more where there are smithies, and the game's caravans bring it. Nobody has to route anything.

Also proposed:
- Arms may cost 0.5 to 3 times their value instead of 0.8 to 1.3, so that scarcity is felt.
- Arms makers get paid for arms. This needs care: without it, a town that only makes arms has poor owners; with it, smithies may become too rich.

### The UI

| Step | What | Needs |
|---|---|---|
| **A. Lists** | *Workshops* in the town menu: all workshops here and all of yours, with owner, input, output, stock, profit, and buy, sell, change | Only approved libraries. Units' follower list works the same way |
| **B. A real screen** | One page: goods in and out, prices here and in nearby towns, what the town can't make any more | To **use**: `TaleWorlds.Engine.GauntletUI`, `GauntletUI.Data`, `ScreenSystem` (Combat uses these three already), probably `InputSystem`. Their public signatures are enough to start |
| | | To **read**, only if B gets stuck: `SandBox.GauntletUI` and `TaleWorlds.CampaignSystem.ViewModelCollection`, which hold the game's own clan screen. **Not approved; needs the user's yes** |

The layout files of the game's screens are plain XML in the game folder and need no decompiling.
Talking to the worker stays possible.

### Trade and Map's longer journeys
- One worked route takes 49.9 h with Map against 39.3 h in a straight line: **27% longer**. If that is typical, a caravan makes about a fifth fewer trips.
- **Caravans don't notice.** Map scales its distances so that the AI's limits keep their meaning. So they choose well between towns, but plan with trips that are too short.
- Villagers come later too. Stores fill, and production stops sooner.
- Town food mostly doesn't travel: towns get it from their villages by formula. So longer roads shouldn't starve anyone.
- **Answer:** more goods per trip, or more caravans. Never speed; that is Map's.
- **First measure:** trips and goods per caravan and month, with and without Map. Tuning before that would be guesswork.

## 8. What this module would own

### Game models
Each wraps whichever model is active, as Damage and Units do. War Sails replaces the ones marked *.

| Model | For | In `MODULES.md`? |
|---|---|---|
| `SettlementProsperityModel`* | Devastation on prosperity and hearths | Yes |
| `SettlementLoyaltyModel` | Devastation, story, the campaign manager's requests | Yes |
| `VillageProductionCalculatorModel`* | Devastated villages | Yes |
| `WorkshopModel`* | Speed, prices | Yes |
| `BuildingConstructionModel`* | Slower building | Yes |
| `TradeItemPriceFactorModel` | Price range of arms | Yes |
| **`SettlementEconomyModel`** | Workshops' demand | **Please add** |
| **`CaravanModel`***, **`VillageTradeModel`** | Goods per trip, longer journeys | **Please add** |
| **`SettlementFoodModel`**, **`SettlementTaxModel`**, **`SettlementSecurityModel`*** | Not planned yet, but they belong to settlements and have no owner | **Please add** |
| `RaidModel`* | Only if raids should be slower or loot differ | Yes; may not be needed |
| `SiegeAftermathModel` | Nothing: it holds only the player's gain or loss of the *mercy* trait | Yes; **not needed** |

Others that have no owner in the plan: `VolunteerModel`, `SettlementMilitiaModel` and `SettlementGarrisonModel` (we suggest Units), and `SettlementValueModel`, which tells the AI what to conquer (we suggest Campaign manager).

### Methods
- `WorkshopsCampaignBehavior.TickOneProductionCycleForNotableWorkshop` and `TickOneProductionCycleForPlayerWorkshop`: skip a line the town can't make. Both are private; this is the only patch planned, and it brings in Harmony.

Everything else comes from the game's events: village looted, siege aftermath, siege ended, rebellion finished, daily tick per town.

### Saving
- Kept: craft, ceiling and devastation for 440 settlements, plus the story. Everything else is the game's.
- As a list of short text lines (`List<string>`), like Units. No new types, so a save should open without the module. Not tested in the game.
- Removing the module loses craft, devastation and the story. Prosperity stays as it is.
- Added to a running campaign, settlements start from their prosperity on that day.

### Alone, without the other modules
Works in full on the normal game: gear in shops gets scarcer, places suffer, the story runs. Nobody asks what troops a town can supply, so recruiting stays the game's.

## 9. Contracts

**Since Contracts 0.3.0** `ISettlementTechnology`, `ISettlementSupply`, `ISettlementPressure` and `IStory` exist in `Contracts/Contracts.cs`, which is what counts. Our rules fit all four (`SupplyBook`, `Pressures`, `WorldStory` with `StoryTeller`), but nothing publishes them: there is no bridge.

**Still missing there:**
- The reason for a limit, and old and new values with a change. Our rules know them; `ISettlementSupply.Changed` gives only the settlement.
- A way to hand a story's request (claimant, raiders, new power, fewer powers) to the campaign manager, for example `event Action<string, string, string> Requested` on `IStory`: kind, settlement, reason.
- What "output" means in `ISettlementPressure.Change`. We take it as a share: -0.2 is a fifth less while it lasts.

The first draft was:

```csharp
public interface ISettlementTechnology
{   // -1 = not known, use your own rule
    int GearTier(string settlementId);
    int RepairTier(string settlementId);
    int TroopTier(string settlementId);
    bool NobleTroops(string settlementId);
    bool Horses(string settlementId);
    float Devastation(string settlementId);              // 0 whole, 1 in ruins
    event Action<string> Changed;                        // settlement; main thread
}
public interface ISettlementPressure                     // the campaign manager's draft, which we accept
{   // only for loyalty, prosperity and output; shown to the player with its reason; false = refused
    bool Change(string settlementId, string what, float perDay, int days, string reason);
    bool Devastate(string settlementId, float amount, string reason);   // ours: plague, fire, raiders
}
public interface IStory                                  // the campaign manager's draft, which we accept
{   string Branch { get; }
    float ExpectedPowers { get; }
    bool Protects(string factionOrSettlementId);
    event Action<string> BranchChosen;                   // ours
}
```

All answers are plain lookups in memory, safe from any thread. There is no `bridge/` yet: it comes with the first real answer.

**We need:** from Map, real travel time between two places. From Gear, the tier of an item once it no longer follows the game's. From nobody else anything.
**We report** to the campaign log: craft lost for good, branch chosen, a town that can no longer make a tier.

## 10. Risks

1. **Downward spiral.** Poor towns fall more easily, and get poorer. Brakes: half the craft returns, and towns below 1,500 prosperity grow by themselves in the normal game.
2. **AI lords don't buy gear.** Their troops are always fully equipped, whatever the shops hold. Until Units and Gear cover AI parties, scarcity hits mainly the player.
3. **Counting twice.** Raids and captures already cost prosperity. Quests change it too.
4. **Price rules are touchy.** Demand, stock and caravans feed each other. A small change can empty or flood the map after a year. It must be watched over long campaigns, not days.
5. **Two private methods** are patched. A game update can rename them; `tools\patch-check.ps1` would show it.
6. **Fast mode** has short years. Reviews would come 3.5 times sooner, but damage and repair are counted in days.
7. **Two directors.** Settled on paper in section 5, not yet tried.

## 11. Questions for the user

None of them stops the skeleton.

| # | Question | We suggest |
|---|---|---|
| 1 | May lost technology come back? | Half of it, slowly and in peace. The rest only through the story |
| 2 | How poor should the world get? | Middle towns fall from gear tier 5 to 3 or 4 in ten years; a few stay rich |
| 3 | Should the story branches be fixed dates (1, 3 and 6 years) or a surprise? | Fixed dates, and a message that tells you which road the world has taken |
| 4 | Are these four branches the right ones? | Yes to start with; write the events for *Contest* and *Dark age* first |
| 5 | Should the story also run in a campaign with the game's own main quest? | Sandbox mode first. The main quest later, after reading its library with your yes |
| 6 | Workshops: is a menu with lists enough, or a real screen? | Lists first, a real screen when the economy works |
| 7 | Can the player bring technology back, for example by paying a master smith or protecting a town? | Yes, later: it gives a rich player something to do |

## 12. Build order

Each step can be tried in the game by itself. The rules for steps 2 to 9 are written; joining them to the game is not started.

1. **Watch only.** Count sieges, raids, prosperity, prices and caravan trips for a few years. Change nothing. *Test: read the report; do it with and without Map.*
2. **Settlement state, saved.** Craft and devastation follow the war, shown in the town menu. No effect yet. *Test: raid, look, save, load.*
3. **Devastation counts** in prosperity, hearths, production, loyalty and building.
4. **Workshops make only what the town can.** Shops start full. *Test: sack a town, watch its shop over a season.*
5. **Contract for Units and Gear.**
6. **Workshop lists** in the town menu.
7. **Prices:** workshops' demand, wider range for arms, longer journeys.
8. **The story:** reviews and branches, then the events of two branches.
9. **Campaign manager:** pressure on settlements, new powers on request.
10. A real workshop screen, if wanted.

## 13. Code

| File | Role | Game types? |
|---|---|---|
| `src/Rules/Tuning.cs` | Every number | No |
| `src/Rules/SettlementState.cs` | Craft, ceiling, devastation; what a place can supply | No |
| `src/Rules/WorldStory.cs` | Reviews and branches | No |
| `src/Rules/Workshops.cs` | What a workshop may make, and its demand | No |
| `src/Rules/Options.cs` | Open design questions as switches | No |
| `src/Rules/Knowledge.cs` | Teaching by trade, masters for hire | No |
| `src/Rules/Supply.cs` | Supply tiers, reasons, news of changes | No |
| `src/Rules/Economy.cs` | Goods, prices, consumption, caravans | No |
| `src/Rules/WorkshopTrade.cs` | Recipes, workshops, orders, owners, menu rows | No |
| `src/Rules/StoryEvents.cs` | The written events and who tells them | No |
| `src/Rules/Pressures.cs` | Changes that last a while, from story or campaign manager | No |
| `src/Rules/StateSave.cs` | Text form for the save, version 2; reads version 1. Workshops and orders have a list of their own | No |
| `src/Game/SubModule.cs` | Entry point: one log line | Yes |
| `tests/` | Offline tests | No |

## 14. Options

Written 2026-12-24, so that the owner can narrow things down. **All of it is undecided.** *Built* means tested offline as a rule; nothing is joined to the game. Switches are in `src/Rules/Options.cs`.

### Settlements and technology

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **Crafts** | **Five** (smithing, armour, bows, horses, building): towns differ, a raid costs horses, a sack costs armourers. **One number**: simpler to show, all places alike | Both built (`SplitCrafts`) | Five, shown as one tier with details on request | Gear, Units: which tier they ask for |
| **Lost for good** | **Nothing**: war is a passing nuisance. **Half**: the world gets poorer, places recover. **All**: every sack is final | Built (`LostForGood`, 0 to 1) | Half | How bleak year ten is |
| **Trade teaches** | **On**: a fallen town slowly regains lost knowledge from better ones, at most to a tier below them and to its old level. **Off**: only the story or a master | Built (`TradeTeaches`) | On; it is about half a tier in ten years | It softens "the rest only through the story" |
| **Master smiths** | **For hire** (5,000 to 45,000 gold for half a tier in one craft): a use for a rich player's money. **Not**: the player can only protect | Rules built (`MastersForHire`); the way to hire one isn't | For hire | Gold in the late game |
| **Slow losses** | Hunger, long ruin and lost trade cost craft day by day. Without them only raids and sieges count | Built; set their numbers to 0 to drop them | Keep | Blockades become worthwhile |
| **What a siege shuts off** | **Recruits and horses only**, or gear too | First built, second not | Recruits and horses | Units |

### Economy

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **Gear prices** | **0.5 to 3 times the value**: shortages are felt, trading arms pays. **The game's 0.8 to 1.3**: steady, but scarcity is hidden | Both built (`NarrowGearPrices`) | 0.5 to 3 | Gear, player's income |
| **Hidden artisans** | **Replaced by craftsmen** who use materials and obey the town's tier. **The game's**: every grade in every town, out of nothing, so lost technology is never seen in shops | Craftsmen built as a rule. In the game it takes the patch of §8 | Replace them; without this the module has little visible effect | Gear, the whole idea of technology per settlement |
| **Longer roads** | **Bigger loads**: same caravans, each a richer prize. **More caravans**: more to rob and guard, more parties for the game to move. **Nothing**: less trade | Built (`LongRoads`) | Bigger loads | Map, speed of the game |
| **Goods** | **Groups, gear in three grades** (20), or **every game category** | Groups built | Groups for our rules, the game's categories in its shops | Gear's six tiers must map to three grades |

### Workshops

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **What to make** | **The player picks** a product or lets the shop choose what pays; or always automatic, as in the game | Built | The player may pick | The list |
| **Orders** | Buy or sell gear on order, with a deadline. Gives the player and Units a way to equip men | Built as a rule; who places orders isn't | Player first, Units later | Units, Gear |
| **AI owners** | **Change trade or close** after a bad month, reopen when it pays. Or never change, as mostly in the game | Built | Let them | Towns' character shifts in long wars |
| **Screen** | **Lists in the town menu**, or **a real screen** | The rows are built, neither display is | Lists first | A real screen may need libraries not approved yet |

### Story

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **When the road is chosen** | **Years 1, 3 and 6**: predictable. **By the state of the map at any time**: livelier, but one battle can flip it. **Once, at year 1**: most fixed | First built, others not | Fixed years, with a message | Campaign manager's pacing |
| **How firmly it holds** | A branch may change at each review, or only when the map has clearly moved | Any change built | A small margin (built: `StoryMargin`) | |
| **Branches** | The four of §5, or fewer | Four built | Keep four; events for *Contest* and *Dark age* first | |
| **May an AI realm unite the land?** | **Yes**: a possible ending. **Only the player**: the world stays open | Not built; Campaign manager would enforce it | Owner's decision; until then yes | Campaign manager §12 |
| **Main quest** | Sandbox only, or both modes | Not built | Sandbox first | Reading StoryMode needs a yes |

## 15. What the simulation shows

`tests/Simulation.cs`: 50 towns with 200 villages for ten years. **It isn't the game.** Prosperity, villages, sieges and raids follow simple stand-in rules of ours, so it only shows whether our numbers hold together. Villages are set to produce 15% more than a peaceful world uses.

| After ten years (first of three runs) | Start | Peaceful | Normal | Very bloody |
|---|---|---|---|---|
| Towns taken per year | | about 3 | about 16 | about 23 |
| Wealth | 3,650 | 3,733 | 2,713 | 1,914 |
| Average craft | 5.3 | 5.06 | 4.37 | 3.43 |
| Towns at gear tier 0-1 / 2-3 / 4-6 | 0 / 0 / 50 | 1 / 4 / 45 | 2 / 20 / 28 | 13 / 20 / 17 |
| Price of fine gear | | 1.20 | 2.09 | 2.78 |
| Highest yearly price of food | | 1.12 | 1.75 | 2.76 |
| Workshop profit per day, average of ten years and three runs | | 186 | 179 | 113 |
| Workshops closed in ten years, of 200, average of three runs | | 11 | 28 | 97 |

**What works:** more war means a poorer world; middle towns end at tier 3 or 4 in the normal one; some places recover; no stock below zero, no price outside its range.

**What doesn't, or isn't settled:**
- **The first run was a death spiral.** The very bloody world ended with every town at tier 0. It holds now because slow losses have a floor (a real rule), and because the stand-in world was made kinder: poorer realms wage less war, villages regrow twice as fast, very poor towns grow, and "very bloody" means 1.2 sieges per town and year instead of 1.6. The game may not be so kind.
- **Workshop profits are now modest,** 50 to 200 gold a day as the aim (undecided). They were 500 because of a bug: materials were taken from the market but never paid for. Fixed, with piece wages that rise with the grade, and owners who follow a much better trade. In peace they creep to about 210 by year ten, as materials get cheaper. Many AI owners change trade, over a hundred a year in the normal world: probably too restless.
- **Common gear is dear even in peace** (1.1 to 1.2 times).
- **Longer roads hardly matter here:** about 14% fewer trips than on straight roads, and no clear effect on wealth, with or without an answer. More caravans moved more goods than bigger loads did.
- **The bloodiest run never became a dark age:** at the last review, in year 6, its losses were still under the limit. Either the limits are too high or the last review comes too early.

**Options, normal world, average of three runs**

| Option | Wealth | Craft | Middle tier | Fine gear | Trips |
|---|---|---|---|---|---|
| Suggested | 2,786 | 4.35 | 4.0 | 2.11 | 1,442 |
| One craft | 2,738 | 4.33 | 3.7 | 2.29 | 1,430 |
| All craft comes back | 2,770 | 4.69 | 4.0 | 2.02 | 1,433 |
| No craft comes back | 2,751 | 3.84 | 3.3 | 2.37 | 1,452 |
| Trade doesn't teach | 2,830 | 4.37 | 4.0 | 2.05 | 1,449 |
| Game's gear prices | 2,762 | 4.33 | 4.0 | 1.23 | 1,439 |
| Game's free artisans | 2,716 | 4.37 | 4.0 | 1.13 | 1,460 |
| Long roads, no answer | 2,759 | 4.41 | 4.0 | 2.28 | 1,433 |
| Long roads, more caravans | 2,675 | 4.28 | 4.0 | 2.01 | 1,823 |
| Straight roads | 2,699 | 4.29 | 3.7 | 2.01 | 1,672 |

Small differences are chance: a change to trade also changes which towns get besieged. Clear are only how much craft comes back, and that the game's own prices or artisans hide the loss of fine gear completely.
