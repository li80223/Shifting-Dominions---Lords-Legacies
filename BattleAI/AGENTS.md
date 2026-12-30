# Battle AI: guide for AI agents

Read the root [AGENTS.md](../AGENTS.md) first: the user's rules, git and handing over are there and apply here.

Module `OverhaulBattleAI` will decide how soldiers, units and commanders behave in battle. **Version 0.6.8 does one thing in the game: careful soldiers in field battles** (DESIGN.md §4.10). 0.2.0 ran in two battles on 2026-12-25; 0.3.0 ran in a duel that evening. 0.4.0 (bursts of blows), 0.4.1 (careful in a charge too, guard hints), 0.4.2 (one rule for recovering breath, safe bursts, a lone man may step back), 0.4.3 (Combat 0.14.0's costs) and 0.5.0 (a burst belongs to one opponent, blows only within reach of him) are offline only and not installed. The other rules in `src/Rules` are used only by the tests.

**One step at a time.** On 2026-12-25 the user asked for soldiers who are more cautious and don't cram into each other, with the game's block movement kept; after that lock-on, then grapples. Commander's plans, morale and volleys stay disconnected until they say so. Meanwhile: when `Contracts/` or a neighbour's design changes, check that this still builds and that the design still fits.

## Where to start

1. [DESIGN.md](DESIGN.md): §1 the user's wishes, §2 what the game does, §4 the rules, §9 open questions, §10 options, §11 the build order.
2. [Tuning.cs](src/Rules/Tuning.cs): the numbers.
3. [Doctrine.cs](src/Rules/Doctrine.cs): what each kind of unit and culture is like.

| To change | Look in |
|---|---|
| Any number, except those in the next two rows | `src/Rules/Tuning.cs` |
| A culture, a kind of unit, its jobs, when it attacks by itself | `src/Rules/Doctrine.cs` |
| Undecided design questions, each with a switch | `src/Rules/Choices.cs` and DESIGN.md §10 |
| What a unit does from moment to moment: shapes, riders' passes, jobs | `src/Rules/Conduct.cs` |
| Picking a strategy, roles, phases, new plans, returning to the plan, direct orders | `src/Rules/Commander.cs` |
| Names of strategies and phases, what makes a unit leave the plan | `src/Rules/Plan.cs` (jobs are in `Doctrine.cs`) |
| Morale of a unit | `src/Rules/Morale.cs` (sizes of shocks are at its end) |
| Shooting: odds, volleys, friends in the way | `src/Rules/Volleys.cs` |
| Attacks, punishing a miss | `src/Rules/Commitment.cs` |
| Grapples, men beside a pair, without a weapon | `src/Rules/Grapple.cs` |
| When men fight as individuals | `src/Rules/Scale.cs` |
| How units are worked out from soldiers | `src/Rules/BattleUnit.cs` |
| Careful soldiers: risk, opening, where a man or a line stands | `src/Rules/Distance.cs` |
| Careful soldiers among their friends: spacing, stepping in, patience | `src/Rules/Engagement.cs`, numbers in `Tuning.cs` |
| Foot soldiers against cavalry (charging, passing, halted 4-man converge/seize) | `src/Rules/Riders.cs`, tests in `tests/RiderTests.cs` |
| Many against one: who faces an enemy, whose turn it is | `src/Rules/Turns.cs`, used in `Engagement.cs` |
| How fast they go: combat walk, run, sprint | `src/Rules/Pace.cs`, numbers in `Tuning.cs` |
| Who a soldier's opponent is, and in what role | `src/Game/Opponents.cs` (the only place that asks the game or sets a target), `src/Rules/Opponent.cs`, `Pairing.cs`, `Targeting.cs` (who has to be given back) |
| Breath and stamina: when a man rests | `Rests` in `src/Rules/Engagement.cs` |
| How they are joined to the game | `src/Game/CarefulSoldiers.cs` (reads the battle), `Feet.cs` (changes the step), `CareLog.cs` (report) |
| Start-up | `src/Game/SubModule.cs` |

`src/Rules` uses no game types. Keep it so, or the offline tests stop compiling.

## Build and check

From the project root:

```powershell
dotnet run --project BattleAI\tests
dotnet run --project BattleAI\tests -- morale volleys
powershell -NoProfile -ExecutionPolicy Bypass -File BattleAI\build.ps1
```

| Step | Needs the game | A pass looks like |
|---|---|---|
| Tests | No | Last line `375 passed, 0 failed`, exit code 0 |
| Build | Yes | Lists `OverhaulBattleAI.dll` and `OverhaulBattleAI.Bridge.dll`, in `BattleAI\build`, exit code 0 |

- `-- skill` prints how clearly the better man wins, and what each assumption does to that. With the variable `SHORT` set, `-- table` prints only the fights by skill.
- `-- why` prints how much each rule and assumption is worth in them. `-- table` prints the simulated fights with timed blocks and checks nothing.
- Words after `--` run only those groups; a wrong word lists them. Failures are repeated at the end.
- The group `battles` runs whole battles (`tests/BattleSim.cs`) and takes most of the time, about 15 s. A "stuck" line names a stalemate and what each unit was doing. Its field is made up: use it to find stalemates and crashes, never to tune balance.
- Build `Contracts` first, 0.3.4 or newer; only `bridge/` needs it. The built bridge also runs with an older one.
- The build stamps in the newest commit at that moment, so build again after the last commit. There are no Harmony patches, so `tools\patch-check.ps1` has nothing to test.
- Game somewhere else: set `$env:GameFolder = '<path>'` before the build.
- The build installs nothing. The module folder would need `SubModule.xml`, and both libraries in `bin\Win64_Shipping_Client\`.

## What must stay true

- **The game keeps moving the blocks.** Careful soldiers change only the step toward or away from a near enemy and how long steps are, never attack, guard or orders. With the switch off, nothing is changed.
- **The user's wishes** in DESIGN.md §1. The two examples, steppe horsemen and cataphracts, have their own group of tests.
- **Ours and the user's ideas stay apart.** The tables for cultures and kinds are suggestions. Don't write them up as decisions.
- **Ownership** (`MODULES.md` §1): `BattleMoraleModel`, tactics and formation behaviours are ours. Soldiers' stats, including the AI's skill numbers, are Damage's. Guards, parry, sprint and push are Combat's.
- **The module works alone.** Enemies and custom battles have no lasting units, so there is always a worked-out one.
- **We choose where a man stands, never what a hit does.**

## Traps

From reading the game's code. The first two battles confirmed only that the engine asks us about soldiers' steps, in the man's own frame.

- **Add components to a soldier only in `OnAgentBuild`.** The engine may go through them on its own threads later.
- **`Formation.IsLoose` is true for everything but a shield wall.** Ask for the arrangement order instead.
- **`Feet` may run on any thread.** It reads one decision that is swapped as a whole, and asks nothing of the formation or of other soldiers.
- **Copied from Units:** unit sizes per culture (`Doctrine.cs`) and training per tier (`Tuning.cs`). If `Units/src/UnitRules.cs` changes, change them here.
- **Copied from Damage:** where a weapon stops biting (`InsideShare` in `Tuning.cs`, 0.6 of its length). If `Damage/src/Rules/Tuning.cs` changes, change it here.
- **Copied from Combat:** the archery table (`BowHalfM` and the rest) and the chance to lose a weapon (`DisarmMost`, `DisarmFullM`, `ParriesToDisarm`), both in `Tuning.cs`. If Combat changes them, change them here. The tests compare the odds with Combat's written tables, not with its code.
- **Also from Damage:** what a weapon does in a hold (`UpClose...` in `Tuning.cs`) is a rough line after its `Reach.cs`.
- **`HoldMove` exists in the contracts and in `Grapple.cs`.** A bridge must translate by name, never cast by number. `AttackTimes` differs in content too (DESIGN.md §7).
- **Never roll luck again each time a unit looks.** Take it from `Dice.Of(battle, unit, enemy)`; otherwise a raw unit sees a weakness sooner or later, whatever the enemy does.
- **`src/Rules` must also build for `netstandard2.0`.** The tests run on .NET 10 and accept more (`Math.Clamp`, `MathF`), so run the build too.
- **The game's tactics mix units.** They split and merge formations by class. Take them off a side before giving it one formation per unit, but keep `TacticCharge`: the game looks for it when no enemy is left.
- **Setting a behaviour's weight throws** if the formation doesn't have that behaviour. Add ours to every formation first.
- **Don't derive a behaviour from `BehaviorCharge`.** The game checks for one of that type before it gives a formation its standard set, and would skip the set.
- **Two behaviours of the same type count as equal** to the game.
- **Names shown to the player** are looked up by class name. A new behaviour must override `GetBehaviorString`. A new tactic's name is looked up when the player serves under another lord, and has no text.
- **A soldier's preference table is reset** with every new movement or arrangement order.
- **`SetHasOnAiInputSetCallback` is one switch per soldier,** shared with Combat. Never switch it off, and change only movement in `OnAIInputSet`.
- **`Agent.Defensiveness` is overwritten** when an order changes to or from a charge, shield wall, circle or square. Each change works out all the soldier's stats again, so don't set it every tick.
- **Helpless men** (Damage) are kept in place by a speed limit. Give them no orders.
- **The version** stands in `SubModule.xml`, both projects and `SubModule.cs`. Change all four.
- **Set no speed limit on soldiers.** The game overwrites it for formations all the time, and Damage holds fallen men with it.
- **Each contracts service sits in its own method in `bridge/Bridge.cs`,** behind `Known`. The installed contracts library may be older and lack one; that must count as no answer, not as an error.
- **All distances go through `Distance.Reach` and `HisReach`** with a `Facing`, so that Combat's quick step counts everywhere.
- **Combat must load after us** (`ModulesToLoadAfterThis`): it freezes a man's step while he recovers, and the last one to change the input wins.
- **`tests/CrowdSim.cs`** is made up like `BattleSim.cs`: use it to find crowds and stand-offs, never to tune balance.

## Good next tasks

| Task | Ask the user first? |
|---|---|
| Compare DESIGN.md §4.5 with Combat's stabs, guard speed and locked-in attacks, and Damage's long weapons up close, once committed | No |
| Rules for neighbours helping each other in small fights (DESIGN.md §4.1) | No |
| Step 1 of DESIGN.md §11, watching only | Yes: it starts the features |
| Settle the questions in DESIGN.md §9 and the options in §10 | They decide |
