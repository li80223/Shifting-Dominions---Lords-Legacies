# Map module: guide for AI agents

Read the root `AGENTS.md` first. It has the rules, git, setup and handing over; this file covers only the Map module.

**What it does.** The campaign map is split into 6,235 painted blocks of about 2 hours' travel. Land parties, the player's and the AI's, cross from block to block and can't turn back halfway. The AI plans, scouts, hides and chases in blocks. The player gets a list of who shares their block.
**Written but not used in play:** rules for stances, ambush, attack, harass, knowledge, sneaking, scout detachments, big armies and battles in stages (`src/Rules`, `DESIGN.md` §5 and §6).
**Not built yet:** anything that puts those rules into the game, player control of stance and scouts, and block rules at sea or for landing.
**State:** v0.4.2 passes every offline check and has never been run in the game.

| Folder | What it is |
|---|---|
| `RegionMovement/` | The mod. `ModuleData/regions.json` is the painted map it loads |
| `RegionMapCheck/` | A small read-only mod that proved our reading of `navmesh.bin` matches the game (run in game 2026-12-21: match). Needed again only if a game update changes the map |
| `RegionPainter/` | The web page the user paints blocks in (`index.html`), and the map it draws (`map.json`) |
| `DESIGN.md` (root) | How the game works, our design, the user's decisions, and what each version changed |

## Where to start

1. `DESIGN.md` §4, "Build order": milestones 2 and 3, then v0.4.0 to v0.4.2. This is what exists today. §2 is the wider plan, and parts of it were built differently.
2. `src/SubModule.cs`: loading, patching, the main-thread update and the report files.
3. `src/RegionMover.cs` and `src/MovementPatches.cs`: how a party moves.

| To change | File in `RegionMovement/src` |
|---|---|
| How a crossing runs: legs, timing, giving up | `RegionMover.cs` |
| Which parties are controlled; the movement patches | `MovementPatches.cs` |
| Route choice and its cost | `RegionRoute.cs` |
| Blocks, borders, walkable ground, stopping places | `RegionMap.cs` |
| Lookout, camouflage, catching and guarding: formulas and numbers | `Scouting.cs` (`ScoutingRules`) |
| Each party's stance, scouts and time in its block | `PartyStates.cs` |
| What the AI sees, chases and avoids; its distances | `AiAwareness.cs`, `BlockDistances.cs` |
| Scouts protecting friends from bandits | `ScoutGuard.cs` |
| Who is in which block, events, engage rules (the API for other features) | `BlockEncounters.cs` |
| A new action on a party (ambush, for example) | `BlockActions.cs` |
| The player's block list and Ctrl+B | `BlockPrompt.cs` |
| Planned rules, unused in play; every number and switch is in `PlanSettings.cs` | `Rules/` |
| Telling other modules about battles, off by default (`PlanSettings.PublishBattles`) | `BattlePublisher.cs`, `Rules/StagedBattle.cs` (`BattleBook`), `../bridge/` |
| Reading the files; the text of the report | `RegionFile.cs`, `NavMeshFile.cs`, `RegionReport.cs` |

`tests/Program.cs` checks the map, routes and crossings; `tests/AwarenessChecks.cs` checks scouting and dangers. `ActionChecks.cs`, `ScoutChecks.cs` and `BattleChecks.cs` check the planned rules. `bridge-check/` checks the bridge.

## Build, test, check

From the project root, in PowerShell, in this order. All of them need the game with War Sails; steps 1 and 3 also need the Harmony mod. Only the bridge (below) uses `Contracts`. Step 2 reads `$env:GameFolder`; if it isn't set, run `. .\tools\setup.ps1` first (`SETUP.md`).

```powershell
dotnet build RegionMovement\src -c Release -o RegionMovement\build
dotnet run -c Release --project RegionMovement\tests -- "$env:GameFolder\Modules\NavalDLC\SceneObj\Main_map\navmesh.bin" RegionMovement\ModuleData\regions.json
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll RegionMovement\build\RegionMovement.dll -Steps "RegionMovement.MovementPatches.Apply,RegionMovement.AiAwareness.Apply,RegionMovement.AiAwareness.ApplyDistances,RegionMovement.ScoutGuard.Apply"
```

A pass, with exit code 0 each time:
1. `0 Error(s)`. One warning, MSB3277 about `System.ValueTuple`, is expected.
2. The last line is `ALL PASSED`.
3. Four `OK` lines, then 11 patched methods.

Only if you change the bridge, `BattleBook` or the battle settings in `Contracts` (build the contracts and step 1 first; to use a contracts build from another folder, add `-p:ContractsDll=<path>` to both commands; the last line is `ALL PASSED`):

```powershell
dotnet build RegionMovement\bridge -c Release -o RegionMovement\build
dotnet run -c Release --project RegionMovement\bridge-check -- RegionMovement\build\RegionMovement.Bridge.dll
```

Only if you change `RegionMapCheck` (the second command ends with `ALL PASSED`):

```powershell
dotnet build RegionMapCheck\src -c Release -o RegionMapCheck\build
dotnet run -c Release --project RegionMapCheck\tests
```

## What must stay true

- **Patched methods.** The 11 that step 3 lists belong to this module. If you add one, tell the manager, who keeps the list in `MODULES.md` §1. A new `Apply` step goes into `SubModule.cs` and into the step 3 command.
- **Threads.** The game runs party movement and AI decisions on many worker threads at once. Code that `MovementPatches`, `AiAwareness` or an engage rule calls must not change shared data, show messages or raise events. Search buffers are one per thread. Shared tables are replaced whole, never edited. The header comments in `BlockEncounters.cs` and `PartyStates.cs` say what is safe where.
- **Errors must not reach the game:** one there can close it. Patches that do real work catch their own errors and let the game's behaviour stand. The short ones without a catch (`TargetPostfix` and the two distance postfixes) must stay too simple to fail.
- **Saves.** Nothing is written to saves. All state starts afresh on load, so a save should stay playable without the mod (not tested). If you need to store something, keep that true (`DESIGN.md` §3).
- **Walkable ground.** Parties can walk only on `RegionMap.Walkable`. `OpenLand` also counts the ground under towns and castles, because the painter does. Use `Walkable` for anything about movement.
- **The user's decisions** are in `DESIGN.md`, marked "decided" or "user decisions": block size and territories (§2.1), crossings that can't be called off (§2.2), and pausing only for hostiles, spreading parties out and the AI's reach of one block (§4, milestone 3). Don't change them without asking.
- **Tuning numbers** are first guesses, to be tuned from play. Scouting numbers are in `ScoutingRules`, movement and danger numbers at the top of `RegionMover`.

**The painted map is the user's own work.** They paint in `RegionPainter`, which saves to a private database behind their own copy of the page. `regions.json` is an export of that: a block and a territory number for each of the map's 20,848 faces. Block names and notes exist only in the database.
- Never edit `regions.json` by hand, and ask before replacing it. The tests expect its present numbers (6,235 blocks and so on), so a new map means updating them.
- You can't reach the database from this repository. If the map must change, ask the user to paint it and to give you dumps of its `assign` and `terr` collections, one JSON object per line. With those saved as below, this writes a new file for comparison and leaves the real one alone:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File RegionMovement\tools\Export-Regions.ps1 -AssignList RegionMovement\build\assign.txt -TerrList RegionMovement\build\terr.txt -MapJson RegionPainter\map.json -Out RegionMovement\build\regions.json
```

## Traps

- **Run the patch check in its own process,** as written above. Run directly in your shell, it locks the built DLL, so the next build fails, and leaves you in the game's folder.
- **War Sails is required,** though `SubModule.xml` marks it optional: the blocks were painted on its map. Without it the mod shows a red message and does nothing.
- **Most town and castle blocks can't be walked on.** The gate stands in the block next door. Routes that ignore this strand parties.
- **Land and sea faces overlap.** A position means one face only together with its land or sea flag.
- **Moves are in single precision.** A move of exactly the distance left can come to nothing and freeze the party for hours, hence `RegionMover.StopShort`.
- **War Sails has its own distance model,** loaded after ours. That is why `ApplyDistances` runs later than the other patches.
- **The version is still 0.4.2,** though the code has grown since 0.4.2 was installed: the added rules are unused, so it plays the same. Raise it with the first change that plays differently.
- **The version is in two files:** `src/RegionMovement.csproj` and `SubModule.xml`.
- **The tests list their source files by hand.** Add a new rule file to `tests/RegionMovement.Tests.csproj`, and keep game types out of it. Files in `src/Rules` are picked up by themselves.
- **The built DLL contains the commit id,** so its hash changes with every commit. Compare versions, not hashes, with an installed copy.
- `NavMeshFile.cs` exists in both mods. Keep the copies the same apart from the namespace.

## In the game

Everything is untested there: movement, the AI, the block list, loading a save, and speed with every party on the map. The offline tests don't cover the patches' behaviour, the block list, Interact, trips to ports or the error handling. Steps, messages and report files are in `RegionMovement/TESTING.md`. The user runs the game.

## Next tasks

The user wants no new features here until they have tested the mod.

| Task | Needs their yes? |
|---|---|
| Read the reports after the first test and fix what they show | No, but installing the fix does |
| Record abandoned crossings in a report file. Stuck parties leave no trace today | No, but installing it does |
| Measure in the game what the patches cost per frame | Yes, it needs a test build and a run |
| Merge each town's or castle's block with its gate's block | Yes, it changes their map |
| Let parties with ships choose the sea when they could also walk; stop lords hunting lords they haven't seen (`AiEngagePartyBehavior`) | Yes, after the test |
| Put the planned rules into the game, in the order at the end of `DESIGN.md` §6. Stance must then be saved, and the contracts module becomes an optional dependency in `SubModule.xml` | Yes, new features |
| Multi-stage battles. No module owns them yet; see `STATUS.md` | Yes, and the manager must settle the owner |
