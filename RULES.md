# General rules: stats, items, smithing and skills

One page for how the numbers fit together across modules. Kept by the manager; the exact numbers live in each module's `Tuning.cs` and `DESIGN.md`.
Written 2026-12-23. Nothing here has been seen in the game yet.

- **You** = the user asked for it. **Built** = in code, passes offline checks. **Idea** = our suggestion; nothing happens until the user agrees.

## 1. Principles

1. **Weapons differ in how they work, not in how much damage they list.** Weight, length, balance and quality decide speed, guard, reach and bite. *(You)*
2. **Nothing is best everywhere.** Long weapons rule at a distance, short ones up close. Heavy ones break guards but recover slowly. *(You)*
3. **Skill buys control, not raw damage:** timing, speed, accuracy, finding gaps. *(Idea; the game does it the other way round today, see section 6)*
4. **Everyone plays by the same rules,** soldiers and player. Soldiers use chance and reaction time where the player uses his hands. *(You)*
5. **Each effect counts once and has one owner.** Otherwise a weapon gets punished or rewarded twice.
6. **We read the game's own items** and don't rewrite their data. Items from other mods then work too, and removing ours breaks nothing. *(Built)*

## 2. Weapons

| Stat | More of it means | Less of it means | State |
|---|---|---|---|
| **Weight** | Harder blows, breaks guards, holds a stronger guard | Faster guard, faster recovery | Built |
| **Length** | Reach, more speed at the tip | Dominates up close, faster guard | Built; the close-up part is being finished |
| **Balance** (weight towards the tip) | Harder blows, slow to turn and stop | Quick guard, quick stabs | Built |
| **Quality** | Sharper, tougher, keeps its edge | Dulls and breaks sooner | Sharpness built, breaking is an idea |

**What follows from them**

| | How it works | State |
|---|---|---|
| **Guard strength** | Weight and length of the guard against weight, speed and balance of the blow. A dagger can't hold a sword; a two-handed hammer breaks most guards | Built |
| **Guard speed** | Time to change sides: dagger 0.14 s, longsword 0.22, sword 0.26, axe 0.32, great axe 0.34, shield 0.40 (skill 150) | Built |
| **Stabs** | A held guard doesn't stop them. They need a timed sweep across | You, built |
| **Commitment** | Short wind-up where you can aim, then frozen into the swing or stab. Longer for heavy weapons | Built, awaiting level 4 test |
| **Up close** | A long weapon meets the body with its shaft or at a poor angle and hardly bites | You, being built |
| **Armed grapple** | Swing or stab toward the face with the held weapon, including daggers. Longer weapons are easier to disarm while grappling | You, 2026-12-24, design only |

**Kinds of damage** *(You, built)*: cuts are stopped by plate and wear down light armour. Points go through mail and gaps if there is power behind them. Blunt blows ignore edges and gaps, do little damage and knock down or injure inside.

## 3. Bodies

| Stat | Rule | State |
|---|---|---|
| **Health** | Stays at about 100. Armour, guard and injuries make fights long, not bigger health | Built |
| **Breath** | One bar for guard, swings, steps, sprint, pushes; soon grapples and drawing a bow. Empty means weak and slow, never dead | Built for the player |
| **Strength** | The game has no such number. Use the strength branch of Athletics (section 6) and body weight, plus the Vigor attribute for heroes. For throws, pushes and heavy bows | Idea |
| **Toughness** | From Athletics. Moves the limits for being knocked down or injured between 70% and 150% | Built |
| **Armour weight** | Slows how fast breath comes back. Heavy armour protects but tires | Idea |

## 4. Armour and shields

- **Armour** works by material and coverage, not one number: cloth, leather, mail, plate, each good against something. Pieces have gaps and wear during a battle. *(Built)*
- **Shields** stop swings and stabs they cover and come up slowly. *(Built; that they stop stabs is our idea)*
- **Breaking shields** should go by force: a great axe or hammer in a few blows, arrows hardly. *(Idea; today the game's own rule stands)*

## 5. Condition and supply *(You; not built)*

**Armour damage is wanted now (You, 2026-12-26):** heavy enough hits damage armour, and it stays damaged until repaired.

**Put off (You, 2026-12-24):** wear and breaking of weapons and shields. The skill and gear stat conversions come first. The decisions below stay valid for later.

Agreed 2026-12-23, from Gear's options:

| Question | Decision |
|---|---|
| Ranged weapons | Draw weight, reloading by mechanism, and arrows that matter come first. Then the full draw that tires, with archery (section 8). Volleys and breaking strings weren't chosen |
| Weapons breaking mid-fight | Yes, your own too, after a clear warning. Out of the blue only from a rare freak blow |
| Soldiers' spares | A number per unit, not items in your baggage. Loot can be turned into spares |
| Upkeep | By itself. Only heroes' damaged pieces need a smith |
| What wears | Weapons and shields first, armour and horses later |
| AI lords short of arms | Yes, later |
| Off-hand dagger | A bare blade for the first test |

- Weapons go from **sound** to **worn**, **damaged** and **broken**. Abuse and neglect speed it up, quality slows it down. Your own weapon warns you before it can break.
- Soldiers don't own named weapons. Each unit has **generic weapons of a tier** and spares, refilled from loot and towns. Heroes and the player have individual pieces.
- What a town can make or mend depends on its technology.

## 6. Skills

**What needs fixing first.** Weapon skill counts **three times** in a hit when Damage is on: the game adds up to 45% damage at skill 300 (48% for two-handed), and our rules add better angles and up to twice as many hits into gaps. *Idea: drop the game's flat damage bonus and keep ours.* A master then wins by hitting better, not by hitting harder.

### The skill list *(You, 2026-12-23)*

Skills 0.0.1 has offline rules only. The game still uses its own skills. Conversion of soldiers and heroes in a new campaign is agreed. See `Skills/DESIGN.md` §13 for eight open questions.

| Skill | Weapons | What it gives |
|---|---|---|
| **Blades** | Daggers, swords, greatswords | All three melee skills: wider parry window (0.20 to 0.30 s) and sweep window (0.14 to 0.20 s), faster guard (up to a quarter), stronger guard (±15%), better angles, more gaps *(built, by weapon skill)* |
| **Blunt** | Maces, hammers, axes | The same |
| **Spears** | Spears, pikes, lances, bladed polearms | The same |
| **Bow** | Bows | Steadiness of the arrow, less breath per draw, use of heavy bows (section 8) |
| **Crossbow** | Crossbows | Held without effort, less skill needed, slow to reload *(Idea)* |
| **Thrown** | Javelins, throwing axes and knives, slings | Short range, needs a wind-up like a stab *(Idea)* |
| **Athletics** | - | Breath, toughness, and one of two branches: **strength** or **agility** |
| **Riding** | - | Horse control, and one of two branches: **shock** or **scout** |
| **Smithing** | - | Section 7 *(Idea)* |

- **Why axes with blunt:** their weight sits at the end, so they handle like maces. It also evens out the groups. The main weapon file has 107 blades, 39 axes, 35 blunt weapons and 60 polearms: 107 / 74 / 60 with axes in blunt, 146 / 35 / 60 with axes in blades. Axes still cut; the skill doesn't change the kind of damage.
- **One hand or two is no longer a skill.** It stays a matter of grip: guard strength, guard speed, reach. A bastard sword no longer changes skill with its grip.

### Two branches each *(You; contents agreed 2026-12-23)*

| | | |
|---|---|---|
| **Athletics** | **Strength:** pushes, throws and holds in a grapple, a stronger guard, heavy armour tires less, drawing heavy bows, throwing harder | **Agility:** quick step, sprint, faster guard, breath returns sooner, breaking free, faster recovery after an attack |
| **Riding** | **Shock:** forward speed, charge, lance, and less loss of control over melee weapons in the saddle | **Scout:** a nimbler horse, bow and crossbow steadier and reloaded faster in the saddle |

- **Agile movement** *(user, 2026-12-24, design only)*. Athletics, Agility perk investment and light equipment together qualify a fighter for a second dodge and sprint animation set. The dodge ducks lower, travels much farther and recovers quickly into an attack. See `MODULES.md` §9 for open tuning and tests.
- **Riding makes every weapon harder to control.** Shock takes that away for melee weapons, scout for bows and crossbows. Today the game's penalty is gone at riding 100, so it has to last longer for the choice to matter.
- **Heroes choose by perks.** The game already offers perks in pairs, one or the other. In Riding, four pairs are shock against scout as they stand (charge or manoeuvre, speed or accuracy, melee or ranged damage, two morale perks). In Athletics about five pairs lean towards strength against agility. The rest are campaign perks and can stay.
- **Mixing is allowed,** pair by pair. The last perk follows the branch with more picks. *(Idea)*
- **Soldiers have no perks.** Their branch follows from their gear: heavy armour is strength, light is agility; lance or melee cavalry is shock, mounted archers are scout. *(Idea)*

### How it can be built *(checked in the game's code, not tried)*

- One function gives every weapon its skill, by weapon class (`WeaponComponentData.GetRelevantSkillFromWeaponClass`). One patch there moves all weapons, crafted ones and those of other mods too.
- **Keep the game's three slots and rename them:** One Handed becomes Blades, Two Handed becomes Blunt, Polearm becomes Spears. Saves, character screens and learning then keep working, and removing the mod leaves a valid save.
- **The trap: soldiers.** Of 219 soldier types, 129 have one-handed and two-handed skills 40 or more points apart. A mace man with 130 and 20 would suddenly fight at 20. So each soldier's new skill has to come from the old skill for the weapons he carries.
- **Heroes** need the same conversion once. Start a new campaign for it; don't convert an old save.
- The 60 or so melee perks name one-handed or two-handed weapons and need new texts and conditions.
- **Attributes** *(Idea)*: Vigor for strength in grapples and heavy weapons, Control for steady hands, Endurance for breath. They matter for heroes only; soldiers have none.
- **Perks** *(Idea)*: about half the melee perks simply add damage. Turn those into guard speed, breath, parry window or reach. In Blades and Blunt the pairs could be one-handed against two-handed.
- **Learning** *(Idea)*: the game gives experience for damage dealt. Parries, sweeps and throws should teach as well, or defensive fighters never improve.

## 7. Smithing

**The good news:** the smithy already works out weight, length and balance from the pieces you choose. Our rules read exactly those, so designing a weapon becomes a real decision without new data.

| Choice at the forge | What it does under our rules |
|---|---|
| Longer blade | Reach; slower guard, poor up close |
| Heavier head or blade | Breaks guards; slower to change guard, slower to recover |
| Heavier pommel | Pulls the balance to the hand: quick guard, weaker blow |
| Longer handle, two hands | Much quicker and stronger guard. Greater overall length makes the weapon easier to disarm in a grapple |
| Pointed or broad blade | Through mail, or against light armour |

| | Today | Change *(all ideas)* |
|---|---|---|
| **Quality** | Skill against difficulty, then a dice roll from Poor to Legendary. In melee the damage bonus of a good roll isn't used | Quality means toughness and how long the edge lasts, so a good smith's work shows over a campaign |
| **What you can make** | Any piece you have unlocked, in any town | The town's technology sets the ceiling, your skill how close you get |
| **Everyday use** | Mostly making weapons to sell | Repair, sharpening, melting broken arms, spares for your units |
| **Money** | Expensive crafted weapons can be sold in series | Orders pay well; a town buys only a few of the same kind |
| **Experience** | By the value of the piece | Also for repairs, and less for the tenth copy of the same sword |
| **Screen** | Shows damage and speed | Should show guard strength, guard speed, reach and toughness, or nobody can judge a design. Needs the game's screen libraries, so later |

The game has no smithing for bows, shields or armour. We leave it that way at first.

## 8. Archery *(design agreed between Combat and Damage, awaiting first melee test)*

**Rule:** once nocked, the arrow is alive. It moves, and it flies where it points when you let go. No hidden dice behind a steady crosshair.

| | Low skill | High skill |
|---|---|---|
| Shake | Wide and jerky | Small and smooth, so you can feel the moment |
| Breath | Drains fast at full draw | Drains slowly |
| Steady moment | Barely there | A short, clear one |

- **Heavier bows** hit harder, shake more and cost more breath. *(Idea)*
- **Movement, wounds, being winded and a moving horse** make it worse. *(Idea)*
- **Crossbows** are steady without effort and pay with a long reload. *(Idea)*
- **Mass counts:** one ordinary archer rarely hits a man at range, thirty do. Soldiers get the same spread worked out per shot, not a shake for each man, to keep big battles fast.
- **First targets to tune against** *(Idea)*: the distance at which one archer hits a standing man half the time.

| Bow skill | 30 | 100 | 200 | 300 |
|---|---|---|---|---|
| Distance | 15 m | 25 m | 45 m | 70 m |

**Balance to watch:** arrows that hit less often must still be worth fearing. Damage already makes points strong against light armour, so archers would stay deadly to levies and weak against plate.

## 9. Where it is decided

| | Owner |
|---|---|
| Guard, parry, sweep, commitment, breath, grapple, player aim and size of spread for all archers | Combat |
| What a hit does, soldiers' stats, applying Combat's spread through stats and callback | Damage. See `MODULES.md` §3 for the alternative shot patch |
| Condition, quality, smithing, loot | Gear |
| What a town can make | Technology |
| How carefully soldiers fight, volleys | Battle AI |
| Skill list, perks and experience | Skills. It gives other modules a man's skill and branch; what they do with it stays theirs |
