# A11 · Push off from the hold (0.80 s)

**First paired blockout, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Half speed](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A11-pushoff.blend) · [Motion generator](push.py) · [Shared duo helpers](../A12-throw/duo.py)

One `0.80 s` paired take at 30 fps (frames 1–25, 24 intervals) opening on the exact approved **A10** hold seam. Both men finish cleanly in the A9 ready guard. **Either clip can be played alone:** from frame 16 onward (`0.50 s`), neither actor's arms or body depend on or touch the other (hips end `1.45 m` apart), so Combat can use `_a` and `_b` independently (e.g. pushing one man off vs. both separating when the hold expires). Separate FBX/pose exports wait for owner approval under `ASSETS.md` §3.

## ovh_pushoff_a / ovh_pushoff_b

| Field | Value |
|---|---|
| Item and clip name | A11 · `ovh_pushoff_a` (pusher, teal) / `ovh_pushoff_b` (pushed, orange) |
| Files | [Source](A11-pushoff.blend), [generator](push.py). No baked export yet. |
| Length | 0.80 s at 30 fps, frames 1–25 (24 intervals). |
| Loop | No. Ends in the A9 ready guard. Interruptible. |
| Key moments | A10 hold seam at `0.00 s` (f1). B lets go `0.05–0.21 s` (f3–f7). A lets go `0.29–0.50 s` (f9–f16). B off balance at `~0.47 s` (f15). Clear of each other from `0.50 s` (f16). Both in guard at `0.80 s` (f25). |
| Travel | On `Travel`: A drives forward `0.30 m` (−Y); B is shoved back `0.55 m` (−Y in world, away from A). Final hip separation `1.45 m` (from `1.20 m`). |
| Distance between men | `1.20 m` at start → `1.45 m` at end. Origin midway between starting A10 slots. |
| Feet | A: `L` swings `0.06–0.40`, `R` swings `0.36–0.70`. B: `R` swings `0.15–0.50`, `L` swings `0.42–0.78`. Planted feet never slide. |
| Weapon and stance | One-handed swords, no shields, left foot forward. Swap actor slots to reverse roles; do not mirror one actor alone. |
| Checked | A10 opening seam `< 0.000001`, IK reach gap `< 0.00002 m`, planted-foot slip `< 0.000001 m`, zero floor penetration, max rotation step `0.354 rad`, hands clear `> 0.30 m` from frame 16 onward. |
| Not checked, known faults | Chaining into Bannerlord's native stagger action for the pushed man (`B`) after `0.80 s`, weapon/armour collision, and height scaling remain untested in-game. |
| Made with | Blender 4.5.17 LTS, Python, project practice rig from A10. |
| Source and licence | Original motion. Private project terms. No third-party assets. |

## Timing note vs. `ASSETS.md`

Matches `Combat/DESIGN.md` §14 (`Tuning.PushOffTime = 0.80 s`). The follow-up stagger for the pushed man uses the game's own stagger animation (`ASSETS.md` §10).

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A11-pushoff/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A11-pushoff/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A11-pushoff/push.py -- movies
```
