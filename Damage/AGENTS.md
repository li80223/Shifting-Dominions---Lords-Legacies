# Damage: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the user's rules, git and handing over are there and apply here.

Module `OverhaulDamage` decides what a hit does to a person in a battle that is played out. Blunt, cutting and piercing hits each follow their own rules, armour wears, wounds bleed and weaken, and heavy blows knock down, disable or knock out. Long weapons do poorly up close. Combat's sprint, breath and pushes also reach the soldiers through it.

**It doesn't do** simulated battles, lasting injuries or new rules for shields, horses, kicks, bashes, horse charges and falls; those keep the game's own damage. Damage to armour is told to Gear, which decides whether it lasts. Version 0.21.1 passes its offline checks, also together with Combat 0.15.1 to 0.16.5 (0.16.2 and newer at the levels Everything and NewGrappling), Gear 0.4.1 and Skills 0.3.1. **Run in the game so far:** 0.13.0 in one large battle, 0.14.0 in two small ones, and 0.19.2 with Combat 0.15.1 in duels. 0.20.0 was played on 2026-12-27; 0.20.1 is installed, not yet run. What they settled is in DESIGN.md §9.

## Where to start

1. [DESIGN.md](DESIGN.md): §1-5 the rules, §7 how they fit the game, §8 the link with Combat.
2. [Tuning.cs](src/Rules/Tuning.cs): every number, with its meaning.
3. [HitRules.cs](src/Rules/HitRules.cs) and [BodyState.cs](src/Rules/BodyState.cs): the rules themselves.

| To change | Look in |
|---|---|
| Any number | `src/Rules/Tuning.cs` |
| What a hit does: armour, wound, blow, gaps, force left after a broken guard | `src/Rules/HitRules.cs`; armour and wear in `Armour.cs`, inputs and results in `Hit.cs` |
| What distance does to a hit | `src/Rules/Reach.cs`; where it is measured: `Where` in `src/Game/HitInput.cs` |
| Knock-down, disabled, unconscious, bleeding, weakness | `src/Rules/BodyState.cs` |
| Lying, getting up early, standing again | `src/Game/Fallen.cs`; times and the two falls in `BodyState.cs`; checked in `check/WithCombat.cs` (`Fallen`) and `check/RealCombat.cs` (`EarlyUp`) |
| How many hits one man needs for another, asked before a blow | `src/Rules/Forecast.cs`, `src/Game/HitsNeeded.cs`; checked in `check/CanHurt.cs` |
| A choice the owner hasn't made | the enums at the top of `src/Rules/Tuning.cs`; compared in `DESIGN.md` section 11 |
| Archery by Combat's spread (`Tuning.CombatAims`; for soldiers `CombatAimsSoldiers`, both on) | `src/Rules/Archery.cs`, `Aim` in `src/Game/StatModel.cs` |
| Damage to armour, and what Gear hears of it | `src/Rules/ArmourWear.cs`, `Soldiers.cs`; `TellAllWear` when the mission ends. Whether it lasts is Gear's switch |
| How open a man was before the blow | `src/Game/Openings.cs` |
| Tired blows, openings (off: `Tuning.TiredBlows`, `Tuning.OpeningsDecide`) | `BlowStrength` and `Opening` in `src/Rules/HitRules.cs`, applied in `src/Game/HitInput.cs` |
| Whether armour stopped a blow, for Combat | `Stopped` in `src/Rules/Hit.cs`, `TryGetLastBlow` in `src/Game/Soldiers.cs` |
| One troop against another, for Auto-resolve | `src/Rules/TroopRules.cs`, kept and worked out in the background by `TroopFigureBook.cs`; `src/Game/TroopBook.cs` |
| Stabs, swings and punches in a hold (off: `Tuning.HoldHits`), and that each counts once | `src/Rules/Hold.cs`, `TryHoldHit` in `src/Game/InjuryLogic.cs`; the check replaces its last step, `Deliver`, because no engine runs there |
| Who is held down in a mount, and what knocks him out | `IsPinned` in `src/Game/Soldiers.cs`, `WouldKnockOut` in `src/Rules/BodyState.cs`; checked in `check/Mount.cs` |
| What is read from the game's hit, items, skills and perks | `src/Game/HitInput.cs`; worn armour in `Soldiers.cs` |
| How our damage gets back into the game | `src/Game/StrikeModel.cs` |
| Stagger, knock-down, knock-out, force left | `src/Game/DamageModel.cs` (it also holds `KnockOutModel`) |
| What throws a rider, dragging him down | `src/Rules/Unhorse.cs`, `src/Game/Saddle.cs`; checked in `check/Riders.cs`. |
| Speed and weapon handling | `src/Game/StatModel.cs` |
| Bleeding over time, holding men down, pushes, messages to the player | `src/Game/InjuryLogic.cs` |
| What other modules see or tell us | `src/Game/Hooks.cs` and `bridge/Bridge.cs`, always both |
| Start-up, installing the models | `src/Game/SubModule.cs` |
| Reports | `src/Game/HitLog.cs`; columns and file names in `src/Rules/BattleReport.cs` |
| Example weapons, armour and duels for the tests | `tests/Loadouts.cs`, `tests/Duels.cs`; weapons by distance in `tests/Distance.cs` |
| The checks with the real Combat and Gear modules | `check/RealCombat.cs`, `check/RealGear.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root, in this order:

```powershell
dotnet run --project Damage\tests
dotnet build Contracts -c Release -o Contracts\build
powershell -NoProfile -ExecutionPolicy Bypass -File Damage\build.ps1
dotnet run --project Damage\check
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `287 passed, 0 failed`, exit code 0 |
| Contracts | No | `0 Error(s)` |
| Build | Yes | Lists `OverhaulDamage.dll` and `OverhaulDamage.Contracts.dll`, both in `Damage\build` |
| Check | Yes | 232 lines starting with `ok`, none with `FAIL`, exit code 0 |

- The tests compile `src/Rules` themselves. The check uses the libraries in `Damage\build`, so **run the build again after every change** or you check old code.
- To measure troop trial time and allocations without the game or SDK, run `pwsh -NoProfile -File Damage\tests\bench-troops.ps1` from the project root. It compiles the current rule files with `Add-Type` and reports three batches for bare melee, mail melee and scale shots.
- `TroopRules` reuses a body and private armour copies within each call. When adding state to `BodyState`, update `ResetForTroopTrial` so the next simulated defender starts fresh.
- Without War Sails the check skips three of the 232 lines; that is not a failure.
- For a table of average damage by weapon, armour and body part, handy before and after tuning:

```powershell
dotnet run --project Damage\tests -- --table
```

- For the tables by distance, and who beats whom at which distance (takes about 20 seconds):

```powershell
dotnet run --project Damage\tests -- --reach
```

- **With an older contracts library,** as the game may have it. A pass is about 46 lines with `ok`, with Gear and Skills 48 or 49. Before contracts 0.3.10 nobody gets up early. A contract newer than that library belongs in a method of its own in `bridge/Bridge.cs`, called through `IfThere`:

```powershell
dotnet run --project Damage\check -- --contracts build\contracts-0.3.2
```

- **With the real Combat module** instead of a stand-in. With Gear 0.4.1 and Skills 0.3.1 too, a pass is 311 lines with `ok` with Combat 0.16.4 and 0.16.5 (one more with `--battleai`), 308 with 0.16.2 and 0.16.3, 307 with 0.15.1. Gear and Skills without Combat: 260. `--level NewGrappling` (or another of its test levels) runs them at that level. Combat may be in the middle of a change, so check which version the output names, or build Combat's last commit in a scratch folder:

```powershell
dotnet run --project Damage\check -- --combat Combat\build
```

- **With the real Gear module** too: add `--gear Gear\build`. Build Gear against the same `Contracts\build` first.


- Game somewhere else: set `$env:GameFolder = '<path>'` first. The build and the check both read it.
- **With the real Skills module's strength:** add `--skills Skills\build`: 5 lines more, or 6 together with `--gear`.
- **With the real Skills module's patches,** which need the older .NET. Build Skills first (`Skills/AGENTS.md`). A pass is one line, `OK   OverhaulDamage.SkillsCheck.Live.Run`:

```powershell
dotnet build Damage\skillscheck -c Release -o Damage\skillscheck\build
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Damage\skillscheck\build\OverhaulDamage.SkillsCheck.dll -Steps "OverhaulDamage.SkillsCheck.Live.Run" -ExtraDirs "Skills\build;Damage\build"
```

- We have no Harmony patches of our own.

## What must stay true

- **We own four game models:** `StrikeMagnitudeCalculationModel`, `AgentApplyDamageModel`, `AgentDecideKilledOrUnconsciousModel` and `AgentStatCalculateModel`. We wrap whichever model was active and pass on everything we don't change. All four are installed, or none.
- **Combat decides whether a guard holds; Damage decides the force left.** That force is taken off **once**, in `DamageModel.CalculateRemainingMomentum`. Never reduce it again in `HitRules`, and leave `DecideCrushedThrough` alone. Reasons: DESIGN.md §8.
- **An attack that went past the guard** is told as `Open`: nothing is taken off its force.
- **Distance is taken off a hit once, here only.** The force already fits the spot that hit (`StrikeModel` for swings, the game's 15% for a stab without the point), so `Reach` changes only the kind of hit and how well it bites. Combat takes nothing off for distance.
- **The module works alone.** Only `bridge/` may use the contracts library. With no answer from Combat, the game's own values stand.
- **A push is not a hit:** no health lost, no hit reported.
- **An error must not end a battle.** Code the game calls catches it, logs it and falls back on the game's rules.
- **The user's decisions:** the five injury cases, bleeding, and long fights at high level but short ones at low level (`MODULES.md` §2). The tests are grouped by those cases. If a change breaks one, ask the user before loosening it.
- **Open questions** (DESIGN.md §11): four choices are still the user's. Keep today's values until they answer.

## Traps

- **The game's rise with skill goes by the weapon's `RelevantSkill`,** never by its class: Skills gives maces and axes another skill. The switch is `Tuning.GameSkillForce`. Bows are apart: theirs goes only when Gear paces the bow.
- **Strength counts once for a bow,** in Gear's answer to `IRangedPace`. Never add Skills' `Change` for `DrawWeight`. Ask for it at every update and keep nothing: a man can be asked about before Skills has him.
- **Arrow speed is force.** The game squares it, so never multiply a real shot by Gear's `Power` too. Only `TroopBook` squares it itself, because no game hit happens there.
- **One hit is several calls.** The game asks for the adjusted armour first, then for raw damage twice: with armour and without. `HitInput` keeps the hit per thread between them. The second question must not roll or log again.
- **The body-part multiplier comes later.** The game applies it after our answer, so we divide by it first. Our rules already count the body part.
- **Working out a hit isn't the hit.** Armour wear and injuries are applied only in `OnRegisterBlow`, once it has happened.
- **Several threads** ask the models. There, use `Soldiers.TryGet` and the hooks only. Engine calls that change a soldier belong on the main thread.
- **Soldier numbers are reused** within a battle. Compare the `Agent` too, and don't touch a soldier marked `Gone`.
- **A forgotten pass-through fails silently** and loses campaign perks. After a game update, look at the first four lines of the check.
- **A melee attack may start with 1.15 instead of 1 left:** the game's bonus for a fully wound-up attack (`heavy_attack_momentum_multiplier`). With Combat's attack rules on, nearly every attack has it. `Tuning.GameWindUpForce` takes it out (DESIGN.md §11 o). The game never tells us the share before the hit, so `HitInput` works it out from the force we gave and the force that comes back: if you change a step between the two, change it there too.
- **The game rounds health up,** so bleeding is saved up and taken in whole points.
- **Without damage, a blow never reaches the engine.** So pushes use the private method `Agent.HandleBlowAux` with 1 damage that nobody subtracts. If an update renames it, `InjuryLogic` plays the fall itself.
- **Falling and rising is one animation.** We slow it almost to a stop to keep a man down, and jump on in it when he gets up early.
- **Never call the game's `GetTotalAnimationDurationWithContinueToAction`:** it follows an animation's sequels and never ends when they lead back. `RiseLeft` in `Fallen.cs` looks at one sequel only.
- **A new method in an old contract breaks everyone who implements it.** Ask for a new interface instead, and use it only in a method of its own behind `IfThere`.
- **The game looks for the best spot of a swing** over 0.4 m of the weapon. `StrikeModel` holds it to the spot that hit, for people only.
- **Combat opens a man while the blow is still landing.** Ask `Openings.Of`, never `Hooks.Open`, or that blow counts as one on an open man.
- **Close quarters begin at 1.2 m here and in Combat** (`Tuning.CloseFullM`, its `Choices.CloseFull`): change both or neither. Enemies never get nearer than 1.11 m, so test close in at 1.15 m, not below.
- **A rider is thrown by his seat, not by the knock-down rules.** `KnockedDown` in `DamageModel.cs` asks `Saddle.Firmness` first.
- **`RoomM = 0` means "not known"** and switches the distance rule off, as for riders. In the check, give a hit its `room`, or it isn't tested.
- **The engine's contact distance seems to start 0.2 m past the grip** (`Tuning.ContactOffsetM`). It is a guess from how the game uses it. Three battles speak for 0.07 to 0.1 m in stabs; swings leave it open (DESIGN.md §9).
- **`check/RealCombat.cs` and `check/RealGear.cs` find the other module's parts by name.** When one is renamed, they crash there and nowhere else.
- **Harmony can't patch in the .NET the check runs on,** so it calls Combat's step itself, after the game's. `tools\patch-check.ps1` on Combat proves the patch fits.
- **Enums are cast by number** between our rules, the contracts and the game, except the contracts' `ArmourKind`: its order differs, so `Bridge.Named` goes by name. Changing their order breaks them; the check compares them.
- **The check's soldiers are fake,** with a small piece of made-up memory. If new code reads something else from an `Agent`, the check may crash rather than fail: extend `Person` and `NoEngine` in `check/Checks.cs`.
- **Reports are written two folders above the current one.** The check moves into its own output first. Any new test program that runs the game side must too, or it writes outside the project.
- **"Plate" includes scale and lamellar** in the game's item data. `ArmourPiece.Of` turns plate on body and shoulders into our own `Scale`, but only in the constructor that takes a slot. `Scale` comes after the game's materials, so casts by number still work.
- **Other modules compile `src/Rules`:** `Gear/list`, `tools/conversion` and `AutoResolve/check` (which also takes `tests/Loadouts.cs`). Run them after changing a signature there.
- **Workmanship is counted once, here,** from the modifier on the piece that hit. Don't add Gear's quality on top.
- **The version** stands in `SubModule.xml` and both library projects. Change all three.

## Only the game can show

The list is in DESIGN.md §9, with what to try in a custom battle. Still open after three battles, because nobody was knocked down in them: whether a man stays down, and whether AI soldiers stay put while helpless. `STATUS.md` has the order for the first tests.

After a battle, look in `Modules\OverhaulDamage\Reports` in the game folder. Each battle has its own files, and the newest 20 battles are kept (`Tuning.BattlesKept`). DESIGN.md §9 explains the columns:
- `hits-(date)_(time).csv`: each hit our rules worked out. Gear's tools read it by column: **add new columns at the end only.**
- `events-(date)_(time).csv`: contacts the game handles itself, and men who go down, get up or fall.
- `error.txt`: the first error of a battle. There is a red message on screen too.

There is no install script. The module folder needs `SubModule.xml`, and both libraries in `bin\Win64_Shipping_Client\`.

**For the next battle:** Gear and Skills on, some maces or two-handed hammers, and weak archers. With Combat 0.10.0, pushes can happen from about F11 level 6 (before, they never could), so a sprinting push should knock men down, and soldiers may sprint. The check covers our side of both with Combat's real build; whether the engine finds the man you run into is Combat's to show.

## Good next tasks

| Task | Ask the user first? |
|---|---|
| Add group fights to the simulated duels: is a knock-down in a crowd as good as a knock-out? | No |
| Weapons in a hold, for Combat's grappling (`REQUEST.md`): daggers stab, long weapons can't. Combat builds the hold first | No, but settle it with Combat |
| Tune from the hit report after the next battle | The user plays it; installing needs their yes |
| Build their answers to the four open questions | Yes, they decide |
| Check the campaign's own models beneath ours | Yes: it means decompiling SandBox |
| Shields: Combat's rules stop every hand weapon with one, and nobody owns breaking them | Yes, and settle it with the manager and Combat |
