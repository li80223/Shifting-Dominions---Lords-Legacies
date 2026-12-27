# Campaign manager: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the user's rules, git and handing over are there and apply here.

Module `OverhaulCampaignManager` is to be the "dungeon master" that keeps a campaign from converging: factions from rebellions, saviour armies, disease and raiders. It is not the *manager session*, which coordinates the project.

**In the game it is a skeleton, version 0.0.1:** it loads, writes one log line and changes nothing. It holds a watch-only recorder, **off by default**, which **the owner chose to try in a test campaign** on 2026-12-25 (installed on their PC, not run yet; steps in [TESTING.md](TESTING.md)). The decision rules are written and tested offline (2026-12-24), but nothing connects them to the game. It has never run there. **Don't connect a tool to the game until the user says so.** Design choices are open: DESIGN.md §15.

## Where to start

1. `REQUEST.md` in the project root, items 7 and 6.2: the user's own words. It is on the owner's PC only; without it, go on to the next one.
2. [DESIGN.md](DESIGN.md): §1 what the user asked, §3 what the game already has, §7 what we need from others, §8 the campaign log, §9 the line with Technology.
3. [Tuning.cs](src/Rules/Tuning.cs): every number, with its meaning. All are guesses.

| To change | Look in |
|---|---|
| Any number | `src/Rules/Tuning.cs` |
| How the balance of power is measured and judged | `src/Rules/World.cs` |
| When a player counts as unable to recover | `src/Rules/Player.cs` |
| What the rules may know of the campaign | `src/Rules/Snapshot.cs` |
| How long something must be wrong before it counts | `src/Rules/Latch.cs`, `Diagnosis.cs` |
| A tool: causes, target, sign, size, price | `src/Rules/Catalogue.cs` |
| Budget, pauses, how one idea is picked | `src/Rules/Pacing.cs`, and the hard limits in `Events.cs` |
| The weekly turn, stages, the switch | `src/Rules/Director.cs` |
| How a sickness runs | `src/Rules/Sickness.cs` |
| The recorder: what it measures and writes; how it reads the game | `src/Rules/Recording.cs`; `src/Game/` |
| What is saved | `src/Rules/Save.cs`, `HistoryStore.cs` |
| A logged event and its text format | `src/Rules/History.cs` |
| Loading | `src/SubModule.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling. In the game only the recorder calls them, and only the measuring part.

## Build and check

From the project root:

```powershell
dotnet run --project CampaignManager\tests
powershell -NoProfile -ExecutionPolicy Bypass -File CampaignManager\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File CampaignManager\load-check.ps1
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `150 passed, 0 failed`, exit code 0 |
| Toy campaigns: `dotnet run --project CampaignManager\tests -- sim` | No | Tables, about half a minute. Nothing to pass; compare with DESIGN.md §16 |
| Build | Yes | Lists `OverhaulCampaignManager.dll` in `CampaignManager\build`, exit code 0 |

| Load check, after the build | Yes | `... methods prepared, 0 failed`, exit code 0. Every game member the code uses exists; nothing is started |

- The build doesn't need `Contracts`, because there is no `bridge/` yet. It needs neither Harmony nor War Sails.
- Game somewhere else: set `$env:GameFolder = '<path>'` first.
- There are no Harmony patches, so `tools\patch-check.ps1` has nothing to test.

## What must stay true

- **It changes nothing in the game.** No behaviours, models, patches or saved data until the user lets a tool be connected.
- **`Director` never acts itself.** It returns orders. *Off* and *Watch* give none for new events, and the tests compare both worlds.
- **Chance comes from `Roll`,** never from `Random`, or loading a save would bring another event.
- **A tool, plan or stage is never renamed:** saves name them. New ones go at the end.
- **We own no game model.** Loyalty, raids and settlement wealth are Technology's; party movement and AI are Map's; men and rosters are Units'; sickness and healing are Aftermath's. Ask through a contract.
- **Every event has a true cause, and a sign before it.** State in a cause only what the snapshot shows. `Limits.WhyNot` refuses an event without a cause.
- **The player never dies of a disease we start.** Our suggestion; the user hasn't answered yet.
- **The story comes first.** Technology says how many powers the era calls for. We don't resist a story that wants unification.
- **The module works alone.** Only a later `bridge/` may use the contracts library.
- **Keep the user's requests and our suggestions apart** in DESIGN.md. Most of it is suggestion.

## Traps

- **At `OnGameInitializationFinished` a new campaign has no `UniqueGameId` yet.** Open files at `OnSessionLaunchedEvent`.
- **A `CampaignBehaviorBase` may leave a trace in the save.** The recorder listens to `CampaignEvents` directly instead.
- **In fast mode a game year has 24 days, not 84.** The rules count in days of a normal year. Convert with `Calendar` where the snapshot is made and where orders are carried out, and set `Director.Warning` from it.
- **A kingdom without land is dissolved** as soon as it loses its last settlement, unless `CanKingdomBeDiscontinuedEvent` says no. A new one must hold land from its first day.
- **A rebel clan without land loses its heroes.** The game kills them while `IsRebelClan` is true.
- **`CreateKingdom` passes on the founder's wars,** all of them.
- **All incidents share one pause** of 8 to 15 days, the game's and ours. An incident is no way to announce something on a given day.
- **The game's own log forgets** most entries after 7 days.
- **`CampaignLog.EventReported` is static.** Stop listening when a campaign ends, or the next one is written into the old history.
- **The history format:** new fields go at the end of a line, and a kind of event is never renamed, or old saves lose their meaning.
- **StoryMode and SandBox haven't been read** and need the user's yes. What the main quest does to kingdoms is unknown.
- **The version** stands in `SubModule.xml`, the project file and the log line in `src/SubModule.cs`. Change all three.

## When something around it changes

When `Contracts/` or a neighbour's design changes, run both commands above and check that these sections still fit:

| Changed | Read again |
|---|---|
| `CampaignEvent`, `ICampaignHistory`, `IStory` or `ISettlementPressure` in `Contracts/Contracts.cs` | DESIGN.md §7 and §8, `src/Rules/History.cs`, `HistoryStore.cs`, `Snapshot.cs` |
| Technology's story branches or loyalty | §5.1, §9 |
| Units: stored units for AI lords | §5.2, §7 |
| Aftermath: sickness | §5.3 |
| Map: parties, bandits, raids | §5.4, §7 |
| Auto-resolve: who wins simulated battles | §7, §11 |

## Good next tasks

| Task | Ask the user first? |
|---|---|
| `bridge/`: publish `HistoryStore` as `ICampaignHistory`, fill `StoryView` from `IStory` | No |
| Agree the line in DESIGN.md §9 with Technology, above all the 40% rule | The user decides whether the land may be united |
| Read the first report from the owner's test campaign and check it against the game (DESIGN.md §17) | No |
