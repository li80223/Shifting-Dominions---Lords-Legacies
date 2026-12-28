# A12 · Throw and failed throw

**First paired blockout, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Half speed](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A12-throw.blend) · [Motion generator](throw.py) · [Shared duo helpers](duo.py)

Both takes run at 30 fps starting on the exact approved **A10** hold seam (`1.20 m` spacing, A on `+Y` facing `−Y`, B on `−Y` facing `+Y`). Frames 1–13 (`ovh_throw_a/b`) and frames 25–37 (the first `0.40 s` of `ovh_throw_fail_a/b`) are **bitwise identical** (`0.0` seam error), so the throw's outcome only needs to be decided at `0.40 s`. Separate FBX/pose exports wait for owner approval under `ASSETS.md` §3.

## ovh_throw_a / ovh_throw_b

| Field | Value |
|---|---|
| Item and clip name | A12 · `ovh_throw_a` (thrower, teal) / `ovh_throw_b` (victim, orange) |
| Files | [Source](A12-throw.blend), [generator](throw.py). No baked export yet. |
| Length | 0.40 s at 30 fps, frames 1–13 (12 intervals). |
| Loop | No. At frame 13, B is released losing balance for the game's knockdown/fall (`IKnockDowns`, ~2 s). |
| Key moments | A10 seam at 0.00 s (f1). Hip drop & twist peak at ~0.17 s (f6). B's free hand releases `0.16–0.31 s`; A's free hand releases `0.22–0.40 s`. Decided / released at 0.40 s (f13). |
| Travel | `0.00 m` for both men on `Travel`. |
| Distance between men | `1.20 m` slot spacing throughout; midpoint origin on the ground. |
| Feet | A: both feet planted `0.00–0.40 s`. B: right foot planted `0.00–0.40 s`; left foot lifts off from `0.22–0.40 s` as he tilts off balance. |
| Weapon and stance | One-handed swords, no shields, left foot forward. Swap actor slots to reverse roles; do not mirror one fighter alone. |
| Checked | A10 opening seam `< 0.000001`, shared `throw` vs `fail` error `0.0`, IK reach gap `< 0.00002 m`, planted-foot slip `0.0`, zero floor penetration, max rotation step `0.434 rad`. |
| Not checked, known faults | Blending directly into Bannerlord's native knockdown fall animation, weapon/armour collision, and height-difference scaling have not been tested in-game. |
| Made with | Blender 4.5.17 LTS, Python, project practice rig from A10. |
| Source and licence | Original motion. Private project terms. No third-party assets. |

## ovh_throw_fail_a / ovh_throw_fail_b

| Field | Value |
|---|---|
| Item and clip name | A12 · `ovh_throw_fail_a` (thrower, teal) / `ovh_throw_fail_b` (victim, orange) |
| Files | Same scene, frames 25–55 (30 intervals, 1.00 s total: frames 25–37 shared attempt, frames 37–55 `0.60 s` open recovery). |
| Loop | No. At frame 55 both stand in the A9 ready guard. |
| Key moments | Identical to `ovh_throw` on frames 25–37 (`0.00–0.40 s`). Grip breaks at `0.40 s` (f37). A overcommitted & open around `0.60 s` (f43). Both back in guard at `1.00 s` (f55). |
| Travel | On `Travel`: A steps back `0.20 m` (+Y), B breaks free back `0.35 m` (−Y) — final spacing `1.75 m` (`+0.55 m` separation). |
| Feet | Recovery phase (`0.40–1.00 s`): A steps `L` `0.00–0.38` then `R` `0.34–0.72`; B steps `R` `0.00–0.38` then `L` `0.28–0.68` of recovery. |
| Checked | Shared first `0.40 s` exact match (`0.0`), IK reach gap `< 0.00002 m`, planted-foot slip `< 0.000001 m`, zero floor penetration, max rotation step `0.663 rad`. |
| Not checked, known faults | Live gameplay timing where B regains action slightly earlier than A's `0.60 s` open recovery needs runtime gating (`Combat/DESIGN.md` §14). |
| Made with | Blender 4.5.17 LTS, Python, project practice rig from A10. |
| Source and licence | Original motion. Private project terms. No third-party assets. |

## Timing note vs. `ASSETS.md`

Matches `Combat/DESIGN.md` §14 (`Tuning.ThrowTime = 0.40 s`, `RecoverFail = 0.60 s`).

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A12-throw/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A12-throw/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A12-throw/throw.py -- movies
```
