# Auto-resolve: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the owner's rules, git and handing over are there and apply here.

Module `OverhaulAutoResolve` will decide simulated battles by the same ideas as played ones: units, armour, training, ground and surprise.

**In the game, version 0.1.0, it changes nothing:** it writes one line to the game's log, and it can watch battles, off by default (*Watching battles*, below). It has never run in the game. The owner agreed on 2026-12-25 to connect the watch, switched off, and to nothing more: **no further step of the game side without their yes.** Installing our modules needs none since 2026-12-26 (root `AGENTS.md`, *Installing a module*).

## Where to start

1. [DESIGN.md](DESIGN.md): §3 and §4 the rules, §5 how they will answer the game, §6 inputs and fallbacks, §8 the options, §12 the build order.
2. [Battle.cs](src/Rules/Battle.cs): the data types, and `IBlows`, the one place where weapons and armour come in.
3. [Tuning.cs](src/Rules/Tuning.cs): every number, with its meaning. Those marked UNDECIDED wait for the owner.

| To change | Look in |
|---|---|
| Any number | `src/Rules/Tuning.cs` |
| Who reaches whom, losses of a round, how men wear down | `src/Rules/BattleRules.cs` |
| Turning losses into the game's hits; a unit's share of them | `src/Rules/HitPlan.cs` |
| A battle from start to end: stages, morale, rout, pursuit | `src/Rules/FieldBattle.cs` |
| What happens when another module is missing or talks nonsense | `src/Rules/Inputs.cs` |
| Whole men for each unit | `src/Rules/UnitLosses.cs` |
| Strength and odds for AI lords | `src/Rules/Strength.cs` |
| Sieges, raids, sea battles (off) | `src/Rules/SpecialBattles.cs` |
| Our losses beside the game's, for the log (off) | `src/Rules/Watch.cs`, `tests/WatchTests.cs` |
| The game's events; copying battles and troops for the watch | `src/Game/BattleWatch.cs`, `src/Game/BattleReader.cs` |
| Reading and publishing contracts | `bridge/Adapters.cs`, nowhere else |
| Example troops; a round and the game's dice | `tests/Program.cs` |
| Whole battles, fallbacks, what must hold for any battle | `tests/FieldTests.cs`, `tests/SpecialTests.cs` |
| The comparison with Damage | `check/Program.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root. The tests compile `Contracts/Contracts.cs` from its source; only the bridge needs `Contracts\build` (root guide) and our own build before it, never at the same time.

```powershell
dotnet run -c Release --project AutoResolve\tests
dotnet run --project AutoResolve\check
powershell -NoProfile -ExecutionPolicy Bypass -File AutoResolve\build.ps1
dotnet build AutoResolve\bridge -c Release -o AutoResolve\bridge\build
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `144 passed, 0 failed`, exit code 0 |
| Check against Damage | No | Nine lines with `ok` in the first table, and `All fights agree.` at the end, exit code 0. The second table uses the figures Damage publishes and doesn't count towards the result; with Damage 0.20.1 all nine agree there too. `-- seeds` shows how near each fight is to its limits with other luck; it decides nothing |
| Build | Yes | Lists `OverhaulAutoResolve.dll`, in `AutoResolve\build` |
| Bridge | No | `0 Error(s)`. Only the watch loads it, when on |

One part of the tests alone: add `-- battles`, `-- strength` or `-- invariants`. `-- tables` prints the figures behind the options in DESIGN.md §8 and checks nothing.

- The check compiles Damage's `src/Rules` and `tests/Loadouts.cs` straight from its folder. If it stops compiling, Damage has changed: adapt the check, not Damage.
- Tests measure speed (a round under 5 ms, a whole battle under 1 s). On a busy PC it can fail for that reason alone; run it again.
- No Harmony patches, so `tools\patch-check.ps1` has nothing to test.

## Watching battles

Off by default. To turn it on, put an empty file `watch-on.txt` into `Modules\OverhaulAutoResolve`, then load or start a campaign (the file is looked for each time). To turn it off, delete it. The module has to be installed first (root `AGENTS.md`, *Installing a module*); for Damage's figures, `OverhaulAutoResolve.Contracts.dll` goes beside the main library, and the contracts module and Damage must be active. Use a new campaign, never one of the person's saves.

Look in the game's log for lines that begin with `Auto-resolve watch`:

| Line | Means |
|---|---|
| `on, it only reads. Damage's figures are asked for` | It started. `aren't there` = without Damage |
| `Field #12, 60 against 50; game: ... ours: ... figures: Damage` | One battle. Two numbers are always defender and attacker. `figures: fallback` = Damage didn't have every pair in time |
| `Field #13 skipped, ...` | Not compared, and why |
| `limit reached` | 500 battles since this campaign was loaded |
| `stopped after an error`, `not started after an error` | Send this line to the module's agent. The game goes on |

No line at all: the file is in the wrong place, or the module isn't active.

## What must stay true

- **The module changes nothing in the game:** no models, patches, save data or `Services.Register`. The watch only reads, and never uses the game's dice.
- **When the watch is off, nothing runs:** no listeners, no bridge, no question to Damage.
- **No static state in `src/Game`:** each loaded campaign gets its own watch.
- **Ours to own:** `CombatSimulationModel` (`MODULES.md` §1). Wrap whichever model is active; War Sails has its own.
- **The module never uses Damage's code.** Only `check/` compiles it.
- **Only `bridge/` uses the contracts,** and Map's `Surprise` level is never turned into rounds, morale or men ready.
- **Nothing in `Inputs.cs` throws or changes the caller's data.** A new input needs a test for missing, impossible and out of range.
- **Same seed, same battle:** use `Dice`, never `System.Random`, in `src/Rules`.
- **We work out averages; the dice are the game's.** `BattleRules.Strike` changes nothing.
- **Both exchanges of a round are worked out before any losses are taken off.**
- **Everything else is our suggestion.** The owner has only decided on connecting the watch.

## Traps

- The game knows a man by party and troop type only, so units of one type in one party share one line in `HitPlan`.
- The two-dimensional arrays in `Tuning.cs` are indexed by the enums `Stage`, `Ground` and `Arm`. Changing their order breaks them without an error.
- A few very strong men may need more than one kill per hit. `HitPlan` then credits others of their side: who falls matters more than by whom.
- `GetSurvivalChance` of the game's healing model also gives experience to surgeons, and `GetSideMorale` fills a store of the game's. The watch must not call either; `BattleReader` works both out itself.
- Sieges and sea battles ask the same model. Pass them on unless `Scope.Ours` says otherwise.
- A plan starts with two rounds of skirmish, in which footmen don't fight. For an ambush set `SkirmishRounds = 0`, or most of the surprise is wasted.
- A side that holds out longer and still loses can lose more men. Test "stronger never does worse" by who wins, not by the losses of each battle.
- In the tests, a static field in one file may be set before those in another. Make lists of troops properties.
- **The version** stands in `SubModule.xml`, the library project, the bridge project and the log line in `SubModule.cs`. Change all four.

## Good next tasks

| Task | Ask first? |
|---|---|
| Run the check after each change to Damage's rules, and report what moved | No |
| Give shooters a sensible number of shots: today they do about 1% of the felling (`DESIGN.md` §10) | Yes, the owner: it changes battles |
| Install the module and run the watch in a new campaign (DESIGN.md §12, step 1, lists what to look for) | Installing: no, but follow the root guide. The person runs the game |
