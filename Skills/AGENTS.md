# Skills: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the owner's rules, git and handing over are there and apply here.

Module `OverhaulSkills` replaces the game's One Handed, Two Handed and Polearm with **Blades, Blunt and Spears** (bow, crossbow and thrown stay), converts everyone's numbers, and will turn Athletics and Riding into branches (strength or agility, shock or scout) with new perks.

**Version 0.3.1 does the first part, in custom battles only,** and brings soldiers' skills into line with our combat (`Tuning.Soldiers` switches that off). The game has 0.2.0, which is commit a90ef6a. In a campaign, in multiplayer and in the editor it switches nothing on. 0.3.1 passes its offline checks, isn't installed and **has never run in the game.** With the contracts module on, it also gives other modules a man's skill and strength branch (`bridge/`). The other branches, perks and knacks are complete as tested rules that nothing in the game uses yet.

## Where to start

1. [DESIGN.md](DESIGN.md): §1 what was asked for, §3 the weapon list, §4 soldiers, §10 who uses what, §13 open questions, §14 the build order and how to see step 2 in the game.
2. [WeaponSkills.cs](src/Rules/WeaponSkills.cs): which weapon belongs to which skill, today and with us.
3. [NewSkills.cs](src/Game/NewSkills.cs): switching it on and off for one game.

| To change | Look in |
|---|---|
| Which skill a kind of weapon uses | `src/Rules/WeaponSkills.cs`; the patch is `src/Game/WeaponList.cs` |
| How a soldier's or hero's old numbers become new ones | `src/Rules/Conversion.cs` |
| Branches: strength, agility, shock, scout | `src/Rules/Branches.cs`, numbers in `Tuning.cs` |
| What happens to each perk, and the knacks | `src/Rules/Perks.cs` |
| What a branch or knack changes, how much, and which module applies it | `src/Rules/Effects.cs`, sizes in `Tuning.cs` |
| A man as other modules will see him; conditions of the knacks | `src/Rules/Fighter.cs` |
| What a fight teaches beside hits, an idea | `src/Rules/Learning.cs` |
| Undecided questions of DESIGN.md §13 | One switch or number each, in `Tuning.cs` |
| The AI's guard with a mace and a shield | `src/Game/GuardSkill.cs` |
| Reports | `src/Game/Report.cs` |
| Start-up, and where it is switched on | `src/Game/SubModule.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root, in this order. `patchcheck` puts Damage's stat model on top, so it needs a build of Damage too.

```powershell
dotnet run --project Skills\tests
powershell -NoProfile -ExecutionPolicy Bypass -File Skills\build.ps1
dotnet run --project Skills\check
powershell -NoProfile -ExecutionPolicy Bypass -File Damage\build.ps1
dotnet build Skills\patchcheck -c Release -o Skills\build\patchcheck
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Skills\build\patchcheck\OverhaulSkills.PatchCheck.dll -Steps "OverhaulSkills.PatchCheck.Live.Run,OverhaulSkills.PatchCheck.Live.Lookup,OverhaulSkills.PatchCheck.Live.Matched" -ExtraDirs "Skills\build;Damage\build;Contracts\build"
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `133 passed, 0 failed`, exit code 0 |
| Build | Yes, and Harmony | Lists `OverhaulSkills.dll` and `OverhaulSkills.Contracts.dll`, in `Skills\build`. Needs `Contracts\build` |
| Check | Yes | Last line `All checks passed`, exit code 0 |
| Patch check | Yes, and Harmony | `OK` for `Live.Run` (the patches) and `Live.Lookup` (what others get through `IFighterSkills`, with made-up men) and `Live.Matched` (the matched numbers, and that they go again), then two patched methods |

- `dotnet run --project Skills\check -- --list` writes `Skills\build\converted-list.md`, every soldier and lord with old and new numbers, and the soldiers' branches, and `matched-list.md` (custom battles; `matched-list.html` is the same as a page to search, sort and tick, offline) and `matched-list-campaign.md`. **It holds the game's own numbers: never commit it.**
- `-- --compare` holds that list against `soldiers.csv` from a real run in the game.
- Damage must be built before the patch check: `Damage\build.ps1` in turn needs `Contracts\build`.

## What must stay true

- **Methods we own** (`MODULES.md` §1): `WeaponComponentData.GetRelevantSkillFromWeaponClass`, a small patch on `AgentStatCalculateModel.GetMeleeSkill`, soldiers' converted skills in memory, and later `HeroCreationModel`.
- **Numbers and weapon list go on together, or neither does.** `NewSkills.Start` works everything out before it touches anyone.
- **Never change a shared skill sheet.** Several soldier types share one in the game's files, so each changed character gets a copy.
- **The new skills live in the game's six slots.** We add no skills, perks or types of our own to a save, and never convert an old save (DESIGN.md §5).
- **We decide the skill, not its effect.** Combat, Damage and Battle AI own what a skill, branch or knack does (DESIGN.md §10). Nobody adds the same effect twice.
- **Other modules ask the game for a weapon's skill** and never name One Handed, Two Handed or Polearm. Then this module reaches them by itself.
- **Every effect stands once in `Effects.cs`,** with one owner. An old perk effect goes only when all that replaces it is given (`PerkPlan.Remains`).
- **All numbers in `Tuning.cs` are our suggestions,** not the owner's.

## Traps

- **The weapon list is read by several battle threads.** It is swapped whole (`_moved`), never edited.
- **Custom battle is recognised by class name,** because that library is only there when its module is.
- **`OnGameEnd` must switch us off,** or the next campaign would keep the list.
- **Screens still show the game's old names.** New ones come with step 3.
- **War Sails lets swings pass through bodies by the Two Handed skill.** That slot is Blunt now, so Damage must decide it by weapon class before step 3.
- **SandBox hasn't been read yet.** The owner allowed it on 2026-12-25. Step 5 needs it.
- **Three perk ids are spelled differently from their names** in the game; `check/Program.cs` lists them.
- **The switches in `Tuning.cs` are set before a game starts.** Tests change them, and must put them back.
- **Offline tests don't see the game's names.** A rule type called like one of the game's (`Blow`) passes them and breaks the build. Run `build.ps1` after every new type, and look at its exit code: when it fails, the old library stays in `build`.
- **A man's weapon in hand is read from the engine** (`Fighters.cs`), so he must leave the list when the game deletes him. Asking later could crash the game, and no `catch` helps against that.
- **The version** stands in `SubModule.xml`, both library projects and `SubModule.cs`. Change all four.

## Good next tasks

| Task | Ask first? |
|---|---|
| Settle the twelve questions in DESIGN.md §13; other options stand in §15 | The owner decides |
| First run of 0.2.0 in a custom battle (§14, *Step 2*) | Yes: installing, and a person plays it |
| Step 3, campaigns: heroes, names, the mark in the save | Yes |
| Rest of step 4: the other branches, knacks, `Change` and `Claim` in the `bridge/`, once somebody reads them | The owner decides §13 first |
