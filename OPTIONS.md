# Options: what the owner can still choose

Every open choice, by module, so that they can be narrowed down. Kept by the manager. Refreshed 2026-12-25, after the owner's first answers, from the "Options" sections of the modules' `DESIGN.md` files, which hold the reasons and figures.

- **Suggested** (also "recommended") is the module's advice, not a decision. *Built*, *tested* and *logic* mean code that passes offline checks and does whatever is suggested until the owner chooses.
- **Nothing here has run in the game.** A section number (§) means that module's own `DESIGN.md`.
- When the owner settles a line, it moves to *Settled*.

## Settled by the owner

| Module | Decided |
|---|---|
| Map | Blocks of about 2 hours. Towns reach 2.5 hours, castles 7.5; claims go castle, town, village. Parties commit to a crossing. Landing on a beach outside a port leaves a party disorganised, landing at a port doesn't |
| Combat | Q locks on, Left Shift sprints, wheel up stabs, space steps while locked on and jumps otherwise. ~~The guard follows the locked enemy's swing.~~ *(replaced on 2026-12-25 and 26, see "Our own block" and "Weapon blocks")* Weapons without a stab bash. A breath bar. Stabs need a timed sweep; guards change sides at a speed set by the weapon; attacks wind up, then freeze you |
| Combat | Grappling with a counter, push, pull and throw. Fighters swing or stab at the face with the weapon in hand; long weapons are easier to disarm. Arrows shake by skill and tire you *(The owner's brief of 2026-12-26, 00:47, now says how a hold is fought: `REQUEST.md`)* |
| Combat | **Our own block** replaces the game's; blocking must not be automatic *(2026-12-25, 23:09)* |
| Combat, Battle AI | **Weapon blocks are timed, not held:** a short move that costs stamina. Shields may stay up, but wear down and can be got around. Very close, blocking mostly fails and short weapons and stabs take over. *(2026-12-26, 16:45, agreeing to an agent's proposal)* |
| Combat | **The ready stance stays.** On foot, attack or block enters it and locks on *(2026-12-26, 16:57)* |
| Combat | **A swing can't be held back endlessly:** once begun, it goes *(2026-12-26, 18:27)* |
| Battle AI | **Pairing is an algorithm of its own.** A man without a matched target helps an ally by default, if his unit's positions allow it *(2026-12-26, 16:35)* |
| Troop armour, Damage | **Heavy armour is rare** and changes how a fight goes: grapples and hammers on foot, close to unstoppable on horseback. It is scale and chain, not plate *(2026-12-26, 16:41 and 16:45)*. *Agents' reading:* scale or lamellar over mail, and hardly any plate. The figure of 1 man in 50 is an agent's too |
| Damage, Combat | **More ways to unhorse riders,** but it should be pretty difficult *(2026-12-26, 16:45)* |
| Damage, Gear | **Armour is damaged by heavy enough hits,** as a key mechanic *(2026-12-26, 16:45)*. The damage lasts after the battle **until it is repaired** *(17:00, picked on a card)* |
| Combat | Combat is **on as a whole by default** *(2026-12-25, 23:40)* |
| Combat | **No bars for enemies.** The player sees full stamina and burst stamina *(2026-12-25, 20:15 and 22:49)* |
| Combat, Battle AI, Damage | **The same rules for everyone,** for now *(2026-12-25, 22:49)* |
| Combat | A second dodge and sprint set for agile, lightly equipped fighters |
| Skills | Blades, Blunt (with axes), Spears (with bladed polearms), Bow, Crossbow, Thrown. Athletics: strength or agility. Riding: shock or scout. Soldiers and heroes are converted, which needs a new campaign |
| Gear | Draw weight, reloading by mechanism and arrows that matter come first; the tiring draw comes with archery. No volleys, no breaking strings |
| Gear | **Wear and breaking of weapons and shields are put off;** armour damage no longer is *(2026-12-26, see above)*. For when they return: your own weapon may break after a warning, spares are a number per unit, upkeep runs by itself, weapons and shields wear first, AI lords run short too, but later |
| Units | Units of 30 for the Empire, 20 to 25 for others, 15 for bandits. 8 followers at clan tier 0. A wiped-out unit's name is kept 20 days. Promotions are automatic; you choose only where a troop can go two ways |
| Skills | The game's flat damage per skill goes *(2026-12-25)* |
| Battles between armies | They run in **phases**, played as an alternating "card flip" game. Options differ by culture, and maybe by learnable strategies. Both sides see through fog; what AI armies do has some probability or follows the commander's traits. Harassing with arrows costs supply. Exact rules come after the core is built *(2026-12-25)* |
| Unification | Less sandbox: when one faction grows too dominant, a set-piece chain of events may unite the land. The player can fail quests, with consequences. For the AI each part can fail, is broadcast and changes behaviour. It may trigger a crisis: food, dark age, an "alien" invasion *(2026-12-25)* |
| Units | Generally depots, and **no refilling in the field**. Needs differ by culture: Khuzaits horses; Nords renown; Empire training camps and more advanced industries; desert people money and possibly renown (his question mark). Exact mechanics later *(2026-12-25)* |
| Technology | The game's free goods are replaced by a technology that some towns get *(2026-12-25)* |
| Ambushes | Incredibly difficult against a large army with well-supported scouting. Phases can raise or lower scouting; feigned retreats are reported to the side that tries them, never with certainty. A stealth attack on a large army can hit its scouting parties and leave *(2026-12-25)* |
| Permission | Reading the SandBox library is allowed; StoryMode and other unapproved ones are not *(2026-12-25)* |
| Soldiers | They keep following their unit's AI, and their engagements fit our combat rules. **Charging soldiers still fight carefully, in every battle** *(2026-12-25, 23:16, picked on a card)*. This replaces the earlier "a charge overrides their caution" |
| Exhaustion | As a guide, like the UFC games: attacks, blocks and grapples made while exhausted still work, less effectively *(2026-12-25)*. What they cost is settled in the next two lines |
| Tired blows | **Slower and weaker** as stamina falls *(2026-12-25, 23:40)*. *Agents' reading:* "that stamina" means burst stamina |
| Long-term stamina | A swing costs a good deal of burst stamina, and **long-term stamina only when it brings burst stamina to 0 or below** *(2026-12-25, 23:40)*. This replaces the earlier reading that every effort made while exhausted costs it. *Agents' reading, told to the owner at 23:40:* the same goes for blocks and grapples |
| Order | Combat is tested first, alone. Then the skill and gear conversions |

## Answer these first

The owner answered the first eight on 2026-12-25; the exact words are in `REQUEST.md`. Still open from them:

| Choice | What is open |
|---|---|
| ~~Combat, how a hold looks~~ (question 6) | *Overtaken by the owner's brief of 2026-12-26, 00:47:* paired grab and hold animations, with a clearly marked temporary solution where one is missing |
| **Rebuilding combat from the ground up** | The owner wondered about it *(2026-12-26, 16:32)*; a question, not a decision |
| **Units L1 and F1** (part of question 4) | Not answered: lasting units for AI lords, and how warbands come |
| **Units R6** | **Conflict:** the module suggests that scattered warband men return by themselves, and its code can refill warbands that way (off by default). The owner wants no refilling in the field |
| **Cheap victories** (Auto-resolve 1, Campaign manager A) | Answered with phases, not with yes or no. How dear a victory is within them is open |
| **Phases** | Who owns them (`MODULES.md` §1), each culture's options, how strategies are learned, what arrows cost |
| **A "shock" stat** | The owner's "maybe": lower morale, or a new stat called shock, plus general exhaustion, could make soldiers more cautious. Since 2026-12-25, 23:16, charging men are careful anyway. Whether shock becomes a stat of its own is open |
| **Health as states** | The owner wants to start on it *(2026-12-25, 22:49)*. Open: hidden health points underneath, or none; whether the player takes damage at the full setting; what a crushing blow to the body does |
| **Quick step** | Combat's short, fast one, or Dodge Test's longer dodge |
| **A block of units** | The owner's idea *(2026-12-25, 23:24)*: men in formation hold their place and don't push each other, its edges fight, and a charge flows freely. Building it was offered at 23:25; no answer seen |
| **Unification** | When a faction is "too dominant", the events, and what failing costs |

## Where choices meet

- **More dead or more wounded:** Damage a, Auto-resolve 4, Aftermath's `WoundedDieLater` and `UnfitRetire`, Units R4 to R6. Choose them together: each one alone looks small.
- **Refilling a unit:** men come through Units R1, arms through Gear's *Supply*. Units suggests waiting at depots, Gear that arms refill by themselves in a settlement. Both fit, if one stop does both.
- **Wounded left behind:** Aftermath's `RetreatLeavesWounded` takes them from you, Units R4 lets you leave them safely.
- **Surprise must count once.** Both Map and Auto-resolve can weaken surprised men. Auto-resolve now goes by Map's share of men ready and uses its own 40% only where Map says nothing; that surprised men are easier to hit comes on top (Map 3, Auto-resolve 8). Using both, each weaker, is the alternative. It matters: in Map's stand-in, 60 men ambushing 100 win about 58% with Map's pair of rules, 9% with the share of men ready alone, and 75% with that share and half as many hits again.
- **The code differs from the advice** in Damage a: it still uses today's rule, while the module now suggests another.

## Map

| # | Choice | What each option changes in play | Recommended | What depends on it | State |
|---|---|---|---|---|---|
| 1 | Who may ambush | **a.** Any unseen party in cover: chances come up on the march. **b.** Only one that has hidden for an hour: ambushes are planned traps | a, as in §2.5; hiding first already improves the odds | How common ambushes are; the AI's use of Hiding | Both tested (`AmbushNeedsHiding`) |
| 2 | Dice for surprise | **a.** A chance of full, half or no surprise: tense, sometimes unfair. **b.** No dice: the better hidden always succeeds, as with seeing today | a | What the player can be shown beforehand | Both tested (`AmbushWithoutDice`) |
| 3 | How strong surprise is | **a.** As now: a full ambush is meant to let 60 beat 100 about 6 times in 10 (expected in Auto-resolve's model, not yet run with Map's latest figures), and equal sides win nearly unhurt. **b.** Weaker: a bonus, not a decision | a for the first trial, then likely weaker | Auto-resolve and Battle AI through `BattleSetting`; how dangerous bandits are | a tested; b is a change of numbers |
| 4 | Attack from the next block | **a.** Only when screening: gives scouts a purpose. **b.** Never: simpler, all fights start in one block | a | Stance control for the player | Both tested (`ScreeningAttackReach`) |
| 5 | How harassing works | **a.** An hourly toll while the party stays near. **b.** The raiders leave as a detachment of their own and can be caught away from home | a first; b once detachments work | Detachments (8); Units, for who the dead are | a tested; b planned |
| 6 | Who shares what they know | **a.** Nobody. **b.** The faction, at a rider's pace. **c.** The whole faction at once: hiding is nearly pointless in enemy land | b | How far lords can hunt lords they haven't seen; saving | All three tested (`Sharing`) |
| 7 | The "something is there" level | **a.** Show a block as suspicious before you know who it is. **b.** Only seen or unseen, as today | a, after the first game test | New map display for the player | a's rule tested; its display planned |
| 8 | Scout detachments | **a.** Counted by the mod, drawn as a marker: cheap. **b.** Real parties on the map: visible and attackable, but more parties, more AI and saves that need care. **c.** None, only the party's screen | a | Player's control; harassing (5); armies dealing with bandits | a's rules tested, its marker planned; b planned; c is today |
| 9 | Losses among scouts | **a.** Clashes kill scouts. **b.** They only push the losers' screen back for a few hours | a, with low numbers | Units: whose men are lost | Both tested (`ClashLoser` and `ClashWinner` at 0) |
| 10 | What makes big armies clumsy | **a.** Slow to form up and to change orders, and queues at narrow crossings. **b.** Also hunger: a block feeds an army for a few days only. **c.** Only today's trouble catching small parties | a; b later | b touches food, so Technology and the game's supply; a feeds "men ready" (3) | a tested; for b only a sum of days is tested; c is in play |
| 11 | Marching divided | **a.** An army may split into columns: readier and harder to see, but beaten one by one. **b.** Always one body | b for now; a is a large step for the AI | Army handling, joining battles (14) | One column's figures tested; splitting and joining planned |
| 12 | Stages of a battle | **a.** Skirmish, main fight, pursuit. **b.** Main fight and pursuit only, close to the game | a | Auto-resolve, Battle AI; Units counts one battle once | Both tested (`SkirmishStage`) |
| 13 | Fighting at night | **a.** Battles go on. **b.** They pause until morning, so help can come and either side can slip off | a; b suits sieges and very big battles better | Battle length on the map | Both tested (`PauseAtNight`) |
| 14 | Who can join | **a.** Friends in the same or a neighbouring block, after their crossing. **b.** Same block only | a: it makes holding on worthwhile | Battle length, big armies (10) | Both tested (`JoinFromNextBlock`) |
| 15 | What the player plays | **a.** Skirmish and pursuit are worked out, the main fight is played. **b.** Every stage is its own battle. **c.** One played battle, stages only for the AI | a, with b as a choice per stage | Combat, Battle AI; how men and wounds carry over between stages | Planned |
| 16 | After a defeat | **a.** The loser falls back one block, disorganised. **b.** It scatters, as in the game | a | Movement, the 6-hour disorganised state | The choice of block tested; moving the party planned |

**Since the owner's answers of 2026-12-25:** 1 to 3, 12 and 15, and Auto-resolve 1 and 6, need rewriting around phases. That is the manager's reading, not the owner's words.

**Suggested order, after the first game test of 0.4.2:** the player's stance and scouts (saved from then on), ambush and attack, detachments and shared news, big armies, then stages. Harassing fits in after detachments.

**Also open**

| Choice | What each option changes in play | Recommended | What depends on it |
|---|---|---|---|
| Town and castle blocks | **Merge with the gate's block:** a town's block is the one you enter it from. **Leave:** you stop next door and go in. Merging changes the owner's painted map | Decide after the first test | Garrisons, scouting near towns |
| Where land meets water | **Ports, landing shores, no landing on rock:** raids and ambushes on beaches. **The game's rules** | Ports and shores | War Sails play, raiders |

## Damage

Every alternative of a to h has one setting, and so does l. The tables with measured figures are in `Damage/DESIGN.md` §11.

| # | Choice | What each option does in play | Set now | Suggested | Depends on it |
|---|---|---|---|---|---|
| a | An internal injury | **Recovers:** helpless for 20 s, then up at 40% strength, an easy kill. **Stays down:** awake but out, someone to rescue, capture or finish. **Knocked out** at once: hammer duels shrink from 3.5 to 2.4 s | Recovers | **Stays down** | Aftermath, Auto-resolve |
| b | The player | **Same** as everyone. **Up sooner:** half the time on the ground. **Not finished:** also, a hit while down only does its damage | Same | Up sooner if lying there is dull, otherwise the same | - |
| c | Two-handed axes and other heavy edges on metal | Median duel at tier 5: **fast** 8 s, **middle** 11 s, **slow** 16 s, against 28 s with swords. Slow makes maces matter more | Middle | Middle | Skills (axes are Blunt), Auto-resolve |
| d | A man only pushed over | **Any hit** knocks him out: a push and a cut to the hand beat full plate. **Head only. Never** | Head only | Head only | Combat's pushes and throws |
| e | Wide points on scale | **1:** spears and spiked clubs pierce like arrows. **1.25:** a two-hander's stab does 21 instead of 36. **1.5:** scale nearly stops them | 1.25 | 1.25 | Gear's lists |
| f | Scale worn over mail | **The better layer counts,** or a **share of the second** too: a quarter makes such armour about a fifth harder to cut | The better layer | The better layer | Gear's list of pieces |
| g | Scale against edges | **Full armour points,** or **half above 25:** axes get through far more easily | Full | Full; use c for axes | c |
| h | Archery by Combat's spread | **Off:** the game's aim. **On:** one figure per man, nothing hidden for the player | Off | On, after a test against a wall | Combat's archery |
| i | Shots between troops in simulated battles | How far apart hits land: 3.2 s or 23.5 s for shots. Changes results by 6 to 16% | 23.5 s | Keep, and give riders a charge later | Auto-resolve |
| j | Thrown weapons | **As now. By weight and speed:** javelins go through nearly everything. **More for knives only:** useful against cloth and leather | As now | As now | Gear |
| k | Gear's bows and arrows | Weaker shots for weak men, arrow sharpness and wounds. Not connected | - | Later, with strength counted once | Gear, Combat, Skills |
| l | Blows against a man who is held, if the engine's own don't work that close | **Stabs work their way to a gap:** eight stabs at plate do more and more, and a whole hold kills every man in mail. **Every stab alike. Milder overall:** a hold is less of an execution | Off; gaps when on | Stabs find gaps, then judge it with Combat's holds | Combat's grappling |
| m | Strength in throws | **Harder throws for the strong,** in place of the game's perk, never beside it. Not built | - | When Skills publishes strength | Skills, Gear |

**Ideas, text only:** a mercy blow with a dagger, ringing helmets, arrows that stick, bandaging, broken shafts, falls in armour, scars that last into the campaign.

## Combat

### Grappling

**The owner's brief of 2026-12-26, 00:47 (`REQUEST.md`) comes first;** where a row differs from it, the brief counts. *Built* means in code, never played. The brief's hold runs only at the F11 step "new grappling". By default the older hold runs, and a plain *(built)* below describes that one. What an agent added to the brief is marked. (Combat's report, 2026-12-26.)

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How a hold looks | *Settled by the brief:* paired animations, a marked temporary solution until they exist | The hold (A10) is fitted to the game's skeleton and waits for the owner's import in the Modding Kit. Grab, takedown and mount use temporary poses | |
| What stops a grab | **A. Distance, a step aside, a blow, or a counter** (*built*). B. A raised shield too. C. A dice roll by strength | A: grabs answer a man who only guards. B: shields have no weakness up close. C: feels random | A |
| How to slip out as the hands close | **A. The grapple key in a short window** (*built*). B. Also a quick step. C. No counter, only the struggle | B: easier, one key less to learn. C: grabs become very strong | A |
| How the held man gets free | *Settled by the brief:* both contest control, and he pulls away with WASD. *Built in the new hold:* he can win control back. *An agent's additions:* C lets go while the other has no tier, and a hold ends after 15 s. *Older hold (built):* he pushes off, throws or parries | A hold is a contest, not a wait | Judge the two additions in play |
| How a throw is settled | *Settled by the brief:* no throw; at Tier II, middle mouse takes him down. *How it's built, not in the brief:* the takedown always succeeds. *Older hold (built):* a throw by chance, from strength and breath | Control decides, not luck | Judge "always" in play |
| Losing the weapon in a hold | **Open: the key.** The brief only says that longer weapons should be easier to disarm. *Built in the new hold, by an agent:* right mouse at Tier I, with a chance by weapon length, strength and breath; a failed try costs control. *Older hold (built):* by the parry that breaks the hold | Long weapons are a real risk in a hold | Right mouse, then judge it in play |
| Where a lost weapon goes | **A. To the ground, he can pick it up.** B. Into the other man's hand | B: showy, needs an animation | A |
| Weapons that aren't daggers | *Settled by the brief:* blunt ones strike the head, blades stab or slash. *An agent's addition:* bare hands punch. *Older hold (built):* all strike at the face, long ones slowly | Each weapon keeps its character | |
| When someone runs out of breath | *New hold, standing:* he goes on, weaker, as the owner's guide on exhaustion says (see *Settled*). *Settled by the brief:* the mount ends when the top man's stamina is gone. *Older hold (built):* the hold ends | A hold is won by endurance, and is deadlier | |
| Others who strike a held man | **Open;** the brief doesn't say. **A. At most two at once** (*built*); in the new hold, the first hit ends it. B. Never the player. C. No limit | A: grappling in a crowd is dangerous. B: kinder. C: a hold in a crowd is death | A |
| Soldiers who grab | **A. Only when Battle AI wants it** (*built*). B. Never | A: daggers and strong men become dangerous. B: only the player grapples | A |

### Archery

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| What sways | **A. The whole picture with the arrow.** B. The picture stands still, a dot wanders | A: honest, may make people sick. B: calmer, the arrow model is a little off | Try both; B as the default if A is unpleasant |
| How good archers are | **A. Half the shots hit a man at 15, 25, 45, 70 m** (skill 30, 100, 200, 300; *built*). B. A third further. C. A third shorter | A: one ordinary archer hits at 50 m one time in five. B: closer to the normal game. C: only volleys count | A |
| What the shake follows | **A. Skill, times how heavy the bow is for him** (*built*). B. Skill alone. C. Gear's figure alone | A: war bows need skill, and skill decides. B: heavy bows cost only breath. C: skill hardly counts | A |
| Holding too long | **A. The shake grows, breath drains** (*built*). B. After a time the arrow flies by itself. C. He lowers the bow | A: a bad shot is your own choice. B: harsh, dangerous for friends | A |
| Letting go too early | **A. No shot** (*built*). B. A weak arrow | B: quick shots up close | A until a test shows what the engine does |
| Soldiers' shots | **A. One figure per man, scattered by the game** (*built*). B. The full live arrow for each | A: costs nothing in big battles. B: looks the same from outside | A |
| Mistakes of judgement (distance, moving targets) | **A. Keep the game's.** B. Remove them. C. By skill, ours | A: soldiers do worse than the table. B: exact table, perhaps too good at range | A, then tune the table in the game |
| Volleys | **A. They work by numbers alone** (*built*). B. A bonus for shooting together | B: more damage for no reason one can see | A |
| How far soldiers shoot | **A. While an arrow has an 8% chance, 30% for the last ones** (*built*). B. Always as far as the bow carries. C. Only when it is likely | B: empty quivers early. C: quiet archers | A; Battle AI decides |
| Crossbow against bow | **A. Crossbow better below skill 180** (*built*). B. Always steadier, only slow. C. Only easier to learn | A: a weapon for militia. B: bows lose their masters | A |
| On horseback | **A. 1.5 times the shake at a trot, riding takes off half of the extra** (*built*). B. As on foot. C. Twice | B: horse archers rule. C: they must stand still to hit | A, with the scout branch later |
| Perks for accuracy | **A. Do nothing for the player's live arrow at first.** B. Make his shake smaller | B needs the Skills module | A now, B with Skills |

**Depends on these:** Battle AI (who grabs, who strikes a held man, how far to shoot), Damage (throws, stabs in a hold, archery), Skills (Agility, accuracy perks), Gear (draw weight, dropped weapons), and `ASSETS.md` for every hold animation.

**Also open:** whether the quick step pushes the man or places him (compare both in the first test), and the limits of the agile dodge (Skills 13).

## Battle AI

| Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|
| Can your units break out of a direct order? | **Never, unless they flee:** raw units can still leave the *plan*, and you can call them back. **Raw ones can:** training matters more, but it may feel like broken controls | Never | The player's side |
| Do your units follow the plan by themselves? | **Yes:** you choose a strategy before the battle, and a direct order beats it. **No:** you command everything, as today | Yes | The player's side |
| Does culture teach strategy? | **Yes, one step of Tactics earlier:** cultures differ from the first day. **No:** every poor commander sends all forward | Yes | Lords with low Tactics, your own choice at low skill |
| May archers shoot into a melee? | **Only when at most a tenth of the hits would strike friends:** arrows are for before the clash and the flanks. **Up to 35%:** archers work all battle, at a price in your own men | A tenth | How useful archers stay late in a battle |
| Can broken units come back? | **Yes,** once, the best twice: pursuit gets a purpose. **No:** shorter and more final | Yes | Battle length, Aftermath's count of the fled |
| Who strikes in a hold? | **Only men whose weapon does enough up close:** spearmen push off. **Everyone:** more weapons on the ground | The first | Combat's disarming |
| How does a unit break? | **Together:** a hammer blow is worth waiting for, and there is something to rally. **Man by man,** as now. **A mix:** the bravest tenth stay longer | Together, the mix if it looks stiff | Morale model |
| How well do enemies judge you? | **By the commander's Tactics:** up to 40% wrong without skill, never with hidden knowledge. **By the difficulty setting:** a famous general plays like a fool | Tactics | Which plans enemies pick |
| Do steppe riders run away on purpose? | **Yes, once trained:** undisciplined units follow and are cut off. **Only in a commander's plan** | Yes | Discipline of your units |
| When do men fight as individuals? | **Below 40 on their own side:** bandit fights feel personal. **Below 40 in all:** your twenty stand in a block against an army | Own side | Cost of thinking per man |
| Which battles first? | **Field battles,** or also **sieges, sea and hideouts,** which takes much longer | Field battles | - |

## Skills

**T** marks a choice that one value turns.

### Weapon skills

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 1 | The game's flat damage per skill (question 1) | **Settled: all goes.** **All goes:** a master wins by timing, angle and gaps. **A third stays:** he also hits a little harder. **All stays:** skill counts three times in one hit, and fights between unequal men are very short | All goes | Damage, Auto-resolve, every number of ours |
| 2 | A hero with a sword and throwing axes | **Both skills stay high:** 40 of 559 lords gain 20 points or more in all. **Only a weapon's first use counts:** fewer gain, but his axe is weak in the hand | Both stay | Lords' strength |
| 3 | A soldier's number for weapons he doesn't carry | **Leave the game's:** the fian keeps 220 in blunt, unseen. **Lower it** to his general level: matters only if men pick up weapons | Leave | Gear's spares |
| 4 | Two weapons | **The main hand counts. The worse of the two:** an off-hand dagger has to be learned. **A penalty until a perk** | Main hand | Combat's off-hand dagger |
| 5 | One scale of skill between modules | **Game points, 0 to 330:** the number everyone gets from the game anyway, and skill above 300 still counts. **0 to 1:** cut off at 300, and a value on the wrong scale passes unnoticed as "untrained" | Game points; section 11 | Contracts, Gear, Combat, Damage |

### Branches

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 6 | Mixing (question 2, **T**) | **Pair by pair:** every perk is worth something. **Only the leading branch counts:** clear types, but half your perks may do nothing | Pair by pair | The agile dodge |
| 7 | How far a hero is | **By perks alone:** skill 200 with unspent perks stands at 0. **By skill, perks giving only the direction:** smoother, like soldiers, and a single perk decides much | By perks | Heroes against elite soldiers |
| 8 | A soldier's direction (question 3, **T**) | **By gear:** works for other mods' troops; fians count as strong, for their gear is heavy. **By hand:** a list of 374, exact and never finished. **Half and half:** all soldiers alike | By gear | Units, Battle AI |
| 9 | How large a branch is (question 11, **T**) | **About 100 points of skill:** you notice it between equals. **Half that:** flavour. **Twice:** a strong and an agile man are different classes, and the wrong branch loses fights | 100 points, then judge in the arena | Combat, Damage |
| 10 | Riding until control is full (question 7, **T**) | **200:** half of the mounted soldier types lose 13% swing speed or more, their shock branch included, and the worst 28%. The branch matters. **100, as today:** the branches of Riding hardly do | 200 | Cavalry against foot |
| 11 | The game's loss of damage in the saddle (question 9, **T**) | **Goes:** slower swings already hit softer. **Stays:** poor riders are punished twice | Goes | Damage |
| 12 | Javelins in the saddle (question 10, **T**) | **Both branches help. Scout only:** javelin cavalry leans to scout | Both | Javelin cavalry |
| 13 | When the agile dodge unlocks | **Agility from 0.5, and light gear. Skill alone:** plate wearers duck too. **A perk of its own.** The owner has put the limits off. Soldiers' agility already contains their armour: weigh gear for heroes only | Agility and light gear | Combat, the animations |

### Perks

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 14 | Melee perks that only add damage (question 4, **T**) | **Knacks:** something you can see, such as a wider parry. **Keep the damage:** 2 to 20%, never noticed. **One hand against two:** a third kind of branch | Knacks | Combat, Damage |
| 15 | Knacks for soldiers | **None:** heroes stand out. **One for the top two tiers,** by weapon: elites feel different | None at first | Units, Auto-resolve |
| 16 | Health at the top of Athletics (question 6, **T**) | **Goes. Stays:** up to 50 more at skill 300, a third more life | Goes | Damage |
| 17 | Shield perks (question 5) | **In Blades:** mace men learn them slower than today. **In Athletics:** for all, but the screen only has room for two perks a tier | In Blades | - |
| 18 | Perks of Bow, Crossbow and Thrown | **Leave until archery is built. Change now:** Strong Bows becomes less draw weight; the damage half of the three top perks becomes a longer steady moment, a quicker reload, a shorter wind-up. Three perks for shooting in the saddle overlap with scout and need the same care | Leave, then change | Combat's and Gear's archery |
| 19 | Vigor in a throw (question 12) | **Goes** once strength is in. **Stays:** the Strong perk counts twice | Goes | Combat |
| 20 | Captain's bonuses | **Leave. Turn damage into training or morale:** leaders change how men behave, not how hard they hit | Leave until battles are played | Battle AI |
| 21 | AI lords' perks | **At random,** as in the game: some cataphracts are scouts. **By gear:** lords make sense, but War Sails owns that model | At random at first | War Sails |

### Learning (step 7, rules in `Learning.cs`, unused)

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 22 | What teaches | **Hits, parries, sweeps and guards that held:** a careful fighter improves too. **Hits only:** as today | All of them | Combat must report them |
| 23 | How much a defence teaches | **By difficulty:** a guard that held a quarter of what the blow would have taught, a parry half, a sweep all of it. **The same as a hit:** waiting behind a guard becomes the best school | By difficulty | 22 |
| 24 | Against farming | **The same opponent teaches half as much each time. A limit per battle:** punishes long battles | Half each time | 22 |
| 25 | Pushes and throws | **Teach Athletics. Teach the weapon skill** | Athletics | Combat |

**Since then:** 5 is settled between the modules, not by the owner: the contracts use game points (`235a28b`). The owner allowed reading SandBox on 2026-12-25.

## Gear

### Ranged weapons

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| A bow too strong for you | **A. Weaker shots** (*built*). B. The game's hard limit: you can't use it below a skill. C. Full power, but far more shake and breath | A: trying a war bow early is a choice that costs. B: clear, but nothing to grow into. C: the strong bow stays best for lucky shots | A |
| Where strength comes from | **A. Bow skill, a little from the strength branch** (*built*). B. Mostly strength. C. Bow skill only | B: archers must be strong men, and light, agile ones carry light bows | A now; B once strength branches exist in the game |
| Heavy crossbows | **A. 18 s with a windlass, standing** (*built*). B. 12 s. C. As long as real ones, 30 s and more | A: two or three shots before contact. B: crossbows stay a main weapon. C: one shot, then the sword | A, then watch real battles |
| Arrow types | **A. Points against broad heads** (*built*). B. Only quality steps, as in the game. C. Also fire and signal arrows with effects | A: what you load depends on who you meet. B: no choice. C: nice in sieges, but much work | A |
| Who picks the arrow | **A. The unit by itself, by the enemy's armour** (*built*). B. Orders in battle | B is one more thing to click | A; for the player, his own quivers |
| Limited arrows | **A. Per unit, part gathered again** (*built*). B. Full quivers every battle. C. By weight in the baggage | A: a long campaign in enemy land wears archers down. C: hard to follow | A, with a warning at one battle's worth |

### Arms by tier

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How fine the kinds are | **A. Kinds that swap within a group and the same hands.** B. One "infantry weapon" per tier, as in the first request. C. Real items | A: spearmen stay spearmen. B: simplest, but a unit's character blurs. C: a second inventory | A |
| When own spares run out | **A. Same kind of any tier first, then a relative.** B. Own tier first, even if another kind | A: maces stay maces, but poorer. B: tier holds, mixed weapons | A |
| What poorer arms do | **A. The unit's gear tier sinks and shows.** B. Only fewer men are armed. C. Nothing until promotion | A: hard campaigns are felt in battle | A |
| Armour | **A. Not counted.** B. Counted in suits per tier | B makes promotions expensive, but doubles the numbers to watch | A first, B later |
| Do AI lords count arms | **A. No, for now** (*decided: later*). B. Yes, roughly, per party | A favours them in long wars | A |

### Supply

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How a unit refills | **A. By itself in a settlement, own culture's or friendly, up to a daily amount and your budget.** B. Buy by hand. C. Orders that take days | B: chores. C: planning, but waiting | A, with a budget you set once |
| What limits it | **A. The place's tier, its size and gold.** B. Tier only. C. Also iron and wood in the market | C ties war to trade, and is hard to see through | A; C once Technology runs |
| What a village makes | **A. Spears, axes, bows, slings, knives.** B. All kinds of tier 1 | A: far from towns, a unit drifts to spears and axes | A |
| Loot | **A. Men without arms first, then better for worse, then a reserve; the rest is yours to sell.** B. All spares by hand. C. All sold | A: a victory rearms you without clicking | A |

### Smithing

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| What limits the tier | **A. The town's tier, hard.** B. One tier above it at a big penalty. C. Only your skill, as in the game | A: great smiths travel to great towns. C: a village smithy makes everything | A |
| What skill does | **A. Workmanship.** B. Also unlocks tiers | A: anybody can make a plain sword, few a good one | A |
| Better metal | **A. Raises the chance of good work a little.** B. Is only needed for the tier | A: a use for fine steel in cheap weapons | A |
| Selling in series | **A. Each copy in the same town sells for less, and teaches less.** B. Towns buy a few a week. C. As in the game | C: smithing pays better than war | A |
| Arms for your units | **A. A smith makes plain ones in lots.** B. One by one at the forge. C. Not at all | A: a use for the skill beside treasures | A |

### Loot

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| Where it comes from | **A. What the losers really carried, by kind and tier.** B. By value, as in the game | A: beat archers and you get bows. B: any fight pays about the same | A |
| Who gives what | **A. The dead leave most, prisoners all, the fled only what they threw away.** B. The same for all | A: a chase pays, a rout less | A |
| Your own dead | **A. Their arms come back when you hold the field.** B. Lost | A: a victory doesn't disarm you | A |
| Fine pieces | **A. Rare, and mostly from high tiers.** B. Never. C. As often as in the game (about 1 in 10) | A: finding one is an event | A |
| How much | **A. Share by contribution, about half of everything is ruined or lost.** B. The game's amount | A: more pieces but plain ones; money needs watching | A |

**Depends on these:** Units (refilling, promotions, loot), Technology (what a town can make), Damage and Combat (draw weight, arrows), Auto-resolve (loot and arrows in simulated battles).

**Also open**

| Choice | What each option does in play | We recommend |
|---|---|---|
| The corrected armour materials, agreed between Gear and Damage | **Keep:** a bronze breastplate counts as solid plate, and so on. **Empty the table:** the game's own filing | Keep |
| Who breaks shields | **Damage, by force:** a great axe needs a few blows, arrows do little. **The game's rule,** as now | By force |

## Units

*Logic* means tested offline and not joined to the game.

### Refilling losses (logic, §5)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **R1. How drilled and levied units refill** | **Settled: generally depots, none in the field.** **A. Depots:** order men at a town or castle, come back for them. Losses cost time and tie you to a region. **B. Instant:** pay and have them at any friendly town; simple, but losses hardly hurt. **C. By messenger:** as A, but men travel to you; less riding, less reason to hold land | A | R2, R3, raising new units |
| **R2. Where the men come from** | **A. A pool per place,** by prosperity, that runs dry and regrows in 40 days. Wealthy land is worth holding. **B. The game's volunteers:** no second source of men, but a unit empties every village. **C. No limit:** only gold counts | A | Balance with ordinary volunteers, which stay as they are; Technology's devastation |
| **R3. What tier replacements have** | **A. The unit's own tier,** with a longer wait where the place can't equip it. Units stay whole. **B. Raw men,** who form a second unit and rise later; more realistic, many small units. **C. The place's best tier only:** high units must go to great towns | A | `ISettlementSupply.TroopTier` |
| **R4. Wounded** | **A. May be left at a depot** to heal and be fetched. **B. Always travel with the party,** as in the game | A | Aftermath's healing speed |
| **R5. A depot falls** | **A. Half of the healthy get away,** the wounded are lost. **B. All are lost.** **C. All get away** | A | Prisoners, with Aftermath |
| **R6. Broken warbands** | **Conflicts with "no refilling in the field".** **A. Scattered men return** by themselves, to half the unit's old strength; victories bring more. **B. They only fold together** (as now): losses last until you recruit. **C. They return to full strength:** raiders never really lose | A | Recruitment F1 |
| **R7. Hired companies** | **A. Refill slowly while paid,** leave after 7 unpaid days. **B. Never refill;** hire a new company. **C. Refill at once for a fee** | A | Wages |

### Units for AI lords (§1)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **L1. Who gets lasting units** | **A. Lords and garrisons:** enemies have units with names and history, and Battle AI and Auto-resolve can treat both sides alike. **B. Lords only:** smaller saves, sieges against nameless garrisons. **C. Nobody; units are worked out on the spot:** nothing saved, no history. **D. Only lords the player has fought** | A in the end; C until a real save and load has worked | Battle AI, Auto-resolve, save size. Off by default |
| **L2. How often they are checked** | **A. Once a day and after battles.** **B. Whenever a roster changes,** as for the player: exact, dearer, and nobody sees the difference | A | Speed |
| **L3. Whose promotion rules they follow** | **A. The game's, for now.** Player and lords improve at different speeds. **B. Ours:** fair, but wars and economy need new balancing | A now, B after the player's rules have been tuned | Balance, Campaign manager's warning about snowballing |
| **L4. What is saved** | **A. Every unit.** **B. Only units with a history worth keeping,** the rest worked out anew. Much smaller, but a unit may change its name after loading | A; B if saves turn out too big | Save size |

### Recruitment (§4; not built yet)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **F1. How warbands come** | **A. By fame:** victories raise it, defeats lower it, it fades. Bands turn up after big battles and sometimes by chance. **B. By clan tier alone:** steady and predictable. **C. Only after battles** | A, with some days between bands | Balance of early growth |
| **F2. Whose culture decides the ways** | **A. The player's clan** decides how men come, the place who they are. **B. The place:** an outlaw in the Empire drills like the Empire. **C. The kingdom served** | A | Choice of culture at the start |
| **F3. Mercenary service** | **A. A way of its own:** companies are cheaper and come a tier earlier, but there are no levies, which belong to landholders. **B. Only a discount.** **C. No difference** | A | Kingdom rules |
| **F4. Volunteers one by one** | **A. Stay at every tier.** **B. End once units can be raised:** cleaner, but strands anyone far from home. **C. Come only as small bands** | A | `VolunteerModel`, which has no owner yet |
| **F5. The steps** | **A. Clan tier opens each way** (table in §4). **B. Renown in small steps,** without thresholds. **C. Everything open at a price** | A | Pace of the whole game |

### Followers (§3)

The search by role, seven chance meetings and the favours are tested logic; only the "best at" in the list shows in the game.

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **C1. Finding them** | **A. A list of everyone,** nearest first (built; it also names what each is best at). **B. The list reaches further with renown:** more to discover, harder at the start, when followers matter most. **C. As A, and it can be searched by role** (scout, surgeon, captain...; logic) | C | Nothing |
| **C2. Price** | **A. 35% at tier 0, rising to the normal price** (built). **B. By skill:** beginners almost free, masters at full price. **C. A share of loot instead of gold** | A; B if good followers prove too cheap | Early gold |
| **C3. Limit** | **A. 5 above normal at every tier** (8 at tier 0 is *decided*). **B. The extra shrinks with tier,** as units take over. **C. No limit, but each asks a wage** | A | The follower's role later in the game |
| **C4. Events** | **A. Rare chance meetings,** at most one every few days, likelier for small clans. **B. Only at fixed moments** (after a battle, in a village). **C. None** | A, with B's moments making them likelier | The game's incident system |
| **C5. Quests** | **A. A favour instead of gold:** the follower joins free and starts loyal. **B. Gold and a favour.** **C. None** | A | Writing and quest screens; the largest piece of work here |

### Promotion (§6)

| Choice | What each option changes in play | Recommended | Depends on it |
|---|---|---|---|
| **P1. Who rises** | Automatic, asking only at forks (*decided*). Drilled units rise whole, warbands by small groups (built) | As built | Everything below |
| **P2. When arms are short** | **A. The whole unit waits.** **B. As many rise as can be armed,** and the unit splits. **C. All rise with poor arms** | A for drilled and levied units, B for warbands | `IUnitArms`; until Gear publishes it, gold and horses decide |
| **P3. Places to train** | **A. By place:** castle and town drill faster than the field, better places faster still. **B. A training ground to build and pay for.** **C. Everywhere the same** | A, with B later through Technology | Depots, `ISettlementSupply` |
| **P4. Warbands with better arms** | **A. Better arms lift a unit's gear but not its troop type.** **B. They lift the troop type too:** loot makes champions. **C. No effect** | A | Gear's stocks per unit |
| **P5. Unit trees** | **A. The game's troops as steps,** each with its needs. **B. New trees with new troops:** what was asked for in the end, but needs art and balance. **C. No trees** | A first, then B | Technology, Gear, Assets |
| **P6. Decline** | **A. None:** training never falls except through newcomers. **B. Idle units get rusty.** **C. A unit that sinks far below its gear tier drops a tier** | A | Upkeep of large standing armies |

**Decide first:** R1 (depots or instant), L1 (lasting units for lords) and F1 (how warbands come). Most of the rest follows from them.

**Also open:** the game's volunteer, militia and garrison models have no owner. Technology suggests Units.

## Auto-resolve

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 1 | A much better force | **Phases come first, see *Settled*.** **Wins almost without losses:** 20 good swordsmen lose nobody against 40 recruits, so good armies snowball. **Every hit may fell anyone** (built, off): at a chance of 5%, 100 of the best lose 5% to 300 levies instead of nobody. Dearer victories, but it doesn't stop snowballing alone, and played battles differ. **The cost comes from elsewhere:** tiredness, wounds, supply | Yes at first, and measure it. **Campaign manager A suggests otherwise** | Campaign manager, more than anything |
| 2 | How long battles last on the map | **As the rules give it:** good armoured troops fight about three times as long. **Always as today:** help has no time to arrive. **A limit** (built, off), such as a day | As the rules give it with Damage; without Damage a limit or faster rounds | Map's reinforcements |
| 3 | When a side gives up | **The game's rule:** training doesn't matter. **Units break one by one:** raw troops run early and live. **Never:** bloody, few prisoners | The game's first, ours once the owner of `EncounterModel` is settled (Auto-resolve proposes itself) | Prisoners, lords' survival |
| 4 | Who dies | **The knocked-out live, the rest by the game's chance. Fewer deaths overall:** armies recover, wars drag on | The first | Units, Aftermath |
| 5 | How lords judge strength | **By tier,** as today: they misjudge armour and training. **A number per party:** right in 94% of test battles, against 77% by counting heads. **The odds of this very battle:** slower to work out | The number, and the odds only before an attack | How careful lords become |
| 6 | A skirmish without Map | **Two rounds:** archers matter more. **None** | Two rounds | - |
| 7 | May a weaker side leave after the skirmish? | **Yes:** fewer slaughters, longer wars. **No,** as today | Only where Map says so | Map 12 |
| 8 | How strong an ambush is | 60 pikemen surprise 100 equals, 40% of them ready: they win 52% with 22 morale lost, 65% with 24, 94% with 30. **Weaker:** a head start. **Stronger:** small bands beat armies. **Surprised men easier to hit** can't do it alone | Leave ours as it is, and Map tries a loss of about 23 | Map 3 |
| 9 | How units share the losses | **By size,** or **by our rules:** raw and badly armoured units bleed first | By our rules | Units' history and training |
| 10 | Sieges, raids and sea battles | **The game's rules,** or **ours** | The game's, until field battles work | Rebels must be able to win a siege |

## Aftermath

**On in the code**

| Switch | What it changes | Cost | We suggest |
|---|---|---|---|
| `HealByNumber` | Healing time depends on how many are wounded and how badly. Off: the game's fixed number a day | Small: one model method, one number per party saved | On. It is the heart of the module |
| `RestHelps` | Camps and villages help without a perk | None beyond the first | On. It gives a reason to stop |
| `RetreatLeavesWounded` | A broken party can't bring everyone home. Off: retreating costs nobody, as in the game | Medium: an event, and moving prisoners by hand | On, but only after the healing has been seen in play |
| `HeroesKeepInjuries` | Companions and lords carry mild injuries, at most two for life | Medium: saving, a text to show it, Damage applies it | On |
| `PlayerKeepsInjuries` | The player too | None beyond that | On. It can be turned off alone |

**Off in the code**

| Switch | What it changes | Cost | We suggest |
|---|---|---|---|
| `InjuriesInSimulatedBattles` | Lords also come out injured from battles nobody watches | Small, but only useful once Auto-resolve counts it | Off at first |
| `WoundedDieLater` | 1% of the badly wounded die per day; better care divides it. On the march 14 of 300 wounded, with a good surgeon in a town none | Small | Off. More dead undo what Damage's knock-outs give. The best one to turn on if surgeons should matter more |
| `UnfitRetire` | 5% of the badly wounded recover but go home: 7 of 300 | Small, but a message must explain it | Off. Hard to notice, and feels like a fault |
| `PartiesTire` | A month on the march wears a party out: a quarter less care, 10% less strength. Four days of rest mend it | Large: Map, Battle AI and Damage would have to read it | Off. One more thing to watch |
| `SurgeonHasLimits` | Only 60 men get a surgeon's full care, the rest less: 300 wounded in a town with the best surgeon take 3.1 days instead of 2.3 | None | Off. Turn on if big armies recover too fast |
| `CareHasLimit` | Care beyond four times the ordinary does nothing for soldiers, as for heroes: 4.5 days instead of 2.3 in the same case | None | Off. It takes worth from Medicine |
| `StragglersReturn` | Half of those who got away find the party again after 5 days. **Only the count is written;** nothing holds the men meanwhile | Medium: Units would keep them, as it does for depots | Off |
| `Sickness` | Men fall ill beside the wounded. The worst case: 28 of 200 ill at once, 4 dead, over in a month | Medium: Campaign manager starts it, and it must be saved | Off until Campaign manager needs it |

**Thought of, not built**

- **Leaving the badly wounded in a settlement** to follow later. Units already builds this for its depots. We only give the speed: in a town with ordinary care every lightly and a quarter of the badly wounded are fit each day. Units' own figure until then is a tenth of all.
- **A third, grave kind of wound** with weeks of recovery. Two kinds already give a long tail, and Damage can't tell more kinds apart yet.
- **Healing for gold** (a healer in a town). Technology would have to say which towns have one.
- **Scars that also help,** such as a feared old warrior. Belongs with Skills.

**Depends on these:** Units (depots, stragglers, the dead), Damage (applies injuries), Auto-resolve (injuries in simulated battles), Campaign manager (starts sickness).

## Technology

### Settlements and technology

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **Crafts** | **Five** (smithing, armour, bows, horses, building): towns differ, a raid costs horses, a sack costs armourers. **One number**: simpler to show, all places alike | Both built (`SplitCrafts`) | Five, shown as one tier with details on request | Gear, Units: which tier they ask for |
| **Lost for good** | **Nothing**: war is a passing nuisance. **Half**: the world gets poorer, places recover. **All**: every sack is final | Built (`LostForGood`, 0 to 1) | Half | How bleak year ten is |
| **Trade teaches** | **On**: a fallen town slowly regains lost knowledge from better ones, at most to a tier below them and to its old level. **Off**: only the story or a master | Built (`TradeTeaches`) | On; it is about half a tier in ten years | It softens "the rest only through the story" |
| **Master smiths** | **For hire** (5,000 to 45,000 gold for half a tier in one craft): a use for a rich player's money. **Not**: the player can only protect | Rules built (`MastersForHire`); the way to hire one isn't | For hire | Gold in the late game |
| **Slow losses** | Hunger, long ruin and lost trade cost craft day by day. Without them only raids and sieges count | Built; set their numbers to 0 to drop them | Keep | Blockades become worthwhile |
| **What a siege shuts off** | **Recruits and horses only**, or gear too | First built, second not | Recruits and horses | Units |

### Economy

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **Gear prices** | **0.5 to 3 times the value**: shortages are felt, trading arms pays. **The game's 0.8 to 1.3**: steady, but scarcity is hidden | Both built (`NarrowGearPrices`) | 0.5 to 3 | Gear, player's income |
| **Hidden artisans** | **Settled: replaced by a technology some towns get.** **Replaced by craftsmen** who use materials and obey the town's tier. **The game's**: every grade in every town, out of nothing, so lost technology is never seen in shops | Craftsmen built as a rule. In the game it takes the patch of §8 | Replace them; without this the module has little visible effect | Gear, the whole idea of technology per settlement |
| **Longer roads** | **Bigger loads**: same caravans, each a richer prize. **More caravans**: more to rob and guard, more parties for the game to move. **Nothing**: less trade | Built (`LongRoads`) | Bigger loads | Map, speed of the game |
| **Goods** | **Groups, gear in three grades** (20), or **every game category** | Groups built | Groups for our rules, the game's categories in its shops | Gear's six tiers must map to three grades |

### Workshops

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **What to make** | **The player picks** a product or lets the shop choose what pays; or always automatic, as in the game | Built | The player may pick | The list |
| **Orders** | Buy or sell gear on order, with a deadline. Gives the player and Units a way to equip men | Built as a rule; who places orders isn't | Player first, Units later | Units, Gear |
| **AI owners** | **Change trade or close** after a bad month, reopen when it pays. Or never change, as mostly in the game | Built | Let them | Towns' character shifts in long wars |
| **Screen** | **Lists in the town menu**, or **a real screen** | The rows are built, neither display is | Lists first | A real screen may need libraries not approved yet |

### Story

| Choice | What each changes in play | Cost | We suggest | Depends on it |
|---|---|---|---|---|
| **When the road is chosen** | **Years 1, 3 and 6**: predictable. **By the state of the map at any time**: livelier, but one battle can flip it. **Once, at year 1**: most fixed | First built, others not | Fixed years, with a message | Campaign manager's pacing |
| **How firmly it holds** | A branch may change at each review, or only when the map has clearly moved | Any change built | A small margin (built: `StoryMargin`) | |
| **Branches** | The four of §5, or fewer | Four built | Keep four; events for *Contest* and *Dark age* first | |
| **May an AI realm unite the land?** | **Settled: through set-piece events that can fail.** **Yes**: a possible ending. **Only the player**: the world stays open | Not built; Campaign manager would enforce it | Owner's decision; until then yes | Campaign manager §12 |
| **Main quest** | Sandbox only, or both modes | Not built | Sandbox first | Reading StoryMode needs a yes |

**Also open:** how poor the world gets (suggested: middle towns fall from gear tier 5 to 3 or 4 in ten years, a few stay rich).

## Campaign manager

| # | Choice | What each alternative changes in play | We recommend | What depends on it |
|---|---|---|---|---|
| A | **Where convergence is fought** | *Events only (now):* the world goes its way and something happens now and then. *Battle rules first:* stronger sides win less cheaply in simulated battles, so realms wear each other out. *Growing pains:* a large realm is always a little harder to hold (unrest, slower recruiting), every day, without events | Battle rules first, then growing pains, and events on top for the story. In the toy, how battles are decided mattered several times more than Harsh events, and growing pains without any event did about as much as Harsh. They are written as an alternative, unused | Auto-resolve (losses of winners), Technology (loyalty), and how strong our events must be |
| B | **May the land be united** | **Settled: through set-piece events that can fail.** *Never:* the world pushes back until it splits; endless, but conquest feels pointless. *Player only:* an AI realm is always held back. *Whoever earns it:* campaigns can end | The player may. An AI realm only when Technology's story chose unification (now) | `IStory.ExpectedPowers`, Technology's 40% rule (section 9) |
| C | **What counts as "too few powers"** | *Effective powers (now):* sees many small ones die. *Largest share only:* simpler, but blind to two giants. *Against the campaign's own start:* fits any number of kingdoms, also with mods | Effective powers, with the limit set from the campaign's first reading instead of the fixed 5 once the recorder has shown real curves | `ExpectedPowers`, the recorder |
| D | **How it chooses** | *Weighted (now):* surprising, sometimes nothing. *Best:* strongest effect, soon predictable. *Smallest:* nudges first, large events are rare | Weighted. The three hardly differed in the toy, so choose by feel | Nothing: one setting, all three are written |
| E | **How it is paced** | *Budget and pauses (now):* large events at least half a season apart. *Fixed calendar:* a crisis every so often; easy to learn and to game. *Tension curve:* builds up, breaks, rests, following how pressed the player is | Budget and pauses. A tension curve suits a single hero's story better than a world, and aims at the player | Technology's story events share the pauses |
| F | **Who gets raiders** | *Largest realm (now):* works against convergence. *Weakest border anywhere:* more believable, but often kills the weak. *The player's lands:* exciting and unfair | Largest realm, chosen among its badly guarded edges | Map (a party goal "raid, then leave"), Technology (`Devastate`) |
| G | **Where raiders come from** | *Gathered deserters (now):* no men are added, and hunting deserters prevents it. *From beyond the map:* a true invasion, new men, a new culture | Gathered first; one great invasion per campaign at most, as a story event | Units (men), Technology's story |
| H | **What saves the player** | *Friends with a reason, at a price (now). Any passer-by:* safer, cheaper feeling. *Nothing:* ruin is ruin. *A new start:* play on as a companion or relative | Friends at a price. A player who made no friends finds only the free company | Units (a band joins as a unit), Map (a place out of sight) |
| I | **Dying kingdoms** | *Help while they live (now). Let them die, return later under an heir (now, through rebellions). Both off:* the map empties for good | Both. In the toy, help for the dying hardly changed how many died, so it may have to come earlier | `CanKingdomBeDiscontinuedEvent`; the game's own number of kingdoms |
| J | **What becomes of rebels** | *A kingdom needs two towns or an heir (now). One town is enough:* many more small powers, most die quickly. *Never a kingdom:* as the game does today | Two towns or an heir. If kingdoms turn out too rare, as in the toy, loosen the loyalty at which the second town joins | Technology (loyalty), Auto-resolve (rebels able to win a siege) |
| K | **Disease** | *Camp only:* the player's own management. *Epidemics too (now):* closed gates and avoided roads. *May kill named people:* harsher | Camp sickness first, epidemics later. Soldiers die, companions rarely, the player never | Aftermath (`ISickness`, a shape in the contracts) |
| L | **How much is shown** | *Signs and a chronicle (now). Everything, with numbers:* fair, but one plays the system. *Nothing:* events feel random | Signs and a chronicle; numbers on a page of their own | A rumour screen, which nobody owns yet |
| M | **The switch at first start** | *Off, Watch, Gentle, Harsh* | *Watch* while modules are being tuned, *Gentle* once released | The recorder (section 13, step 1) |

"Toy" means the module's invented campaign: it shows which way a rule pushes, never by how much.

## What the options lead to

The manager's own idea of sets that fit together.

| If you want | Choose together |
|---|---|
| Long duels between armoured masters | Skills 1 all goes, Damage c slow, Damage d never |
| A dangerous battlefield | Damage a knocked out, Damage d any hit, Combat: the player can be struck in a hold |
| Troops you care about | Units R1 depots and L1 lords too, Aftermath `HealByNumber`, Gear: a unit's tier sinks with its arms |
| A world that never settles | Auto-resolve 1 every hit may fell anyone, Technology half lost for good, Campaign manager I both |
| The least to keep track of | Units R1 instant, Gear one weapon kind per tier, Technology one craft, Aftermath's second table all off |
