# Gear: guide for AI agents

For any coding agent, from any provider. Read the root [AGENTS.md](../AGENTS.md) first: the owner's rules, git and handing over are there and apply here.

Module `OverhaulGear` is about what weapons and armour are: weight, length, balance and quality, how well a single piece was made, and later wear, repair, spares, ranged weapons and smithing.

**On its own it changes nothing in the game,** and only version 0.1.0 has run in it. Version 0.4.1 tells other modules what weapons and armour are like when the contracts module is there, and after each battle writes to the game's log what was asked of it. With Damage it changes hits through the armour table and arrow heads, and bows and crossbows through their speeds. The first test in the game: DESIGN.md §17. What exists and passes offline checks:

- the stats for each use of every item, and for each piece a man carries, with its workmanship. Published through `IWeaponPhysics`; Damage reads it
- a short table of armour pieces whose material the game gets wrong. Published through `IArmourMaterials`; Damage reads it
- how much each spot of a man's armour takes before it is ruined, by material, points, weight for its points and workmanship (DESIGN.md §18). Published through `IArmourToughness`, which needs Contracts 0.3.9 (with an older one only this part is left out, and the log says so); Damage keeps the condition and reports it back through `IArmourWorn`, which we only log
- a list of all weapons and armour, with what each does under Damage's rules
- ranged weapons: draw weight, reloading by mechanism, what a bow does in this man's hands, arrow heads. Published through `IRangedWeapons`, and as factors on the game's speeds through `IRangedPace` (arrow speed already holds Power: never apply both). Damage reads arrow heads since 0.10.0 and the speeds since 0.11.0; aim and breath wait for Combat
- rules for unit stocks, refilling, smithing and loot. Tested, but **not connected to the game**, and everything in them is undecided (DESIGN.md §15 and §16)
- rules for wear, breaking and repair of **weapons. On hold:** the owner put off wear, breakage and repairs on 2026-12-24, and on 2026-12-26 lifted that only for armour in battle. Keep that code and its tests, but don't connect or extend them until the owner says so.

**It doesn't decide** what a hit does (Damage), whether a guard holds (Combat), what a town makes (Technology) or which skill a weapon uses (Skills).

## Where to start

1. [DESIGN.md](DESIGN.md): §4 the four stats, §8 the contract with the other modules, §10 what the owner decided, §11 the build order, §13 what the list shows, §14 and §16 the newer rules as built, §15 the options the owner will choose from.
2. [Weapon.cs](src/Rules/Weapon.cs): how the stats are worked out.
3. [Tuning.cs](src/Rules/Tuning.cs): every number, with its meaning.

| To change | Look in |
|---|---|
| Any number | `src/Rules/Tuning.cs` |
| Weight, length, balance, quality, workmanship | `src/Rules/Weapon.cs`: `PieceStats` for anything, `WeaponStats` adds the kind of weapon |
| What is read from the game's items | `src/Game/Items.cs` |
| Armour pieces with a corrected material | `src/Rules/ArmourTable.cs`; what was left out and why: DESIGN.md §13 |
| How much armour takes | `src/Rules/ArmourToughness.cs`, figures in `Tuning.ArmourTakes`; reading a man's pieces: `src/Game/BattleArmour.cs`; tried on real items: `list/Wearing.cs` |
| Heroes' damaged armour between battles: whose, mending, price | `src/Rules/WornArmour.cs`, saved by `GearSave.cs`; in the campaign: `src/Game/LastingArmour.cs`, with the menu line; its bill: `src/Rules/RepairBill.cs`. Off unless `settings.txt` in the module's folder says `lasting_armour = on` (`src/Rules/Switches.cs`); DESIGN.md §19 |
| Who carries what, safe on any thread | `src/Rules/CarriedArms.cs` |
| Reading the game's weapon slots | `src/Game/BattleArms.cs` |
| When a man is followed, read again and forgotten | `src/Game/GearLogic.cs` |
| What other modules see | `bridge/Bridge.cs`, the only code that uses the contracts library |
| Start-up, loading the bridge | `src/Game/SubModule.cs` |
| Wear, breaking and repair of weapons (on hold) | `src/Rules/Condition.cs` |
| Bows and crossbows; arrows and their stocks | `src/Rules/Ranged.cs`, `src/Rules/Arrows.cs` |
| Bows and crossbows as factors on the game's own speeds (`IRangedPace`); times between shots for the log | `src/Rules/ShotPace.cs` |
| Kinds of arms and what can stand in for what; a unit's stock | `src/Rules/Arms.cs`, `src/Rules/Stock.cs` |
| What a place makes and sells, refilling, loot into spares | `src/Rules/Supply.cs` |
| What can be forged and how well; what a battle yields | `src/Rules/Smithing.cs`, `src/Rules/Loot.cs`; armour and horses: `src/Rules/Spoils.cs` |
| Saving (not connected) | `src/Rules/GearSave.cs` |
| The list: loading the game's items | `list/GameFiles.cs`; the check uses it too |
| The list: soldiers' skills and gear; ranged weapons; arms, supply and loot | `list/Troops.cs`, `RangedList.cs`, `ArmsList.cs` |
| The list: rows, hits, odd items, Damage's three corrections and the armour table before and after, files written | `list/Rows.cs`, `Hits.cs`, `Marks.cs`, `Fixes.cs`, `Report.cs` |

**In the bridge, offer each contract in a method of its own** through `Offer`, and never name a new contract type in `Connect` or in a field of `Bridge`: an older contracts library would then stop everything we offer.

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root, in PowerShell. The build and the check need `Contracts`; build that first:

```powershell
dotnet build Contracts -c Release -o Contracts\build
```

Then, in any order:

```powershell
dotnet run --project Gear\tests
```
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Gear\build.ps1
```
```powershell
dotnet run --project Gear\check
```
```powershell
dotnet run --project Gear\list
```

| Step | Needs the game's files | A pass looks like |
|---|---|---|
| Tests | No | Last line `242 passed, 0 failed`, exit code 0 |
| Build | Yes | Lists `OverhaulGear.dll` and `OverhaulGear.Contracts.dll`, in `Gear\build`. Installs nothing |
| Check: our game side on every real item and on the game's own weapon slots; the armour table against the game's files; the ranged contract asked through our bridge; a kind for every weapon | Yes, with War Sails | Last line `40 passed, 0 failed`, exit code 0 |
| List | Yes, with War Sails | Last line starts with `38 passed, 0 failed`, exit code 0 |

None of them starts the game. The tests and the check compile the source themselves, so they don't need the build first.

- The list writes `weapons.csv` (a line for each use), `armour.csv`, `summary.md`, `fixes.md`, `ranged.md` and `arms.md` to `Gear\build\list`. `--ranged` and `--arms` after `--` also print the last two. They are made from the game's data: keep them out of git. `--outfits` writes and prints `outfits.md`: what the built Troop Armour module changes in bows, armour wear, price and tier, and who wears the heaviest armour. It needs `TroopArmour\build`, which its own `build.ps1` makes.
- To see the three corrections in Damage and Gear's armour table, before and after, on screen too:

```powershell
dotnet run --project Gear\list -- --fixes
```

- For how many blows armour takes from real weapons (DESIGN.md §18; run it after changing any figure):

```powershell
dotnet run --project Gear\list -- --wear
```

- For the table of broken weapons in DESIGN.md §4 (on hold, for tuning):

```powershell
dotnet run --project Gear\tests -- --table
```

- Game somewhere else: `$env:GameFolder = '<path>'` first. It works for all of them.
- There are no Harmony patches here, so `tools\patch-check.ps1` has nothing to test.

## What must stay true

- **Weight, length and balance are what Damage works out itself,** so nothing jumps when Gear takes over. The check compares every use of every item.
- **Workmanship shows in quality only,** never in weight, length or balance. Damage takes it from the game's own modifier, so anything else would count it twice. The tests and the check compare every step.
- **Per use, not per item.** Of 540 items 130 have more than one use, each with its own length and balance. Uses count from 0 in the game's order.
- **Only clear cases in the armour table.** Judge by the name a player sees and by weight against points; ids mislead. An unclear piece keeps the game's material. An empty table must always be fine.
- **Better no answer than a wrong one.** A man's pieces are unknown from the moment one of his slots changes until the next step of the battle. Whoever asks falls back on the plain item.
- **Asking is safe on any thread; reading the game's slots is not.** Read them on the main thread only, and hand out finished copies.
- **Condition is always 1** while wear is on hold.
- **Gear only reads during a battle.** `GearLogic` runs only when `GearLogic.Wanted` is set, which the bridge does.
- **The module works alone.** Only `bridge/` may use the contracts library.
- **An error must not end a battle.** Catch it, log one line and go on without an answer.

## Traps

- **`Stock.TryEquip` returns the promoted men's arms as a stock of their own.** They have left the unit by then. Whoever calls it must `Join` them to the unit the men go to, or back, or they are lost.
- **Use `Stock.Carry` when a unit gets its troop type,** not only `Resize`: it also sets the tier of each kind. Without that a refill goes by the troop's own tier and arms units too well.
- **The list compiles Damage's and Skills' rules straight from their folders,** also changes nobody has committed. If its figures move and you changed nothing, run `git status` and `git log -- Damage Skills` first.
- **Changing `IWeaponPhysics` breaks Damage's build.** Its stopgap implements it and its bridge reads it. The contract, Damage and Gear must change together; `Contracts/` isn't ours.
- **A carried piece's quality can lie outside 0 to 1** (from -0.25 to 1.25). That is on purpose: carried minus plain is always the full workmanship. Limit it yourself where you need to, as the wear rules do.
- **The list works out a blow's energy itself,** the way Damage reads it from the game's hit (`Rows.Blows`). When Damage changes `HitInput.cs`, follow it there, or the list shows old figures and still passes.
- **The list reads `ArmourTable.cs` directly,** not through the bridges, and hands Damage's rule a listed piece the way `Soldiers.cs` does. If Damage changes that, follow it in `Rows.Armours`.
- **The game doesn't say which slot changed,** only that one did. So the whole man is read again.
- **In a missile hit the "slot" is the missile's number.** `AttackCollisionData.AffectorWeaponSlotOrMissileIndex` is a weapon slot only in melee.
- **Soldier numbers are reused** within a battle. A new man replaces the old one's entry; never look one up by number and keep it.
- **An item can't work out its tier without a running game.** The check sets it by hand. The game ignores an override below 1.
- **The game counts tiers from 0,** we count from 1; 0 is a tool or a toy.
- **`Workmanship` has the same order as the game's `ItemQuality`** and is cast by number. Don't reorder it. `ArmKind` is saved by name, but several tables in `Tuning.cs` go by its order: a new kind needs a number in each.
- **`ArmKind` and `WeaponFamily` are two lists.** `ArmKind` is the finer one, for stocks and loot. `WeaponFamily` stays for the wear rules.
- **Two things are called `Carried`-something:** `Rules.Carried` is a line in a save (on hold), `CarriedArms` is what men hold in a battle.
- **"Plate" includes scale and lamellar** in the game's item data. Damage therefore takes plate on body and shoulders for scale, so solid plate there needs a line in the armour table: "plate" to "plate" does change something.
- **`ArmourMade` is cast to `ArmourKind` in the contracts by number, `Spanning` to `Spanning`.** The check compares the names. Damage's own material enum has another order.
- **The version** stands in `SubModule.xml`, `src/OverhaulGear.csproj`, `bridge/OverhaulGear.Contracts.csproj` and the log line in `SubModule.cs`. Change all four.

## Only the game can show

- Whether the bridge finds the contracts library there, and Damage then uses our stats. The log says so: `[OverhaulGear] connected`, and after a battle `battle over` with how often stats were given. Outside the game the same loading calls work under .NET 10; the game brings .NET 6.
- Whether following every man costs anything noticeable in a big battle.
- Whether each way of getting or losing a weapon reaches us: picking up, dropping, a broken shield, the last javelin.

## Next tasks

| Task | Ask the owner first? |
|---|---|
| Four archers' bows and the Imperial Veteran Infantryman's armour (DESIGN.md §15) | The owner chooses, after the first battle test |
| Settle with Damage what stands out since its corrections (DESIGN.md §13, last table) | The owner decides what changes how fights feel |
| Compare the list before and after each change to Damage's numbers, and update DESIGN.md §13 | No |
| Choose among the options in DESIGN.md §15, then change the rules to fit | The owner chooses |
| Connect stocks, refills, loot and smithing to the game, behind a switch that is off (DESIGN.md §16, last part): stocks follow `IUnitChanges.MenMoved` with `Stock.Split` and `Join`. Then publish `IUnitArms` on `Stock.CanEquip` and `TryEquip` | Yes |
| For that, keep our own men count and troop type per unit, and save them: `MenMoved` comes after `Men` has changed, and the old unit may be gone. A whole unit promoted sends no `MenMoved` at all. Units doesn't call `TryEquip` in the game yet (DESIGN.md §8) | With the line above |
| A way to buy arms for a planned promotion: refills only cover what the men are now. Options in DESIGN.md §15 | Yes, the owner chooses |
| Compare the money from a battle with the normal game's, and settle the prices (DESIGN.md §16) | No, but the owner decides the level |
| Off-hand dagger as a test item, with Combat (DESIGN.md §7) | Yes, it waits |
| Wear, breakage, repairs, lasting shield damage | **On hold.** Only when the owner says so |
