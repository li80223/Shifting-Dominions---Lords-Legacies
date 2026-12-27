# Status board

The manager session keeps this page. It shows where things stand now; the plan and the rules are in `MODULES.md`, the details in each module's `DESIGN.md`.
Updated: 2026-12-25, evening.

**In one line:** Combat, Battle AI, Damage, Gear and Skills are installed for custom battles, and the first battles have been played; what the newest reports show hasn't been judged here. Map and Campaign manager's recorder are installed and have no reported run. Units, Auto-resolve, Technology and Aftermath are offline only. **Every choice the owner still has is in `OPTIONS.md`.**

**Now: testing in custom battles.** The steps are in `Combat/DESIGN.md` §11 and each module's own notes. Agents may install new versions without asking since 2026-12-26 (`AGENTS.md`, *Installing a module*). Wear and breaking of weapons stay put off (user, 2026-12-24); armour damage is wanted since 2026-12-26 (`REQUEST.md`).

## In the game's Modules folder

Checked 2026-12-27, 03:56 Toronto time, on the owner's PC, by reading each module's version file, its library and the reports the modules write after a battle. Installed doesn't mean ticked in the launcher or tested.

| Module | Installed | In the repository | Has it run in the game? |
|---|---|---|---|
| Contracts | 0.3.10 (02:48, logged) | 0.3.13 | Yes, on 2026-12-27 at 02:58, under Combat 0.16.4 and Battle AI 0.6.5 |
| Combat | 0.16.4 (02:48, logged) | 0.16.4 (`0bd3d8d`) | Yes, on 2026-12-27 at 02:58 (its report). Earlier: 0.15.1 ran in the owner's duel on 2026-12-26 at 18:26 (its report). Earlier: 0.10.0 ran in two battles on 2026-12-25 at 23:09 and 23:37 (its report), 0.7.1 in two at 20:10 and 20:13, 0.5.2 earlier that day |
| OverhaulAnimations (Combat's) | 0.1.0, **unfinished: leave it unticked for play** | 0.1.0 | No. It has no actions yet and waits for the import of the hold (A10) in the Modding Kit |
| Battle AI | 0.6.5 (02:49, logged) | 0.6.7 (`c073bee`) | Yes, on 2026-12-27 at 02:58 (its report). Earlier: 0.5.0 ran in the owner's duel on 2026-12-26 at 18:26 (its report). Earlier: 0.3.0 ran on 2026-12-25 at 23:09 and 23:37, 0.2.0 in the two before |
| Damage | 0.20.1 (03:45, logged) | 0.21.0 (`f7c0081`) | Not this version. 0.20.0 was installed for the battle of 2026-12-27 at 02:58 (it wrote a report). 0.19.2 ran in the owner's duel on 2026-12-26 at 18:26 (it wrote a report). Earlier: 0.16.0 ran at 23:09 and 23:37 (it wrote reports), 0.14.0 in the two before, 0.13.0 in one battle earlier (Gear's notes) |
| Gear | 0.4.1 (02:50, logged) | 0.4.1 | Not this version. 0.1.0 ran in the battle with Damage 0.13.0 (Gear's notes) |
| Troop armour | 0.1.0 (17:50, logged), not switched on | 0.1.0 | No |
| Skills | 0.2.0 | 0.3.1 | Yes, two custom battles without errors on 2026-12-25 (Skills' notes) |
| Campaign manager | 0.0.1, with the recorder | 0.0.1 | No report of a test campaign yet |
| Dodge Test | 0.3.9 | 0.3.9 | Waits for the comparison (`README.md`) |
| Map | 0.4.2 | 0.4.2 | No report of a run |

Units, Auto-resolve, Technology and Aftermath are not installed.

**Library builds** are kept on the owner's PC, not in git, because `Contracts\build` always holds the newest:

| Folder | SHA-256 begins | For |
|---|---|---|
| `build/contracts-0.3.2/` | `969ed8c3` | The one installed until 2026-12-26, 17:42 |
| `build/contracts-0.3.3/` | `07e93aca` | Combat 0.11 and Battle AI 0.4.0. Has `IBursts` |
| `build/contracts-0.3.4/` | `7664094b` | **Combat 0.12.0's finished set,** which isn't installed. Has `IGuardIntent` too |
| `build/contracts-0.3.5/` | `8304c9fe` | Unfinished work of Combat or Damage that may use it. Has `IBlowStrength` too |
| `build/contracts-0.3.6/` | `daa5afda` | The one installed until 2026-12-27, 02:48, for Combat 0.15.1. Has `ILandedBlows` too |
| `build/contracts-0.3.7/` | `344fde56` | Work on Combat or Battle AI that may use it. Has `IFocus` too |
| `build/contracts-0.3.9/` | `bac4f839` | Combat 0.16.0 to 0.16.3, Battle AI 0.6, Damage 0.20.0 and Gear 0.4. Has `IArmourToughness` and `IArmourWorn` too |
| `build/contracts-0.3.10/` | `1fc31b8b` | Combat 0.16.4 and Damage 0.20.1. Has `IFallen` and `IFallenChoices` too. **The game has this version,** from another build of the same commit's contracts, so its hash differs (`4603c7de`) |
| `build/contracts-0.3.11/` | `13d2f5d2` | Work on Combat, Battle AI or Damage that may use it. Has `IHitsNeeded` too |
| `build/contracts-0.3.12/` | `0dd098c2` | Work on Combat or Battle AI that may use it. Has `IInitiative` too |

The installed library lacks `IHitsNeeded`, `IInitiative` and `IRiderDrag`: replace it before or together with the first modules that need them.

## Who is working on what

Add a line before you start on a module, and push it; remove it when you stop. Use a GitHub login, no real names. One person per module at a time.

| Module | Who | Since | Doing |
|---|---|---|---|
| All | the owner's agents | 2026-12-23 | See the next table. Agree with the owner before taking a module over |

## Sessions

The ids below only work in the owner's Claude app. For anyone else, the module's `AGENTS.md` and `git log -- <folder>` say what its session knew.


**Assets, 2026-12-24.** The user has a separate group of agents for animations and other assets. Their brief and its status table are in `ASSETS.md`; finished work arrives in `Assets/`.

**Separate test, 2026-12-24.** Dodge Test 0.3.9 (Space for 3.2 m agile, hold Left Shift for 1.6 m base, both 0.80 s) installed after 1,041 offline checks plus input, game action and matrix checks. Backup in `tools/DodgeTest/build/backup-0.3.8`. Report actual/planned travel, stop reason and leg writes and check for jumps even during cooldown and with a shield. With Combat off, retest Space + D/A while walking and running. Tap attack mid-dodge and check for one attack after landing. Confirm visible duck, grip, landing, head drop and any fallback. Equipment tracking still needs visual confirmation. See `tools/DodgeTest/DESIGN.md`.

| Session | Id | Version | In the game folder? | State | Next |
|---|---|---|---|---|---|
| Manager | `local_7bd64fb5-2748-48da-8488-de8c022c693d` | Contracts 0.3.13 | 0.3.10 | Contracts for all modules; the newest is `IRiderDrag` | Coordinate |
| Map | `local_0ebb0254-b811-4221-b2f0-819a9f5e3eff` | 0.4.2 | **Yes** | Rules for stances, ambush, detachments, big armies and battles in stages tested offline (`7b2751b`); a bridge offers battles to others, switched off (`3f7c54b`). Nothing in play uses them | First run in game: `RegionMovement/TESTING.md` |
| Damage | `local_09def85c-01e3-496d-9e15-2ec6913b30e7` | 0.21.0 | 0.20.1 | **0.20.1 (`05b8663`) is in the game since 2026-12-27, 03:45,** not played yet: getting up early, and soldiers use Combat's arrow spread again. **0.21.0 (`f7c0081`) is in this repository, not installed:** dragging riders down, and thrown riders get up early. 0.15.0 and 0.16.0 let strong bows and crossbows through mail and add a setting for wind-up force, checked offline (`870a0ef`, `b08048f`). Reads Gear's arrow heads and speeds; no flat force for skill (0.12.0); writes a report for each battle (`75a7c1b`). Every open choice has one setting. Its side of Combat's archery spread is off | Tune from the reports of 2026-12-25 |
| Combat | `local_104840b3-6813-4db2-bf39-9431d78814e0` | 0.16.4 | 0.16.4 | **0.16.4 (`0bd3d8d`) is in the game** with Contracts 0.3.10, and ran on 2026-12-27 at 02:58. It has a small display on foot and getting up early, which needs Damage 0.20.1 (installed after that battle). Since 0.16.3 a swing can't be held any more. 0.16.0 has short timed blocks and close quarters, 0.16.1 plays the hold A10 once OverhaulAnimations has it. Checked offline only. Two agents work here: claims are in `HANDOFFS.md`, *Working on Combat together*. 0.12.0 (`40a42dc`): our own block on foot instead of the game's, the player's guard only by hand, and soldiers who pick a side and make mistakes. Since 0.11.1 the step ends before the blow is let go, because blows with a step touched nobody in the owner's test of 0.10.0. 0.11.0 let blows wear a held guard down. 0.10.0 has a step into reach, sprint for soldiers, and bars for stamina and breath. The first test with 0.5.2 showed that a held guard never changed sides; fixed in 0.6.2 (its notes). Since then a dot for lock-on, three sides to block, soldiers who tire and time parries, and grapples on the last F11 level (`3253677`). Archery has rules but isn't in the game | The user tests it: `Combat/DESIGN.md` §11 |
| Units | `local_9a9c1e38-9845-4e11-959d-466a307c19fb` | 0.3.0 | No | Refilling, recruitment, followers, promotion and units for AI lords as logic (188 offline tests). Refilling (warbands only) and AI lords' units are connected but off by default; the "Best as" line in the follower list is connected and on; the rest isn't connected. Reports `unit.wiped_out` through `CampaignLog` | First run in game: `Units/DESIGN.md` §8 |

**The others** (`MODULES.md` §8). What is installed is in the table above. The user decides when features start; the order is in `MODULES.md` §5.

| Session | Id | State | Next |
|---|---|---|---|
| Battle AI | `local_6e2211c9-2398-4ce4-9d25-b36f1213add2` | 0.2.0: careful soldiers in field battles, with turns against one man, hurt men backing off, and Combat's openings and exhaustion (`323039a`). 0.3.0 (`a571f63`), where soldiers mind their breath and sprint, ran twice on 2026-12-25. **0.5.0 is installed since 2026-12-26 and ran in the owner's duel that evening;** **0.6.5, made for timed blocks and fallen men, is installed since 2026-12-27** and ran that night at 02:58. 0.6.7 (`c073bee`) is in this repository, not installed. Checked offline only: 0.4.0 (`6378976`), where they strike in bursts, 0.4.1 (`01d3e75`), where charging men fight carefully too and hint at Combat's guard, 0.4.2 (`1acf715`) and 0.4.3 (`6098a8c`), where they catch their breath instead of spamming blows, and 0.5.0 (`1bfb68e`), where each soldier gets one opponent and the others help or keep the ring. Plans, morale and volleys stay unconnected | Read the reports of 2026-12-25 |
| Gear | `local_56db6157-f161-40a6-8617-4255df63b5c4` | 0.4.1, installed since 2026-12-27. Publishes weapon stats, corrected materials, ranged weapons and their speeds; Damage reads them. Stocks, refills, loot and smithing are offline rules. Armour wear lasts between battles only if `settings.txt` says so; weapons don't wear or break for now | Its test plan for Damage 0.14.0's reports (`219753a`); the user chooses on four archers' bows and one armour |
| Troop armour | Its own thread; no id here yet | **0.1.0 (`3d65634`) is installed but not switched on.** Data files for the battle outfits of named troops (`TroopArmour/`, `OverhaulTroopArmour`). | The Empire's armour, for the owner to judge in the game |
| Auto-resolve | `local_54f0904e-cd71-4797-a5a6-7a247e3d2bad` | 0.1.0: whole field battles, sieges, raids and sea battles as offline rules. Its battle loss logging is connected, switched off (`7190e7d`). Not installed | Installing the logging, which needs no yes since 2026-12-26 |
| Skills | `local_d225ee2d-6a65-4d4b-a368-eac78b8a647b` | 0.3.1 (`49aba5c`): converted weapon groups in custom battles, soldiers matched to our combat, a report for each battle. 0.2.0 is installed. It does nothing in a campaign yet | 0.3.1 can be installed. Open questions in `Skills/DESIGN.md` §13 |
| Technology | `local_d680dcdf-e597-4d2e-b3ab-e69d2d37d02c` | Separate crafts, prices, caravans, workshops and orders as tested rules (`5512697`); a story with 18 events and a ten-year simulation (`b933ab5`), offline only | Waits for its turn |
| Aftermath | `local_814d39c4-2a69-49f1-b3b3-d0fa32281ee7` | Injuries, wounded left behind, saving and a simulation of whole seasons (`5485740`, 90 tests), offline only | Waits for its turn |
| Campaign manager | `local_1b71f1a4-4a5f-4311-be5a-a35e52c58f03` | **Its recorder is installed for a test campaign.** Reads the state of a campaign (`b40a6f0`) and plays an invented one to compare its settings (`54eceda`); keeps a history (`b2b1308`); the recorder only watches (`24b5949`), checked offline only | The user's test campaign: `CampaignManager/TESTING.md` |

Map, Damage, Combat and Units have committed guides. A fresh-copy build using the guides remains outstanding.

## How the modules interact

Through `Contracts` only. A module that finds nobody on the other side falls back to the normal game. This table shows what works today; all contracts, also those nobody uses yet, are in `MODULES.md` §3.

| From | To | What | Without it |
|---|---|---|---|
| Combat | Damage | `IHitDefence`: how a hit was met, and how badly a guard was beaten | The game's own share of force |
| Combat | Damage | `ICombatPace`: sprint and breath | No sprint |
| Damage | Combat | `IKnockDowns`: pushes that knock down | A stagger |
| Damage | Combat | `IInjuries`: a wounded man's guard is weaker | Everyone counts as unhurt |
| Gear | Damage | `IWeaponPhysics`: weapon weight, length and balance, also of the very piece a man carries | Damage uses its own stopgap from the game's items |
| Gear | Damage | `IArmourMaterials`: corrected materials for a few pieces | The game's material and Damage's own rule |
| Gear | Damage | `IRangedWeapons`, `IRangedPace`: arrow heads, and speeds of arrow, draw and reload | The game's own |
| Combat | Battle AI | `IReadiness`, `IExhaustion`: who is open, who is tired | Battle AI's own estimate |
| Units | Battle AI, Auto-resolve, Gear (later) | `IUnits`: lasting units, **the player's parties only so far** | Nobody reads it yet |
| Technology (later) | Units, Gear | `ISettlementTechnology` | Nobody reads it yet; Units plans to use town prosperity |
| Units | Campaign manager (later) | `CampaignLog` | Nobody keeps the history yet |
| Damage | Auto-resolve (later) | `ITroopBlows`: hits to fell a man, by troop | Auto-resolve uses the game's armour rule |

Map takes nothing from others; its own bridge is switched off. The real Combat, Damage and Gear builds have been checked together outside the game (`Combat/check`, and `Damage/check` with `--combat` and `--gear`).

**What one module does to another**
- **Damage → Units, Auto-resolve, Aftermath:** soldiers knocked out by its rules always survive. Expect more wounded and prisoners and fewer dead, so units shrink more slowly. Simulated battles don't use its rules, so played and simulated losses will drift apart.
- **Map → Units, later trade and supply:** journeys are longer (one worked route: 49.9 h against 39.3 h in a straight line). Don't tune times on the normal game's travel.
- **Units → Battle AI, Auto-resolve:** enemies, other lords and bandits have no units yet. Units wants a real save and load to work before adding them.
- **Units → balance:** the player's troops improve by its rules, AI lords' troops by the game's.

## New from the owner, 2026-12-25: read this first

The owner answered eight questions (`REQUEST.md`, last entry; `OPTIONS.md`, *Settled*). Only recorded so far; nothing is to be built from it yet. Each session, when it next starts, reads that entry and brings its `DESIGN.md` in line:

- **Map:** battle phases, scouting and feigned retreats in them; ambushing a large, well-scouted army is incredibly difficult.
- **Auto-resolve:** army battles run in phases.
- **Battle AI:** choosing phases by culture, traits and chance, in fog.
- **Units:** depots by culture, no refilling in the field. This conflicts with R6 and the warband refilling in the code (off by default).
- **Gear:** arrows as a supply cost of harassing.
- **Technology:** a technology of some towns replaces the free goods; unification as set-piece events.
- **Campaign manager:** unification by events that can fail, and the crises they may trigger.
- **Skills and Damage:** the game's flat damage per skill goes; SandBox may be read.
- **Combat:** how a hold looks is still open; the owner asked what was meant. *Provisional, picked by an agent and not by the owner:* a quick trial with the game's own movements. A first version is in Combat since 0.7.0 (`3253677`), on the last F11 level.

**Order of this round** (from the coordinating agent, 2026-12-25): gear stats and soldiers' engagement, then gear skills, then lock-on for soldiers, then grappling. Battle phases are not part of it. The other agent's animation and timing work is in `README.md`, *Dodge Test handoff*; Combat has started.

**Combat, Battle AI and Damage: read the newest entry in `REQUEST.md`** (evening of 2026-12-25) and *Settled* in `OPTIONS.md`. The owner was told to skip installing Combat 0.12.0; a later version needs no yes to install, and Combat 0.15.1 is in the game since 2026-12-26.

**Combat, Battle AI and Units:** read the entry in `REQUEST.md` on soldiers' engagement and exhaustion too; its rule on charge against caution has been replaced since.

## Waiting on the user

1. **First runs in the game,** one thing at a time, so a fault is easy to trace. Never `save001`.
   - **Map:** a new campaign with only Map on. It writes nothing to saves, so removing it later should work; that is untested and is its last test step.
   - **Custom battle:** Combat, Battle AI, Damage, Gear and Skills with Contracts and Harmony. Use F11 to advance Combat's levels; the steps are in `Combat/DESIGN.md` §11. Without Damage expect no sprint and only staggers from pushes.
   - **Units:** its own new campaign, without Map. Loading that save without the mod comes last, on a copy.
2. **Installing.** What is in the game now stands in *In the game's Modules folder*. Agents may install our modules without asking (owner, 2026-12-26). Units has never been installed; its first run needs a new campaign.
3. **Damage's open choices.** None stops the first test. All four can now be switched in one place, and `OPTIONS.md` compares them:
   - Disabled soldiers: helpless for 20 s and then weak (now), or out for the battle?
   - The player: the same knock-downs as everyone (now), or milder?
   - Two-handed axes against heavy plate: fast (now), or weaker?
   - A man pushed over: the next hit that hurts knocks him out, or only a blow to the head? Damage suggests the blow to the head and has used it since 0.6.0, but the user hasn't decided. It suggests leaving the other three until they have been seen in play.
4. **Units:** how losses are refilled by culture (`Units/DESIGN.md` §5) is still open to discussion. Now recruits fill weak units and small warbands merge; Units suggests the depots and warband arrivals described there.
5. **Skills** (`Skills/DESIGN.md` §13). Six design choices remain open. They cover mixing branches, soldiers' branches by gear, melee damage perks, shield perks, health perks and mounted control until Riding 200. The flat damage bonus goes and SandBox may be read (owner, 2026-12-25). None blocks the tests.
6. **Combat later.** Archery camera sway, initial accuracy and outside attacks in grapples remain open. Blender downloaded. The Modding Kit is installed, and the owner agreed on 2026-12-26 to using it for the hold (A10). Reading `TaleWorlds.MountAndBlade.View` still needs permission.

## Pending contract work

Everything else that was asked for is in `Contracts/` (version 0.3.13). Not built yet:

- **`IStory`:** `event Action<string, string, string> Requested` (kind, settlement, reason), from Technology.
- **`ISettlementSupply`:** `string Limit(string settlementId, string what)`, and a `Changed` that carries settlement, what, old, new and reason, from Technology.
- **Serious wounds:** no contract says how many of a unit's wounded are serious, so Units' depots count all as light for now.
- **`IRaising`** (Units) and **`IPartyGoals`** (Map): wait until their owners start on them.

**Watching without changing anything** (the owner's picks on two cards, 2026-12-25, `REQUEST.md`): Auto-resolve's battle loss logging is connected, switched off; Campaign manager's recorder is installed for a test campaign, with no report of one yet. The battle loss logging isn't installed; since 2026-12-26 that needs no yes.

## Biggest unknowns

- **Contracts in the game:** the library was found in the first battle with Damage, Gear and Skills (Gear's notes). Whether Combat and Battle AI find each other there isn't known yet.
- **Damage:** whether a man stays down, and whether AI soldiers stay put while helpless. In a crowd, a knock-down may be close to a knock-out.
- **Combat:** whether a weapon really passes a beaten guard, since the weapon-against-weapon rules rest on it. Then the quick step, which has no animation yet. A guard that turns by itself may make duels too easy.
- **Map:** everything, since it changes how every party on the map moves. Speed with all parties is unmeasured, stuck parties aren't logged, and bandits may multiply because scouts keep them off their prey.
- **Units:** saving and loading, and what the party screen looks like with upgrades closed.

## Reports and ideas from sessions

Newest first. The manager moves settled ones to `MODULES.md` and deletes them here.

- 2026-12-24, manager: two original dodge studies rendered offline in Blender 4.5.17. See `tools/animation/README.md`. Review the low landing and weapon preparation. Target skeleton compatibility, hit detection and in-game playback remain untested.

- 2026-12-24, user: focus on animation and rigging. The first review pairs a standard right step with a low agile dodge on one practice rig (`MODULES.md` §9). Stats and movement tuning are deferred. Other sessions handle gameplay.

- 2026-12-24, user: second dodge and sprint set for agile, lightly equipped fighters (`MODULES.md` §9). Design only. Threshold, weight rules, distances and timing await tuning. 

- 2026-12-24, user: armed grappling includes face-directed swings and stabs with the held weapon, including daggers. Longer weapons are easier to disarm in a hold. Combat §14 needs reconciliation. Disarm timing and scaling are open.

- 2026-12-24, Combat and Damage agreed on archery and how to test dagger hits in a hold (`MODULES.md` §3). Both are designs only. No new contracts or patches.

- 2026-12-24, Skills: the agreed groups and conversion scope are in `MODULES.md` §2. The first Combat test keeps the game's skills.
- 2026-12-23, manager: **weapon skill counts three times** in a hit with Damage on (the game's damage bonus, our angles, our gaps). The user decided on 2026-12-25 that the game's goes; Damage does it since 0.12.0.
- 2026-12-23, **questions for the user** in `Technology/DESIGN.md` §11 and in Campaign manager's report (united land, cost of saviour armies, how much the player sees, disease, an early recorder, help for dying kingdoms). None is urgent. Gear's seven are answered: the user took all suggestions (`RULES.md` §5).
- 2026-12-24, manager: all the contracts that waited here now exist as shapes (`MODULES.md` §3). Technology and Campaign manager agree: Technology writes the story and owns places, only Campaign manager creates realms and parties.
- 2026-12-23, Technology: owners missing for `VolunteerModel`, `SettlementMilitiaModel`, `SettlementGarrisonModel` (suggests Units) and `SettlementValueModel` (suggests Campaign manager).
- 2026-12-23, user: **grappling and committed attacks** (`REQUEST.md`). Combat builds commitment first, then grappling on its own test level. Key suggested by the manager: C. Damage and Battle AI have been told.
- 2026-12-23, Aftermath: **questions for the user** (all its own ideas; its suggestion in brackets). Healing time depends on how many men are wounded [yes]. Heroes, the player too, keep mild lasting injuries, at most two for life [yes]. Units get tired after battles and marches [no]. Wounded men can die later [no]. Lords get injuries only from battles the player fights, at first [yes].
- 2026-12-23, Aftermath: keep the module, but only for healing and heroes' injuries. The chance to survive a simulated battle sits in its healing model, so Auto-resolve should supply that through a contract. Units' depots should use its healing speed.
- 2026-12-23, Map: the painter is backed up in `RegionPainter/backup/` and matches `regions.json` exactly. It holds no block names or notes.
- 2026-12-23, user: **stabs, guard speed and distance** (`REQUEST.md`, *Added later*). Combat builds stabs that need a timed sweep of the guard, and a guard that takes time to change sides, by weapon. Damage builds weak long weapons up close. Battle AI adds careful soldiers to its design. Two older rules give way: stabs were the easiest attack to block, and the guard turned to meet them by itself. Our own assumption, not the user's: a shield still stops a stab it covers, and turns slowly.

- 2026-12-23, Map: **ambush and multi-stage battles** were missing from the module plan, though the user asked for them at the start. Now listed under Map as a proposal; the user hasn't confirmed it. Map would decide who meets, where, and who was surprised, and passes that on through a contract. Units adds that one battle counts as one chance for a warband to rise, so stages must not count as several.
- 2026-12-23, Damage: **breaking shields has no owner.** Gear has been asked to propose who does what. Combat's rules let a shield stop every hand weapon and leave breaking it to Damage, which kept the game's own shield damage. Shield users may be too safe. Look at it in the first battle.
- 2026-12-23, Units: add units for AI lords before Battle AI starts.

- 2026-12-23, Map: merge each town's or castle's block with the block of its gate. It changes the user's painted map, so it needs their yes. Map suggests deciding after the first test.
