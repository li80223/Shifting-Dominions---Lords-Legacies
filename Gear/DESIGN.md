# Gear: design

Module `OverhaulGear`, for Bannerlord v1.5.7 with or without War Sails v1.3.7.

**State:** v0.4.1. On its own it changes nothing. With the contracts module it publishes the stats for each use of an item and for each piece a man carries (section 8), and the ranged rules (section 14), which nobody reads yet. The rules for unit stocks, supply, smithing and loot (section 16) and for wear of weapons (section 4) are tested code that nothing uses. Version 0.1.0 has run in the game (section 17); 0.4.1 is checked offline only.

**Newest (2026-12-26):** armour wears in battle. Gear says how much each piece takes (section 18, version 0.2.0). Weapons, shields and repairs still wait.

**Before that:** the user wants the stat conversions of skills and gear first (2026-12-24). Condition, wear, breaking, repair and shields that stay damaged are **put off**. Their rules and tests stay, unconnected. Later that day the user asked for the logic of everything planned, to narrow down afterwards: so ranged weapons, stocks, supply, smithing and loot now exist as rules (sections 14 and 16) with their options (section 15). The list of all weapons and armour is done ([list](list), section 13); Damage 0.3 took over the three corrections it suggested, and Gear corrects the material of a few armour pieces.

"Checked" means read in the approved decompiled code or the game's data files. "Guess" means nobody has seen it.

## 1. What the user asked for

From `REQUEST.md` item 5, with 1.2, 2.2, 4.5 and 6.2:

- A weapon's stats are **weight, balance, length and quality**.
- **Ranged weapons should operate differently.** How was settled later (sections 5 and 10).
- Units and their equipment needn't match closely. **Generic infantry weapons of several tiers** replace the ones that break.
- **Commanders, companions and the player** get better standard gear. Whether it breaks is a **state machine**: poor upkeep, abuse, or something crazy happening, weighed against its quality.
- That makes weapons **much more accessible**. Technology and settlements decide a lot about what there is.
- Rising in tier takes **better equipment and perhaps horses**. Savage troops can improve theirs.
- Settlements **make and repair** gear by their technology.
- Double daggers guard better than one, but don't stop a two-handed hammer or a fast longsword.

On 2026-12-23 the user also settled our seven questions (section 10). Those decisions are marked *decided*. Everything else here is our suggestion.

## 2. What the game does today

| Fact (checked) | What it means for us |
|---|---|
| An item has weight, length and centre of mass, and a tier from 0 to 6. Several weapons have more than one use, each with its own length and centre of mass | The four stats are there. No new item data is needed |
| A single piece can carry one *modifier*, such as "Rusty" or "Masterwork". Every weapon group has five: poor, inferior, fine, masterwork, legendary | Workmanship is there too |
| In a melee hit the modifier's speed counts, but its damage doesn't in the code we read. For missiles both count | A "Dull" sword cuts as well as a good one. Damage has to look at condition itself, and it can |
| Items have **no condition**. Equal pieces lie in one stack and can't be told apart | Condition needs a home (section 4) |
| Modifiers are saved with the item. On loading, one the game doesn't know is dropped and the item stays, both for heroes and in baggage | A safe place to keep condition |
| Soldiers own nothing. In each battle they get random pieces from their troop's sets. In a campaign each gets a random modifier too: about 4 in 10 are poor or inferior | We can choose these pieces ourselves. A unit's gear would then look the same from battle to battle |
| Shields are the only arms with hit points. They break at 0 and are whole again in the next battle | Section 6 |
| The step that takes a broken shield away is public (`Agent.RemoveEquippedWeapon`) | It should work for a broken sword (guess: what the soldier then draws) |
| Every melee contact is reported (`OnMeleeHit`), blocked ones too, but **without the force** when a weapon blocked it | We need Combat's strain to wear guards properly |
| Loot: the player gets items from the fallen. AI lords get **gold instead** | AI lords have no arms to count |

Not read: SandBox, which holds the campaign's own battle models. It needs the user's yes.

## 3. What we would own

| Game part | What we would change | Status |
|---|---|---|
| `SmithingModel` | Quality limited by the place; melting down broken arms; repair costs | Ours in `MODULES.md` |
| `BattleRewardModel` | Only the loot from the fallen: `GetLootedItemFromTroop`, `GetExpectedLootedItemValueFromCasualty`. Renown, influence, morale, gold, prisoners and ships are passed on | Ours in `MODULES.md` |
| `Mission.DecideAgentSpawnEquipment` | A patch after it: soldiers get their unit's arms, heroes their pieces' condition | Ours in `MODULES.md` |
| Weapon and shield condition, unit stocks | Our own data | Nobody else's |

- War Sails wraps `BattleRewardModel`. We wrap whatever is active and pass on what we don't change.
- **Not ours:** what a hit does, including to a shield (Damage); whether a guard holds (Combat); which goods a town makes and their prices (Technology); soldiers' stats, such as reload and aim (Damage); which skill a weapon uses, and perks (Skills).

## 4. First rules

The code is in [src/Rules](src/Rules), every number in [Tuning.cs](src/Rules/Tuning.cs). All numbers are first guesses.

### The four stats
- **Weight, length, balance:** exactly as Damage's stopgap works them out (`Damage/bridge/Bridge.cs`), so nothing jumps when Gear takes over. Balance is centre of mass divided by length: 0 is all weight in the hand, 1 all at the tip.
- **Quality**: tier divided by 6, so 0 to 1, as in the stopgap, **plus workmanship**, from -0.25 (poor) to +0.25 (legendary). The stopgap can't see workmanship, because it only gets the item's id.
- Two things the stopgap can't do, and we must not lose or repeat:
  - It answers for an item's **main use** only. Damage itself uses the exact use of each hit, but would switch to Gear's coarser answer as soon as we publish.
  - It knows no **piece**: one answer for every sword of that kind.

  The wider contract (section 8) covers both: `Items.TryPlain` answers per use, for ammunition too, and `BattleArms` per man, slot and use.
- **Workmanship moves quality and nothing else,** by its full step on every tier. So a single piece can lie below 0 or above 1, up to 1.25 for a legendary tier 6 one. Plain pieces stay from 0 to 1.

### Condition: a state machine (*put off, 2026-12-24*)

| From | What happens | To |
|---|---|---|
| Sound | Use or neglect, wear 35% | **Worn** |
| Worn | More of it, wear 70% | **Damaged** |
| Worn or Damaged | Any use may break it. The chance grows fast with wear | **Broken** |
| Any | A freak load: strain or force at twice the ordinary or more. Rare | **Broken** |
| Worn | Care in the field, slowly | Sound |
| Damaged | A smith who can handle its tier | Sound |
| Damaged | A lesser smith | Worn |
| Broken | Can't be mended | Replaced, or made anew |

- **Quality** makes a weapon up to three times tougher.
- **Abuse:** walls and trees, armour, and guards against heavy weapons wear most. Flesh hardly wears at all.
- **Kind:** spear shafts wear fastest, blunt weapons slowest.
- Neglect alone never breaks a weapon; it breaks when used.
- What condition does in a fight: Damage's rule already makes edges and points up to half as sharp. Bows and crossbows lose power the same way.

Share of weapons broken after hard battles in a row, four days apart, no smith:

| | 8 battles, cared for | 8, neglected | 15, cared for | 15, neglected |
|---|---|---|---|---|
| Sword, tier 1 | 3% | 66% | 94% | all |
| Sword, tier 3 | 0% | 19% | 7% | 98% |
| Sword, tier 5 | 0% | 1% | 0% | 58% |
| Spear, tier 3 | 1% | 57% | 84% | all |
| Mace, tier 3 | 0% | 0% | 0% | 26% |

If a whole unit starts with new weapons, they all go in the same week. So a new unit should start with a spread of wear.

### Where condition lives (*put off*)

Equal swords share a stack, so an exact number per sword can't follow it through baggage and trade. We suggest two layers:

1. **The state is a modifier of our own:** "Worn Masterwork Sword", "Damaged Sword". The game then saves it, shows it, prices it and keeps such pieces apart by itself. Each weapon group needs one per workmanship and state, about 200 short lines in a data file that a small script writes. They belong to no modifier group, so loot and smithing never hand them out by chance.
2. **The exact wear** is kept only for arms a hero carries, in our own list by hero and slot. If something else lies in the slot now, the wear starts from its state again.

Both survive saving. Our list is a `List<string>`, as in Units, so a save needs no types of ours.
**Removing the mod** loses the condition, but also the workmanship of worn and damaged pieces: a "Worn Masterwork Sword" comes back as a plain one. Mending them first avoids that.

### Two kinds of gear (*put off, with spares and supply below*)

| | Soldiers | Commanders, companions, player |
|---|---|---|
| What is kept | Numbers per unit: kind, tier, in use and spare | Each piece |
| Condition | A share breaks per battle, by the same rules | The state machine, piece by piece |
| When it breaks | Replaced from spares: own tier first, then the nearest below, better ones last | Their own problem: a spare, a smith, a shop |
| Care | By itself, when the party rests or is in a town | By itself, but a damaged piece needs a smith |

- Spares come from loot, towns and broken-up better gear. A unit that only gets poorer spares sinks in gear tier.
- A man without a spare fights with his second weapon, then his fists.
- Without the Units module there is one stock per party instead of per unit.
- Spares are a **number per unit** ("12 spare spears, tier 2"), not items in the baggage. Loot can be turned into spares (*decided*).
- Upkeep runs by itself. Only heroes' damaged pieces need a smith (*decided*).
- AI lords' men will run short of arms too, but later (*decided*). Until then their soldiers always have what their troop type says. That favours them, and it is the same gap Technology names.

### Which spare can replace what

The new weapon skills (`RULES.md` §6) are blades, blunt with axes, spears with bladed polearms, bow, crossbow and thrown. They fit as the **outer** limit, not as the kinds themselves:

- A soldier never gets a spare from another skill group, or he would suddenly fight worse.
- Within a group the **hands** must match. A shield man can't use a great axe, though his mace is in the same group.
- Daggers and slings are only replaced by their own kind: a dagger is far too short for a sword's work, and a sling needs other ammunition than a javelin.

| Skill group | Can stand in for each other |
|---|---|
| Blades | One-handed swords. Greatswords. Daggers |
| Blunt | One-handed axes and maces. Great axes and great hammers |
| Spears | One-handed spears. Two-handed spears, pikes and bladed polearms |
| Bow, crossbow | Each only its own |
| Thrown | Javelins, throwing axes and knives. Slings |

So we keep counting the finer kinds, and a spare of the same kind goes first, then one that can stand in. The code does this now (section 16). A unit's axes and maces may mix over time, which changes its damage from cuts to blows. The user has said that units and their gear needn't match closely.

### Supply

What a place can make and mend comes from Technology. **Without that module**, a fixed rule from the game's prosperity:

| | At the start | Later |
|---|---|---|
| Town | Tier 4 to 6, middle town 5 | Falls with prosperity: 4 below 3,500, 3 below 1,600, 2 below 800 |
| Castle | 3 | Same |
| Village | 1 | Same |

The start fits Technology's own plan, so adding that module doesn't change it. What is missing without it: knowledge lost for good, and mending one tier above making.

Refills use the unit's own spares first. What is still missing is bought in places that can make it.

## 5. Ranged weapons (*decided*)

Today a bow draws in a moment, shoots as hard as it always does and hits by skill. Shields eat most arrows. Damage already makes power decide: a hunting bow has 65 joules, a heavy crossbow 170.

| | Change | How it feels | Who | When |
|---|---|---|---|---|
| **A** | **Draw weight.** Each bow and crossbow has one. More means more power, a slower shot, and skill needed to use it fully | Hunting bow against war bow becomes a real choice | Gear for the numbers, Damage for the stats | First |
| **C** | **Reloading by mechanism.** Light crossbows by hand, heavy ones slowly and standing still | One strong bolt, then you are exposed | Gear for the numbers, Damage for the stats | First |
| **D** | **Arrows matter.** Points against armour, broad heads against flesh. Units carry a limited stock and gather some after a battle | Archers can run dry | Gear | First |
| **B** | **A full draw tires.** Aim is steady only for a moment, and holding on costs breath | Shots are timed, not held | **Combat**, with archery (`RULES.md` §8) | After those |

**Not chosen:** volleys, and strings that break or get wet. Bows still wear and break as whole weapons, like everything else.

Draw weight is the number archery will need from us: heavier bows hit harder, shake more and cost more breath there.

## 6. Shields: who does what

Shields that keep their damage between battles are *put off* (2026-12-24). The split of the work below still holds.

Today Combat lets a shield stop every hand weapon, Damage keeps the game's shield damage, and a shield is whole again after each battle. Nobody owns the gap.

The game's rule (checked): a cut or blow does 70% of its damage to the shield, a stab 50%, a missile 15 to 50%, axes made for it double. Most shields have 200 to 500 hit points.

| Question | Owner | Suggestion |
|---|---|---|
| Does the shield stop the blow? | Combat | As now. It already works out the strain |
| How much does the shield lose? | **Damage** | It owns `CalculateShieldDamage` in one of its models. Force and mass should count: a two-handed hammer or axe breaks a shield in a few blows, arrows hardly |
| How much can it take? | **Gear** | Hit points from material, weight, quality and condition |
| What is left after the battle? | **Gear** | A battered shield starts the next battle with fewer hit points; mended or replaced like a weapon |
| What happens when it breaks? | The game | As now: it is gone, and the next blow lands |

Breaking a shield inside a battle can come before Gear: Damage only has to change its own model.

## 7. The off-hand dagger for Combat

Waits (manager, 2026-12-24).

The game has no second weapon hand. The off hand takes only shields and banners. So the second dagger must be an item that the game believes is a **small shield**, as Combat suggests.

| Needed | Known |
|---|---|
| Item of type shield, held in the off hand, with the game's `hand_shield` movements | Checked: 21 of the game's shields use them. They bring guards and a bash |
| Weapon class `SmallShield` | Checked: the game knows the class, but no item in its files uses it. Combat can recognise the dagger by it, **without a contract** |
| To count as a shield it must be able to block missiles | Checked. How often such a small thing meets an arrow is a guess |
| Hit points | High, so it never splinters like wood. Our state machine breaks it instead |
| **Its looks** | The real hurdle. The game's daggers are put together from a blade and a grip and have no single model. For a first test a bare blade may do (guess). A proper one needs a model, probably from the Modding Kit. The user agreed to a bare blade for the first test (*decided*), **not** to downloading the kit |

Combat then sets its "pair" factor (1.25) when this item is in the off hand and a dagger in the other. It can't attack; the second dagger only guards and bashes. Ordinary soldiers get it only if a troop's gear names it. **Our own item disappears from saves when the mod is removed.** The game then empties the player's slot, gives other heroes something from their template, and leaves a "trash" item in the baggage.

## 8. Other modules

**Alone,** on the normal game, Gear works in full: condition, repair, spares per party and supply by prosperity. Guards then wear by the weight of the weapon they stop. Dull weapons fight as well as sharp ones, since only Damage's rules count that.

| Module | We need | We give |
|---|---|---|
| Damage | To use a piece's condition, and to own shield damage | Stats of the very weapon a man holds |
| Combat | `IHitDefence.TryGetStrain`, also for guards that held. It exists | Same stats; the off-hand dagger |
| Units | Unit ids and troop types. `IUnits` exists, for the player's parties | Gear tier, share armed, and a yes or no before a promotion |
| Auto-resolve | How much each unit fought | Tier and share armed; wear for simulated battles by the same rules |
| Technology | What a place can make, and mend | The tier of an item, if it ever stops following the game's |
| Skills | Which skill group a weapon belongs to, so spares stay within it | Draw weight, for the skill a heavy bow asks |
| Aftermath | Nothing | Which gear survives a battle. It repairs men, we repair arms (*proposal*) |

**The contract, in place since 2026-12-24:** per use, and per carried piece. `bridge/` registers our answers and takes the place of Damage's stopgap, whichever of the two starts first.

```csharp
public interface IWeaponPhysics
{
    /// <summary>A plain piece, as new. usage: which of the item's uses, in the game's order; the first is 0.</summary>
    bool TryGet(string itemId, int usage, out WeaponPhysics stats);

    /// <summary>
    /// The piece this man carries in this slot (the game's EquipmentIndex, 0 to 4), with its workmanship. Condition is 1 until
    /// wear exists. Its quality may lie outside 0 to 1. Any thread. False when the man, slot or use is unknown, also from the moment he picks up, drops or loses a
    /// weapon until the next step of the battle: fall back on TryGet then.
    /// </summary>
    bool TryGetCarried(int agent, int slot, int usage, out WeaponPhysics stats);
}
```

- Of 540 weapons, shields and kinds of ammunition, 130 have more than one use.
- Damage's stopgap implements the same interface, so any later change to it must be made together with Damage, or it won't build.
- Subtracting the plain piece's quality from the carried one's gives the workmanship alone.
- **Settled with Damage (2026-12-24):** it uses `TryGet` for missiles and whenever `TryGetCarried` has no answer. It takes workmanship from the game's own modifier on the weapon that hit, and ignores our quality. So workmanship must never show in weight, length or balance, or it would count twice. `WeaponPhysics` kept its fields.
- **How the carried pieces are kept.** When a man appears we copy his slots, and again at the next step of the battle after one of them changes. The game tells us at once (`MissionEquipment.OnWeaponSlotUpdated`), but not which slot, so all of his are unknown until then. Other threads only ever see a finished copy. Dead and fled men are unknown.
- **Which slot and use a hit came from** (checked): `AttackCollisionData.AffectorWeaponSlotOrMissileIndex` is the slot in a melee hit but the missile's number for a missile, so missiles need `TryGet`. `MissionWeapon.CurrentUsageIndex` counts the uses as we do.

**Later,** with unit stocks. It is in the contracts, but Gear doesn't publish it yet: the game side that fills the stocks is missing.

```csharp
public interface IUnitArms
{
    bool TryGet(string unitId, out float tier, out float shareArmed);
    int CanEquip(string unitId, string troopId, int men);    // how many of them could be armed as this troop now; takes nothing
    bool TryEquip(string unitId, string troopId, int men);   // before a promotion; false = not enough for all of them, nothing taken
    event Action<string> Changed;                            // unit; main thread
}
```

How our rules serve it ([Stock.cs](src/Rules/Stock.cs)); all offline, and *undecided*:

- **A number of men,** because a warband promotes only some. They get arms of at least the tier the new troop carries, from their own share of the unit's arms and its spares. Nobody who stays is disarmed. Their old arms remain as spares.
- `CanEquip` finds the largest number that would work and changes nothing.
- **When men move** (`IUnitChanges.MenMoved` from Units: a split, a merge or a promotion), they take an even share of what is in use, of the spares and of the arrows (`Split`), and the other unit adds it (`Join`). All men take everything.
- **After a promotion they take what `TryEquip` gave them,** not a share. The game side has to keep that stock until `MenMoved` comes, and put it back if it doesn't.

**What Units publishes** (settled with Units, 2026-12-24; tested offline only). The game side must follow this:

- **A whole unit promoted keeps its id, and no `MenMoved` comes.** `TryEquip` for all its men is the only signal, so its result goes straight back into the same unit.
- **`MenMoved` comes after the `Men` counts have changed.** One change can bring several moves, all reported once all are done, and after a merge the unit the men left may be gone. So Gear keeps its own record per unit: men, troop type and arms. It never works the old count out from `Men`.
- **Promotion or split?** The two units' `TroopId` differ after a promotion and are the same after a split. If the old unit is gone, our own record still knows its troop.
- **A promotion without `TryEquip`** (the game promotes lords' troops itself): the men take an even share of their old unit's arms. The new unit then calls `Carry` for its troop. Arms of a group the new troop doesn't use become spares; arms of the same group stay in use until better ones come. The next refill gives out fitting spares first, then buys what is missing, then replaces what is two or more tiers too low. Until then the unit counts as partly armed. Nobody is refused the promotion afterwards.
- Units means to call `TryEquip` right before it promotes. **That call isn't connected in the game yet.**

- Technology's wider `ISettlementTechnology` (`GearTier`, `RepairTier`, `Changed`) suits us as proposed.

## 9. Risks

- **Chores.** Weapons that break can turn into clicking. Care and refills run by themselves; the player only decides about their own good pieces.
- **Clockwork.** Our first numbers broke every sword in the same battle. Now luck decides when. It needs watching with real battles.
- **A weapon gone mid-fight.** What a soldier does when his only weapon breaks can only be seen in the game. Never take it away inside the hit itself; do it on the next step.
- **Modifiers.** That the game loads our own, saves them and shows them in shops is read from code, not tried.
- **Loot.** With condition, most loot is worn and worth less. That fits "accessible weapons", but it changes the player's income.
- **Two kinds of rusty.** The game's "Rusty" and "Dull" could mean badly made or badly kept. We suggest badly kept: a smith can then clean them. Quality would treat them as plain pieces.
- **Tournaments and training** must not wear anything.

## 10. Decided by the user

On 2026-12-23, through the manager session. The user took our suggestion each time.

1. **Ranged weapons:** A, C and D first, then B together with archery, which Combat designs. E and F weren't chosen (section 5).
2. **Your own weapon may break in the middle of a fight,** after a clear warning when it becomes damaged. Out of the blue only from a rare freak blow: with today's numbers about one in several hundred of those.
3. **Soldiers' spares** are a number per unit. Loot can be turned into spares.
4. **Upkeep** runs by itself. Heroes' damaged pieces need a smith.
5. **Weapons and shields** wear first. Armour and horses come later; Damage already wears armour within a battle.
6. **AI lords' men** run short of arms too, but later.
7. **The second dagger** is a bare blade for the first test. This is no yes to downloading the Modding Kit.

On 2026-12-24, also through the manager session: **no gear damage yet.** Skill and gear conversions come first. Decisions 2 to 6 stay valid for when it returns.

On 2026-12-26: **armour can be damaged by heavy enough hits,** as a key mechanic. Heavy armour is to be rare and highly effective. Section 18. Later that day: **the damage lasts until it is repaired,** for the player, companions and lords; light damage is mended in the field, the rest at a smith for money; soldiers get one figure per unit later. Section 19.

## 11. Build order

Each step can be tried in the game by itself.

| | Step | To see in the game |
|---|---|---|
| 1 | **Done, offline.** List every weapon and armour piece with its stats and what it does under Damage's rules. Changes nothing | Section 13 |
| 2 | *Put off.* Count wear for the player's weapon and show it, without effect | How fast does it wear in real battles? |
| 3 | *Waits.* Off-hand dagger as a test item, with Combat | Does it guard, and how does it look? |
| 4 | *Put off.* Condition for heroes: modifiers, saving, field care, repair in town | Save, load, trade a worn sword |
| 5 | *Put off.* Weapons can break in battle | What does a man do without his weapon? |
| 6 | *Put off.* Shields keep their damage between battles | A battered shield next time |
| 7 | *Rules done, offline; not connected.* Unit stocks: spares, refills, poorer gear | After a hard week, what does the unit carry? |
| 8 | *Rules done, offline; not connected.* Loot, and turned into spares. Its state waits for wear | What a victory is worth |
| 9 | *Rules done, offline.* Ranged weapons: draw weight, reloading by mechanism, arrow types and stocks. The tiring draw follows with Combat's archery | A war bow against a hunting bow; a unit that runs dry |
| 10 | *Rules done, offline; not connected.* Smithing limited by the place, melting down arms | What a smith makes in a poor town |
| 11 | AI lords | |

Steps 2 and 4 to 6 were put off by the user on 2026-12-24. Publishing the stats per use and piece is done offline; the game has to show that it works there. Of step 9, draw weight, reloading and arrow types need no wear; stocks do.

## 12. Build and check

From the project root. Only the build needs `Contracts`, built first (root `AGENTS.md`).

```powershell
dotnet run --project Gear\tests
```
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Gear\build.ps1
```

The tests need no game and end with `242 passed, 0 failed`. The build needs the game, goes to `Gear\build` and installs nothing. For the table of broken weapons in section 4:

```powershell
dotnet run --project Gear\tests -- --table
```

The check tries our game side on every real item and on the game's own weapon slots. It needs the game's libraries, but doesn't start the game, and ends with `40 passed, 0 failed`:

```powershell
dotnet run --project Gear\check
```

The list of weapons and armour, with its checks. It needs the game's files, but doesn't start the game:

```powershell
dotnet run --project Gear\list
```

It takes a few seconds, prints the summary, ends with `38 passed, 0 failed` and writes six files to `Gear\build\list`: `weapons.csv` (a line for each use), `armour.csv`, `summary.md` with everything marked as odd, `fixes.md`, `ranged.md` and `arms.md` (what soldiers carry, supply, loot). They are made from the game's data, so they stay out of git. To see the three corrections before and after on screen too:

```powershell
dotnet run --project Gear\list -- --fixes
```

## 13. What the list shows

All numbers are offline: the game's own code builds each weapon, and Damage's rules (v0.3.4; what changed up to 0.9.0 is under *Worth a look*) work out the hit. Damage means the average chest hit by a man with skill 100, on one piece of armour and nothing else. Real men wear several pieces, so they are better protected than these tables say.

**The list:** 540 weapons, shields and kinds of ammunition with 721 uses, and 792 armour pieces. Nothing had to be left out. Weights, lengths, energies and damage agree with the manager's `tools/conversion` for all 364 uses in both. Two differences are on purpose: ours gives the tier a player sees, not the average of the parts, and it counts three throwing spears as thrown.

| Skill | Weapon | kg | m | Balance |
|---|---|---|---|---|
| Blades | Dagger | 0.62 | 0.52 | 0.23 |
| Blades | One-handed sword | 1.49 | 1.03 | 0.39 |
| Blades | Greatsword | 1.67 | 1.09 | 0.39 |
| Blunt | Mace | 1.89 | 0.66 | 0.57 |
| Blunt | One-handed axe | 1.08 | 0.63 | 0.79 |
| Blunt | Great axe | 1.48 | 1.14 | 0.71 |
| Blunt | Great hammer | 2.17 | 1.02 | 0.58 |
| Spears | Polearm, one hand | 1.85 | 1.75 | 0.27 |
| Spears | Polearm, two hands | 1.98 | 1.98 | 0.27 |

Middle values of what is for sale. The full tables are in `summary.md`.

### What looks wrong

Marked, not corrected. 109 weapons and shields and 76 armour pieces have a mark; many are practice weapons or quest pieces. The ones that matter:

| Finding | Examples |
|---|---|
| One shield is 4.35 m long, probably a slip for 1.35 (guess) | Reinforced Oval Shield (`southern_oval_shield`) |
| A two-handed axe of tier 6 weighs 0.56 kg; a scythe has 2.7 kg on one metre | Swift Wing Axe, Scythe |
| One-handed axes balance far out, up to 0.95 of their length. It is the whole kind, not a few items | Bamboo Axe, One Handed Bearded Axe |
| Bows weigh from 0.1 to 0.8 kg, and the weight follows their power only loosely. It can't stand in for draw weight | Woodland Longbow 0.1 kg |
| Weapons that aren't put together from pieces always balance in the middle: the game fills that in | Flails, torch, horse whip, push fork |
| Name and material disagree for 48 armour pieces | Luxury Brigandine and the closed helmets are filed as mail, Brigandine over Aketon as leather, Hide Cap as plate |
| Value far above its material | Leather Strips over Padded Robe: cloth with 36; Kilt over Plated Leather: leather with 42 |
| Edges and points beyond Damage's upper limit, so the best ones are all alike | Most daggers, falxes, glaives, the best War Sails swords |

### Three corrections, now in Damage

They came out of this list. Damage owns the numbers; the list undoes them in memory to show before and after. With all three undone it gave exactly the figures from before, so nothing else moved (checked before the corrected materials below came in).

**What changed over the whole list:** 363 stabs (248 harder, 115 weaker, by up to 16 on a bare chest). On light lamellar also 7 swings and 16 shots, all harder. The 87 pieces that then counted as scale resist edges and points less; no other armour changed. With the corrected materials below, 76 count as scale.

**1. Scale and lamellar between mail and plate.** The game files them as plate. Of the 42 body armours filed so, 29 say scale, lamellar or brigandine in their name; most of the others are coats of plates or plates on leather. So the slot can decide: *plate on body and shoulders counts as scale*, helmets, gloves and greaves stay plate. Scale takes 3.6 J per point against points and 13 J against edges (mail 3.4 and 10, plate 6.5 and 20).

That alone doesn't help light lamellar, because its value of 48 is so high. So for scale against points, **armour points above 25 count half**. Edges and blows meet the full value. (Damage 0.3.0 first did this for every material and for edges too; 0.3.2 and 0.3.3 narrowed it.)

| Body armour | Value | Best bow, 155 J | Best crossbow, 165 J | Middle bow, 90 J | Spear stab | Sword cut |
|---|---|---|---|---|---|---|
| Southern Chain Mail | 25 | 36 → 36 | 39 → 39 | 9 → 9 | 25 → 25 | 24 → 24 |
| Middle mail | 31 | 24 → 24 | 28 → 28 | 6 → 6 | 15 → 15 | 16 → 16 |
| Best mail | 53 | 3 → 3 | 3 → 3 | 2 → 2 | 5 → 5 | 7 → 7 |
| Middle scale | 39 | 3 → 16 | 3 → 20 | 2 → 2 | 6 → 6 | 7 → 7 |
| **Light Lamellar** | 48 | 3 → 8 | **3 → 12** | 2 → 2 | 5 → 5 | 6 → 6 |
| Best scale | 57 | 3 → 3 | 3 → 6 | 2 → 2 | 5 → 5 | 6 → 6 |

Middling shots and cuts don't change; the strongest ones do. If lamellar should give way more, lower the 3.6.

**2. A light weapon carries less of the arm's push.** The game gives every stab about the same energy, whatever the weapon, and most daggers have the sharpest points allowed. Now: energy of a stab × kg / (kg + 0.6) × 1.4, and × 1.25 with both hands on the weapon.

| Stab | J | Bare | Leather 10 | Mail 25 | Lamellar 48 |
|---|---|---|---|---|---|
| Dagger | 115 → 82 | 58 → 48 | 53 → 43 | 38 → 22 | 5 → 4 |
| Sword | 116 → 107 | 51 → 48 | 46 → 43 | 26 → 22 | 5 → 5 |
| Greatsword | 139 → 181 | 56 → 66 | 51 → 61 | 35 → 48 | 5 → 8 |
| Spear, one hand | 110 → 118 | 46 → 48 | 41 → 43 | 20 → 22 | 4 → 5 |
| Spear, two hands | 124 → 167 | 50 → 60 | 45 → 55 | 25 → 40 | 5 → 6 |

A dagger then equals a spear in one hand and is well behind one in two. Its strengths stay speed and close quarters. The lamellar column includes correction 1 and Damage 0.5.0. The couched lance keeps its own rule. What this does to duels is in Damage's design.

**3. Workmanship in the edge.** Sharpness × (1 + 0.6 × the quality above or below a plain piece). Before, all rows were like the plain one.

| Middle sword, cut | Sharpness × | Bare | Leather 10 | Mail 25 | Lamellar 48 |
|---|---|---|---|---|---|
| Poor | 0.85 | 85 | 68 | 21 | 5 |
| Plain | 1.00 | 93 | 76 | 24 | 6 |
| Masterwork | 1.09 | 96 | 81 | 29 | 6 |
| Legendary | 1.15 | 97 | 84 | 33 | 6 |

- **Workmanship only, not the whole quality:** the game's edges already get better with the tier (swords from 0.9 to 1.08, spear points from 0.7 to 1.1). Counting the tier again would double it.
- **Room at the top:** a carried piece's quality can go above 1, so good workmanship shows on tier 6 too (section 4). Damage reads the workmanship from the game itself.
- Maces have no edge. Their workmanship would still do nothing in a hit.

### Worth a look since the corrections

Average chest damage on light lamellar, before 0.3 and with Damage 0.9.0. Since 0.5.0 spears, blades and piercing swings need a wider hole through scale than arrows do, which took a quarter to two thirds off these; with 0.3.4 they were 50, 38, 29, 20, 36 and 37. Nothing here is a fault in the sums; Damage or the owner decides whether it is wanted.

| Finding | Figures |
|---|---|
| Swings that pierce get through lamellar far better than the best crossbow (12), because the game files them as piercing, not cutting | Scythe: 6 → 37. Highland Spiked Club: 4 → 22. Spiked Mace: 4 → 14. Spiked Club: 3 → 7 |
| So do the best stabs with a two-handed sword | Thamaskene Steel Two Hander: 6 → 21 |
| And the best throwing spear | Triangular Throwing Spear: 4 → 22 |
| Cuts hardly do | Fine Steel Menavlion, the best: 11 → 18 |

**From Damage 0.3.4 to 0.9.0** nothing got stronger. Only on scale did anything change: 94 stabs, 10 thrown weapons and 4 piercing swings are weaker on light lamellar, and a middle spear stab is weaker on 74 armour pieces (by up to 9). Bows, crossbows, cuts and blows are the same.

The four pieces of scale over mail stop the best crossbow better (9 to 13 → 3 to 4) and a spear stab a little better (7 to 10 → 6). Against every reference hit they are never worse than either layer alone (checked).

**Damage 0.15.0: mail's points above 20 count half against arrows and bolts.** Over the whole list only bows and crossbows changed (26 rows, on mail), and 68 pieces of mail or scale over mail. Stabs, cuts, blows, bare skin, cloth, leather and lamellar are the same. Damage 0.16.0 changed nothing.

| Body armour | Value | Best bow, 155 J | Best crossbow, 165 J | Middle bow, 90 J |
|---|---|---|---|---|
| Southern Chain Mail | 25 | 36 → 39 | 39 → 42 | 9 → 12 |
| Middle mail | 31 | 24 → 33 | 28 → 37 | 6 → 6 |
| Scale over mail, the four pieces | 46 to 53 | 3 → 5 at 53 | 3 to 4 → 8 to 13 | 2 → 2 |

- **Thrown weapons don't gain from it.** The lightest knife weighs 0.56 kg in the game's files, more than the 0.25 kg where the rule ends. The best knife does 8 on mail 25 and 5.5 on mail 31, as before.
- **Scale over mail against arrows is now worth its scale alone.** Mail of the same value would do worse (15 to 21 from the best crossbow), and it is never worse than either layer.
- **Above about 49 points leather stops arrows better than mail of the same value.** No leather in the game is that high (48 at most); 8 mail helmets are (51 to 55). So no real piece of leather beats a mail piece of its own value, but the rule is upside down there.

### Corrected armour materials

The game has no scale, so Damage counts its plate on body and shoulders as scale. That and a few slips in the game's files misjudge some pieces. Gear publishes corrections for the clear ones through `IArmourMaterials`: 18 lines in [ArmourTable.cs](src/Rules/ArmourTable.cs), each with its reason. All other pieces keep the game's material.

The list was agreed between the Gear and Damage agents and **not decided by the owner**. To undo it, empty the table. Damage reads it since 0.3.4 and takes a listed material as it is.

| Counts as | Pieces |
|---|---|
| Plate | Bronze Breastplate and ten sets of pauldrons |
| Scale | Brigandine over Aketon (the game: leather; 22 kg is metal) |
| Leather | Cured Leather Lamellar Shirt (the game: cloth) |
| Mail | Chainmail Shoulder Guards (the game: plate) |
| Scale over mail | Luxury Brigandine, Mastercrafted Southern Scale over Chain Mail, Bronze Lamellar over Mail, Brigandine over Mail (the game: mail) |

Left out on purpose:

| Pieces | Why |
|---|---|
| Northern Raider Armor, Heavy Mastercrafted Northern Armor, Reinforced Huscarl Armor, Gilded Shield-Companion Armor, Mastercrafted Northern Armor, Raider Bronze Clothing, Raider Iron Clothing | Neither name nor data says what they are made of |
| Thick Brigandine Vest | The name says brigandine, but 34 points on 4.5 kg is lighter per point than any plate body armour, and lighter than most leather |
| Coat Of Plates, Khan's Coat of Plates | Small plates on a backing, close to brigandine: scale already fits |
| Leather Scale Armor, Cured Leather Lamellar Armor | Scales of leather: the game's leather fits |
| Legionary Cape | Its id and model name say pauldron, but not the name a player sees |

The list tool follows the table. From Damage 0.3.3 to 0.3.4 exactly these 14 armour pieces changed, and no weapon. Average damage without → with the table, hit on the part the piece is for:

| Piece | Value | Counts as | Sword cut | Spear stab | Middle bow | Best crossbow |
|---|---|---|---|---|---|---|
| Bronze Breastplate | 42 | scale → plate | 6 → 6 | 12 → 6 | 2 → 2 | 17 → 3 |
| Brigandine over Aketon | 38 | leather → scale | 29 → 8 | 29 → 17 | 3 → 3 | 33 → 21 |
| Cured Leather Lamellar Shirt | 26 | cloth → leather | 69 → 57 | 49 → 45 | 29 → 18 | 51 → 46 |
| Reinforced Ornate Pauldrons, the strongest of the ten | 13 | scale → plate | 45 → 33 | 42 → 39 | 24 → 13 | 42 → 35 |
| Bronze Pauldrons, the weakest | 1 | scale → plate | 66 → 65 | 46 → 46 | 33 → 33 | 48 → 48 |
| Chainmail Shoulder Guards | 10 | scale → mail | 53 → 57 | 44 → 44 | 27 → 27 | 44 → 44 |

The four pieces of scale over mail came later, with Damage's rule for layers (0.4). At 46 to 53 points mail alone already stops almost everything, so they gain most against blows: a mace does 11 → 7.

Only the shoulder guards protect less than before, and only a little. Leather also takes slightly less of a mace's blow than cloth does here (10 → 11 on the shirt). All 18 are in `fixes.md`.

## 14. Ranged weapons: the rules as built

Checked offline only; nothing in the game uses them yet. The code is in [Ranged.cs](src/Rules/Ranged.cs) and [Arrows.cs](src/Rules/Arrows.cs). That there is a draw weight, reloading by mechanism, arrow types and a tiring draw is *decided* (section 5). **Every number and method below is ours and undecided.**

- **Draw weight from power.** The game has no draw weight, but force × the way of the string gives the energy. So we keep the energy Damage already uses and work out what force it takes: 2.1 J per kg for longbows, 2.35 for short recurved bows, 0.8 for light and 0.49 for heavy crossbows. No hit changes for a man who can draw his bow.
- **It holds up against the game's own speeds.** Arrow weight and speed in the item files give an energy too: 0.8 to 1.3 times Damage's for all bows, 0.9 to 1.7 for crossbows.
- **A man can draw** 24 kg + 0.17 kg per point of bow skill, up to 20% more with the strength branch. A bow too strong for him gives (what he can draw / its draw weight) ^ 1.5 of its power, so too strong a bow never beats one that fits.
- **At the limit of his strength** a full draw costs 12 breath a second and is steady for 0.7 s after 0.4 s of settling. Then the shake grows by 60% a second, up to 5 times. Lighter bows are steady longer and cost less.
- **Crossbows** need no strength and stay steady. Up to 160 kg they are spanned by hand, also walking and in the saddle; up to 245 kg with a lever, standing; above that with a windlass, standing. The game's own ban on reloading in the saddle still counts.
- **Arrow heads** (Damage would multiply): points sharpness × 1.2 and wound × 0.85, broad heads × 0.7 and × 1.3. An arrow's kind comes from its name.
- **Stocks:** numbers per unit and kind. After a battle the winner gathers 25% of the arrows that hit and 55% of the others, the loser none. Three quivers a man last four full battles when he wins, three when he loses.

| | Tier | J | Draw kg (pounds) | Skill to draw it fully | At bow skill 100 |
|---|---|---|---|---|---|
| Hunting Bow | 1 | 64 | 27 (60) | 20 | Full power, steady 1.8 s |
| Recurve Bow | 3 | 82 | 35 (77) | 64 | Full power, steady 1.2 s |
| Woodland Longbow | 3 | 102 | 49 (108) | 146 | 77% of its power |
| Noble Bow | 6 | 128 | 54 (120) | 180 | 65% |
| Noble Long Bow | 6 | 152 | 72 (160) | 285 | 43% |
| Light Crossbow | 4 | 123 | 154 (340) | none | By hand, 7.6 s |
| Bound Crossbow | 6 | 160 | 327 (720) | none | Windlass, 18.4 s |

**Who uses what** (*settled between the modules, 2026-12-24*). Gear publishes this through `IRangedWeapons`:

- **Shake is a factor for how well the bow fits the man, not the size of his shake.** Skill is only in it as far as it lets him draw the bow: a master with a Noble Long Bow (0.97) has more than a beginner with a hunting bow (0.93). So Combat sets the size by skill, multiplies it for bows by our Shake, held between 0.85 and 1.5, and adds riding, movement, wounds and breath. For crossbows it uses its own table and leaves our Shake out. Its result goes out through `IAim`.
- Combat takes the steady time, the growth of the shake and both breath costs from Gear. So draw weight counts once.
- Damage finds Power, ReadySeconds and the arrow multipliers suitable and will connect them later.
- Bow skill runs from 0 to about 330, the same in Skills' `FighterSkill`, so nobody converts. Values outside, and not-a-number, count as the nearest that makes sense.
- **ShakeGrowth is a share of Shake:** after the steady moment the factor is Shake × (1 + ShakeGrowth × seconds), at most 5.

**On top of the game's own speeds** ([ShotPace.cs](src/Rules/ShotPace.cs); built and tested offline, published through `IRangedPace`, *numbers undecided*). The game already has a speed for each bow and crossbow and adds skill. So we give factors for what it doesn't know, instead of our own seconds:

- Too strong a bow: arrow speed × √Power, drawn more slowly. A bow that fits: × 1.
- Reloading: by hand × 1, lever × 0.7, windlass × 0.41.
- **The arrow's speed takes the power off the hit by itself,** because the game's missile damage goes with the square of the speed. Damage must not multiply by Power as well. That also means nobody has to remember which bow a missile came from.
- A missile hit names the arrow, not the bow (checked in the game's code), so the arrow's multipliers can be looked up at the hit.
- Whether the engine applies the speed factors as their names say is only to be seen in the game. The log's shortest time between two shots, per weapon, is there to compare.

**What reaches a battle today** (traced in the code, Damage 0.13.0): our weight, length and balance, which equal the game's; the armour table; arrow heads; and the three speeds above. Quality, shield figures, aim, breath and the rules for reloading on the move are read by nobody. Speeds, reach, reload and shield damage are the game's.

**Who has a problem:** of 64 soldier types with a bow, 19 get one that is too strong for them, but only 4 lose more than 30% of its power: Battanian and Aserai militia archers, Aserai veteran sailors and the Arboreal.

**What looks wrong in the game's data** (full list in `ranged.md`): thrown weapons carry 2 to 11 times as much energy by speed and weight as Damage gives them, throwing knives most of all. The Woodland Longbow weighs 0.1 kg with a draw of 49. Heavy Bolts add the most damage but weigh the least.

## 15. Options

Asked for by the user on 2026-12-24: put out the logic and the possibilities, narrow down later. **Nothing here is decided.** *Built* marks the version in the code.

### Ranged weapons

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| A bow too strong for you | **A. Weaker shots** (*built*). B. The game's hard limit: you can't use it below a skill. C. Full power, but far more shake and breath | A: trying a war bow early is a choice that costs. B: clear, but nothing to grow into. C: the strong bow stays best for lucky shots | A |
| Where strength comes from | **A. Bow skill, a little from the strength branch** (*built*). B. Mostly strength. C. Bow skill only | B: archers must be strong men, and light, agile ones carry light bows | A now; B once strength branches exist in the game |
| Heavy crossbows | **A. 18 s with a windlass, standing** (*built*). B. 12 s. C. As long as real ones, 30 s and more | A: two or three shots before contact. B: crossbows stay a main weapon. C: one shot, then the sword | A, then watch real battles |
| Arrow types | **A. Points against broad heads** (*built*). B. Only quality steps, as in the game. C. Also fire and signal arrows with effects | A: what you load depends on who you meet. B: no choice. C: nice in sieges, but much work | A |
| Who picks the arrow | **A. The unit by itself, by the enemy's armour** (*built*). B. Orders in battle | B is one more thing to click | A; for the player, his own quivers |
| Limited arrows (*decided 2026-12-25: harassing costs arrows from supply*) | **A. Per unit, part gathered again** (*built; the user also said replenishment shouldn't happen in the field, about units; whether gathering arrows is still fine is open*). B. Full quivers every battle. C. By weight in the baggage | A: a long campaign in enemy land wears archers down. C: hard to follow | A, with a warning at one battle's worth |

### Arms by tier

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How fine the kinds are | **A. Kinds that swap within a group and the same hands.** B. One "infantry weapon" per tier, as in the first request. C. Real items | A: spearmen stay spearmen. B: simplest, but a unit's character blurs. C: a second inventory | A |
| When own spares run out | **A. Same kind of any tier first, then a relative.** B. Own tier first, even if another kind | A: maces stay maces, but poorer. B: tier holds, mixed weapons | A |
| What poorer arms do | **A. The unit's gear tier sinks and shows.** B. Only fewer men are armed. C. Nothing until promotion | A: hard campaigns are felt in battle | A |
| Armour | **A. Not counted.** B. Counted in suits per tier | B makes promotions expensive, but doubles the numbers to watch | A first, B later |
| How arms for a promotion are bought | **A. You mark a unit for a promotion; its refills then also buy the new troop's arms, within the budget.** B. All at once in a town, at the moment of promotion. C. Units always lay in arms for their next troop. D. Only from loot and spares, *as the code is now* | A: a promotion is something you prepare. B: simple, but only in towns, and a big bill at once. C: no clicks, but gold goes into promotions you may not want. D: promotions get stuck by chance | A; B as well when you are in a town that makes them |
| Do AI lords count arms | **A. No, for now** (*decided: later*). B. Yes, roughly, per party | A favours them in long wars | A |

### Supply

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How a unit refills | **A. By itself in a settlement, own culture's or friendly, up to a daily amount and your budget.** B. Buy by hand. C. Orders that take days | B: chores. C: planning, but waiting | A, with a budget you set once |
| What limits it | **A. The place's tier, its size and gold.** B. Tier only. C. Also iron and wood in the market | C ties war to trade, and is hard to see through | A; C once Technology runs |
| What a village makes | **A. Spears, axes, bows, slings, knives.** B. All kinds of tier 1 | A: far from towns, a unit drifts to spears and axes | A |
| Loot | **A. Men without arms first, then better for worse, then a reserve; the rest is yours to sell.** B. All spares by hand. C. All sold | A: a victory rearms you without clicking | A |

### Soldiers whose gear doesn't fit them

*For the user to decide after the first battle test.* Raised by Skills 0.3.0 (its DESIGN.md §4), whose matched skills and strength are used here. Offline figures under Damage 0.16.0: average chest hit on a mail shirt with the man's own arrows.

**1. Four archers with a bow too heavy for them**

| Archer, skill | Now | A. Lighter bow | B. Gentler loss (power 1 instead of 1.5) |
|---|---|---|---|
| Battanian Militia Archer, custom battle, 44 | Woodland Yew Bow, 47 kg: 57% power, 6.6 | Ranger Bow, 36 kg: 84%, 7.1 | 69%, 7.4 |
| the same in a campaign, 69 | 69%, 7.5 | Ranger Bow: 100%, 8.0 | 78%, 8.1 |
| Aserai Militia Archer, custom battle, 44 | Tribesman Bow, 44 kg: 61%, 6.7 | Recurve Bow, 35 kg: 88%, 7.7 | 72%, 7.4 |
| the same in a campaign, 69 | 75%, 7.6 | Recurve Bow: 100%, 9.1 | 82%, 8.0 |
| Aserai Veteran Sailor, 104 | Strong Tribesman Bow, 60 kg: 61%, 12.1 | Tribesman Bow, 44 kg: 96%, 19.0 | 72%, 19.0 |
| Arboreal, 104 | Yew Bow, 53 kg: 74%, 9.0 | Lowland Longbow, 43 kg: 99%, 9.6 | 82%, 9.6 |

- **A. A lighter bow** (*we recommend it*). They hit a little harder than now, the sailor much harder, and shoot at full speed. The sailor already carries the Tribesman Bow in two of his three sets, so only the third changes.
- **B. A gentler loss.** About as good on mail, but it holds for every man and the player too: a bow far too strong costs less, so the choice matters less.
- **C. Leave it.** Militia are meant to be poor, and on mail it hardly shows. The sailor stays the odd one: his best bow is his worst.
- **The campaign figure needs no change of its own.** Militia have about twice the skill there (80 in the game, 69 matched, against 40 and 44), so they lose a quarter to a third, not nearly half. A lighter bow still helps a little.

**2. The Imperial Veteran Infantryman wears more than the Legionary he becomes:** 38 kg against 33.5. In the game's own numbers his athletics are lower (100 against 130). Skills gives at least 4 points per kg of armour, which lifts him to 153, above the Legionary's 134.

- **A. Lighter armour** (*we recommend it*). His Ornate Legionary Scale Mail weighs 28 kg for 36 points of body armour; the Legionary's Cataphract Lamellar Armor weighs 22 for 48. Legionary Mail, 19 kg and 34 points, brings him to about 29 kg and 117 athletics, below the Legionary. A sword cut to the chest then does about 13 instead of 10.
- **B. Skills counts armour weight differently,** for example never above the next rank's band. That keeps his looks and helps any other such case, but he then carries 38 kg on the athletics of a lighter man.

Both A options change what a troop type wears. Who does that, and how, isn't settled: Gear owns what men appear with in battle.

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

## 16. Arms, supply, smithing and loot: the rules as built

Checked offline only; nothing in the game uses them. **Every number and method is ours and undecided,** unless marked; the choices are in section 15. The numbers are in [Tuning.cs](src/Rules/Tuning.cs).

### Arms by tier ([Arms.cs](src/Rules/Arms.cs), [Stock.cs](src/Rules/Stock.cs))

- 17 kinds of arms. Every weapon and shield in the game gets one from its uses. What can stand in for what follows section 4 (*decided*).
- A spear that can be held in one hand goes with a shield. **A polearm that cuts is two-handed,** although the game lets glaives and menavlions be held in one hand.
- A unit's stock is numbers: needed, in use and spare, by kind and tier. Men without arms get their own kind first: own tier, then poorer, then better. Only then comes a relative.
- A relative in use goes back to the spares as soon as the right kind is there.
- **Promotion:** for a number of men, all or nothing (section 8). Without enough arms of the tier the new troop carries, nothing is taken.
- **Gap:** refills and loot only bring arms for what the men are now, so arms for the next troop come from chance spares alone. A way to buy for a planned promotion is missing (options in section 15).

### Supply ([Supply.cs](src/Rules/Supply.cs))

- **Units refill to what their troop type really carries,** kind by kind (`Stock.Carry`, `Stock.TierOf`), not to the troop's own tier. A relative goes by the kind it stands in for. Loot follows the same tiers.
- A place sells up to its own tier or that one, whichever is lower. The tier comes from `ISettlementSupply` when somebody publishes it; otherwise the rule in section 4 counts (*decided: a middle town gives tier 5*).
- **A day's work:** town 40 arms, castle 15, village 5, less by devastation. Men who lack arms come first, then arms two or more tiers too low are replaced.
- **Villages** make no swords, maces, great hammers, bladed polearms or crossbows. Mace men get axes there. Castles make no greatswords or crossbows.
- **Arrows** up to three quivers a man. Points need a unit and a place of tier 3. No bolts in villages.
- **Loot into spares** (*decided that it can be*): men without arms, then better for worse, then a reserve of a quarter. The rest stays for sale.

Sixty men, from nothing, in a tier 5 town (the middle soldier type of each tier):

| Soldier's tier | Middle tier of his arms in the game | Days | Gold | Arms after refilling, against the game | Going by the soldier's tier instead |
|---|---|---|---|---|---|
| 1 | 1.3 | 2 | 705 | -0.1 | -0.3 |
| 2 | 2.0 | 5 | 4,400 | 0 | 0 |
| 3 | 2.7 | 5 | 8,640 | 0 | +0.3 |
| 4 | 3.7 | 5 | 22,080 | 0 | +0.3 |
| 5 | 4.1 | 5 | 29,880 | 0 | +0.9 |
| 6 | 4.5 | 5 | 29,120 | -0.3 | +0.5 |

Such a town can arm all 246 soldier types; a village only 75.

Now no type ends up more than half a tier above what it carries in the game; going by the soldier's tier the worst was 2.3 above. Each kind has one tier per unit: a troop that carries tier 2 and tier 4 swords gets tier 3 ones.

### Smithing ([Smithing.cs](src/Rules/Smithing.cs))

- The place's tier is a hard ceiling. The main part needs metal of the weapon's tier: 1 crude iron to 6 Thamaskene steel. Bows, crossbows, slings and shields aren't forged, as in the game.
- Skill decides the workmanship, by how far it lies above what the tier asks (0, 40, 85, 135, 190, 250). Each grade of metal above the needed one is worth 12 points.
- At skill 100, tier 3 work is 67% plain and 18% better. At skill 300, legendary is 15% on tier 3 and 0.2% on tier 6.
- The same design again teaches less, and a town pays 15% less for each further one of a kind, down to 30%. It forgets half of them in three weeks.
- **Lots for units:** plain arms only. A middling smith makes 20 tier 2 spears or 3 tier 4 swords a day.
- Melting gives back 60% of the metal, one grade poorer.

### Loot ([Loot.cs](src/Rules/Loot.cs))

- What the losers carried, by kind and tier, from the sets of gear of their troop type.
- The dead leave half their arms, prisoners 90%. The fled drop 5%, but 35% of their shields, spears and polearms.
- Only whoever holds the field gets anything, by his share in the victory. He also finds 80% of his own dead men's arms.
- **Fine pieces** are taken out of the pile for the player: none at tier 1, 1% at tier 4, 4% at tier 6. A quarter of them are masterwork, one in twenty legendary.
- Traders pay 20% of the price. Example: 100 beaten tier 3 spearmen (40 dead, 20 captured, 40 fled) leave 52 spears, 52 shields and 20 to 40 side arms, worth about 700 to 2,000 gold.

**Armour and horses** ([Spoils.cs](src/Rules/Spoils.cs)) are counted and valued only: no wear, and units keep no stock of them. The dead leave 40% of their armour and 30% of their horses and harness, prisoners 90% and 60%, the fled nothing.

Gold from 100 beaten men (40 dead, 20 captured, 40 fled), sold to a trader, middle soldier type:

| Tier | On foot: arms | Armour | Mounted: arms | Armour and harness | Horses |
|---|---|---|---|---|---|
| 1 | 114 | 408 | - | - | - |
| 2 | 657 | 537 | 880 | 638 | 840 |
| 3 | 1,222 | 1,244 | 1,796 | 1,224 | 840 |
| 4 | 3,600 | 6,106 | 3,008 | 8,287 | 840 |
| 5 | 4,954 | 13,988 | 3,096 | 27,599 | 4,320 |
| 6 | 7,472 | 24,174 | 5,816 | 28,150 | 21,600 |

**To watch:** armour brings most of the money from tier 4 on, because our price for body armour is three times that of an arm. The horses' tiers are a stand-in by their category in the game's files (2, 4 or 6), so their column is rough. How this compares with the normal game's income hasn't been worked out.

### What connecting them needs

1. Troop type to `Kit`, from the game's troop data. The list does it already ([ArmsList.cs](list/ArmsList.cs)).
2. Stocks per unit id, saved with `GearSave`, filled from the troop type when a unit is first seen.
3. A daily step for units in settlements, a loot model, and a smithing model: all three behind a switch that is off.
4. Listen to `IUnitChanges.MenMoved` and move arms along (section 8). That needs our own count of men and the troop type per unit, saved too; `Stock` and `GearSave` don't hold them yet.
5. Then `IUnitArms`: the troop id becomes a `Kit`, the unit id a `Stock`.

## 17. First test in a custom battle

About 10 minutes, with Contracts 0.3.0, Damage 0.16.0 (mail stops strong arrows less since 0.15.0), Gear 0.1.0 and Skills 0.2.0 on, in that order after Harmony and the game's own modules. Combat, Dodge Test and Battle AI off, so that nothing else changes the fight. Every expected number is from offline checks.

If a troop isn't offered in the custom battle menu, take the one in brackets. 

**Reports.** Since Damage 0.14.0 each battle leaves its own two files in `Modules\OverhaulDamage\Reports`, and the newest 20 battles are kept:

- `hits-(date)_(time).csv`: every hit Damage worked out. The first 24 columns are those of the old `hits.csv`; after them come who hit whom, with what, from how far (`distance_m`), and where force was lost (`cuts`).
- `events-(date)_(time).csv`: melee contacts that never reached Damage's rules (shield, parry, friend) and men who fell. Arrows that miss or meet a shield are in neither file.

**Leave hits with 0 `joules` out of every average,** and give their number beside it. In the first battle they were 361 of 1,160 melee hits and pulled the averages down. Damage 0.13.0 writes a single `hits.csv`, which the next battle overwrites: copy it first.

| | Set up | Look at | Expected |
|---|---|---|---|
| 1 | 50 Battanian Militia Archers (Nord Marksmen) under you, against 50 Vlandian Sharpshooters. Open ground, medium distance, archers hold | **Bow too strong:** in the hits file, `joules` of the arrows (`missile` True), by `attacker_troop` and `distance_m` | Militia Archers about 52% of what they have without Gear (53 against 102 J at the bow; he has no strength branch). Marksmen, strength 0.33: 82% (90 against 110 J). Arrows lose some on the way, so compare shares at the same distance |
| | | **Aim:** do they aim higher for the slower arrow, or do volleys land short? | They should aim higher. All short means the soldiers don't know the arrow is slower: stop there |
| | | **Crossbows:** count the seconds between two shots of one Sharpshooter | About 2.4 times as long as without Gear. Too slow to be fun? |
| 2 | 30 Battanian Fian Champions against 30 Vlandian Sharpshooters in mail | **Arrows on mail:** wounds in the hits file; do the best archers still matter? | About 27.5 instead of 34 a hit on a mail shirt (107 against 133 J; Damage 0.14.0: 25 and 31). Sharpshooters 43 with and without Gear (168 J; 41 before). Their points win part of it back. Strength 0.57 changes nothing: they draw this bow fully anyway. From battle 1: Militia Archers 6 instead of 16, Marksmen 9.5 instead of 21. These two do no more than under Damage 0.14.0, because the new rule only helps strong shots |
| 3 | You with a sword against 20 Sturgian Archers | **Armour table:** cuts to the body (Cured Leather Lamellar Shirt) | About 57 instead of 69 a hit (weapon skill 100). Skill adds no flat damage any more, with or without Gear |
| 4 | Restart with only Gear off, Skills still on. Repeat battle 1, and 2 if there is time | The same things | The "without Gear" side of the comparison |

**First battle played** (Damage 0.13.0, Battanian Heroes and Picked Warriors, 219 men): the modules connected and no error was logged. It didn't touch rows 1 to 3: the archers were strong enough for their bow, and nobody had a crossbow or Cured Leather Lamellar. Those stay open.

**Did the modules find each other?** The game's log (`rgl_log`) should have `[OverhaulGear] connected`, and after a battle `battle over` with weapon stats given above 0 and the shortest time between two shots per weapon. A red message "Damage: an error happened" means: stop and keep `error.txt` from the same Reports folder.

**Where the figures come from:** each man's own skill, strength, bow and arrows, 40,000 chest hits on one piece of armour under Damage's rules. Real men wear more, and arrows arrive slower. Bow and crossbow skills are the same with and without Skills. The sword figure is for skill 100; the custom battle commanders keep their skills. Not worked out: times in seconds, aim, how often men hit, what bleeding adds, and how fights end once the lines meet. There Skills does matter: a Fian Champion's sword goes from 90 to 220.

Reloading: levers take 1.4 times, windlasses 2.4 times as long as the game's own.

### Test of armour damage

Three custom battles, about 10 minutes. With Contracts 0.3.9, Damage 0.20.0 and Gear 0.4.1 or newer; Combat and Skills as they are. No `settings.txt` in Gear's folder, so nothing lasts. The enemy is always **30 Aserai Veteran Infantry**: Light Lamellar Armor (`desert_lamellar`), scale of 48 points. Open ground; let your men charge.

| | Your men | Weapon | Expected loss of one spot per hit: full force | From half to full force |
|---|---|---|---|---|
| 1 | 30 Nord Marauders | Great axe (487 J) | 38% | 21% |
| 2 | 30 Sturgian Heroic Line Breakers | Great hammer (484 J); some swords | 26% | 17% |
| 3 | 30 Imperial Infantrymen | Swords | under 5% | about 1% |

A one-handed mace of tier 4 (285 J): 11% and 5%. These use each weapon's own force and Gear's toughness for this very piece. Damage's table for its standard weapons on 48-point scale says 27% great axe, 26% great hammer, 10% mace, 5% sword.

**Where to look**

- **The game's log** (`rgl_log`), after each battle, Gear's line: `toughness given for ... spots; armour worn: ... spots on ... men, ... of them ruined; most on desert_lamellar (... spots, ..% lost on average, ... ruined)`. Toughness 0 means Damage didn't ask Gear. The line counts both sides, so compare only `desert_lamellar`.
- **Loss per hit:** spots x average loss, divided by the hits on that armour. Count those in Damage's hits file: `victim_troop` = `aserai_veteran_infantry`, `weapon` = the great axe or hammer, `part` not head, `joules` above 0. The file has no column for armour damage itself. The figure can come out somewhat lower, because a ruined spot loses no more, or higher on the arms and legs, where the armour is thinner.
- **While playing:** the third or fourth great axe blow on the same spot should hurt clearly more than the first. Swords should still glance off at the end.

**Good:** battle 1 and 2 near 15 to 25% a hit, battle 3 near 1%; the order axe, hammer, sword holds; some ruined spots in 1 and 2, hardly any in 3. **Stop and keep the files** if Damage reports an error, or if swords ruin this armour.

## 18. Armour in battle: how much it takes

The user asked for it on 2026-12-26: durability as a key mechanic, armour damaged by heavy enough hits, in a world of scale and mail. That lifts the hold on wear **for armour in battle**. Repairs, weapons and shields still wait. All of this is checked offline only.

**Who does what** (agreed with Damage through the manager):

- **Damage** works out each hit, keeps the condition per man, piece and body part for the battle, and lowers the protection there. Without Gear it uses a table of its own.
- **Gear** says, once per man, piece and spot, how much that spot takes and how it fails (`IArmourToughness`). It isn't asked per hit: fixed figures can express everything below.
- At the end of a man's battle Damage reports what was worn (`IArmourWorn`). Gear writes one line to the game's log and keeps nothing.

### The rule

A hit has the joules of its edge or point, and besides them those of the blow behind it, which `Blunt` takes. So a heavy axe harms scale twice, a sword hardly at all by its blow. For each: loss = (force - starts at) / takes. Force is what meets the piece, before it slows the hit.

Joules per armour point, *starts at / takes* ([Tuning.cs](src/Rules/Tuning.cs), `ArmourTakes`). In brackets what Damage proposed, where we changed it:

| Material | How it fails | Edge | Point | Blunt | A ruined spot keeps |
|---|---|---|---|---|---|
| Cloth | Cut open | 1 / 12 (0.9 / 7) | 0.5 / 19 | never | 10% |
| Leather | Cut open | 1.5 / 14 | 0.7 / 21 | 4 / 60 | 10% |
| Mail | Rings torn | **4 / 20** (3 / 60) | 1 / 25 (1 / 30) | 2 / 60 (3 / 60) | 10% |
| Scale, lamellar | Plates lost | 4 / **18** (3.9 / 40) | 2 / 40 | 1.5 / **14** (2 / 20) | 10% |
| Scale over mail | Plates lost | 4 / 25 (3.9 / 50) | 2.2 / 50 | 1.5 / 18 (2 / 25) | 40% |
| Solid plate | Dents | 5 / 60 (6 / 200) | 3 / 80 | **1.8 / 16** (4 / 60) | 30% |

**Why we changed them:** with the proposed figures the game's own great axes needed 13 blows for good mail and 16 for good scale, and its great hammers 9 for scale, 42 for plate and never ruined a tier 6 helmet. The real items hit less hard than the examples they were made from: hammers at 230 to 290 J, not 661, great axes at 190 to 390 J, not 550. A higher start and a smaller store keep swords harmless while heavy blows bite.

- **Points of the spot.** Thin sleeves take less than the chest of the same coat.
- **Weight counts only against the points.** Points already rise with weight and tier. A piece that is heavy or light *for its points* takes up to 15% more or less. Tier isn't used at all.
- **Workmanship** changes everything by its own step, -25% to +25%. The points are those of the plain item, so it isn't counted twice here. Damage's protection goes by the improved points, as before.
- **Scale over mail** is one spot, not two layers. Two would need two conditions per spot in Damage, for four items. What it `Keeps` is the mail underneath.
- **Hits through a gap** should bring only their blow, no edge or point. Damage decides that.

### How many blows until a spot is ruined

The game's own items: the middle weapon and the middle armour of each tier, hits landing with half to all of their force. A dash = more than 200. From `dotnet run --project Gear\list -- --wear`.

| Armour | Sword | Great sword | Great axe | Mace | Great hammer | Spear | Bow | Crossbow |
|---|---|---|---|---|---|---|---|---|
| Tier 2: cloth, 15 points | 1.4 | 1.0 | 1.2 | - | - | 3.3 | 3.9 | 2.7 |
| leather, 14 | 1.5 | 1.0 | 1.3 | 13 | 5.9 | 3.5 | 4.1 | 2.9 |
| mail, 15 | 4.3 | 1.7 | 3.1 | 12 | 6.3 | 5.7 | 6.8 | 4.6 |
| scale, 22 | 6.5 | 1.8 | 3.2 | 3.5 | 1.9 | 18 | 24 | 13 |
| helmet, 19 | 59 | 7.6 | 14 | 5.5 | 2.7 | 112 | - | 59 |
| Tier 4: mail, 28 | 18 | 6.0 | 4.0 | 46 | 12 | 11 | 12 | 9.5 |
| scale, 34 | 22 | 5.7 | 3.2 | 8.9 | 2.8 | 38 | 46 | 29 |
| helmet, 32 | 187 | 26 | 8.7 | 12 | 3.3 | - | - | 173 |
| Tier 6: mail, 37 | 29 | 7.3 | 5.4 | 100 | 20 | 15 | 11 | 10 |
| scale, 47 | 69 | 11 | 6.6 | 21 | 5.2 | 113 | 52 | 43 |
| scale over mail, 51 | 187 | 20 | 12 | 36 | 7.6 | - | 139 | 101 |
| solid breastplate, 42 | 158 | 26 | 13 | 16 | 4.5 | - | 141 | 104 |
| helmet, 46 | - | 102 | 52 | 59 | 7.8 | - | - | - |

- At full force every time, a tier 6 sword needs 10 blows for mail and 17 for scale, a great axe 3, a great hammer 3.4 for scale. **To watch in the first test:** how hard hits really land decides between the two.
- **Mail tears** under great axes, great swords and points. A hammer breaks the man under it, not the mail: that is Damage's part.
- One-handed axes wear like swords, because the game gives them the same energy.
- The game has just **one solid breastplate** (the bronze one). Its other "plate" for the body is scale, so rare full plate needs items chosen or made for it.
- "Ruined" is the end. Protection falls all the way there, so half the blows already cost about half of it.

### After the battle

**Decided by the user (2026-12-26): armour damage lasts until it is repaired.** The player, companions and lords keep damaged armour. Light damage is mended in the field, the rest by a smith for money. Soldiers get one wear figure per unit, later. Section 19 has the rules.

## 19. Armour between battles

**State:** the rules and saving ([WornArmour.cs](src/Rules/WornArmour.cs), [GearSave.cs](src/Rules/GearSave.cs)) and the game side ([LastingArmour.cs](src/Game/LastingArmour.cs)) are built and checked offline. Nothing of it has run in the game. **It is off** until `settings.txt` in the module's folder says `lasting_armour = on`. Before that: a test of armour damage in custom battles, and a test on a copied save the user has agreed to.

### In the game

- **Into a battle:** when a hero appears, his record goes with him as `StartCondition`. Damage must ask after our `OnAgentBuild`, or it gets 1.
- **Out of it:** when Damage reports a man, the condition is kept for pieces that are the hero's own (same slot, same item as his battle gear).
- **Only battles of the campaign map** in which the player's party fights. Custom battles, arenas and tournaments start whole and keep nothing. Battles between lords that nobody plays wear nothing yet.
- **Each day:** records are compared again, light damage is mended, and lords in a town or castle get a smith. Prisoners' armour isn't mended.
- The player's baggage and all stashes are counted. Party baggage of clan members who lead their own party isn't: a torn piece that ends up there is forgotten.
- **Switched off again,** the next save drops the records and all armour is whole.
- An error stops it for the session; armour then counts as whole and the game goes on.

**Whose is it?** Gear's, all of it: the condition, mending and its price. `MODULES.md` gives us item stats, breakage and repair. Aftermath's design says the same (its section 1: "Repairing gear belongs to Gear") and has no repair rules, although the module list in `MODULES.md` still names repair under Aftermath. Technology says what tier a place can mend (`ISettlementSupply.RepairTier`); without it our own rule by prosperity counts.

### Who keeps which condition

The game keeps no condition, stacks equal pieces and doesn't tell us when a slot changes. So we keep a record for each *damaged* piece: hero, slot, item with its modifier, and wear for each of the seven spots. Whole pieces need none. Before anything is read, `Match` compares the records with what the heroes wear and what lies in the baggage.

| What happens | Result |
|---|---|
| Another piece goes into the slot | It has its own condition. The torn one lies in the baggage, still torn |
| It is put on again, by him or a companion | Still torn |
| Same item, other modifier ("Fine") | Another piece |
| Sold, lost, given away, stolen | The record goes. Bought back it is whole: **selling and buying back mends it, for the trader's margin** |
| Left in a stash | It must be counted with the baggage, or the stash would mend for free |
| Several equal pieces, some torn | Heroes wear the best of them, because nobody can tell them apart. If one is sold, it was the worst |
| The game gives a lord new armour | Whole, the old record goes |
| A lord joins the player | He brings his torn armour along |
| A hero dies | His records go |
| An item vanishes with another mod | Its records are dropped |

### Mending

- **In the field, by itself:** spots worn up to 30%, a little each day: cloth 10%, leather 6%, mail 4%, scale 5%, plate 2%. So light damage to mail is gone in about a week. Anything worse stays as it is.
- **At a smith:** everything on pieces up to the tier the place can mend. On better pieces each spot only comes back to 30% wear, which the field then finishes.
- **Price:** the piece's price x 10% (`ArmourRepairShare`) x the share of its protection that comes back. A mail shirt of 10,000 with a ruined chest costs about 215, ruined everywhere 1,000. The best lamellar, about 330,000 by the game's own price: about 7,000 and 33,000. It was 30% at first, too steep for such pieces. *Our suggestion, undecided;* the other numbers here are first guesses too.
- A ruined piece stays usable and keeps the little it has (`Keeps`, section 18) until it is mended. *Our suggestion, undecided.*

### Saving

One line of text per damaged piece in the same list of strings as the rest (`GearSave`). Checked offline with write and read:

- A save without these lines loads with whole armour. A damaged line is skipped and counted.
- An older Gear skips lines it doesn't know.
- **Without the mod** the save holds only a list of strings, no types of ours, and the items themselves are never changed. So it should load, and the armour is simply whole. That the game really does so is *not* shown offline; Units relies on the same and hasn't seen it either. It needs a test on a copied save.

### How the player sees it and pays ([RepairBill.cs](src/Rules/RepairBill.cs))

The user decided that heavy damage is mended at a smith for money. The form of it is ours.

1. **A line in the town and castle menu:** "Have armour mended (640 denars)". One click mends what the player and the clan's heroes in the party wear; torn pieces in the baggage must be put on first. The tooltip lists wearer, piece, damage and cost ("ruined", "torn" above 30%, "worn" below). Greyed out without enough gold, with the reason; not shown when the smith can do nothing.
   - **A lesser smith:** the line says "in part" and the tooltip says what stays, before anyone pays.
   - **One click, one payment.** The bill is made again at the click. If it differs from the one shown, nothing is mended or paid. Otherwise everything is mended first and paid after, to the town or castle.
   - The light damage on those pieces is on the bill too, though it would mend by itself.
2. **A message after a battle** when a spot of the player's or a companion's armour got ruined, and only then: one line, back on the map.
3. Later, if wanted: a mark in the inventory. That screen is in a library we may not read yet, or it takes modifiers of our own ("Torn"), which would change the items.

Lords have theirs mended by the same rules on days they spend in a town or castle, without paying.

### Soldiers (*design only*)

Soldiers have no pieces of their own. So one figure per unit: the average wear of its armour, 0 to 1.

- **After a battle:** Damage's reports of a unit's men who lived, averaged over all of its men; those with no report count as whole. Men who died take their armour with them, so losses don't raise the figure.
- **Next battle:** each man starts with a wear drawn around the figure, the same on every spot, at most 60%. Then some men are well armed and some ragged, as they would be.
- **Mending:** the field takes a little off each day down to 10%; a town, for the unit's supply cost, the rest. New men bring whole armour and lower the average.
- **Simulated battles** add a flat amount by losses.
- It needs Units' ids for each man in battle, and a `StartCondition` that Damage already accepts. Without Units: one figure per party.
