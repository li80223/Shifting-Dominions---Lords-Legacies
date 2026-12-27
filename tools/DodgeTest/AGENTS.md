# Dodge Test

Read the root guide first. Manager-owned standalone directional dodge experiment. Work only in tools/DodgeTest. No Harmony, contracts, campaign hooks, external packages or runtime file writes. Do not edit Combat. See DESIGN.md before changing the trial. Use the public Native View controller IsDisabled switch only for the jump press and the active dodge. Release owned pauses on all exit paths. Verify the Native View reference in build.ps1 and never ship it. JumpFilter.cs wraps Mission.InputManager while the player is on foot. Read Space from its Source for dodges. Restore only if the trial still owns the wrapper. Build checks exercise the filter against the installed input interface. Suppress CanJump only for the on-foot player in the active trial. Keep this independent of weapon eligibility and cooldown. Restore only flags the trial removed. Jump suppression lasts throughout the on-foot trial. The separate attack, defense and kick restrictions apply only during a dodge. The build checks start and interruption decisions against the installed action types.

Run from the repository root in a separate process.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\DodgeTest\build.ps1
```

Requires the cached .NET Standard 2.0 packages, .NET 10 and Bannerlord 1.5.7. Uses GameFolder if set. Runs game-free rules checks, builds against installed public assemblies, verifies the manifest and Native action name and creates build/OverhaulDodgeTest.zip. Assembly validation reads the compiled DLL as bytes so packaging can open it. No patches to check. Build output is ignored by Git.

All directions start a Native clip. PlayerPose overlays only the six leg bones at display time during pure sidesteps. CheckLegMask verifies the write set. Leave gear, torso and hand transforms to the engine. Keep the lateral travel path independent of overlay availability. Tune BaseRange and Launch in Rules/Dodge.cs. AgileRange is twice BaseRange. Dodge.Phase drives travel, Native speed and leg sampling. Hold Left Shift when pressing Space to compare the base variant. Preserve the original source curves. Verify attachment rendering in game.

The exported motion is src/Agile.pose. See tools/animation/README.md for regeneration. The build loads the embedded pose and tests conversions against TaleWorlds.Library. Use the game's System.Numerics.Vectors without shipping it.

Keep the assembly and manifest version in sync. Do not package game files, Blender files or the runtime. No installs without explicit authorization. Only the user runs the game.
