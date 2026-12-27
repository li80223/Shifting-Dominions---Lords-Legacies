# Bannerlord Overhaul

An overhaul of **Mount & Blade II: Bannerlord** (v1.5.7 with the War Sails expansion), built as separate C# modules that each work alone: travel between map regions, new damage and armour, lock-on combat, lasting units, new skills, gear, battle AI, technology and a campaign that doesn't converge.

**State:** in development. Most of it passes offline checks only and hasn't been proven in the game. See [STATUS.md](STATUS.md).

| You are | Read |
|---|---|
| New here, person or agent | [SETUP.md](SETUP.md) |
| An AI agent, any provider | [AGENTS.md](AGENTS.md), then the `AGENTS.md` of your module |
| Curious what it should become | [MODULES.md](MODULES.md), [RULES.md](RULES.md) |
| Looking for the plan and who owns what | [MODULES.md](MODULES.md) |
| Making animations, models, icons or sounds | [ASSETS.md](ASSETS.md) |
| Continuing the dodge and rigging work | [Dodge Test handoff](#dodge-test-handoff), [agent guide](tools/DodgeTest/AGENTS.md), [test history](tools/DodgeTest/DESIGN.md) |
| Coordinating across sessions | [Status and owners](STATUS.md), [handoff notes](HANDOFFS.md) |

This repository is public, so anyone can read what is pushed. It holds no game code, and you need your own copy of the game. The owner hasn't chosen a licence: ask them before you reuse or publish any of it elsewhere.

## Dodge Test handoff

**0.3.9 is installed on the owner's PC and awaits an in-game comparison.** The manager maintains [OverhaulDodgeTest](tools/DodgeTest/) as a standalone experiment. Combat owns production controls and movement. The trial disables itself when Overhaul Combat is enabled. It uses public game APIs without Harmony patches or changes to saved bindings.

### What to test

The player runs a single-player Custom Battle on open, level ground with Dodge Test enabled and other overhaul modules off. Start on foot with a one-handed melee weapon drawn and the off hand empty. Look for the 0.3.9 message. F9 is retired.

| Temporary controls | Variant | Clear-ground travel | Duration |
|---|---|---:|---:|
| Space + WASD | Agile | 3.2 m | 0.80 s |
| Left Shift + Space + WASD | Base | 1.6 m | 0.80 s |

Space without a direction goes backward. Hold Left Shift at takeoff to compare the base move. Both distances apply in every direction, including diagonals. The owner chose the two distances. The modifier is a test shortcut. Stat selection comes later.

- **Timing.** Dodge from a walk or run. The opening covers about 53% of travel by 0.20 s and 92% by 0.40 s. Recovery fills the remaining time. Allow one second between starts.
- **Controls.** The trial suppresses jumping on foot, including during cooldown. It pauses normal player controls during a dodge and buffers one attack tap for a successful landing. Holding defense at landing cancels the tap. Hits and falls can interrupt. There is no invulnerability.
- **Clearance.** The trial can shorten a landing or cross thin scenery when a valid landing exists beyond it. It checks for troops and battle boundaries. Test open ground first. Crossing can visibly snap and remains experimental.

**Evidence so far.** The owner liked forward and backward travel in 0.3.7. Sideways movement sometimes fell short and equipment separated from the body. In 0.3.8 the game took over the upper body and equipment again. Version 0.3.9 passed 1,041 offline checks plus input, action, pose and bone checks. The latest launch timing, side travel and equipment alignment still need visual confirmation.

**Next report.** Compare both variants to the left and right, then forward and back. Watch the grip and stowed shield. Hold movement through landing and tap attack mid-dodge. Record the stop reason, actual/planned metres, controller guard count, Native ticks and leg writes. A short planned distance points to the landing check. Falling short of the plan calls for the interruption message. See the [full test procedure](tools/DodgeTest/DESIGN.md#user-test-after-installation).

### How the animation works

1. The [Blender workspace](tools/animation/README.md) uses an original practice rig with foot and grip IK. `dodge.py` builds traveling and in-place studies, `review.py` checks them, and `wide.py` makes the wider duck. Keep portable Blender, scenes and previews local. Save manual edits separately before rebuilding.
2. `export_dodge.py` exports frames 9–27 as 19 samples of 15 tracks in [Agile.pose](tools/DodgeTest/src/Agile.pose). Travel is separate from hip motion. Preview distances and timings describe the studies. [Dodge.cs](tools/DodgeTest/src/Rules/Dodge.cs) sets runtime range and timing.
3. [SubModule.cs](tools/DodgeTest/src/SubModule.cs) starts a Native crouched stride in every direction. Pure left and right steps add the [Blender leg overlay](tools/DodgeTest/src/PlayerPose.cs) at display time. Left mirrors right. Only thighs, calves and feet are written. Native animation handles the torso, hands and equipment. Losing the overlay preserves the planned range.
4. [JumpFilter.cs](tools/DodgeTest/src/JumpFilter.cs) filters mission input. Earlier tests still jumped with that filter alone. The player controller guard also pauses controls on the press and during playback. Keep the guard and cleanup paths together.

Run the offline build from the repository root. It creates the test package under `tools/DodgeTest/build/` without installing it. Follow [AGENTS.md](AGENTS.md) for installation, game access and shared-work rules.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\DodgeTest\build.ps1
```

## Related decisions for other agents

- **Skills and Combat.** The intended agility path combines Athletics, perks and light equipment to unlock distinct dodge and sprint animations. The threshold, equipment calculation and stat-based playback speed remain open. Avoid counting equipment weight twice for soldiers. See [MODULES.md §9](MODULES.md), [Skills §13–14](Skills/DESIGN.md) and the [asset brief](ASSETS.md).
- **Armed grappling.** Daggers use the shared armed grapple moves. Fighters can swing or stab toward the face. Longer weapons are easier to disarm in a grapple. The trigger and scaling remain open.
- **Archery.** [Combat §15](Combat/DESIGN.md) owns spread and visible aim. Damage can read spread through `IAim`. The player's visible aim already includes movement, so adding random spread again would double the effect. Combat 0.5.2 does not publish this yet. Test Combat separately from Dodge Test.

Keep [STATUS.md](STATUS.md) current and leave cross-session findings at the top of [HANDOFFS.md](HANDOFFS.md).
