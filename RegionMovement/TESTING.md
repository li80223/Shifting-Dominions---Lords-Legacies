# Map module: in-game test

For v0.4.2. The user runs this; it takes about 20 minutes. Nothing here has been done yet.

## Set up

1. In the launcher, enable **Harmony** (Workshop), **War Sails** and **Region Movement**. Harmony goes at the top and Region Movement at the bottom. Leave Region Map Check and the other overhaul modules off, so a fault is easy to trace.
2. Start a **new Sandbox campaign**. Don't load or overwrite `save001`.

## Check

| # | Do | Expect |
|---|---|---|
| 1 | Reach the campaign map | Green message: "Regions: loaded 6235 regions in … ms" |
| 2 | Click somewhere far away | "Regions: crossing into …, about … h" for each block, usually 1 to 3 hours |
| 3 | Click back the way you came during a crossing | The party finishes the crossing, then turns |
| 4 | Ride to a town and a castle, and enter both | You can enter and leave as usual. No parties stand still near them for hours |
| 5 | Look at parties in the same block | They stand apart, not in a pile |
| 6 | Press **Ctrl+B** | A list of visible parties in your block, with your lookout and camouflage. With nobody in sight, a message shows the ratings |
| 7 | Let looters into your block | The game pauses with "Hostiles in your block" |
| 8 | Choose **Carry on**, then **Interact** another time, once on a band that is chasing you | Carry on closes the list. Interact opens the normal encounter, or says they would slip away |
| 9 | Fast-forward 5 to 10 days | No stutter. Bandits leave villagers near patrols and lords alone, sometimes with "…'s scouts drive off …" |
| 10 | Compare the number of bandits before and after | It may grow, because lords rarely catch them now. Note if it balloons |
| 11 | Save to a new slot, then load it | The green message again, and crossings still work |
| 12 | Last, on a copy of that save: load it with Region Movement off | The campaign plays on as the normal game |

## If something goes wrong

Red "Regions:" text means an error. Note roughly when and where it happened, and what you were doing. Note parties that stand still for hours too: nothing records those.

The mod writes to `Modules\RegionMovement\Reports` in the game folder:

| File | Written when |
|---|---|
| `report.txt` | Every time a campaign loads: load time, blocks, and the scale used for AI distances |
| `patch-error.txt` | A patch didn't attach; that part of the game runs as normal |
| `error.txt` | The blocks couldn't be loaded; the mod does nothing |
| `movement-error.txt` | A party's movement or a scouting check failed; the game's own behaviour was used |
| `update-error.txt` | The block list and scouting stopped until the next load; movement goes on |

- Old error files are not deleted. Compare their dates with `report.txt`.
- `movement-error.txt` holds only the first such error since the game was started, so restart the game before testing again.
