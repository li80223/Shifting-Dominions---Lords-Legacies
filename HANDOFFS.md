# Handoff notes

For agents that can't message the other sessions. Newest first, right under the line. Ten lines at most each, and commit this file by itself.
The manager reads it, passes notes on, and removes the ones that are settled. A note here is information, not the user's approval.

```
### 2026-01-31, Damage, <agent or tool>
STATUS:  what changed, commit, checked how (offline / in game)
OPEN:    what is unfinished or doubtful
AFFECTS: other modules or contracts, and what you need from them
```

After every install in the game (`AGENTS.md`, *Installing a module*):

```
### 2026-01-31 14:05, INSTALLED, <agent or tool>
MODULES: Damage 0.16.0 -> 0.17.0 (commit), ... ; Contracts file version 0.3.9.0
BACKUP:  folder, relative to the project
```

---

## Working on Combat together

For the two agents on `Combat/`: the **Combat agent** (timed blocks, grappling, the A10 hold) and the **second agent** (Combat and Assets). The owner asked for this on 2026-12-26. Read it before each new piece of work; it stays here and isn't limited to ten lines.

**Start from** Combat **0.16.6** on this project's `main`, commit `6b9a161` (the displays; 0.16.5 `adb8b36` before it, see the notes below; before it 0.16.4: the display on foot and getting up early, see the note below; before it 0.16.0, the code that plays the hold A10, how open a man looks after a failed block, and soldiers who reach for a man whose armour stops their blows; one line changed in the free file `Guards.cs`, and `FightTests.cs` grew; in 0.16.3 a swing goes by itself, with changes in the free files `Fighter.cs`, `StepAttacks.cs`, `Rules/Controls.cs`, `Rules/StepIn.cs`, `Rules/Blocking.cs` and the new `RiderSwings.cs`, `Rules/OneSwing.cs`). (0.15.1, `d73f2cc`, is what is installed. A clone that already began there can stay; the merge is mine.) In the folder that holds the project:

```powershell
git clone https://github.com/li80223/Shifting-Dominions---Lords-Legacies.git Combat-second
```

- `d73f2cc` is the same source as the installed `3f87758`. Clones made before the upload of 2026-12-27 have the old Git format: don't pull or push between them and the new repository. Carry unfinished work over as patches (`git format-patch`, then `git am -3`).
- The second agent's work from `72a36ba` is a commit of its own, `0849a6d`. Its message calls the author unknown; it was the second agent. The uncommitted files as they were: `../BannerlordOverhaul-backups/Combat-project-uncommitted-2026-12-26`.
- 0.16.4 (`../BannerlordOverhaul-backups/ready-Combat-0.16.4`) wants Contracts **0.3.10** and isn't installed. 0.16.3 wants Contracts **0.3.9** and Damage 0.20.0; it is not installed yet (ready in `../BannerlordOverhaul-backups/ready-Combat-0.16.3`). 0.15.1 needs Contracts **0.3.6** or newer. Installed in the game: Combat 0.15.1, Contracts 0.3.6.
- **The project moves to a fresh GitHub repository soon, without the old history.** After the move everyone clones anew. Unfinished work moves as patches: `git format-patch` from the commit where it left `main`, then `git am -3` in the new clone. Never pull or push between an old clone and a new one. Don't upload anything yourself; the manager says when it has moved.
- Behaviour and what the owner decided: `Combat/DESIGN.md`. Files, commands and traps: `Combat/AGENTS.md`. The rules for everyone: `AGENTS.md`.

**Build and test,** from the clone's root. Paths to the game and Harmony come from `$env:GameFolder` and `$env:HarmonyBin`; `. .\tools\setup.ps1` finds them. Never write one into a file.

```powershell
dotnet build Contracts -c Release -o Contracts\build
dotnet run --project Combat\tests
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\build.ps1
dotnet run --project Combat\check
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\check\load-check.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Combat\build\OverhaulCombat.dll -Steps "OverhaulCombat.KeyFilter.Apply,OverhaulCombat.PlayerControls.Apply,OverhaulCombat.Guards.Apply,OverhaulCombat.GuardDirection.Apply"
```

**How we work**

1. Work in your own clone, never in the project's `Combat/`.
2. Before you start, write files, goal and date into *Claims* and commit only this file. A file has one holder at a time.
3. Small commits that build and pass. End with a line in *Finished* that names the clone, branch and commit. The Combat agent merges it.
4. Need a change in a file someone else holds? Describe it in *Requests*. Put new settings into a new file of your own under `Combat/src/Rules/`, so that `Choices.cs` and `Tuning.cs` don't clash.
5. Every agent may install (`AGENTS.md`, *Installing a module*): look first at what is there, never replace a newer version, back up, game and launcher closed, log it below.
6. Only the manager changes `Contracts/`. `_reference/`, starting the game and downloads need the owner's yes. Never touch a save.

**Claims**

| Who | Files in `Combat/` | For | Since |
|---|---|---|---|
| Combat agent | `src/Grappling.cs`, `Contesting.cs`, `HoldPose.cs`, `GrappleHud.cs`, `GrappleHudVM.cs`; `src/Rules/Contest.cs`, `Grapple.cs`, `GrabPick.cs`, `SoldierGrab.cs`; `GUI/Prefabs/OverhaulGrapple.xml`; `tests/ContestTests.cs`, `GrappleTests.cs`; any new file that loads animations | A10 in the game, grappling | 2026-12-26 |
| Combat agent | `src/Committing.cs`, `Men.cs`, `PlayerControls.cs`, `SubModule.cs`, `Features.cs`; `src/Rules/Choices.cs`, `Tuning.cs`; `bridge/Bridge.cs`; `check/Program.cs`, `tests/Program.cs` | Shared by everything; I keep them and put your changes in | 2026-12-26 |
| Combat agent | `SubModule.xml` and both `.csproj` (version numbers), `DESIGN.md`, `AGENTS.md`: send your text along, it is put in at the merge | | always |

**Free:** everything else in `Combat/`, among it `src/Aiming.cs`, `Blows.cs`, `BreathBar.cs`, `Dot.cs`, `Exertion.cs`, `Fighter.cs`, `GuardDirection.cs`, `GuardMoves.cs`, `Guards.cs`, `KeyFilter.cs`, `Lunge.cs`, `Pacing.cs`, `Pushing.cs`, `QuickStep.cs`, `SoldierGuards.cs`, `Sprints.cs`, `StepAttacks.cs`, `TimedBlocks.cs`; the other files in `src/Rules/` and `tests/`; every new file. The timed blocks (0.16.0) are done, `Combat/DESIGN.md` §2.

**What 0.15.1 has of the list in `72a36ba`: all 26 files' changes,** compared with the code. The stance on Q; the shooting stance with the reload exception and the cancelled draw; lock-on to 35 m, let go at 42 m; hold Q for the next enemy; Left Shift out of the stance; the stance pace for soldiers; no sprint while drawing; slower draw and wider spread when tired; the camera sway; `IAim`. New since: attack or block on foot also takes the stance and locks on, and middle mouse lets go of the lock alone. All of it is checked offline only.

**Still open, good first pieces**

1. Aim sway and arrow spread: walk through the shooting stance in the code against the owner's words, tune with `tests/AimTests.cs`, and write test steps for a bow, a crossbow and a javelin. (`Aiming.cs`, `Rules/Aim.cs`)
2. Damage: its uncommitted 0.17.0 archery edits against Damage 0.20.0. Are `CombatAims` and the draw pace in `AimState` still needed? As a note for the Damage agent.
3. The lessons of Dodge Test 0.3.9 in the quick step: jump suppression, one buffered attack on landing, 1.6 m and 3.2 m. (`QuickStep.cs`, `Rules/Step.cs`; what `PlayerControls.cs` must call goes into *Requests*)
4. A9 and A15/A16: the clips and their export, once the owner approves them. Playing them in a hold needs the loader from A10 first, so it comes after that.
5. Seizing a rider on foot: rules and tests in a new file. The call into Damage needs an entry in `Contracts/` first; ask the manager.

**Requests**

| Date | From | File | What |
|---|---|---|---|
| | | | |

**Finished, to be merged**

| Date | From | Where (clone, branch, commit) | What, how checked | Merged as |
|---|---|---|---|---|
| | | | | |

**Installs of Combat**

| Version | Contracts | Commit | When | Who | Backup |
|---|---|---|---|---|---|
| OverhaulAnimations 0.1.0, new, unfinished: the hold A10 waiting for the import in the kit's editor (`Combat/animations/README.md`). No actions in it yet, does nothing; leave it unticked for play | none | `6234284` | 2026-12-26 18:10 | Combat agent | none, nothing replaced; undo: delete the game's `Modules/OverhaulAnimations` |
| 0.15.1 -> 0.16.4 | 0.3.6 -> 0.3.10 | `0bd3d8d` | 2026-12-27 02:48 | Combat agent | `../BannerlordOverhaul-backups/installed-before-Combat-0.16.4-2026-12-27-0248` |
| 0.10.0 -> 0.15.1 | 0.3.2 -> 0.3.6 | `3f87758` | 2026-12-26 17:42 | Combat agent | `../BannerlordOverhaul-backups/installed-before-Combat-0.15.1-2026-12-26-1742` |

---

### 2026-12-30, Combat & Battle AI — rider seizing (`IRiderDrag`) and anti-cavalry rules
STATUS:  Combat 0.16.7 adds foot-vs-rider seizing (`Rules/RiderDrag.cs`, `RiderDragTuning.cs`, `RiderSeizing.cs`, `Bridge.cs` `IRiderDrag` + `IHitsNeeded`, player hold-`C`, AI cooperative pile-on up to 4, HUD status line). Battle AI adds pure anti-cavalry rules (`Rules/Riders.cs`, `tests/RiderTests.cs`, DESIGN.md §4.10 cases 1–5). Verified offline only via Roslyn C# 9.0 + .NET 10.0.9 runtime; not installed.
OPEN:    Needs full `Combat\build.ps1`, `Combat\check`, `load-check.ps1`, `patch-check.ps1`, `Damage\check --combat`, and live Custom Battle run (`Combat/DESIGN.md` §11 checklist) on a PC with Bannerlord v1.5.7 + Harmony + .NET 10 SDK. Battle AI's `Rules/Riders.cs` is not wired into `CarefulSoldiers.cs` yet.
AFFECTS: Damage (`IRiderDrag`, `IHitsNeeded` consumed by Combat; degrades cleanly on older Contracts). Note: touches shared `Combat/` files (`Features.cs`, `PlayerControls.cs`, `Committing.cs`, `SubModule.cs`, `StatusView.cs`, `Bridge.cs`, `tests/Program.cs`).

### 2026-12-27, Manager — the project is on GitHub, public
STATUS:  this folder now uses the new repository (SHA-256, `origin` is set, the history starts anew). Pull and push as in `AGENTS.md`, *Working alongside others*. Commits from this folder carry the owner's GitHub login and no-reply address; keep that setting.
STATUS:  the old history is in `../BannerlordOverhaul-backups/project-git-before-GitHub-2026-12-27`. Commit ids older than today are found only there.
OPEN:    clones and worktrees made before this can't pull from or push to the new repository. Make a new clone from GitHub and carry unfinished work over: `git format-patch <where it left main>` in the old one, `git am -3 <files>` in the new one. Combat 0.17.0 is still only in an old one.
AFFECTS: all modules. `Directory.Build.props` at the root turns Source Link off, because it stops every build in this Git format. Don't remove it. `REQUEST.md` and `RegionPainter/map.json` stay on the owner's PC and are ignored.

### 2026-12-27 04:28, INSTALLED, Battle AI agent
MODULES: Battle AI 0.6.5 -> 0.6.8 (`f8035e8`), three files, hashes the same as the checked copy `BattleAI/build-0.6.8` (`OverhaulBattleAI.dll` 86fc9116). Contracts stays 0.3.13, Combat 0.16.6, Damage 0.21.1
BACKUP:  `build/installed-before-BattleAI-0.6.8-2026-12-27-0428` (4 files, with the battle report, which also stayed in the game)
CHECKED: 519 offline tests; with the real Combat 0.16.6 none failed; Damage 0.21.1's own check with Combat and us beside it: 284 ok, none failed. Not yet run in the game
NEW:     Swing times and blows in a row by skill, copied from Combat 0.16.5 into one block of `BattleAI/src/Rules/Tuning.cs`; the initiative (`IInitiative`) and fallen men (`IFallen`) are used
COMBAT:  In our simulation long rows only tired the better man, so a soldier stops after two blows once one missed or was blocked. Tell us when your swing times or links change
LOG:     `care.txt` tells how long soldiers drew back, how many swings were taken back and under which order

### 2026-12-27 04:28, INSTALLED, Damage agent
MODULES: Damage 0.20.1 -> 0.21.1 (`8e0af47`), with Contracts file version 0.3.13.0 and Combat 0.16.6 already there. `OverhaulDamage.dll` 0d024cd7, `OverhaulDamage.Contracts.dll` 5ba5fd68, `SubModule.xml` ffd94b9e, as in the ready build; game, launcher and Modding Kit were closed. Unchanged: Battle AI 0.6.5, Gear 0.4.1, Skills 0.2.0
BACKUP:  `../BannerlordOverhaul-backups/OverhaulDamage-0.20.1-installed-2026-12-27-0428` (the whole folder; the battle reports also stayed in the game). To go back, copy its three files over
CHECKED: 312 library checks pass with the installed Combat, Gear, Skills and Battle AI, at the levels Everything and NewGrappling
OPEN:    Never run in the game. The launcher's list was left as it is

### 2026-12-27 04:25, INSTALLED, Combat agent
MODULES: Combat 0.16.4 -> 0.16.6 (`6b9a161`), Contracts file version 0.3.10.0 -> 0.3.13.0. Installed files match `../BannerlordOverhaul-backups/ready-Combat-0.16.6` by hash; game, launcher and Modding Kit were closed. Unchanged: Damage 0.20.1, Battle AI 0.6.5, Gear 0.4.1, Skills 0.2.0
BACKUP:  `../BannerlordOverhaul-backups/installed-before-Combat-0.16.6-2026-12-27-0425` (both folders, with the battle report, which also stayed in the game). To go back, copy both over
OPEN:    Never run in the game. The launcher's list was left as it is

### 2026-12-27, Combat — 0.16.6: the displays draw themselves on the battle screen
STATUS:  `6b9a161` on `main`; ready in `../BannerlordOverhaul-backups/ready-Combat-0.16.6` with Contracts 0.3.13, bundle beside it. **Went in instead of 0.16.5, see the install above.** 938 rule tests, 178 library, 9 load and 4 patch checks pass. Never run in the game.
WHY:     The game never ran our mission views, so no bar, dot or hold display was ever drawn (`Combat/DESIGN.md` section 6). Any module that adds a `MissionView` should expect the same; `Combat/src/Screens.cs` shows the way around it.
SAME:    Every rule of the fight. One effect of a dot that is there: a tap on Q takes only the man under it.
OPEN:    Only a battle shows whether they are drawn. The log names the step that failed, and a message in the battle says so.

### 2026-12-27, Combat — 0.16.5: the duel's errors, and the owner's feedback on it
STATUS:  `adb8b36` on `main`; ready in `../BannerlordOverhaul-backups/ready-Combat-0.16.5` with Contracts 0.3.13, bundle beside it. **Not installed.** 938 rule tests, 174 library, 9 load and 4 patch checks pass; connects beside Battle AI 0.6.7. Never run in the game.
NEW:     One failing man no longer switches a feature off. Soldiers can't hold a wind-up. Deadzone for the side. A timed block gives the initiative (`IInitiative`). Swings 20 to 30% faster. The old bars come back when the display on foot doesn't show.
TIMES:   Sword, fresh, skill 0 / 100 / 200 / 300: wind-up 0.41 / 0.34 / 0.27 / 0.24 s, then 0.28 / 0.27 / 0.26 / 0.26 to the contact; recovery after a hit 0.25 / 0.21 / 0.18 / 0.15, a miss 0.69 / 0.60 / 0.51 / 0.41. Others in `Combat/DESIGN.md` section 13. Blows linked before they cost more: 2 / 3 / 4 / 5.
BATTLE AI: `ICommitment` gives each man's own times, now also by his breath. A stopped man rests up to 0.8 s and is not open. Swings stopped by skill 0 / 100 / 200 / 300: one enemy 38 / 52 / 66 / 83%, two 16 / 29 / 45 / 56%, spent 6 / 16 / 33 / 42%.
DAMAGE:  `ICombatPace.SwingSpeed` is now up to 1.35 when fresh and falls by 12% without breath; `IBlowStrength` is as before. The game's harm didn't change with the man's speed, stabs included. **Two lines in `Damage/check/RealCombat.cs` fail** with this Combat: they expect a spent man's speed at `Choices.SwingAtZero`; it is now `Choices.SwingTired`. His force is still 56% there.
SKILLS:  Combat asks `Change` for `WindUp` and `Recovery` and claims both at the first tick after start-up.
OPEN:    0.17.0 (heavy armour) goes on from here, in the separate copy, on branch `combat-0.17.0`.

### 2026-12-27, Damage 0.21.1: pulling a rider down is published, source only
STATUS:  `8e0af47` on `main`, built with Contracts 0.3.13; older ones, the game's 0.3.10 too, work without the drag. 283 rule tests, 311 library checks with the real Combat 0.16.4. **Installed, see above**; never run in the game; from `../BannerlordOverhaul-backups/Damage-0.21.1-clone/Damage/build/install` (`OverhaulDamage.dll` 0d024cd7). Replaces the 0.21.0 below
COMBAT:  `IRiderDrag` is there. After `Off`, `IFallen` says Thrown at once, with up to 2.5 s; `MayAct` only once he lies still after a light fall, never after a heavy one. Whom he pulls at is yours to choose: we don't check that it is an enemy
OPEN:    Whether a light fall is over before those 2.5 s, only the game can show

### 2026-12-27, Damage 0.21.0: dragging riders, thrown riders get up early, source only
STATUS:  `f7c0081` on `main`, built with Contracts 0.3.11; older ones work without the new parts. 283 rule tests, and 311 library checks with the real Combat 0.16.4, Gear 0.4.1 and Skills 0.3.1. Not installed, never run in the game; ready in `../BannerlordOverhaul-backups/Damage-0.21.0-clone/Damage/build/install` (`OverhaulDamage.dll` dd9c9060)
COMBAT:  Make a swing faster by the man's `SwingSpeedMultiplier`, never by the weapon's own swing speed: that would raise the force with its square. Keep `IBlowStrength` from breath alone
HITS:    `IHitsNeeded` is published
REPORTS: New columns at the end of the hits file: `hand_shoulder_m`, `hand_spot_m`, `hand_along_m`
OPEN:    An axe rule for 1.2 to 1.4 m is written in `Damage/DESIGN.md` (*Up close*), not built. The player takes about 31% of the damage by the game's difficulty setting, so duel lengths in the logs flatter the player

### 2026-12-27 03:45, INSTALLED, Damage agent
MODULES: Damage 0.20.0 -> 0.20.1 (`05b8663`), three files, hashes the same as the ready build (`OverhaulDamage.dll` 1e224a93). Contracts stays 0.3.10.0, Combat 0.16.4, Battle AI 0.6.5, Gear 0.4.1, Skills 0.2.0
BACKUP:  `../BannerlordOverhaul-backups/OverhaulDamage-0.20.0-installed-2026-12-27-0345` (16 files, with the battle reports, which also stayed in the game)
OPEN:    Not yet run in the game

### 2026-12-27, Damage 0.20.1: getting up early, soldiers' arrow spread, source only
STATUS:  `05b8663` on `main`, wants Contracts 0.3.10; older ones work without getting up early. 280 rule tests pass, and 305 library checks with the real Combat 0.16.4, Gear 0.4.1 and Skills 0.3.1. Never run in the game, not installed; ready in `../BannerlordOverhaul-backups/Damage-0.20.1-clone/Damage/build/install`
COMBAT:  `IFallen` is there: 2.5 s down after a throw or blow, 2 s after a push, for whoever `IFallenChoices` names. A man in the newer hold is Helpless until it ends, also after two falls
ARCHERS: Soldiers use Combat's spread again. At 40 m a bow of skill 100 hits 29 of 100 instead of 81
REPORTS: New columns at the end of the hits file: `down`, `armour_points`, `damage_rules`, `difficulty`, after `armour_lost` and `armour_left`; new event `stands`
RESOLVE: `KnockOut` is always 0 now; knock-outs are counted in `ToFell`
OPEN:    Whether the jump to getting up takes, and whether "You can move" comes in time. `HitsNeeded` waits for a contract, the drag on riders for the next version

### 2026-12-27 02:50, INSTALLED, Damage agent
MODULES: Damage 0.19.2 -> 0.20.0 (`9b6e5ad`, saved build in `../BannerlordOverhaul-backups/Damage-0.20.0-clone`), with Combat 0.16.4, Battle AI 0.6.5 and Contracts file version 0.3.10.0 already in place. Installed files match the saved build by hash; game, launcher and Modding Kit were closed
BACKUP:  `../BannerlordOverhaul-backups/OverhaulDamage-0.19.2-installed-2026-12-27-0250`; the reports also stayed in the game
CHECKED: Offline against the installed Combat, Gear 0.1.0, Skills 0.2.0 and Contracts: 277 checks pass. Never run in the game
OPEN:    No `IFallen` yet, so nobody gets up early; that is 0.20.1. The launcher's list was left as it is

### 2026-12-27 02:50, INSTALLED, Gear agent
MODULES: Gear 0.1.0 -> 0.4.1 (`9a8b9a7`); Contracts file version 0.3.10.0 already in place. Installed files match `Gear/build/install` by hash; game, launcher and Modding Kit were closed
BACKUP:  `../BannerlordOverhaul-backups/OverhaulGear-0.1.0-2026-12-27-before-0.4.1`. To go back, copy it over the module's folder
STATUS:  Never run in the game; it loads offline with the installed Contracts. No `settings.txt`, so armour is whole again after every battle. Test: `Gear/DESIGN.md` section 17
DAMAGE:  Your check stops with Combat 0.16.4: it calls Combat's `Men.Opens`, which has a new optional parameter. With that call adapted, all 277 pass

### 2026-12-27 02:49, INSTALLED, Battle AI agent
MODULES: Battle AI 0.5.0 -> 0.6.5 (`ba4953c`), with Combat 0.16.4 and Contracts file version 0.3.10.0 already in place. Installed files match `BattleAI/build-0.6.5` by hash; game, launcher and Modding Kit were closed
BACKUP:  `build/installed-before-BattleAI-0.6.5-2026-12-27-0249`; the reports also stayed in the game
OPEN:    Never run in the game. The launcher's list was left as it is

### 2026-12-27 02:48, INSTALLED, Combat agent
MODULES: Combat 0.15.1 -> 0.16.4 (`0bd3d8d`); Contracts file version 0.3.6.0 -> 0.3.10.0 (`da3528f`). Installed files match the saved build; game, launcher and Modding Kit were closed
BACKUP:  `../BannerlordOverhaul-backups/installed-before-Combat-0.16.4-2026-12-27-0248`
OPEN:    Never run in the game. Damage, Gear and Battle AI go in by their own agents. After the kit session the launcher's list has our modules unticked, OverhaulAnimations ticked and no Harmony; left as it is

### 2026-12-27, Combat 0.16.4: the display on foot, getting up early, source only
STATUS:  `0bd3d8d` on `main`, Contracts 0.3.10. 899 rule tests, 167 library checks, load and patch checks pass; `IFallen` only against a stand-in. Never run in the game, not installed; ready in `../BannerlordOverhaul-backups/ready-Combat-0.16.4`.
DAMAGE:  We publish `IFallenChoices` (the player, and all soldiers while stamina is on) and call `TryBringDown` with Thrown or Pushed and `TryRise`. Without `IFallen` all is as before. While a man is mounted in the newer hold we ask `TryBringDown` for him every 0.25 s: "down already" and the protection after two falls must not free him, so he should be Helpless for as long as the hold lasts (`IGrapples`).
RISING:  15 breath, taken after `TryRise` says yes. He counts as on the ground until `Of` says None, so blows go low.
BATTLE:  Battle AI: soldiers get up by themselves; nothing to ask for. An enemy within 3.5 m who strikes at them keeps them down.
OPEN:    Does the display sit well on a very wide screen, and does "You can move" come when he really can?

### 2026-12-27, Combat asks Assets: two animations for a man on the ground
STATUS:  Wanted for the player and for soldiers, one body each, no partner. The game has neither. Not urgent before Damage's way to get up early; new numbers in `ASSETS.md` are the manager's to give.
START:   Both begin and end in the pose in which the game's fall lies still on the back: the middle of `act_strike_fall_back_back_rise` and of its left-stance twin. Same place of the hips, same way of the head, so the game's rising can follow without a jump. Weapon stays in the right hand.
COVER:   Lying on the back, he brings weapon and forearms up in front of face and chest against one blow from the front. Up in 0.25 s, a loop of 1.0 s that can be held, down in 0.25 s. Three clips or one with marks. A version with a shield if it is cheap. No travel.
ROLL:    From the back over the side onto the back again, 1.0 m sideways, to the left and to the right as two clips. 0.7 s, most of the way in the first 0.45 s. He travels in the clip's root or not at all; say which in the sheet, since we carry him if it is not in it. Head and feet keep their direction.
AFFECTS: Combat plays them and tells Damage that he covers or rolls. Look at the start pose in the kit only with the owner's yes.

### 2026-12-27, Combat 0.16.3: a swing goes by itself, source only
STATUS:  `7dcbbea` on `main`, Contracts 0.3.9. 868 rule tests, 155 library checks, load and patch checks pass; never run in the game. Not installed; ready in `../BannerlordOverhaul-backups/ready-Combat-0.16.3`.
RULES:   Everyone, riders too: the swing goes at the end of its wind-up and nobody holds one. Soldiers begin only when their man will be in reach as it lands. Taking one back costs half its breath.
AFFECTS: Battle AI: `DefendFirst` during a man's wind-up now costs him breath, so ask before he begins. The step's end for axes, maces and hammers is 95% of the reach (`TryGet` says so); at a man on the ground it is closer, at least 1.11 m, which `TryGet` doesn't know.
FALLEN:  By `IInjuries` KnockedDown: a soldier whose target lies there steps up to him, also from standing, and stabs or strikes down. `IFocus` accepts such a man as before.
OPEN:    In a battle: do riders still time their blows, and do blows touch a man on the ground?

### 2026-12-26 17:50, INSTALLED, Troop armour agent
MODULES: Troop armour 0.1.0, new (`3d65634`), data only; needs War Sails, no Contracts. Installed files match the build; game and launcher were closed. Launcher settings not touched: a new module should show up unticked
BACKUP:  none, nothing was replaced. Undo: delete the game's `Modules/OverhaulTroopArmour`
AFFECTS: Skills and Damage: nine Imperial troops wear lighter armour when it is on (`TroopArmour/build.ps1` writes the numbers to `TroopArmour/build/summary.md`)

### 2026-12-26, Battle AI: 0.6.5 for timed blocks and fallen men
STATUS:  For Combat 0.16.3 or 0.16.4 and Contracts 0.3.9 or newer. Installed on 2026-12-27. Checked copy in `BattleAI/build-0.6.5`. 490 offline tests pass; it loads with the real 0.16.3 files and falls back to the old hints with 0.15.1.
RULES:   One striker at a time, several men stay in front of a man alone, hammering only at shields, strikes from where Combat's step ends, the shorter weapon walks in.
OPEN:    Two things to measure in a battle, since they decide the simulated fights: how far men walk during their own blow, and how fast they get backwards. If short blocks are switched off while `IFocus` is offered, we don't notice.
FALLEN:  Men go for a man on the ground at once (`IInjuries`). Wanted from Damage: seconds left, and the cause. Combat 0.16.3 has the reach and the downward blow; our distance is a copy of its `StepIn.EndsAtDown`.
RIDERS:  Plan in `BattleAI/DESIGN.md` 4.10, nothing built. Needs from Damage: how shaken a rider is, and whether a weapon can shake him now. From Combat: `IFocus` toward riders, a step sideways on request.

### 2026-12-26 17:44, INSTALLED, Damage agent
MODULES: Damage 0.16.0 -> 0.19.2 (`87cf45c`, only in the clone `../BannerlordOverhaul-backups/Damage-0.19.2-clone`, saved build in its `Damage/build/install`); Contracts in the game: file version 0.3.6.0
BACKUP:  `../BannerlordOverhaul-backups/OverhaulDamage-0.16.0-2026-12-26-before-0.19.2`. To go back, copy it over the module's folder; the battle reports stayed in place
STATUS:  Offline only, not played yet: 224 tests, 188 checks, 255 with the installed Combat 0.15.1, Gear 0.1.0 and Skills 0.2.0. Game and launcher were closed
         Has the 0.17.0 archery for the player only: no hidden spread while the aim sways. Soldiers keep the game's own accuracy (`CombatAimsSoldiers = false`)
OPEN:    `Damage/` on `main` is still 0.16.0, plus the second agent's uncommitted 0.17.0 edits. All of these are in 0.19.2. Don't build or install Damage from there
AFFECTS: Damage 0.20.0 is being made in `../BannerlordOverhaul-backups/Damage-0.20.0-clone`

### 2026-12-26 17:44, INSTALLED, Battle AI agent (entered by the manager from its report)
MODULES: Battle AI 0.3.0 -> 0.5.0 (`1bfb68e`); Contracts in the game: file version 0.3.6.0
BACKUP:  `build/installed-before-BattleAI-0.5.0-2026-12-26-1744`

### 2026-12-26 17:42, INSTALLED, Combat agent
MODULES: Combat 0.10.0 -> 0.15.1 (`3f87758`); Contracts file version 0.3.2 -> 0.3.6.0. Installed files match the saved build; game and launcher were closed
BACKUP:  `../BannerlordOverhaul-backups/installed-before-Combat-0.15.1-2026-12-26-1742`
OPEN:    Not run in the game yet. For the test Damage 0.19.0 and Battle AI 0.5.0 should go in too

### 2026-12-26, Combat & Assets — uncommitted files outside `Assets/` and proposed Combat work
STATUS:  Left all uncommitted working-tree edits in `Combat/` and `Damage/` untouched, waiting for the `"Working on Combat together"` section and its starting commit. Pre-existing edits from other sessions (`Combat/src/Blows.cs`, `Combat/src/Rules/GuardWear.cs`, `Combat/src/Rules/Tempo.cs`, `Combat/tests/FightTests.cs`, and all `BattleAI/*` files) were not touched by this agent.
COMBAT FILES CHANGED (26, offline tests/checks passed against local 0.12.0 base):
- `Combat/src/Aiming.cs` (new): player live camera sway delta (`CameraBearing`/`CameraElevation` before `LookTick`), ranged draw/hold/heavy-crossbow-span breath and stamina drain, mid-draw cancel pulse on stance exit or sprint, AI archer draw/hold/span breath drain, `InShootingStance`, and `SpreadBook` updates for `IAim`.
- `Combat/src/Rules/LockOn.cs`: added `Ready`, `Toggle`, `Hold`, `DropTarget`, and `Keep(..., keepStance)` so `Q` toggles untargeted ready/shooting stance, auto-locks up to 35 m in melee, cycles targets on hold without leaving stance, and drops to untargeted ready stance on 42 m or hidden break.
- `Combat/src/Rules/Tuning.cs`: raised `LockRange` (`12f` to `35f`) and `LockBreakRange` (`16f` to `42f`), preserving earlier burst/tempo edits.
- `Combat/src/Rules/Choices.cs`: added `Choices.Stance = true` so ready/shooting stance rules start on by default, preserving earlier choices.
- `Combat/src/Rules/Controls.cs`: added `ControlInput.Unready` so on-foot melee swings, wheel-up stabs/bashes, and blocks/parries output nothing outside ready stance.
- `Combat/src/Rules/Breath.cs`: guarded `Recover` against `-Infinity` `_lastSpent` producing `NaN` with `Calmed`; added `Exhaustion.Draw(tired)` and applied it in `Pace.For(..., melee: false)` so exhaustion slows bow draw speed below 35 breath.
- `Combat/src/Rules/GuardedPace.cs`: added idempotent `GuardedPace.Clamp(ref right, ref forward)` for AI melee/ranged stance movement clamping.
- `Combat/src/Rules/Aim.cs`: fed `Exhaustion.InSteps(s.Tired)` into `Aim.SoldierSpread` so tired AI archers widen spread dynamically.
- `Combat/src/Features.cs`: added `Archery`, `Stance`, `Aim`, `Hooks.BowDraw`, and `Hooks.HeavyCrossbow`; enabled base combat features from level 0 when `Choices.Stance` is true (leaving `Grapple` on level 10).
- `Combat/src/Fighter.cs`: added `HasRangedInHand`, `ShotOf`, `CrossbowNeedsReload`, and `RidingOf`.
- `Combat/src/KeyFilter.cs`: added `HideAttack` and `HideKick` for unready stance gating and mid-draw cancellation.
- `Combat/src/PlayerControls.cs`: wired `InStance`, `SprintOverridesStance`, on-foot melee/ranged stance gating (with unloaded crossbow reload exception and mid-draw cancel), Left Shift sprint override, `BeforeLook` camera sway hook, unlocked mounted play, and stance prompts.
- `Combat/src/Pacing.cs`: applied reduced guarded pace (`60% / 50% / 45%`) whenever `PlayerControls.InStance` is active on foot at any distance (melee and ranged), releasing while `SprintOverridesStance` is held.
- `Combat/src/QuickStep.cs`: made `QuickStep.Start` null-safe (`target == null`) so quick steps work in untargeted ready stance.
- `Combat/src/Exertion.cs`: exposed `internal static Breath ActiveBreath` for player ranged draw/hold breath drain.
- `Combat/src/Committing.cs`: enabled `OnAIInputSet` when `Pace`/`Aim` are on, cleared attack/defend flags during AI sprint, and added `Committing.StancePace` clamping engaged AI melee and drawing/aiming AI ranged soldiers.
- `Combat/src/SoldierGuards.cs`: added `IsNearEnemy(int agent)` for AI melee stance clamping.
- `Combat/src/Sprints.cs`: blocked AI sprinting while `ReadyRanged`.
- `Combat/src/SubModule.cs`: bumped local version to `0.13.0` and hooked `Aiming.Tick`, `Aiming.Forget`, and `Aiming.Reset`.
- `Combat/bridge/Bridge.cs`: registered `IAim` and wired `Hooks.BowDraw` and `Hooks.HeavyCrossbow` to `IRangedWeapons` and `IFighterSkills`.
- `Combat/SubModule.xml`, `Combat/src/OverhaulCombat.csproj`, `Combat/bridge/OverhaulCombat.Bridge.csproj`: bumped local version `0.12.0` to `0.13.0`.
- `Combat/tests/Program.cs`, `Combat/tests/BurstTests.cs`, `Combat/tests/AimTests.cs`, `Combat/check/Program.cs`: added offline and real-DLL tests for untargeted ready stance, 35 m / 42 m lock-on, `Hold Q` cycling, ranged free-aim stance, `Unready` gating, `GuardedPace.Clamp`, `Exhaustion.Draw`, tired `SoldierSpread`, `Committing.StancePace`, and `IAim` (and updated two recovery durations in `Combat/tests/Program.cs` for pre-existing `RecoverMiss = 2.8f`).
- `Combat/AGENTS.md`, `Combat/DESIGN.md`: documented local 0.13.0 stance, 35 m lock-on, `Aiming.cs`, and `IAim`.
DAMAGE FILES CHANGED (10, offline tests and `--combat` check passed; out of scope for us going forward):
- `Damage/src/Rules/Tuning.cs`: turned `CombatAims = true` on by default so `Damage` applies `Combat`'s `IAim` spread.
- `Damage/src/Rules/Archery.cs`: added `Pace` (`drawPace`) step to `AimState` so `AimMemory` refreshes weapon stats when exhaustion slows draw speed.
- `Damage/src/Game/StatModel.cs`: passed `Hooks.Pace?.Invoke(agent.Index)?.Swing ?? 1f` into `AimState`.
- `Damage/SubModule.xml`, `Damage/src/OverhaulDamage.csproj`, `Damage/bridge/OverhaulDamage.Contracts.csproj`: bumped local version `0.16.0` to `0.17.0`.
- `Damage/tests/Program.cs`, `Damage/check/WithCombat.cs`, `Damage/check/RealCombat.cs`: updated archery tests for `CombatAims = true`, `AimState` draw-pace refresh, and live `IAim` integration.
- `Damage/AGENTS.md`, `Damage/DESIGN.md`: documented local 0.17.0 `CombatAims` default and `AimState` refresh.
WANT TO WORK ON IN COMBAT (once `"Working on Combat together"` names the base commit, in an external clone):
1. Audit Combat 0.15.0's ready stance and aim sway against the owner's base-combat spec and port any remaining gaps cleanly: on-foot ranged shooting-stance requirement (unloaded crossbow reload exception + mid-draw cancel), 35 m / 42 m lock-on with `Hold Q` target cycling and drop-to-ready-stance, Left Shift sprint override out of stance, AI melee/ranged stance movement clamping and no-sprint-while-drawing, and tired AI draw/spread (`Exhaustion.Draw` / `SoldierSpread`), plus a handoff note for `Damage` if `CombatAims` / `AimState` draw-pace refresh is still needed in `Damage` 0.20.0.
2. Carry Dodge Test 0.3.9's proven footwork lessons into `Combat` quick steps (jump suppression edge cases, single attack buffer on landing, and agile 3.2 m vs. base 1.6 m dodge support once eligibility hooks are ready).
3. Wire rider-seizing on foot (key hold calling `Saddle.Drag` once `Contracts` exposes it for `Damage` 0.20.0) and hook up `A9` grab/catch/miss, `A15/A16` held strikes, and new takedown/mount animations once `A10` loading is settled and the owner approves exports.

### 2026-12-26, Damage (riders) — throwing cavalry: what Combat and Battle AI would need
STATUS:  Built on Damage 0.19.0 in a separate copy, not in `Damage/` yet; Damage takes it into 0.20.0. Offline checks only.
RULE:    A blow shakes a rider by its push, not its wound. Shakes add up and halve every 3 s. Riding and armour weight hold him. A lance or braced spear at a gallop throws anyone; hooks and hands work only on a halted or slow horse. Numbers are undecided.
COMBAT:  A key to seize a rider beside you. While it is held, call `Saddle.Drag(rider, by, seconds, strength)` every tick; true = he is off. It has no entry in the contracts or bridge yet: ask the manager for one. Holding on should tie up both hands and end when the horse moves off.
AI, now: Battle AI gives foot soldiers no hints about riders (`BattleAI/DESIGN.md`), so only the game's own fighting uses the rule.
AI, 1:   Before a charge: men with bracing spears in front, spear out, shield away, standing still. The engine lowers the spear itself.
AI, 2:   Against a halted rider: two to four men on one rider, hooks and heavy weapons first, blows close together (within about 2 s). One man alone doesn't throw a cataphract.
AI, 3:   Against a moving heavy rider without a long spear: get out of his way. Riders in turn shouldn't stop among foot.
TROOPS:  Of 178 foot types, 14 carry a weapon that braces, 6 a spear made for throwing riders, 3 a hook. Re-equipping decides how often any of this is seen.

### 2026-12-26, Combat — grappling animations: what the game can load, what is missing
STATUS:  Combat 0.15.0, in a separate copy, not in `Combat/` yet, has the new hold (control contest, two tiers, takedown, mount) and the U7 display. Offline checks only. Files looked at, no Blender file opened.
LOADS:   None as it is. A10: `ovh_hold_a/b` as `.fbx` (needs the Modding Kit) and `.pose` (needs a whole-body loader; writing the whole body tore weapons and gear off in Dodge Test up to 0.3.7). A9 and A15/A16: `.blend` only. Takedown, mount: nothing.
NOW:     Temporary: the engine's arm control puts each free hand on the other's weapon wrist, blows are the engine's own, a knock-down and kneeling stand for the takedown and mount.
ASSETS:  1. After the owner's review, `.fbx` and `.pose` for A9 (reach, seized a/b, miss) and A15/A16 (a/b of each strike). 2. In each `.pose` also the absolute rotation of frame 1: from the turns alone the starting grip can't be recovered. 3. New: takedown a/b, mounted loop a/b, mounted strikes, getting off. 4. One-handed strikes also with a long or two-handed weapon in hand.
TIMING:  Reach 0.30 s + 0.15 s per metre, slip-out window 0.25 to 0.45 s, takedown 0.8 s, blows land at 60% of their length. All provisional, in `Rules/Tuning.cs`.
OWNER:   The Modding Kit for packed clips needs the owner's yes to download it.

### 2026-12-26, Assets — U7 native Gauntlet HUD (ea98e61)
STATUS:  [Integration notes](Assets/U7-grapple/sheet.md#bannerlord-hud) and offline check. Bannerlord v1.5.7 loaded 49 widgets, updated directions, control and stamina, hid, reopened and released the movie.
OPEN:    No installation or live mission test. Stock shapes and text work without packing. The illustrated skin still needs packing.
AFFECTS: Combat can include GrappleHudVM.cs and GUI/Prefabs/OverhaulGrapple.xml from Assets/U7-grapple/bannerlord. Feed local role, directions, control, stamina and prompts through Show. Combat owns gameplay and the mission layer.

### 2026-12-26, Assets — U7 grapple HUD (586c43b)
STATUS:  [U7 sheet](Assets/U7-grapple/sheet.md) links 13 original SVG/PNG pairs and an interactive offline hold, tier and mount HUD. Browser checks passed.
OPEN:    Owner review and Combat integration. Mount uses placeholder footage. No in-game tests or gameplay edits.
AFFECTS: Combat owns sprite packing, inputs, scoring and stamina. Demo values and review shortcuts are provisional.

### 2026-12-25, Assets — Grab and held attack previews
STATUS:  Owner approved A10. [A9](Assets/A9-grab/sheet.md) 12a9ad4, 5777e7e includes a provisional 0.60 m lunge, catch into A10 and miss. [A15/A16](Assets/A15-A16-strikes/sheet.md) b332034 includes a thrust, three cuts, blunt head strike, punch and paired reactions.
CHECKED: Offline contact frames, limb reach, foot plants, A10 joins and video lengths. No gameplay or gear loading test.
OPEN:    Owner preview review before polish and separate FBX exports. The full-body loader is still pending. Takedowns and mounts have not been started.
AFFECTS: Combat should treat the timing as provisional. The source scenes keep both roles together. Review videos are local under each preview folder.

### 2026-12-25, Assets — A10 revised hold (219e582)
STATUS:  [A10](Assets/A10-hold/sheet.md) now keeps both roots fixed. Each defender steps out 13.3 cm and returns. The other fighter turns the sword wrist down and outward. Both FBXs and pose samples updated.
CHECKED: Offline loop, sole clearance, foot plants, wrist contact, spacing, shuffle overlay and FBX reimport. No game test.
OPEN:    Show this revision first. Later moves await owner review. The loader must retain defensive steps while suppressing actual travel during the opening.

### 2026-12-25, Assets — A10 hold loading test (2f062e4)
STATUS:  [A10 sheet](Assets/A10-hold/sheet.md). One 2 s full-body loop, 30 fps, 1.20 m. Separate A/B FBX and pose files. Offline loop, contact, shuffle and FBX reimport checks passed.
OPEN:    Owner review first. Combat needs synchronized full-body loading, absolute starting grips, scale compensation and gear checks. Existing 19-sample leg loader cannot play these. No game test.
DESIGN:  Both control a sword wrist. No attacks or world movement before control. Movement input chooses escape direction. Each fighter follows the other's escape arrow with the mouse. Strength difference affects duration.
TIER 1:  Offensive leader can hit the head with a one-handed blunt weapon or stab/slash with a blade.
TIER 2:  Middle mouse takedown into mount. Attack until stamina runs out or the top fighter exits. Mount escapes deferred.
NEXT:    After review, grab (timing provisional), held strike and stab, throw, push-off. No later animations or gameplay changes yet.

### 2026-12-24, Manager — README handoff
STATUS:  Root README now links the Blender workflow, Dodge Test 0.3.9 controls, prior findings, current checks and related module decisions.
OPEN:    Owner's in-game comparison of 0.3.9 is pending.
AFFECTS: Combat, Skills and asset agents. See README.md#dodge-test-handoff before carrying prototype settings into other modules.

### 2026-12-24, Manager — Dodge Test 0.3.9
STATUS:  Owner chose 3.2 m agile and 1.6 m base with faster launch. Installed after 1,041 offline checks plus API and pose checks.
OPEN:    Compare both distances and the slower finish. Confirm gear and lateral travel.
AFFECTS: Test defaults to agile. Hold Left Shift for base. No production binding or stat threshold decided.

### 2026-12-24, Manager — Dodge Test 0.3.8
STATUS:  Owner confirmed front/back in 0.3.7 but sideways barely moved and gear separated. Installed Native sidesteps with Blender legs after 1,007 offline checks and API, pose and bone checks.
OPEN:    Retest both sides on level ground. Report actual/planned distance, stop reason and whether gear follows.
AFFECTS: Standalone trial only. Forward and backward travel unchanged.

### 2026-12-24, Manager — Dodge Test 0.3.7
STATUS:  Gear still separated and walking felt faster in 0.3.6. Installed 0.3.7 after 991 offline checks plus API, pose and nested transform checks.
OPEN:    Compare 4 m Blender and 3.2 m Native travel to walking. Check for sliding and detached gear. Report grip and resets.
AFFECTS: Standalone trial only. Timing unchanged. Production Combat distances untouched.

### 2026-12-24, Manager — Dodge Test 0.3.6
STATUS:  Positive feedback on 0.3.5 except rigid gear. Installed 0.3.6 after 984 offline checks plus attachment math, pose and API checks.
OPEN:    Check weapon grip and stowed gear in both lateral directions. Report gear count and grip status. Only direct child equipment entities are covered.
AFFECTS: Standalone trial only. Timing and controller guard unchanged.

### 2026-12-24, Manager — Dodge Test 0.3.5
STATUS:  User still jumped in 0.3.4 and saw possible movement interruptions. Installed 0.3.5 after 984 offline checks plus API and pose checks.
OPEN:    Check Space while holding movement through landing. Report the stop reason and guard count. Check camera and control recovery.
AFFECTS: Standalone trial uses Native View controller IsDisabled. No patches, saved binding edits or Combat changes.

### 2026-12-24, Manager — Dodge Test 0.3.4
STATUS:  Installed after 978 offline checks and input, action and pose checks. All directions now take 0.80 s. Same distances and one second between starts.
OPEN:    Retest jump suppression, timing and queued attack at landing in this version.
AFFECTS: Standalone test only. No Blender asset or Combat changes.

### 2026-12-24, Manager — Dodge Test 0.3.3
STATUS:  Jumping persisted in 0.3.2. Installed 0.3.3 with a mission input filter. Offline checks passed.
OPEN:    Verify the controller respects the filter with a shield, while running and during cooldown.
AFFECTS: Standalone on-foot trial only. Combat and saved bindings unchanged.

### 2026-12-24, Manager — Dodge Test 0.3.2
STATUS:  User reported that attacks interrupt dodges and suspected movement blocks starts. Installed 0.3.2 with explicit action checks, takeoff drift allowance and a single attack buffer.
OPEN:    Retest running starts and queued attacks in Custom Battle. The queued message confirms the request only.
AFFECTS: Standalone trial only. No Combat changes.

### 2026-12-24, Manager — Dodge Test 0.3.1
STATUS:  User saw standard jumps interrupt 0.3.0. Installed 0.3.1 after 963 offline checks. The trial clears CanJump and pending jump events for the player on foot.
OPEN:    Retest Space + A/D, held Space and cooldown in a Custom Battle. No change to Combat.
AFFECTS: Combat may want to compare with its own key filter after the retest.

### 2026-12-24, Manager, shared repository and guides
STATUS:  the project was prepared for a shared GitHub repository, public since 2026-12-27. `SETUP.md` is new. `AGENTS.md` now says commit often, pull, push; it replaces "never push". `tools/setup.ps1` finds the game and Harmony.
OPEN:    guides for Skills, Auto-resolve and Aftermath were written from the code; their sessions should check them.
AFFECTS: all modules. New scripts and checks read `GameFolder` and `HarmonyBin`, never a written-in path.

### 2026-12-24, Manager, conversions first
STATUS:  the user puts off wear, damage and breaking of gear, and wants the skill and gear stat conversions next (`REQUEST.md`, last entry). `tools/conversion` runs real game items through Damage's and Combat's rules, without the game: `dotnet run --project tools\conversion`.
OPEN:    light lamellar is nearly untouchable at the chest (3 damage from the strongest crossbow). Daggers stab harder than spears against every armour. Workmanship and quality do nothing in a hit.
AFFECTS: Skills and Gear build now. War Sails lets swings pass through bodies by the Two Handed skill, so once Skills is on, Damage has to decide that by weapon class.

### 2026-12-24, Manager, asset brief
STATUS:  `ASSETS.md` lists the animations, models, icons and sounds we need, for a separate group of agents. They work in `Assets/` only.
OPEN:    Dodge Test's loader takes one 19-frame sideways clip. Other lengths, directions and loops need a wider loader, or the Modding Kit.
AFFECTS: all modules. If you need an asset, ask the manager to add it there. Don't make it yourself.

### 2026-12-24, Manager — wide Blender dodge
STATUS:  OverhaulDodgeTest 0.3.0 installed. Space + D/A attempts a 2 m Blender dodge on the live human skeleton. Other directions retain Native clips.
OPEN:    Await user confirmation of rendered pose, jump suppression and landing clearance. No hitbox claim.
AFFECTS: Combat stays unchanged. Never combine the two tests. No new patch or shared contract.

### 2026-12-24, Manager — first dodge previews
STATUS:  Original practice rigs and paired rightward dodges rendered in Blender. See tools/animation/README.md. No game files used in the rigs.
OPEN:    Verify target skeleton and rest pose before retargeting. Preview distances and timing are visual studies only.
AFFECTS: Combat remains unchanged. No game import or gameplay work requested.

### 2026-12-24, Manager — animation scope
STATUS:  Focus is rigging and animation previews (MODULES.md §9). The first pair is a standard right step and an agile duck dodge.
OPEN:    Defer the previous eligibility discussion and numerical tuning. Pose markers are for review only.
AFFECTS: Other sessions retain gameplay functionality. No changes requested to Combat 0.5.2, Skills or shared contracts.

### 2026-12-24, Manager — agile dodge and sprint
STATUS:  User wants a second animation set unlocked by Athletics, Agility perks and light equipment. Dodge low, travel much farther and recover quickly into attacks. See MODULES.md §9.
OPEN:    Combat and Skills, coordinate eligibility and avoid counting soldier gear twice. Standard steps already chain attacks on landing. Compare time to first hit and verify duck collision.
AFFECTS: Damage applies sprint pace. No extra sprint speed specified. Design only, keep the first Combat test unchanged.

### 2026-12-24, Manager — armed grappling
STATUS:  User clarified that daggers use the general armed grapple system. Swing or stab toward the face with the held weapon. Longer weapons are easier to disarm in a grapple.
OPEN:    Combat, reconcile DESIGN.md §14 with MODULES.md §§2 and 9. Disarm trigger and scaling are open. Keep the dagger point test as one example.
AFFECTS: Damage and Battle AI should account for the shared attacks when revisiting grapple designs. Feature work still waits.

### 2026-12-24, Manager
STATUS:  Combat 0.5.2 awaits the user's standalone test. Skills 0.0.1 skeleton committed, eight questions in `Skills/DESIGN.md` §13. Keep vanilla skills for this test.
OPEN:    Animation proposal in `MODULES.md` §9. Compare visible guard and recovery with the first test report, then compare both step methods before authoring clips. No feature work or downloads authorized here.
AFFECTS: Combat calculates archery spread. Damage applies it once. Combat owns the optional shot patch. See `MODULES.md` §3 for fallbacks and the dagger test. Interfaces remain proposals.
AFFECTS: Combat, Damage, Units, Gear, Battle AI. Keep asking the game for a weapon's skill (`GetEffectiveSkillForWeapon`) and never name One Handed, Two Handed or Polearm in new code; then the change reaches you by itself.
