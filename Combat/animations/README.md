# The hold's animation (A10)

`Assets/A10-hold` is on our own practice rig. Here it is fitted to the game's skeleton and put into a small module, **OverhaulAnimations**, which Combat looks for (`../src/HoldClip.cs`). It is a module of its own so that the kit's editor can open it without our libraries.

**Never commit what comes out of this:** the fitted files hold the kit's skeleton. They stay in `Combat/build/animations`.

## 1. Prepare (an agent; starts nothing)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\animations\prepare.ps1
```

Needs the Modding Kit's `human_skeleton.fbx` and Blender 4.5.17 (`$env:Blender`, or `tools/animation/local`). Then copy `Combat\build\animations\OverhaulAnimations` into the game's `Modules`.

## 2. Import (a person: the editor opens only from the game's menu)

From TaleWorlds' public guides; nobody here has done it yet, so names on the screen may differ.

1. Start **Mount & Blade II: Bannerlord - Modding Kit** from Steam. In *Singleplayer > Mods* tick only the game's own modules and **Overhaul Animations**. Play.
2. In the main menu press **Ctrl + E**. In the editor: *Window > Show Resource Browser*.
3. The browser shows only what is imported, so **OverhaulAnimations** has just an empty **Assets** folder at first. The two files lie in the module's `AssetSources/hold`, which isn't shown. Click **Assets**, then the plus with the magnifier at the top right (**Scan new asset files**). If nothing is found: right click *Assets*, make a folder `hold`, click it and scan again. If still nothing: right click, **Import new asset**, and pick `ovh_hold_a.fbx` and `ovh_hold_b.fbx` in `Modules/OverhaulAnimations/AssetSources/hold`. Import both as animations on `human_skeleton`. (From the kit's own texts, 2026-12-27; which of the three ways works isn't known yet. The circular arrow looks for changed files, the folder opens the source folder.)
   Then click each imported animation, set **Owner Skeleton** to `human_skeleton` and save it. The import leaves it empty, and without it no clip can be saved ("Please set owner skeleton name for anim", seen 2026-12-27). Both have 28 bones and 61 frames, from 0 to 60.
4. In the same folder: right click, *Create > Animation Clip*, twice:

   | Property | First clip | Second clip |
   |---|---|---|
   | name (id) | `ovh_hold_a` | `ovh_hold_b` |
   | anim_data_name | what came from `ovh_hold_a.fbx` | what came from `ovh_hold_b.fbx` |
   | source1, source2 | 0 and 59 (the last but one) | the same |
   | duration | 2.0 | 2.0 |
   | blend_in_period | 0.2 | 0.2 |
   | flags | `cyclic`, `enforce_all`, `disable_hand_ik`, `disable_foot_ik` | the same |

   If the editor refuses a clip with the name of the animation, give the animation another name, not the clip: Combat's actions look for the clip.
5. Save. *File > Publish Module*: **pick OverhaulAnimations in the list** (not Native), under *Packing Type* tick **Client**, publish into a new, empty folder outside the module. Close. The result must hold `AssetPackages` with `.tpac` files: the first try (2026-12-27) gave only `RuntimeDataCache` and `SubModule.xml`, probably because no packing type was ticked. Such a folder is no use, publish again.

## 3. Finish (an agent)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\animations\prepare.ps1 -Finish <the published module>
```

It checks that both clips are in the published files and adds the two actions. They are left out until then, so that the game never meets an action without its clip. Install that folder as OverhaulAnimations, and tick it in the launcher.

## In the game

F11 to NEW GRAPPLING, `C` at a man. The log's line at the end of the hold says "animation begun …" or "no animation". Look at: both face each other and stand still on the ground; the free hand is at the other's weapon wrist (offline 6 to 18 cm from his hand, middle to middle); the weapon stays in the hand; the blade points where it should; a blow leaves the hold and comes back. If the men face the wrong way or lie flat, the axes went wrong at the import.
