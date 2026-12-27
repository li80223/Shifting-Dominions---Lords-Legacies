# U7 · Grapple HUD

**Offline interface study for owner review.** [Open the standalone preview](preview/Grapple.html) on the author's PC or open [index.html](index.html) beside the PNG folder. The standalone version embeds the locally rendered A10 hold and A15/A16 strike footage. The source page also works without the optional videos. The game has no U7 integration yet.

## Bannerlord HUD

[Gauntlet prefab](bannerlord/GUI/Prefabs/OverhaulGrapple.xml) and [view model](bannerlord/GrappleHudVM.cs) for Combat. The first native version uses the game's stock square sprite and font. It runs without sprite packing or a browser. The 13 illustrated PNGs remain a separate skin for later packing. The native view has no input focus, attack logic, timer or scoring. The browser's simulation stays out of gameplay.

**Combat integration** (pending)

1. Include the view model source in the Combat build and the XML in the module's `GUI/Prefabs`. Keep the movie and filename identical. The local check project is only for verification.
2. Follow the existing breath bar mission view lifetime. Create a non-interactive GauntletLayer and a GrappleHudVM once, call `vm.Load(layer)` and add the layer to the mission screen. Avoid capturing inputs. The HUD starts hidden. Call `vm.Hide()` when the player leaves the grapple, loses control of their agent or opens photo mode. Remove the layer and finalize the view model with the mission.
3. Supply local-player-relative state with `Show(mounted, control, stamina, opponentEscape, mouse, defense, title, hint, leftLabel, rightLabel)`. Directions run clockwise from up at 0 to up-left at 7. Send −1 for neutral. The gold arrow is the rival's escape, the ivory outline is the player's mouse and the teal outline is the player's defense. These eight sectors are a presentation choice.
4. Map the actual tier boundaries to ±0.5 and ±1 for the display. Positive means the local player leads. Combat decides who can act, how strength affects the contest and when the grip ends. Supply localized title, action hint and input labels. In the opening neither side can attack. Show applicable one-handed actions only to the leader at tier I and add middle mouse for takedown at tier II. On mount the controller's remaining stamina fraction (0 to 1) replaces the contest bar and the dials disappear. Supply role-appropriate prompts. No mount escape mechanic is assumed.

**Repeatable offline check** from the repository root with PowerShell 7.3+, .NET 10 and cached NETStandard.Library. The script uses GameFolder or the standard Steam location. It reads the installed native UI resources locally and writes only build outputs. Run in a fresh process.

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File Assets/U7-grapple/bannerlord/check.ps1
```

Tested with Bannerlord v1.5.7. The real Gauntlet movie loader, widget layout, font data, sprite metadata and live bindings ran with stand-ins for display and input. All 49 widgets ignored events. Checked all eight directions, neutral input, signed meter limits, labels, mount stamina, hiding, reopening and release at the 1920 × 1080 reference size. The local [layout proof](preview/gauntlet-layout.png) uses measured positions with approximate text rendering. It is an offline illustration.

**Still needs a live test** after Combat connects the layer. Check readability at the owner's resolution, both roles, real input and attack restrictions, animation sync, stamina changes, release and mission cleanup. No module was installed or game launched for this check.

## Try it

Choose Begin. Aim around the left dial to put the ivory marker over the opponent's gold arrow. Use WASD on the right, including diagonals, to change your own escape direction. The opposing meter fills from the centre toward whoever is winning. The marker and words make the outcome readable without distinguishing colours.

- **Opening.** Both sides contest the grip at once. Movement input selects defense. Neither fighter can move through the world or attack.
- **Tier I.** The offensive leader can attack with one hand. Slash, Stab and Blunt hit show example attack choices. Only the applicable weapon actions belong in the eventual HUD.
- **Tier II.** Middle mouse requests the takedown. One-handed options remain available.
- **Mount.** The bar shows remaining stamina. Attack spends it and Exit mount leaves early. The demonstration uses A10 footage here. No mount or takedown animation or escape logic is implied.
- **Review shortcuts.** The bottom strip jumps to a state or changes the strength comparison. R resets. The strip, eight directions, opposing score, fixed target pattern, strength multipliers, attack shortcuts, timing and four-hit stamina budget are preview choices. Combat owns the actual input mapping, scoring and rules.

## Artwork

Each row names matching editable [SVGs](svg/) and individual [RGBA PNGs](png/). Dimensions are source pixels. Keep the icons square to their own view boxes. Leave labels as localized text in the host UI. Use the engine's existing stamina value.

| Sprite | Size | Placement |
|---|---|---|
| dial | 224 × 224 | One for each direction input, centre at 112,112 |
| escape | 80 × 112 | Gold opponent arrow |
| tracker | 56 × 48 | Ivory tracking chevrons at dial rim |
| defend | 72 × 104 | Shield for the player's escape |
| locked, strike, takedown, mount | 64 × 64 each | Opening and available actions |
| control-frame | 512 × 36 | Track runs from x 22 to 490, y 11 to 25 |
| player, rival, stamina | 32 × 14 each | Stretch horizontally. No border or repeating texture. |
| needle | 24 × 48 | Centre on score or stamina endpoint |

The direction icons point up. Rotate their parent about the dial centre in 45-degree increments. Use the dial layout in index.html for offsets. The game team packs the separate PNGs into its sprite sheet.

## Rebuild and checks

From the repository root run `node Assets/U7-grapple/build.mjs` with existing Node and Chrome. Set GRAPPLE_BROWSER to a local Chromium executable if needed. The script reads only local artwork and optional previews, renders the PNGs, creates the portable HTML and records screenshots under the ignored preview folder. It uses a separate local browser profile. To rebuild only sprites, append `--sprites`.

Checked all 13 sprites for dimensions and visible pixels, transparency on shaped assets, direction input, opening lock, tier transitions, attack selection, strength comparison, losing control, stamina depletion and exit. Reviewed local browser layouts. Bannerlord input, actual stamina and strength, animation synchronization and sprite packing remain untested.

Original SVG artwork and browser code. The optional footage uses this project's original practice rigs. Private project terms apply. No game files, third-party artwork, downloaded fonts or libraries.
