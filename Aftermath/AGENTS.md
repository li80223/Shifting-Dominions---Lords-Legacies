# Aftermath: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the owner's rules, git and handing over are there and apply here.

Module `OverhaulAftermath` will decide how long wounded soldiers take to recover and which injuries heroes carry from battle to battle. Repairing gear belongs to Gear.

**In the game it is still a skeleton, version 0.0.2:** it writes one line to the game's log and changes nothing. All rules are written and tested offline, but nothing in the game uses them, and it has never run there. A daily healing log is written too, and switched off (`Choices.LogHealing`, DESIGN.md §13). **Don't wire a rule into the game until the owner says so.**

## Where to start

1. [DESIGN.md](DESIGN.md): §3 and §4 the rules, §5 what we would own, §9 open questions, §10 the build order, §11 every option, §12 what the simulation says.
2. [Tuning.cs](src/Rules/Tuning.cs): every open choice (`Choices`, all UNDECIDED) and every number, with its meaning.

| To change | Look in |
|---|---|
| Any number, or a choice on or off | `src/Rules/Tuning.cs` |
| How many men recover in a day, by care and place | `src/Rules/Healing.cs` |
| How many of the wounded are badly hurt | `src/Rules/WoundedMen.cs` |
| Which injury a hero takes home from a battle | `src/Rules/BattleInjuries.cs` |
| Heroes' injuries and old wounds | `src/Rules/HeroInjuries.cs` |
| Wounded captured or left behind | `src/Rules/AfterBattle.cs` |
| The daily chain; later deaths, unfit men, tiredness, sickness | `src/Rules/PartyAftermath.cs` |
| What goes into a save | `src/Rules/AftermathSave.cs` |
| Tests, and the simulation against the game | `tests/`, `tests/Simulation.cs` |
| The healing log: what it counts and writes | `src/Rules/HealingWatch.cs`, `src/Game/HealingLog.cs` |
| Entry point | `src/Game/SubModule.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root. The order doesn't matter, and `Contracts` isn't needed yet.

```powershell
dotnet run --project Aftermath\tests
powershell -NoProfile -ExecutionPolicy Bypass -File Aftermath\build.ps1
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `101 passed, 0 failed`, exit code 0 |
| Build | Yes | Lists `OverhaulAftermath.dll`, in `Aftermath\build` |

- `dotnet run --project Aftermath\tests -- --table` shows recovery times, the game's against ours. `-- --simulate` runs whole days, seasons and heroes' careers; copy its figures into DESIGN.md §12 when a number changes.
- No Harmony patches, so `tools\patch-check.ps1` has nothing to test.

## What must stay true

- **The skeleton changes nothing:** no models, patches, save data or `Services.Register`.
- **Ours to own:** `PartyHealingModel` (`MODULES.md` §1). Wrap whichever model is active; War Sails has its own.
- **Healing only answers.** `Healing.MenPerDay` is asked for display too and must never change anything.
- **The roster is right about how many are wounded.** We only remember how badly.
- **The game's number means care.** Surgeons, perks and towns are already in it; don't add them again.
- **A hero can always fight:** never below 70%.
- **With the suggested choices a day costs nobody.** Whatever kills, sends home or makes ill stays behind a switch that is off.
- **Everything is our suggestion** until the owner answers DESIGN.md §9. Don't write it up as decided.

## Traps

- A negative number from the game means the party is starving. Pass it on unchanged.
- `WoundedMen.Serious` is an expected number, not a whole one.
- **The game heals captive heroes faster than free ones,** but only up to its limit for the wounded. Pass `captive` to `HeroCare`, or a prisoner heals his injuries best.
- **`ExplainedNumber.Add` is multiplied** by every percentage before it. DESIGN.md §5 says how to answer with our number.
- **Asking the game can change it:** its healing model rolls a die for a starving garrison. Don't ask about garrisons just to log.
- `Choices.Now` is shared. Tests that change it go through `With`, which puts it back.
- **The version** stands in `SubModule.xml`, the library project and the log line in `SubModule.cs`. Change all three.

## Good next tasks

| Task | Ask first? |
|---|---|
| Keep the design in step when `Contracts/`, Damage, Units or Campaign manager change | No |
| Write the `bridge/` for our four contracts (DESIGN.md §7), without registering anything | No |
| Turn on and install the healing log (DESIGN.md §13) | Yes, the owner |
| Step 2 of DESIGN.md §10, healing soldiers | Yes, the owner |
