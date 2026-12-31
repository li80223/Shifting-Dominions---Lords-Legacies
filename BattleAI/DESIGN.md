# Battle AI: design

Module id `OverhaulBattleAI`, folder `BattleAI/`. Status 2026-12-26, version 0.6.8. **One part acts in the game: careful soldiers in field battles (section 4.10).** Version 0.2.0 ran in two battles on 2026-12-25; 0.3.0 ran in a duel that evening; 0.4.0 to 0.5.0 have been checked offline only. The other rules of section 4 exist as code with offline tests, but nothing in the game calls them.

Claims about the game come from the decompiled v1.5.7 code of `TaleWorlds.MountAndBlade`. "Compiled" means a throwaway test compiled against the real libraries; it was never run. How a single soldier picks a target, finds his way and swings is native code, which we can't read.

## 1. What the user asked for

From `REQUEST.md` items 3, 2.5 and 4.3, and *Added later*:

1. The size of the battle decides: whole blocks in big battles. In small ones, individuals who find their own way, protect each other and charge together, less structured.
2. Behaviour depends on culture, unit type, equipment and skill.
3. Units can be told to charge or to be passive. The battle is thought out **beforehand**; then units act in "captain" mode, by the standards of their culture and training.
4. **Steppe horsemen** are passive and evasive. They attack only units they *believe* are vulnerable.
5. **Cataphracts** are the vanguard, or the hammer to someone's anvil, as the commander's strategy says. Well-trained men are less likely to break out of the plan.
6. The AI sprints for its first charge.
7. Soldiers are careful. Distance is hard to close; once closed, the shorter weapon dominates and long weapons have poor angles.
8. Added later the same day: grappling, which the AI must handle by its skill, and attacks that lock a man in, so that a stab that commits too far can be sidestepped. See section 4.7.
9. Armed grappling (2026-12-24): fighters swing or stab toward the face with the weapon in hand, daggers by the same rule as the rest. Longer weapons are easier to disarm.

Everything else here is our suggestion. The user hasn't decided anything about this module yet; the questions are in sections 9 and 10.

## 2. What the game does today

| Layer | How it works | What it means for us |
|---|---|---|
| **Tactic**, one per side | Every 5 s the side takes the tactic with the highest weight; the current one counts 1.5 times. The best Tactics skill on the side opens more of them, at 20 and 50. | A mod can clear the list and add its own tactic (compiled). It reacts during the battle; there is no plan made beforehand. |
| **Formation** | Eight ordinary ones per side, plus one for the general and one for a bodyguard (from 50 men). Men are sorted by class: foot, archers, horse, horse archers. | A formation has no culture and no training. Tactics split and merge formations by class, so lasting units would be mixed up. |
| **Behaviour**, one per formation | Twice a second the formation takes its best-weighted behaviour: advance, flank, skirmish, charge and about twenty more. The tactic sets the weights. | We can add our own behaviours (compiled). |
| **Captain** | The game gives formations to the heroes present, the strongest first. | Fits "captain" mode, but the captain doesn't change how the formation behaves. |
| **Soldier** | In formation he keeps his place. In a charge he picks his own enemy. Tables say how much he prefers his place, melee or shooting, by distance. | The tables can be changed, a target can be given, and his input can perhaps be corrected (section 4.5). |
| **Morale** | Starts at 35 to 64, plus or minus extras. A fallen man costs up to ten of his side some morale, those within 4 m first; more once the side has lost many. At zero a man flees, alone. | Units don't break as units. A troop's tier softens each shock in a campaign, but not in a custom battle. |

Three details worth knowing:
- The game already sends about five men after a **lone** attacker, when their formation is standing still. That is a working example of men helping each other.
- Horse archers already have two behaviours. Neither asks whether the enemy is vulnerable, and one turns into a plain charge when nearly all its men are horse archers.
- The game's hammer and anvil is one cavalry behaviour, `BehaviorFlank`: it goes round an enemy who is busy with someone else. It has no waiting, no signal and no discipline.

## 3. What we would own, and how we get in

| Ours | How | Patch? |
|---|---|---|
| The tactics of both sides in **field battles** | One tactic of our own, added when the battle starts. `TacticCharge` stays in the list, because the game looks for it once no enemy is left. | No |
| Formation behaviours | Added to each formation. The game's own stay available. | No |
| Which formation a soldier starts in | Set once his side has appeared, as the game does for the general's bodyguard | No |
| `BattleMoraleModel` | Wraps the active model, like Damage does with its four, so campaign perks and War Sails stay | No |
| Targets and preference tables of single soldiers | Public methods on the soldier | No |

- **Never ours:** `AgentStatCalculateModel`, which also holds the AI's skill numbers (Damage); player input, guards, parry, sprint and push (Combat).
- **Shared with Combat:** `AgentComponent.OnAIInputSet`, which can correct a soldier's input. The game passes it to every component, so each module can have its own. It has one on-switch per soldier, so nobody may switch it **off**. We would change only movement; attack, guard, step and grapple stay Combat's.
- **Left to the game:** sieges, sallies, sea battles, hideouts, arenas (question 5).

## 4. First rules

The rules exist as code without the game in `src/Rules` and have tests. Nothing calls them yet.

### 4.1 Scale: who gets the orders

| Level | When | The AI thinks for |
|---|---|---|
| **Men** | The side has fewer than 40 men | Each man and his neighbours |
| **Units** | 40 or more, and up to 8 units | Each unit, as a formation of its own |
| **Wings** | More than 8 units | Units with the same job, sharing a formation |

- **Each side answers for itself.** Twenty raiders fight as individuals, even against an army that fights in units.
- The first limit is a choice. The second is the game's: eight formations. At its default battle size of 400 men on the field, 200 a side in units of 25 just fit.
- Men who haven't arrived yet count too, so reinforcements don't flip the level. A side changes level only when it is 10 men past the limit.

**As individuals** (only below 40 men a side, so the cost stays small; each man thinks about twice a second):
- Everyone has two or three neighbours. If one is attacked from behind, by two men, or is hurt, the nearest free neighbour helps.
- At most three men go for one enemy; the rest look for another or cover.
- They gather first and charge together, when the captain goes or when someone is hit.
- A badly hurt man falls back behind his neighbours.

**As units and wings,** single soldiers keep the game's behaviour, apart from what 4.5 says about lines and big battles.

### 4.2 What a unit is like

Kind (from what most of its men carry) and culture give a **doctrine**: a habit, what it does off the plan, how weak an enemy must look before it attacks by itself, and the jobs it suits.

| Kind | Habit | Jobs, best first | Attacks by itself at |
|---|---|---|---|
| Heavy cavalry (cataphracts) | Charge | Vanguard, hammer, reserve | 0.2 |
| Horse archers | Evade | Harass, guard a flank | 0.6 |
| Light cavalry, Khuzait, Aserai, bandits | Evade | Harass, hammer, guard a flank | 0.5 |
| Light cavalry, others | Hold | Guard a flank, hammer | 0.35 |
| Shield foot | Hold | Line, anvil, reserve | 0.4 |
| Spears without shield | Hold | Anvil, guard a flank, line | 0.4 |
| Shock foot (two-handers) | Charge | Line, reserve | 0.25 |
| Archers | Shoot | Shoot | 0.8 |
| Javelin men | Shoot | Shoot, guard a flank | 0.5 |

**Vulnerable** is a score from 0 to 1: turned away from us 0.25, outnumbered on the spot 0.25, busy with someone else 0.2, loose or scattered 0.15, shaken 0.15. The game already tracks what each of these needs per formation.

**Believes** is taken literally: a unit's estimate is off by an amount that shrinks with training. Raw riders fall for a feigned weakness; the best don't.

**The user's two examples**
- *Steppe horsemen.* They keep out of reach, circle and shoot. When a unit scores 0.6 or more they go in together, for one pass, and are out again before help comes. If something heavy comes at them, they leave. A steady shield wall is never attacked.
- *Cataphracts.* As **vanguard** they form up ahead of the line and charge first, at the enemy's loosest unit rather than his spears; the line follows into the hole. As **hammer** they wait, out of reach and to the side, until the anvil has held the enemy for some seconds or he turns away. Then they strike his side or back, pull out and form up again.

**What a unit does** (`Conduct.cs`, asked about twice a second). In the plan it follows its job, off the plan or without one its habit:
- **Riders strike in passes:** in, a few seconds of contact (light 5, heavy 9), out until 50 m clear, form up (14 s raw, 5 s for the best), and only then again. Light riders strike only if they can be out before help comes.
- **Evading riders** leave when riders come within 60 m or foot within 25 m. From foot, trained ones run on purpose, to be followed.
- **Vanguard** breaks in at loose men and archers, and avoids spears unless they look away. **Hammer** waits aside until an enemy has been held for 6 s or turns away. **Anvil** goes up to the enemy, then stays and never follows.
- **Line** goes when its phase comes; long weapons brace against riders. **Flank guards** strike the weak within 80 m.
- **Archers** shoot, make way for those who come unless they have shields or spears, and join in at weak enemies once their arrows are gone.

**Nobody waits forever.** Found by the simulation (4.9), where riders circled without end:
- Evading riders lose patience when nobody on the field was hurt for 40 s. Over the next 60 s they settle for less and less; then they attack whoever is there and go through with it. Out of arrows, their own clock runs as well.
- A hammer or flank guard whose chance never comes goes by itself after 120 s.
- Archers on foot back away for 20 s at most, then turn and fight.

So the rule "a steady shield wall is never attacked" holds while they have arrows and something happens. See the option in section 10.

**Judging weakness.** A raw unit can be wrong by 0.25. Its luck about one enemy stays the same for the whole battle; otherwise, asking twice a second, it would soon see what it wants. Spears facing them are never prey for riders.

**Shape** follows equipment and training: shields close up under arrows, others spread out; drilled spears or shields make a square when surrounded, raw ones a crowd; trained cataphracts charge in a wedge; raw Battanians charge as a crowd.

### 4.3 The plan

Made while the armies deploy. The commander compares both armies (kinds, numbers, training), the ground and his own side of the battle, and picks one idea:

| Strategy | Asks for | Leans to |
|---|---|---|
| All forward | Nothing. What a commander without Tactics does | Bandits, Battania |
| Vanguard | Heavy cavalry, and a loose enemy or few spears | Vlandia, Empire |
| Hammer and anvil | A steady line and any cavalry fit to be a hammer | Empire |
| Hold and shoot | More missiles than the enemy, or good ground to defend | Sturgia, Nords, Vlandia |
| Harass and draw | Many riders who evade | Khuzait, Aserai |

- Each unit gets a **job** and a **phase** in which it commits itself: approach, fix, strike, pursue.
- A commander's Tactics skill opens strategies at the game's own steps: Vanguard and Hold and shoot at 20, Hammer and anvil and Harass and draw at 50. His own culture's way comes a step earlier.
- Less skill also means a worse estimate: up to 40% wrong at 0, nothing at 200. He always knows his own men.
- He takes the idea that fits both armies and the ground best (`Planning.Fits`), with a bonus for his culture's way and for the plan he already has. An idea he has no men for is out.
- **Roles.** Whoever must wait is chosen for discipline: the best riders are the hammer, one unit in three guards a flank. With four units of foot, a commander from 50 on keeps the steadiest in reserve.
- **No plan waits forever.** Strike comes when the enemy is held, turns away or the anvil wavers, but also when arrows are gone or nothing happens for 45 s (the side that wants the fight) or 120 s (the other). Everyone pursues once 60% of the enemy's units flee.
- The plan changes only for a reason: a wing is gone, the hammer is dead, fresh men arrive. Then the commander picks again, 5 to 25 s later by skill and at most every 45 s, and only units that keep to the plan hear of it.

### 4.4 Captain mode and discipline

Between orders a unit runs itself by its doctrine. The captain is the hero the game put there, or else nobody.

**Discipline** = 0.2 + 0.6 × training, + 0.15 with a captain, + 0.1 for the Empire, − 0.1 for Battania and bandits.

| Temptation | Discipline needed to resist |
|---|---|
| The enemy runs before them | 0.40 |
| They are shot at and can't answer | 0.45 |
| Their target looks helpless | 0.50 |
| Friends beside them run | 0.55 |
| Their captain falls | 0.60 |

- Below it, the unit leaves the plan and does what its kind and culture do: cataphracts charge, steppe riders evade, Empire foot stand, Battanian foot run at the enemy. When it is over, the unit comes back to the plan.
- Tier 1 recruits (discipline 0.29) fall for all of them. Tier 6 men with a captain (0.74) for none.
- It is back in the plan after some calm: 25 s raw, 6 s for the best.
- **Whom a unit hears:** fear first, then a direct order, then the plan, then its own habit.
- Each unit draws a small mood once per battle, so equal units don't all break at the same moment.

### 4.5 Careful soldiers

A soldier respects the reach in front of him. Going in is a decision with a risk. We choose only **where a man wants to stand**: Combat decides what a guard stops, Damage what a long weapon still does up close. We take nothing off a hit.

**Distances,** from middle to middle, with the game's median weapons:

| Weapon | Hurts out to | An enemy is inside it below |
|---|---|---|
| Dagger, 0.54 m | 1.2 m | 0.5 m, so never: bodies touch at about 0.75 m |
| Sword, 1.01 m | 1.7 m | 0.8 m, body to body |
| Longsword, 1.09 m | 1.8 m | 0.85 m |
| Spear, 1.79 m | 2.5 m | 1.3 m |

"Inside" is where Damage's new rule says the weapon hardly bites: closer than 0.6 of its length. A man counts as having the shorter weapon from a difference of 0.2 m.

**What he weighs.** *Caution* is how good an opening he wants, from 0 to 1:

| More careful | | Bolder | |
|---|---|---|---|
| Start | 0.3 | Shield | − 0.15 |
| Per metre he is outreached | + 0.35 | Armour, up to | − 0.2 |
| Hurt, up to | + 0.3 | Each friend beside him, up to 3, but never below 0.25 | − 0.1 |
| Winded | + 0.15 | More skill than the enemy, up to | − 0.2 |
| Each further enemy near him, up to 3 | + 0.1 | Ordered to charge | no change (4.10) |

It never starts below 0.1, so nobody walks straight in without looking.

**The opening** is the best of these:
- The enemy can't answer for a moment: he is locked in a stab that misses, or his guard is on its way to the other side. It counts in full when there is time to get in, and less the farther the man must go. A slow, heavy weapon gives longer openings.
- He is turned away 0.8, busy with a friend 0.6, winded 0.4.

**He commits** when the opening is at least his caution. Then he goes all the way in, and thinks again only when he is inside, is hit, or 1.5 s have passed. Skill decides how well he judges: a raw man can be wrong by 0.3 and walks onto the spear, a master isn't.

**Short weapon.** Looks for a way in: a miss, a friend who keeps the enemy busy, or his side. A skilled man may draw the stab by stepping into reach and out again. Once inside he **stays** there, and follows when the enemy steps back.

**Long weapon.** Stands where only he can hurt, and strikes at anyone who comes nearer. When someone is inside he makes room. But a man walks backwards more slowly than his enemy walks forwards, so he gives up after about two metres. Then he takes the first that works: a neighbour takes the enemy on; he draws a short side arm; he pushes the enemy off (Combat); he fights on badly.

**In a line or block** nobody can choose his own distance. Between ranks there is 0.8 m, in a shield wall nothing, in loose order 2.4 m. So the **unit** decides for all, by the same rules, from its front men's average and the enemy unit's:
- *Hold:* stand and strike what comes within reach.
- *Press:* step forward together until inside. Swords beat spears this way, and only this way.
- *Give ground:* step back together a few metres, for long weapons with the enemy inside. It takes discipline 0.5; less trained units stand and suffer.
- A man in the front rank only leans: at most half a step forward or back. If an enemy gets in among them, the men on both sides of him turn on him.

**In big battles** thinking per man is too expensive, so there are three layers:

| Who | How often | What |
|---|---|---|
| Every unit | Twice a second | Hold, press or give ground |
| At most 60 men on the whole field: those in contact, nearest the player first | About four times a second | The full rules above |
| Everyone else | When the unit's decision changes | One number, the game's *defensiveness* (below) |

60 is a guess, to be measured. In fights of individuals (4.1) every man gets the full rules.

**Why two sides don't stare at each other**
1. Patience: waiting wears caution down to nothing, in 6 s for the side that wants the fight and in 12 s for the other. This holds for every man and weapon (tested).
2. One man going in keeps his enemy busy, which is an opening for the men beside him. So it spreads.
3. Each man's own mood shifts his patience a little, so they don't all go at once.
4. An order to charge brings them to the enemy and leaves the caution as it is (4.10). The plan says who attacks.
5. If two units in contact lose nobody for 20 s, the one that wants the fight presses.
6. Archers go on shooting, and waiting under arrows is a temptation (4.4).

**What the game lets us steer for each soldier**

| Lever | What it does (Code, unless it says guess) | Use |
|---|---|---|
| `Agent.Defensiveness` | A public number the game sets per formation: 0 in a charge, 1 otherwise, one more in a shield wall, circle or square. Higher means he starts attacks less often (0.14, 0.10, 0.05 at full difficulty) and uses his shield more. It reaches Damage's model by itself. The game overwrites it when such orders change. | The cheap layer for everyone. **No contract needed.** It knows nothing of reach |
| `OnAIInputSet` | Shows a soldier's movement, attack and guard input just before the engine uses it, and lets us change it | Hold a man back, step in, step away. Nothing in the code we read uses it, so it may not work |
| Combat AI stats, about 50 | Chances and timings to attack, parry, hold a swing, go on or break off. All follow weapon skill and difficulty; **none knows about reach.** `AiMinimumDistanceToContinueFactor` and `AiMovementDelayFactor` sound right (guess) | Only through Damage, and only if the first two aren't enough |
| Preference tables | How much he prefers his place, melee or shooting, by distance to the enemy | Let individuals leave their place |
| Target | Can be given, or left to him | A neighbour helps; two men on one |
| Unit orders | Move, advance, fall back, line, loose, shield wall | Press, give ground |
| Side arm | Input flags change the weapon | Long weapon with an enemy inside |

**What stays in the engine:** when he swings and at what distance, which side he attacks and guards, his footwork and turning, how bodies push past each other, his path. We can hold him back or move him, but not teach him a feint. So "draws the stab" may look rough or not work at all.

If `OnAIInputSet` fails, the next try is to give a man a place to stand for a moment, as the game does in scripted scenes. It costs more and may look wooden. If that fails too, care exists only per unit and through defensiveness.

### 4.6 Morale

One nerve per unit, 0 to 1 (`Morale.cs`). The unit breaks and rallies as a whole.

- **Start:** 0.55 + 0.3 × training, + 0.05 with a captain. A surprise is taken off once and never breaks a unit by itself.
- **Losses** count most, and more once half the men are gone. Training takes up to 60% off every shock.
- **Shocks:** hit in the back 0.22, commander falls 0.2, captain falls 0.15, hit in the side, charged by heavy riders, or friends breaking within 40 m 0.12, a volley 0.05. An enemy who breaks gives 0.12 back. The same shock within 10 s counts a third.
- **Wear:** melee, being outnumbered, and arrows without an answer cost a little each second. Rest gives some back, never what the dead have cost.
- **States:** shaken below 0.5, wavering below 0.3, broken at 0.15.
- **Rallying:** no enemy within 60 m for 10 s, nerve back at 0.35, at least 30% of the men left. Once; the best trained twice. A captain speeds it up.
- **Fear spreads once per unit that breaks.** One breaking unit doesn't sweep away a fresh army, not even of recruits. A worn army of recruits goes all at once; a trained one holds.

In melee, losing one man in a hundred each second (calculated):

| | Breaks after losing | Hit in the back first |
|---|---|---|
| Tier 1 | 49% | 27% |
| Tier 3 | 61% | 42% |
| Tier 6 | 86% | 70% |

These are late, for lively battles; `NervePerLoss` moves them all. With Damage on, more men are knocked out and fewer killed. Both count the same here.

Not written: how the unit's nerve becomes the game's morale of each man, in `BattleMoraleModel`.

### 4.7 Attacks, mistakes and grapples

**Committing** (`Commitment.cs`). After the release a man is frozen, so he weighs the hit against the miss.
- A stab is worth more than a swing, but a free enemy can step out of it: 15% raw, 65% a master. Less when he is busy or winded, never when he is locked himself or stands between neighbours. So **lines stab, and masters don't stab at each other in the open.**
- Raw men see only part of that chance and overcommit. A miss costs more with enemies near, less with friends.
- Waiting wears the demand down, so in the end everyone attacks.

**Punishing.** After his reaction (0.5 s raw, 0.15 s a master) he strikes if his blow lands in time, or slips inside a longer weapon. With a second enemy near he doesn't chase.

**Taking hold** (`Grapple.cs`). For it: a short weapon, a good chance to throw, armour that blades don't cut, friends beside him, an enemy locked in his attack. Against it: an enemy who may counter, and a long weapon of his own. Never with a second enemy near, in a tight line, mounted, winded, badly hurt, or when someone holds that enemy already.

**In a hold** there is one rule for all weapons, by length. Up close a dagger does all its harm, a sword about a fifth, a spear nothing; and the longer it is, the easier it is wrenched away once a blow is caught.

| Situation | Move |
|---|---|
| Good chance to throw (0.6) | Throw |
| A second enemy comes, or winded | Let go if he took hold, else push off |
| A friend is near, own weapon isn't short | Pull in and hold on |
| Skilled, and the enemy strikes with a much longer weapon | Only parry, to catch it |
| Own weapon does enough for its risk | Strike at the face |
| Otherwise | The shorter weapon stays close, the longer one pushes off |

Combat owns whether a blow is parried and a weapon lost. We copy its figure only so that a soldier knows what he risks.
- **It takes two parries in a row** (Combat's rule, undecided). The first never disarms; the second breaks the hold and can take the weapon. So a blow risks little, and a man who parries for the weapon must keep at it (`ParriesToDisarm`).
- **`IGrapples.IsStriking` is true only while a blow is on its way,** not between the blows of a steady attack. The bridge must remember when it was last true and ask `KeepsStriking` (2 s), or the man would stop parrying after the first.
- *Open:* two parries may be too rare within the 4 s of a hold to be worth waiting for. Then only better men should try (`HoldCatchesFrom`, now 0.4).

**Without a weapon:** side arm; otherwise fight on if held; pick one up within 3 m if no enemy is there first; else go behind friends.

**Beside a pair:** the first free friend strikes, the next cover against enemies who come, at most two strike. In a line nobody leaves his place for it.

**Agreed with Combat, 2026-12-25; not connected, as `IGrapples` isn't published:**
- Battle AI decides when a soldier wants a hold and calls `IGrapples.TryStart`. False means: not now, keep your distance.
- Combat allows one soldier at a time on a man, with a pause after a failed try.
- He only grabs when the enemy has just opened himself or is exhausted, he isn't exhausted himself, and no second enemy is close. Never in a tight line, mounted or badly hurt.
- **To change in `Grapple.cs` first:** today a good enough advantage starts a hold without such an opening.
- **Against 4.10:** a hold keeps him within reach, so it must count as one of the two turns, and getting out after a blow must wait until it ends.

### 4.8 Shooting

`Volleys.cs`. The odds follow the tables in Combat's archery design (section 15 there).

| Question | Rule |
|---|---|
| Is it worth an arrow? | From 0.12 hits per arrow with a full quiver, twice that at the end. Shields facing them stop 70%. Raw units open at 30% of it, far too early. A tier 4 unit opens at a block from about 235 m, at a wall of shields from 65 m |
| Where do they stand? | As far away as a shot is still worth it (`ShootsFrom`). So they come closer as arrows run low |
| Told to hold? | Disciplined units (0.4) do, until the enemy comes within 25 m |
| Volley or at will? | Volleys at a dense target from 30 m on, with discipline 0.45, if there is time to reload. Otherwise at will |
| Slow weapons | Drilled crossbowmen shoot by up to three ranks |
| Last fifth of the arrows | Kept for an enemy who comes |
| Friends in the melee | No shot when more than a tenth of the hits would be friends |
| Friends in between | Only from 50 m, over their heads |

A volley that hits a twentieth of a unit at once shakes it (4.6).

### 4.9 Whole battles on paper

`tests/BattleSim.cs` lets whole units fight on a flat field with all the rules above. How they move and die there is made up, so it shows **stalemates and nonsense, not balance.**

- 216 battles, six armies of 200 men against each other and themselves, tier 3: all end within 25 minutes, 6 to 9 on average per army.
- Twice the men win 20 of 20, tier 5 beats tier 1 in 20 of 20, equals win 10 of 20.
- In ten battles tier 1 units leave the plan 36 times, tier 6 units twice.
- **Suspicious, not solved:** horse archers win against every other army, and knights beat spears 20 of 20. Both may come from the crude field: foot can't catch riders, and nobody gets tired. Check both first in the game.

### 4.10 Careful soldiers in the game (0.6.8)

The user, 2026-12-25: keep the game's block movement and flow, and add engagement logic, so that troops are more cautious and don't cram into each other for no reason. This is section 4.5 for single men, and only that: no plans, morale, volleys, lock-on or grapples.

**Who:** AI soldiers of both sides, in field battles, on foot, with a melee weapon in hand and an enemy within 5 m (watched from 6.5 m on). At most 60 at a time, those nearest the player first. Everyone else is moved by the game.

**What:** the part of a man's step that goes toward or away from his enemy, and how long his steps are. Attack, guard, sideways steps and orders pass through untouched.

| Situation, first match counts | He |
|---|---|
| Enemy rides, runs away or holds a bow | does what the game wants |
| His block moves on or calls him back: 1 m from his place, 2 m in loose order | does what the game wants |
| A friend's back within 1.2 m, right between him and the enemy | stands; 1 m if the friend walks on. He sets off again with 0.5 m more |
| Three friends nearer to this enemy, and he isn't in reach yet | stands |
| He just took a heavy blow | gets out of reach and doesn't press for 5 s |
| He just struck | gets out of reach for up to 1.5 s |
| Out of breath, before a fresher man or with friends at hand | keeps off and catches it, see below |
| Three or more face one enemy, and it isn't his turn | keeps the ring, see below |
| The opening is good enough, or patience is gone | steps in for 3 s, until he struck or is hit. With a quick step he first tries to strike from further out, see below |
| Inside with the shorter weapon | stays there |
| Enemy inside his longer weapon | steps back for up to 1.5 s, then fights on |
| Within reach of a ready enemy | steps out of it, or stands |

- **In a close formation** he is never sent forward or back, only kept from pressing. In loose order and scatter he may be.
- He looks ahead by his own speed, because he thinks only four times a second and could otherwise run a metre too far.
- **Patience:** 12 s, 6 s on the attacking side, and up to a third less for some, so they don't all go at once.

**What two battles showed** (0.2.0 with Combat 0.7.1 and Damage 0.14.0, 2026-12-25, 161 s and 144 s, 16 and 9 men on foot fell, from `care.txt`):

- The engine does ask us about soldiers' steps, and shows them in the man's own frame (0.90 and 0.93 of 1). The work took under 0.01 ms a tick.
- Average distance to the enemy 1.85 and 1.94 m. Closer than 0.8 m behind a friend only 2 and 3% of the time.
- Around a man alone against three or more: 4.8 and 3.8 men facing him, 0.9 and 1.2 of them at him, at most 2 and 4.
- In the first battle 45% of all looks were under an order to charge, where our care is off.
- In 209 hits Combat logged, no two men were closer than 1.11 m, so nobody means to come nearer than 1.2 m now.

**Pace.** The user, 2026-12-26: "a big problem seems to be the general movement. Everyone is moving around at max speed", and "We need to add sprinting, running, and combat walking". The game itself lets formations go at full speed once the enemy is near, and our own steps in and back asked for 90% of a run. *All of this is undecided.*

| Pace | When |
|---|---|
| Combat walk: 60% of a run ahead, 50% aside, 45% back, the same as Combat's for the player | The ring, waiting, coming up within 5 m, closing in, fighting, giving ground |
| Run | After an enemy who draws away; out of the enemy's reach after his own or a heavy blow |
| The game's own | Beyond 5 m, when his block moves on |

- He slows down 0.75 s after the last reason to hurry, over a third of a second, so he doesn't flicker. When a decision ends (enemy gone, new order, Home, end of the battle), he gets his full pace back by himself.
- We shorten the step in the input the engine shows us. **Whether the engine then goes slower is not known;** the report compares the step asked for with the real speed. Home also offers the engine's own walk switch, about 1.8 m/s. We set no speed limit: the game sets that one for formations and Damage for men who are down.
- **Sprint** is the third pace, a burst on top of the run, done by Combat (`ISprint`). Under a charge from 12 m to 3 m before the enemy, with at least 60% breath, until 35%; running away with an enemy within 8 m, from 35% down to 15%. For everyone on foot, not only the sixty who think. Asked again at every look; if Combat says no, he runs.

**Breath and stamina.** The user, 2026-12-26: "we also need AI awareness of its stamina". Combat tells both (`IExhaustion`): breath is the burst, Cap is what is left for the whole battle. Without an answer everyone is fresh. *All numbers are undecided.*

- **Low breath** counts bit by bit from half on, fully at 15%: he wants a better opening.
- **What a blow costs** (Combat 0.14.0), of a full breath: dagger 13%, sword 20%, a spear's stab 22%, two-handed axe 24%, hammer 30%. Half as much again when it meets nothing, double when it is parried, nothing more when it is blocked. The fifth blow in a row and later ones cost more and are slower. Stamina for the battle only pays what the breath didn't cover, so a careful man keeps it. The user: "Burst stamina cost should be quite significant, but only eat overall long term stamina if a swing brings us at (or below) 0." Our own figures, a sword's, sit in one line of `Tuning.cs` and only count while Combat doesn't tell how many good blows are left.
- **One rule for getting it back** (0.4.2, times from 0.4.3): after every burst, and whenever he has no breath for a safe blow, he keeps out of reach at a walk and guards. For 4 s at least, until he has 70% or nearly all that can come back, for 6 s at most. When the enemy only holds up a guard that a rested man breaks in one burst, he waits for that much breath, within the same 6 s. A very good opening ends it early, but not before 2.2 s: only then does Combat count a new row of blows. Who can't afford a single blow goes on defending, but after 12 s he strikes all the same, so two spent men don't stare at each other for ever.
- **Little stamina left:** he wants better openings, waits up to half as long again for one, and has no breath for a sprint in a charge.
- **An enemy out of breath** is an opening.
- On paper five against five last 32 s with stamina and the quick step, 30 s if nobody tires. 1% of blows are struck exhausted, 3% if men don't know their own breath. With 3, 6 or 12 against one it changes next to nothing, because they take turns anyway.

**The quick step.** The user, 2026-12-26: "everyone is getting very close to attack. We need troops to be able to take a quickstep forward when swinging while moving towards someone" and "the AI needs to be aware of this extra distance when making its attack calculations". Combat makes the step (`IStepIn`: its length and where it ends); we count it.

- **Reach is one function** (`Distance.Reach` and `HisReach`): the weapon, or where the step ends plus its length if that is more. Ring, waiting, openings, turns and getting out all use it. Without an answer from Combat there is no step and the old distances hold, except that nobody means to come nearer than 1.2 m.
- **Our assumption:** the enemy's step counts for the safe distance, the player's too. `MindsHisStep` turns that off.
- He goes in as far as his step carries, then creeps on for up to 1 s so that his blow can start from there. If none comes, he goes on in as without the step. A friend in the way means no step.
- **Not known:** whether the engine starts a swing outside weapon reach. That is native code. The report gives the distance at the start of each blow against the man's own reach.
- In metres with a 1 m step, without it in brackets. The two-hander is taken as 1.3 m long:

| Man, enemy | Ring | Waits | Strikes from | Gets out to |
|---|---|---|---|---|
| Sword, sword | 3.2 (2.4) | 2.8 (2.0) | 2.5 (1.7) | 2.6 (1.8) |
| Sword, two-hander | 3.4 (2.7) | 3.0 (2.3) | 2.5 (1.7) | 2.8 (2.1) |
| Sword, spear | 3.8 (3.2) | 3.4 (2.8) | 2.5 (1.7) | 3.2 (2.6) |
| Two-hander, sword | 3.4 (2.7) | 2.7 (2.0) | 2.7 (2.0) | 2.6 (1.8) |
| Two-hander, two-hander | 3.4 (2.7) | 3.0 (2.3) | 2.7 (2.0) | 2.8 (2.1) |
| Two-hander, spear | 3.8 (3.2) | 3.4 (2.8) | 2.7 (2.0) | 3.2 (2.6) |
| Spear, sword | 3.8 (3.2) | 3.1 (2.5) | 3.1 (2.5) | 2.6 (1.8) |
| Spear, two-hander | 3.8 (3.2) | 3.1 (2.5) | 3.1 (2.5) | 2.8 (2.1) |
| Spear, spear | 3.8 (3.2) | 3.4 (2.8) | 3.1 (2.5) | 3.2 (2.6) |

**Bursts** (0.4.0). The user, 2026-12-26: "The AI should be focused on getting a few bursts of attacks which can hammer right through blocks (unless parried) and gets slower as the burst stamina is reduced", and "Lets make the rules universal for now": the same for every unit. This replaces "one blow and out" wherever that is still said. How a burst wears a guard down and how tired swings slow is Combat's (0.11.0). Ours is when a man goes in, how long he stays, and when he gets out. All numbers are guesses, in `Tuning.cs`.

- **How many blows** (0.4.2): 2 or 3 by skill and stamina, never more than are safe: even if the last one is wasted he keeps something for his guard. Against a guard that is only held he goes for as many as break it, up to 4, but only if he has the breath for it; otherwise a try of 2. Never five in a row. Who can only stab doesn't hammer at all.
- **Why he goes in:** a guard only held for 1.5 s is a reason, more so the more worn it is.
- **What ends it early:** a parry, a heavy blow, no breath for another safe blow, a second enemy who goes for him, his own guard nearly broken, or an enemy who gets 0.4 m out of his reach. A miss or a blocked blow takes one blow off it, unless the guard is nearly gone or is only held up: that one he means to wear down.
- **After it** he gets out and recovers by the one rule above. Inside a longer weapon he stays where he is, but guards.
- **One man alone breaks a held guard** (Combat 0.14.0): 3 blows with a sword or an axe on a sword, 1 with a hammer. A dagger would need five, a sword on a shield eight, so they only try. Another man's first blow counts 35%, so the next man no longer hurries in to finish a worn guard.
- **One at a time** (`OneBurstAtATime`, agreed with Combat): the second man threatens from 0.4 m outside his own reach, step included, because the engine swings as soon as someone is in reach. The enemy has 2.5 s to himself between two bursts. When a guard breaks, the man who waits may use it with one blow, as the breaker's next may come too late.
- **We only move him.** The engine decides when he swings. In two battles soldiers in reach struck again after 1.1 to 1.9 s. Whether staying in reach gives several blows in a row is **not proven**; the report counts blows per turn and the time between them. If it doesn't, ask for `IStepAttack`.

On paper, 60 s each, a sword against a sword, with the costs, guard wear and block rates of Combat 0.14.0, and Combat following our hints. Attacks before the arrow are those of 0.4.1 with its old costs:

| Against one man | Attacks a minute, each man | Blows a burst | Rest after it | Guards broken a minute | Breath |
|---|---|---|---|---|---|
| who fights back: 1 | 20 → 17 | 2.1 | 4.3 s | 0 | 66% |
| 3 | 11 → 8 | 1.9 | 4.2 s | 0.2 | 86% |
| 6 | 6 → 4 | 1.8 | 3.8 s | 0.1 | 94% |
| 12 | 3 → 2 | 1.9 | 3.0 s | 0 | 97% |
| who only holds his guard: 1 | 25 → 21 | 2.9 | 4.5 s | 6 | 51% |
| 3 | 14 → 9 | 3.0 | 3.9 s | 9 | 84% |

One man alone at a sword that is only held up breaks it 6 times a minute with a sword or an axe, 13 times with a hammer, never with a dagger. A third man is within reach for less than 2% of the time. Five against five takes about two minutes, nobody strikes five in a row, and hardly anyone comes to zero. That is made up in part: only a battle shows real lengths.

**A reason for every blow** (0.5.0). The user, 2026-12-26: "The goal is to force the AI to make combat intentional instead of random swinging from target to target".

- **Who his opponent is, is asked in one place** (`src/Game/Opponents.cs`): opponent, role and whom he watches. Pairing says so (below), or the game's own target when `Choices.PairsMen` is off.
- **A burst belongs to one opponent.** With another one it ends, and his turn at the old one is free at once. A new burst needs its own reason, and 70% of his breath if he had struck already; else he rests first. Who hadn't struck yet keeps the patience he had, or a man between two enemies would never strike.
- **The attack hint only within reach** of his opponent, the quick step included, and in his turn. On the way in he guards. Threaten (a blow only at an opening) needs reach too. Once within reach, 0.4 m more doesn't take it back, so that a drawn blow isn't broken off by a small step.
- **Without an opponent near** (the game is after someone far away, or nobody) he strikes at nobody. He goes where the game sends him, guard first, and makes room for the nearest enemy. Until 0.4.3 we judged the nearest while the game was after another. After 3 s he may use an opening, so that he isn't beaten without ever answering.
- **Someone else strikes at him:** guard first until that blow is over, whoever his opponent is. His turn goes on after it.
- When the game changes his target while he may attack, he thinks again in the same tick.
- **Not covered:** blows already let go, kicks and shield bashes, riders, and men beyond the 60 nearest the player. The enemies who ride, run or shoot get no hint, as before.
- On paper fights last about as long as before: five against five 132 s (129), each man attacks 10.5 times a minute (11.0); against one man who fights back 3, 6 and 12 attack 7.6, 3.7 and 1.9 times (7.8, 3.9 and 2.0). The simulated engine follows every hint; a real one may not.

**Pairing** (0.5.0). The user, 2026-12-26: "Lets open up pairing as a separate algorithm. Our default should be if someone doesn't have a matched target, they should attempt to help their ally (if their unit positioning allows them)".

- **The rules** are in `src/Rules/Pairing.cs`, their numbers in `PairingTuning.cs`: everyone keeps his opponent until he is down, flees, stays out of reach, or someone else attacks. Who has none takes a free enemy, else helps a friend, one helper for each enemy. His place in the formation limits both: 1 m from it in close order, 2 m in loose order, no limit in a charge.
- **Main** fights by the turns above. **A helper** threatens while the main man stands ready and strikes when he rests, or after 4 s if the main man never goes. **A free man** faces whom he watches, guards, keeps the ring and takes no turn, not even at an opening. Another role against the same enemy doesn't end a burst.
- **Setting targets:** 3 to 4 times a second, for the up to 60 men we think about, with the engine's own switch for choosing (`SetAutomaticTargetSelection`) off. A man is given back at the next pairing, 0.3 s at most, when he flees, rides, shoots, is sent away or is no longer among the 60; at once with Home, an error, or the end of the battle. `Targeting.cs` keeps the books and is tested. **Not proven in a battle:** whether the engine keeps our target. The report counts how often it doesn't, and we set it again.
- A formation that gets another kind of order lets its men choose anew.
- "Enough on him" counts only men who have that enemy as their opponent. Counted by nearness, two ranks of twenty all waited for each other.
- Home shows both in one battle: paired, the game's targets, then the other ways.
- On paper, with the nearest enemy as the target → with pairing: another opponent 16 → 1.5 times a man and minute at five against five, 27 → 2.2 at twenty against twenty; the fights last 132 → 104 s and 198 → 217 s. Against one man alone the attacks hardly change (6 men: 3.7 → 3.5 a minute each) and a third man is never in reach, but the longest pause grows from 3 to 7 to 9 s.

**Timed blocks** (0.6.0; 0.6.1 with the numbers of the finished Combat 0.16.0). The user, 2026-12-26: "Those close quarters rules sound good": no standing guard with a weapon, a block is a short timed move that costs breath, shields may stay up but wear down, very close in blocks mostly fail, and one or two clean hits put a lightly armoured man down. Combat builds that in its 0.16.0. **Combat times and places each block;** we decide where a man stands and whose turn it is. All figures copied from Combat are in one block of `Rules/Tuning.cs`.

- **When it applies:** as soon as Combat offers `IFocus` (contracts 0.3.7), which came with 0.16.0. With an older Combat the old rules for guards and distance stay. If Combat offers it but has short blocks switched off, we don't notice.
- **Whom he fights** goes to Combat with every hint (`IFocus.Set`, 0.6 s, renewed each thought): his opponent, or whom he watches, and he turns to him. Ended at once when he leaves our care, with Home, after an error and at the end. Without `IFocus` the old hint is used.
- **One striker** (`Choices.OneStriker`, on, our suggestion; with every Combat): the second man guards and keeps outside, where Combat doesn't count him as an attacker. He strikes only at a clear opening he reaches in time, such as a failed block or a miss, with one blow, and never as a third man.
- **Hammering only at shields.** Held guards, guard wear and "as many blows as break it" no longer count against a man without a shield. A burst against him is about openings.
- **Defence by distance.** Outside his own turn he steps out of a blow that is coming, if there is room behind him, and keeps the patience he had. Only the shorter weapon stays inside; a dagger goes to 1.2 m and needs less of an opening against a longer weapon. Whoever has the shorter weapon walks straight in (0.6.2): until then he crept for up to 1.3 s where only the enemy reached him. That gives daggers 7 to 9 points at skill 150, swords against spears 2 or 3. The longer weapon makes room from 1.4 m on. Everyone else strikes from 90% of his reach (a sword 1.54 m), where Combat's step ends, and doesn't walk on from there while he strikes.
- **In front of a lone man** (0.6.1, `Choices.KeepsInFront`, on, our suggestion): several men on one who has no friends near stay within 75 degrees of where he looks. Nobody sets off from beside or behind him; whoever stands there goes round to the front, out of reach. Not in close order and not on sides of 40 men or more: there an open flank stays an open flank. Whether the engine carries out the sideways step is not proven.
- **A failed block** (0.6.3): Combat 0.16.2 tells that the man is open for 1.75 s, but in the last 0.75 s he can block again. That part counts as a weaker opening (0.5) and doesn't draw the second man's one blow. We know it from other openings because a blow got through to him less than 0.6 s before and the number is above 1.25 s; a broken guard and a parry stay at 1.1 s or less. If nobody looks at him in that first half second, it counts in full. On paper it hardly changes a fight.
- **A man on the ground** (0.6.4, after the owner's first battle with 0.5.0, where the enemy threw them, swung once from too far out and then rested): his own opponent goes in at once, at a run, and strikes for as long as he lies there, also when shaken or resting, if he has the breath for one blow (30%). A helper adds one blow per fall, or goes first when he is clearly nearer. Never a third; nobody while someone else strikes at him, and the block's place comes first. Everyone else keeps the ring. They strike from where Combat's step to a man lying down ends (0.6.5, Combat 0.16.3: 1.11 m for an axe, 2.12 m for a spear, `Distance.OnGround`), and may begin the blow a step farther out. The 1.4 m below don't count here: the way down gives a swing the room that Damage asks for. The same for both sides and the player. A man who falls loses his own turn. From 0.6.6 Damage's `IFallen` tells how long he lies (Contracts 0.3.10; without it only "he is down"): a man goes only when his blow comes down before the other can answer (`Distance.InTime`, with 0.6 s for getting up, UNDECIDED), gives up on the way when it no longer would, and walks to a helpless one instead of running. A man who is getting up is still a full opening.
- **Who is down** is one function, `IsDown` in `CarefulSoldiers`: Damage's `IInjuries` (also a man who is awake but can't get up), otherwise the name of the game's fall animation, its first half. The seconds left are ready for when the contracts tell them.
- **A swing that has begun goes on** (0.6.7; the owner on 2026-12-27: soldiers and the player play by the same rules, and soldiers must not hold a swing to fake). While a man draws back, his order stays, also when a blow comes at him; only a swing at the wrong man is called off. An order to attack stays for half a second at least (`HintHolds`, UNDECIDED), unless a blow comes before he has begun his own. The log counts swings let go and taken back by the order they began under, how long he drew, and new orders per minute.
- **The initiative after a block** (0.6.7, the owner's wish of 2026-12-27: a good timed block gives the blocker the initiative and ends the other man's combo). Combat says who has it and for how long (`IInitiative`, published from Combat 0.16.5; with an older Combat a parry counts for 0.9 s, `ParryLeads`). Whoever has it strikes at once, whoever's turn it was and tired or not, if his breath allows one blow and he gets there in time; once for each block, never as a third or while someone else strikes at him. With little breath, or beside a friend's turn, it is one blow. Whoever lost it ends his turn, guards and gives ground, and starts nothing while he can't strike. The same for both sides and against the player. In the simulation fights last as long as before; with the initiative after every block the longest row of blocks, each answered by a blow that was blocked in turn, was 5 in 100 duels of masters.
- **How long a swing takes, and how many in a row** (0.6.8): Combat 0.16.5's figures by skill, weapon and breath stand in one block of `Tuning.cs`; `SwingTimes.cs` works them out for each man, for the step in, a man on the ground, the initiative and the length of a turn. In one turn a man means to strike as many blows as he links for free, 2 without skill and one more for each 100, as far as breath and stamina go; one further only when that is sure to break a held guard. **After a miss or a block his turn has two blows at most.** Without that rule longer turns only tired the better man: in the simulation skill 200 won 49% against 80, with it 71%. With the initiative he strikes when his blow lands before the one the other can begin afterwards. `-- skill` shows what makes skill count.
- **Axes, maces, hammers and long weapons** (0.6.4) strike from 1.4 m or more, for nearer they hit with the shaft, and nobody walks on past where Combat's step ends.
- **Grabs stay Combat's** (0.16.2): soldiers whose blows armour stops reach for the man from up to 2.2 m. We never use `IGrapples`; the first use would end that. Our distances leave room for it during a burst, but after the burst he is out of that reach within about half a second, and Combat looks only twice a second.
- **Wounds stay as they were** (a quarter of his health, 5 s). A clean hit takes 45% or more, so anything between 25% and 40% changes nothing. At 60%: no clear difference. Backing off for 2.5 s: a master beats two in 35%, against 42%; for 8 s 20%, because he is hunted while he doesn't answer. (200 fights each, with the model of 0.6.0.)

On paper (`dotnet run --project BattleAI\tests -- table`; 400 fights each, 100 at five and at twenty, 800 for the last rows; light armour, swords, about three clean hits to a kill, made-up movement):

| Fight | First side wins | Seconds | Blows blocked | Blows to a kill |
|---|---|---|---|---|
| Duel, skill 120 each | 51% | 34 | 13% | 11 |
| Duel, 300 each | 50% | 39 | 32% | 12 |
| Duel, 300 against 80 | 89% | 31 | 20% | 10 |
| Dagger against sword, 120 each | 45% | 26 | 14% | 8 |
| Sword against spear, 120 each | 47% | 21 | 25% | 5 |
| 300 against two of 80 | 38% | 44 | 27% | 11 |
| 300 against three | 19% | 51 | 27% | 11 |
| 300 against six | 1% | 53 | 28% | 11 |
| 120 against two, three, six | 10%, 1%, 0% | 31, 35, 36 | 17 to 18% | 9 to 10 |
| Five against five | 56% | 61 | 16% | 9 |
| Twenty against twenty | 58% (chance) | 99 | 23% | 7 |
| 300, two / three / six all round him | 42%, 15%, 2% | 36, 39, 51 | 26 to 30% | 10 to 11 |
| the same, not kept in front | 20%, 10%, 0% | 26, 34, 37 | 29 to 31% | 10 to 11 |

What this says:

- **It fits Combat's own model** (`Combat/tests/FightTests.cs`): 300 against two 38% (Combat 44%), three 19% (20%), dagger against sword 45% (36%), sword against spear 47% (61%).
- **One striker at a time** gives a lone man his chance: when two may strike he wins 19%, 5% and 0%. **Staying in front** doubles it against two when they start all round him; when they come from in front it adds 5 or 6 points, hardly more than chance. Against six neither is enough; good armour gives 43% against three and 8% against six.
- **The spear** won 94% in 0.6.0. That was the model, not our rules: a spear lost no force and no time up close, and blocks failed too far out. Without those two rules the sword wins 31%, with them 46% (skill 150). Our rules let him in: fewer than one in twenty of his attempts break off on the way.
- **Feet during a blow** matter a lot. Men walk on at 1 m/s at most, like in Combat's model. If they stand still, a kill takes 22 blows and 52 s; at 2.4 m/s 6 blows and 23 s. What the engine does isn't measured yet.
- **How fast men back away** matters too. At 1 m/s, Combat's figure, a third of the blows or more meet air; at 2.4 m/s half do, and a master wins 54% against two. That is to be seen in the report of a real battle.
- The fights are longer than Combat's (half of its duels are over in 15 s), because our men rest and wait for their turn.

**Foot soldiers against riders: a plan** (2026-12-26). The rules for cases 1 to 5 are written and tested offline (`src/Rules/Riders.cs`), but nothing in the game uses them yet. The user: "We need more mechanics to dismount cavalry, but it should be pretty difficult." Damage's rule: a blow shakes a rider by its push, shakes add up and halve every 3 s, riding skill and armour weight hold him; a lance or braced spear at a gallop throws anyone; hooks and hands work only on a halted or slow horse. Today a man on foot gets no hint from us about a rider.

1. **Which case it is,** from the horse's speed and direction: *charges* (fast, at him), *passes* (fast, not at him), *halted* (slow for about half a second).
2. **Charges, and he has a spear that braces:** he stands still, faces the horse, spear out, no quick step. The engine lowers the spear itself. A unit under a charge puts these men in front; that belongs to the unit rules (4.3) and needs time before the charge.
3. **Charges, and he has none:** sideways out of the horse's line, never back along it, once, when it is about a second away. In a close line there is no room: he stands behind the spears or takes the blow.
4. **Halted:** up to four men on one rider instead of one striker, because a shake is gone within seconds. Hooks and heavy weapons first, from the side away from his weapon, then the others. They go in together and strike within about 2 s, then out. Nobody goes alone at a heavy rider, except to seize him.
5. **Passes:** nobody runs after him. Who is in reach may strike once.
6. **Riders in turn** shouldn't stop among foot. That is the riders' part and comes later.

*With only men on foot and our turn rules* we can do 1, 3 and 5, and most of 4: a turn needs a "together" (the first man in opens it for 2 s, up to four; when it has closed and places are free, the next man in opens it again), and pairing must allow four on a rider. Case 2 works for a man who already holds the spear and stands. *How often it is seen depends on the troops:* 14 of 178 foot types have a bracing weapon, 6 a spear for throwing riders, 3 a hook.

*Needed from others.* Damage: how shaken a rider is, 0 to 1, and whether a given man's weapon can shake him at this speed, or we count blows blindly. Combat: hints that work against riders (`IFocus` toward a rider: may he swing, does he face the horse?), a step sideways on request, and seizing a rider for soldiers. Contracts: an entry for each. Unknown until tried in a battle: whether the engine keeps a man still and his spear lowered when we ask, and whether he can get out of the way in time.

*Order:* 5 and 3 first (they save lives and need nobody), then 4 with "together", then 2, then seizing. Numbers above are guesses. For the user: may up to four men go at a halted rider at once?

**The slower quick step** (0.4.1, with Combat 0.11.1): 0.25 s of stepping, 0.05 s still, then the blow. So a blow with a step lands about 0.8 s after he decides on it. An enemy who is open for 0.7 to 0.8 s is only worth it for a man who is already in reach, and the man who waits uses a broken guard only from there. On paper that hardly ever happens from where he waits. Turns and the time to get stuck are 0.3 to 0.4 s longer.

**Guard hints** (0.4.2, `IGuardIntent`, contracts 0.3.4). Combat moves a soldier's guard; we tell what he has in mind, renewed at each thought. This is also what keeps the engine from swinging for him outside his turn. **Attack** only in his turn. **Threaten**, a blow only at an opening: while his block moves him (until 0.6.0 also beside a friend's turn and behind a friend). **Defend first**, no blow: while he comes up, waits, gives ground or recovers. Without a hint are only men with nobody near on foot, and the game's own charge. Nobody has to listen.

**A man alone is no line** (0.4.2). The second duel on 2026-12-25 (0.3.0, no charge order) showed 36 attacks a minute, 24 of 33 within 2 s of the last, and not one step back. His formation counts as a close line, and in a line nobody steps back. Now a line needs a friend within 2 m beside him or 2.5 m behind him. Men with a long weapon and no room behind them got no turn of their own, and men inside a longer weapon struck without a pause; both now fight by the same turns.

**What the duel showed** (0.3.0 with Combat 0.10.0, 2026-12-25, 236 s): 84% of the looks under a charge. The ends of his blows were mostly 1.1 to 1.9 s apart, so the game does strike several times in a row at a man in reach, at least in a charge. He began 89 blows, 7% of them more than 0.1 m outside his reach, but he was nearly always in reach. Whether a shorter step makes men slower is still open: 1.0 against 1.1 m/s, body to body. The report now counts speed only from 2 m on.

**Many against one.** The user, 2026-12-25: "I want AI to be focused on staying alive and not endlessly walking forward (making many on one impossible". The rule holds for any enemy, the player included, who is faced by more than two men for himself and each friend near him.

- **Two at a time** go at him. 2.5 s lie between two who set off, 1.2 s when he gives an opening; he always has someone behind him.
- **The others make a ring** 0.7 m outside both men's reach, so spearmen don't strike from it either. When he walks at them they give ground for up to 4 s, and the men behind make room.
- Whoever has struck, was hit, falls or is stuck behind others gives his turn away.
- A formation that walks through a man who is quite alone doesn't drag the ring onto him until its places are 6 m further. A close formation only stops pressing.
- On paper (`tests/CrowdSim.cs`, made-up movement and blows), men within reach of an average lone man, on average, and blows at him per minute:

| Against | The game's way | 0.2.0 | 0.2.1 | 0.2.1, he walks at them | Ordered to charge |
|---|---|---|---|---|---|
| 3 | 2.0, 86 | 0.2, 29 | 0.1, 26 | 1.1, 58 | 1.1, 70 |
| 6 | 4.8, 199 | 0.3, 41 | 0.3, 46 | 1.1, 65 | 2.4, 123 |
| 12 | 9.7, 409 | 0.4, 44 | 0.3, 55 | 1.2, 74 | 2.1, 114 |

- A third man is within reach only while another gets out, at most 0.2% of the time in any of these fights. Giving ground at a walk doesn't let a man who walks or runs at them catch more of them, so nobody runs backwards from him.

(With 0.2.1 men on paper run at 4 m/s and enemies stay 1.1 m apart; before, they went at 2.4 m/s.)

**Wounds.** The user, 2026-12-25: "Taking significant damage should also make AI back off and not put too much pressure (we'll have some unit types that can bypass this as a special trait later, but our goal right now is to have a battle that has some decent flow and length back and forth on a small scale and changing as things get bigger (bigger battles has more focus on unit combat logic".

- **A heavy blow** is a quarter of his full health, also from several hits less than 3 s apart. He gets out of reach and lets chances go by for 5 s. The next man takes his turn. *These numbers are undecided.*
- **Badly hurt** lasts: up to + 0.3 caution, as before.
- **Trait for later:** `Facing.Fearless`, off for everyone, switches both off.
- **Size of the battle:** up to 40 men on his side he steps back as he likes; from 160 on he only stops pressing and keeps his place; between them bit by bit. The ring around a lone man stays. No plan of ours leads the units yet, so in big battles the game's formations do.
- On paper five against five last 23 s instead of 10 s, with much stepping back; the same men as part of an army 15 s, with almost none. With the quick step 30 s, or 38 s if the engine only swings in reach.

**Ordered to charge.** Decided by the user, 2026-12-26 (0.4.1): men who charge fight carefully **in every battle**: "A charge only brings men to the enemy, and they always fight carefully once they're close." This replaces the decision of 2026-12-25 ("Yes a charge should override their caution, but lets leave that part as something that can be changed"). The reason: in a duel on 2026-12-25 the enemy stood under an order to charge for 84% of the time, so the care was off.

- A charge brings men in at a run, and in a sprint from 12 m on. From 5 m on they do as under any other order: they walk, keep their distance, take turns, strike in bursts and back off. The change to a walk goes bit by bit, over about a third of a second.
- Low morale, exhaustion, shock and lost breath no longer "bring caution back" in a charge. They add to a man's caution under every order. Nobody supplies morale or shock yet.
- One setting, `CareInChargeDecided`: always (as decided), only below 40 men on his own side, or never. In a reckless charge `SpacingInCharge` still keeps men off each other's backs.
- **Big battles:** how freely a man steps back still fades from 40 to 160 men on his side; the user wasn't asked about that. On paper a big charge isn't reckless: men still wait for openings, take turns and burst, but they hardly give ground.

On paper, both sides charging:

| | The game's own charge | Reckless, spaced out (until 0.4.0) | Careful (0.4.1) | Gives ground, per man |
|---|---|---|---|---|
| 5 against 5 | 38 s | 46 s | 66 s | 14 times |
| 12 against 12 | 59 s | 88 s | 99 s | 20 times |
| 20 against 20, in an army of 200 | 69 s | 99 s | 101 s | 3 times |

Every one of these fights comes to an end. In paper charges the game's men crowd and get in each other's way, so its times say little about the real game.

**Settings** (`Choices.cs`). In a battle the **Home** key goes from careful, to careful with the engine's own walk switch, to reckless in a charge (the old rule), to off, and back; the screen says which is on:

| Setting | Default | Others |
|---|---|---|
| `CarefulSoldiers`, the master switch | On | Off: the game moves everyone. We still measure |
| `SpacingInCharge`, **our assumption** | On: men in a charge keep off each other's backs | Off: a charge is entirely the game's own |
| `WalksBy`, to compare | A shorter step | The engine's own walk switch |
| `CareInCharge`, decided | Always: a charge changes nothing near the enemy | Never, or only below 40 men on his side |
| `SoldiersLockOn`, **undecided** | Off | Nothing is built for it, so it has no effect |

**How:** `AgentComponent.OnAIInputSet`, which the engine calls with a soldier's input before it uses it. From the code: `Agent` passes it to every component, and it needs `SetHasOnAiInputSetCallback(true)`. We switch that on for a man the first time we want to change his step, and never off, as Combat shares it. A decision ends by itself after 0.6 s.

**Guesses that only the game can settle:** that the engine calls it for soldiers at all; that the input is in the man's own frame, x right and y forward, as for the player; that the engine follows a changed step. The report says so for the first two.

**From Combat,** through `bridge/`: `IReadiness.OpenSeconds` and `IExhaustion`, read at each thought. 1 − Cap is the strength spent for the battle, 1 − Breath the breath he lacks. When Combat has no answer, an enemy counts as open while he strikes at someone else or was just hit, and breath doesn't count. The event `Opened` isn't used: we look four times a second.

**Together with Combat** both change a soldier's input. Combat holds him still while he recovers from his own blow, so Combat must come **after** Battle AI in the launcher; `SubModule.xml` asks for that. The other way round he could step back out of his recovery.

**Report:** `Modules\OverhaulBattleAI\Reports\care.txt`, sums per setting: distance to the enemy, men close behind a friend, what soldiers did and why, men left out by the limit, time per tick.

On paper, two files of six men who meet: moments with someone near the enemy closer than 0.8 m behind a friend fall from 1505 to 305 in a charge, by the spacing alone. The way the game moves them there is made up.

**Beside the manager's Dodge Test** (`tools/DodgeTest`, only the player's own dodge): nothing contradicts. It doesn't touch soldiers or their input. Its dodge of 1.6 m, or 3.2 m for the agile, does most of its way in 0.4 s, so soldiers notice it one or two thoughts later. Both lengths stay within the 4.5 m in which they are careful.

## 5. Sprint and push for AI soldiers

**We say when, Combat does it, Damage applies it.**

- **Built in 0.3.0, simpler:** each man on foot by himself, over the last 12 m of a charge (4.10). The rest of this section is the plan for whole units.
- **Sprint:** Battle AI starts it for a whole unit, once, for the first charge, on foot, about 25 m from the enemy. Later charges only if breath allows.
  - Whole units, because the game holds each man in a charge near his formation's average speed until the enemy is about two seconds' run away. A lone sprinter would be held back; when all are faster, the average rises too.
  - Combat owns the pace and the breath. Damage already multiplies the pace into the stats of whoever Combat names, so it needs no change.
  - The request ends by itself after some seconds, so a forgotten one does no harm.
- **Push:** Battle AI never starts one. A soldier who sprints pushes whoever he runs into, by Combat's own rule ("only soldiers who sprint").
- Without Combat or without Damage nobody sprints, and the charge is the game's.
- Riders don't sprint; their charge is the game's.

## 6. Alone, against enemies and in custom battles

**Alone.** Every contract is optional. Kinds, equipment and tiers are read from the soldiers themselves.

**Where units come from.** For each soldier, in this order:
1. `IUnits.OfAgent`, when Units knows him. Today that is only the player's parties.
2. Otherwise we **work units out**: men of one party and troop type stand together, split evenly into units near their culture's size. Training comes from the tier. The same soldiers always give the same units, and they exist only in this battle.

- Enemies, lords, bandits and all custom battles take the second way, so they fight by the same rules. They have no name or history.
- Tiers give the same training as in Units (0.05 + 0.1 × tier), and the sizes are Units' too: 30, 25, 20, 15. Both are **copied**, since core modules don't reference each other. If Units changes them, change them here.
- When Units tracks AI lords, the first way takes over for them. Nothing here changes.
- In a custom battle the commander's Tactics skill is whatever the game gives. If that is too low for a plan, we use 50, so there is something to see.

**The player's side.** The game leaves formations to the player when they are the general. See question 2.

## 7. Contracts

`IReadiness`, `ICommitment`, `ISprint`, `IGrapples` and `IBattleSettings` are in `Contracts/` since 0.3.0. **We use `IReadiness`, `IExhaustion`, `IStepIn`, `ISprint` `IBursts` (since contracts 0.3.3) `IGuardIntent` (0.3.4) and `IFocus` (0.3.7)** (4.10; with an older library or an older Combat there is no answer, and bursts go by breath and time alone), nothing else yet. `IStepAttack` stays unused until the report shows that soldiers only swing in reach; without them the fallbacks below hold.

For the bridge:
- **`HoldMove` exists twice,** in the contracts and in `Grapple.cs`. Translate by name, never cast by number: the two may drift apart.
- `AttackTimes` too. The contract gives the wind-up and the recovery; ours wants the time from the release until he can answer, so add the length of the swing or stab itself.
- **Take a surprise's morale off once,** by `BattleId`, not again at each stage.

**`IGrapples` also has what we asked for** since commit 6819a4d. Combat doesn't publish it yet; until then:

| Member | Until then |
|---|---|
| `DisarmChance`: the chance to lose his weapon to this enemy once a blow is caught | Our copy of Combat's figure for two equal men |
| `IsStriking`: a blow of his is on its way (see 4.7) | Nobody parries to catch a weapon |
| `IsSeizer`: he is the one who took hold | We remember whom we started; others push off |
| `Disarmed`: who lost his weapon, and to whom | We look at the empty hand |

**Reach needs no contract.** The weapon's length is on the game's item today, and in `IWeaponPhysics` once Gear exists.

| From | What | Until then |
|---|---|---|
| Combat | `IReadiness` | We guess from the stage of the enemy's animation: his swing is under way and we are out of its reach. Guard speed and breath don't count |
| Units | `IUnits` for AI lords' parties, one day | Worked-out units |
| Units | `CaptainId` in `IUnitInfo`, once followers can lead units | The game's captains |
| Damage | `IInjuries`, as it is: helpless men get no orders, hurt men fall back | Everyone counts as fit |
| Damage | Where a weapon stops biting. We copied its 0.6 of the length; it must tell us when that changes | The copy |
| Damage | **Only if needed after the test:** `ISoldierCare`, two multipliers per soldier that its stat model applies to the AI's own numbers, as it does with `ICombatPace`: how readily he attacks, how much distance he keeps | `Defensiveness` |
| Map | `IBattleSettings`: ground, stage, surprise. A surprised side would start without a plan, each unit by its habit (planned) | Open ground, nobody surprised |

**We could offer** later, when someone wants it: which unit left the plan and when. Auto-resolve will want the result of this module, not its code: which strategy beats which, as numbers from many test battles.

## 8. Risks

- **Eight formations** limit how finely units can act. Above 8 units the player's named units share a formation, and may feel less like units.
- **Deployment screen.** It also puts men into formations, and it lives in a library we haven't read. Our sorting could clash with it on the player's side. AI sides don't use it.
- **SandBox** (campaign battles) hasn't been read. It may add tactics or behaviours of its own.
- **Care** may make men dance or stand about, and long weapons may win everything from afar. It depends on Combat's stabs and Damage's rules for long weapons, which are being built now.
- **Care and the player.** Careful enemies wait for the player's mistakes, and several at once may feel unfair or, if all wait, dull. At most three on one man (4.1) limits it.
- **The input hook** may cost too much with many men, or not work at all. Then single soldiers can't be careful about reach.
- **Helpless men.** Damage keeps them in place by limiting their speed. Our orders must skip them, or they may crawl.
- **Speed.** Orders to formations are cheap. Rules per man are not, so they are only for small sides and men in contact.
- **Hard to test.** Whether a plan works shows only in the game, over many battles. The first step below therefore only watches.

## 9. Questions for the user

1. **When do men fight as individuals?** *Suggested:* below 40 men on their own side, whatever the enemy has.
2. **Do your own units follow the plan by themselves?** *Suggested:* yes. You pick the strategy before the battle. A direct order to a unit beats the plan until you hand the unit back.
3. **Can your own units break out against your wishes?** *Suggested:* they can leave the *plan*, with a message, but always obey a direct order unless they are fleeing.
4. **Do enemies think as well as you?** *Suggested:* a commander's Tactics skill decides which strategies he knows and how well he judges you. No cheating with hidden knowledge.
5. **Which battles first?** *Suggested:* field battles only. Sieges, sea battles and hideouts keep the game's AI until this works.

Later, when step 6 starts: may we read the library with the deployment screen, `TaleWorlds.MountAndBlade.ViewModelCollection`? *Suggested:* not needed now.

## 10. Options

Undecided. "Built" means tested code in `src/Rules` that nothing in the game calls yet; the first five have a switch in `Choices.cs`, set to the recommendation. "Planned" has no code.

### Can your units break out of a direct order? (built, `DirectOrdersHold`)
- **Never, unless they flee.** Raw units can still leave the *plan*. You always have a way to call them back.
- **Yes, raw ones can.** Recruits chase a fleeing enemy although you told them to stand. Training matters more, but it can feel like broken controls.
- **Recommended:** never. **Depends on it:** the player's side (section 11, step 6).

### Does culture teach strategy? (built, `CultureTeaches`)
- **Yes, one step of Tactics earlier.** A Khuzait lord harasses at 20 instead of 50, a Vlandian one holds and shoots at 0. Cultures differ from the first day.
- **No.** Every poor commander just sends all forward, so early battles look alike.
- **Recommended:** yes. **Depends on it:** AI lords with low Tactics, and the player's own choice at low skill.

### May archers shoot into a melee? (built, `Ruthless`)
- **Only when at most a tenth of the hits would strike friends.** In practice masters at short range, and at enemies who aren't engaged. Arrows are for before the clash and for the flanks.
- **Ruthless, up to 35%.** Archers keep working all battle, at a price in your own men. It could later belong to some lords' character instead of a global switch.
- **Recommended:** the tenth. **Depends on it:** whether the game lets arrows hurt friends (its own setting), and how useful archers stay late in a battle.

### Can broken units come back? (built, `Rallying`)
- **Yes:** once, the best trained twice, if left alone for 10 s and at least 30% of them stand. Pursuit gets a purpose, battles last longer.
- **No.** Shorter and more final. A broken unit can be ignored.
- **Recommended:** yes. **Depends on it:** morale numbers, battle length, and what Aftermath counts as fled.

### Who strikes in a hold? (built, `HoldAttacks`)
- **Only men whose weapon does enough up close.** Swords and shorter strike at the face; a man with a spear pushes off instead of risking it.
- **Everyone, always.** Simpler, and more weapons lie on the ground.
- **Recommended:** the first. **Depends on it:** when a weapon is lost, which Combat owns. Its suggestion is the parry that breaks the hold.

### How does a unit break: together or man by man? (together is built)
- **Together.** Losses, blows in the back and fleeing friends count for the unit, and it runs as one. A hammer is worth waiting for, and there is something to rally.
- **Man by man, as the game does.** Units melt away. No work, no surprises.
- **A mix (planned):** each man follows the unit, but the bravest tenth stay a little longer.
- **Recommended:** together first, the mix if it looks stiff. **Depends on it:** `BattleMoraleModel`, which is ours.

### How well do enemies judge you? (skill is built)
- **By the commander's Tactics.** Without skill he can be 40% wrong about your army, from 200 on he sees it as it is. He never gets hidden knowledge.
- **By the game's difficulty setting (planned).** Easier to balance, but a famous general plays no better than a fool.
- **Recommended:** Tactics. **Depends on it:** which plans enemies pick.

### Do steppe riders run away on purpose? (built, from training 0.45, about tier 4)
- **Yes.** Undisciplined units follow and are cut off.
- **Only as a plan of their commander (planned),** so that it happens in Harass and draw alone.
- **Recommended:** yes. **Depends on it:** discipline of the player's units; it is the main way to lose by chasing.

### What do steppe riders do when their arrows are gone and the enemy stands firm? (attacking is built)
- **Attack in the end,** after about 100 s. Every battle is decided on the field, but it breaks their nature: they ride into a steady wall.
- **Leave the field (planned).** Truer to the user's words, and an army that can't be caught. Needs a retreat that the campaign understands; the player may find it dull.
- **Recommended:** attack for now, leaving once the campaign side is clear. **Depends on it:** Aftermath and Auto-resolve, which would have to know a side that left unbeaten.

### Do men in a charge keep off each other? (built, `SpacingInCharge`)
Settled: a charge leaves their caution as it is (4.10), so they keep off each other anyway. The switch only matters in a reckless charge.
- **Yes.** They don't press into a friend's back, and three on one enemy are enough. The charge keeps its force, without the crush.
- **No.** The game's own charge, crowding included. Since the AI charges in most battles, one would hardly see the spacing at all.
- **Recommended:** yes. **Depends on it:** how deadly Combat and Damage make the first clash.

### Do soldiers fight by your lock-on rules? (planned, `SoldiersLockOn`)
- **No.** They keep the game's own attacks and guards; care only moves their feet.
- **Yes:** always guarding, timed sweeps, committed attacks. Fairer, but dearer, and Combat owns most of it.
- **Recommended:** no, until your own lock-on feels right. **Depends on it:** Combat.

### When do men fight as individuals? (built)
- **Below 40 on their own side.** Bandit fights feel personal, armies stay orderly.
- **Below 40 on both sides together.** Fewer special cases; your twenty men would stand in a block against an army.
- **Recommended:** own side. **Depends on it:** the cost of thinking per man.

## 11. Build order

Each step can be tried in a custom battle, behind its own switch.

| Step | What | What to look for |
|---|---|---|
| 1 | **Watch only:** work out units, kinds and doctrines; log them, and the plan we would have made | Does the log match what is on the field? |
| 2 | AI sides: one formation per unit, with the game's behaviours | Units stay together; no stuck formations |
| 3 | Steppe horsemen: evade, judge, strike, get out | They leave a shield wall alone and punish an exposed unit |
| 4 | Plans for AI sides: vanguard, hammer and anvil | The hammer waits, then hits the back |
| 5 | Discipline and morale by unit | Recruits run after a feint, veterans don't |
| 6 | The player's side: choose the strategy, captain mode, direct orders | It feels like commanding |
| 7 | Small fights: neighbours help, charge together | Ten against ten looks like a fight, not a queue |
| 8a | Care: test `OnAIInputSet` with one man against the player. Can come at any time, as it decides whether 8b is possible | He stops at the edge of your reach |
| 8b | Care for individuals. Needs Combat's stabs and Damage's long weapons in the game first | Closing in takes a moment; daggers win once inside; nobody stares |
| 8c | Care for lines: hold, press, give ground; then the limit of 60 men | Swords suffer until they press; the frame rate holds |
| 9 | Sprint at the first charge, with Combat and Damage | A whole unit speeds up together |

Steps 7, 8a and 8b can come before 3 if the user wants small early fights first.

## 12. Code

| File | Role | Game types? |
|---|---|---|
| `src/Rules/Tuning.cs` | Tuning numbers | No |
| `src/Rules/Scale.cs` | Men, units or wings | No |
| `src/Rules/BattleUnit.cs` | A soldier, a unit, kinds, working units out | No |
| `src/Rules/Doctrine.cs` | Cultures, doctrines, vulnerability | No |
| `src/Rules/Plan.cs` | Strategies, jobs, phases, orders; discipline and temptations | No |
| `src/Rules/Conduct.cs` | How a unit runs itself: shapes, riders' passes, jobs, habits | No |
| `src/Rules/Commander.cs` | Picking a strategy, roles, phases, new plans, leaving the plan, whom a unit hears | No |
| `src/Rules/Morale.cs` | A unit's nerve: shocks, breaking, rallying | No |
| `src/Rules/Volleys.cs` | Odds of a shot; hold, volley or at will | No |
| `src/Rules/Commitment.cs` | Committing to an attack, punishing a miss | No |
| `src/Rules/Grapple.cs` | Taking hold, moves in a hold, men beside a pair, without a weapon | No |
| `src/Rules/Choices.cs` | Switches for undecided questions (section 10) | No |
| `src/Rules/Num.cs` | Repeatable luck, small sums | No |
| `src/Rules/Distance.cs` | Careful soldiers: risk, opening, where to stand; the same for a line | No |
| `src/Rules/Burst.cs` | How many blows in a turn, what ends it, the break after it | No |
| `src/Rules/Turns.cs` | Who faces one enemy, and whose turn it is | No |
| `src/Rules/Engagement.cs` | One careful man among his friends; his step; who gets to think | No |
| `src/Game/SubModule.cs` | Entry point: adds the careful soldiers to each battle | Yes |
| `src/Game/CarefulSoldiers.cs` | Finds the men near an enemy, describes them to the rules; the Home key | Yes |
| `src/Game/Feet.cs` | Changes one soldier's step | Yes |
| `src/Game/CareLog.cs` | The report | Yes |
| `src/Game/Combat.cs`, `ContractsLink.cs`, `bridge/` | What Combat knows about a man, if it is there | Yes |
| `tests/` | Offline tests | No |

Not written: how neighbours help each other in small fights (4.1), getting an enemy out from inside a long weapon by side arm or push, the limit of 60 men, wings sharing a formation, each man's share in his unit's nerve, a surprised side, and everything that touches the game.
