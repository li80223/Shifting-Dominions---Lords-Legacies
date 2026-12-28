# Asset brief

For agents who make animations, models, icons and sounds. You can work from this page alone: read it, then the rules in `AGENTS.md`. You don't need the code. The manager keeps this page.

Updated 2026-12-25, from the committed code of Combat 0.11.1 and Damage 0.16.0. **On that day the owner asked for these notes so that the assets can be made.** The order in section 2 comes from Combat's agent and the coordinating agent, not from the owner.

**Start here**
1. Read section 1 (rules) and section 3 (how to work).
2. Claim an item in section 8. **Take the hold first: A10.**
3. Block it out roughly, make a preview, and show the owner before you polish.
4. Hand it back as section 9 says.

How to read the numbers:
- **Plain number:** it is in the code or a DESIGN.md today; the source stands beside the table. Most are first tries, marked UNDECIDED there, so keep timing easy to change.
- ***(suggestion)*:** only this page's proposal. No code uses it and the owner hasn't chosen it.
- **not set:** nobody has given a number.

## 1. Rules

1. **Original work only.** Never open, extract, trace or convert the game's own models, animations, textures or sounds. No decompiled code or game data in git.
2. **`_reference/`:** you don't need it. Ask the person you work for before reading anything there.
3. **Ask that person before downloading anything:** Blender, motion capture, sound libraries, fonts, the Bannerlord Modding Kit. Write source and licence into the asset's sheet.
4. **Never start the game, never touch the save `save001`.** Installing our modules is allowed without asking (owner, 2026-12-26): follow `AGENTS.md`, *Installing a module*. The person tests.
5. **For an item on this page, work only in `Assets/`,** one folder per item, for example `Assets/A9-grab/`. The one exception is your own status line in section 8 of this page. Copy the practice rig from `tools/animation/`; don't change it there. Leave other module folders and `tools/` alone. Work on `Combat/` is allowed too (owner, 2026-12-26), as a job of its own: `MODULES.md` §6 says how two agents share it.
6. **Git:** commit by path, for example `git add Assets/A9-grab`, then `git commit -m "Assets A9: what changed" -- Assets/A9-grab`. Then push as `AGENTS.md`, *Working alongside others*, says: after each commit, never forced. If `git remote -v` shows no shared repository, don't add or create one: say so to the person. No branch switch, reset, stash, rebase or amend; other agents work in the same folder.
7. **No personal paths, names or emails in any file.** More people may join, with other folders. Everything here is relative to the project root. The game's folder is read from the environment variable `GameFolder`; `tools/setup.ps1` finds it (`SETUP.md` section 3). Assets don't need it.
8. Commit sources, exports and the sheet. Previews go into `preview/`, which git ignores. Ask the manager before committing a single file above 20 MB.

## 2. Animations: what is needed, most important first

### For every clip

- **Rig:** the practice rig (section 3). Keep the names of its 15 exported tracks. Helper controls may be added.
- **30 frames per second.** Use 60 for moves shorter than 0.4 s. That is allowed by TaleWorlds' guide, but Dodge Test's loader reads only 30.
- **The game moves the man, not the clip.** Keep travel on the `Travel` control, apart from the hips, so that it can be switched off. Otherwise he moves twice.
- **Starts and ends in the same guard pose,** unless the table says otherwise.
- **No sliding feet** while a foot is planted, no blade through a body, no flipped elbows or knees.
- **One master first:** one-handed sword, no shield. When the owner has approved it, add sword and shield, two-handed sword, spear, dagger. The game has its fighting moves for either foot forward, so say whether mirroring works.
- **Every clip can be cut off** by a hit, a fall or death. Avoid poses that only make sense if the clip finishes.
- **Clip names** *(suggestion)*: `ovh_` + the name in the tables, for example `ovh_grab_reach`. For pairs add `_a` for the man who does it and `_b` for the other.

### The order

The first nine are Combat's own list of 2026-12-25. Every number may change after the owner's next test. **"May change most"** marks the likeliest: keep those rough for longer.

| | Clip | Item | Length | Details |
|---|---|---|---|---|
| **1** | **Hold,** both men | A10 | Loop, up to 4 s | Grapples |
| **2** | **Grab with a lunge.** *May change most* | A9 | 0.30 to 0.45 s; a miss 0.6 s | Grapples |
| **3** | **Step with a swing,** legs only. *May change most* | A21 | 0.25 s | Steps |
| **4** | **Combat walk,** eight directions | A22 | Loop | Combat walk |
| **5** | **Strike, stab and punch in a hold,** and the other man's reaction | A15, A16 | 0.35 s or more | Grapples |
| **6** | **Throw,** both men, and a failed throw | A12 | 0.40 s | Grapples |
| **7** | **Push off,** both men | A11, A14 | 0.8 s, then the pushed man staggers | Grapples |
| **8** | Quick step. **DO NOT START** | A1 | 0.25 s, in question | Steps |
| **9** | **Guard breaking.** *May change most* | A6 | about 0.8 s | Guards |
| 10 | A guard that changes sides | A23, A5, A25 | 0.26 s with a sword | Guards |
| 11 | Knocked down, staying down | A18, A19 | 2 to 20 s | On the ground |
| 12 | Limp or crawl. **NOT DECIDED, don't make** | A20, A24 | not set | On the ground |

### Grapples, two men (1, 2, 5, 6, 7)

**Why first:** the game has no movement for grabbing, holding or throwing. Combat shows two men standing close in their usual stance, no hands on each other. That stand-in is a quick trial **picked by an agent, not by the owner**.

**Rules for pairs**
- Animate both men in one scene. Export two clips with the **same length, the same start frame and the same origin**.
- **Origin** *(suggestion)*: on the ground, halfway between them. Man A stands on +Y and faces −Y (as the rig does); man B stands on −Y and faces +Y.
- **Distance, middle to middle: 1.15 to 1.25 m in a hold.** Animate at 1.20 m *(suggestion)*. The engine never let enemies closer than 1.11 m, so a clinch chest to chest can't be shown. (An older version of this page said 0.5 m. That was wrong.)
- **What the arms can reach:** a straight arm of the practice rig is 0.59 m from shoulder to grip (worked out from `tools/animation/dodge.py`). At 1.20 m that means gripping forearms, upper arms or collar with a forward lean, not wrapping around the body.
- **Either man can strike, throw or push off,** not only the one who took hold. Make the hold pose symmetrical enough that A and B can swap.
- **Both keep their weapon** in hand. The free hand does the holding. With a two-handed weapon one hand leaves the shaft.

| Item, clip | Who, and what it shows | Start → end | Length and key moment | Travel and distance | Loop / cut off |
|---|---|---|---|---|---|
| **A10 `hold`** | Both strain against each other | Hold pose → the same | Loop of 2.0 s *(suggestion)*. A hold lasts **4 s at most** | None of its own, but it must still look right while both shuffle forwards or back at 1 to 1.5 m/s. 1.15 to 1.25 m | **Loop** / yes, at any time |
| **A9 `grab_reach`** *May change most* | One man. He reaches out to seize | Guard → arms out, hands closing | **0.30 s, plus 0.15 s for each metre of lunge: 0.45 s at most.** Hands close on the last frame | Up to 1.0 m forward, from at most 2.2 m; ends 1.2 m from him. Soldiers don't lunge: from 1.5 m, no travel | No / yes, by any hit |
| **A9 `grab_miss`** | One man. The hands close on nothing | Hands closing → guard | **0.6 s** off balance and open | None | No / yes |
| **A9 `grab_seized`** | Both. The grip lands and B is jolted | A: hands closing, B: guard → hold pose | 0.25 s *(suggestion)*. B may slip out during the first 0.25 s, 0.45 s at skill 300. Hands on at 0 s | None. 1.2 m, up to 1.5 m at the start | No / yes, into A13 |
| **A15, A16 `hold_strike`** | One strikes, the other is hit and reacts. A short stab, a cramped swing (from left, right and above) and a punch, to the face | Hold pose → hold pose | **0.35 s or more, lands at 60% of the length.** See the list below | None. As the hold | Repeats / yes |
| **A15 `hold_parry`** | The other turns the blow aside | Hold pose → hold pose | He clicks at most 0.10 s before it lands, 0.15 s at skill 300 | None | No / yes |
| **A12 `throw`** | One throws the other down | Hold pose → A: guard, B: losing his feet | **0.40 s. He is let go at the end.** Success is only known at that moment | None. As the hold. Then the game's own fall takes over, and he stays down for 2 s | No / yes |
| **A12 `throw_fail`** | The try fails and the grip breaks | End of the throw → guard | **0.6 s** in which the thrower is open; the other is free at once | About a step apart *(suggestion)* | No / yes |
| **A11 `break`** | They come apart, and one or both stagger back | Hold pose → guard | Follows **0.8 s** of pushing (A14). The stagger itself: not set, 0.5 s *(suggestion)* | One step back for whoever staggers: **after a push off only the pushed man, when the hold's time runs out both.** So make each man's clip usable alone | No / yes |
| A13 `counter` | B wrenches free as the hands close. A staggers | Seized → guard | 0.4 s *(suggestion)* | A one step back | No / yes |
| A14 `hold_push` | One drives the other back, or drags him along | Hold pose → the same | Loop length not set. After **0.8 s** of pushing he breaks free (A11) | **1 m/s against a man who does nothing, 1.5 m/s at most.** Both move together | **Loop** / yes |
| A17 `disarm` | The parry that breaks the hold wrenches the weapon away | Hold pose → guard, empty hand | 0.5 s *(suggestion)*. Mark when the hand opens | As A11 | No / yes |

**Length of one strike in a hold** (at normal strength; an exhausted man takes up to 30% longer):

| Weapon | Whole blow | Lands after |
|---|---|---|
| Dagger, stab | 0.35 s | 0.21 s |
| Bare hands, punch | 0.45 s | 0.27 s |
| Sword, stab | 0.54 s | 0.32 s |
| Great axe, swing | 0.84 s | 0.50 s |
| Spear, stab | 0.84 s | 0.50 s |

- **Today's stand-in:** the usual stance, facing each other. A strike asks the engine for an ordinary stab or swing. Breaking free uses the game's stagger steps, a throw the game's own fall for about 2 s.
- **Good when:** the hands stay on the same spot of the other man for the whole hold; the loop has no jump; both clips have the same number of frames; you can tell from the side view who is winning; and a throw that fails uses the same first 0.40 s as one that works.
- **Check too:** two bodies of different height, and thick armour.
- **From:** `Combat/src/Rules/Tuning.cs` (Grappling), `Combat/src/Rules/Grapple.cs`, `Combat/src/Grappling.cs`, `Combat/DESIGN.md` section 14.

### Steps (3, 8)

| Item, clip | What it shows | Start → end | Length and key moment | Travel | Loop / cut off |
|---|---|---|---|---|---|
| **A21 `stepin`** *May change most* | **Legs only.** A step that carries a swing or stab into reach; the arms belong to the game's own attack | Any fighting stance → the same | **0.25 s,** over 0.05 s before the blow is let go (since Combat 0.11.1; before, it began with the blow). His arms are drawn back meanwhile | **0.1 to 1.0 m forward.** Ends 1.36 m from him with a 0.9 m sword, 2.3 m with a 2 m spear, never under 1.2 m | No / yes |
| **A1 `step_`** + eight directions. **DO NOT START** | A quick step out of the guard, shoulders nearly level, ready to strike | Guard → guard | **0.25 s** in Combat. Landing at the end | **2 m** sideways and back, **1.2 m** towards the enemy; stops 1.2 m from him. Never under 0.5 m | No / yes |
| **A2 `dodge_left`, `_right`, `_back`, `_forward`** | The agile man's version: ducks under a blow, goes wider, comes up into a strike. The one to the right exists (`Wide.blend`) | Guard → low, ready to strike | Study: 0.60 s. Dodge Test plays it in **0.80 s**, 53% of the way by 0.20 s and 92% by 0.40 s | **3.2 m** in Dodge Test, the owner's choice there | No / yes |

- **Two sets of numbers for the ordinary step.** Combat uses 2 m in 0.25 s. In Dodge Test the owner chose 1.6 m for the ordinary step and 3.2 m for the agile one, both in 0.80 s. Which one Combat should use is open (section 11). **Don't start A1, and don't add directions to A2, until the owner has chosen.**
- **How the body travels:** in Combat, quick at first. Halfway through the time he has covered 62.5% of the way.
- **Today's stand-in:** none in Combat. He is moved and his feet stand still. Dodge Test plays the game's crouched strides, with our Blender legs over them for pure side steps.
- **Good when:** it reads as a step and not as sliding, also at half the distance. A21 must fit under any swing or stab without twisting the hips away from the blow.
- **Variants:** either foot forward; for A1 and A2 also a shield and a two-handed weapon. A21 has no arms, so it needs none.
- **From:** `Combat/src/Rules/Tuning.cs` (Quick step, The step with a blow), `Combat/src/Rules/Step.cs`, `Combat/src/Rules/StepIn.cs`, `Combat/DESIGN.md` sections 9 and 13, `tools/DodgeTest/src/Rules/Dodge.cs`, `tools/DodgeTest/DESIGN.md`.

### Combat walk (4)

| Item, clip | What it shows | Start → end | Length | Travel | Loop / cut off |
|---|---|---|---|---|---|
| **A22 `guardwalk_`** + eight directions: forward, back, left, right and the four between | Careful steps with the guard up and the eyes on one enemy. Feet don't cross when going sideways | A pose of the cycle → the same | 0.75 s for one cycle for the player *(suggestion, see below)* | **60% of his full pace ahead, 50% sideways, 45% back.** First reading in m/s: see below | **Loop** / yes, into any attack or step |

- **When it plays:** the player is locked on and within 5 m of that enemy, on foot, with a melee weapon. The owner asked for the three paces (walk, run, sprint); the shares are ours.
- **Speeds, a first reading** by Combat's report, from the owner's duel with Combat 0.15.1: one battle, one enemy. Keep the clips easy to retime.

  | Who | Forward | Back | Sideways | Sprint |
  |---|---|---|---|---|
  | The player, in the stance | 2.4 m/s | 2.0 m/s | not measured | not measured |
  | Soldiers, at a combat walk | about 1.5 m/s | not measured | not measured | 2.9 m/s |

- **Write down the metres covered in one cycle,** so that we can match feet to speed. The earlier suggestion, 1.5 m in 1.0 s, fits the soldiers but is too slow for the player. *(Suggestion)* for the player: one cycle in **0.75 s**, covering **1.8 m forward** and **1.5 m back**, which gives his two speeds in one rhythm.
- **Today's stand-in:** the game's own walking and running, slowed by a speed limit.
- **Good when:** feet stay planted at the speed in your sheet, the guard hardly bobs, and it can stop on any step. Keep all eight in the same rhythm, so that one can turn into the next. Make the four straight ones first.
- **From:** `Combat/src/Rules/Choices.cs` (GuardedWithin, GuardedForward, GuardedSideways, GuardedBack), `Combat/src/Rules/GuardedPace.cs`, `Combat/DESIGN.md` section 11.

### Guards (9, 10)

There are three sides: **left, right and up**. The lock-on guard starts above. Until the weapon arrives it stops nothing, so the player has to see it travel.

| Item, clip | What it shows | Start → end | Length and key moment | Loop / cut off |
|---|---|---|---|---|
| **A6 `guard_broken`,** from left, right and above. *May change most* | The weapon is knocked aside and he stands open. One-handed, two-handed, and with a shield | Held guard → guard | **About 0.8 s** open. New in Combat 0.11.0, not installed on 2026-12-25 | No / yes |
| **A23 `guard_left_right`, `_right_left`, `_up_left`, `_up_right`, `_left_up`, `_right_up`** | The weapon moves from one held guard to another. Arms and chest; the feet stay free | Held guard → held guard | **Sword 0.26 s.** Others below. A timed parry works from halfway on | No / only by a hit |
| **A5 `guard_sweep`, left and right** | The same crossing, but it brushes a stab aside | As A23 | As A23. **Meets the stab in the middle, at half time** | No / only by a hit |
| A25 `parried` | His own blow was parried and he stands open | End of a swing → guard | **0.7 s** open | No / yes |

Seconds from one side to another at skill 150: two daggers 0.11, dagger 0.14, longsword 0.22, sword 0.26, spear 0.27, axe 0.32, great axe 0.34, shield 0.40. The game's guard is played at 0.6 to 1.4 times its speed to fit, so one master at 0.26 s has to survive that.

- **Today's stand-in:** the game's own guard, let go for a moment and raised on the new side, at that changed speed. For A6 and A25 nothing special is shown.
- **Good when:** you can tell in one still from the middle of the move where the weapon is going, and the blade doesn't pass through the head.
- **From:** `Combat/DESIGN.md` sections 2, 4 and 5; `Combat/src/Rules/Tuning.cs` (Moving the guard); `Combat/src/Rules/Choices.cs` (BrokenOpens, ParriedOpens).

### On the ground: knocked down and staying down (11)

**Block out only for now.** Damage already puts men in these states, but new movements for them were the manager's idea. Show the owner a rough version first.

| Item, clip | What it shows | Start → end | How long the state lasts | Loop / cut off |
|---|---|---|---|---|
| **A18 `down_back`, `down_front`** | Lying dazed, small movements | Lying → the same | **Blow to the head: 4 to 9 s. Knocked down by a horse or kick: 2.5 s. Combat's throw or push: 2 s.** Loop of 2.0 s *(suggestion)* | **Loop** / yes: a further hit can knock him out, after a throw or push only one to the head |
| **A18 `down_getup`** | Gets up slowly and unsteadily | Lying → guard | Length not set; 1.2 s *(suggestion)* | No / yes |
| **A19 `disabled`** | On his knees, holding his body | Kneeling → the same | **20 s** after a crushing blow to chest or belly. Loop of 3.0 s *(suggestion)* | **Loop** / yes |
| A19 `disabled_getup` | Gets up weakly; he has 40% of his strength left | Kneeling → guard | Length not set; 1.5 s *(suggestion)* | No / yes |

- **"Dazed on his feet"** isn't a state in the code. A man is up, knocked down, disabled or unconscious. So there is no clip to make for it.
- **Travel:** none. He stays where he fell, so the first pose has to fit the end of the game's own falls. We haven't measured those poses.
- **Today's stand-in:** the game's own fall, which includes getting up, slowed almost to a stop while he lies there. Whether that holds was still listed as a risk in Damage's notes.
- **Good when:** lying and disabled can be told apart from 10 m away *(suggestion)*, and neither looks dead.
- **From:** `Damage/src/Rules/Tuning.cs` (Injuries), `Damage/DESIGN.md` sections 4 and 9, `Combat/src/Rules/Tuning.cs` (ThrowDownTime, PushDownTime).

### Limping and crawling (12). NOT DECIDED, don't make yet

| Item | What | Numbers |
|---|---|---|
| A20 `limp` | Walking and running with a bad left or right leg, loop | not set. Damage slows a man with a badly wounded leg to 70% of his speed today |
| A24 `crawl` | A badly hurt man drags himself along, loop | not set |

Both depend on the idea that health is a set of states instead of a number. That is **only a proposal**. The owner has to say yes first. Source of the 70%: `Damage/DESIGN.md` section 4.

### Other animations the modules ask for

| Item | What | Numbers | When |
|---|---|---|---|
| A3 Ordinary sprint | Start, running cycle, stop. Upright, weapon carried safely | 1.3 times the normal run. Write down the metres of one cycle | Open |
| A4 Agile sprint | Low start, forward-leaning cycle, exit into a dodge and into a strike. Must look clearly different from A3 | As A3 | Open |
| A7 Missed attack | He overreaches and gathers himself. After a swing from each side, one from above, and a stab | 0.14 s (dagger) to 0.45 s (spear), `Combat/DESIGN.md` section 13 | After the guards |
| A8 Shoulder charge | A sprinter drives his shoulder into a man; and one where he bounces off and stumbles | Contact when 1.25 m apart, middle to middle. Length not set | After the guards |

A2 and A4 belong to light, agile fighters, A1 and A3 to everyone else (`MODULES.md` section 9). Show each pair side by side. **Not needed yet:** archery.

## 3. How to work

| | |
|---|---|
| **Skeleton** | Our own practice rig, built by `tools/animation/dodge.py`. **It isn't the game's skeleton.** The game's is called `human_skeleton` and is packed in its files; we have no copy and haven't unpacked it |
| **Tracks** | Hips, Chest, Head, then for `.L` and `.R` Thigh, Shin, Foot, Arm, Forearm, Grip. No fingers, toes, neck or collarbones |
| **Controls** | `Travel` moves the body over the floor. `Foot` and `Grip` are targets that the legs and arms follow |
| **Blender** | 4.5.17 LTS, portable, in `tools/animation/local/`. Git ignores that folder, so another PC doesn't have it: **downloading it needs that person's yes** |
| **Scenes** | `tools/animation/build/Dodge.blend` (both men, travelling), `Dodge-in-place.blend`, `Wide.blend` (the agile dodge). Also ignored by git; `tools/animation/README.md` says how to rebuild them |
| **Units and axes** | Metres. Z is up. The man faces −Y, his left is +X. Legs 0.90 m |
| **Frame rate** | 30, or 60 for moves under 0.4 s |
| **Movement** | Keep both: a travelling version for checking the feet, and one with `Travel` muted |

**Steps**
1. Copy the scene you need into your own folder under a new name, for example `Assets/A9-grab/grab.blend`. For a pair, put two copies of one rig into the scene.
2. Block out the main poses. Put a timeline marker on every key moment.
3. Render a front and a side view into `preview/`, and show the owner.
4. After their yes, polish and export.

**Don't run `dodge.py`, `wide.py` or `export_dodge.py` in place.** The first two overwrite the scenes in `tools/animation/build/`, and the third overwrites the clip inside Dodge Test. If the scenes are missing, ask the manager to rebuild them.

**What to deliver**

| For | Files, all in `Assets/<item>/` |
|---|---|
| Animation | `.blend` source with live controls, animation-only `.fbx` with baked keys (one file for each man), front and side `.mp4` in `preview/`, `sheet.md` |
| Model | `.blend` source, `.fbx`, textures as `.png`, one still from each side in `preview/`, `sheet.md` |
| Icon or interface part | Editable source, `.png` with transparency at every size asked for, `sheet.md` |
| Sound | `.wav` master, `.ogg` for the game, each variation as its own file, `sheet.md` |

**From TaleWorlds' public guides** ([animations](https://moddocs.bannerlord.com/asset-management/asset-types/animations/), [asset types](https://moddocs.bannerlord.com/asset-management/asset-types/), [sprites](https://moddocs.bannerlord.com/asset-management/generating_and_loading_ui_sprite_sheets/), [sounds](https://moddocs.bannerlord.com/audio-modding/adding-custom-sounds/), the last marked outdated there):
- Animation: FBX, Z is up, 30 frames per second is best, 60 is allowed, at most 64 bones.
- Models: one material for each mesh. Simpler versions for distance are named `name.lod1`, `name.lod2`.
- Sound: `.ogg` or `.wav`.
- The pages we read don't give scale, pivot, polygon limits or texture packing. Where this brief gives such a number, it is ours.

## 4. How a clip gets into the game

**There are two ways. Neither is ready for new clips.**

| Way | State |
|---|---|
| **A. Poses written onto the skeleton while the game runs** (Dodge Test). Needs no Modding Kit | Works in code for one clip: legs only, the player only, side steps only |
| **B. Packed clips,** made with the Modding Kit | **Unproven from start to end.** The kit is installed on the owner's PC since 2026-12-26; on another PC, downloading it needs that person's yes. We also lack a copy of the game's skeleton to fit clips to |

**Way A, step by step**, as Dodge Test 0.3.9 does it:
1. `export_dodge.py` opens `Wide.blend` and reads the man `02 | Duck dodge`, frames 9 to 27: 19 samples.
2. For each sample it writes the hips' offset, the travel, and for each of the 15 tracks a rotation measured from the first sample, plus the direction of each limb. It turns the axes to right, forward, up.
3. The result is a text file, `tools/DodgeTest/src/Agile.pose`. Its first line is `DODGE2 30 19` and the track names.
4. The build puts that file inside the module's library. The game reads no loose file.
5. `src/Rules/Pose.cs` loads it. **It refuses anything but 19 samples, 30 frames per second, these 15 tracks and a travel of exactly 2 m that never goes back.**
6. `src/PlayerPose.cs` finds the matching bones on the living skeleton. For a step to the left it mirrors the clip.
7. Just before each picture is drawn it writes six bones: both thighs, calves and feet. Torso, arms, hands and gear stay with the game's own crouched stride underneath.
8. Travel is done apart from that, by moving the man.

| | |
|---|---|
| **Seen in the game by the owner** | A dodge that travels forward and back (0.3.7). Those directions play the game's own strides, not our clip |
| **Seen, with a fault** | In versions up to 0.3.7 the whole body was posed, and **weapons and stowed gear came away from the body**. That is why 0.3.8 writes legs only |
| **Not yet confirmed** | Our legs over the game's stride, gear staying in place, and the full side distance (0.3.8, 0.3.9) |
| **Never tried** | Posing arms with a weapon and gear in place; soldiers; two men at once; loops; clips of another length; blending into an attack; whether hits follow the new pose |

**What that means for you**
- **Leg-only clips (A21, the legs of A1 and A22) are closest to working.** Grapples and guards need arms, so they wait for a solution to the gear fault, or for way B.
- Deliver a clip at its right length. **Don't squeeze it to 19 samples or 2 m.** Widening the loader is a job for the agents who own the code.
- The transfer from the practice rig to the game's body is their job too. A finished clip on the practice rig is worth having either way.

## 5. Models

| Item | What | Measures | When |
|---|---|---|---|
| **M1 Off-hand dagger** | One complete dagger as a single model, plain and worn by use, fitting any culture. For two-dagger fighters. The game builds its own daggers from parts, so it has no single model for this | 0.45 to 0.52 m, 0.45 to 0.60 kg. Real size in metres. Zero point in the middle of the grip, blade upward, and say so in the sheet | Can start now. Putting it into the game needs the kit |
| M2 Finer off-hand daggers | A better and a noble version of M1 | As M1 | After M1 works |
| M3 Broken weapons | Short stump in the hand and the piece that falls: sword, axe, mace, spear, dagger, bow | Match common sizes: sword 1.0 m, axe 0.7 m, spear 1.7 to 2.0 m | Later. Gear's rules for breaking aren't built, and the owner hasn't asked for a visible stump |

Our own limits for M1: up to 3,000 triangles close up, then about 1,500 and 500; one 1024 × 1024 texture set with colour, normal and shine (metal and roughness kept as separate source files, because the game's packing isn't confirmed); a simple box or capsule for collision.

## 6. Interface

The game's style is worn metal, parchment and muted gold. Every icon has to be readable at its smallest size, in one glance and without relying on colour alone.

| Item | What | Sizes | When |
|---|---|---|---|
| **U1 Skill icons** | **Blades, Blunt, Spears.** Blunt matters most: it covers maces, hammers and all axes. Blades covers swords and daggers of any length, Spears all pole weapons | 128, 76 and 46 px, square, like the game's | Now. How to swap them in isn't settled yet |
| U2 Branch emblems | Athletics: **Strength, Agility**. Riding: **Shock** (lance, charge), **Scout** (bow, light horse) | 47 px, and 128 px for later | Now, after U1 |
| **U3 Stamina and breath bars** | Two bars, one above the other. Each needs a frame and a fill; breath also needs a second fill for "exhausted" and a marking for the part that can't come back. Today they are plain rectangles | Frame 264 × 14, fill 260 × 10 (`Combat/GUI/Prefabs/OverhaulCombatBreath.xml`). The fill is stretched, so no pattern that suffers from it | Now |
| U4 Arrow dot | A small mark showing where the arrow points: still settling, steady, tiring | 16 and 24 px, light with a dark rim | After the owner's choice on archery |
| U5 Wound signs | Knocked down, disabled, bleeding, weak arm, weak leg, internal injury | 46 px | Manager's idea. Wait for the owner's yes |
| U6 Condition signs | Small corner signs for a weapon: worn, damaged, broken | 24 px | Manager's idea. Wait for Gear |

Deliver each part as its own `.png`. We build the sprite sheet.

## 7. Sounds

The game has plenty of blows, blocks, grunts, screams and footsteps. These are missing:

| Item | What | Pieces | Longest | When |
|---|---|---|---|---|
| **S1 Heavy breathing** | A fighter out of breath. The game has no human breathing at all | Man and woman, each: working hard, exhausted, catching breath again. 3 variations of each, single breaths rather than a long loop | 4 s | Now |
| **S2 Breaking weapon** | Steel snapping, a wooden shaft cracking | 3 of each | 4 s | Later, with Gear |
| S3 Sweep | A blade sliding along another and pushing it away | 4 | 4 s | With A5 |
| S4 Dodge | Quick scuff of boots and cloth, without a voice | 4 light, 4 in armour | 1 s | With A2 |
| S5 Dazed | Muffled ringing after a blow to the head, for the player only | 1 | 4 s | Manager's idea. Wait for the owner's yes |

Record dry, without echo or music. Sounds that come from a place in the world: one channel. S5: two. 48 kHz masters. The one-channel rule and the rate are ours; the guides don't say.

## 8. Status

Claim an item by writing your name for yourself (no real names) and the date here, and commit that line at once. One item, one agent. **An item is done** when the owner has approved its preview. "In the game" is a separate step that only the owner can confirm.

| Item | Status |
|---|---|
| **A10** Hold | Codex Assets, 2026-12-25. [Revised hold](Assets/A10-hold/sheet.md) exported with defensive steps and offensive wrist pressure. Owner approved the revised preview. Full-body loading pending |
| **A9** Grab with a lunge, miss, seized | Codex Assets, 2026-12-25. [Rough entry and miss](Assets/A9-grab/sheet.md) ready for review. Timing provisional |
| **A21** Step with a swing, legs only | Second agent, 2026-12-27. [Rough 1.0 m and 0.4 m steps](Assets/A21-stepin/sheet.md) ready for owner review before export |
| **A22** Combat walk | Second agent, 2026-12-27. [Eight-direction loops](Assets/A22-guardwalk/sheet.md) ready for owner review before export |
| A15, A16 Strikes in a hold | Codex Assets / second agent, 2026-12-28. [A15/A16 Tier 1 & Tier 2 strikes](Assets/A15-A16-strikes/sheet.md) reworked with Ringen momentum; [A16 short-blade & armour-gap stabs](Assets/A16-gap-stabs/sheet.md) (chest, belly, throat, armpit, waist, alternating) ready for owner review |
| A12 Throw, failed throw | Second agent, 2026-12-27. [Paired 0.40 s throw and 0.60 s fail recovery](Assets/A12-throw/sheet.md) ready for owner review before export |
| A11, A14 Push off, push and pull | Second agent, 2026-12-27. [A11 0.80 s push off](Assets/A11-pushoff/sheet.md) (each clip works alone) ready for owner review before export; A14 loop still open |
| **A1** Quick step | **DO NOT START.** Waits for the owner's choice. A study to the right exists in `tools/animation/` |
| A2 Agile dodge | **DO NOT START** more directions. The one to the right, by the manager, is in the owner's test |
| A6 Broken guard | Open after those. Keep it rough, may change most |
| A23, A5, A25 Guard changes, sweep, parried | Open after A6 |
| A13, A17 Counter, disarm | After the other grapples |
| A18, A19 Down, disabled | Rough version only, then ask the owner |
| A20, A24 Limp, crawl | **NOT DECIDED. Don't make** |
| A3, A4 Sprints | Open, after the numbered ones |
| A7, A8 Missed attack, shoulder charge | After the guards |
| M1 | Open |
| M2, M3 | Waits |
| U1, U2, U3 | Open |
| U4, U5, U6 | Waits |
| U7 Grapple HUD | Codex Assets, 2026-12-26. [Gauntlet HUD, 13 sprites and preview](Assets/U7-grapple/sheet.md). Native layout checked offline on v1.5.7. Combat hookup and owner review pending |
| S1 | Open |
| S2 to S5 | Waits |

## 9. Handing back

Put this into `Assets/<item>/sheet.md`, one block for each clip, and commit it with the files. Then add a note at the top of the list in `HANDOFFS.md` that names the item and the commit. **An agent working on Combat does the hooking up,** which may be you (`MODULES.md` §6). Damage's does it for A18 to A20; you don't change its code.

```
Item and clip name:
Files:                    source, export, for pairs the file for A and for B
Length:                   seconds, frames per second, first and last frame
Loop:                     yes / no
Key moments, in seconds:  push-off, landing, contact, hands on, hands off, free to act again
Travel:                   metres and direction from start to end; for a cycle, metres per cycle
Distance between the men: at the start, at contact, at the end; where the origin is
Feet:                     from when to when each foot stands still
Weapon and stance:        which weapon and shield, which foot forward, can it be mirrored
Checked:                  what, and how
Not checked, known faults:
Made with:                tool and version
Source and licence:       of anything you didn't make yourself, else "original"
```

## 10. Please don't make

- **Falls, staggers, ordinary blocks, bashes, kicks, crouching, drawing and reloading:** the game has them and we use them.
- **Grabbing and dragging sounds:** the game has them for four kinds of armour.
- **Blood, dust, wood splinters, breaking shields:** the game has these effects.
- **Ordinary weapons, armour and troops:** the new weapon tiers use the game's own items, and the first unit trees use the game's own troops.
- **Pictures for story events, the workshop screen and the map:** those features aren't designed far enough. They will be added here.

## 11. Open questions

| Question | Who answers |
|---|---|
| Ordinary quick step: Combat's 2 m in 0.25 s, or Dodge Test's 1.6 m (3.2 m for the agile) in 0.80 s? A1 and A2 wait for this | The owner, with Combat |
| Is a hold at 1.2 m with a grip on the arms good enough, or should bodies come closer? The engine kept enemies 1.11 m apart in every logged hit | The owner; Combat knows whether closer is possible |
| Can arms be posed while the weapon stays in the hand (way A)? | Whoever takes on Dodge Test's loader, then a test by the owner |
| How fast is the combat walk sideways, and do the first speeds in section 2 hold in more battles? | Combat, from its battle log |
| How long may getting up take, and does it count inside the 4 to 9 s? In what pose do the game's falls end? | Damage |
| New movements for lying and disabled men: wanted? | The owner |
| Health as states, with limping and crawling | The owner. Only a proposal |
