# A22 · Combat walk (guard up, eight directions)

**First blockout, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Review (half speed)](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A22-guardwalk.blend) · [Motion generator](walk.py) · [Shared solo helpers](../A21-stepin/solo.py)

Eight in-place looping cycles at 30 fps (`1.00 s` each, 31 frames; play frames 1–30 and wrap, frame 31 duplicates frame 1). Ten-frame pauses separate the eight takes in the single timeline. Separate FBX/pose exports wait for owner approval under `ASSETS.md` §3.

## Ground covered per cycle (from `Combat/DESIGN.md` §11 / `GuardedPace.Share`)

Using a provisional `2.0 m/s` reference full pace so the ellipse ratios match `Choices.cs` (**60%** forward, **50%** sideways, **45%** back):

| Clip name | Frames (@ 30 fps) | Lateral (+left / −right) | Forward (+ahead / −back) | Leading boot |
|---|---|---|---|---|
| `ovh_guardwalk_f` | 1–31 | `0.000 m` | `+1.200 m` | Left (`L`) |
| `ovh_guardwalk_fl` | 42–72 | `+0.707 m` | `+0.849 m` | Left (`L`) |
| `ovh_guardwalk_l` | 83–113 | `+1.000 m` | `0.000 m` | Left (`L`) |
| `ovh_guardwalk_bl` | 124–154 | `+0.707 m` | `−0.636 m` | Right (`R`) |
| `ovh_guardwalk_b` | 165–195 | `0.000 m` | `−0.900 m` | Right (`R`) |
| `ovh_guardwalk_br` | 206–236 | `−0.707 m` | `−0.636 m` | Right (`R`) |
| `ovh_guardwalk_r` | 247–277 | `−1.000 m` | `0.000 m` | Right (`R`) |
| `ovh_guardwalk_fr` | 288–318 | `−0.707 m` | `+0.849 m` | Left (`L`) |

Scale playback rate in-game to match the actual speed Bannerlord gives the character (`actual_speed / cycle_distance`).

## Applies to all eight clips

| Field | Value |
|---|---|
| Length | 1.00 s at 30 fps (30 intervals, 31 frames inclusive). |
| Loop | Yes. Exact bone-matrix loop seam verified (`0.0` error on every cycle). Interruptible at any frame. |
| Key moments | Two non-crossing shuffle beats per cycle: leader swings `0.00–0.20` and `0.50–0.70`; follower closes `0.25–0.45` and `0.75–0.95`. |
| Travel | 0 m on `Travel` (in-place). Feet slide back at exact cycle velocity during stance phases. |
| Distance between men | Single actor, origin on the ground under rest stance, facing −Y. |
| Feet | Never cross in sideways or diagonal cycles. Zero floor penetration, planted slip `< 0.000001 m`. |
| Weapon and stance | One-handed sword in A9 ready guard, left foot forward, no shield. Upper body holds guard steadily with subtle breathing bob. |
| Checked | Loop seam `0.0`, IK reach gap `< 0.000002 m`, planted-foot slip `< 0.000001 m`, max rotation step `< 0.26 rad`, longest leg stretch `0.877 m` (of `0.921 m`). |
| Not checked, known faults | True in-game combat walk speed (m/s) has not yet been read from a live battle log; playback speed must be scaled once measured. No shield/two-hand/spear variants yet. |
| Made with | Blender 4.5.17 LTS, Python, project practice rig from A10. |
| Source and licence | Original motion. Private project terms. No third-party assets. |

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A22-guardwalk/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A22-guardwalk/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A22-guardwalk/walk.py -- movies
```
