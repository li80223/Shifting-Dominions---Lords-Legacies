# Bannerlord overhaul: modules, contracts and working rules

Read the root `AGENTS.md` first, then this; where things stand now is in `STATUS.md`. The manager owns both files and `Contracts/`; others ask it for changes. **"The user" below is the project's owner,** except where it is about someone's own PC or game (`AGENTS.md`, *Who is who*). A "session" is one agent working on one module, in whatever app.
Status: 2026-12-24. Map, Damage, Combat and Units await game tests; Skills and Gear have code for custom battles that hasn't run in the game either. The other five have rules and tests but change nothing in the game (§8). Items marked *proposal* await discussion. Every open choice is in `OPTIONS.md`.

Game v1.5.7 with War Sails (NavalDLC) v1.3.7, installed wherever that person keeps it: `tools\setup.ps1` finds it and sets `GameFolder` and `HarmonyBin`.
Harmony 2.4.3 comes from Steam Workshop item 2859188632. Map, Combat and Units need it.

## 1. How modules fit together

- Each feature is a **core module** that works alone on the normal game.
- Two features meet only in a **compatibility module** (`A.B.Compat`), loaded when both are present. Core modules never reference each other.
- `Contracts` holds interfaces, plain data types and events. Only a module's `bridge/` references it.
- **One owner per game model.** The game uses one active instance of each model (damage, stats, speed, visibility...). Only the owner replaces or patches it; others ask through a contract. Harmony patches follow the same rule: one owner per method.

| Game system | Owner |
|---|---|
| Party movement, map distance, map visibility, campaign party AI scoring | Map |
| `MobileParty` (`ComputeNextMoveDistance`, `ComputeNextMoveDistanceForArmyLeader`, `GetTargetCampaignPosition`, `OnPartyInteraction`), party AI (`GetBestInitiativeBehavior`, `CalculateInitiativeScoresForEnemy`), `DefaultMapVisibilityModel.GetMobilePartyVisibilityAndInspectedState`, the map distance models' `GetDistance` | Map |
| `AgentApplyDamageModel`, `StrikeMagnitudeCalculationModel`, `AgentDecideKilledOrUnconsciousModel` | Damage |
| Player input, lock-on, block and parry, sprint, push, step | Combat |
| Standalone directional Space dodge trial in Custom Battle only, disabled with Combat, no patches | Manager test harness in `tools/DodgeTest/` (`OverhaulDodgeTest`) |
| Archery spread formula, player aim and optional `Mission.OnAgentShootMissile` patch if tests require it | Combat (rules written and tested offline, not connected to the game; §3) |
| `MissionCombatMechanicsHelper.GetDefendCollisionResults`, `MissionMainAgentController` (`ControlTick`, `LookTick`), `InputContext` game keys, `AutoBlockModel` | Combat |
| Formation behaviours and tactics, `BattleMoraleModel` | Battle AI |
| `AgentStatCalculateModel` | Damage (Combat adds sprint and handling through a contract) |
| Recruitment, party rosters, troop upgrades | Units |
| `CompanionHiringPriceCalculationModel`, `ClanTierModel` (companion limit only), `PartyTroopUpgradeModel`, `PartyUpgraderCampaignBehavior`, `PartyScreenLogic` (`Initialize`, `ValidateCommand`) | Units |
| Item stats, breakage, repair; `SmithingModel`, `BattleRewardModel` (loot); `Mission.DecideAgentSpawnEquipment` | Gear |
| Battle outfits of named troops, as data files; no game model, no patches | Troop armour |
| Which skill a weapon uses (`WeaponComponentData.GetRelevantSkillFromWeaponClass`, and a small patch on `AgentStatCalculateModel.GetMeleeSkill`), soldiers' converted skills in memory, heroes' first skills (`HeroCreationModel`), skill names, perks and branches | Skills |
| Settlement production, prosperity, workshops; `SettlementProsperityModel`, `SettlementLoyaltyModel`, `VillageProductionCalculatorModel`, `WorkshopModel`, building and trade price models, `RaidModel`, `SiegeAftermathModel` | Technology |
| Simulated (not played) battles; `CombatSimulationModel` | Auto-resolve |
| `MilitaryPowerModel` (how AI lords judge strength); `EncounterModel.GetMapEventSideRunAwayChance` (when a side flees a simulated battle) | Auto-resolve (*the module's proposal, not decided by the owner*). Map's plan also mentions both, for terrain and for pursuit (root `DESIGN.md` §2.6 and §2.7), so the two must agree first |
| Healing and lasting injuries between battles; `PartyHealingModel`. Auto-resolve and Aftermath agree that the survival chance in it needs no contract | Aftermath |
| Ambushes, surprise and the stages of a battle: who meets, where, and who was surprised | Map (*proposal*; passed on through a contract) |
| Battle phases, the "card flip" between armies (owner, 2026-12-25, `REQUEST.md`) | **Open.** *Manager's proposal:* Map runs the phases, since it has the stages, scouting and surprise. Auto-resolve works out each phase nobody plays, Battle AI chooses and plays them, Units and Gear give men and arrows, Technology what a culture can learn |
| Rebellions, new factions and other events that steer the whole campaign | Campaign manager (asks the owners above; owns no model yet) |
| `VolunteerModel`, `SettlementMilitiaModel`, `SettlementGarrisonModel`; `SettlementValueModel` | **Nobody yet.** Technology suggests Units for the first three and Campaign manager for the last |

## 2. Modules

### Map (in progress, v0.4.2)
See `DESIGN.md` and `RegionMovement/`. Blocks, committed crossings, block interactions, scouting, camouflage, scout protection. None of it has been run in game yet. Stances, ambushes, detachments and battles in stages exist as tested rules that nothing in play uses.

### Damage: damage, armour and health
- Concussive, cut and pierce each follow their own rules.
- Injury is a state machine:
  1. A heavy, fast head swing knocks down for a significant time; another hit while down knocks unconscious.
  2. A heavy, fast body swing that beats the armour's concussive protection injures internally and disables.
  3. Slicing full heavy plate is mostly ineffective but may cut exposed sections.
  4. Slicing weaker armour can damage it and eventually cut through.
  5. Piercing can defeat mail and weak or exposed parts, depending on power (a charge on horseback, a very heavy bow or crossbow).
- Bleeding from cuts and piercing weakens over time.
- Aim: high-level fights are paced out; low-level fights are fast and dominated by piercing and slashing.

### Combat: player and soldier fighting controls
- Lock on; hold an easy key to release and pick another target.
- ~~Always blocking while locked on.~~ Weapon blocks are timed, not held (owner, 2026-12-26). Right click is a timed parry.
- Some weapons can't block others and must parry. Double daggers block better than one, but neither blocks a two-handed hammer or a fast longsword.
- Mouse wheel up stabs. Three swing directions: left, right, top.
- Stabs are hard to block: a guard that just stands there doesn't stop one. It takes a timed move of the guard across, from one side to another. Changing sides takes time, and how long depends on the weapon, so some weapons are more defensive. (Added by the user 2026-12-23, `REQUEST.md`.)
- Distance is hard to close. Once closed, the shorter weapon dominates and long weapons have poor angles.
- **Commitment.** An attack has a brief wind-up, by weapon, where the aim can move. On release the fighter is frozen into his swing or stab, so an overcommitted stab can be sidestepped. Changing guard and parrying lock in too. (User, 2026-12-23.)
- **Grappling** on its own key. Someone who isn't attacking or dodging can press grapple too, for a short time, to counter. AI counters by skill. The rules are written and tested offline, not connected to the game. In a hold, push in, pull closer or press space to throw (the enemy's stamina against your strength).
- **Armed grappling** (user, 2026-12-24). Fighters swing or stab toward the opponent's face with the weapon in hand. Daggers use this shared system. Longer weapons are easier to disarm during a grapple. The disarm trigger and scaling remain open. Aiming at the face does not guarantee a hit.
- **Archery.** A nocked arrow shakes more at low skill, drains stamina and flies where it points. Ownership settled in §3. The rules are written and tested offline, not connected to the game; that waits for the first Combat test.
- Sprint; AI sprints for its first charge. Pushing by moving into an opponent, maybe knocking down when sprinting (athletics).
- Quick step on space, chained with some weapons' attacks. Built in two versions, not yet proven in the game.
- **Agile movement** (user, 2026-12-24). Above an agility threshold, switch to distinct dodge and sprint animations. See §9. The two existing quick-step tests compare movement methods for the standard step.

### Skills (0.1.0)
Blades, Blunt (including axes), Spears (including bladed polearms), Bow, Crossbow and Thrown. Athletics branches into strength and agility, Riding into shock and scout. Conversion covers soldiers and heroes in a new campaign. The new weapon list works in custom battles, checked offline only and not installed. Nothing in campaigns yet. See `Skills/DESIGN.md` §§13–14 for eight questions and the next steps.

### Battle AI
- Scale with battle size: individuals in small fights, whole blocks of units in big ones.
- Behaviour from culture, unit type, equipment and skill. Steppe horsemen evade and strike the vulnerable; cataphracts lead charges or act as hammer and anvil.
- Soldiers are careful: they respect the reach of the weapon in front of them, and closing in is a decision with a risk. (Added by the user 2026-12-23.)
- Battles are planned beforehand; units then act in "captain" mode by their training. Better-trained units stick to the plan.

### Units: recruitment and troops
- Early game is mostly followers: cheaper, easier to find from the UI, from events and quests.
- Escalation by renown and clan level, and by culture or mercenary status. The Empire drills troops; wilder cultures get units that come to them, for example after big battles.
- Losses are refilled by culture: recovery and recruitment places, or groups merging when they drop too low. *Open to discussion.*
- Civilised troops train in place, then need better gear and perhaps horses to tier up. Wilder troops rise through battle, with small new units of skilled men. Fewer promotion clicks.

### Gear: weapons and equipment
- Weapon stats: weight, balance, length, quality.
- Generic infantry weapons by tier refill broken ones. Commanders, companions and the player get more standard equipment.
- Breakage is a state machine: depends on quality, maintenance and abuse.
- Depends on settlements and technology for supply.

### Troop armour: what named troops wear in battle (started)
- Data files that replace the battle outfits of named troops, and the script that generates them. The Empire comes first (owner's pick, 2026-12-26, `REQUEST.md`).
- Loads after the game's own modules and War Sails. Needs none of our modules, publishes and reads no contracts, and can be switched on and off alone.
- Separate from Gear, at Gear's request.

### Technology: settlements and economy
- The world starts in a golden age. War raises devastation and lowers prosperity and technology, some of it lost for good.
- Technology is per settlement: what it can make and repair. It decides which troop trees and gear are available.
- Events steer history along a few branches chosen by the state of the map.
- Workshops are run from a UI and create demand, goods and consumption that traders move.

### Campaign manager (last)
- The "dungeon master": keeps the game from converging. Rebellions and new factions, saviour armies, disease, sudden raiders.
- Waits for everything else.

### Suggested additions (*proposal*)
- **Auto-resolve.** Most campaign battles are never played. Without this, armour, training and tactics would only matter when the player is there.
- **Aftermath.** What wounds, broken gear and exhausted units mean between battles: healing time, surgeons, lasting injuries. Repairing gear belongs to Gear, as both modules agree; its rules are committed but not connected to the game. Joins Damage, Gear, Units and Technology.
- **Shared basics.** One settings file for tuning numbers, one save format with versions, and a test arena that runs the same fight many times and reports the results.
- **Campaign log.** Each module reports key events from the start (battles, losses, prices, technology), so the campaign manager has history to act on and balance can be measured.

## 3. Shared ideas to fix early

- **A hit** (Combat → Damage): attacker, victim, body part, damage type, weapon weight, balance and speed, mounted or running, and how it was met (open, blocked, parried, blocked but overpowered).
  - **Settled 2026-12-23.** Combat alone decides whether a guard holds, in its patch of `GetDefendCollisionResults`, and reports the strain. Damage leaves `DecideCrushedThrough` alone and alone decides the force left, **once**, in `CalculateRemainingMomentum`. The game's own cut to 30% and a second cut in the wound rules must not both apply.
  - **Reach (2026-12-23).** Combat owns the guard: what stops a stab, and how fast a guard changes sides. Damage owns what a long weapon can still do up close, from where along the weapon the hit lands and how much room the swing or thrust had. Battle AI owns how carefully soldiers keep or close the distance. Reach is taken off a hit once, by Damage only.
  - Sprint and breath reach the soldiers' stats through `ICombatPace`. Pushes that knock down go through `IKnockDowns`, so they never count as a hit.
- **Archery** (agreed design, `Combat/DESIGN.md` §15, `f091a0b`). Combat calculates one spread for skill, draw weight, riding and wounds. Its thread-safe `IAim.TryGetSpread(int agent, out float radians)` returns zero for the player because visible aim already moves. Soldiers use a value per state, refreshed on changes such as mounting, weapon swaps or wounds.
  - Damage applies it through both stats and `Agent.GetWeaponInaccuracy`. Count wounds once. For soldiers keep movement, perks, banners and sea effects, remove extra unsteady and turning errors. Accuracy multipliers initially have no effect on the player's zero. Damage owns impacts including shields. Gear supplies draw weight, reload, ammunition and stocks. Battle AI chooses when and how far to shoot.
  - Test zero spread against a wall first. If necessary Combat replaces shot direction for affected shooters only, leaving their vanilla stats alone. Never apply both paths to one shot. Without Combat keep vanilla aim. Without Damage only player aim through the patch is possible. The interface exists and Damage 0.7.0 has its side, off by default; Combat publishes nothing yet, and no patch is built.
  - **Draw weight counts once** (settled between Combat and Gear, 2026-12-24). Gear's `BowDraw.Shake` (`IRangedWeapons`) is only a factor for how well the bow fits the man, 1 = at the limit of his strength. Combat sets the size of the shake by skill, multiplies by that factor, and adds riding, movement, wounds and breath. After the steady moment the factor is Shake × (1 + ShakeGrowth × seconds), at most 5. `IAim` carries the result to Damage.
- **Dagger in a hold** (agreed test order, `Combat/DESIGN.md` §14, `d98906d`). Try a real quick stab at 0.5 m and check the point flag in Damage's hit log. If that fails, review a short-blade exception or use `IHoldHits.TryStab`, and `IHoldSwings.TrySwing` for swings. Damage alone resolves injury.
- **An injury state** (Damage → Combat, Battle AI, Auto-resolve): what the soldier can still do, such as knocked down, weakened arm, bleeding.
- **A weapon's physical stats** (Gear → Damage, Combat, Auto-resolve): weight, balance, length, quality, condition. Until Gear exists, Damage derives them from the game's items.
- **A unit** (Units → Battle AI, Auto-resolve, Gear, Technology): a lasting group with an identity, culture, type, training, gear tier and men. The game's rosters only count men per troop type, so this needs its own store and must survive saving, splitting and merging.
- **A settlement's technology** (Technology → Units, Gear).

### The contracts (0.3.13)

The shapes are in `Contracts/Contracts.cs`. **In use** means built and checked outside the game, never in it. **Shape only** means nobody publishes it yet, so it can still change if its two sides agree.

| Contract | From | To | State |
|---|---|---|---|
| `IHitDefence`, `ICombatPace` | Combat | Damage | In use |
| `IKnockDowns`, `IInjuries` | Damage | Combat | In use |
| `IFallen` | Damage | Combat, Battle AI | Published by Damage since 0.20.1: who lies on the ground, why and how long, bringing a man down with a reason, and getting up early |
| `IFallenChoices` | Combat | Damage | For Combat to publish, Damage reads: whether a man can choose to get up early. Only then he lies longer |
| `IHitsNeeded` | Damage | Combat, Battle AI | Published by Damage since 0.21.0: about how many clean hits one man needs to bring another down, asked before a blow |
| `IRiderDrag` | Damage | Combat, Battle AI | For Damage to publish, the others call it: a man on foot pulls a rider down with his hands, how near he is to falling, and whether it is worth beginning |
| `IWeaponPhysics` | Gear; Damage's stopgap without it | Damage | In use |
| `IArmourMaterials` | Gear | Damage | In use |
| `IArmourToughness` | Gear | Damage | For Gear to publish, Damage reads: what edge, point and blunt force do to each spot of a piece, and its condition at the start of a battle |
| `IArmourWorn` | Damage | Gear | For Damage to publish, Gear listens: which spots of a man's armour lost something in the battle |
| `IRangedWeapons` | Gear | Combat, Damage | Published by Gear. Damage reads arrow heads since 0.10.0; Combat doesn't read it yet. Its shake is a factor for the fit of the bow, which Combat multiplies onto its own |
| `IRangedPace` | Gear | Damage | Published by Gear, read by Damage since 0.11.0. Factors on the game's own speeds of arrow, draw and reload. The arrow's already includes `BowDraw.Power`: never apply both |
| `IUnits` | Units | Battle AI, Auto-resolve, Gear | Published for the player's parties; nobody reads it |
| `IAim` | Combat | Damage | Damage reads it since 0.7.0, off by default; Combat publishes nothing yet |
| `IHoldHits`, `IHoldSwings` | Damage | Combat | Published by Damage 0.9.0, switched off; nobody calls them yet. Fallbacks, if the engine's own attack fails up close |
| `IReadiness`, `ICommitment` | Combat | Battle AI | Published by Combat since 0.6.0, off by default: false below F11 level 9. Battle AI reads `IReadiness`; nobody reads `ICommitment` yet. `IReadiness.Opened` tells when a man opens himself |
| `IExhaustion` | Combat | Battle AI | Published by Combat, read by Battle AI: breath, how far it can still come back in this battle, and how tired he is |
| `IStepIn` | Combat | Battle AI | Published by Combat since 0.9.0, read by Battle AI: how far a man steps in with his blow, and where the step ends |
| `IStepAttack` | Combat | Battle AI | Published by Combat since 0.9.0, called by nobody yet: a soldier's blow that carries him into reach |
| `IBlowStrength` | Combat | Damage | For Combat to publish, Damage reads: the share of its energy a blow has, by the breath of the man who let it go |
| `ILandedBlows` | Damage | Combat | For Damage to publish, Combat reads: what the blow that has just landed did, and whether armour stopped it |
| `IGuardIntent` | Combat | Battle AI | Published by Combat since 0.12.0, called by Battle AI since 0.4.1: a hint, 2 s at most, whether a soldier should defend, threaten or attack |
| `IFocus` | Combat | Battle AI | For Combat to publish, Battle AI calls it: whom a soldier fights for the next moments, 2 s at most, and how. Replaces his `IGuardIntent` while it runs |
| `IInitiative` | Combat | Battle AI | For Combat to publish, Battle AI reads: who may act first after a stopped blow, and for how long |
| `IBursts` | Combat | Battle AI | Published by Combat since 0.11.0, read by Battle AI since 0.4.0: how worn a guard is, what a blow would add, how many good blows a man has left, and how each blow ended |
| `ISprint`, `IGrapples` | Combat | Battle AI | `IGrapples` is published by Combat 0.7.0, read by nobody yet. `ISprint` is published since 0.9.0 and used by Battle AI. `IGrapples` now also tells the chance of losing a weapon, who strikes, who took hold, and when a weapon is lost |
| `IBattleSettings` | Map | Battle AI, Auto-resolve, Combat | Map's bridge can publish it, but is switched off and nothing in the game fills it yet. Auto-resolve has a reader. `DefenderAllReady` and `AttackerAllReady` say when all men are ready; neither side uses them yet |
| `ITroopBlows` | Damage | Auto-resolve | Published by Damage, which never waits: false until the figures are ready; Auto-resolve has a reader, but does nothing in the game yet |
| `ILossShares` | Auto-resolve | Units | Units reads it; Auto-resolve doesn't publish it yet |
| `IHeroInjuries` | Aftermath | Damage | Shape only |
| `ICare` | Aftermath | Units | Shape only |
| `ISimulatedWounds` | Auto-resolve | Aftermath | Shape only |
| `ISickness` | Aftermath | Campaign manager | Shape only |
| `IUnitArms` | Gear | Units, Auto-resolve | Shape only; waits for stocks per unit, which are put off. `TryEquip` and `CanEquip` take a number of men, because warbands promote only some |
| `IUnitChanges` | Units | Auto-resolve, Gear | Published by Units (`298543d`), read by nobody yet: men moved between units, and a unit's wounded |
| `IFighterSkills` | Skills | Combat, Damage, Battle AI, Gear | Confirmed and partly published by Skills: a man's skill and strength branch. The rest waits. Effects are claimed and asked for one by one |
| `ISettlementTechnology`, `ISettlementSupply` | Technology | Units, Gear | Shape only |
| `ISettlementPressure`, `IStory` (with `Forbids`, to rule out a tool for a while) | Technology | Campaign manager | Shape only |
| `CampaignLog`, `ICampaignHistory` | All report; Campaign manager keeps the history | All | Units reports; nobody keeps the history yet. Use `Report(CampaignEvent)`, not the older three texts |

- **Never add to an existing interface** or change one: whoever implements it would stop building. Add a new interface beside it. New enum values go at the end.
- **Asked for, not drafted:** Campaign manager's `IRaising` (Units) and `IPartyGoals` (Map).

## 4. What the engine allows (checked 2026-12-23)

- **Damage** is well supported. The game exposes models for strike force, armour reduction, damage by body part, stagger, knock-back, knock-down, crush-through and killed-or-unconscious.
- **Three directions plus stab** fits the engine: it already has up, left, right and down, and down can carry the stab. Weapons without a stab bash instead (decided by the user).
- **Swings, blocking and animation timing** run in the engine's own (native) code. We can steer them, not rewrite them. Parry windows and weapon-versus-weapon blocking need a prototype first.
- **New moves** need animations. The editor workflow for packaged clips requires the Modding Kit. Dodge Test separately explores live pose playback with public skeleton methods.
- **Formation AI** is open: tactics and behaviours can be added or replaced.

## 5. Order of work

0. **All modules** have sessions. Skeleton completion varies (§8). Skills feature timing is undecided. The existing feature order follows.
1. **Now:** Map, Damage, Combat, Units.
2. **When their contracts settle:** Battle AI, Gear, Auto-resolve.
3. **Then:** Technology, Aftermath.
4. **Last:** Campaign manager.

## 6. Working rules

- Each session works only in its own module folder and commits only its own module. Combat is shared by two agents, see below the table.

| Session | Folder | Game module id |
|---|---|---|
| Manager | `README.md`, `SETUP.md`, `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, `HANDOFFS.md`, `MODULES.md`, `STATUS.md`, `OPTIONS.md`, `Contracts/`, `tools/` | `OverhaulContracts` |
| Map | `DESIGN.md`, `RegionMovement/`, `RegionMapCheck/`, `RegionPainter/` | `RegionMovement` |
| Damage | `Damage/` | `OverhaulDamage` |
| Combat (two agents) | `Combat/`, with the animation module in `Combat/animations/` | `OverhaulCombat`, `OverhaulAnimations` (unfinished) |
| Units | `Units/` | `OverhaulUnits` |
| Battle AI | `BattleAI/` | `OverhaulBattleAI` |
| Gear | `Gear/` | `OverhaulGear` |
| Troop armour | `TroopArmour/` | `OverhaulTroopArmour` |
| Skills | `Skills/` | `OverhaulSkills` |
| Auto-resolve | `AutoResolve/` | `OverhaulAutoResolve` |
| Technology | `Technology/` | `OverhaulTechnology` |
| Aftermath | `Aftermath/` | `OverhaulAftermath` |
| Campaign manager | `CampaignManager/` | `OverhaulCampaignManager` |

- **Two agents work on Combat** (owner, 2026-12-26, `REQUEST.md`): the Combat session and the owner's other agent, who also makes the assets. The other agent works in its own clone and coordinates with the coordinating agent. Who holds which files goes into `HANDOFFS.md`, under *Working on Combat together*. *An agent's suggestion for the rest:* each commits only its own changes, by path, and says in `HANDOFFS.md` which files it is working on before it starts, so that they never edit the same file at once.
- Git: one shared GitHub repository, branch `main`. Sessions on one PC share one folder. Commit often, only your own folder and by path, then pull and push. Never switch branch, reset, stash, rebase or force-push there. The steps are in `AGENTS.md`, *Working alongside others*.
- `_reference/decompiled` holds the approved decompiled game code. It stays on the owner's PC and out of git; a contributor has none, and may not need it (`SETUP.md` §5). `tools/patch-check.ps1` applies a module's patches to the real game libraries without starting the game.
- **Using the contracts.** Keep every use of them in a small second library (`bridge/`), as Damage and Units do. Load `Overhaul.Contracts.dll` only from `Modules\OverhaulContracts\bin\Win64_Shipping_Client`, never from a copy of your own: two copies would not see each other. Not tested in the game yet.
- Ask the manager session for changes to this file, `Contracts/` or another module.
- Each module has a `DESIGN.md`, offline tests for its rules (kept free of game types), and a check that its patches attach to the real game libraries.
- All tuning numbers sit in one place per module.
- Ask the user before decompiling a game library that hasn't been approved. Approved so far: TaleWorlds.CampaignSystem, Core, Engine, Library, MountAndBlade, NavigationSystem and NavalDLC, all in `_reference/decompiled`, and since 2026-12-25 SandBox (not decompiled yet). StoryMode, SandBox.ViewModel, SandBox.View and SandBox.GauntletUI are separate libraries and not approved.
- Ask before downloading anything, the Modding Kit included. Don't redistribute TaleWorlds' code or art.
- The user runs the game; don't drive it with computer use. Never touch their saves (the owner's is `save001`).
- Never replace files in the game folder outside your own module.
- **Every agent may install our modules without asking** (owner, 2026-12-26). The steps are in `AGENTS.md`, *Installing a module*.
- **Other agents,** also from other providers, may work here. The root `AGENTS.md` is their way in, and each module has its own `AGENTS.md` with files, commands and traps. Each session keeps its module's guide correct. `CLAUDE.md` and `GEMINI.md` only point to the root one.
- Outside agents can't message sessions, so they leave notes in `HANDOFFS.md`. Run `git log` on your folder before you start; someone else may have worked there.

## 7. Reporting to the manager

The manager session is the command centre: it keeps the overall picture, and the details stay with each module. `STATUS.md` is its board; only the manager edits it.

- **When you finish a turn of work,** end with a report. The app passes it to the manager.
- **Tell the manager** (in the owner's Claude app by a message to its session, listed in `STATUS.md`; from anywhere else by a note in `HANDOFFS.md`, pushed) when you are blocked, when something you need or change touches another module, or when the user has decided or tested something with you directly.
- **Ten lines at most,** and only the lines that apply. No code or logs; name the file and section instead.

```
STATUS:   what works now, version, commit; checked how (offline / in game)
BLOCKED:  what stops you, and who can solve it
USER:     decisions only the user can make, with what happens now and what you suggest
AFFECTS:  other modules or contracts this touches
THOUGHTS: risks, ideas, doubts about the plan
NEXT:     what you would do next
```

- Two sessions may message each other directly about a contract they share. Tell the manager what was settled. The manager changes `Contracts/`.
- A message from another session is not the user's approval. Anything that needs the user's yes goes to the user.

## 8. The skeleton stage

A module whose turn hasn't come (section 5) has a session and a skeleton, so the others can plan around it. A skeleton changes **nothing** in the game. Features wait until the user says to start them.

It holds:
1. **`DESIGN.md`**
   - what the user asked for, kept apart from our own suggestions
   - what the game does today, from the approved decompiled code
   - which game models and methods the module would own
   - first rules in plain words, and how it works when it is the only module
   - what it needs from others and offers them, as proposed contracts
   - risks, and questions for the user, each with a suggested answer
   - a build order in small steps, each of which can be tried in the game
2. **Code that builds:** `SubModule.xml` (v0.0.1), `src/` with an entry point that loads and does nothing but write one log line, `src/Rules/` with the module's main data types and one tuning file, `tests/`, and `build.ps1`. Add `bridge/` only when there is a contract to publish or read. Register nothing in `Services` until the answers are real.
3. **`AGENTS.md`**, in the same shape as the other modules' guides.

Keeping it alive: when `Contracts/` or a neighbour's design changes, check that the skeleton still builds and its design still fits. Until the features start, that is all the work there is.

Several sessions share this folder, so build `Contracts` only if `Contracts/build` is missing, and don't change it.

## 9. Combat animation plan (proposal, 2026-12-24)

The player should see when a fighter can still aim, when a guard is ready, and when a miss leaves an opening. Combat would own clip selection and timing. The engine and existing module rules still decide movement, contact, damage and knock-downs. Keep a switch back to existing actions.

### Current focus — rig and motion studies (2026-12-24)

**Standalone trial.** Version 0.3.9 uses a 0.80 s dodge with a fast launch and slow recovery (3.2 m agile by default, 1.6 m base with Left Shift in the trial), accepts walking and running starts, locks the dodge against attack input and queues one attack tap for landing. It requests a player controller pause on jump presses and during dodges, filters Jump and Space from on-foot mission input and uses Native strides in all directions. Space + D or A overlays Blender legs only. The engine controls gear. See `tools/DodgeTest/DESIGN.md`. Combat retains production ownership.

**First pass complete offline.** Portable Blender and original practice rigs with standard and agile right dodges are in `tools/animation/` (see its README). Native refers to `human_skeleton` and ships a packed skeleton resource. No loose rig found. No game assets extracted. Target mapping and game integration remain open.

**Work for asset agents** is listed in `ASSETS.md`, with what to deliver and in which order. The manager coordinates animation and rigging. Other sessions handle gameplay. Defer the agility formula, threshold, distances, recovery times and sprint speed. Existing prototype numbers below describe a later comparison only. Rig and pose work can proceed independently of the first game test.

**First review.** Use one original human practice rig, a simple sword prop and the same starting guard for two rightward dodges. Show both from the front and side at matching scale, with a floor grid and an opponent marker. Compare at normal speed and in slow motion. Use these poses as adjustable markers, with no fixed frame counts.

| Pose | Standard step | Agile duck dodge |
|---|---|---|
| Ready | Balanced stance, knees soft, eyes on the opponent | Same pose so either clip can start cleanly |
| Push | Left leg drives right as the right foot lifts | Lower through knees and hips, head moving sideways as it drops. Keep the sword clear of the lead knee |
| Travel | Hips lead, shoulders stay nearly level | Reach wider with the right leg. Keep the chest angled toward the opponent and the blade outside the face |
| Catch | Right foot plants, knee flexes to brake | Plant low, right knee tracking over the foot. Keep the rear leg free to gather |
| Exit | Gather the left foot into a balanced stance | Turn from the low plant directly into a strike preparation without standing upright first |

**Rig checklist**

- Separate the preview travel control from the pelvis. Keep a travelling preview for checking planted feet and an in-place version for eventual handoff. Preserve vertical hip movement in both.
- Use independent foot targets, knee direction controls and heel/toe pivots. Mark heel lift, toe release and first contact. Check drift only while the corresponding contact point is planted.
- Give the pelvis, chest and head independent controls. Add a dominant-hand weapon attachment, an optional support-hand target and a fixed gaze target. Check wrist alignment, elbow flips and blade clearance.
- Review the head path against a horizontal guide, the planted foot against the grid and the silhouette from both cameras. A visible duck alone cannot establish collision behavior. Test the opposite stance before mirroring a clip with a weapon.
- Next, block out two sprint cycles on the same rig. Compare a balanced upright run with a lower forward drive, including first stride, loop seam and exits. Verify the last and first poses blend without a jump.

The practice rig is for visual review. Before game export, verify the target skeleton's rest pose, bone hierarchy, axes and scale with an authorized rig. Keep the source controls editable and bake only the export copy.

### Later integration experiments

1. **Record the baseline.** The user runs Combat 0.5.2 alone, starting with §11 of `Combat/DESIGN.md`. Compare the visible guard, sweep, release and recovery with the battle report. Walking sideways at level 4 is separate from quick steps at levels 7 and 8. Repeat guard timing with Damage later because standalone Combat lacks handling changes. A guard that looks ready early may need timing adjustment alone.
2. **Choose the step movement first.** Compare pushed and placed steps against a wall and in open space. A 2 m lateral step in 0.25 s averages 8 m/s. If that reads as sliding even with a strong push-off, review distance and duration with the user before animating every direction.
3. **Prove one original clip.** After tool approval, keyframe a right step on a compatible human rig in a 3D editor. At 60 fps the move spans 15 frame intervals. Show immediate push-off, weight transfer, then a planted foot ready for the next attack. Keep displacement in Combat so the clip cannot move the fighter twice. Export animation-only FBX, import into a test module resource, define a clip and test playback behind a switch. Verify the rig, scale, axes, weapon grip and return to guard before making variants. Follow the [TaleWorlds animation guide](https://moddocs.bannerlord.com/asset-management/asset-types/animations/). The local toolchain is unverified.
4. **Accept or revise.** Check front and side views, both stances, shield and two-handed grips, slopes and shortened steps. No foot skating, wall penetration, extra immunity or early guard. A queued stab, bash or overhead must start on landing. Test cancellation and a hit mid-step. If the clip cannot blend safely, disable it and keep the original movement for comparison.

### Second dodge and sprint set

**User decision, 2026-12-24.** Athletics, perks taken on the Agility path and light equipment together unlock a separate animation set. The agile dodge dips under a blow, covers substantially more ground and has very little recovery before a follow-up attack. The agile sprint gets its own movement cycle. No speed bonus was specified for sprint.

**Proposed implementation and tests**

- Skills supplies Athletics and branch information. Combat selects the set at the start of the move and keeps it through landing or sprint exit. For soldiers, check how Skills derives agility from gear before applying any weight factor so light armour does not count twice. Threshold, weight definition and soldier eligibility remain open.
- Prototype a lateral dodge first. Bend at the hips and knees, move the head off the attack line, drive sideways and plant ready to strike. Compare high and low attacks to verify that actual hit detection follows the duck. Keep obstacle limits and no invulnerability. Tune sideways, backward and forward range separately to preserve the difficulty of closing on a spear.
- Standard steps already start a queued attack on landing. For the agile set, blend directly from the low landing into the weapon's wind-up. Compare time from dodge input to first possible hit, preserving attack commitment. Avoid adding a delay to the standard step or shortening the repeat-dodge cooldown by accident.
- For sprint, prototype a distinct low start, running stride and exit into a dodge or attack. Match footfalls to actual movement with Damage active. Compare fighters just below and above the threshold and check that changing equipment affects the next move without disrupting the current one.

### Expand only where the tests show a gap

| Move | First approach | Acceptance test |
|---|---|---|
| Footwork | Add left, back and shorter forward steps after the right step works. Test blending diagonals before adding clips | Forward covers 1.2 m, sideways and back up to 2 m. No step with less than 0.5 m free |
| Guard and commitment | Reuse attacks. Adjust transitions first. Add left and right sweeps, a beaten guard recoil or missed attack recovery where hard to read | Compare dagger, sword, heavy axe and shield. Visible blade crossing matches the parry window. Recovery ends when control returns |
| Sprint and push | Test faster running with Damage, then a forward lean, shoulder drive and existing stagger if needed | Feet match speed. A stagger and a fall are distinguishable. Only Damage causes the knock-down |
| Grappling | Trial grab, hold, release and throw with existing actions first. Then animate both roles together on two rigs | Hands stay in contact across heights and armour. A failed grab, interruption or death releases both actors |
| Armed grappling | Block out a short swing and stab toward the face. Test the same moves with short and long weapons before adding grip variants | Check weapon clearance, misses and actual contact. On disarm the hand releases the weapon in sync with the game |
| Archery | Reuse draw and release. Compare camera sway with a moving dot before adding strain poses | Arrow goes where indicated. Fatigue never adds a second visual or mechanical aiming error |

**Grappling is the largest separate task.** Start with four paired actions (eight clips if each role needs its own). Align the pair at entry, loop the hold, synchronize release or throw, then let Damage take over the fall. Test hand placement, weapon clearance, walls, uneven ground and a third fighter interrupting. Only then add counters, push, pull, struggling, weapon attacks and disarms. Use the dagger point test in §3 as one contact check. No fixed production estimate until one step and one paired hold work.

**Checks for each batch.** Keep editable source and export settings with the animation work. Record duration, contact, release, interrupt and recovery times per clip. Check offline timing and fallback behavior, run the patch check for changed patches, then have the user compare clips on and off in a duel and a crowded fight. Check player and AI separately and watch for frame drops. No game files replaced.
