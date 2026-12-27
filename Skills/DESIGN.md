# Skills: design

Module `OverhaulSkills`, for Bannerlord v1.5.7 with or without War Sails v1.3.7.

**State:** v0.3.1, not installed (0.2.0, commit a90ef6a, is, and ran cleanly in two custom battles on 2026-12-25). 0.3.1 only adds to the battle reports. New in 0.3.0: soldiers matched to our combat, section 4. Steps 1 and 2 of section 14 are built and checked offline: the converted list, and blades, blunt and spears **in custom battles only**. In a campaign the module does nothing yet. The rules for branches, perks and knacks are complete as tested code that nothing in the game uses (sections 6 to 10). **Nothing is installed and nothing has been run in the game.** Step 3 waits for the user.

"Checked" means read in the approved decompiled code or the game's data files. "Tried" means done with the real game library, outside the game. "Guess" means nobody has seen it. Everything not marked as the user's is our suggestion.

## 1. What the user asked for

From `REQUEST.md`, last entry, and what was agreed since (2026-12-23):

- The weapon skills become **spears, blades, blunt, bow, crossbow and thrown**.
- **Athletics** focuses on **strength or agility**.
- **Riding** focuses on **shock** (forward speed, lance, less loss of control over melee weapons) or **scout** (bow, crossbow, a nimbler horse).

**Settled by the user** (2026-12-23, passed on by the manager; the full text is `RULES.md` §6):

- **Axes count as Blunt.** They still cut: the skill doesn't change the kind of damage.
- **Bladed polearms count as Spears.**
- **Strength:** throws, pushes, heavy armour, heavy bows. **Agility:** quick steps, sprint, faster guard, breath returns sooner.
- **Shock:** forward speed, lance, less loss of control with melee weapons. **Scout:** a nimbler horse, steadier bow and crossbow.
- **Soldiers' and heroes' skills are converted,** and that needs a **new campaign**. How the conversion works in detail (sections 4 and 5) is ours.

## 2. What the game does today

| Fact | What it means for us |
|---|---|
| One function gives a weapon its skill, by weapon class (checked). A patch there also reaches `RelevantSkill`, which nearly all other code uses (**tried**) | One patch moves every weapon, crafted ones and those of other mods too |
| Skills are fixed objects with a public method to give them a new name, text and attributes. So are perks and skill effects (checked) | Names, texts and sizes can be changed at game start **without patches** |
| All three melee skills belong to Vigor (checked) | Learning speed doesn't change |
| Soldiers' skills are read from the game's files at every start and load, and never saved (checked) | Converting them in memory leaves no trace in a save |
| Heroes' skills, focus, experience and perks are saved under the game's own ids (checked) | We must keep those ids |
| Every hero gets his first skills from one game model, `HeroCreationModel` (checked) | One place to convert heroes, before their level, focus and perks are worked out |

**Not read:** SandBox, which holds the campaign's own battle models. It surely names the three melee skills in its perk rules. With the patch, "two-handed" there simply means "blunt", which is what we want; but we can't prove that every case fits.

## 3. The weapon list

The whole list is one table, in [WeaponSkills.cs](src/Rules/WeaponSkills.cs). Changing an entry changes everything.

| Skill | Lives in the game's | Weapons | Moves |
|---|---|---|---|
| **Blades** | One Handed | Daggers, swords, greatswords | Greatswords come in |
| **Blunt** | Two Handed | Maces, hammers, axes, with one hand or two | One-handed maces and axes come in |
| **Spears** | Polearm | Spears, lances, pikes, bladed polearms | Nothing |
| **Bow, Crossbow, Thrown** | Bow, Crossbow, Throwing | As today | Nothing |

- **Only three of the game's 30 weapon classes move.** The patch answers for those and lets the game answer for the rest.
- **Bladed polearms** couldn't be told apart in that function anyway: the game has no class for them.
- **A weapon with several uses** counts by the use in hand. A bastard sword is blades either way. A javelin used as a spear counts as spears, a throwing axe in the hand as blunt. Lying in a shop or a baggage train, an item belongs to the skill of its first use: javelins and throwing axes are thrown.
- **Two weapons:** the main hand counts, the other one only when the main hand is empty.

**Shields have no skill of their own.** The weapon in the other hand counts. Where the game sees only the shield (a power estimate, an item screen) it stays with One Handed, now Blades.

### Does everything go through that function?

All places in the approved code that ask for a weapon's skill do (checked). Four need care:

| Place | Trouble | Answer |
|---|---|---|
| `AgentStatCalculateModel.GetMeleeSkill`, for how well the AI guards | With a shield, it reads One Handed for any weapon of the Two Handed slot. A mace man with a shield would guard by his **blades** skill | Soldiers: our conversion leaves that number right. Heroes need a small second patch (section 9) |
| The War Sails damage model, on land too: which swings go on through a body | It asks for the Two Handed skill. One-handed maces and axes would start to pass through men, greatswords would stop. **Campaign only:** in custom battles the game's own model works, which goes by weapon class (checked), so step 2 isn't touched. It has to be settled before step 3 | Damage owns that method and should decide by the weapon's class. The game's own rule: great axes and great maces only |
| War Sails: The Corsair's Edge, more damage with One Handed weapons in sea battles | Greatswords gain it, maces and axes lose it | Accept. Its text needs a new wording |
| The custom battle's damage per skill | The sizes for one-handed and two-handed differ slightly (45% and 48% at 300) | Nothing to do; `RULES.md` suggests dropping both |

Tournaments, quests, the marriage and children's rules look at the best of the three skills or name one by its own text (checked). They keep working.

## 4. Soldiers

**The trap:** a soldier's mace would look for its skill in the wrong slot. In the game's files 210 of 393 fighting types have one-handed and two-handed skills 40 or more points apart. (393 counts soldiers, mercenaries, bandits and caravan guards, War Sails included; `RULES.md` counted 219 soldiers.) **94 of them would lose 40 points or more** with a weapon they carry.

**The rule:** a slot changes only when he carries a weapon that used to belong to another slot. It then takes the best of his old skills for what he carries of that kind.

| Soldier | One / two-handed | Carries | Blades / blunt |
|---|---|---|---|
| Aserai footman | 70 / 20 | Mace, shield, spear | 70 / **70** |
| Battanian fian champion | 90 / 220 | Greatsword, sword, bow | **220** / 220 |
| Vlandian banner knight | 220 / 60 | Lance, sword, mace, shield | 220 / **220** |
| Imperial cataphract | 200 / 60 | Lance, sword, shield | 200 / 60 |

- **Nobody gets worse** with anything he carries. This is tested on 20,000 made-up soldiers and on every real one. 171 of the 393 change.
- **Eleven gain** 40 or more with one of their weapons, mostly Battanians whose greatsword skill now counts for their sword too.
- A number for a weapon he doesn't carry stays the game's. It no longer means much, for example 220 blunt for the fian.
- The new numbers belong to the troop type, so the encyclopedia, tournaments and simulated battles all see the same.

**How (built for custom battles):** after all characters are loaded (`OnGameInitializationFinished`), in campaigns and custom battles, each fighter who isn't a hero gets his own copy of his skills. Several types share one skill sheet in the game, so changing the sheet itself would hit others. Everything is worked out before anyone is changed, so a mistake leaves the game as it was.

### Matched to our combat (0.3.0, custom battles only)

The user asked on 2026-12-25 to change unit stats and skills to match our combat system. **The rule and every number are our suggestion.** `Matching.cs` has the rule, one table in `Tuning.cs` the numbers, `Tuning.Soldiers` the switch: `Converted` is 0.2.0, `Matched` the default.

**What our modules read:** weapon skill (Combat, Damage, Battle AI, Gear's bows), athletics (Combat's breath and pushes, Damage's toughness, the game's running), riding (Combat's aim in the saddle, the game's handling), armour weight and athletics (strength, for Gear's draw). Rank is only read through Battle AI's training. Nobody reads a health of a soldier's own.

**What didn't fit:** the main weapon already rises with every promotion in custom battles. The trouble is beside it: veterans with a spare at recruit level, a few men far above or below their rank, 32 of 304 types in more armour than their athletics suits, and archers without any strength.

1. **A band per rank** for the main weapon: 15-30, 20-40, 45-65, 70-100, 105-140, 150-190, 210-260 for ranks 0 to 6 (the game's tiers). The main weapon is his bow, crossbow or, for a rider who throws as well as he fights, javelins; else his best weapon.
2. **A share of that band per job** for his other weapons, athletics and riding: `Tuning.Jobs`. Jobs come from the gear: line, two-handed, archer, crossbow, shock, scout.
3. **Inside the band he keeps his number.** Outside he keeps a quarter of what lies beyond the edge. So the elite lines stay special, and a man a rank higher is never worse.
4. Athletics is at least 4 points per kg of armour on foot, 2.5 in the saddle.
5. Strength is at least a quarter of athletics for the line and half for archers and two-handed men, whatever they wear.

**What is lost:** the rule "nobody gets worse" of the conversion. 126 of 304 types lose something, 18 of them with their main weapon; most lose a little of an archer's side weapon. Skills for weapons he doesn't carry don't change. Heroes are only converted.

**A custom battle isn't a campaign.** It has 304 of the 393 types, and militia with about half the skill: the game has two skill sets of the same name. So there are two lists, and the same rule would do more in a campaign.

**Asked of others:** *Gear:* bows too heavy for their archers even now, with the skill that would draw them fully: Battanian Militia Archer (47 kg, has 44, needs 129), Aserai Militia Archer (44 kg, 44, 114), Aserai Veteran Sailor (60 kg, 104, 202), Arboreal (52 kg, 104, 157). A lighter bow is better than a skill far above their rank. The Imperial Veteran Infantryman wears 37 kg, more than the Legionary he becomes; that lifts his athletics above the Legionary's.

**Heroes in custom battles** follow the rule of section 5. It changes none of the 24 commanders of the game: their skills are level.

## 5. Heroes and campaigns

**Heroes can change weapons,** so the same training mustn't count twice. What a hero carries is converted like a soldier's. If only one of blades and blunt is in his hands, the other gets the number that is left over.

- A lord with 120 / 200 and a greatsword gets blades 200, blunt 120. A lord with 200 / 50 and a mace gets blunt 200, blades 50.
- Of 563 lords in the files, 58 change. 40 of those carry both kinds and gain something in all.
- **When:** as he is made, by wrapping `HeroCreationModel`. Level, focus and perks follow by themselves. Companions, rebels and heroes who arrive later take the same road; grown children inherit from parents who are already converted.

**Character creation** needs nothing new. Each answer names a skill by its object, so it will say Blades, Blunt or Spears. A few stories speak of two-handed swords and give what is now Blunt; those texts can follow later.

**Saves**

| Case | What happens |
|---|---|
| New campaign | The new list, and a small mark in the save |
| Old save without the mark | The module stays off for that campaign and says so. **We never convert an old save** |
| Module removed | The save stays valid. Everything goes back to the game's names and rules at once. Soldiers are as they were. A hero's blades number becomes one-handed, his blunt two-handed, so one who fought with a mace or greatsword is weaker with it until he learns again |
| Removed, saved, and added again | The mark is probably gone, so the module stays off (guess: nobody has seen what the game keeps) |

We add no skills, no perks and no types of our own to a save; the mark is one plain number.

## 6. The branches

**A number from 0 to 1 for each: strength, agility, shock, scout.** The two of one skill never exceed 1 together.

- **Heroes** go one step per perk of that branch. Athletics has seven such pairs, Riding four. Mixing is allowed, pair by pair.
- **The last perk** (skill 275) adds one step to the branch with more picks. When both are level, each gets half.
- **Soldiers** have no perks. Their skill says how far, their gear says which way. At Athletics 150 a soldier in plate and a hero who took every strength perk both stand at 0.50.

| Soldier's gear | Branch |
|---|---|
| Armour and helmet up to 5 kg | All agility |
| 22 kg and more | All strength; between them some of each |
| Horse, no missile weapon | All shock |
| Horse, bow or crossbow | All scout; three quarters if he also has a spear or lance |
| Horse, javelins or throwing axes | Half and half; less scout with a spear |

Over the real soldiers that gives 176 mostly agile, 100 mixed and 117 mostly strong; of 100 riders, 70 shock and 29 scout. Some doubtful ones: many Battanians and fians carry over 20 kg in the game's data and count as strong.

**What a branch does** is applied by the module that owns the effect (section 10). As a yardstick: a full branch should be worth about as much as 100 points of the skill.

**Suggested sizes, for a full branch** (undecided, all in `Tuning.cs`). Half a branch gives half.

| Strength | | Agility | |
|---|---|---|---|
| Guard strength | +10% | Guard speed | +10% |
| Pushes | +20% | Recovery after an attack | 15% shorter |
| Holds and throws | +20% | Sprint speed | +6% |
| Breath lost to heavy armour | -30% | Quick step reach | +10% |
| How heavy a bow he can draw | +20% | Breath coming back | +15% |
| Force of thrown weapons | +10% | Breaking free | +20% |

| Shock | | Scout | |
|---|---|---|---|
| Horse's top speed | +8% | Manoeuvre | +12% |
| Charge | +25% | Lost aim in the saddle, bow and crossbow | halved |
| Lost control in the saddle, melee | halved | Lost reload speed in the saddle | halved |

Javelins belong to neither riding branch, so either helps them (question 10).

## 7. The perks of Athletics and Riding

Skill needed is 25 per tier. Each perk has two effects, mostly one for the hero and one for his troops or town. **The second one always stays,** except once, at Mighty Blow.

**+1** = one step in that branch.

### Athletics

| Tier | Strength, or first of the pair | Agility, or second of the pair |
|---|---|---|
| 1 | **Well Built:** 5 health. *Stays, +1 strength* | **Morning Exercise:** 3% faster on foot. *Stays, +1 agility* |
| 2 | **Form Fitting Armor:** armour weighs 15% less. *Stays, +1* | **Fury:** 10% better weapon handling. *Goes, +1: the branch gives a faster guard* |
| 3 | Imposing Stature: persuasion, party size. *No branch, stays* | Stamina: smithing stamina, prisoners. *No branch, stays* |
| 4 | **Powerful:** 4% melee damage. *Goes, +1: the branch gives harder pushes and throws* | **Sprint:** 5% faster without shield and bow. *Stays, +1* |
| 5 | **Braced:** 40% less harm from horses. *Stays, +1* | **Surging Blow:** 30% more damage from speed. *Goes, +1: the branch gives a faster recovery* |
| 6 | Walk It Off: healing on the march. *No branch, stays* | A Good Day's Rest: healing in towns. *No branch, stays* |
| 7 | Durable: 1 Endurance. *No branch, stays* | Energetic: overloaded party. *No branch, stays* |
| 8 | **Strong:** 1 Vigor. *Stays, +1* | **Steady:** 1 Control. *Stays, +1* |
| 9 | **Strong Arms:** 5% damage with thrown weapons. *Goes, +1: the branch throws harder* | **Strong Legs:** falls and kicks. *Stays, +1* |
| 10 | **Ignore Pain:** 10% armour on foot. *Stays, +1* | **Spartan:** half as easily staggered. *Stays, +1* |
| 11 | **Mighty Blow:** a blocked blow stuns longer; 1 health per point above 250. *The stun stays, the health goes, +1 for the leading branch* | |

- **Strong Arms** was to stay at first. But strength will throw harder, so a hero would get it twice. **Its bonus goes in the same step in which Damage claims harder throws** (`ThrownPower`), and not before; until then throwers would only get weaker. Today Damage reads no strength, so nothing counts twice.
- **Strong** still counts a little twice: its point of Vigor also helps in Combat's throw. **Vigor leaves that throw in the same step in which Combat claims the force of holds from strength** (`HoldForce`), and not before (`Effects.VigorInThrow`; section 13, question 12).
- Strong, Steady and Durable write an attribute point into the save. Leave them alone.
- Mighty Blow would give 50 extra health at skill 300. `RULES.md` keeps health near 100.

### Riding

| Tier | Shock, or first of the pair | Scout, or second of the pair |
|---|---|---|
| 1 | **Full Speed:** 20% charge damage. *Goes, +1* | **Nimble Steed:** 10% manoeuvre. *Goes, +1* |
| 2 | Well Strapped: fewer dead horses. *No branch, stays* | Veterinary: 20% horse health. *No branch, stays* |
| 3 | Nomadic Traditions: party speed. *No branch, stays* | Deeper Sacks: pack animals. *No branch, stays* |
| 4 | **Sweeping Wind:** 5% top speed. *Goes, +1* | **Sagittarius:** 15% less spread in the saddle. *Goes, +1* |
| 5 | Relief Force: morale when joining a battle. *Alone, stays* | |
| 6 | **Mounted Warrior:** 5% mounted melee damage. *Goes, +1: the branch gives control over melee weapons* | **Horse Archer:** 10% mounted missile damage. *Goes, +1: the branch gives a steadier aim and faster reload* |
| 7 | Shepherd: herds. *No branch, stays* | Breeder: herds. *No branch, stays* |
| 8 | **Thunderous Charge:** morale shock of mounted melee kills. *Stays, +1* | **Annoying Buzz:** the same with missiles. *Stays, +1* |
| 9 | Mounted Patrols: prisoners. *No branch, stays* | Cavalry Tactics: recruits, wages. *No branch, stays* |
| 10 | Dauntless Steed: not staggered in the saddle. *No branch, stays* | Tough Steed: 20% horse armour. *No branch, stays* |
| 11 | **The Way of the Saddle:** charge damage and manoeuvre above 250. *Goes, +1 for the leading branch* | |

Where an effect goes, the branch gives the same kind of thing to everyone, soldiers too. Otherwise a hero would get it twice.

**Riding has to matter longer.** Today the weapon penalties in the saddle (20% damage, 30% speed) are gone at riding 100, so there is nothing left for a branch to take away. *Suggested, for Damage:* they fade until 200, and a full branch takes off half of what is left for its own weapons, a saddle knack another quarter.

| Swing speed in the saddle, by riding | 0 | 50 | 100 | 150 | 200 |
|---|---|---|---|---|---|
| The game | 70% | 85% | 100% | 100% | 100% |
| Ours, no branch | 70% | 78% | 85% | 93% | 100% |
| Ours, full shock | 85% | 89% | 93% | 96% | 100% |

**The game's second penalty, on damage, goes** (question 9): a swing at 70% speed has only half the energy already.

## 8. The melee perks

The three skills have 60 perks. **15 only add weapon damage,** and the three at the top do so with their second half. Nine more add damage against shields, horses or armour, or with a shield bash. Those stay, because these cases still follow the game's own rules or are already read as something else.

Instead of damage a perk gives a **knack**: he has it or he doesn't, and only with a weapon of that skill in hand. The module that owns the effect decides how much it is worth.

| Skill, tier | Perk now | Knack instead | Owner | Suggested size |
|---|---|---|---|---|
| Blades 2 | To Be Blunt: one-handed axes and maces, which aren't blades any more | **Edge:** cuts land at a better angle | Damage | A quarter less lost |
| Blades 3 | Cavalry: mounted | **Saddle:** keeps more control on a horse | Damage | A quarter less lost |
| Blades 4 | Duelist: without a shield | **Parry:** wider window, without a shield | Combat | + 0.03 s |
| Blades 9 | Deadly Purpose | **Gaps:** finds them more often | Damage | A fifth more |
| Blades 11 | Way of the Sword, second half | **Sweep:** wider window against stabs | Combat | + 0.02 s |
| Blunt 2 | Head Basher | **Knock-down** by blows to the head | Damage | 15% |
| Blunt 5 | Berserker: below half health | **Breath:** attacks cost less then | Combat | A quarter |
| Blunt 5 | Confidence: above 90% health | **Stronger guard** then | Combat | 10% |
| Blunt 8 | Reckless Charge: speed on foot | **Guard breaking** out of a run | Combat | 15% |
| Blunt 9 | Blade Master | **Faster guard** with these slow weapons | Combat | 10% |
| Blunt 10 | Way of the Great Axe, second half | **Recovery** after a swing | Combat | 20% faster |
| Spears 1 | Pikeman: on foot | **Stronger guard** with the shaft, on foot | Combat | 10% |
| Spears 1 | Cavalry: mounted | **Saddle,** as for blades | Damage | A quarter less lost |
| Spears 3 | Clean Thrust | **Wind-up** of a stab is shorter | Combat | 10% |
| Spears 5 | Lancer: speed in the saddle | **Edge:** a lance at speed glances off less | Damage | A quarter less lost |
| Spears 6 | Guards: hits to the head | **Gaps** in helmets | Damage | A fifth more |
| Spears 10 | Sharpen the Tip | **Close reach:** a shorter grip, loses less up close | Damage | A quarter less lost |
| Spears 11 | Way of the Spear, second half | **Faster guard** | Combat | 10% |

- **Conditions,** as built: Edge (Blades 2) for swings only; Lancer's Edge mounted and at speed; Clean Thrust for stabs; Head Basher and Guards for blows to the head; Reckless Charge running, on foot; Pikeman on foot; Berserker below half health, Confidence above 90%. The rest always.
- **Branch and knack are added,** never multiplied. The most anyone gets is 20% guard speed or strength, and 35% off the recovery.
- **A perk loses its old effect only when the module that gives the new one says it is there.** Alone, Skills only changes names and texts, and every perk works as in the game.
- **Second effects stay,** also the captain's bonuses of 2 to 10% troop damage. They are worth another look once battles have been played.
- **Texts:** 20 more perks say "one handed", "two handed" or "polearm" and need our words. Their effect moves with the skill by itself.
- **Projectile Deflection** (Blunt 6) works with two-handed *swords*. They are blades now, so a hammer man learns something he can't use. The effect sits in code we haven't read. Left alone until then.
- **Shield perks** (six in the One Handed tree) are learned through Blades only. A mace man gets them more slowly than today. We leave that at first: moving a perk to another skill is possible, but its screen has room for two per tier.
- **Dodged duplicates:** both Cavalry perks give the saddle knack, but each only for its own weapon.

## 9. What we would own

| Game part | What we change | Status |
|---|---|---|
| `WeaponComponentData.GetRelevantSkillFromWeaponClass` | A patch before it, for three weapon classes | **Ours** (`MODULES.md` §1). Built, switched on in custom battles only |
| `HeroCreationModel` (`GetDefaultSkillsForHero`, `GetInheritedSkillsForHero`) | Wrapped; the rest is passed on. War Sails doesn't replace it | **Ours.** Not built |
| Names, texts and effects of the skills and of the perks in sections 7 and 8, set anew at every game start | The game's own public methods | Nobody's |
| Soldiers' skill numbers in memory | Section 4 | **Ours.** Built for custom battles. Units changes who is in a party, not what a type can do |
| `AgentStatCalculateModel.GetMeleeSkill` | A small patch: with a mace or axe and a shield, read blunt | **Ours,** on Damage's model. Built; it also works below Damage's wrapper (tried) |

**Not ours:** what a skill, branch or knack does. The game's flat damage per skill also isn't ours: Damage owns the method that adds it, and can drop it in campaigns and custom battles alike.

## 10. Who uses what

Each line has one owner, and nobody else may add the same effect.

| From | Effect | Owner |
|---|---|---|
| **Weapon skill** | Parry and sweep window, guard speed and strength, wind-up, countering a grapple | Combat |
| | Angle and gaps | Damage |
| | Swing speed, reload | The game, through Damage's stat model |
| | Damage added flat | The game today. *Should go* (`RULES.md` §6) |
| | How well he judges, dodges and sees a feint | Battle AI |
| **Athletics** | Breath | Combat |
| | Toughness: limits for knock-down and injury | Damage |
| | Running speed, armour's weight | The game, through Damage |
| **Strength** | Pushes, holds and throws, guard strength, how much armour tires him | Combat |
| | Throwing weapons harder | Damage |
| | Heavier bows | Gear, in its rule for the draw (`IRangedWeapons.TryGetDraw`). Combat takes the result into its one formula for every shot |
| **Agility** | Quick step, sprint, breath returning, breaking free, recovery, guard speed | Combat |
| **Riding** | Horse speed and manoeuvre, loss of control over weapons, staying in the saddle | The game, through Damage |
| **Shock** | Forward speed, charge damage, control over melee weapons | Damage |
| **Scout** | Manoeuvre, faster reload in the saddle | Damage |
| | Steadier bow and crossbow in the saddle | Combat, in the same formula, for the player and for soldiers |
| **Knacks** | Section 8 | As listed there |

- **As code:** the lines from Strength down, and the knacks, are one table in [Effects.cs](src/Rules/Effects.cs). `Fighter.Change` gives branch and knack together, so the owner applies one number beside his own rule for skill. Tests see to it that no effect stands there twice.
- **Guard speed** comes from skill, agility and knacks. **Combat multiplies them in one place**; the same goes for guard strength with skill, strength and knacks.
- **Strength isn't health and isn't damage.** Combat's throw already uses athletics, weight and Vigor. Strength should replace part of the athletics there, not come on top.
- **Gear** needs only the skill group, so that a spare weapon never lands a soldier in another skill.
- **Units and Auto-resolve** read soldiers by type; the game's own estimates of strength already follow the converted skills.

## 11. The contract

`IFighterSkills`, `FighterSkill`, `SkillGroup`, `Knack`, `SkillEffect` and `SkillMoment` stand in `Contracts/Contracts.cs` (235a28b). **Its shape is confirmed:** a test holds every name and value against our rules. **Since 0.2.0 the first part is published, in custom battles only** ([Bridge.cs](bridge/Bridge.cs)):

| Asked | Answer now |
|---|---|
| `OfAgent` | Group and skill of the weapon in hand, or the first he carries, and his strength. Agility, shock, scout and knacks are 0. False for horses, unknown numbers and outside custom battles |
| Strength | Section 6's rule for soldiers: athletics, and the average armour weight of his type's sets. **0 for heroes, the player too:** theirs comes from perks |
| `OfItem` | The skill group; None outside custom battles |
| `OfTroop` | False: it is for the map |
| `Change`, `Claim` | 0, and nothing happens |

 Weapon skill itself needs no contract: ask the game, as Combat and Damage do now, and the change arrives by itself.

**How the owner of an effect uses `Change`**

| | |
|---|---|
| Nothing to change | 0, also for a man we don't know |
| A share | His own figure × (1 + share) |
| The two windows | His own figure + the seconds |
| Less than 0 | Less of a time, a cost or a loss: wind-up, recovery, breath of attacks, burden of armour, lost edge, lost force up close, and the three saddle losses |
| Branch and knack together | Already added up by us. The owner applies one number, once |
| The saddle losses | The change is on the loss that is left at his riding, not on his whole speed or aim |

**What the caller says, and what we see ourselves**

| Condition | Who knows |
|---|---|
| Swing, stab, hit to the head | The caller. A couched or braced lance is a stab |
| Weapon and use in hand, shield, horse, health | Skills |
| Running | Skills: from 3.5 m/s on foot, 6 on a horse (`Tuning.cs`) |

- **Edge, gaps, knock-down and close reach need Swing or Stab.** An arrow, a thrown weapon, a kick or a charging horse passes neither and gets 0. Otherwise an archer who draws his sword while the arrow flies would lend it the sword's knacks.
- **Thrown power is asked for when a thrown weapon hits,** and only then. We don't look at his hands, for by then he may hold something else.
- **Mounted, a parry, a throw or a charge need no flag of their own:** the horse we see, and the others are told apart by the effect that is asked for.
- **Claims come at start-up,** before a game begins, because perks get their effects and texts then.
- **`FighterSkill.Knacks`** lists what he has with that weapon, whatever the moment. Only `Change` looks at conditions.

**Left to ask of the manager: comments only,** so that nobody guesses: the sign and use of a share, Swing and Stab for the weapon in hand only, that thrown power is for hits by thrown weapons only, when to claim, and that `Knacks` ignores conditions.

**Without us** the others get nothing and treat every branch as 0 and every knack as missing. They must feel complete that way, so a branch only ever adds.

## 12. Risks

- **SandBox is unread.** If its models compare weapon classes and skills together, a perk may stop working or work for the wrong weapon.
- **The mission engine** may keep its own idea of a weapon's skill. We found no sign of it (guess).
- **Other mods** that name One Handed for a mace will be wrong. We can't prevent that.
- **AI heroes pick perks at random** within a pair, so lords will be mixed. A cataphract lord with scout perks is odd. Later the choice could follow his gear, but `CharacterDevelopmentModel` is replaced by War Sails.
- **Seven steps against four:** a Riding perk weighs almost twice as much as an Athletics one.
- **Balance:** blunt now holds the weapons that break guards and knock down, and both hands. It may become the best skill. Blades have more kinds, daggers in holds, and greatswords.

## 13. Open questions for the user

What is settled stands in section 1. These are still only our ideas:

1. **The game's flat damage per skill goes,** so that skill doesn't count three times in one hit? **Settled by the owner, 2026-12-25: it goes.** Damage does it since 0.12.0 (section 14, *Known gaps in step 2*).
2. **Branches may be mixed,** pair by pair, and the last perk follows the branch with more picks (section 6)? *Suggested: yes.*
3. **Soldiers' branch follows from their gear:** strength or agility by the weight of their armour, shock or scout by their weapons, mounted archers with a lance mostly scout? *Suggested: yes; then look at the list of soldiers.*
4. **Melee perks that only add damage become knacks** (section 8)? *Suggested: yes.*
5. **Shield perks stay with Blades** at first, though mace men use shields too? *Suggested: yes; shields themselves follow the weapon beside them.*
6. **Perks that give a little health** (2 to 10 points): leave them, but drop the 50 points at the top of Athletics? *Suggested: yes.*
7. **Loss of control in the saddle lasts until riding 200** instead of 100? *Suggested: yes, or the branches of Riding hardly matter.*
8. **May we read the SandBox library?** **Settled by the owner, 2026-12-25: yes.** Not read yet; step 5 needs it.

New since the rules were completed:

9. **The game's separate loss of damage in the saddle goes,** because slower swings already hit softer? *Suggested: yes.*
10. **Javelins in the saddle** are helped by shock and scout alike? *Suggested: yes; they fit neither.*
11. **How large a branch is:** about 100 points of skill, with the sizes in section 6? *Suggested: yes, then judge in the arena.*
12. **Vigor drops out of Combat's throw** once strength is in? *Suggested: yes, or the Strong perk counts twice.*

**Until the user answers, the rules follow the suggestions.** Each can be turned with one value in `Tuning.cs`: 2 `MixBranches`, 3 `SoldiersByGear`, 4 `KnacksForDamage`, 6 `TopHealthGoes`, 12 `VigorLeavesThrow` (Combat has to follow it), 7 `SaddleLossEndsAt`, 9 `SaddleDamageLoss`, 10 `ShockForThrown`, 11 the sizes. The others aren't ours to switch: 1 is Damage's, 5 is the perk plan itself, 8 is a permission.

## 14. Build order

Each step can be tried in the game, and each needs the user's go-ahead.

| Step | What | How to see it |
|---|---|---|
| 1 | **The converted list** of all soldiers and lords. *Built* | A file to read, see below |
| 2 | **Weapon list and soldiers,** custom battle only. *Built, not run in the game* | Mace men guard as well as before; the report names the skill of each weapon used |
| 3 | **Campaign:** heroes, names and texts, the mark in the save | A new campaign shows Blades, Blunt and Spears; experience goes to the right one; an old save stays as it was; a copy loads without the module |
| 4 | **The contract,** with soldiers' branches | Combat and Damage show a man's branch in their reports |
| 5 | **Athletics and Riding perks** | A strong and an agile hero feel different in the arena |
| 6 | **Melee perks,** a few at a time, as Combat and Damage take them on | Each knack can be seen in their reports |
| 7 | **Learning** (`RULES.md` §6): parries, sweeps and throws teach as well | A careful fighter improves |

### Step 1: the list

`dotnet run --project Skills\check -- --list` writes `Skills\build\converted-list.md`, and `matched-list.md` and `matched-list-campaign.md` for 0.3.0 (biggest changes first). It holds the game's own numbers, so it stays out of git. First come those who gain 40 or more, then every soldier by culture, then the lords.

- **171 of 393 soldier types change, 16 gain 40 or more, none gets worse.** The biggest gain is the fian champion: 130 with his sword, because his greatsword skill now counts for it.
- **58 of 563 lords change, 17 gain 40 or more, none gets worse.**

### Step 2: how to see it in the game

Only after the user has agreed to installing it. It needs Harmony, and works with or without Combat and Damage.

1. Start a custom battle. A message says that Blades, Blunt and Spears are in use, and how many characters have new numbers.
2. Fight with men who carry a mace and shield, for example Aserai footmen, and with greatswords, for example fian champions.
3. Afterwards `Modules\OverhaulSkills\Reports` holds two files:
   - `soldiers.csv`: the numbers the game really used. `dotnet run --project Skills\check -- --compare` holds them against our list.
   - `battle-(date)_(time).csv`, one for each battle, the newest 20 kept (0.2.0 had a single `battle.csv`): how many of each type fought and the strength we offer for them; every weapon that hit, the skill it used and how much of it. Whether Damage and Gear used that strength only their own reports can say. "Guard with shield" lines show that mace men guard by Blunt.

If a patch doesn't fit, or anything goes wrong at the start, the game's own skills are used, and `error.txt` says why.

**Checked outside the game,** by calling the real patched methods through `tools\patch-check.ps1` with Damage's stat model on top (`Skills\patchcheck`): every weapon class gets the right skill, also through weapons and items; switched off, every one is the game's; a shared skill sheet isn't altered; and the game's own code for how well the AI blocks gives a lord with mace and shield his blunt skill.

**Only the game can show:** that it calls us before the first battle, that its engine keeps no skill of its own for a weapon, and that it feels right.

**Known gaps in step 2**

- Screens still say One Handed, Two Handed and Polearm. New names come with step 3.
- **The game's flat damage per skill is gone** for blades, blunt, spears and thrown weapons (Damage 0.12.0), with and without Skills. Bows lose it when Gear is on too, and keep it without Gear. Crossbows never had any.
- **Strength reaches a battle only through Damage** (since 0.13.0, from `OfAgent`), which passes it to Gear for heavy bows. Gear must stay the only one to use it for bows: never add `DrawWeight` from `Change` on top.
- **Later: strength on the map.** `OfTroop` gives nothing yet, so Auto-resolve and Damage's figures per troop count strength as 0. That is only 1 to 2% of an arrow's energy (Damage's figure).
- **Two perks add damage above skill 200:** Deadshot for bows and Mighty Pull for crossbows, 0.5% per point, so half again as much at 300. Custom battles have no perks. In a campaign SandBox should be what applies them, which is unread. Replacing perks is our work, in step 5.
- With a bow in his hands, the AI guards by Blades, as it guards by One Handed today, even if its other weapon is an axe.

## 15. Options

What else each part could be, for picking later. The rules now do what stands under *Suggested*. Nothing here is decided unless section 1 says so. **T** = one value in `Tuning.cs` turns it.

### Weapon skills

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 1 | The game's flat damage per skill (question 1) | **All goes:** a master wins by timing, angle and gaps. **A third stays:** he also hits a little harder. **All stays:** skill counts three times in one hit, and fights between unequal men are very short | All goes | Damage, Auto-resolve, every number of ours |
| 2 | A hero with a sword and throwing axes | **Both skills stay high:** 40 of 563 lords gain 20 points or more in all. **Only a weapon's first use counts:** fewer gain, but his axe is weak in the hand | Both stay | Lords' strength |
| 3 | A soldier's number for weapons he doesn't carry | **Leave the game's:** the fian keeps 220 in blunt, unseen. **Lower it** to his general level: matters only if men pick up weapons | Leave | Gear's spares |
| 4 | Two weapons | **The main hand counts. The worse of the two:** an off-hand dagger has to be learned. **A penalty until a perk** | Main hand | Combat's off-hand dagger |
| 5 | One scale of skill between modules | **Game points, 0 to 330:** the number everyone gets from the game anyway, and skill above 300 still counts. **0 to 1:** cut off at 300, and a value on the wrong scale passes unnoticed as "untrained" | Game points, in the contract since 235a28b | Contracts, Gear, Combat, Damage |

### Branches

| # | Choice | What each option does in play | Suggested | Depends on it |
|---|---|---|---|---|
| 6 | Mixing (question 2, **T**) | **Pair by pair:** every perk is worth something. **Only the leading branch counts:** clear types, but half your perks may do nothing | Pair by pair | The agile dodge |
| 7 | How far a hero is | **By perks alone:** skill 200 with unspent perks stands at 0. **By skill, perks giving only the direction:** smoother, like soldiers, and a single perk decides much | By perks | Heroes against elite soldiers |
| 8 | A soldier's direction (question 3, **T**) | **By gear:** works for other mods' troops; fians count as strong, for their gear is heavy. **By hand:** a list of 393, exact and never finished. **Half and half:** all soldiers alike | By gear | Units, Battle AI |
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
