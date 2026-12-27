# Units: guide for AI agents

Read the root `AGENTS.md` first; its rules apply here and aren't repeated. How the module behaves, and why, is in [DESIGN.md](DESIGN.md).

## What it does

Units (module id `OverhaulUnits`) groups the player's soldiers into lasting units with a name, training and history. It promotes them by itself instead of through upgrade buttons, and lets the player find and hire followers from the settlement menus.

Built but **off** (`settings.txt`, DESIGN.md §1): units for AI lords and garrisons, and warband men who come by themselves. Built as **tested logic only**, called by nothing in the game yet: depots, ways of raising units, follower events and favours, promotion with all needs, unit trees. Nothing changes in battle. By default `IUnits` knows only the main party, the clan's parties and the garrisons of its settlements; for anyone else, and in custom battles, it returns nothing.

## Where to look

Read DESIGN.md §1 (units and rosters) and §6 (promotion), then `src/UnitStore.cs`, the heart of the module.

| To change | File |
|---|---|
| A number: training speed, unit size, prices, days, culture style | `src/UnitRules.cs`, all of them |
| How units form, fill, split, merge, take losses, get ready to rise | `src/UnitStore.cs` (data types in `Unit.cs`) |
| Which soldier belongs to which unit in a battle | `src/BattleRoll.cs`; the game side is `UnitsMission.cs` |
| What is saved | `src/UnitSave.cs`, `SyncData` in `UnitsBehavior.cs` |
| Which parties are followed, and when rosters are read | `src/UnitTracker.cs` (`Followed` and `Follows` must agree) |
| Campaign events, stopping after an error | `src/UnitsBehavior.cs` |
| Paying for and carrying out a promotion, messages, the question where a troop can go two ways | `src/Promotions.cs` |
| Closing the game's own upgrades | `src/UpgradeControl.cs` |
| Follower menu and the unit list | `src/Followers.cs`; hiring price and limit in `FollowerModels.cs` |
| Refilling losses; recruitment; follower search, events, favours; needs of a promotion | `src/Depots.cs` and `Regroup.cs`; `Recruiting.cs`; `FollowerLogic.cs`; `Advancement.cs`. Logic, no game types |
| What is switched on | `src/Switches.cs`; read in `SubModule.cs` |
| Lords' parties | `src/UnitTracker.cs`, *Lords' parties and garrisons* |
| Start-up, models, patches, error files | `src/SubModule.cs` |
| Console commands | `src/UnitsConsole.cs` |
| What other modules see | `bridge/Bridge.cs`, which reads `src/UnitsNow.cs` |

`Unit`, `UnitRules`, `UnitStore`, `UnitSave`, `BattleRoll`, `UnitSketch`, `Switches`, `Luck`, `Depots`, `Regroup`, `Recruiting`, `FollowerLogic` and `Advancement` use no game types. Keep it so: the tests compile exactly these. A new file of that kind must be added to `tests/OverhaulUnits.Tests.csproj` by hand.

## Build and check

From the project root, in this order. The bridge needs the first two builds.

```powershell
dotnet build Contracts -c Release -o Contracts\build
dotnet build Units\src -c Release -o Units\build
dotnet build Units\bridge -c Release -o Units\build
dotnet run --project Units\tests
dotnet run --project Units\tests -- 20000 7
powershell -NoProfile -ExecutionPolicy Bypass -File Units\tools\game-check.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Units\build\OverhaulUnits.dll -Steps "OverhaulUnits.UpgradeButtons.Apply"
```

| Command | A pass looks like | Needs the game |
|---|---|---|
| Builds | `0 Error(s)`. `Units\src` always gives one warning, MSB3277 about `System.ValueTuple`; it comes from Harmony's libraries and is harmless | `Units\src`: game and Harmony. `Units\bridge`: only its result. `Contracts`: no |
| Tests | Last line `213 passed, 0 failed` (more once you add some), exit code 0. The arguments are random steps and seed; try a few seeds after changing the store | No |
| `game-check.ps1` | 9 lines `PASS`, then `0 failed` | Yes |
| `patch-check.ps1` | `OK`, then `Initialize` and `ValidateCommand` of `PartyScreenLogic` | Yes |

The version number is in both `SubModule.xml` and `src/OverhaulUnits.csproj`.

## What must stay true

- **The roster decides how many men there are, the store who they are.** The store never changes a roster to suit itself. Only `Promotions` changes men: roster (`Move`) and store (`Promote`) in the same step, so the next look finds nothing to do. No change may create or lose a man or a wound; the random campaign in the tests checks this.
- **Ours to change** (list in `MODULES.md` §1): `CompanionHiringPriceCalculationModel`, `ClanTierModel` (companion limit only), `PartyTroopUpgradeModel`, and patches on `PartyScreenLogic.Initialize` and `ValidateCommand`. Each model passes everything else on to `BaseModel`, which may be another module's.
- **The player never loses both kinds of upgrade.** If the patches fail or units stop after an error, `UnitsNow.Promoting` is false and the game's own upgrades apply. Every new block on the game's upgrades must check it.
- **Saves:** a plain list of strings, no types of our own, so that the game should load a save without the mod. New fields go at the end of the line, and `Read` must accept lines without them (12 fields at first, 15 now). `Read` ignores the version number in the first line, so changing the meaning of a field needs new code there.
- **Units belong to a party's list too.** In `UnitStore` a unit changes party only through `Drop` and `Put`, and every change marks its party in `_changed`, or readers won't see it.
- **Every move of men between units is told** (`Moved` in `UnitStore`, passed on as `IUnitChanges.MenMoved`). New code that moves men must call it; the random campaign checks that what is told explains every unit's numbers.
- **Men we add ourselves** (`Reinforce`, `Form`, `SendOff`) go into the roster and the store in the same step.
- **New logic stays off** until the owner has chosen (DESIGN.md §10) and it has been seen in the game.
- **It works alone.** Only `bridge/` mentions the contracts, and it may fail to load.
- **Main thread only,** except `UnitsNow`, which hands out finished snapshots. Every change in the store ends with `Publish()`.
- **The user's decisions** are in DESIGN.md §9. Don't change what they fix without asking.

## Traps

- Many things in the game change rosters without raising an event. That is why the module compares rosters with units four times a second instead of trusting events; don't replace it with events.
- A party in a battle is left alone until the battle is over, or the soldiers' links to units go wrong. When `MapEventEnded` fires the parties are still in it, so that handler only takes a note.
- The party screen doesn't ask `PartyTroopUpgradeModel`; only the daily upgrades do. That is why the two patches exist.
- Menus are added on `OnAfterSessionLaunchedEvent`: on the earlier launch event the game's own menus don't exist yet.
- A question opened from another window's button may be lost when that window closes. `Followers.AfterList` waits for it to close.
- `OnPlayerUpgradedTroops` already gives the player skill experience. Calling `SkillLevelingManager` as well for the main party would give it twice.
- The game script makes objects without their constructors, which need a running game. An odd failure there may be the script's fault, not the module's.
- A passing check proves little until it has failed once: break the rule you are testing on purpose, see the test fail, then restore it.

## Not tested in the game

Nothing has run in the game, and the module isn't installed. The steps for the first run are in DESIGN.md §8, for the user to carry out in a new campaign. Least certain: saving and loading, loading without the mod, whether the upgrade buttons are hidden or greyed out, and how the messages and questions look.

Console commands: `overhaul_units.list` shows units; `overhaul_units.check` compares them with the rosters ("Units and rosters agree." is a pass; "in battle, not compared" is not a fault); `overhaul_units.size` tells how many units are kept and how much they add to a save; `overhaul_units.train 0.11` speeds up promotion, for testing only (one step is 0.1, but exactly 0.1 can fall short by a rounding error).

Errors appear on screen in red and in the game's `Modules\OverhaulUnits\Reports\`: `error.txt` (units stopped, or a menu failed; only the latest is kept), `promotion-error.txt` (patches failed), `publish-error.txt` (contracts failed). There is no log of normal running.

## Good next tasks

| Task | Before you start |
|---|---|
| Fix what the first run in the game shows | The user must run it, and agree to the install first |
| Switch on units for AI lords and measure them in the game | A real save and load must have worked first. Expect about 770 KB more text per save |
| Join recruitment, follower events and favours to the game (§3, §4) | The owner's choices in DESIGN.md §10. Their books (`FameBook`, `FollowerBook`) must then be saved in `SyncData` |
| Join depots to the game (§5) | The owner's choice R1. `DepotStore` must then be saved in `SyncData` |
| Read the party screen's own code, to see how it shows closed buttons | The user's yes: that library isn't approved for decompiling |
