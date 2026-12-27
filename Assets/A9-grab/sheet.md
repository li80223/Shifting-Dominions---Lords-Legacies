# A9 · Grab and catch

First timing study. [Real time](preview/full-speed.mp4) · [Paired review](preview/review.mp4) · [Front](preview/front.mp4) · [Side](preview/side.mp4). The paired, front and side reviews are half speed, with a brief hold at the join and a cut to the alternative miss. Local previews are ignored by Git.

## ovh_grab_reach_a

- **Files and length.** [A9-grab.blend](A9-grab.blend), frames 1–24 at 60 fps, 23 intervals (0.383 s). One shot, interruptible. B guards and brings the sword wrist forward to meet the grab.
- **Timing.** Guard at 0 s, dip and drive at 0.21 s, A catches B's weapon wrist at 0.383 s. Provisional timing is 0.30 s plus 0.15 s per metre, capped at 0.45 s and rounded to a whole frame. See LUNGE and REACH in grab.py.
- **Travel and feet.** A moves 0.60 m along −Y on Travel. B stays put. Ground origin midway between final positions, slot spacing 1.80 → 1.20 m. A's rear foot plants until 0.17 s, lead plants from 0.21 s. B has both feet planted. Runtime should supply the displacement once.

## ovh_grab_seized_a / ovh_grab_seized_b

- **Files and length.** Same scene, synchronized tracks A and B, frames 24–39 (0.25 s at 60 fps), no loop. Frame 24 is shared with the reach. Frames 40–69 are review padding.
- **Timing.** A has B's wrist at entry. B jolts at 0.083 s, captures A's wrist by 0.183 s. Both finish at the exact A10 opening pose. The escape window remains a gameplay decision.
- **Travel and feet.** 1.20 m throughout, same origin, no travel, all four feet planted.

## ovh_grab_miss_a

- **Files and length.** Same scene. Frames 70–93 repeat A's approach without B. Alternative miss recovery frames 93–129, 0.60 s at 60 fps, no loop.
- **Timing.** Empty grasp at entry. Overreach at 0.15 s, recovered to guard at 0.60 s. The cut to the second take is for review only.
- **Travel and feet.** No further travel during recovery, both feet planted. No target in this take. A finishes at the same ground slot as for the successful reach.

## Applies to all tracks

- Right-hand one-handed swords, left foot forward, no shields. Each free hand targets the opposing sword wrist. Swap fighter slots to exchange roles. Mirroring one fighter alone breaks the grip.
- Blender 4.5.17 LTS. Original motion, project-owned A10 rig and props, private project terms. No external assets.
- Checked the shared closing pose, A10 handoff across all bones, limb reach, rotation continuity, approach plants, render lengths and rates. No game loading, differing scales, other lunge lengths, live collision, actual weapon or armour tests. This is a blockout. Bake separate animation files only after owner review.
- Rebuild from the repository root. Save manual edits elsewhere before regenerating. Use the existing portable Blender.

```powershell
New-Item -ItemType Directory -Force Assets/A9-grab/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A9-grab/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A9-grab/grab.py -- movies
```
