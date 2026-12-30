# Guide to the Combat module

Read the root [`AGENTS.md`](../AGENTS.md) first: the user's rules, setup, git and handing over are there and apply here.

Combat changes how fighting is controlled: a ready stance on `Q` (with or without an enemy nearby, and lock-on up to 35 m) that gates melee and ranged combat on foot and reduces movement speed, manual three-direction blocking and timed parries, three swings plus a stab or bash, weapons that beat weaker guards, guards that take time to move, stabs that only a timed sweep turns aside, committed attacks, live ranged camera sway and breath/stamina (`IAim`), sprint override on Left Shift, pushing, quick steps, and AI soldiers obeying the same stance, stamina and spread rules. Everything is on from the start of a battle. Version 0.16.0, checked offline against the game and `Damage` libraries.

It doesn't have: sprint or pushing for other soldiers, armour's effect on breath, an animation for the quick step, or double daggers as real weapons.

## Where to start

1. [`DESIGN.md`](DESIGN.md) §2 (controls), §5 (stabs, guard speed, distance), §13 (committed attacks), §10 (ownership and contracts), §11 (F11, test steps) and §12 (what the user decided). §1 says what the engine allows and how sure we are of each point.
2. `src/Features.cs`: every switch.
3. `src/PlayerControls.cs`: what happens each tick. `BeforeControls` reads keys and decides, the game's controller runs, `AfterControls` corrects its flags.

| To change | Edit |
|---|---|
| Any number (ranges, times, costs, strengths) | `src/Rules/Tuning.cs` |
| Which weapon beats which guard, parry timing | `src/Rules/Blocking.cs`; the patch around it is `src/Guards.cs` |
| How long a hit's answer is remembered | `src/Rules/HitLedger.cs` |
| Swings, stab, bash, what follows a quick step | `src/Rules/Controls.cs` |
| Picking, keeping and switching targets | `src/Rules/LockOn.cs` |
| Attack or block that gets him ready, and the delay | `src/Rules/Readying.cs`, `GetsReady` in `src/PlayerControls.cs` |
| The short block of a weapon, close quarters, soldiers' timing | `src/Rules/ShortBlock.cs`, `src/TimedBlocks.cs`; the player's input: `ShortBlocks` in `src/PlayerControls.cs`; soldiers': `src/SoldierGuards.cs`; tests: `tests/ShortBlockTests.cs` |
| Who counts as an attacker | `src/Rules/Foes.cs` |
| Our keys (Q, Left Shift, F10, F11) | `src/PlayerControls.cs` |
| Which of its keys the game sees | `src/KeyFilter.cs` |
| Our own block: whose side, soldiers' eyes and mistakes, what they do with their input | `src/Rules/SoldierEyes.cs`, `src/SoldierGuards.cs`; both ways in from the engine: `AfterDefend` and `BeforeHit` in `src/Guards.cs` |
| What a guard does to a swing or a stab, all rules together | `Blocking.Meet` in `src/Rules/Blocking.cs` |
| How long a guard takes to move, when a sweep turns a stab, soldiers' chances | `src/Rules/GuardMove.cs`; watching every soldier: `src/GuardMoves.cs` |
| The locked player's guard: its three sides, who turns it, letting go so the engine turns it (`GuardHold`), the sweep, the mouse flick | `src/Rules/GuardTurn.cs`, `src/GuardDirection.cs` |
| Wind-up, release, recovery | `src/Rules/Commitment.cs`; freezing player and soldiers: `src/Committing.cs`; the player's buttons: `Controls.cs` |
| Sprint, breath, exhaustion and the stamina for a battle | `src/Rules/Breath.cs`, `src/Exertion.cs` |
| Soldiers' parries, reaction, when a man is open | `src/Rules/Soldiers.cs`; everyone's breath and what Battle AI reads: `src/Men.cs` |
| The dot and what Q takes | `LockOn.Tap` and `DotSight` in `src/Rules/LockOn.cs`; `src/Dot.cs`, `GUI/Prefabs/OverhaulCombatDot.xml` |
| The display on foot: words, fading, the OPEN mark, the line | `src/Rules/Display.cs`; `src/StatusView.cs` (also the names of bound keys), `GUI/Prefabs/OverhaulCombatStatus.xml` |
| The two bars on horseback | `src/BreathBar.cs`, `GUI/Prefabs/OverhaulCombatBreath.xml` |
| Men on the ground, getting up early | `src/Rules/Ground.cs`, `src/Grounds.cs` |
| Pushing | `src/Rules/Push.cs`, `src/Pushing.cs` |
| Quick step | `src/Rules/Step.cs`, `src/QuickStep.cs` |
| What we read from a soldier or weapon | `src/Fighter.cs` |
| Grappling: the rules, when a soldier dares it, and the engine side (what F11 turns off after the new grappling) | `src/Rules/Grapple.cs`, `src/Rules/SoldierGrab.cs`, `src/Grappling.cs` |
| Seizing and dragging a rider on foot (`IRiderDrag`, cooperative AI pile-on, `IHitsNeeded`) | `src/Rules/RiderDrag.cs`, `src/Rules/RiderDragTuning.cs`, `src/RiderSeizing.cs`, `tests/RiderDragTests.cs` |
| The display of the new hold. `GrappleHudVM.cs` and `OverhaulGrapple.xml` are unchanged copies of `Assets/U7-grapple/bannerlord`: change them there, then copy both | `src/GrappleHud.cs`, `src/GrappleHudVM.cs`, `GUI/Prefabs/OverhaulGrapple.xml` |
| The new hold's animation A10: playing it, and the module it comes in | `src/HoldClip.cs`, `animations/` (its `README.md` first) |
| The temporary hands of the new hold, by the engine's arm control, when there is no animation | `src/HoldPose.cs` |
| The new hold as a contest: control, tiers, blows, wrenching a weapon away, the mount, how soldiers take part | `src/Rules/Contest.cs`, `src/Contesting.cs`, `tests/ContestTests.cs` |
| Whom a grab goes for, and the lunge that carries a man | `src/Rules/GrabPick.cs`, `src/Lunge.cs` |
| The step with a blow, soldiers' sprint | `src/Rules/StepIn.cs`, `src/StepAttacks.cs`, `src/Sprints.cs` |
| Bursts: worn guards, how blows end, swings getting slower and weaker | `src/Rules/GuardWear.cs`, `src/Blows.cs`, `src/Guards.cs` |
| Against spamming: what a blow costs by how it ended, blows without a pause | `src/Rules/Tempo.cs`; paid in `Men.Strikes` and `Men.Settle`; the simulated duels: `tests/FightTests.cs` |
| Armour that throws a blow back | `Bounce` in `src/Rules/Commitment.cs`, `src/SubModule.cs` |
| The player's ready/shooting stance pace, and AI soldiers' stance clamping | `src/Rules/GuardedPace.cs`, `src/Pacing.cs`, `Committing.StancePace` |
| Archery and ranged combat: spread, live arrow sway, ranged breath/stamina, `IAim` | `src/Rules/Aim.cs`, `src/Aiming.cs` |
| Questions the user hasn't decided, as settings | `src/Rules/Choices.cs`; numbers in `Tuning.cs` marked UNDECIDED; the list in `DESIGN.md` §16 |
| What F11 turns down, and all switches | `src/Features.cs` |
| Startup, patching, per-battle clean-up | `src/SubModule.cs` |
| What other modules see | `bridge/Bridge.cs`, loaded by `src/ContractsLink.cs` |

`src/Rules/` uses no game types, and `tests/` compiles only that folder. Put decisions there and engine calls outside it.

## Build, test, check

From the project root, in PowerShell, in this order:

```powershell
dotnet run --project Combat\tests
dotnet build Contracts -c Release -o Contracts\build
powershell -NoProfile -ExecutionPolicy Bypass -File Damage\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\build.ps1
dotnet run --project Combat\check
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\check\load-check.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Combat\build\OverhaulCombat.dll -Steps "OverhaulCombat.KeyFilter.Apply,OverhaulCombat.PlayerControls.Apply,OverhaulCombat.Guards.Apply,OverhaulCombat.GuardDirection.Apply"
```

| Command | A pass looks like | Needs the game |
|---|---|---|
| `Combat\tests` | Last line `All checks passed` | No |
| `Contracts`, `Damage\build.ps1`, `Combat\build.ps1` | Exit code 0; the two scripts list their two libraries | All but `Contracts` |
| `Combat\check` | Last line `All checks passed`, and no `SKIP` line | Yes |
| `load-check.ps1` | 9 `PASS`, no `FAIL`. Must run in `powershell`, not `pwsh` | Yes |
| `patch-check.ps1` | 4 `OK`, then 9 patched methods, `SandboxAutoBlockModel` (the campaign's) among them | Yes, and Harmony |

- `Combat\check` tests against Damage's build. Without one it prints `SKIP` and still passes; with an old one it tests the old one.
- If you add a patch class, call it in `src/SubModule.cs` and add it to `-Steps` here and in `DESIGN.md` §11.

## What must stay true

- **Methods we own:** the list is in `DESIGN.md` §10. Patch nothing else without getting it into `MODULES.md` §1.
- **Broken guards:** Combat alone decides whether a guard holds, and reports the strain. Damage alone decides the force left. Never change a hit's damage or force here, nor take anything off for distance. An attack that goes past the guard is reported as `Open` with strain 5.
- **Stabs:** the guard that turns by itself must never stop one, or the user's sweep means nothing. Only a move by hand counts.
- **Every battle starts with everything on** (the user, 2026-12-26). The first F11 is the newer grappling, the others only turn things down, in words, and it says when it starts over. Anything that only the game can prove goes behind a switch in `Features.cs` that turns itself off after an error.
- **The battle's stamina** drops only when an effort finds no breath (the user, 2026-12-26). Don't bring back a small cost for every effort.
- **A blow's strength** is told through `IBlowStrength` and taken off by Damage alone. Guard wear already follows the slower swing: don't multiply it in there too.
- **With F11 at `Off` we publish nothing about hits,** so Damage uses the game's own results.
- **Errors never cost the player his controls.** A failed patch removes all our patches. An error in the controls returns to the game's own for that battle. Guard turning, breath bar and quick step switch themselves off alone. Keep new engine calls inside this.
- **The player's block-direction option** is changed only during the controller's tick and restored in a finalizer. It must never be saved.
- **Combat runs alone.** Only `bridge/` references the contracts, and they are loaded only from the `OverhaulContracts` module.
- **Single player only.** The controls and the blocking rules stand aside in a network session.
- **The decisions in `DESIGN.md` §12 are the user's,** and so are the rules quoted in §5 and §13. The choices listed under them as ours may change after a test.

## Traps

- The engine's "down" attack is the stab. `Top` in our rules is the engine's "up".
- `GetBlockDirection` must return the enemy's *attack* direction, not the guard. Setting guard flags ourselves needs the mirrored side.
- **Never place a body (`TeleportToPosition`) while its blow is let go:** the blow then touches nobody (seen 2026-12-25, 7 of 7). Finish the movement in the wind-up.
- **The engine takes a guard's side only when the guard is raised** (seen in the first test). Asking a held guard for another side does nothing, even through a hit. Let go first: `GuardHold` in `src/Rules/GuardTurn.cs`.
- The engine stops a stab only with the guard of the stab's own side, "down" or "up". That is why a sweep passes through it. Without that, our rule is never asked.
- The engine's own "parry" is a guard that has just come up. If it counted against stabs, or before the guard is halfway, soldiers would parry nearly everything.
- A shield covers the whole front in the engine. Don't let it open while it turns, or turning it is worse than leaving it still.
- Three things turn a man: the game's controller, the lock-on, and the engine for soldiers. `AfterLook` has the last word for the player; for soldiers `Committing.Tick` puts the look back.
- `OnAIInputSet` only comes after `SetHasOnAiInputSetCallback(true)`, and nothing in the game's code shows it working. The log says when the engine first asks.
- Never switch that callback **off**: Battle AI plans to use it too, and there is one switch per soldier.
- Whoever freezes someone must free him: on being struck, on mounting, when the level or mode changes, and after an error. `Committing.LetGo` is the only place that does it.
- Mouse units are a guess (`FlickDistance`). The test log writes the quickest movement each time right mouse is let go.
- `GetDefendCollisionResults` runs for every soldier, on several threads, and may be asked twice about one attack. Don't touch the UI or unlocked state there; `TestLog.Show` is safe.
- Movement can arrive as a vector or as flags. Read it with `Fighter.MoveInput`; the flags alone may miss it.
- Speed set directly on a soldier is overwritten by the stat model, which Damage owns. Use `ICombatPace`. Without Damage and Contracts, sprint switches itself off.
- `Men` keeps one breath per soldier, also the player's; `Exertion.Breath` is that one while stamina is on and his own otherwise. Read breath with `Read(now)`: `Left` alone is what it was when somebody last asked.
- `BannerlordConfig` needs the running engine, so `check` can't cover putting the block option back.
- The player controller's library is in `Modules\Native`, not the game's main `bin`. That library (`TaleWorlds.MountAndBlade.View`) and SandBox are not approved for decompiling.
- Features switched off after an error stay off until the game is closed. The F11 step lasts only for the battle.
- `Damage/check/RealCombat.cs` sets our `TestLevel` by name through reflection. The names changed in 0.14.0 (`Off, BlockOnly, NoExtras, NoGrapples, Everything`, and since 0.15.0 `NewGrappling` above it).
- The version is written in five files: `SubModule.xml`, both `.csproj` files, `src/SubModule.cs` and `DESIGN.md` (three times). This guide names it too.

## Not proven in the game

Everything, but most of all: whether an ordinary weapon really passes a beaten guard (guard speed and stabs rest on it too), whether the engine sees the guard during a sweep, whether a soldier's facing stays frozen after the release, whether letting go for a moment is enough to turn the guard, whether a kick behind a guard becomes a bash, and which quick step works. The test steps, in two rounds for Combat alone, are in `DESIGN.md` §11. The user runs them.

Logs go to `Modules\OverhaulCombat\Reports\` in the game folder: `combat-test.txt` (added to after each battle), `patch-error.txt` and `contracts-error.txt`.

## Good next tasks

Without asking first:
- After a test, fix what `combat-test.txt` shows. This comes before any new feature.
- Grappling and archery have rules and offline tests (`DESIGN.md` §14 to §16), but no engine side. Keep it that way in the build the user tests: anything new gets its own switch.
- Armour's effect on how fast breath returns (`DESIGN.md` §6).
- Work out how soldiers whose weapons can't guard should parry and back away (`DESIGN.md` §7), and sweep on purpose instead of by chance. Design first: the engine hook is untested.

With the user's yes:
- Installing the module for its first test.
- Reading `TaleWorlds.MountAndBlade.View`, if the guard doesn't turn correctly.
- Dropping one of the two quick steps.
- Animations for the step and sprint, which may need the Modding Kit (a download).
- Publishing reach and guard speed for Battle AI (`DESIGN.md` §5): the manager adds the contract first.
- Sprint and pushing for other soldiers: it belongs with Battle AI, which the user hasn't started.
