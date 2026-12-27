# A15 / A16 · Attacks in the hold

**First paired blockouts, awaiting owner review.** [Real time](preview/full-speed.mp4) · [Half speed](preview/review.mp4) · [Front](preview/front.mp4) · [Side](preview/side.mp4). Front and side also run at half speed. Local previews are ignored by Git.

[Editable Blender source](A15-A16-strikes.blend) · [Motion generator](strikes.py) · [Shared rig helpers](../A9-grab/pair.py) · [Approved A10](../A10-hold/sheet.md)

The six takes share the same timeline at 30 fps. Use the inclusive ranges below. Frames between takes are review pauses. Each pair includes the attacker A and the reacting fighter B, with the same origin, timing and frame range. Separate baked exports wait for preview approval under ASSETS.md §3. The names below are proposed export stems, with suffixes _a and _b.

## ovh_hold_stab

- Frames 1–17, 0.533 s. Contact at frame 11 (0.333 s). A draws the sword low and back around the right side, directs the point toward the visor, withdraws it and recovers the wrist bind. B recoils and turns away.
- One-handed sword. The 0.54 s brief and 0.32 s contact are rounded to whole frames. Check the pulled-back elbow and the direction of the point.

## ovh_hold_strike_right

- Frames 29–47, 0.60 s. Contact at frame 40 (0.367 s). A frees the right hand and cuts inward from his sword side. B's head turns with the cut.
- One-handed sword. Check that the cut reads as a short edge strike, with room beside A's right shoulder.

## ovh_hold_strike_left

- Frames 59–77, 0.60 s. Contact at frame 70 (0.367 s). A brings the hand across to the high inside line for a backhand cut. B turns in the opposite direction.
- One-handed sword. Check the crossguard near A's face and the return over the bound hands.

## ovh_hold_strike_above

- Frames 89–109, 0.667 s. Contact at frame 101 (0.40 s). A lifts the sword above the right shoulder and cuts down toward the helmet. B dips on contact.
- One-handed sword. Check the raised elbow, clearance and recovery into the held pose.

## ovh_hold_blunt

- Frames 121–139, 0.60 s. Contact at frame 132 (0.367 s). A makes a close one-handed head strike. B yields through the neck and trunk.
- The short blunt proxy replaces A's sword for this take only. Its head centre is 0.455 m from the grip. This is a visual reach test, not a new equipment item.

## ovh_hold_punch

- Frames 151–165, 0.467 s. Contact at frame 159 (0.267 s). A leans into a short right punch. B rocks back. Both recover to the hold.
- A has no weapon in this take. B retains the sword. The 0.45 s and 0.27 s targets are rounded to frames. This tests the unarmed movement in the asset brief. It does not enable new gameplay.

## Conditions for each pair

- **Timing and loop.** Single, interruptible actions. Each begins and ends at the A10 seam. B releases A's weapon wrist as the strike starts. A keeps B's sword wrist captured throughout. Contact targets 60% of the nominal length, rounded to a frame. B reacts after contact. Both recover their wrist grips by the last frame. Game logic determines when control resumes.
- **Travel and distance.** Zero travel for A and B. Their slots stay 1.20 m apart at entry, contact and exit. Ground origin midway between A (+Y, facing −Y) and B (−Y, facing +Y). Z up. Both feet planted throughout each take. Left foot forward. No shields. Either actor can take A's role by exchanging slots. Mirroring one actor alone breaks contact.
- **Checked offline.** Compared the opening and closing bone transforms to A10 for both fighters. Both feet remained planted. Maximum limb target error below 0.06 mm. The nearest approach to B's helmet centre occurs on each marked contact frame. Sampled clearance against chest, arm and attacker head proxies. Checked the left hand against the held wrist, and video frame counts and rates.
- **Not checked.** Actual armour, body scaling, collision volumes, damage, live equipment attachment, chaining outside the A10 seam and runtime blending. The contact checks are geometric approximations. Animation markers do not guarantee a hit. No parry, takedown or mount is included.
- **Tools and licence.** Blender 4.5.17 LTS. Original choreography and blunt proxy. Existing project-owned practice rig and props from A10, private project terms. No third-party assets.

## Rebuild

Run from the repository root with the existing portable Blender. Preserve manual edits elsewhere before rebuilding.

```powershell
New-Item -ItemType Directory -Force Assets/A15-A16-strikes/preview | Out-Null
Copy-Item Assets/A10-hold/A10-hold.blend Assets/A15-A16-strikes/preview/hold.blend
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python Assets/A15-A16-strikes/strikes.py -- movies
```
