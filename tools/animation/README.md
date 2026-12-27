# Dodge studies

Open `build/Dodge.blend` with portable Blender 4.5.17 LTS and press Space. The teal fighter steps right and the orange fighter ducks farther right into attack preparation. The camera faces them. The grid is spaced at 25 cm. Markers on frames 9 through 27 identify the main poses. Timing and distance are for visual review only.

The two armatures use the same original segmented mannequin. Select an armature through the Outliner, enable overlays and switch to Pose Mode. Travel moves the body across the floor. Hips, Chest and Head control posture. Foot and Grip targets drive two-bone IK chains. The sword follows Grip.R. The bends come from the rest pose. Independent knee poles, toe pivots, finger controls and a skinned character are future work.

`build/Dodge-in-place.blend` mutes travel for integration studies. Feet move relative to the stationary root. Judge planted contacts in the travelling file. This is a practice skeleton, with no verified mapping to the game. The installed Native module references human_skeleton and contains skeletons.tpac. No loose Blender or FBX rig was found. No package was unpacked.

## Rebuild offline

Run from the repository root. The first command block regenerates both scenes and stills. Save manual edits under different names first. The second script checks the travelling scene and rewrites the four MP4 previews. No package installation is needed. The local Blender directory and build outputs are ignored by Git.

```powershell
$env:BLENDER_USER_RESOURCES = "$PWD\tools\animation\local\profile"
$blender = '.\tools\animation\local\blender-4.5.17-windows-x64\blender.exe'
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python tools/animation/dodge.py
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python tools/animation/review.py
```

Review Dodge.mp4, Dodge-slow.mp4 (one-third speed), Standard-side.mp4 and Agile-side.mp4. Check contacts in the travelling scene.

## Wide dodge

After generating the base scenes, use the same shell variables and run

```powershell
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python tools/animation/wide.py
& $blender -b -t 6 --factory-startup --python-exit-code 1 --python tools/animation/export_dodge.py
```

The first script saves Wide.blend and Wide.mp4 alongside the original scenes. It checks planted feet and shin reach. The second overwrites tools/DodgeTest/src/Agile.pose with evaluated IK samples, separating travel from hip motion and recording limb axes for live retargeting. Rebuild the module after exporting. The preview shows the practice rig.
