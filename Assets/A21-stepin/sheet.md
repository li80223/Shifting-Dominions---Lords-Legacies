# A21 · Step with a swing (legs only)

**First blockout, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Review (quarter speed)](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A21-stepin.blend) · [Motion generator](stepin.py) · [Shared solo helpers](solo.py)

Both takes run at 60 fps (`0.25 s`, 15 intervals / 16 frames each). The second take sits after a brief review pause to show a shorter step (`0.40 m`). Arms, chest and head hold the A9 guard pose for readability only; **export legs only** (`Thigh.L/R`, `Shin.L/R`, `Foot.L/R`, and hip dip on `Hips`). Separate FBX/pose exports wait for owner approval under `ASSETS.md` §3.

## ovh_stepin (1.0 m full step)

| Field | Value |
|---|---|
| Item and clip name | A21 · `ovh_stepin` (legs only) |
| Files | [Source](A21-stepin.blend), [generator](stepin.py). No baked export yet. |
| Length | 0.25 s at 60 fps, frames 1–16 (15 intervals). |
| Loop | No. Can be cut off at any frame by a hit or cancelled attack. |
| Key moments | Guard at 0.00 s (f1). Lead boot lifts at 0.00 s, plants at 0.137 s (~f9). Rear boot lifts at 0.045 s (~f4), plants at 0.212 s (~f14). Settled at 0.25 s (f16). |
| Travel | 1.00 m forward (−Y) on `Travel`, matching `Combat/src/Rules/Step.cs` (`d * u * (1.5 - 0.5 * u)`). Disable `Travel` in-game if `Lunge.cs` supplies displacement. |
| Distance between men | Single actor, origin at starting ground point facing −Y. |
| Feet | Lead (`L`) planted 0.138–0.250 s. Rear (`R`) planted 0.000–0.045 s and 0.213–0.250 s. |
| Weapon and stance | One-handed sword proxy shown for context; left foot forward, no shield. Legs only — mirrorable if the combat stance swaps feet. |
| Checked | IK reach gap `< 0.00001 m`, planted-foot slip `< 0.000001 m`, zero floor penetration, max leg stretch `0.874 m` (of `0.921 m`), exact 1.00 m end offset. |
| Not checked, known faults | Not tested under live Bannerlord upper-body swing animations, with different weapon classes, or on sloped terrain. |
| Made with | Blender 4.5.17 LTS, Python, project practice rig from A10. |
| Source and licence | Original motion. Private project terms. No third-party assets. |

## ovh_stepin_short (0.40 m example)

| Field | Value |
|---|---|
| Item and clip name | A21 · `ovh_stepin_short` (legs only) |
| Files | Same scene, frames 41–56 (60 fps, 0.25 s). |
| Loop | No. Interruptible. |
| Travel | 0.40 m forward (−Y) on `Travel`, same curve as `ovh_stepin`. |
| Checked | IK reach gap `< 0.000001 m`, planted-foot slip `< 0.000001 m`, max leg stretch `0.810 m` (of `0.921 m`). |

## Timing note vs. `ASSETS.md`

`Combat/DESIGN.md` §13 matches `ASSETS.md` §2: **0.25 s**, up to **1.0 m** forward (`Lunge.cs` moves `d * u * (1.5 - 0.5 * u)`), followed by a `0.05 s` settle before the blow releases (since Combat 0.11.1). Keep `Travel` disabled in the engine if `Lunge.cs` carries the character so the man does not move twice.

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A21-stepin/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A21-stepin/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A21-stepin/stepin.py -- movies
```
