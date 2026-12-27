# Auto-resolve: design

Battles nobody plays. Most battles of a campaign are simulated, so without this module armour, training and tactics would matter only where the player is.

As of 2026-12-25. **Everything here is our suggestion** unless it says otherwise: so far the owner has decided one thing, to connect the watch, switched off (§12, step 1). The rules are written and tested offline. In the game the module **changes nothing**; it can only compare battles in the log, and it has never run there. Claims about the game come from the approved decompiled v1.5.7 code.

## 1. What was asked for

The owner never asked for this module by name; `MODULES.md` §2 proposed it. What follows from their wishes (`REQUEST.md`): the same damage and armour should count everywhere, units are lasting bodies of men, and the campaign must not converge on one winner. The last weighs most: if the stronger side loses hardly anyone, no campaign manager can keep up.

## 2. What the game does today

- `CombatSimulationModel` answers for simulated battles. War Sails wraps it and changes it for battles at sea and raids from the sea.
- A battle runs in rounds, one every 30 minutes of campaign time; every 60 for a siege assault or a sea battle. The model says how many hits each side gets per round; in the field roughly men^0.6.
- For each hit the game picks a random man on each side and asks the model (`SimulateHit`) how hard he is struck: up to 40 points x (power ratio)^0.7, on average 30 of a soldier's 100. So about 30% of hits between equals fell a man. Power comes from the troop's **tier**, the ground and the leader. **Armour, weapons and training don't count.**
- One hit in ten is blunt (three in ten in the player's battles), and only those always spare a life. A recruit felled otherwise lives about one time in ten, a tier 5 man one in three, more with a surgeon.
- A side runs away with a chance of 20% a round, less for a brave leader, after 8 rounds, at morale 20 or less, having lost four rounds in a row. Then 4 rounds of pursuit. Not in sieges and raids.
- The game knows a man by party and troop type only.

## 3. Our rules for one round

Units fight units, in averages; the dice stay the game's.

1. **Who can fight.** Up to 20 men a side can all reach the enemy; beyond that the front grows more slowly than the army (power 0.7). At most two strike one enemy, at most three shoot at him.
2. **Arms and stages.** Foot, shooters, horse, horse archers. In the skirmish shooters and horse act, in the main fight everyone, in the pursuit horse most. Those who flee don't strike back, and horsemen are harder to catch.
3. **The first charge** lasts two rounds: horsemen strike 1.8 times as hard in the open, hardly harder in woods or across a river. Into spears almost nothing of that is left, and spearmen strike them 1.6 times as well.
4. **Shooters are screened** while others stand before them, one for every two shooters. When the line is gone, they are struck like anyone.
5. **Blows and shots** come at Damage's pace: a blow every 1.6 s, a shot every 6 s. One round stands for 1.4 s of close fighting, chosen so that 100 levies a side lose half their men as fast as in the normal game.
6. **Half the blows get past an equal's guard,** more or fewer with training (15% to 85%). Shots hit by training; shields stop half.
7. **Armour and weapons** come in at one place only, `IBlows`: hits until a man is out for any reason, how much that varies, and the share of the fallen who live for certain. Up to Damage 0.20.0 also a chance of a knock-out, on top. Damage's rules through `ITroopBlows`; without them the game's own armour rule by kind of weapon.
8. **Men wear down.** A unit's front is sorted by how badly hurt it is, so a fresh unit loses few at first and a battered one many. Without this the winner's losses come out far too high.
9. **Knocked-out men always live.** The others live by the game's own chance (tier and surgeon).
10. **No group loses more than a quarter of its men in a round.**

**Time between hits.** Damage lets men bleed between hits, so it needs to know how far apart those are. Our model implies **3.2 s** by hand: a blow every 1.6 s, half of them stopped, one opponent each. By training 1.9 to 10.7 s, half that with two men on one. For shots about 23.5 s per shooter, 47 s with a shield. These follow from our own guesses, not from anything seen in the game.

## 4. A whole battle

`FieldBattle.Fight`, for forecasts, AI lords and tests. Without a seed it gives the average battle, with one a battle with luck in whole men.

1. **Skirmish,** two rounds. Afterwards a side that may leave does so if its chance of winning is below 20%; it is chased for one round.
2. **Main fight.** Help may arrive in any round and brings its own morale.
3. **Morale** falls with a side's losses and with units that run, and rises with the enemy's losses. At 20 or less, after 8 rounds, the side gives up.
4. **A unit runs** when it has lost 35% of its men if raw, 80% if fully trained, more or less by morale; later on the winning side.
5. **Pursuit,** four rounds. Those who ran before are caught up with too.

**Ambush and readiness** are separate things and each works alone: rounds of surprise (the surprised are easier to hit and their shields are down), morale lost once per battle, and the share of men ready on each side (the others don't strike yet). Unready men join evenly, a surprised side from the last round of the surprise on, others from the start, until the round in which all are ready. Map gives that round in the contract (`DefenderAllReady`, `AttackerAllReady`, fractions allowed), and we follow its rule. When Map doesn't know it (0 while not all are ready), or without Map, all are ready when the surprise ends, or after one round without a surprise.

`UnitLosses.Share` then deals the game's losses, in whole men, to the units of a line. `Strength` answers for AI lords: a number per party, the odds between two sides, or the full battle.

## 5. How it will answer the game *(rules built, game side not)*

`HitPlan` turns the losses of a round into the number of hits and a chance for each pair of troop types, so that the game's own dice give our losses on average. **No patch is needed.** The usual chance per hit is kept near the game's 30%, so that experience stays the same. Men who weren't planned for are left to the game.

- In the game **the game decides when a side runs** (`EncounterModel`, which no module owns yet). A single unit can't run there; the best we can do is let it strike no more. So a forecast by our morale and the battle in the game may end differently.
- Knock-outs go through the model's chance that a hit is blunt.

## 6. Inputs, and what happens without them

| Input | From | Without it, or when it makes no sense |
|---|---|---|
| Hits until a man is out, share who live | Damage, `ITroopBlows` | The game's armour rule, pair by pair |
| Units and their training | Units, `IUnits`. The player's parties only | One group per troop type, training by tier. Units that don't add up to the roster are scaled or filled up: the roster is right |
| Ground, stage, surprise, men ready, who flees | Map, `IBattleSettings` | Open ground, our own short skirmish, nobody surprised, all ready |
| Men, morale, leader | The game | Impossible groups are left out; morale 50, no advantage |

**Map's bridge is written but switched off,** so today `TryGet` gives no setting and every battle is an ordinary one: no surprise, both sides fully ready. Damage's side exists too, and Units reads our shares; nothing of this has met in the game.

All contracts are read in `bridge/Adapters.cs`, which only the watch loads, and only for Damage's figures. Map's level in `Surprise` is never used. The loss of morale is taken once per `BattleId`, also when a battle has several stages; that memory isn't saved yet. **We publish** `ILossShares` for Units (written, not registered). These count only men lost for good: the fallen without those knocked out or felled by a blunt blow. The surgeon saves the same part in every unit of one troop, so that drops out. They are expected deaths, so there can be an answer when the game, by luck, killed nobody. Prisoners and runaways aren't in them. `LossShares.OfFallen` keeps the shares of all fallen, for our own dealing of dead and wounded.

**Light and serious wounds for Aftermath** (`ISimulatedWounds`; nothing written yet). By Aftermath's reading of the code, the game rolls whether a simulated hit was blunt and doesn't report the result.

- **First version: our counts are estimates,** from the chance we gave.
- *Option for exact counts:* make that roll ourselves and answer 0 or 1. It replaces the game's roll, so it belongs with the step that changes results (§12, step 2), not with the watching.
- Publish at most once per party and battle, soldiers only, before campaign time moves on.
- No separate contract for survival is needed: the blunt chance already decides who is spared for certain.

## 7. What we would own

| Game part | What we would do |
|---|---|
| `CombatSimulationModel` | Wrap the active one: hits per round and `SimulateHit` for men, blunt chance. Pass on ships, siege engines and equipment |
| `MilitaryPowerModel` | Needed if AI lords are to count armour and training. **No owner in `MODULES.md` yet** |
| When a side runs (`EncounterModel`) | Needed for our morale rules. **No owner yet** |
| Survival of felled men | The game asks `PartyHealingModel`, which is Aftermath's. Knock-outs don't need it |

## 8. Options

Each has a suggested answer, which the code follows. All numbers are in `Tuning.cs`, marked UNDECIDED.

1. **May a much better force win almost without losses?**
   - *Yes, as under Damage's rules:* 20 tier 5 swordsmen lose nobody against 40 recruits. Good armies snowball.
   - *Every hit has a small chance to fell anyone* (`LuckyHit`, built, off). Played and simulated battles then differ. By the game's armour rule, 100 of the best lose nobody to 300 levies; at a chance of 2% they lose 3%, at 5% 5%. So it makes victories dearer, but doesn't stop snowballing alone.
   - *Leave the cost to others:* tiredness, wounds, supply.
   - **Suggested: yes at first, and measure it in a campaign.** The campaign manager depends on this most.
2. **How long do battles last on the map?**
   - *As the rules give it:* levies as today (7 hours for 100 a side), under Damage's rules tier 5 swordsmen about three times as long. With the game's own armour rule equal armoured swordsmen need up to eight times as long, two days.
   - *Always as today:* speed up slow fights. Loses the time in which help can arrive.
   - *A limit* (`LongestHours`, built, off), for example one day, then both sides part undecided.
   - **Suggested: as the rules give it with Damage; with the game's armour rule a limit or faster rounds.** Map's reinforcements depend on this.
3. **When does a side give up?**
   - *The game's rule:* nothing to patch, but training doesn't matter.
   - *Our morale, units break one by one:* raw troops run early and live, trained ones stand.
   - *Never:* bloody, few prisoners.
   - **Suggested: the game's rule in the first version, ours when `EncounterModel` has an owner.** Prisoners and lords' survival depend on it.
4. **Who dies?**
   - *Knocked-out men live, the rest by the game's chance:* most of those felled by blades die, as today.
   - *Fewer deaths overall:* armies recover, wars drag on.
   - **Suggested: the first.** Units' refilling and Aftermath depend on it.
5. **How do AI lords judge strength?**
   - *By tier, as today:* they misjudge armoured and trained armies.
   - *A number per party by our rules:* named the winner in 94% of random test battles, counting heads in 77%.
   - *The odds of this very battle:* 90%, and 98% where it calls the case clear. It takes 1.6 ms for very mixed armies, too slow for every pair of parties on the map.
   - **Suggested: the number per party everywhere, the odds only when a lord is about to attack.** A lancer counts between four and five times a levy, so lords may become more careful; `StrengthPower` softens that.
6. **Is there a skirmish without Map?**
   - *Two rounds:* archers matter more. *None:* closer to today.
   - **Suggested: two rounds.** With Map, Map decides.
7. **May a weaker side leave after the skirmish?**
   - *Yes:* fewer slaughters, weak lords survive, wars last longer. *No:* as today.
   - **Suggested: only where Map says so.** Off without it.
8. **How strong is an ambush?** Map gives rounds, morale and men ready; we decide how much easier surprised men are to hit (`SurprisedPast`, now 0.25, undecided). An ambush starts with the main fight, without a skirmish. 60 pikemen surprise 100 equals by Map's full surprise (3 rounds, morale -20, 40% ready), 3,000 battles with dice:

   | Easier to hit | The 60 win |
   |---|---|
   | No surprise at all | 0% |
   | 0 | 7% |
   | **0.25 (now)** | **38%** |
   | 0.35 and anything above | 53% |

   - *Map suggests about 60%.* Easier to hit can't give that alone: at 0.35 nearly every blow already gets past the guard (85% at most). More morale lost can: at 0.25, -22 gives 52%, -24 65%, -30 94%. Small steps in morale change a lot, because they decide who gives up first.
   - *Weaker:* ambushes are a head start. *Stronger:* small bands beat armies, and scouting matters more.
   - **Map now uses a loss of 23 for a full surprise and 8 for a half one. These, and the aim of about 6 wins in 10, are first guesses; the owner hasn't decided them.** Full surprise at -23, easier to hit 0.25, 3,000 battles with dice against 100:

     | Ambushers | Without surprise | Full surprise |
     |---|---|---|
     | 40 | 0% | 0% |
     | 60 | 0% | 59% |
     | 80 | 0% | 100% |

     So 6 in 10 holds for this size only: equal troops go from hopeless to certain between 40 and 80 men. More luck in a battle might soften that; not tried.
   - A battle with a setting from Map takes its stage from it: a surprise starts in the main fight without our skirmish, and its rounds count from there. A failed ambush surprises nobody and opens with a skirmish. Tested.
   - **How surprise weakens the surprised** *(undecided)*. Map's share of men ready is the only thing that weakens their blows; our own 40% stands in only where a surprise is known without a setting from Map (`BattlePlan.Caught`). So it counts once, and the two are never added. Being easier to hit is a separate effect and always ours. The alternative is to use both and lower both.
9. **How do units share the losses?** *By size,* as Units does alone; *by our rules:* raw and badly armoured units bleed first. **Suggested: by our rules.** Units' history and training depend on it.
10. **Sieges, raids and sea battles:** *the game's rules,* or *our own* (§9). **Suggested: the game's, until field battles have proved themselves.** Rebels must be able to win a siege (campaign manager).

## 9. Sieges, raids and sea battles *(first rules built, off)*

Rough first models in `SpecialBattles.cs`, for whole battles only. `Tuning.OwnSieges`, `OwnRaids` and `OwnSeaBattles` are false; `Scope.Ours` tells the game side to leave these battles to the game. `Terms` gives each side what the place does to it: how many can fight at once, cover, hand and shot strength, horsemen on foot. None of it has been compared with the game's sieges or sea battles.

- **Siege.** Walls: ladders, ram, towers and breaches set how many attackers can fight at once; walls cover the defenders. When the defenders have lost about a third, sooner with breaches, the fight moves to the streets. Defenders can't run; attackers who give up aren't pursued. Missing: the lords' hall, engines that kill, hunger.
- **Raid.** Village ground, the game's help of 25% for the defenders. A village that has less than a 15% chance doesn't resist. What is looted belongs to Technology.
- **Sea.** Three rounds of shooting while closing, one ramming, then boarding, where the rail limits who can fight. Riders on foot. A sunken ship takes half its share of the men; the last ship never sinks. Hulls break by averages, also with dice.

## 10. What is checked, and what isn't

Offline only. `tests` (144): any random battle adds up, no side loses more than it had, a seed always gives the same battle, changing places changes nothing, equal sides win equally often with dice (50.6% of 20,000).

**A stronger side never does worse:** in 300 random battles, more men, training, armour, weapons, morale or a better leader never turned a win into a defeat. Losses are better on average, but not in every battle: a side that stands longer and still loses can lose more. Higher morale alone therefore doesn't save men on average.

**Agreement with Damage** (`check`): nine fights between foot, soldier by soldier under Damage's rules and unit by unit under ours. Losses agree within 10% of the fallen, times within a factor of 1.6, knock-outs within 6 points. The man-by-man fight is itself simplified: no movement, formations or shooting. The check stops with an error if Damage has no figures for a pair, so it can't pass on our fallback.

**With Damage 0.20.1 (2026-12-27) all nine agree,** with our own measuring and with the figures Damage publishes, and with ten seeds each (`-- seeds`).

- **Nearest to a limit: maces against swords at tier 5.** The gap in losses is 69 to 95% of what is allowed (12 fall; the maces lose 7.0 man by man, 6.0 by our measuring, 7.8 by the published figures). Next, 150 against 250 at half of it. All fights last about a quarter longer by our rules, half of what is allowed.
- **What was agreed.** 0.20.0 had broken it (7 of 9 with the published figures). Two causes:
  - *Knock-outs were one fixed chance for every hit.* Blows add up until a man goes down, so knock-outs come late, and we handed them out from the first hit. Since 0.20.1 `ToFell` counts every way out of the fight, `KnockOut` is 0, and `Spared` is the share of all who fall that live. The contract says so since 0.3.11.
  - *Our check:* it left out what earlier blows had done to a man (`Strike.Shaken`), and ended its last round after more men had fallen than in the fight man by man. Both are mended. With these two alone the first table still missed the maces fight, because it measured the old way; it now measures as Damage does, and its limits are unchanged.
- **Both kinds of figures work,** because 0.20.0 is what is installed: with `KnockOut` above 0 those men live and `Spared` is about the others; at 0 `Spared` is about all. Each survivor counts once (tested for a round, the answers to the game, whole battles, the log, loss shares and strength). With 0.20.0's figures too many mace victims live, and maces win too easily.
- **Hits until a legionary is out by a mace:** 9.8 in 0.19, 8.3 since 0.20, by Damage's count.
- **Maces alone** (not among the nine; 3,000 fights): losses agree, but early on fewer live by our rules: 30% against 38% when 6 have fallen, 33 against 38 at 12, 34 against 36 at 18. One share for a whole battle can't follow that.

**What leans on lethality** (0.20.0's figures, equal troops, 2,000 battles with dice; 0.20.1 doesn't change weapons with an edge):

| | 0.19.0 | 0.20.0 |
|---|---|---|
| Half of 100 a side lost: recruits, tier 2, tier 5 | 7.5, 9, 27.5 h | 5.5, 5, 21 h |
| 60 surprise 100 at -23 and win: recruits, tiers 2, 4, 5 | 44, 35, 34, 4% | 66, 73, 39, 9% |
| 80 beat 100 without surprise | at most 0.2% | at most 0.7% |

So the 59% in §8 holds for the troops of that run only; the better the armour, the less a surprise is worth. The 3.2 s hardly matter for the figures (half or double moves `ToFell` by 6% at most) but set the length of a battle directly.

**Shooting is still a guess, and nothing is retuned.** `Tuning.ShotAccuracy` (undecided, 1) is the one number for how often shots hit.

| Of 100 shots by a man of skill 100, no shield | Hits |
|---|---|
| Ours, at any distance, bows and crossbows alike | 27 |
| Damage at 40 m, bow: by the game's spread, and since 0.20.1 | 81, 29 |
| Damage at 40 m, crossbow: the same | 100, 41 |

- So ours is already near the new figure for bows, and a third below the one for crossbows. Damage's are a calculation: how the game turns the spread into an angle is unknown, and a soldier's own aiming mistakes come on top. A shield halves ours.
- **It hardly matters in our battles today.** 100 a side (25 recruits, 45 swordsmen, 20 bows, 10 heavy crossbows): shots do about 1% of the felling at 27, 29 or 41 hits, 3% at 81. Against the same army with swordsmen in place of its shooters it wins 12, 12, 13 and 17%.
- **The reason is time, not aim:** a shot every 6 s, and a skirmish of two rounds of 1.4 s each, so not even one shot per man before the lines meet. That needs a look before the accuracy does, best with a real battle. Gear's `IRangedPace` could set the time between shots.

**What Damage's figures leave out:** the speed of a charge isn't counted, and every weapon a man carries is used equally often. Our own first charge (§3) is therefore the only place where a charge counts, not a second time; if Damage ever adds speed, ours must go.

**Not tested against anything:** shooting, horse, charges, spears, ground, surprise, morale and rout, sieges, raids and the sea. Their numbers are guesses.

**Speed:** asking Damage can't freeze the game any more, by Damage's own measurements (0.9.1): `TryGet` answers false at once for a new pair, works it out in the background and keeps the answer; about 0.02 ms per new pair, but 61 ms for the first question of a session. So the watch, when it is on, asks one question early, while a campaign loads. Answers for two mixed armies still take a while to arrive (a few hundred pairs, one after another), with our fallback until then. A round between two armies of 900 men in 60 groups about 0.5 ms with the plan for the game; a whole battle of 170 rounds about 40 ms; the odds 1.6 ms. Few parties are that mixed.

## 11. Risks

- **Convergence** (option 1). Measure before tuning anything else.
- Played and simulated losses drift apart whenever Damage's numbers change. Run the check after each of its changes.
- The first version in the game mixes our losses with the game's rule for running away.

## 12. Build order

Each step waits for the owner's go-ahead.

1. **Watch only:** log the game's losses beside what our rules would have given. **Decided by the owner on 2026-12-25: connect it, switched off.** Installing needs no separate yes since 2026-12-26 (owner's rule; steps in the root `AGENTS.md`). Not installed yet. **Connected in 0.1.0 (`src/Game`), off by default, checked offline only; it has never run in the game.** How to turn it on: `AGENTS.md`.
   - **It only reads.** No patches, models, save data or published contracts, and none of the game's dice. When off, it registers no listeners, loads no bridge and asks Damage nothing.
   - One line per field battle: sizes, dead and wounded and winner in the game and by our rules, and whose figures were used. The others get a line that says why they were skipped: sieges, raids and sea battles; battles the player fought or left; battles without losses; a party that left before the end (it takes its count along); battles already under way when the campaign was loaded.
   - **Soldiers only,** in the sizes and in the losses. With heroes, Damage would have to work out each lord by himself, and hardly any battle would ever be complete.
   - One source for a whole battle: Damage's figures if every pair of troops is known, otherwise the fallback for all of it. The pairs are asked for from the battle's start, at most 40 in a tick, those without an answer again later. Parties that join count too.
   - One battle is worked out in a tick (up to about 40 ms); up to 20 wait. It stops at 500 battles, and after a first error, which it logs once.
   - Each loaded campaign has its own watch, with its own count. Nothing carries over, and nothing is saved.
   - **In the decompiled code:** `MapEventStarted` comes after the first parties are in; `OnPartyAddedToMapEventEvent` for later ones; `MapEventEnded` before the sides are cleared. The counts of dead and wounded only grow as men fall, and nothing changes them after the last blow, so they are final by then.
   - **Not in the comparison:** units and their training (the usual for the tier instead), Map's settings (open ground, our own short skirmish), heroes.
   - **Only the game can show:** that the events come in this order and on the main thread, that the contracts library and our bridge load, that the lines reach the log, how long a tick with a comparison takes, how often Damage's figures are complete in time, and whether the numbers read from equipment are sensible.
2. **Field battles** without other modules, passing sieges and ships on.
3. **Damage's rules** through `ITroopBlows`.
4. **Units:** training and shares of losses.
5. **Ground, stages and surprise** with Map.
6. **Strength for AI lords.**
7. **Sieges, raids, sea.**
