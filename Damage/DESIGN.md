# Damage: design

Module `OverhaulDamage`, for Bannerlord v1.5.7 with or without War Sails v1.3.7.

**Goals**
- Blunt, cutting and piercing hits each follow their own rules.
- Injuries come in stages: knocked down, disabled, unconscious.
- Cuts and stabs bleed, which costs health and strength over time.
- Fights between well-armoured soldiers are paced out. Poorly armoured ones die fast, mostly to stabs and cuts.
- Long weapons do poorly up close; there the shorter weapon dominates.

**State:** the rules are tested offline, and the game side runs against the real game libraries. 0.13.0 to 0.19.2 have been played (section 9); 0.20.0 and 0.20.1 not yet.

**0.20.0** changed most figures in this file: light armour, the heaviest armour, close quarters, damaged armour and riders. Its targets and results are in section 6. **0.20.1** adds getting up from the ground (section 4), what other modules may ask before a blow (section 8), Combat's spread for soldiers' shots (section 11, h) and more columns in the reports (section 9); what one hit does to a man is as in 0.20.0. Older tables further down say which version made them.

Every tuning number is in [Tuning.cs](src/Rules/Tuning.cs). Numbers quoted here were current when this was written; that file is the one that counts.

## 1. What goes into a hit

| Input | Where it comes from |
|---|---|
| Energy (joules) | The game's own swing, thrust and missile strength, turned back into joules. It includes the weapon's speed, both men's movement and the horse. |
| Mass behind the hit | The weapon's weight, length and balance, and where along the weapon it struck. Thrusts add the arm (2.5 kg), couched lances rider and horse (18 kg). |
| Kind | Blunt, cut or pierce, from how the weapon is being used |
| Sharpness | The weapon's damage factor in the game, compared with a good edge or point, and the workmanship of this very piece |
| Distance | Where along the weapon it landed, whether the point hit, and how far the attacker stood from the spot (section 3, *Up close*) |
| Skill | The attacker's skill with that weapon: better angles, and finds gaps more often. No extra force (section 6) |
| Body part | Head, neck, chest, abdomen, shoulders, arms or legs |
| Toughness | The victim's knock-down resistance in the game, which grows with Athletics |
| How it was met | From the Combat module when present. Otherwise a hit that reaches the body counts as open. |

Typical energies (0.20.0, real items): tier 2 sword 242 J, tier 5 sword 265 J, its stab 119 J, dagger stab 83 J, spear 173 J, one-handed mace 300 J, two-handed axe 471 J, two-handed hammer 502 J, couched lance 1,007 J, hunting bow 64 J, heavy crossbow 168 J.

**Stabs by hand** (0.3.0, from Gear's list of all weapons): the game gives every stab about the same energy, so daggers beat spears on armour. We multiply it by kg / (kg + 0.6) x 1.4, and by 1.25 more with both hands on the weapon. Couched and braced lances aren't pushed by the arm and keep the game's energy.

| Stab on a mail shirt of 25 | Before | Now |
|---|---|---|
| Dagger, 0.62 kg | 38 | 22 |
| Spear in both hands, 2.02 kg | 25 | 40 |

**Workmanship** (0.3.0): sharpness x (1 + 0.6 x the step above or below a plain piece). The steps are Gear's: poor -0.25, inferior -0.12, fine +0.08, masterwork +0.15, legendary +0.25. So the edge gains or loses at most 15%, on top of the usual limits to sharpness. A middling sword's cut on the same mail does 20 poor, 24 plain, 33 legendary.
- We read it from the modifier on the piece in the attacker's hand ("Fine", "Rusty"), so it works without Gear.
- Only the workmanship counts: the game's edges already get better with the tier.
- Not for arrows, bolts and thrown weapons: the game already adds their modifier to the damage.
- Maces have no edge, so their workmanship does nothing here.

Perks, difficulty, bone multipliers and morale stay with the game and act on our result. A perk that ignores armour weakens the armour in our rules.

**Kept as in the game:** kicks, bashes, fists, horse charges, falls, hits on horses, and damage to shields.

## 2. Armour

- **Material:** none, cloth, leather, mail, scale or plate, read from each item. The game files scale, lamellar and brigandine as plate, so **plate on body and shoulders counts as scale** (0.3.0); helmets, gloves and greaves stay plate.
- **High values of scale:** against points, a scale piece's armour points above 25 count half (0.3.3; why: *How strong is scale?* below). Against edges and blows they count in full. Mail's points above 20 count half against arrows and bolts only (0.15.0, §11 n). Every other material counts in full against everything.
- **Layers:** cape, helmet, body armour, gloves and boots are separate pieces. A hit meets every piece over that body part, outermost first.
- **Coverage:** each piece covers a share of the body part. Good body armour covers 95% of the chest but 75% of the arms. Weak pieces cover less.
- **Exposed parts:** a cut or thrust may find the gap. Skill makes that up to twice as likely, and thrusts find gaps more often than cuts. A cut into a gap loses over half its force; a thrust loses a fifth.
- **Thin armour gives way to blades in the hand** (0.20.0): below 25 points a piece resists less than its points say (`ThinBelow`, `ThinPower`). Not for arrows and bolts.
- **Damage to armour** (0.20.0, `ArmourWear.cs`; the owner, 2026-12-26: "Durability should be a key mechanic as armour can be damaged by heavy enough hits"). Every man's piece has its own state for each body part. Edge, point and blow each do nothing up to a limit, however often; joules above it add up until the spot is ruined. A ruined spot keeps 10 to 40% of its protection. Gear gives the limits for each piece, otherwise our table counts.
    - A piece that comes damaged from Gear protects as damaged from the first hit.
    - When a man falls, leaves or the battle ends, Gear hears how each spot that lost something ended up. **Whether that lasts is Gear's switch, off by default.** Off, everyone starts whole.
    - `Tuning.OldWear = true` brings back the rule up to 0.19.

| One full hit takes off | Leather 20 | Mail 25 | Scale 48 |
|---|---|---|---|
| Tier 5 sword, cut | 72% | 26% | 5% |
| Spear | 26% | 16% | 2% |
| Two-handed axe | 100% | 58% | 27% |
| Two-handed hammer | 14% | 13% | 26% |
| One-handed mace | 5% | 6% | 10% |
| Couched lance | 100% | 100% | 43% |

Fifty cuts of a plain sword do less than 2% to scale.

| Material | Against cuts | Against points | Against blows | Wear |
|---|---|---|---|---|
| Cloth | Poor | Poor | Good when thick | Fast |
| Leather | Fair | Fair | Fair | Fast |
| Mail | Good | Fair: power decides | Poor | Slow |
| Scale | Very good | Good: only the strongest shots get through | As plate | Hardly any |
| Plate | Excellent | Very good | Best | Hardly any |

### How strong is scale?

Scale costs an edge 13 J per point and a point 3.6 J. 0.3.0 and 0.3.1 counted points above 25 half in every material, which made strong leather and mail too weak. 0.3.2 kept that for scale only, 0.3.3 for scale against points only (section 11, g). Since 0.5.0 wide points meet 1.25 times the resistance, and the table below was made before that.

Average damage to light lamellar (48), and the median tier 5 duel. In every row a middling bow does 2 and a plain one-handed sword's cut 5.5.

| Option | Menavlion's cut | Two-hander's stab | Best throwing spear | Best crossbow | Axe duel | Sword duel |
|---|---|---|---|---|---|---|
| 0.3.2: half against edges and points | 55 | 36 | 37 | 12 | 9.7 s | 27.7 s |
| The same, edge resistance 15 | 34 | 36 | 37 | 12 | 11.0 s | 27.6 s |
| The same, edge resistance 17 | 18 | 36 | 37 | 12 | 11.5 s | 27.7 s |
| **0.3.3: half against points only** | **18** | **36** | **37** | **12** | **11.0 s** | **27.7 s** |
| 0.3.3, and heavy points meet 1.25 x the resistance | 18 | 21 | 22 | 12 | 11.0 s | 28.2 s |
| Half from 35 points, not 25 | 36 | 28 | 29 | 5 | 10.6 s | 27.7 s |
| Everything in full | 18 | 18 | 18 | 3 | 11.0 s | 27.8 s |

- **Heavy stabs, throwing spears and swings that pierce** bring more energy than the best crossbow (192 and 227 J against 165), so a resistance that stops them would stop the crossbow too. They have their own factor instead (section 11, e).
- **Scale stops arrows and edges better than mail of the same value.** Up to 0.14.1 mail above 28 points was better against arrows, because it counted in full. Against spears and other wide points mail is the better one above about 49 points.

**Open: armour whose material is misjudged.** Sorted by name only; nobody has looked at the models.
- *Filed as plate, so scale here:* of 42 body armours, 33 belong there (both coats of plates too). Bronze Breastplate is solid. Unclear: Northern Raider Armor, the four Northern king and huscarl armours, the two Raider "Clothing" pieces. One is a dummy. Of 45 shoulder pieces 10 look solid, 1 is mail and 7 are unclear, all of low value.
- *Filed as something else, but scale:* Luxury Brigandine, Mastercrafted Southern Scale over Chain Mail, Bronze Lamellar over Mail, Brigandine over Mail, Brigandine over Aketon, Thick Brigandine Vest. Cured Leather Lamellar Shirt is filed as cloth and should be leather.
- *Corrected:* the clear ones, by a short list by item id that Gear keeps (0.3.4, section 8): 14 pieces: the breastplate, Brigandine over Aketon, the leather shirt, the ten solid pauldrons and the mail shoulders. The breastplate goes from 121 to 273 J against points, the brigandine from 190 to 494 J against edges. The unclear ones stay as they are, and so does Thick Brigandine Vest: 34 points on 4.5 kg doesn't fit metal, so it stays leather.
- *Two layers:* Luxury Brigandine, Southern Scale over Chain Mail, Bronze Lamellar over Mail and Brigandine over Mail are filed as mail. Since 0.4.0 they are **scale over mail**: against each kind of hit the better of the two layers counts, so they never do worse than either alone (section 11, f). Gear lists them; a list of our own covers the time without Gear.

## 3. The three kinds of damage

**Blunt**
- The blow is the energy times a share that depends on mass, so it takes a **heavy and fast** hit. Light weapons pass on little.
- Armour takes up part of it, never all. There is no gap to find.
- Damage to health is small. What counts is the knock-down or the internal injury.

**Cut**
- The edge spends energy on each piece it meets: joules per point of armour. What is left makes the wound.
- Against plate nothing is left, unless the cut finds a gap.
- Against leather or thick cloth the first cuts are stopped but damage it; later ones go through.

**Pierce**
- Works the same way, with much lower resistance in mail and little damage to the armour.
- Power decides. Through a tier 4 mail shirt: hunting bow 25%, longbow 65%, heavy crossbow 100% of hits.
- Solid plate stops all three apart from gaps. A couched lance goes through it.
- Light lamellar (48): the best crossbow, 165 J, does 12 on average (3 before 0.3.0); a middling bow, 90 J, still 2.

Average damage to the chest (a soldier has 100 health):

| 0.20.0 | Bare | Recruit | Tier 2 | Tier 4 mail | Tier 5 scale |
|---|---|---|---|---|---|
| Tier 5 sword, cut | 110 | 93 | 89 | 28 | 7 |
| Tier 5 sword, stab | 100 | 92 | 88 | 47 | 8 |
| Spear | 126 | 116 | 112 | 74 | 10 |
| Two-handed axe | 176 | 150 | 145 | 90 | 17, plus the blow |
| One-handed mace | 28 | 26 | 23 | 25 | 14, plus the blow |
| Two-handed hammer | 49 | 46 | 41 | 44 | 25, plus the blow |
| Heavy crossbow | 63 | 60 | 57 | 43 | 9 |
| Couched lance | 573 | 528 | 526 | 508 | 454 |

`dotnet run --project Damage\tests -- --table` prints all weapons and body parts.

### Up close

The user's rule (`REQUEST.md`): distance is hard to close, but once closed the shorter weapon dominates, because long weapons have poor angles. Combat makes closing in hard; this is what happens after. **Only Damage takes anything off a hit for distance, and only once.**

What the game does by itself:
- **Swings:** a hit near the grip is weaker in principle, but the game looks for the strongest spot over 0.4 m of the weapon around the one that hit. A sword that lands at its hilt keeps almost all its force.
- **Stabs:** distance doesn't matter. Only a stab that touches with something other than the point keeps just 15%.

What we changed:

| Hit | Force | How well it bites |
|---|---|---|
| Swing, near the grip | The game's formula, at the spot that really hit | An edge bites fully from 60% of the weapon's length on, and hardly at all at the grip |
| Swing, too little room | The weight behind it is lost with the bite (0.20.0) | Wants arm plus 60% of the weapon's length between the shoulder and the man. At 80% of that only 2% is left. Blunt weapons lose force instead of bite, a shaft too |
| Swing, with the shaft below an axe's or spear's head | As above | A weak **blunt** blow, no cut. See *An axe's head up close* below |
| Stab, the point has no room | Unchanged | Full when the man is a little more than a weapon's length away; 5% at 80% of that. A blade up to 0.6 m can always be drawn back far enough, even in a grapple |
| Stab, not with the point | The game's 15%, nothing more taken off | A weak **blunt** bump |

**An axe's head up close: an option, not built.** Of 67 axe swings on foot in the logs of 25 to 27 December, 31 hit with the shaft: 24 of 35 under 1.2 m, 7 of 17 from 1.2 to 1.4 m, none of 15 beyond. So most were too close, and Combat stops men with axes, maces and hammers at 1.4 m from 0.16.5 on. If that isn't enough:
- **The rule, the same for all:** a swing from 1.2 m on counts as the head when the spot is at least 0.25 m (a bent arm) further from the shoulder than the head is from the grip. A real axeman would have pulled the head onto the target; the game registers the first touch. Under 1.2 m nothing changes, or an axe at 1.2 m would do 42 to a man in mail where a short sword does 25.
- **What it would have changed:** 4 of the 31. Two of the owner's seven in the duel of 27 December: at 1.32 m, 2 damage becomes about 20 in mail and stays 2 in scale; at 1.28 m, 5 becomes 44 and 15.
- **In doubt:** where the hand really was; worked out from two figures that agree within about 0.1 m. Since 0.21.0 the report measures it: `hand_shoulder_m`, `hand_spot_m` and `hand_along_m`, the last by the engine's direction of the weapon. The skeleton may be one frame behind.

**Left out:** couched and braced lances, missiles, kicks and bashes. When either man is on a horse, only the spot on the weapon counts, not the distance between them.

**Where it begins** (0.20.0): between the middles of the two men, full up to 1.2 m and gone from 1.4 m on (`CloseFullM`, `CloseEndsM`), the same as Combat's close quarters. **Combat makes long weapons slower there, we make them weaker.** Nothing is counted twice: its slower draw doesn't reach the force. The game's 15% for a full wind-up stays for now, with long and short weapons alike (section 11, o), and `IBlowStrength` is breath only.
- **Enemies never stand nearer than 1.11 m,** in 209 logged hits. Until 0.19 the rule asked for so little room that a sword at 1.15 m kept nearly everything. The limits now fit what the game does: in 289 logged hits the shoulder was 0.94 m from the spot at that distance, 1.06 m at 1.2 m, as our model has it.
- Beyond 1.4 m a spear has its full force although its point has to start behind the man. Before, it lost some up to its own length.

Best attack to a recruit's chest, by metres between the two men ("-" = out of reach):

| 0.20.0 | 1.11 | 1.15 | 1.2 | 1.3 | 1.4 | 1.5 | 1.8 | 2.2 | 2.6 |
|---|---|---|---|---|---|---|---|---|---|
| Dagger | **76** | **76** | 75 | 75 | - | - | - | - | - |
| Sword | 25 | 36 | 52 | 83 | 88 | 87 | 89 | - | - |
| Axe | 55 | 73 | **86** | - | - | - | - | - | - |
| Mace (damage only, without the blow) | 13 | 13 | 12 | - | - | - | - | - | - |
| Longsword | 15 | 23 | 39 | **120** | **146** | 128 | **113** | - | - |
| Great axe | 0 | 0 | 1 | 14 | 112 | **132** | - | - | - |
| Spear | 2 | 2 | 2 | 2 | 80 | 81 | 81 | 80 | - |
| Lance, on foot, both hands | 3 | 3 | 3 | 3 | 99 | 99 | 98 | **99** | **98** |

At 1.15 m a dagger beats a sword in more than 85% of simulated fights (tier 2 armour, equal skill), a longsword, great axe and spear nearly always. A short axe is the next best. From 1.5 m on a dagger can't reach.

**Whether a spear beats a sword is decided by how hard it is to close in,** not by damage. In the simulation the spear wins 58% when the swordsman comes in at 1.6 m/s while the spearman backs off at 1.0, and 84% when he comes in at 1.2. That belongs to Combat and Battle AI.

`dotnet run --project Damage\tests -- --reach` prints these tables for three kinds of armour, and every pair of weapons.

## 4. Injuries

| From | What happens | To |
|---|---|---|
| Standing | Blow to the head of 65 J or more, after armour (90 up to 0.19) | **Knocked down**, 4 to 9 s |
| Standing | Blows of 35 J or more to head and trunk, after armour, that add up to 200 J (half is gone after 20 s; 0.20.0) | **Knocked down**. A sword's blow never counts |
| Standing | The game knocks him down (horse charge, kick, tripped leg) | **Knocked down**, 2.5 s |
| Standing | Combat pushes him over | **Knocked down** for as long as Combat asks (1 to 9 s), without a wound |
| Standing | Blow to chest or belly of 200 J or more, after armour | **Disabled**, 20 s, with an internal injury |
| Knocked down or disabled | Any further hit that does damage; after a mere push only one to the head | **Unconscious** |
| Knocked down | Time passes | Standing |
| Disabled | Time passes | Standing, with 40% of his strength and slow internal bleeding |
| Internally injured | A second internal injury | **Unconscious** |
| Any | Health runs out | Dead or unconscious, as the game decides |

- The limits are for an average man. Toughness moves them between 70% and 150%.
- While knocked down or disabled he can neither attack nor defend.
- Unconscious by these rules always means alive: the game's own death roll is skipped.
- What throws a rider is below. Of these rules, only a blow to his head or an internal injury can, and only one stronger than his hold.
- A wound of 15 or more to an arm or leg weakens it for the rest of the battle (70% strength or speed).
- The player follows the same rules and gets a short message.

Through a tier 5 helmet, a full mace swing knocks down, but the same mace swung slowly doesn't. Through heavy plate, a two-handed hammer causes the internal injury. A one-handed mace manages that only from a galloping horse.

### On the ground, and up again (0.20.1; every number undecided)

The owner fell once and didn't know what to do, nor could the soldiers do much to them (2026-12-26). These rules are our proposal, settled with Combat and Battle AI. They hold **only for a man whom Combat lets choose** (`IFallenChoices`, Combat 0.16.4 and newer; the player, and soldiers while stamina is on). For anyone else the times in the table above stay.

| | Lies for |
|---|---|
| Pushed over | 2 s (`FallenPushSeconds`) |
| Thrown, or knocked down by a blow | 2.5 s (`FallenSeconds`); meant to be 3.5 s once he can also cover himself and roll |
| Disabled by an internal injury | As before, and he can't get up early |
| Held down by another man | As long as the hold lasts, then at least 1 s more (`PinnedLeast`). For everyone, with every Combat |

- **Getting up early:** once he lies still he may (`IFallen.TryRise`). Combat has the key, the breath and the soldiers' wish. Until he stands he is wide open, and a blow that would only stagger him puts him down again.
- **Two falls in a row** (`FallAgainWithin`, 6 s from standing to the next fall): then for 4 s (`SteadySeconds`) no push, throw or blow brings him down. An internal injury still does, and so does the man who already has him in his grip.
- **What others hear** (`IFallen.Of`): why he lies there, whether he may get up, and seconds. While he lies: until he starts to rise by himself. While he rises: until he can act, read from the game's animation at every tick.
- **How:** falling and rising is one animation. Early, we jump to its middle (`RiseFrom`) and let it run. If the jump doesn't take, it runs on from where it was, so he gets up a little later. If he is still in it 0.4 s after it should be over, we end it. **Nobody stays stuck.**
- **A thrown rider** (0.21.0) falls in several parts, and getting up is one of its own. We hold him at the end of the second part (`RiderLyingAt`); when he gets up, early or not, the game goes on by itself, without a jump. After the game's heavy fall we don't know in which part he lies, so nothing holds him there and he can't get up early. The game decides which fall it plays.
- **Only the game can show** whether the jump takes, how long getting up really takes and whether he can strike when the time says 0. The event `stands` in the report has all three.

### Riders: what throws them (`Unhorse.cs`, every number undecided)

The owner, 2026-12-26: "We need more mechanics to dismount cavalry, but it should be pretty difficult." The rules are our proposal.

A blow counts by its **push**, mass times speed, not by its wound. Armour stops an edge, but not the shove. Riding and the weight of armour hold a rider in the saddle. A push that isn't enough **shakes** him: he settles again (half in 3 s), but shakes from several men add up. For everyone alike, player and soldiers.

It takes a push of 66 to throw a light rider and 108 for a cataphract, at once or added up. A sword cut pushes 15 to 17, a mace 28, a two-handed axe 36, a hammer 38, a spear 40, a couched lance 202. Below a quarter of what it takes, nothing counts.

**Blows it takes** (0.20.0, real items' weights; one man strikes every 2.5 s, three men together every 0.8 s):

| | Light, one man | Light, three | Mailed, one | Mailed, three | Cataphract, one | Cataphract, three |
|---|---|---|---|---|---|---|
| Sword cut | never | 6 | never | never | never | never |
| Mace | never | 3 | never | 4 | never | 6 |
| Spear by hand | 3 | 2 | 4 | 3 | never | 4 |
| Winged spear by hand | 2 | 2 | 3 | 2 | 6 | 3 |
| Two-handed axe | 3 | 2 | 8 | 3 | never | 4 |
| Two-handed hammer | 3 | 2 | 5 | 3 | never | 4 |
| Hook, horse halted | 1 | 1 | 2 | 2 | 2 | 2 |
| He gallops into a winged spear | 1 | 1 | 1 | 1 | 2 | 2 |
| Couched or braced lance | 1 | 1 | 1 | 1 | 1 | 1 |

- **Dragged by hand, horse halted** (below 1.5 m/s; `Saddle.Drag`, 0.21.0). An average man with all his breath brings a light rider down in 6 s; two bring a cataphract down in 4 s, one never does. Whoever pulls is told how near the rider is to falling, 0 to 1, and one of five things: he comes off; he holds on, but they will get him; **he needs help**, because those who pull now never will; the horse is too fast now; or it can't be done at all. Several men add up, a strong one counts as at most two (`DragStrongest`), wounds count here, strength and breath come from Combat. A hit on the man who pulls makes him let go: that is Combat's. Published as `IRiderDrag` (0.21.1, contracts 0.3.13), for Combat. When he comes off, `IFallen` calls him thrown at once.
- Arrows and bolts never throw a rider.
- A horse that rears before a long spear shakes its rider too. A horse killed under him throws him by the game's own rule.
- A thrown rider lies on the ground for 2.5 s, like a man the game knocked down: another hit knocks him out.
- A strong blow to the head, or one that injures inside, throws him only when it is also stronger than his hold. What fells a man on foot no longer throws a rider by itself.
- Perks for throwing riders add to the push. `Tuning.SeatRules = false` brings back the game's rule: 45 to 70 damage at once with one of a few spears, so mail alone kept a man in the saddle.
- **Only the game can show:** whether the engine throws a man on our word without a wound, and how the fall looks while the horse moves on.

## 5. Bleeding

- Cuts bleed fast and slow down soon (halved after 18 s). Stabs bleed less but longer (halved after 40 s). A cut of 33 costs 11 more over 30 s.
- The neck bleeds most, then belly and legs.
- Blood loss weakens: at 50 health lost to bleeding, 40% of strength and speed is gone.
- Several wounds add up, to at most 3 health per second. Bleeding can kill.
- Internal bleeding doesn't stop, but ends in fainting, not death, after about two minutes.
- All bleeding ends with the battle.

## 6. Pacing

### The targets since 0.20.0

The owner, 2026-12-26, on highly lethal close quarters and on heavy armour that is "rare, and highly effective in changing how combat works (grapple and hammer fest on foot, otherwise borderline unstoppable on horseback)". The numbers are the manager's suggestion.

**Clean, full hits to the chest until he is down,** the middle of many tries. Target, 0.19, **0.20**:

| Armour | Sword | Dagger, close in | Spear | Two-handed axe | Two-handed hammer | Mace |
|---|---|---|---|---|---|---|
| Cloth, leather, light mail | 1-2; 2; **2** | 2; 3; **2** | 1-2; 2; **1-2** | 1; 1; **1** | 1; 1; **1** | -; 8-9; **2** |
| Mail 25 | 3-4; 4; **3** | 3; 4; **3** | 2-3; 3; **2** | 2; 2; **1-2** | 2; 1; **1** | -; 8; **2** |
| Mail 34 and a scale cape | -; 7; **5** | -; 8; **5-6** | -; 4; **3** | -; 3; **2-3** | -; 1; **2** | -; 9; **2** |
| Scale 48, ready | 10+; 18; **11-12** | 8+; 17; **12 or more** | 6-8; 11; **8** | 4-5; 11; **4-5** | 2-3; 8; **2** | -; 14; **3** |
| Scale 48, open, held or down | 3-4; 8; **3-4** | 2; 8; **2** | half; 5; **2** | half; 5; **2-3** | half; 8; **2** | -; 14; **3** |

- **Not reached:** a hammer fells a man in ordinary mail with one full hit to the chest, not two. Mail hardly dampens a blow; to change that it would have to.
- Blunt weapons don't care whether he is open, so "half" doesn't hold for them.
- A strong crossbow needs 7 on the heaviest scale, as before.
- Hits that glance, come tired or rushed do much less: half the force does less than 55% of the wound.

**Whole duels with Combat 0.16.0's rules** (a model: its timed blocks, breath, openings and recovery with our harm; two men alike, median, and nine of ten end within). "0.19" is what 0.19.2 would do with that Combat, with the blow that opens a man counting as one on an open man (section 11, q).

| | 0.19 | 0.20 | No end in 5 min |
|---|---|---|---|
| Tier 2, sword | 9 s, 20 | 14 s, 29 | 0 |
| Tier 4 (mail), sword | 19 s, 39 | 34 s, 74 | 0 |
| Tier 4, mace | 75 s, 105 | 22 s, 57 | 0 |
| Tier 4, hammer | 10 s, 32 | 7 s, 23 | 0 |
| Tier 4, two-handed axe | 12 s, 31 | 15 s, 36 | 0 |
| **Tier 5 (scale), sword** | 39 s, 88 | **111 s, 250** | 4% |
| Tier 5, sword, both only wait | 38 s, 82 | 146 s, 281 | 7% |
| Tier 5, sword and grapple | 19 s, 48 | 24 s, 53 | 0 |
| Tier 5, mace | 135 s, 185 | 64 s, 138 | 0 |
| Tier 5, hammer | 29 s, 80 | 17 s, 53 | 0 |
| Tier 5, two-handed axe | 33 s, 76 | 64 s, 129 | 0 |

- **The way out with a sword alone is the grapple** (less so by Combat's measured figures, below)**:** throw him, then stab. A man on the ground is open, so a sword needs three or four hits, a dagger two. The model lets each try about every 8 s and succeed in 35%; both are guesses. Half-swording and blows with the pommel would be Combat's to build; we have no rule for them.
- **Combat's own model says 35 s for tier 5 swords, ours 111 s.** The harm is not the reason; the habits of the simulated man are. Ours never used an opening at the start of a burst, waited for 70 breath instead of 70% of what he has left, held back whenever the enemy drew, also when he hadn't noticed, and had a skill of 100 for his harm where Combat takes his own. With Combat's four habits our model gives 35 s too (nine of ten within 92 s). Single steps: holding back only when he notices 53 s, his own skill 82 s, breath 109 s. Real men strike about as often as in Combat's version (0.18 to 0.35 blows arrive per man and second in the logged battles, 0.29 are begun there, 0.21 in ours), so **the shorter figure is probably nearer.** All other times in this table are too long in the same way.
- **The model again with Combat's four habits** and its measured grapples (0.21.0; the older hold: a try every 16 s, 7% end in a throw; a thrown man lies 2.5 s). An opening after a missed block lasts 1 s, as Combat has it, and 1.75 s for comparison:

| Median, nine of ten end within | 1 s | 1.75 s |
|---|---|---|
| Tier 2, sword | 7 s, 18 | 6 s, 16 |
| Tier 4 (mail), sword; mace; hammer; two-handed axe | 13 s, 35; 12 s, 39; 3 s, 11; 3 s, 19 | 9 s, 27; 8 s, 30; 3 s, 10; 3 s, 18 |
| **Tier 5 (scale), sword** | **36 s, 90** | 26 s, 66 |
| Tier 5, sword and grapple | 30 s, 71 | 23 s, 56 |
| Tier 5, mace; hammer; two-handed axe | 47 s, 100; 6 s, 24; 19 s, 57 | 33 s, 81; 6 s, 20; 18 s, 53 |

    None is without end. The grapple shortens a tier 5 fight much less than we thought: 17 s with our old guess of 35% success every 8 s, 33 s with the newer hold (every 27 s, 4%). In these figures nobody loses time or blows in a hold.
- **With Combat 0.16.5's faster swings, wind-ups by skill and the initiative after a block** (another model: Combat's own duels on a line, with our wounds, closeness and openings, weapons as the game has them, each soldier's own skill of 60, 130 and 200, wind-ups up to 20% shorter or longer by chance, no grapples; before is the same model with 0.16.4's numbers):

| Median, nine of ten end within | 0.16.4 | 0.16.5 |
|---|---|---|
| Tier 2, sword | 11 s, 19 | 7 s, 17 |
| Tier 4 (mail), sword; mace; hammer; two-handed axe | 14 s, 32; 26 s, 66; 5 s, 16; 3 s, 18 | 14 s, 30; 20 s, 56; 5 s, 16; 3 s, 17 |
| **Tier 5 (scale), sword** | 31 s, 74 | **26 s, 53** |
| Tier 5, mace; hammer; two-handed axe | 94 s, 123; 5 s, 27; 15 s, 40 | 68 s, 101; 5 s, 24; 14 s, 39 |
| Both patient, swords: tier 2; 4; 5 | 38 s, 82; 94 s, 271; 270 s, 47% without end | 17 s, 34; 27 s, 57; 55 s, 118 |

- **A two-handed axe against a sword,** same model, both of skill 150. The middle one of the game's 22 (1.5 kg, 1.14 m) wins 50% in light armour, 45% in mail, 43% in scale, and 37, 35 and 33% against sword and shield, as often as a sword does. The heaviest (2.0 kg, 1.36 m) wins 59 to 65%. Combat's simulation tries one of 3.0 kg, which the game doesn't have; that one wins 30 to 35%, 16 to 18% against a shield. **What decides is who hits first:** a hit cuts the other's blow off, and an axe needs 0.1 s longer. As quick as the sword, it would win 76 to 85%. So a tenth of a second swings the result, and these figures are only a direction. Breath adds 6 to 12 points, its poorer guard next to nothing, the handle nothing as long as both keep their distance. If the enemy stands 0.3 m closer, three of four hits on a man with a shield are with the handle, and the axe wins 6 to 12%. Nothing changed for it.
- **Tier 5 with swords only is too long in the model above,** because one opening isn't long enough to use: the next blow after a missed block comes 1.2 to 1.8 s later, and the man is open for 1 s. With Combat's `MissedBlockOpens` at 1.75 s the 111 s become 52, at 2 s 43, and none is without end. Tier 2 goes from 14 to 10 s. That number is Combat's.
- Nothing of this is measured in the game.

**Which older plan tests 0.20.0 replaced.** All of them stood for "low-tier fights take about four hits":
1. Few low-tier fights end within two hits (under 10%) → many do (over 20%).
2. Low-tier fights take 5 hits at the median → at most 3.
3. Most harm in tier 5 mace fights is blunt (over half) → they last under 0.6 times as long as sword fights.
4. Maces kill the armoured in fewer hits; the figures of two kinds of equipment lie between → both compare hits until he is out either way, killed or knocked out.
5. Wear: a plain sword does nothing to scale in 50 cuts and a good one under 6%, a mace breaks it, axe and hammer more than twice as fast. A cut through leather is tested with the tier 2 sword.
6. An axe needs at most 3 on an open man in scale.
7. Gear's list is compared with 0.19's wound figures, because its anchors were made with them.
8. A hammer throws a light rider with one blow → it no longer does.
9. "Inside" in the tests is 1.15 m, not 0.9 m, and a sword's loss is measured against 1.5 m. No limit was lowered for that.

### The plan's simple duels

Simulated duels between equals at a good distance, who stop half of all swings and a quarter of all stabs at every tier. (In Combat 0.4.0 a soldier with a sword turns 14% of stabs at skill 50, 32% at 150 and 59% at 300.)

| Duel (0.20.0; before) | Length | Hits on the loser | What did the damage |
|---|---|---|---|
| Recruits, pitchforks | 5 s; 7 | 3 | All pierce |
| Tier 2, swords | 4 s; 10 | 2, and 60% end within two | Half cut, half pierce |
| Tier 4, swords | 7 s; 12 | 3 | Half cut, half pierce |
| Tier 5, swords | 19 s; 28 | 8 | Half cut, half pierce; 16% bled out |
| Tier 5, maces and spears | 10 s; 15 | 5 | 37% blunt; 27% knocked out |
| Tier 5, two-handed axes | 14 s; 11 | 6 | All cut |

The paragraphs below tell how the older figures came about.

**What 0.3.0 changed** (before, now; average of 12 runs): recruits 8.3 to 7.2 s, tier 2 9.3 to 9.5, tier 4 11.7 both, tier 5 swords 28.8 to 27.5, maces and spears 16.6 to 14.5, two-handed axes 11.7 to 9.6. Tier 5 sword fights now last 2.9 times as long as tier 2, 3.1 before. Neither a weaker stab nor a little stiffer scale brings the 3 back; that would take away what scale should let through. So the test now asks for 2.8, and still for 3 with Combat's chances.

**What 0.3.3 changed:** two-handed axes 9.7 to 11.0 s, a little slower than swords at tier 2 (9.5). Tier 5 swords stay at 27.7, 2.9 times tier 2.

Stabs became harder to block, so more of them land. To keep the balance, wounds from points were lowered by 8%, arrows and bolts included. Low-tier fights still take about 4 hits; no more than 3% end within two. With Combat's chances by skill the picture is the same: recruits 6 s, tier 2 9 s, tier 5 28 s.

Heavy armour alone makes a sword fight almost three times as long. Better guarding by skilled fighters comes from Combat and will add to it. **Two-handed axes are the exception:** they end heavily armoured fights almost as fast as light ones.

**Skill gives no flat force** (0.12.0; the owner, 2026-12-25, `REQUEST.md`: "yes it can go"). The game adds force for each point of skill: one-handed 0.15%, two-handed 0.16%, polearms 0.07%, thrown 0.06%, bows 0.11%, crossbows none; the same in custom battles and campaigns. We take it out by the skill the weapon uses, so it is right with and without Skills. Perks and everything else in that factor stay. `Tuning.GameSkillForce` brings it back.

- **The duels above never had it,** and neither had Auto-resolve's figures. Real battles did, so they were harder than planned here; now they agree. With and without it, simulated (average damage of a hit that lands):

| Duel | Skill | Force it added | Damage per hit | Length |
|---|---|---|---|---|
| Recruits, pitchforks | 20 | 1% | 25.4 to 25.1 | 7.1 to 7.2 s |
| Tier 2, swords | 40 | 6% | 22.1 to 20.8 | 9.0 to 9.5 s |
| Tier 4, swords | 100 | 15% | 18.0 to 15.8 | 10.5 to 11.9 s |
| Tier 5, swords | 130 | 20% | 6.7 to 5.9 | 25.0 to 28.5 s |
| Tier 5, maces and spears | 130 | 16% | 15.2 to 13.0 | 9.2 to 14.9 s |
| Tier 5, two-handed axes | 130 | 21% | 26.5 to 21.2 | 7.6 to 10.9 s |
| Tier 5 gear, swords | 220 | 33% | 9.2 to 7.6 | 18.9 to 22.9 s |

- **With Damage alone** a man's skill now adds no force, only angles and gaps, unless another module gives him some.
- **Bows without Gear keep their rise,** because nothing else would then say what a good archer makes of his bow. So without Gear bows are the one weapon where skill still adds force.

## 7. How it maps to the game

We patch nothing. The game asks "models" for its numbers, and ours sit on top of whichever were active, passing on everything we don't change. Campaign perks, custom battles and War Sails therefore keep working.

| Part | Game model | What ours does |
|---|---|---|
| Armour and wounds | `StrikeMagnitudeCalculationModel` | Holds a swing to the spot that really hit. Resolves the hit when the game asks for the adjusted armour; answers with our damage |
| Knock-down, stagger, "another hit while down" | `AgentApplyDamageModel` | Decides these from our result, then falls back on the game's. Also decides how much force is left after an overpowered block (section 8) |
| Unconscious, not dead | `AgentDecideKilledOrUnconsciousModel` | Rules out death when our rules knocked him out |
| Weakness from wounds | `AgentStatCalculateModel` | Lowers attack, guard, reload and movement speed, and aim; then applies Combat's sprint and breath |
| Wear, bleeding, holding down | `InjuryLogic`, a mission behaviour | Applies a hit only once it has really happened; bleeding runs once a second |

If one of the four models is missing, we install none.

**Things about the game that shaped this**
- Health is rounded up to whole points, so bleeding is saved up and taken in whole points.
- A hit with no damage plays no reaction, but is still reported, so armour wears from hits it stopped.
- War Sails cleans up its model after a battle only when that model is on top. Ours passes the clean-up on. The same goes for the AI level.

## 8. Other modules

The module works with the normal game alone. Everything touching the contracts library is in a second small library, `OverhaulDamage.Contracts.dll` ([Bridge.cs](bridge/Bridge.cs)), loaded only when the contracts module is active.

**We publish**
- `IInjuries`: each soldier's injuries and fitness.
- `IKnockDowns`: Combat's pushes.
- `IFallen` (0.20.1, contracts 0.3.10): who lies on the ground and why, bringing a man down by a push or a throw, and getting up early (section 4).
- `ITroopBlows`: how many hits of one troop fell a man of another, for Auto-resolve, from their equipment alone and the same every time (0.8.0).
- `IHoldHits` and `IHoldSwings`: blows against a man who is held. On since 0.19.0 (section 11, l).
- `IWeaponPhysics`, worked out from the game's items until Gear publishes its own: per item and use. It knows nobody's own piece.

**We read** from Gear
- `IWeaponPhysics`: weight, length, balance and condition of the very piece the attacker holds (by man, slot and use). For missiles, and while Gear doesn't know the piece, a plain one of its kind. Its quality isn't used: workmanship is already read from the game (section 1).
- `IArmourMaterials`: what a listed piece of armour is really made of. The answer is final: listed plate is solid, also on the body. Its kinds are in another order than ours, so the bridge goes by name. For a piece that isn't listed, or without Gear, plate on body and shoulders counts as scale (section 2).
- `IRangedWeapons.TryGetArrow`: what an arrow's or bolt's head does. Its sharpness multiplies the shot's, before armour. Its wound factor multiplies the open wound once, before bleeding, never the bruise. The game's hit names the arrow itself, so nothing has to be remembered from the shot. Only for missiles; thrown weapons and unknown arrows count as plain. The figures for Auto-resolve count it the same way.
- `IRangedPace`: factors for the bow or crossbow in hand, on the game's own arrow, draw and reload speeds. We multiply the game's stats at every update, after wounds and before breath. The game sets them anew each time, in custom battles and campaigns, so nothing adds up.
    - **The arrow's speed is also its force:** the game squares the speed on impact against the bow's own, and our joules are proportional to that. So nobody multiplies by Gear's `Power`, and nothing is kept per missile.
    - **The game's flat rise of bow damage with skill goes,** for men whose last bow Gear knows. It stays with them until the battle ends, for arrows still in the air. Without Gear it stays. Crossbows have no such rise; every other weapon loses its own, with or without Gear (section 6).
    - Only bows and crossbows: the game has a perk for thrown weapons on the same speed.
    - His strength comes from Skills (`IFighterSkills.OfAgent`, 0.13.0), looked up at every update; 0 without Skills, outside custom battles, for heroes for now, and until Skills knows him. Gear's answer holds all of it, so nobody adds `Change` for `DrawWeight`. Skill is the game's own figure for the bow in his hand.
    - Auto-resolve's figures use strength 0 (section 11, m).
    - Auto-resolve's figures take the square of the arrow's speed too. They never had the game's rise with skill. They are damage per hit: how often a man shoots isn't in them.
- Gear always takes the place of our stopgap, whichever module starts first. Today its numbers are the same as ours, so hits come out the same with and without it.

**We read** from Combat
- `IHitDefence`: blocked or parried hits do nothing. The strain says how badly a guard was overpowered.
- `ICombatPace`: sprint and breath.
- `IAim`: how far shots stray, for the player and since 0.20.1 for soldiers (section 11, h).
- `IFallenChoices` (0.20.1): who may choose how he gets up (section 4).

**How many hits are needed** (`IHitsNeeded`, contracts 0.3.11; `HitsNeeded.cs`, `Forecast.cs`). Before a blow, Combat or Battle AI can ask whether one man can hurt another at all as he stands now: about how many clean hits with all their force, 1 to 100, with the better of his weapon's swing and stab. Armour and its damage, health, wounds, lying down, how open he is and the distance count; the attacker's breath, guards, shields, perks and difficulty don't. No answer when either is out of the fight or the attacker rides. It never rolls dice and changes nothing. Against thousands of rolled hits it is off by 6% in the middle and by 33% at worst. On ready scale: sword 14, spear 10, two-handed axe 6, mace 4, hammer 2.5; on open scale the sword 4, a dagger 2. An answer takes up to 0.07 ms and makes no garbage.

**Overpowered blocks**
- Combat decides whether a guard holds. We leave `DecideCrushedThrough` alone and decide only the force left.
- Share left = 1 - 1/strain, between 10% and 90%: 20% at strain 1.25, 50% at 2, 69% at 3.2.
- It is taken off once, in `CalculateRemainingMomentum`. The game multiplies the hit by it before our wound rules see it, so they must not reduce it again.
- **An attack that went past the guard** (a stab, or a guard still on its way) is told as `Open`. It met nothing, so all its force is left.
- When Combat says nothing, the game's own share stays: 30%. In War Sails campaigns, two-handed weapons keep 50%.

**Distance** (agreed with Combat's design, its section 5)
- Damage alone weakens hits for distance. Combat's load on a guard uses the speed at the spot that hit, which decides whether the guard holds, not the damage.
- Closing speed is the game's: the part of both men's movement that goes the way of the blow, half of it for stabs and 70% for swings. Running onto a spear hurts more, stepping back less.
- Shields and other objects keep the game's own force.

**Sprint, breath and guard speed**
- They multiply movement, swing (and thrust or draw) and guard speed, after injuries, also for soldiers nothing has happened to. Breath leaves reloading alone. A bow too strong for a man, a wounded arm and no breath are three different things, and multiply.
- Guard speed is that of whatever he guards with. With a shield it goes on the game's off-hand guard speed, so his sword doesn't slow down with it. That this stat is the shield's is a guess from its name.
- Values that make no sense count as 1.

**Pushes**
- We hand the fall straight to the engine, with the game's own last step of a hit. The steps before it, which take health and report a hit, never run.
- That step isn't public. If a game update renames it, or no fall starts within 0.25 s, we play the fall animation ourselves.
- Refused: anyone already down or disabled, mounted, swimming, out of the fight, or who can't be hurt at the moment.
- A pushed man is helpless like any other man on the ground, but since 0.6.0 only a hit to the head knocks him out (section 11, d), and since 0.19.0, while Combat's mount holds him, only a strong one (section 11, t).

## 9. What is checked, and what isn't

**Offline tests** (283): each numbered case, arrow heads and speeds, wear, bleeding, states, overpowered guards, pushes, distance, duels, and what armour and weapon are made of.
**Bows, against the real game libraries:** the game's own hit goes with the square of the arrow's speed; weak and strong archer, crossbow, javelin, unknown bow, no Gear, a change of weapon with an arrow in the air, a wounded arm, and twenty updates in a row. Both of the game's stat models set the three speeds anew.
**Only the game can show** that the engine applies the arrow's speed when an arrow leaves the bow but keeps comparing with the bow's own speed, and that soldiers aim higher with slower arrows.
**Against the real game libraries:** the models install on top of the custom battle's and War Sails' models, everything we don't change is passed on, and hits through the game's own damage code give our results. With a stand-in for Combat: force is reduced once, sprint reaches everyone, and pushes knock down without a wound. Scale, two-handed stabs, couched lances and workmanship are read from the game's own hit.
**With the real Combat module,** 0.3.0, 0.4.0 and 0.5.2: its own decision about a guard gives the force we let through, a stab past a guard loses nothing, a wounded arm weakens the guard, its sprint finds us and works, and its push makes a man fall and get up again. Both modules reported no error.

**0.20.1 was run with** Combat 0.16.4, 0.16.3, 0.16.2 and 0.15.1, Gear 0.4.1, Skills 0.3.1, and contracts 0.3.2, 0.3.6, 0.3.9 and 0.3.10. With the real Combat 0.16.4: throw, push, getting up early, two falls in a row, and a mount of 20 s. Never in the game.
**0.20.0 was run with** Combat 0.16.0 and 0.15.1, Gear 0.3.0 with lasting damage off and on, Skills 0.3.1, and contracts 0.3.2, 0.3.6 and 0.3.9. Never in the game.

**With the real Gear module,** 0.1.0: its arrow speed squared is its `Power`, counted once in the game's own hit, a bow that fits changes no speed, and a heavy crossbow reloads slower. Also a hit asks for the piece in his hand and the grip he used, falls back on a plain piece when it should, counts workmanship once, and 2,400 hits come out exactly as without Gear.

**Only the game can show:**
1. Whether a man stays down. Falling and rising is one animation; we slow it almost to a stop once he lies there. This is the riskiest part.
2. Whether AI soldiers stay put while helpless.
3. Whether bleeding to death looks right and counts for the right attacker.
4. The campaign's own models underneath ours. We haven't read them.
5. How the game loads the contracts library.
6. Speed in battles with hundreds of soldiers.
7. **Distance:** whether the engine reports the spot on the weapon as we read it, whether a spear close in still "hits with the point", and how far apart men really stand. The columns `along_m`, `reported_m`, `length_m`, `point`, `room_m` and `angle_loss` in the hit report show it. *Partly answered below.*
8. Whether the engine makes a pushed man fall, or our own animation has to, and whether he falls the right way.

**To try in a custom battle, once installed:** a mace to a helmeted head, then a light hit while he is down; a two-handed hammer to a plated chest; sword cuts on plate and on leather; a bow and a crossbow on mail; a lance charge; one deep cut, then waiting; and the same spear and sword from far away and pressed against the man.

**The report.** Each battle writes two files to `Modules\OverhaulDamage\Reports` when it ends: `hits-(date)_(time).csv`, every hit our rules worked out, and `events-(date)_(time).csv`, contacts that never reach our rules (blocked, parried, shield, friend, kick, horse, object, and `past guard`: the weapon broke through a guard and hasn't met a body yet, so nothing is taken; 0.14.0 called it `other` and gave a damage that nobody took) and men who go down, get up or fall for good. The newest 20 battles are kept; files with other names are never touched. During the battle nothing goes to the disk except `error.txt`, once, after a mistake.

- `share_given` is what the game says is left of the attack, `share_used` what our rules worked with, `share_next` what the next body gets.
- `force_game` → `force_spot` (held to the spot that hit) → `force_whole` (with `stab_share` and `factor_ours`) → `force_used`, in joules.
- `cuts` names what took force away or made the hit worse: `spot`, `light` (a light weapon behind a stab), `skill` (the game's flat rise we take out) and `angle` are ours; `guard` is Combat's strain or the game's own share; `spent` and `game` (its 0.15 for the shaft or arm) are the game's; `shaft` is a hit without edge or point; `windup` is the game's 15%, when we take it out (§11 o).
- Since 0.20.1, at the end: `armour_lost` and `armour_left` (share of the condition of this spot), `down` (`lying`, `rising` or `rising early`; empty when he stood), `armour_points` of the spot, `damage_rules` (what our rules worked out, before perks, difficulty and rounding) and `difficulty` (the share the game's setting leaves of it). `damage` stays what the game took. Since 0.21.0 the hand's position, for melee on foot (*Up close*).
- The event `stands`: when a man is really on his feet, why he fell, how long he lay and rose, how long we expected, whether the jump to getting up took, and how far he moved.
- `attacker`, `victim` and `time` link one man's hits. A stab that passes a friend close up isn't reported by the game at all.

**The first real battle** (25 December 2026, 219 men, Battanian Heroes and Picked Warriors, Damage 0.13.0, without Combat; 557 arrows and 1,160 melee contacts):

- **361 melee contacts had no force** (144 of 728 swings, 217 of 432 stabs) and did nothing. The game does this: after a sword has landed, its code leaves exactly nothing of the attack, yet lets the blade go on, so it touches another body. The check shows this in the game's own code. Our distance rules never change force.
- For **swings** the log fits: each zero has a landed swing of the same sword within a few lines. For **stabs** this can't be all: at least 45 zeros have no landed stab of that sword left to follow. Stabs that a guard, a shield or a friend stopped leave nothing either, but were not in that log; nor were attackers, times or the end of the movement, where a stab has no speed in the game's formula. The two later battles point to the start of the movement (below).
- **Force is as planned:** the Picked Warrior's sword 259 J a swing (256 from its item), the Hero's greatsword 430 (429); stabs 127 (117) and 204 (194).
- **Of hits with force** melee did 17 damage on average and 1% did nothing; arrows did 10 and 56% nothing. Mail and plate stopped every arrow that met them (311); arrows only hurt through gaps and bare places.
- **No sword knocked anybody down** by our rules (at most 83% of what it takes) and there was no internal injury, as intended for swords.
- **Settled:** the engine reports the spot on the weapon (all but 57 rows) and the point of a stab (91% of stabs). **In doubt:** `ContactOffsetM`. Stabs with the point are reported about 0.07 m short of the tip, not 0.2 m. That matters only close to the grip.
- **Not settled:** weak archers' softer arrows (555 of 557 came from Heroes, whose bow fits them), men staying down, bleeding to death.

**The next two battles** (25 December 2026, evening, about 10 against 10 each, Damage 0.14.0, Combat 0.7.1, Battle AI 0.2.0, Gear and Skills off; 209 melee contacts and 35 arrows that reached our rules). Small numbers: the counts are given so nobody reads too much into them.

- **Both files were complete** both times, without an error.
- **Melee contacts without force: 7 of 209.** For all 7 the game says itself that nothing is left, and marks them as a hit at the start of the movement; no other contact has that mark. Three are swings 0.04 to 0.06 s after a landed blow of the same man. Four are stabs against someone about 1.1 to 1.2 m away, more than a second after the man's last contact. So the game gives a stab that touches somebody as it begins no force, which would explain the first battle's crowd. Not our rules.
- **Most attacks start with 1.15:** the game's bonus for a fully wound-up attack (§11 o). With Combat's attack rules on (level 4 and up) 249 of 252 contacts had it, below that 88 of 127.
- **Arrows: metal stopped all 22 that met it** (18 mail, 4 plate). The other 13 hit bare places, leather or gaps. They left at about 110 J and arrived with 57 to 84 J beyond 35 m. The Hero's mail has 23 points and needs about 78 J, the Picked Warrior's 31 and 105 J, before angle and the layer above it. So that is what our rules said, not a mistake. Changed in 0.15.0: §11 n.
- **25 men fell, 7 of them by bleeding** (28%; the simulated duels say 25%). 9.5 landed hits per man, the duels say 11. The one who bled to death after his wounder had died counts as fallen by his own hand.
- **Nobody was knocked down,** knocked out or hurt inside. The hardest blow to a head had 66% of what it takes. There were no maces. Whether men stay down is still open, and so are Combat's pushes: its log shows none.
- **The player takes about 31% of the damage we work out,** by the difficulty setting. In the duel of 27 December (0.20.0) it was 25 to 32% for every hit that hurt: he lasted 14 hits and 88 s, and would have fallen to the fifth, after 41 s, without it. Everyone else takes what we work out, rounded up.
- **`ContactOffsetM`:** 55 stabs, 0.08 to 0.1 m short of the tip by weapon. But swings are reported from 0.2 m before the grip to beyond the tip, so one number doesn't fit both. Left at 0.2.

## 10. Build and check

```powershell
powershell -File Damage\build.ps1
```
```powershell
dotnet run --project Damage\tests
```
```powershell
dotnet run --project Damage\check
```

The last one also takes `-- --combat <folder>`, the folder of a built Combat module.

The build goes to `Damage\build` and installs nothing.

## 11. Options

Nothing here is decided by the owner. Each choice has one setting in [Tuning.cs](src/Rules/Tuning.cs), every alternative is built and tested offline, and **bold** is what is set now. All figures are simulated: none has been seen in the game. "Duel" is the median length of a fight between equals at tier 5.

### a. What an internal injury does (`InternalInjury`)

| Alternative | What happens | Tier 5 duel, two-handed hammers |
|---|---|---|
| **`Recovers`** | Helpless for 20 s (`DisabledSeconds`), then up with 40% strength | 3.5 s |
| `StaysDown` | Down for the battle but awake; faints after about two minutes, any hit ends it | 3.5 s |
| `KnockedOut` | Unconscious at once | 2.4 s |

In a duel it hardly matters, because the next hit finishes him anyway; in a battle it decides whether a man left alone comes back. Swords, axes and maces practically never cause this injury. **Recommended: `StaysDown`.** A man who gets up at 40% is an easy kill, while one who stays down leaves something to rescue, capture or finish. Set to today's rule until the owner chooses.

### b. The player (`Player`)

| Alternative | Difference for the player |
|---|---|
| **`Same`** | None |
| `UpSooner` | On the ground for half the time (`PlayerHelplessShare`): 2 to 4.5 s after a mace to the head, not 4 to 9 |
| `NotFinished` | Up sooner too, and a hit while he is down only does its damage. A second internal injury still ends it |

**Recommended: `UpSooner`,** if lying there turns out to be dull; otherwise `Same`. `NotFinished` takes away the danger that the whole system is built on.

### c. Two-handed axes and other heavy edges on metal (`HeavyEdges`)

| Alternative | Heavy cut on mail, scale and plate | Axe duel | Sword duel | Knocked out, axes |
|---|---|---|---|---|
| `Fast` | Meets 70% of the resistance | 8.3 s | 28.2 s | 9% |
| **`Middle`** | Meets all of it | 11.0 s | 28.2 s | 11% |
| `Slow` | Meets 150%, and 40% of its blow counts | 16.3 s | 28.2 s | 0% |

More resistance alone doesn't slow axes past about 12 s: their blow does the rest, so `Slow` has to weaken that too. **Recommended: `Middle`.** Axes stay the fast answer to armour and maces (15 s) stay useful.

### d. A man who was only pushed over (`Pushed`)

| Alternative | What knocks him out |
|---|---|
| `AnyHit` | Any hit that does damage, as before 0.6.0 |
| **`HeadOnly`** | Only a hit to the head; others do their damage |
| `Never` | Nothing but his wounds |

A real knock-down on top ends the milder rule. **Recommended: `HeadOnly`.** With `AnyHit`, one push and one cut to the hand take out a man in full plate.

### e. Wide points on scale (`WidePointOnScale`)

Spearheads, blades and piercing swings (behind them 0.25 to 15 kg) need a wider hole than an arrow. Average damage on light lamellar (48):

| | 1 (no rule) | 1.1 | **1.25** | 1.35 | 1.5 |
|---|---|---|---|---|---|
| Two-hander's stab | 36 | 30 | **21** | 16 | 11 |
| Best throwing spear | 37 | 31 | **22** | 16 | 10 |
| Scythe | 49 | 45 | **37** | 30 | 22 |
| Highland Spiked Club | 38 | 32 | **22** | 17 | 10 |
| Spiked Mace | 29 | 22 | **14** | 9 | 5 |
| Spiked Club | 20 | 14 | **7** | 4 | 4 |
| Sword duel | 27.7 s | | **28.2 s** | | 28.6 s |

Best crossbow 12, middling bow 2 and a couched lance 100 in every column. **Recommended: 1.25.** The Scythe stays too strong for tier 1 (it brings 564 J). That is its weight and speed in the game's files, so it is better corrected in Gear than by a rule that weakens every spear.

### f. Scale over mail (`SecondLayer`)

It takes the better layer against each kind of hit, plus a share of the other. Luxury Brigandine (53), joules to get through:

| Share of the second layer | Edge | Arrow | Spear | Blow taken up |
|---|---|---|---|---|
| Plain mail, before 0.4.0 | 530 | 180 | 180 | 21% |
| **0** (since 0.15.0 an arrow needs 140) | 689 | 180 | 180 | 51% |
| 0.25 | 822 | 215 | 224 | 56% |
| 0.5 | 954 | 250 | 268 | 62% |

**Recommended: 0.** The armour points already count both layers' weight; more would count them twice.

### g. Scale against edges

Full armour points against edges since 0.3.3 (axe duel 11.0 s, Menavlion's cut on light lamellar 18). Half above 25 points, as before: 9.7 s and 55. **Recommended: as now.** Choice c is the better knob for axes alone.

### h. Archery by Combat's spread (`CombatAims`, on since 0.17.0)

- **For soldiers too since 0.20.1 (`CombatAimsSoldiers = true`).** In 0.19.2 and 0.20.0 only the player had it. **That was the coordinating agent's choice, not a decision by the owner,** who said to keep the archery edits of 0.17.0 (2026-12-26).
- **What it does to soldiers.** Hits on a man, of 100 shots, by the game's figures and then by Combat's (a calculation; the soldier's own aiming mistakes come on top of both):

| | 20 m | 40 m | 60 m |
|---|---|---|---|
| Bow, skill 30 | 62 → 37 | 30 → 13 | 16 → 6 |
| Bow, skill 100 | 99 → 61 | 81 → 29 | 61 → 15 |
| Bow, skill 250 | 100 → 95 | 100 → 68 | 100 → 48 |
| Crossbow, skill 30 | 62 → 61 | 30 → 29 | 16 → 15 |
| Crossbow, skill 100 | 100 → 74 | 100 → 41 | 99 → 24 |
| Crossbow, skill 250 | 100 → 90 | 100 → 58 | 100 → 39 |

- The game's extra spread for a bow held too long and for turning goes; the one for moving stays. Battle AI's volleys already reckon with Combat's figures.
- **0.19.1 = 0.19.0 with 0.17.0's archery underneath.** 0.17.0 came from another agent working for the owner.
- **The player is asked about at each update.** In 0.17.0 his zero spread was remembered, so he kept perfect aim after Combat's archery was switched off in a battle. Since 0.20.1 nobody's figure is remembered: Combat works out a wound or a new weapon a moment after we hear of it, so what we kept could be the old one.
- **On (default, user 2026-12-26):** Combat's figure from `IAim`, asked at each update; perks, banners and the sea stay on top; zero hidden spread for the player while his camera/aim physically sways. Without Combat (or when `IAim` gives no answer), the game's own archery stands. **Off:** the game's aim, with our rise for a wounded arm.
- Combat's figure for skill 100 (0.83 degrees) hits a man at 50 m 21% of the time in a simulation, as its own table says.
- **Unknown:** how the engine turns its inaccuracy number into an angle (`InaccuracyPerRadian`, a guess of 1). Shoot at a wall from 50 m and measure. If soldiers miss far too much or too little in a battle, look here first.

### i. Shots between troops (`TroopHitEvery`, `TroopShotEvery`)

**Since 0.20.1** the figures count as the battle does: a man's blows add up until he goes down, so there is no fixed chance per hit to be knocked out. `KnockOut` is always 0, and `ToFell` counts every way out of the fight. A mace fells a legionary in 8.3 hits, 9.8 with the old way of counting; the figures of weapons with an edge don't change. Auto-resolve's own check then agrees in 8 of 9 battles.

**What 0.20.0 changes for Auto-resolve** (hits until a man falls; knocked out by each hit; hits until he is out either way):

| | 0.19 | 0.20 |
|---|---|---|
| Recruit on recruit | 4.2; 0%; 4.2 | 3.0; 0%; 3.0 |
| Recruit on legionary | 24.0; 0%; 24.0 | 18.7; 0%; 18.7 |
| Legionary on legionary | 16.5; 0%; 16.5 | 11.2; 0%; 11.2 |
| Mace on legionary | 11.6; 3.0%; 8.6 | 13.5; 11.1%; 5.4 |
| Hunting bow on legionary | 40.0; 0%; 40.0 | 42.4; 0%; 42.4 |
| Heavy crossbow on legionary | 15.9; 0%; 15.9 | 17.8; 0%; 17.8 |

So melee takes a fifth to over a third fewer hits, maces take more prisoners, and shots take slightly more. 

**Auto-resolve's own check with these rules** (`dotnet run --project AutoResolve\check`) no longer passes: 8 of 9 battles agree, 9 of 9 before. Fights are about a third to a half shorter (20 against 20 at tier 2 last 5 s, 11 before), and in 20 against 30 at tier 2 its units lose 9.8 men where single men lose 8.5. With our published figures 7 of 9 agree; the second one off is maces against swords at tier 5. Auto-resolve has to look at both.

For battles nobody plays we tell Auto-resolve how many hits fell a man. Between hits he bleeds, so the interval counts: 3.2 s hand to hand and 23.5 s for shots, both Auto-resolve's guesses.

| Shots | 3.2 s apart | **23.5 s apart** |
|---|---|---|
| Hunting bow on a recruit in cloth | 4.3 hits | **3.6** |
| Hunting bow on a legionary | 42.8 | **40.3** |
| Heavy crossbow on a legionary | 18.0 | **16.0** |

6 to 16% fewer hits, so the guess is not critical. Every weapon a man carries counts equally often and charging speed isn't counted. **Recommended: keep,** and give riders a charge later.

**A pair takes some 5 to 15 ms,** so it is worked out in the background, one after another, and the first question about a pair gets no answer (0.9.1). Alternatives: ask for the likely pairs when a campaign loads; fewer men per pair (`TroopTrials`; 600 instead of 1500 halves the time, and the figures are then 1.3% off on average instead of 0.5%); or save them to disk, which needs a way to notice that equipment or tuning has changed.

### j. How strong are thrown weapons?

By weight and speed in the game's files, javelins carry 2.4 to 4 times the energy we give them, throwing axes 1.8 to 2.9 times, throwing knives 5 to 11 times (Gear's list). The reason: **we don't work a missile's energy out from weight and speed. We take the game's missile damage times 1.6 J** (`JoulesPerMissileDamage`), a factor made to fit bows and crossbows. That damage is a number the game's makers balanced for play, and it doesn't follow weight and speed; knives were given very little.

| Alternative | Effect |
|---|---|
| **As now** | Best throwing spear 227 J, 22 on light lamellar; best knife 69 J |
| Energy from weight and speed | The spear would have 572 J and go through nearly everything; knives 305 to 370 J, more than a heavy crossbow |
| A factor for knives only, about 1.5 | They become useful against cloth and leather, and still fail on mail |

**Recommended: as now.** The game's weights and speeds are the doubtful half: half a kilogram at 33 m/s is far beyond an arm. Our 90 to 227 J for javelins is closer to what I'd expect of a real throw; that is my judgement, not a measurement.

### k. Gear's bows and arrows

Arrow heads count since 0.10.0, and what a man makes of his bow since 0.11.0 (section 8). Only with Gear; the numbers are Gear's and undecided.

**Average damage to a chest,** middle arrow, before and after. "Before" has the game's rise of 0.11% per point of bow skill, "after" the arrow's speed instead:

| Shot | Arrow, m/s | Draw time | Joules | Mail (25) | Light lamellar (48) |
|---|---|---|---|---|---|
| Hunting Bow, skill 100 | 64, unchanged | unchanged | 75 to 67 | 8.0 to 7.5 | 1.7 to 1.6 |
| Noble Long Bow, skill 100 | 85 to 55 | x 1.51 | 172 to 66 | 41 to 7.5 | 14 to 1.6 |
| Noble Long Bow, skill 250 | 85 to 80 | x 1.06 | 198 to 137 | 52 to 33 | 32 to 3.3 |
| Noble Long Bow, skill 300 | 85, unchanged | unchanged | 206 to 155 | 56 to 41 | 37 to 12 |
| Bound Crossbow, skill 100 | 97, unchanged | unchanged; reloading x 2.4 | 165 | 39 | 12 |

Measured before 0.15.0; on mail strong bows and the crossbow now do more (n). Times are factors on the game's own, whose length in seconds only the game can show.

**Ordinary soldiers,** over all bows they may carry:

| Tier | Bow types | Mean skill | Shot slower | Energy, against before | Mail, before and after | Crossbow types | Reloading takes |
|---|---|---|---|---|---|---|---|
| 2 | 15 | 41 | 7 | 86% | 9 to 8 | 4 | x 1.8 |
| 3 | 20 | 88 | 5 | 88% | 11 to 8 | 4 | x 2.1 |
| 4 | 15 | 105 | 5 | 84% | 15 to 9 | 6 | x 2.0 |
| 5 | 12 | 142 | 2 | 85% | 16 to 11 | 6 | x 2.3 |
| 6 | 2 | 210 | 0 | 81% | 23 to 13 | none | |

**What to decide:** nearly all of the loss is the game's rise with skill going away, not weak arms: 45 of 64 archer types draw their bows fully. The best archers lose most of it.

| Way | Effect |
|---|---|
| **As asked** (*built*) | Skill gives reach into heavier bows, steadier aim and cleaner hits, not stronger arrows. Bows do about 15% less energy |
| Raise `JoulesPerMissileDamage` for bows | Gets the average back, but crossbows share the number, and Gear's draw weights rest on it |
| Keep the rise for bows that fit | Closest to the game; counts skill twice for strong bows |

### l. Blows against a man who is held (`HoldHits`, on since 0.19.0; numbers undecided)

A fallback for Combat's grapples, in case the engine's own attacks don't work that close: a stab, a short swing, or a punch.

**Each blow counts once.** Combat 0.15.0 asks the engine for every blow in a hold or mount, bare hands included, and asks us when no hit has come 0.5 s after its moment; after three misses and no hit at all, at once. Which of them the engine carries out, only the game can show (Combat's report counts them).
- An engine hit by the same man on the same man within 0.5 s after ours does nothing (`HoldEngineLate`).
- An engine hit that took no health isn't noticed by Combat, which then asks us. That request counts as done (`HoldEngineEarly`).
- Combat's force for the blow (`IBlowStrength`) is taken once, on either way.

**Room:** Combat keeps the men 1.15 to 1.25 m apart, not 0.5 m, so since 0.19.0 a weapon up to that distance less 0.15 m can stab: swords do, spears don't. A stab that is refused is lost; Combat doesn't try a swing instead. **A punch** (`PunchJ` 24) takes about 5 health from a bare face, and never knocks down.

The figures below are for 0.5 m. Armour, gaps, wounds, bleeding and knock-downs follow the ordinary rules. Blades over 0.6 m can't stab. A stab has 60% of its usual energy, a swing 40%.

**Repeated stabs find gaps:** the first already looks harder than usual, each further one in the same hold more so. After 2 s without a stab, or when either man is out, it starts again. A middling dagger, skill 100:

| Victim | Damage of the 1st, 4th and 8th stab to the chest | To the face, 1st and 8th | Out after a whole hold of 11 stabs, chest |
|---|---|---|---|
| Recruit | 31, 31, 31 | 47, 47 | 100% |
| Mail | 23, 30, 30 | 41, 45 | 100% |
| Lamellar and plate | 5, 8, 11 | 11, 20 | 57%; 88% by the face |

| Alternative | Setting |
|---|---|
| **Stabs work their way to a gap** | `HoldGapEach` 0.5 |
| Every stab alike | `HoldGapEach` 0 |
| Milder overall | lower `HoldStabForce`; a hold is then less of an execution |

Swings at a recruit's face: mace 15 (a full swing 42), sword 22, great axe 4, because only its shaft fits. **Recommended:** as set, but judge it with Combat's holds: men in mail don't survive a whole one, so how often a hold succeeds decides the balance. Still missing: perks and the difficulty setting don't count in these blows, and only the engine can show how the body reacts.

### m. Strength

- Damage uses strength only for bows, and Vigor nowhere, so nothing is counted twice. A pushed man lies as long as Combat asks.
- **Harder throws** would come here, as a factor on `Strike.EnergyJ` of thrown weapons only. Skills drops the bonus of the Strong Arms perk for it, and both changes have to come in the same step: with the perk still there strength counts twice, and without our factor it is lost. We haven't looked up where the game applies that perk.
- **Bows:** built in 0.13.0. Strength enters once, through `IRangedPace`. Our factor for throws must not touch arrows and bolts. By troop type, middle values, on mail 25:

| Tier | Bow types | Strength | Share of the bow's energy | Damage on mail | Types too weak for a bow |
|---|---|---|---|---|---|
| 2 | 15 | 0.00 | 90%, unchanged | 7.4 | 7 |
| 3 | 20 | 0.03 | 96.5 to 96.7% | 8.3 | 5 |
| 4 | 15 | 0.20 | 93.5 to 95.3% | 9.1 to 9.5 | 5 |
| 5 | 12 | 0.33 | 98.7 to 99.4% | 10.3 to 10.7 | 2 to 1 |
| 6 | 2 | 0.39 | 100% | 13.0 | 0 |

  It only helps men whose bow is too strong for them. Most gain: Veteran Forester 77 to 86%, Nord Marksman 83 to 91%, Aserai Bahriyyah 85 to 92%. The Fian and the Fian Champion already draw fully and gain nothing here. Crossbows don't use strength.
- **Auto-resolve's figures can't use it yet.** They are about troop types, so they would need `OfTroop`, which answers nothing so far, and is for the main thread, while we work the figures out in the background and keep them. It would take: Skills answering on the map, reading the strength when the question comes in, and working the figures out again if it changes. Until then archers shoot a little harder in a custom battle than in those figures: about 2% at tier 4, 1% at tier 5.
- If Vigor drops out of Combat's throw, nothing changes here.

### n. Strong bows and mail (`MailFullPoints`, `MailShareAboveFull`)

Strong bows and crossbows should get through mail; in three battles no arrow did. **Since 0.15.0** mail's armour points above 20 count half against arrows and bolts. A share of 1 brings the old rule back. The numbers are undecided.

Average damage to a chest, plain head (sharpness 1), at the bow, before and now:

| Shot | Mail 25 | Mail 32 | Mail 50 | Light lamellar 48 |
|---|---|---|---|---|
| Hunting bow, 67 J | 7.5, same | 4.8, same | 1.6, same | 2, same |
| Middling bow, 94 J | 10.8 to 13.6 | 5.8 to 6.6 | 2.0, same | 2, same |
| Noble Long Bow drawn by a strong man, 137 J | 28.9 to 32.5 | 14.5 to 24.5 | 2.5 to 6.4 | 3, same |
| Best crossbow, 165 J | 38.9 to 41.6 | 26.2 to 35.6 | 2.7 to 17.4 | 12, same |

- **Only arrows and bolts** (points with less than 0.25 kg behind them, `WidePointFromKg`). Throwing knives, axes and spears don't count: the lightest knife weighs 0.56 kg. Tried for every point, it made stabs too strong against mail: a tier 5 sword on mail 32 from 21 to 29, a spear on mail 50 from 6 to 14, a two-hander from 20 to 42. Fights between men in mail got 5 to 10% shorter (spears 11.2 to 10.1 s). So stabs, thrown spears, lances and all duels in §6 are as they were.
- **Mail and scale:** scale now stops arrows better than mail at every value (32 points: 103 J and 88 J). Before, mail was the better one above 28 points. Against spears nothing changed: scale is better up to about 49 points, mail above.
- **Scale over mail** is still never worse than either layer alone. Luxury Brigandine (53) now takes 140 J from an arrow instead of 180, by its scale; against spears still 180.
- **For Auto-resolve,** hits to fell a man in mail: heavy crossbow on tier 4 4.4 to 4.1 and on a tier 5 sergeant 9.4 to 7.2; long bow 7.7 to 7.2 and 17.5 to 15.7; hunting bow 12.4 to 12.3 and 28.0 to 26.8. All others are the same.
- **Distance still costs more:** at about 60 m, with 65% of the force left, that long bow does 6 on mail 32, as before. With Gear's bodkin head it does 13 instead of 6.

**Open, for the next version: mail above about 49 points stops arrows worse than leather of the same value.** Leather needs 2.4 J a point in full, mail from 20 points on only 1.7 J. At 60 points and 168 J, mail lets 10.8 damage through and leather 7.9. No leather goes above 48 points and no mail body armour either, but 8 mail helmets of 51 to 55 points do. Gear's fix: **mail never counts for less than leather of the same value.** It is small on those helmets (average damage to the head at the bow, helmet alone):

| Helmet | An arrow needs, now and fixed | Strong long bow, 137 J: old rule, now, fixed | Best crossbow, 165 J: old rule, now, fixed |
|---|---|---|---|
| 51 points | 121 and 122 J | 3.8, 8.8, 8.0 | 4.2, 24.9, 23.6 |
| 53 points | 124 and 127 J | 3.8, 7.2, 6.0 | 4.2, 22.4, 20.2 |
| 55 points | 128 and 132 J | 3.8, 5.9, 4.5 | 4.2, 20.0, 17.1 |

So most of what these helmets lost comes from the rule itself, and the fix leaves that.

Not chosen: mail a quarter weaker against points (weak bows gain on light mail too), or a quarter more force for every shot (also opens lamellar: best crossbow with bodkin 25 to 43).

### o. The game's 15% for a full wind-up (`GameWindUpForce`)

**Undecided; built in 0.16.0, and as set nothing changes.** The game gives a fully wound-up attack in the hand 15% more force. With Combat's attack rules on, 249 of 252 contacts had it on 25 December, below them 88 of 127. Combat didn't mean that; it guesses, unchecked, that its wind-up rule causes it.

**The simulated duels and Auto-resolve's figures don't include the 15%.** So with it, real fights are a little shorter than planned here. Average of 12 runs:

| Duel, everybody wound up | **15% stays (now)** | Taken out (as in §6) |
|---|---|---|
| Tier 2, swords | 8.4 s | 9.6 s |
| Tier 4, swords, mail | 10.4 s | 11.8 s |
| Tier 5, swords, lamellar | 26.0 s | 28.3 s |
| Tier 5, swords, mail | 17.8 s | 20.1 s |
| Tier 5 against tier 2 | 3.1 times | 2.9 times |

- `Tuning.GameWindUpForce = false` takes out just that bonus, once, for the player and soldiers alike, with and without Combat. An attack with less than its whole force left loses nothing more, and behind a broken guard it goes before the guard takes its share.
- Only for hits on people. Hits on horses, shields and things, and the stun a blocked heavy attack gives, keep the game's rule. Missiles and couched lances never had it.
- The report then names it `windup` in `cuts`; `share_given` still shows the game's 1.15.
- **Combat suggests** switching it off if fights end too quickly in the next battle.

### p. Tired blows (`TiredBlows`, on)

**The owner's wish** (2026-12-26): "Swing speed and strength should decrease based on that stamina". Combat says how strong the released blow is (`IBlowStrength`, 0 to 1); we multiply the force of swings and stabs by hand with it, once, before armour.

- Never for shots, couched or braced lances, kicks, bashes, fists and horses. No answer, or no Combat: 1.
- **Not counted twice:** the game takes the force from the weapon's own speed, not from how fast this man swings now. A broken guard's share and the 15% for a wind-up are already in the game's figure and stay as they were.
- **Faster swings** (for Combat 0.16.5): a man who swings 15, 30 or 50% faster by `SwingSpeedMultiplier` hits no harder; checked with the game's own code. Only the weapon's own swing speed raises the force, with its square, so nobody should change that. In the duel model speed alone hardly changes how long fights last; if the force rose with 30% more speed, men in mail would fall in 3 s instead of 13.
- A weaker blow also knocks down and staggers less, and gets through armour less often. The report names it `tired` in `cuts` and shows it in `blow_strength`.
- **Blows in a hold** too: since Combat 0.14 it gives a new figure for each of them, and takes nothing off itself. That holds for the engine's own hit in a hold and for the ones we deal (`HoldHits`).
- **Checked with the real Combat 0.14.0:** at zero breath a swing has 75% of its speed and 56% of its force. The game's figure for the hit doesn't notice the slower swing, so nothing counts twice. A slower blow also strains a guard less; that is Combat's side, and what gets through is weaker once.

### q. Openings (`OpeningsDecide`, on; numbers undecided)

A cut or stab by hand seeks gaps by how ready the victim is. Combat's `IReadiness` gives the seconds until he can answer; half a second or more is wholly open (`OpenFullyAt`).

- Ready: `ReadyGapSeek` -0.5. Wholly open, down, or struck from behind: `OpenGapSeek` 5 (-0.4 and 2 up to 0.19), and up to twice as much with a dagger's point (`ShortPointSeek`). In between evenly. 0 is as without the rule, reached at 17% open.
- **The blow that opens a man doesn't profit from it** (0.20.0, `Openings.cs`). Combat 0.16.0 opens a man whose block came at the wrong moment while the blow that got past it is still landing, and tells us `Open`, not `Overpowered`. So we go by how open he was at the last tick. Without that, about 80% of all hits met an "open" man, and tier 5 sword fights took 31 s instead of 111 (section 6).
- The rest of this section was measured with 0.18 and 0.19.
- **UNDECIDED, the owner has still to choose:** -0.4, or the -0.8 of before (0 reached at 29% open). Both sets of figures are below and in s.
- **The share of open hits in the plan's test** (tier 5 lasts at least 2.8 times as long as tier 2) was 35%, a guess, until 0.19.0; at that share -0.4 gives only 2.6. The limit is unchanged. The share is now the one the model of whole duels (s) measured, two men alike who fight in bursts: **22.5% at tier 2, 22.0% at tier 5** (23.7% at tier 4), which gives 2.9. **To confirm:** the `open` column of the next real battle. Nearer a third, `ReadyGapSeek` goes back towards -0.7, the mildest value that passes at 35%.
    - How it is counted: each hit by how open the man was. Hits that didn't break a guard: 22.9, 24.3 and 22.4%. All hits, those that broke a guard as not open: 21.3, 22.4 and 20.8%. The figures used count such a hit with the effect it has, a sixth.
    - The margin is small: the test fails from about 25% on. Against a man who only spams, 36, 52 and 58% of the hits meet an open man, and those fights are shorter (s).
- **Unknown to Combat, or no Combat: as without the rule,** also from behind and for a man who is down.
- **The blow that beats a guard** counts as before, neither ready nor open: the guard turned it aside and took its share, and the opening it makes is for the next blow.
- Blunt weapons, missiles and couched lances don't notice.
- **Auto-resolve's figures** don't use it. What 0.20.0 changes for Auto-resolve is in section 11, i.
- **The player's own** missed parry and broken guard count since Combat 0.14.0; before, he counted as readier than he was.
- **Why not 2.5,** as first proposed: with a third of the hits on open men, tier 5 then lasted 2.7 times as long as tier 2, below the 2.8 the tests ask for.

| Share of hits on a wholly open man | 0 | 10% | 25% | 35% | 50% | 90% |
|---|---|---|---|---|---|---|
| Tier 2, swords, ready -0.4 (without the rule 9.5 s) | 10.5 s | 10.1 | 9.7 | 9.4 | 9.1 | 8.1 |
| Tier 5, swords, ready -0.4 (28.2 s) | 41.1 s | 33.2 | 26.9 | 24.0 | 20.4 | 15.2 |
| Tier 2, swords, ready -0.8 | 11.7 s | 11.1 | 10.6 | 10.0 | 9.5 | 8.1 |
| Tier 5, swords, ready -0.8 | 72.1 s | 49.7 | 34.5 | 28.7 | 23.0 | 15.6 |

How often soldiers really hit an open man has to be read from the `open` column after a battle.

### r. Blows that armour stopped (`ILandedBlows`)

Combat may let a man recover longer when armour stopped his edge or point. We tell it, at the moment of the blow only, whether armour let through no wound, whatever the bruise, and what the blow took before the difficulty setting. Never for blunt weapons and hits with the shaft, which make no wound anyway.

**With Combat 0.14.0** an edge or point that armour stopped costs 0.35 s more recovery. Combat asks us inside its own step for the hit and uses its estimate only when we say nothing.

### s. Whole duels with Combat 0.14.0's rules (a model, 2026-12-26)

For Combat 0.16.0 and Damage 0.20.0 see section 6.

Combat's own model of two swordsmen (guards, parries, breath, haste, recovery) with our rules for the harm, both men with the troop's armour and sword, skill 60, 130 and 200 at tier 2, 4 and 5. Every hit makes a man reel for 0.5 s, whether armour stopped it or not, so spammers hit each other open nearly always. Nothing of this is measured in the game.

| Median seconds: Damage 0.16; 0.18 with ready -0.4; with -0.8 | Tier 2 | Tier 4 | Tier 5 | Tier 5 to 2 |
|---|---|---|---|---|
| Ordinary (bursts, then rest) against the same | 12; 13; 13 | 29; 31; 35 | 81; 75; 95 | 7.0; 5.9; 7.0 |
| Bursts against a spammer | 6; 6; 6 | 16; 13; 14 | 36; 24; 24 | 6.5; 4.2; 4.0 |
| Waits for openings, against a spammer | 7; 10; 11 | 18; 32; 43 | 44; 75; 118 | 6.0; 7.5; 10.5 |
| Two spammers | 5; 4; 4 | 11; 7; 7 | 27; 14; 14 | 5.8; 4.0; 4.0 |

| How often he beats the spammer, the same three | Tier 2 | Tier 4 | Tier 5 |
|---|---|---|---|
| Bursts, then rest | 68; 73; 73% | 72; 84; 86% | 78; 90; 91% |
| Only waits for openings | 54; 55; 55% | 61; 57; 58% | 68; 69; 67% |

- **Waiting alone doesn't reach the openings:** only 6 to 14% of his hits meet an open man. He sees it, draws back and strikes in about a second; an opening lasts 0.5 to 0.8 s. Whoever keeps his weapon drawn could do better; the model doesn't try that.
- **Ordinary fights at tier 5 are long:** no end after five minutes in 7% (0.16), 11% (-0.4), 18% (-0.8). Two men who only wait: 4, 13 and 34%. Against a spammer nearly all of them end.
- The plan's 2.8 is for clean hits without guards: kept with -0.8, and with -0.4 at the share of open hits measured here (see q).

### t. A man held down in a mount (`Mounted`). UNDECIDED, the owner has still to choose

| Alternative | What knocks him out |
|---|---|
| **`StrongBlow`** | Only a blow that would knock down a standing man, or injure him inside. Lighter ones cost health as usual and add up |
| `AsOthers` | Any hit to the head that does damage, as with every man who was pushed over |

- **Why:** Combat's blows in a mount all go to the face, so with `AsOthers` the first one that does any damage ends it. The owner's brief for Combat says that the man on top can attack until his stamina is gone or he lets go.
- The same for the player and soldiers, whoever strikes. Everyone else on the ground keeps the rules of d.
- **How we know:** he is on the ground and still has a partner (`IGrapples.TryGetPartner`). Combat ends every other hold as soon as one of the two is down.
- **When the mount ends** he lies there for at least 1 s, and for as long as his time still runs: at most 2.5 s when he may choose how he gets up, otherwise up to 9 s. The ordinary rule holds again: one light blow to the head then knocks him out.
- **A heavy, quick mace** can be a strong blow even in a hold, against a bare head.
- A light blow neither shakes him out of lying there nor changes how long he lies.
- **How long he lies** (0.20.1): as long as the hold lasts. Before, he got up after 9 s in the middle of it and Combat brought him down again.

### Further ideas (text only)

- **Mercy blow:** a dagger on a helpless man in plate always finds a gap.
- **Ringing helmets:** a blow under the knock-down limit leaves a man slower to guard for a second or two.
- **Arrows that stick:** each one in a leg or arm slows him a little until he has time to pull it out.
- **Bandaging:** a man who stands back for ten seconds stops his bleeding; Battle AI would send him back.
- **Broken shafts:** a hit by the shaft at high strain breaks a spear. Needs weapon wear, which is on hold.
- **Falls in armour:** a heavy man who is thrown takes a bruise by his weight.
- **Scars into the campaign:** an internal injury means longer healing. Belongs to Units or Aftermath.
