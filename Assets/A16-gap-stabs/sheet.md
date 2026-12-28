# A16 · Short-blade & armour-gap stabs in a hold

**First paired blockouts, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Half speed](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A16-gap-stabs.blend) · [Motion generator](gap_stabs.py) · [Shared rig helpers](../A9-grab/pair.py) · [Approved A10](../A10-hold/sheet.md)

Targeted close-quarters thrusts using a `0.33 m` dagger/short-blade proxy (`0.41 m` grip center to tip) on the approved **A10** hold seam (`1.20 m` spacing, zero travel, pinned left hand). Designed so Combat can later **alternate** them or **select by enemy armour type** (e.g. throat/armpit/waist gaps against plate, chest/belly against lighter armour). Each take uses ground-up *Ringen* driving momentum (cubic whip into contact) and **zone-specific recoil** on B.

Separate baked FBX/pose exports wait for owner approval under `ASSETS.md` §3.

| Proposed stem (`_a` / `_b`) | Frames (@ 30 fps) | Contact | Duration | Target zone & B reaction | Peak tip speed |
|---|---|---|---|---|---|
| `ovh_hold_stab_chest` | 1–13 | f8 (`0.233 s`) | `0.400 s` | Sternum / chest — arched blow-back | `7.9 m/s` |
| `ovh_hold_stab_belly` | 23–35 | f30 (`0.233 s`) | `0.400 s` | Stomach / gut — sharp forward crunch/fold | `8.9 m/s` |
| `ovh_hold_stab_throat` | 45–57 | f52 (`0.233 s`) | `0.400 s` | Chin / gorget / visor gap — head whips straight back | `7.1 m/s` |
| `ovh_hold_stab_armpit` | 67–81 | f75 (`0.267 s`) | `0.467 s` | Voided shoulder / armpit under pinned arm — twist away | `11.1 m/s` |
| `ovh_hold_stab_waist` | 91–103 | f98 (`0.233 s`) | `0.400 s` | Waist / fauld / groin gap — hips kick back & fold | `10.8 m/s` |
| `ovh_hold_stab_alt` | 113–135 | f119 & f130 | `0.733 s` | Rapid alternating **belly → throat** combo | combo |

## Conditions for each pair

- **Start / end seam:** All 6 takes start and end on the exact approved A10 hold (`seam error = 7.15e-7`). A keeps B's right sword wrist pinned throughout (`wrist error = 0.000000 m`).
- **Travel and spacing:** Zero travel, fixed `1.20 m` slot spacing, feet planted, left foot forward, no shields.
- **Checked offline:** IK reach gap `< 0.00005 m` across all 6 takes (including the `alt` combo), zero wrist drift, exact A10 seams, and tip velocity peaking right at/after contact.
- **Not checked in-game:** Bannerlord skeleton import, armour gap collision, dagger/short-sword grip scaling, and alternating/armour-based selection logic in Combat.
- **Tools and licence:** Blender 4.5.17 LTS. Original choreography, dagger proxy, and practice rig. Private project terms.

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A16-gap-stabs/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A16-gap-stabs/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A16-gap-stabs/gap_stabs.py -- movies
```
