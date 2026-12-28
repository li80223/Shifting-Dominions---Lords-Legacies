# A15 / A16 · Attacks in the hold (high-momentum rework: Tier 1 & Tier 2)

**Reworked paired blockouts, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Half speed](preview/review.mp4) · [Side](preview/side.mp4) · [Front](preview/front.mp4). Local previews are ignored by Git.

[Editable Blender source](A15-A16-strikes.blend) · [Motion generator](strikes.py) · [Shared rig helpers](../A9-grab/pair.py) · [Approved A10](../A10-hold/sheet.md)

Reworked after owner feedback (2026-12-28) to replace the floaty hand-only motion with ground-up medieval grappling (*Ringen* / Fiore / Talhoffer) body mechanics:
- **Kinematic chain:** hips load & fire **first**, chest whips **second**, shoulder/weapon cracks **last**.
- **Acceleration curve:** slow coil into a **cubic whip** (`whip_in`) peaking right at contact (`~10–30 m/s`), brief follow-through (`snap_out`) past the visor, then recovery to the A10 hold.
- **Explosive recoil:** B's head snaps hard in 2 frames, shoulders twist, hips buckle, then recovers back to the hold.

Separate baked FBX/pose exports wait for owner approval under `ASSETS.md` §3.

## Tier 1 — slightly interrupted regular swings/stabs inside the hold

| Proposed stem (`_a` / `_b`) | Frames (@ 30 fps) | Contact | Duration | Peak tip speed |
|---|---|---|---|---|
| `ovh_hold_stab` | 1–17 | f11 (`0.333 s`) | `0.533 s` | `13.6 m/s` |
| `ovh_hold_strike_right` | 29–47 | f40 (`0.367 s`) | `0.600 s` | `21.7 m/s` |
| `ovh_hold_strike_left` | 59–77 | f70 (`0.367 s`) | `0.600 s` | clean backhand |
| `ovh_hold_strike_above` | 89–109 | f101 (`0.400 s`) | `0.667 s` | `25.6 m/s` |
| `ovh_hold_blunt` | 121–139 | f132 (`0.367 s`) | `0.600 s` | `13.6 m/s` |
| `ovh_hold_punch` | 151–165 | f159 (`0.267 s`) | `0.467 s` | `9.6 m/s` |

## Tier 2 — dominant, full-strength unblocked regular swings/stabs

| Proposed stem (`_a` / `_b`) | Frames (@ 30 fps) | Contact | Duration | Peak tip speed |
|---|---|---|---|---|
| `ovh_hold_t2_stab` | 177–197 | f189 (`0.400 s`) | `0.667 s` | `14.6 m/s` |
| `ovh_hold_t2_strike_right` | 209–231 | f222 (`0.433 s`) | `0.733 s` | `30.0 m/s` |
| `ovh_hold_t2_strike_above` | 243–267 | f257 (`0.467 s`) | `0.800 s` | `24.0 m/s` |
| `ovh_hold_t2_blunt` | 279–301 | f292 (`0.433 s`) | `0.733 s` | `17.4 m/s` |

## Conditions for each pair

- **Start / end seam:** All 10 takes begin and end on the exact approved A10 hold (`seam error < 8e-7`). A keeps B's right weapon wrist pinned throughout (`wrist error = 0.000000 m`).
- **Travel and spacing:** Zero travel for both men, fixed `1.20 m` slot spacing, feet planted, left foot forward, no shields.
- **Checked offline:** IK reach gap `< 0.00004 m` on all Tier 1 & Tier 2 takes (except inspect left), zero wrist drift, A10 opening/closing seams, and tip velocity peaking at/immediately around contact.
- **Not checked in-game:** Bannerlord skeleton import, weapon/armour collision, and blending with Combat's Tier 1/Tier 2 contest timing.
- **Tools and licence:** Blender 4.5.17 LTS. Original choreography and practice rig. Private project terms.

## Rebuild

```powershell
New-Item -ItemType Directory -Force Assets/A15-A16-strikes/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A15-A16-strikes/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A15-A16-strikes/strikes.py -- movies
```
