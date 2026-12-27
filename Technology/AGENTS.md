# Technology: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the user's rules, git and handing over are there and apply here.

Module `OverhaulTechnology` will decide what each settlement can make and mend, how war ruins it, what comes back, how workshops and trade run, and which road the world's story takes.

**In the game it is still a skeleton, version 0.0.1:** it would write one log line and change nothing, and it has never run there. **The planned rules are written and tested offline** (2026-12-24), but nothing uses them. Most choices are undecided. **Don't join anything to the game until the user says so.**

## Where to start

1. [DESIGN.md](DESIGN.md): §1 what the user asked for, §3 what the game does, §8 what we would own, §11 open questions, §12 the build order, §14 the options, §15 what the simulation shows and where it falls short.
2. [Tuning.cs](src/Rules/Tuning.cs): every number, with its meaning.
3. [SettlementState.cs](src/Rules/SettlementState.cs): craft, ceiling and devastation, the heart of the module.

| To change | Look in |
|---|---|
| Any number | `src/Rules/Tuning.cs` |
| An open design question | `src/Rules/Options.cs`; read through `Tuning.Choice` |
| Losing and regaining craft, what a place can supply | `src/Rules/SettlementState.cs` |
| Review dates' logic and story branches | `src/Rules/WorldStory.cs` |
| Teaching by trade or by a master | `src/Rules/Knowledge.cs` |
| Supply tiers, reasons, change news | `src/Rules/Supply.cs` |
| Prices, consumption, caravans | `src/Rules/Economy.cs` |
| Recipes, workshops, orders, owners, menu rows | `src/Rules/WorkshopTrade.cs` (`Workshops.cs` is the older, simpler form for the game's own production lines) |
| Story events, requests | `src/Rules/StoryEvents.cs` |
| Lasting changes to a place | `src/Rules/Pressures.cs` |
| The ten-year simulation | `tests/Simulation.cs` |
| Save format | `src/Rules/StateSave.cs` |
| Entry point | `src/Game/SubModule.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling. There is no `bridge/`: add it only when a contract has a real answer.

## Build and check

From the project root:

```powershell
dotnet run --project Technology\tests
dotnet run --project Technology\tests -- crafts story
powershell -NoProfile -ExecutionPolicy Bypass -File Technology\build.ps1
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `158 passed, 0 failed`, exit code 0; about half a minute, nearly all of it the group `world` |
| Some groups only | No | `0 failed`. Groups: `basics`, `crafts`, `supply`, `economy`, `workshops`, `story`, `world` |
| Build | Yes | Lists `OverhaulTechnology.dll`, in `Technology\build` |

- The order doesn't matter, and `Contracts` isn't needed yet.
- The tests compile `src/Rules` themselves; they don't use the built library.
- Game somewhere else: `build.ps1` takes no arguments, but `$env:GameFolder = '<path>'` before it works.
- There are no Harmony patches yet, so `tools\patch-check.ps1` has nothing to test.

## What must stay true

- **The skeleton changes nothing:** no models, patches, campaign behaviours, save data or `Services.Register`.
- **The user's points** (DESIGN.md §1): a golden start, technology per settlement, some of it lost for good, a world that ends poorer, a story that is relatively fixed. The tests cover these. If a change breaks one, ask the user before loosening it.
- **Prosperity is wealth, craft is technology.** Don't work one out from the other after the start.
- **The game already charges** for raids and captures. Add only what lasts.
- **The line with Campaign manager** (DESIGN.md §5): we write the script and own places; it makes parties and realms. Change that line only together with it and the manager.
- **Speed and distance belong to Map,** recruiting to Units, items and smithing to Gear.

## Traps

- **Two demands.** `GetEstimatedDemandForCategory` sets prices; `GetDailyDemandForCategory` is what people consume. The normal model of the first calls the second, so adding workshops' needs to the second makes the people eat the iron.
- **The hidden workshop.** Every town has a fifth one, `artisans`, that makes every grade of gear. A rule that skips hidden workshops misses most gear.
- **`WorkshopModel` can't tell production lines apart.** It is given the workshop and a speed only.
- **`SiegeAftermathModel` isn't about the town.** It holds only the player's trait change. The losses are in private methods of `SiegeAftermathCampaignBehavior`; use the event `OnSiegeAftermathAppliedEvent`.
- **War Sails replaces** the prosperity, village production, workshop, raid, caravan, building and security models. Wrap the active model; never extend a `Default…` one.
- **A year is 84 days, or 24 in fast mode.** Ask `CampaignTime.DaysInYear`.
- **Gear grades end at 5, tiers at 6.** The best grade (`melee_weapons_5`, `ultra_armor`) holds everything above.
- **Towns' starting numbers** come from the War Sails `settlements.xml` when it is installed (57 towns, 76 castles, 307 villages), otherwise from SandBox (53, 67, 273).
- **`Tuning.Choice` is shared by the whole program.** The simulation runs worlds in parallel, so change it only between batches.
- **The simulation is no proof about the game.** Its wars, villages and prosperity are stand-ins.
- **The save format** only grows at the end of a line, or by new kinds of line. `Branch`, `SettlementKind` and the ids of story events are saved by name: don't rename them once there are saves.
- **The version** stands in `SubModule.xml`, `src/OverhaulTechnology.csproj` and the log line in `SubModule.cs`. Change all three.

## Only the game can show

Nothing to test yet: loading the skeleton proves only that it loads. The first useful run is step 1 of DESIGN.md §12, which counts sieges, raids and caravan trips without changing anything. Never use `save001`.

There is no install script. The module folder would need `SubModule.xml`, and the library in `bin\Win64_Shipping_Client\`. Installing needs the user's yes.

## Good next tasks

| Task | Ask the user first? |
|---|---|
| Keep the design in step when `Contracts/`, Units, Gear or Campaign manager change | No |
| Step 1: a recorder that only watches | Yes: it is the first feature |
| Reading `StoryMode`, `SandBox.GauntletUI` or `TaleWorlds.CampaignSystem.ViewModelCollection` | Yes: not approved |
| Anything else in the build order | Yes |
