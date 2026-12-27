# A10 · Two-point hold

**Owner approved the revised hold preview. Full-body loading remains untested.** One action shared by two fighters. Both control the other man's sword wrist with their free hand. Both roots stay fixed. The pressing fighter turns the opposing sword wrist down and out while lifting his own sword hand. The defender shifts one foot diagonally 13.3 cm, braces and recovers. Both grips remain engaged. No grab or exit is included.

Review the [paired hold](preview/review.mp4), [side](preview/side.mp4) and [front three-quarter](preview/front.mp4) for two cycles. The elevated front angle keeps the hands visible. The [moving check](preview/shuffle-check.mp4) shows the same hold with temporary foot placement and shared travel. Videos and the traveling review scene are local, under the ignored preview directory.

## Clip A

| Field | Value |
|---|---|
| Item and clip name | A10 · `ovh_hold_a` · teal |
| Files | [Source](A10-hold.blend), [baked animation](ovh_hold_a.fbx), [samples](ovh_hold_a.pose). Pair with B below. |
| Length | 2.00 s at 30 fps, frames 1–61. Play 1–60, then wrap. Frame 61 duplicates 1. |
| Loop | Yes. Two cycles give 4 s. Can be interrupted at any frame. |
| Key moments | Both wrists engaged at 0 s. A presses at 0.40 s, B plants at 0.50 s. Square at 1.00 s. A yields at 1.40 s and braces from 1.50 to 1.70 s. Same contact at 2.00 s. No release or attack window. |
| Travel | 0 m per cycle. Starts at (0, +0.60, 0) facing −Y. |
| Distance between men | 1.20 m at start, contact and end. Both armature objects share the ground origin midway between them. |
| Feet | Right foot planted 0–2 s. Left lead planted 0–1.20 s, steps out, plants 1.50–1.70 s and returns at 2.00 s. |
| Weapon and stance | Right hand holds a one-handed sword, left hand clamps B's right forearm. No shield. Exchange actor slots to reverse roles. A single mirror swaps weapon hands and breaks the pair. |
| Checked | Loop, IK, blade clearance probes, foot plants, reimport and pose samples. See joint checks below. |
| Not checked, known faults | Practice rig only. Game attachments, body scaling, combat interruption and collision need live tests. |
| Made with | Blender 4.5.17 LTS, Python and the project's practice rig. |
| Source and licence | Original motion and mitten blocks. Project-owned practice rig, props and materials from the local copy of `tools/animation/build/Dodge.blend`. Same private project terms. No third-party assets. |

## Clip B

| Field | Value |
|---|---|
| Item and clip name | A10 · `ovh_hold_b` · orange |
| Files | [Source](A10-hold.blend), [baked animation](ovh_hold_b.fbx), [samples](ovh_hold_b.pose). Pair with A above. |
| Length | 2.00 s at 30 fps, frames 1–61. Play 1–60, then wrap. Frame 61 duplicates 1. |
| Loop | Yes. Two cycles give 4 s. Can be interrupted at any frame. |
| Key moments | Both wrists engaged at 0 s. B yields at 0.40 s, braces from 0.50 to 0.70 s, squares at 1.00 s and presses at 1.40 s. A plants at 1.50 s. Same contact at 2.00 s. No release or attack window. |
| Travel | 0 m per cycle. Starts at (0, −0.60, 0) facing +Y. |
| Distance between men | 1.20 m at start, contact and end. Same midpoint ground origin as A. |
| Feet | Left lead planted 0–2 s. Right rear planted 0–0.20 s, steps out, plants 0.50–0.70 s and returns to its initial plant at 1.00–2.00 s. |
| Weapon and stance | Right hand holds a one-handed sword, left hand clamps A's right forearm. No shield. Swap slots as a pair. Do not reflect one clip alone. |
| Checked | Loop, IK, blade clearance probes, foot plants, reimport and pose samples. See joint checks below. |
| Not checked, known faults | Same live tests as A. The scripted exchange of pressure is illustrative. It does not choose a winner. |
| Made with | Blender 4.5.17 LTS, Python and the project's practice rig. |
| Source and licence | Original motion and mitten blocks, same private project practice rig and materials as A. No third-party assets. |

## Loader handoff

- **FBX is the absolute pose reference.** Each file contains one armature, 15 named tracks and a static `Travel` parent, Z up, metres, baked every frame. No meshes or weapons are in the FBXs. The sword proxy follows `Grip.R` in the source. Apply the starting slot and facing only once. Synchronize both clips to one clock.
- The optional text samples follow [ASSETS.md §4](../../ASSETS.md). Each starts with `DODGE2 30 61` and the same 15 track names. Each sample contains hip displacement and zero travel, then 15 quaternion and limb-axis rows in actor right/forward/up coordinates. Rotations are relative to frame 1. **Frame 1 is already a hold** and its absolute orientation cannot be recovered from identity deltas alone. Use the FBX starting pose. The current 19-sample leg loader rejects these files. Do not substitute them for the dodge resource.
- On a full-body test, check the right grip against the hilt and the stowed gear against the torso throughout both cycles. Match each free hand to a point 66 mm up the opponent's right forearm from the wrist, with the practice palm centre 101 mm radially off that axis. These are mannequin dimensions. Preserve wrist contact when adapting proportions.
- Keep the opening movement locked. After control is won, use shared locomotion plus foot placement when shuffling. The travel preview replaces the defensive foot targets. Simply translating the roots would slide the feet. The review overlay uses a 20-frame stride, alternating 10-frame plants, with 0.67–1.00 m per stride at 1–1.5 m/s. No extra gameplay clip is exported.

## Joint checks and limits

Both FBXs reimported with one 16-bone armature each. Across all 61 frames, the largest absolute difference in any transform component was under 0.000003. Both text exports have 61 complete samples and normalized quaternions. The reopened source passed the loop and foot checks.

At the authored 1.20 m slot spacing, both hands stay on the target wrists and both roots stay fixed. The moving boot lifts up to 5.1 cm. The other foot stays planted. Both boots clear the floor during the shifts. Re-solving the practice controls at 1.15 and 1.25 m kept hand IK error below 0.04 mm. The fixed 1.20 m exports do not automatically adapt. Shared forward and backward motion at 1 and 1.5 m/s passed the planted-foot check with the preview overlay. Padded chest and helmet probes cleared the blades. These are approximate checks, not tests with game armour. Scaling A alone by ±5% around his ground slot would displace a hand by up to 74 mm without correction. No game skeleton, kit, gameplay or gear loading was tested.

## Design notes for Combat

The owner wants both fighters to contest control simultaneously. Movement input directs the defensive escape attempt. An arrow shows the opponent's escape direction, which the offensive mouse input must follow. Relative strength changes how long tracking is needed. Neither can attack or move through the world during the opening. The loop's pressure changes carry no gameplay timing.

1. **Tier 1.** The fighter ahead on offense can use one-handed weapons. Blunt weapons target the head. Blades can stab or slash.
2. **Tier 2.** Middle mouse requests a takedown into a mounted top position. The top fighter can attack until out of stamina or choosing to exit. Escapes from mount are deferred.

The next studies are the grab (timing provisional) and held attacks. Gameplay, UI and tier logic belong to Combat.

## Reproduce locally

Run from the repository root with the existing portable Blender. Save manual edits separately first. This regenerates A10 files only. The original practice scene stays untouched.

```powershell
New-Item -ItemType Directory -Force Assets/A10-hold/preview | Out-Null
Copy-Item tools/animation/build/Dodge.blend Assets/A10-hold/preview/practice.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A10-hold/hold.py -- export test movies
```
