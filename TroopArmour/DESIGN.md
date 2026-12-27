# Troop armour: design

**What the owner wants** (2026-12-26): a mostly Byzantine setting, with scale and mail instead of plate; heavy armour rare; troops re-equipped to match; more ways to unhorse riders, but difficult.

**What the owner chose on 2026-12-26:** build the Empire's armour first and judge it in the game, the other factions wait; include the unhorsing weapons and the lighter bows. "About 1 man in 50 in the heaviest armour" was in the question answered that way.

## Rules

- **Heaviest armour** is metal body armour with 45 points or more. It is for lords and a few of the best riders.
- Everyone else wears scale, lamellar or mail below that. Solid plate pauldrons and western full helms go.
- Lords keep their gear. So do all troops not named in `plan.json`.
- We choose other items for a troop. The items themselves stay as the game made them.

## The Cataphract

| Variant | Cataphract T5 | Elite Cataphract T6 | Seasoned lord's army in the heaviest | Range |
|---|---|---|---|---|
| A, as first proposed | never; 40 points on body and shoulders | 4 outfits in 10 | 2.0% | 0.9 to 4.2% |
| **B, the default** | 2 outfits in 10; the others 46 | 3 in 10 | 2.4% | 1.2 to 4.2% |

B came from an agent's suggestion, because the owner wants heavy riders close to unstoppable. **The owner hasn't chosen between A and B.** Switch with `cataphract` in `plan.json`.

## Weapons

- **Unhorsing:** a Rhomphaia, which hooks, for the Imperial Menavliaton (1 outfit in 3) and Elite Menavliaton (all). A Fine Steel Leaf Spear, which throws riders, for the Sturgian Heavy Spearman and the Khuzait Darkhan (1 in 3 each). The other factions have enough already.
- **Lighter bows** for four archers whose own bow is too heavy for them (Gear, `DESIGN.md` §15). They keep their arrows.

## Open

- Nothing has been seen in the game yet. Existing saves should pick up the changes, because soldiers' outfits aren't stored in a save; not tested.
- Armour for the other factions.

## For the next version

- **Battanian Militia Archer:** the Mountain Hunting Bow (`mountain_hunting_bow`) instead of the Ranger Bow. Gear recommends it: also Battanian and tier 1, but light enough for him to draw fully, at 69 J an arrow by Gear's figures.
  Checked in the game's files: the item exists and is Battanian, it asks for no bow skill (he has 80 in a campaign), and it shoots arrows, so the ones he carries fit. He fights on foot. Not tried in the game.
  **Tell the owner when it goes in:** the bow named in the proposal was the Ranger Bow.
- **Known, left alone for now:** by Gear's figures, the tier 4 Veteran Infantryman's Legionary Mail outlasts the tier 5 Legionary's Ornate Scale: 6.4 against 4.2 great axe blows, and 16.5 against 3.3 great hammer blows. The scale stops arrows and cuts better until it breaks.
