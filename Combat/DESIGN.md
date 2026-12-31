# Combat: design

Module `OverhaulCombat`, folder `Combat/`. Status 2026-12-27, version 0.16.6: the displays draw themselves on the battle screen (section 6); 0.16.5: soldiers and player under the same rules for a swing, a deadzone for its side, a block in time gives the initiative, faster swings, skill in start and recovery (section 13); one small display on foot and getting up early (section 6), a swing goes by itself (section 13), no standing guard with a weapon, short timed blocks and close quarters (section 2); attack or block gets a man on foot ready and locks on (section 2), the new grappling as a test of its own on F11 (section 14), everything else on from the start of a battle, costly swings and rules against spamming (section 6), base combat-ready and shooting stance (`Q`), 35 m lock-on (42 m break into untargeted stance), melee and ranged stance gating with reduced movement speed and Left Shift sprint override, manual three-side blocking, stabs and guard speed (section 5), committed attacks (section 13), live ranged camera sway, ranged breath/stamina and `IAim` integration with `Damage` (section 15), and grappling (section 14). Section 16 lists open tuning options.

How sure each statement is:
- **Code**: read in the decompiled game code.
- **Data**: read from the game's XML or from method signatures.
- **Precedent**: War Sails does it, seen in its approved source.
- **Guess**: inferred from a name. Only the game can prove it.

`TaleWorlds.MountAndBlade` and `TaleWorlds.Core` have been read. Two things stay out of sight: the engine's native part, which plays swings and moves bodies, and `TaleWorlds.MountAndBlade.View`, which holds the player's controller (not decompiled).

## 1. Can it be done?

| Feature | How | What the engine prevents | If that fails | Only the game can prove |
|---|---|---|---|---|
| **Lock-on** | The game already has one: `MissionMainAgentController.LockedAgent`, a "lock target" key (middle mouse) and a marker view (Data). We choose the target and hand it over. | Its own choice of target and its option switch are private, so we set them by name. | Turn the player with `CustomLookDir`, or set `LookDirection` and the camera's bearing ourselves. | Whether the game keeps the target we set, and how the camera feels. The prototype has all three ways on a test key. |
| **Release and switch** | Our own key: tap or hold. | Nothing | - | Feel |
| **Always guarding** | While locked, the controller is shown a held defend key, so the game raises the guard itself. | A guard and an attack can't be up together (Guess). The guard must drop for each swing. | Set the defend flags ourselves; they go straight to the engine (Code). The prototype does this when the first way gives nothing. | How fast the guard returns. Whether it slows walking: there is a combat speed factor of 0.74-0.84 (Code), but what switches it on is native. |
| **Guard direction** | The game has an automatic direction option and an `AutoBlockModel`. It answers with the attack of the most threatening enemy (Code). While locked, we switch the option on for as long as the controller runs, and answer with the locked enemy's attack. | It weighs **every** enemy, not the locked one (Code), so both its versions are patched (custom battle and campaign). Weapon guards cover one of four sides. Shields cover the front. | If the game never asks the model, we set the guard's side ourselves, mirrored: his left is my right. | **Proven** in the first test (2026-12-25): it asks, and the mirroring is right. But the engine takes a side only when the guard is **raised**; one that is held stays where it is. So we let go of it for 0.03 s and raise it again, longer if it still keeps the old side. How long the engine needs is open; the test log says when 0.03 s was too short. |
| **Moving a guard takes time** | The engine changes sides when it likes. We watch every soldier's guard mode, count the time his weapon needs, and until then the guard stops nothing. The guard animation gets the same pace through Damage's handling stat. | How long the engine's own change takes is native, and it already depends on the weapon's handling (Guess). | Our time only; the picture then runs ahead of what counts. | Whether the two look alike. The test log has the time of both. |
| **Stabs pass a held guard** | The engine stops a stab with the guard of the same side, "down" for most (Code: its own helper answers that way). We let it pass, unless the guard was swept across in time. So a sweep goes **through** the "down" guard, where the engine can stop the stab. | A stab the engine doesn't stop never reaches our rule. | Ask Damage to cancel a hit that we call parried. | Whether the engine sees the guard on its way. If a sweep is in time and the stab still lands, a message says so. |
| **Attacks can't be turned once let go** | `Agent.IsLookDirectionLocked`, for player and soldiers alike. We also put the look back each tick when it drifts, and hold back guard, attack and sideways steps: the player's through his controls, a soldier's through `AgentComponent.OnAIInputSet`. | Nothing in the code read so far uses the lock or switches on the callback (Code), so both are unproven. The swing's own length is native. | Without the callback, soldiers still can't turn, but may guard too soon. If the lock does nothing, our own correction remains and may jitter. | How far look and body turn after the release: the log gives both in degrees. Whether the engine asks the callback: the log says so. |
| **Timed parry** | The engine knows a fresh block: stage `DefendParry`, and `attackIsParried` in the hit result (Data). We also time the click ourselves, so our window decides. | The engine's own window can't be changed from C#. | Our window only. | How the two windows line up. The test log prints both. |
| **Weapon can't block that one** | `MissionCombatMechanicsHelper.GetDefendCollisionResults` settles **every** blocked hit, for all soldiers. It sets `crushedThrough` last, after asking Damage's model, so a patch has the final word (Code). After a crush the swing keeps 30% of its force, and later contacts are marked "crushed before" (Code), so the engine seems built to let it hit again. | The blade still visibly meets the guard first. 30% is set by a method of Damage's model, so Damage must raise it. A plain block cancels all harm (Code). | Leave it blocked, and have Damage deal the harm through `IHitDefence`. | That the engine lets **any** weapon through. Normally only weapons marked for it do this, from above. |
| **Three swings** | Rewrite the attack flags after the controller ran: "down" becomes "top". The flags go straight to the engine (Code). | Swings themselves are native. | None in C#: nothing in the library calls `Agent.PlayerAttackDirection` (Code), so patching it is unlikely to help. | That changed flags take effect in the same frame. |
| **Stab on wheel up** | Hold the "down" attack briefly, then let go. In every armed usage set that has a "down" attack, it is a thrust (Data). | 77 of the 241 melee weapons in `weapons.xml` have no thrust (Data). | A bash for those: the guard goes up, then we ask for the game's kick, which becomes a bash behind a guard. All their usage sets have a bash, except couched, braced and thrown ones and the reversed dagger (Data). | The shortest hold that gives a full stab. That the kick becomes a bash. |
| **Sprint** | `MaxSpeedMultiplier` for each soldier, applied with `UpdateCustomDrivenProperties`. | The stat model rewrites it at every weapon change and formation change (Code), so sprint must live **in** that model, which is Damage's. In custom battles it never goes above 0.91 before terrain and banners (Code); the campaign has its own version, not read. `SetMaximumSpeedLimit` is only ever used to slow down (Code), and is reset constantly for soldiers in formation. There is no sprint animation. | Lower normal running a little, so that sprinting stays within 0.91. | How far the running animation can speed up before it looks wrong. |
| **Push** | Find enemies in the way, then play a stagger. War Sails staggers crews this way on ship collisions with `SetActionChannel` and `act_stagger_*` (Precedent). | Bodies already stop each other in native code. | - | Whether staggers look right at arm's length. |
| **Knock-down** | Damage makes him fall, through the contract `IKnockDowns`. It never counts as a hit. | A blow with **no** damage stops before it reaches the engine (Code), so Damage hands the fall over at the engine's last step. | Without Damage, or when he can't fall now, he staggers. | Whether he falls, which way, and how he gets up. |
| **Quick step** | Two ways, to try both. *Pushed:* `Agent.AddAcceleration` each tick. *Placed:* `Agent.TeleportToPosition`, a few centimetres each tick. The engine itself says how far the way is free (`FindLongestDirectMoveToPosition`). | The game uses the push only to press drowning soldiers **down**, and leaves the player out (Code). So there is no example of it working on a player or along the ground. No dodge or dash animation for people: the `dash` actions are for horses and camels (Data). | The sideways and backward jump actions exist (Data) and could be played low and fast. | Which way works, and what the feet do. |
| **Double daggers** | - | The game has no second weapon hand: the off hand takes shields, small hand shields and banners (Data). | Make the second dagger an off-hand item of the "hand shield" kind, which has its own guards and bash. | How it looks. Needs a new item, probably with Gear. |

**Riskiest:** the quick step. It has its own switch and is in one file, so it can go without touching anything else. Overpowering a block looks likely: the engine already has everything it needs except, perhaps, permission for ordinary weapons. Lock-on, the three swings and the stab look good on paper.

## 2. Controls

| Input | Not locked | Locked on |
|---|---|---|
| **Q** (or middle mouse), tap | Lock on to the enemy under the dot | Release; or take the enemy under the dot, if the dot has left the locked man |
| **Q**, hold ¼ s | Lock on to the enemy under the dot, else to the best one around | Release and take the next enemy |
| **Left mouse** + mouse left, right or up | Swing left, right or top | The same |
| Left mouse + mouse down | Top | Top |
| **Wheel up** | Stab, or a bash for weapons without a stab | The same |
| **Right mouse**, hold | Guard, on the side used last. Pressed just before a swing lands on that side it is a **timed parry**. Takes back an attack in its wind-up, never one that was let go | The same |
| **Right mouse + move the mouse left, right or up** | Puts the guard on that side. Left or right while he stabs is a **sweep**: the guard goes across and turns the stab aside if it passes in time | The same |
| No button | No guard | No guard |
| **Left Shift**, hold | Sprint | Sprint, which drops the guard |
| **Space** | Jump | Quick step; without a direction, a step back |
| **Left Alt + wheel up** | Change weapon | Change weapon |

### Attack or block gets him ready (the user, 2026-12-26, built in 0.15.1)

"have block or attack engage lock on if you're on foot." The stance stays; on foot it no longer needs Q.

- **On foot, not ready, a weapon for close combat in hand:** attack, block or the wheel takes the stance and locks on to the enemy under the dot, else the best one around, else to nobody.
- **It takes 0.3 s** until he can strike or guard (`Choices.ReadyTakes`, **UNDECIDED**). Q itself takes no time, so getting ready early still pays. A button still down after that goes ahead, and a parry begins only then. A tap only gets him ready.
- **Already ready:** the buttons lock on to nobody. **Middle mouse** now lets go of the lock alone and keeps the stance, or locks on again. Before, it left the stance like Q, and there was no way to fight on without a target.
- **Q and a button in one press:** if Q was down already, that press of Q no longer takes the stance away.
- **No effect** on a horse, in a hold, in a blow or its recovery, or while he is struck. **With a bow, crossbow or throwing weapon** attack still only says "press Q for shooting stance", as before; lock-on never aims a shot.
- Soldiers aren't touched. `Choices.ButtonsReady = false` brings back the older way.
- Rules: `src/Rules/Readying.cs`; tests: `tests/ReadyTests.cs`.

### Conflicts with the game's default keys

| Key | The game uses it for | Decision |
|---|---|---|
| Wheel up | Next main weapon | Taken only with a melee weapon or bare hands. The only other default keys for main weapons are **numpad 1-4**, hence Alt + wheel. |
| Wheel down | Next off-hand item | Unchanged |
| Middle mouse | The game's own lock-on | Does the same as Q |
| Q | Nothing in battle | Free |
| Left Shift | Zoom | Sprint while moving with a melee weapon; zoom otherwise |
| Space | Jump | Step only while locked on |
| E | Kick, and bash while blocking | Unchanged. The guard is always up while locked, so E probably always bashes there: to check. |

### Short blocks and close quarters (built in 0.16.0)

The user, 2026-12-26: "it's still primarily defense. Blocks on by default makes this incredibly difficult to attain", and about our answer "Those close quarters rules sound good." Never run in the game. **All numbers and the details are ours: UNDECIDED** (`Choices.cs`, `Tuning.cs`).

**A weapon no longer holds a guard.** One press of right mouse is one short block to the side the mouse last moved; a movement just after the press turns it once. Holding the button does nothing more. **Parry and block are now one move:** its first part is the parry, the rest only stops the blow. `Choices.WeaponBlock = WeaponGuard.Held` brings the older guard back; the next section describes that one, and what it says about sides, the judging of blows and shields still holds.

| Sword, fresh | |
|---|---|
| Is there after | 0.10 s |
| Parries (the attacker stands open) | the first 0.10 s, 0.16 s at skill 300 |
| Counts in all | 0.35 s, and needs the right side |
| Next block | 0.35 s later, half of that after one that stopped a blow |
| Costs | 6 breath, half back when it stopped a blow that was easy to stop |
| Each one wears the guard | by a quarter: the next is dearer and shorter. "BLOCKS GETTING WEAK" at the bar |
| Mistimed or on the wrong side, and the blow lands | he stands open for 1 s. A block nobody struck at costs only its breath |

- **A blow just before or after it** (0.16.5): the player's block that comes up at most 0.05 s after the contact, or was over at most 0.05 s before, still stops the blow, but is no parry and gives no breath back (`Choices.BlockRoom`, **UNDECIDED**). Soldiers keep their own timing.
- Heavier weapons take longer. Beginning a swing doesn't shorten the wait for the next block.
- **A stab** needs the parry part, to a side. That is the old sweep, as a block.
- **A shield** is still held up as long as he likes, wears and breaks, and only half of his breath comes back meanwhile. No hooking or bashing it aside yet.
- **Close quarters:** full up to 1.2 m from middle to middle, none from 1.4 m on; bodies stop each other at 1.11 m. A sword or longer keeps 35% of its block's time there. A spear is drawn back up to 60% longer and recovers up to 60% later; daggers are up to 45% quicker, a sword's stab up to 22%. **A step with a blow ends outside:** at 90% of the reach (`Choices.StepEndsAt`), 1.54 m with a sword, 0.15 m or more inside sure contact; only a dagger's ends in there. So at sword's distance timing decides, and close range has to be won. **How hard a blow lands up close is Damage's.** Where our own wind-up isn't longer than the engine's, being quicker changes nothing.
- **Soldiers** time single blocks. Being off by 0.16 s is usual for a beginner, 0.05 s at skill 300; tiredness, a worn guard and more attackers make it worse. The engine's own guard is taken away from soldiers with a weapon, except against riders within 12 m. *DefendFirst* now means: begin no blow, face him, block in time.
- **Who counts as an attacker:** a man in mid-swing at him; a man near enough to strike; or one whose `IFocus` says Attack or Threaten and who is within 3 m. Bystanders don't make blocking harder.

Stopped or parried, in the rules alone:

| Skill | A swing | Two attackers | Exhausted | A stab |
|---|---|---|---|---|
| 0 | 38% | 16% | 6% | 16% |
| 100 | 52% | 29% | 16% | 25% |
| 200 | 66% | 45% | 33% | 43% |
| 300 | 83% | 56% | 42% | 75% |

**Simulated duels** (`tests/FightTests.cs`): a line on which men step, strike, block and tire, one or two clean blows put a man in light armour down (Damage's aim), long weapons lose force up close as in Damage 0.20.0. It shows how our rules lean, not what the engine does.

| Sword against sword, equal skill | 0 | 100 | 200 | 300 |
|---|---|---|---|---|
| Bursts beat a patient man | 37% | 40% | 39% | 36% |
| Patient beats one who swings without end | 65% | 73% | 79% | 87% |
| Bursts beat one who swings without end | 52% | 53% | 56% | 64% |
| Bursts beat one who only blocks | 100% | 100% | 100% | 100% |
| ... half of those are over in | 7 s | 6 s | 10 s | 19 s |

With 0.16.5 (the engine's shortest draw taken as 0.24 s, as in the logs). Skill 200 beats 100 in 86%, 300 beats 80 in 93%. One patient man of 300 against two of 80: 27% when they come at once, 64% when he keeps them in a row; against three 1% and 39%.

| At skill 150, both in bursts | Dagger | Spear | Two-handed axe | Shield |
|---|---|---|---|---|
| Sword beats | 69% | 49% | 78% | 42% |
| Dagger beats | | 83% | 80% | 8% |
| Spear beats | | | 54% | 0% |
| Two-handed axe beats | | | | 7% |

**Weapon against weapon this is not to be trusted yet.** Battle AI's own model, with other steps, saw spears far stronger. A line has no room to step aside, and a shield stops every stab from the front, so a spear can do nothing against it here.

**One against many,** skill 300 against men of 80, sword: two at once 6%, taking turns 5%, taking turns while he keeps them in a row **44%**; three 0, 0 and **20%**. So turns alone hardly help: footwork does, and so does `Choices.BlockOffSkill`, which went from 0.08 to 0.11 for this. It costs time in a duel: a master who only blocks lasts 56 s, where it was 32 s.

### Our own block (the user, 2026-12-26, built in 0.12.0)

"blocking is auto blocking. We need to override the games block system and not work too much with what it has." For everyone on foot, until F11 turns it off. `Choices.Block = BlockBy.Game` brings the older way back. Never run in the game. Numbers and shields **UNDECIDED**.

**Why it blocked by itself in 0.10.0:** the game's option for the block direction was on automatic, which counts whenever nobody is locked on; and while locked on, our own code raised the guard and turned it. At level 0 our rules only watched. We neither read nor change that option now.

**The player**
- Three sides: left, right, up. Only his hand picks one, and it stays there, also after right mouse is let go. Nothing raises or turns it for him, locked on or not. Lock-on only helps him face the enemy.
- Changing sides takes the weapon's time (section 5), raising it 0.6 of that. On its way it covers nothing.
- A mark at the dot shows the side: pale while the guard is down or on its way, bright and thick once it counts. Messages say why a blow went past: wrong side, not there yet, from behind.
- A quick click that meets nothing still leaves him open (`Choices.TapMissOpens`). Holding the button is a guard and costs nothing.
- The same picking by hand works in a hold (section 14).

**One rule for all:** `Blocking.Meet`. It gets both men's state and answers parried, blocked, overpowered or open. In this order: a counter-blow at the same moment; is he able to guard at all; does the blow come from the front; is it the right side; a stab past a held weapon; the timed parry; is the guard there yet; was it broken; the weapon table. Bursts and guard wear follow from its answer.

**The shield** stops its own side and every stab from the front. Swings on another side it stops only from straight ahead (40°), and they strain it twice as much. `Choices.Shield`: `OwnSide`, `Ahead` (now), `Front`.

**What the engine lets us do** (`src/Guards.cs`)

| Engine says | We say | Can we? |
|---|---|---|
| Blocked | Hit | Yes, by reporting a crush-through. Seen working in the game, 2026-12-25: "the game said Parried", ours was "past the guard", and he was struck for 8 |
| Hit | Blocked | Mostly: `BeforeHit` changes the result before the damage, so there is none, and the weapon bounces off. The engine plays no parry for the defender and perhaps no sound. Seldom needed, as the engine holds the guard on our side |
| No contact | Anything | No. There is nothing to judge |
| Holds the guard on another side | - | It takes a side only as the guard is raised, so we let go for a moment (`GuardHold`) |

- Every disagreement is counted with its reason and written when the battle ends. If our rule fails for a blow, the game's answer stands; the log says so once a battle.
- **Riders, and arrows,** keep the game's block: when either man is mounted there is no side rule, and a mounted player uses the game's own guard.

**Soldiers** (`SoldierEyes`, `src/SoldierGuards.cs`) pick a side themselves. They watch one attack at a time, the one that lands first. They need time to see its side, longer for less skill, when exhausted and with more enemies near, and may be wrong; a wrong guess is noticed later. If the blow changes sides they begin anew. Until then the guard stays where it was. The engine still decides when they strike; we raise the guard when they have seen a blow coming, and put its side into their input (`OnAIInputSet`). Swings blocked, sword against sword, guard down at first, parries not counted:

| Skill | One enemy (blow seen for 0.80 s) | Quick blow (0.65 s) | Side changed after 0.2 s | Exhausted | Two enemies |
|---|---|---|---|---|---|
| 0 | 42% | 20% | 2% | 9% | 10% |
| 50 | 56% | 31% | 10% | 15% | 16% |
| 100 | 62% | 44% | 18% | 21% | 22% |
| 150 | 68% | 65% | 31% | 32% | 30% |
| 200 | 74% | 74% | 47% | 44% | 34% |
| 250 | 80% | 80% | 69% | 52% | 39% |
| 300 | 88% | 86% | 86% | 56% | 45% |

**For Battle AI:** `IFocus` (Contracts 0.3.7) names whom a soldier fights: *Threaten* waits for that man's opening, and blocks look at him first. `IGuardIntent` (Contracts 0.3.4), a wish that runs out after 2 s at most. *DefendFirst*: guards when threatened, begins no blow. *Threaten*: a blow only when his enemy stands open for 0.25 s (known from level 5; below it he may always strike). *Attack*: we raise no guard for him. The side is always Combat's.

**To see in the game with the older guard** (one enemy): hold right mouse on the wrong side of a swing: it lands, and the message says "wrong side". On the right side: blocked. Do nothing: every swing lands. Is the mark clear enough? Do soldiers miss some of your swings, and does changing side during the wind-up fool them? At the battle's end the log says how often the engine raised the guards we asked for.

## 3. Lock, guard and parry

Since 0.12.0 GUARD below means: while right mouse is held.

```
            tap Q                         target dies
 FREE ───────────────► GUARD ───────────────► next enemy in reach, else FREE
  ▲                    │ ▲ │
  │ tap Q, target      │ │ └─ right click ──► PARRY WINDOW (0.20-0.30 s) ─► GUARD
  │ > 16 m away, or    │ │
  │ hidden > 1.5 s     │ └─ swing over ─────────────┐
  └────────────────────┤                            │
                       └─ attack or wheel up ─► READY ─ let go ─► SWING
                                                  │
                                 right click ─────┴─► PARRY WINDOW
```

- **The dot** (the user, 2026-12-25, during the first test): a small dot in the middle of the screen shows whom you are looking at, so that you can lock on and off. On from the start.

| Look | Means |
|---|---|
| White dot | Nobody to lock on to |
| Yellow dot between two bars | Q takes this enemy |
| Red dot in a square | Locked; Q releases |

- It has a dark edge, so it shows on snow and at night. It is there on foot with a melee weapon or bare hands. It hides while the game may show its own crosshair (bow, crossbow, throwing), on horseback, with a cursor or menu on screen, in the order menu, photo mode and conversations, when you are dead, and when our controls are off.
- The game's own crosshair can't serve for this: it is drawn for shooting and opens and closes with the error of the shot.
- **Picking with Q:** the enemy the dot is on; of two, the one in front. Beside him is enough up to 0.10 radians, about 6° or 1 m at 10 m, measured from his outline. **UNDECIDED:** `Choices.DotAngle`. He must be within 12 m and in sight.
- **While locked, Q releases** as long as the dot is on or near the locked man, also when somebody else is there too. Only when it has left him and is on another does Q take that one. **UNDECIDED,** because lock-on turns the camera to the target: the mouse probably can't move the dot away from him, and then **holding Q** stays the way to change target. Only the game can show it.
- **Without the dot** (on horseback, or after an error in it) lock-on works as before: Q takes who is in the middle of the view, else the best one around.
- **The best one around,** for holding Q and when a target falls: enemies within 12 m and 60° of where you look, and in sight. The one you look at beats the nearest one. An enemy who is after you gets a small bonus.
- **Switching** visits everyone in reach before it returns to someone.
- **A stab during a swing** is remembered for 0.45 s and follows it. The quick step can chain into attacks the same way.
- **A parry** works for 0.20 s after the click, up to 0.30 s at skill 300. One click turns aside one swing. Clicking again within 0.5 s doesn't count, so rapid clicking fails. It doesn't stop stabs: see section 5.

## 4. Weapon against weapon

A guard is **not** a yes-or-no list per weapon type. The attack has a *load*, the guard has a *strength*, and strain is one divided by the other.

- **Load** = weight that moves × speed on impact. Weight near the tip counts more; two hands add 30%. A stab counts half, but only shields still stop stabs this way (section 5).
- **Strength** = grip × weight × length. Two hands ×1.7, a pair of weapons ×1.25, blades under 0.7 m lose strength in proportion. Skill gives ±15% and injuries lower it.
- **Speed** comes from the weapon's stats, the point in the swing, where along the weapon it lands, and how fast the two close in. A sideways swing caught in its last quarter, or right at its start, has half its speed or less. Stepping back softens a blow; stepping into it does the opposite.
- **Strain up to 1:** blocked. **Up to 1.25:** blocked but strained. **Above:** overpowered.
- **A parry in time turns any swing aside**, whatever the strain. That is how weapons without a guard survive. Lances and horse charges are the exception.

Weights are close together in this game (a dagger 0.62 kg, a two-handed hammer 2.1 kg) and so are speeds at full swing (18-25 m/s, the dagger among the fastest). Balance, grip and timing decide.

Strain at skill 150, with the game's median weights and lengths. `~` strained, **bold** overpowered:

| Guard ↓ / attack → | Dagger | Sword | Axe | Mace | Longsword | Slow longsword | Great axe | Hammer | Slow hammer | Spear stab |
|---|---|---|---|---|---|---|---|---|---|---|
| Reversed dagger | **can't** | **can't** | **can't** | **can't** | **can't** | **can't** | **can't** | **can't** | **can't** | past |
| Dagger | 0.44 | **1.49** | **1.52** | **1.88** | **2.12** | 1.06 ~ | **2.21** | **3.21** | **1.61** | past |
| Two daggers | 0.35 | 1.19 ~ | 1.22 ~ | **1.50** | **1.70** | 0.85 | **1.76** | **2.57** | **1.29** | past |
| Sword | 0.25 | 0.84 | 0.86 | 1.06 ~ | 1.19 ~ | 0.60 | 1.24 ~ | **1.81** | 0.91 | past |
| Axe | 0.30 | 1.03 ~ | 1.05 ~ | **1.30** | **1.47** | 0.73 | **1.52** | **2.22** | 1.11 ~ | past |
| Longsword | 0.14 | 0.47 | 0.48 | 0.60 | 0.68 | 0.34 | 0.70 | 1.02 ~ | 0.51 | past |
| Great axe | 0.15 | 0.49 | 0.50 | 0.62 | 0.70 | 0.35 | 0.73 | 1.06 ~ | 0.53 | past |
| Spear | 0.13 | 0.44 | 0.45 | 0.55 | 0.63 | 0.31 | 0.65 | 0.95 | 0.48 | past |
| Shield | 0.08 | 0.27 | 0.28 | 0.35 | 0.39 | 0.20 | 0.41 | 0.59 | 0.30 | 0.13 |

- "Past": a stab goes past any weapon that is only held up, however strong.
- All four numbers behind each weapon (weight, length, balance, speed) are now the game's: medians of the 241 melee weapons in `weapons.xml`, worked out offline with the game's own formulas, for a hit at 78% of the length. The shield is an example. "Slow" means caught at half speed. The first table used estimates and was wrong about daggers (much too slow) and hammers (much too long).
- Two daggers against a slow hammer (1.29) and against an axe (1.22) are close to the limit, so better or worse weapons will tip them.
- An axe holds a sword or an axe, but not a mace.
- Shields stop every hand weapon here. Breaking them is Damage's business.
- "Reversed dagger" is the game's second dagger grip. It has no guard and no "down" attack in the data.
- Spears without a swing (49 of the 241 melee weapons, pikes included) have only a high and a low thrust: left mouse gives the high one, wheel up the low one.

### Bursts (0.11.0, made harder in 0.14.0)

The user, 2026-12-26: "a few bursts of attacks which can hammer right through blocks (unless parried) and gets slower as the burst stamina is reduced", and "make the rules universal for now": the same for the player and every soldier. All numbers **UNDECIDED** (`Choices.cs`, `Tuning.cs`; rules in `Rules/GuardWear.cs`).

- **A guard wears** with every blow it stops: 0.17 + 0.22 × strain, a shield 60% of that. At 1 it breaks. The blow that fills it goes through itself: the engine asks us about each blow at that moment, so the break shows where it happens.
- **It recovers** 3.5 s after the last blow, in 2.5 s. In the battles of 2026-12-25 one soldier's blows came 1.1 to 1.9 s apart. The guard's side doesn't matter to it.
- **The blow that breaks it** is told to Damage as Overpowered with its own strain, at least 2: half its force. For 1.1 s he stands open and whatever he still holds up stops nothing: full force.
- **A parry** takes no wear, removes three quarters of it, and leaves the attacker open for 0.9 s.
- **Many against one:** a blow from another man than the last one counts 35%.
- **Warning:** "your guard is about to break", and GUARD BREAKING at the breath bar, when one more blow like the last would do it.

One blow each 1.5 s, both fresh, equal weapons: breath left, speed, wear of the guard

| Blow | Dagger | Sword | Two-handed axe |
|---|---|---|---|
| 1 | 87, 98%, 0.26 | 80, 95%, 0.34 | 76, 95%, 0.32 |
| 2 | 74, 93%, 0.52 | 60, 90%, 0.68 | 53, 88%, 0.63 |
| 3 | 61, 90%, 0.78 | 40, 85%, **broken** | 29, 83%, 0.94 |
| 4 | 48, 88%, **broken** | 20, 80% | 6, 78%, **broken** |

Against unequal weapons: a two-handed axe breaks a **sword's** guard at the third blow (another two-handed axe's at the fourth, as in the table), a dagger breaks a sword's at the fifth, a hammer breaks it at once. A sword needs eight on a shield. A spear's stab goes past a weapon that only holds, so it wears none.

**Where the rules still differ:** the grab's lunge, the quick step on space and pushing by running are the player's alone; soldiers' kicks and bashes cost nothing; riders are never held to a blow or left open, player or not.

## 5. Stabs, guard speed and distance

The user's rules (2026-12-23, `REQUEST.md`): a stab takes a timed movement of the guard across, from one side to another; changing sides takes time, by weapon; distance is hard to close.

### Moving a guard takes time

- For every soldier. On the way from one side to another, a weapon stops **nothing**: a swing that lands then goes past it with full force.
- Lifting the guard from below, for example after his own swing, takes 60% of that time.
- A timed parry meets the blow on the way, so the guard need only be halfway there.
- The time follows from how hard the weapon is to turn around the hand: its weight, its length and where the weight sits. Two hands make it 2.5 times easier. Weight near the tip costs extra. Skill takes off up to a quarter. Wounds and lack of breath add up to double.

Seconds from one side to another. "Holds": what the guard is worth against swings, from section 4.

| Guard | Skill 0 | Skill 150 | Skill 300 | Holds | A soldier turns a stab (skill 50 / 150 / 300) |
|---|---|---|---|---|---|
| Two daggers | 0.13 | 0.11 | 0.09 | Little | 21 / 49 / 65% |
| Dagger | 0.16 | 0.14 | 0.12 | Least | 21 / 49 / 65% |
| **Longsword** | 0.25 | 0.22 | 0.18 | Nearly all | 17 / 39 / 65% |
| Sword | 0.30 | 0.26 | 0.22 | Most | 14 / 32 / 59% |
| Spear | 0.31 | 0.27 | 0.23 | All here | 14 / 31 / 58% |
| Axe | 0.37 | 0.32 | 0.27 | Some | 12 / 27 / 49% |
| Great axe | 0.39 | 0.34 | 0.29 | Nearly all | 11 / 25 / 46% |
| Shield | 0.46 | 0.40 | 0.34 | All | Stops it |

So the longsword is the best defensive weapon: strong and quick. The dagger is quick but weak. Axes are for attacking.

**What you see and what counts.** Our time decides. The guard animation gets the same pace (0.6 to 1.4 times the game's own, 1 for an ordinary sword) through `ICombatPace.GuardSpeed`, which Damage puts on the soldier's stats.

### Stabs

- A weapon that is only held up doesn't stop a stab, on any side. Neither does the guard that turns by itself while locked on: it follows swings and ignores stabs. Nor does a parry click.
- **A sweep does**, when the guard passes the middle as the stab arrives. The window is 0.14 s wide, 0.20 s at skill 300. With a sword at skill 150, start 0.05 to 0.22 s before the hit; with a great axe 0.09 to 0.25 s before. A slower weapon has to start earlier.
- A sweep turns any stab, however heavy, and gives 10 breath back like a parry. It costs 4.
- **Too early or too late, the stab lands.** The guard is also open to swings all the way across, so a feint works.
- It has to start from a guard that stood still, and only one counts every 0.5 s. Waving the weapon about turns less than a third of stabs.
- **The player's sweep:** hold right mouse and flick the mouse left or right. The guard goes the way of the flick; if it is on that side already and he stabs, it crosses to the other. During a swing the same movement only moves the guard: no sweep, and no breath spent. One button for active defence: a click meets swings, a flick across meets stabs. It is the movement the user described, and without right mouse held, aiming a swing can't start it by accident. The press then doesn't count as a missed parry.
- **Not locked on:** changing the block from another side to "down" in time is a sweep too. Going straight to "down" from no guard isn't.
- **Soldiers** can't sweep on purpose, so it is a matter of chance, as in the table. It is rolled once for each stab they have their guard up for; stabs they don't see coming land anyway.
- The same attack at the same moment (the game's "chamber") still meets a stab.

**Shields (our suggestion, not the user's).** A shield stops a stab, that is what it is for. It covers everything in front as soon as it is up, also while it turns: in the game it covers the whole front whichever side it is held to, so a shield that opened by turning would be worse than one left still. Its price is coming up slowly, 0.24 s after each of its bearer's own attacks.

### Distance

| Way in | Was | Now |
|---|---|---|
| Quick step at the enemy | 2 m, 15 breath | **1.2 m, 20 breath.** From outside a spear's reach a sword needs one step, a dagger two. |
| Quick step sideways or back | 2 m, 15 breath | The same |
| Sprint | Guard down, 8 breath a second | Also: a hit ends it, and he can't start again for 1.5 s |
| Pushing from the front | Harder against a raised guard | Also: hardest against a man who holds a stab ready. A sprinter only nudges him, and stumbles. |

What long weapons can still do up close is Damage's. We take nothing off a hit for distance.

### Proposed contract for Battle AI (not built)

What a careful soldier needs to know about the man in front of him, by agent index:

| | |
|---|---|
| `SwingReachM`, `ThrustReachM` | From the middle of the man to the point of his weapon. 0 when it can't do that attack. |
| `GuardSeconds` | How long he needs to move his guard to another side |
| `StabStopped` | 0 to 1: how often he turns a stab. 1 = he has a shield up |
| `GuardCovers` | False while his guard is down or on its way: the moment to strike |
| `WindUpSwing`, `WindUpStab` | Seconds before his attack can be let go (section 13) |
| `LockedSwing`, `LockedStab` | Seconds of recovery after a miss. The swing itself comes on top; its length is the engine's. |
| `OpenSeconds` | How much longer he can't answer now: frozen in recovery, or after a parry that met nothing |

Suggested name: `IStance.TryGet(int agent, out Stance stance)`, published by Combat. All but the reach exist inside Combat already.

## 6. Breath

A guard that is always up needs a price, or two locked fighters stand still forever. One bar, 100 points:

| Action | Cost |
|---|---|
| Block with a shield, or with the older guard | 8 × strain |
| Overpowered | 20 |
| Missed parry | 8 |
| **Parry**, or a stab turned by a sweep | **gives back 10** |
| Swing | 8, and 8 per kg (less in two hands): dagger 13, sword 20, great axe 24, hammer 30. A stab 80% of that; a spear's 22 |
| Sweep | 4 |
| Quick step | 15; at the enemy 20 |
| Push | 12 |
| Sprint | 8 per second |

- With short blocks (0.16.0) a weapon's block costs 6 for each press instead of the table's first and third line (section 2). Behind a raised shield half as much comes back.
- It returns at 12 per second after one second without spending, faster with athletics and slower in heavy armour (armour is not built yet).
- Empty: the guard keeps 60% of its strength, swings slow to 85% and guards to 80%, and there is no sprint or step until it is back at 25.
- **One small display on foot** (0.16.4), just below the middle, after the owner fell once "and didn't know what to do" (2026-12-26). Always there while our controls are on; it hides with menus and in the order menu, like the dot. Below the dot and its marks, never above the middle. For the player only.
  - **Breath**, thick, yellow, red when tired; its grey end can't come back in this battle. **Stamina**, thin, blue; flashes when effort without breath eats it. **Guard**, thin, white: what it can still take, red when almost broken. A bar that has been full for 1.5 s fades to a quarter.
  - **OPEN**, red, with a bar that runs out when he can act again: his guard broke, a block, parry or grab failed, his blow missed, he staggers. It is his real helpless time, not the longer one that others are told. Openings under 0.35 s aren't shown.
  - **How his last block went,** for 1 s: "parried", "blocked", "too early", "too late", "wrong side", "guard broken". Timing is said before the side.
  - **One line** when he is held or on the ground, with the keys as they are bound now: "He has hold of you   C: slip out now", "Down: 1.2 s   Space: get up now", "Getting up", "You can move". The last one waits until the game's fall has really ended. The newer hold keeps its own display.
  - **Why nothing of it was ever seen,** and what changed in 0.16.6. All our displays were mission views, added to the battle like in many mods, and the game never ran them. The proof is in the logs: on 2026-12-26 (0.15.1) a swing took stamina, which the bars would have said and logged, and on 2026-12-27 (0.16.4) the display on foot logged neither its arrival nor an error. The dot was added the same way in every version, so it was probably never seen either. Why the battle screen leaves them out can't be told offline.
  - Now `Screens.cs` runs all four (this one, the bars at the bottom, the dot, the hold) from our own battle tick, finds the battle screen by itself and puts a layer on it. The log tells of the screen, of each layout and layer, of the first sizes, or of the step that failed; at the end, how long this one and the dot were shown and what hid them. If this one isn't there after 1.5 s, the two bars at the bottom come up; if neither is there after 3 s, a message says so in the battle.
  - **With a dot that is really there, a tap on Q takes only the man under it,** as section 2 says. Until 0.16.5 Q looked around him as if there were no dot, because there was none.
  - Switch `Features.StatusDisplay` (off: the two bars at the bottom, also on foot), size `Display.Size`, both from the code; all numbers **UNDECIDED** in `Rules/Display.cs`.
- **Getting up early** (0.16.4; needs Damage's `IFallen`, without it all is as before). The jump key, while he may act: 15 breath (**UNDECIDED**, `Choices.RiseCost`), taken only when Damage lets him. Without that breath it eats stamina, like all effort. He is wide open until he stands; how long is Damage's. Not for a man in a hold. That key then does nothing else until it was let go.
  - Soldiers too: after 0.2 to 0.7 s by athletics, 35 to 95% of them by athletics, with at least 35% breath, not in the last half second, and not while an enemy within 3.5 m strikes at them. `Choices.SoldiersRise`.
  - We tell Damage who has that choice (`IFallenChoices`), and it makes only those lie longer. We also say why a man falls: thrown or pushed.
  - A man who is rising still counts as on the ground: blows go low.
- **Two bars** at the bottom centre on horseback, smaller since 0.16.4 (0.10.0; the user, 2026-12-26: "some bars showing full stamina and burst stamina"), always there while our controls are on:
  - **STAMINA**, blue, above: what is left for the battle.
  - **BREATH**, yellow, below. Its grey end behind a white line is what can't come back in this battle. Below 35 it turns red and says "tired", and below about 17 "EXHAUSTED".
  - **NO BREATH -15:** the stamina bar flashes for 1.2 s and says how much he just lost, when he did something without the breath for it.
  - With exhaustion switched off there is only the breath, and it goes away 2 s after the last effort. **No bars for enemies** (the user, 2026-12-26).
- A bash costs 8.
- This fits Damage's aim: skilled fights are paced out, unskilled ones end quickly.

### Exhaustion and the stamina for a battle

The user, 2026-12-25: as in the UFC games, acting while exhausted still works, only less well, and it costs overall stamina for the battle. The same for blocks and grapples. The rules are in `src/Rules/Breath.cs` (`Breath` with `lasting`, and `Exhaustion`), tested offline, and the same for the player and soldiers. **All numbers are UNDECIDED** and sit in `Tuning.cs`. While this is switched on it replaces "Empty" and "12 per second" above.

Two pools: **breath** (the bar above) goes and comes back, now at 20 a second, but only 1.8 s after the last effort, at first a little slower and after 3 s of calm faster. Nothing in a burst; five seconds of calm after four sword blows bring him back above 85. **Stamina** for the battle is the cap: breath never comes back above it.

- **Nothing is refused.** With no breath left he can still attack, block, parry, push, sprint, step and grapple.
- **Exhausted** begins below 35 breath and grows bit by bit until 0, where it does this:

| Completely exhausted | |
|---|---|
| Strength of the guard | 60% |
| Speed of the guard | 80%. Swings slow down earlier, see "Swings" below |
| Gain from a sprint | 30% of it: 9% faster instead of 30% |
| Force of a push, length of a step | 70% |
| Time in which a parry or a sweep counts | 70% |
| Recovery after an attack, blows in a hold | 30% longer |
| Throws, pushing and pulling in a hold | weaker with every bit of breath lost (section 14) |
| A bowman's shake | twice as large |

- **What it costs the battle (decided by the user, 2026-12-26):** "Burst stamina cost should be quite significant, but only eat overall long term stamina if a swing brings us at (or below) 0." An effort he has the breath for costs the battle nothing, down to the last point. Otherwise it takes what was missing: a swing of 20 with 5 left takes 15. The same for blocks, sprint, steps, pushes, bows and moves in a hold. A parry costs nothing. How much for each missing point is **UNDECIDED** (`Choices.DebtCosts` 1; at 0.5 the simulated fights end the same way, and a spammer keeps 61 of his stamina instead of 55).
- **Floor:** 40. Above 35 on purpose: whoever gets a few seconds of rest is clear again, only not for long.
- **It comes back slightly** (UNDECIDED)**:** after 10 s without effort or contact, 0.1 a second, and never more than half of what was lost (`Choices.StaminaReturns`).

**Swings (decided by the user, 2026-12-26: "Swing speed and strength should decrease based on that stamina").** Strength falls steadily with his breath, to 56% with none (`Choices.SwingAtZero`, 0.75, squared; **UNDECIDED**). Until 0.16.4 the speed fell with it, to 75%. From 0.16.5 it falls only to 88% (`SwingTired`), and he takes up to 35% longer to start and to recover (`TiredStarts`), on top of what exhaustion does: a tired man is late, not in slow motion. The strength is fixed as he lets go, from the breath he had before paying, and stays that for this blow, also when it meets two men or lands in a hold. Combat says it through `IBlowStrength`; **Damage takes it off the hit, once, never we**. What it does to a guard follows from the same strength, before the square.

### Against spamming (0.14.0)

The user, 2026-12-26, about 0.10.0: "it seems like attacking is mostly a spam fest". All numbers **UNDECIDED**, in `Choices.cs`; the rules are in `Rules/Tempo.cs`.

| | |
|---|---|
| A blow that meets nothing | Costs half as much again, and he recovers 2.8 times as long as after a hit |
| A blow that is parried | Costs twice, and he stands open 0.9 s |
| A blow on a held guard | Costs nothing more: hammering a guard is what bursts are for |
| A hit | Gives a fifth back |
| More in a row than he can link (less than 2.2 s apart): 2 at skill 0, 3 at 100, 4 at 200, 5 at 300 | Each costs 20% more than the one before and is drawn back 15% longer, up to a limit |
| The attack button in the last blow | Counts only as a fresh press just before its end. Holding or clicking lines up no blows |
| Armour stops the edge or point | 0.35 s more until he recovers. Damage says when (`ILandedBlows`); without its answer, a cut or stab that takes 2 health or less before the game's difficulty setting. Never a mace |
| His weapon already touched the man as the swing began | Full price, and Damage lets it do nothing. Said once a battle: "too close" |

**Average breath / stamina left** (athletics 100, sword; attacks and blocks only)

| | 0:30 | 1:00 | 2:00 | 4:00 |
|---|---|---|---|---|
| **Hard:** an attack each 1.2 s, a block each 2.5 s, 2 s of rest in 14 | 7 / 40 | 1 / 40 | 1 / 40 | 1 / 40 |
| **Bursts:** each 1.5 s and 3.5 s, 5 s of rest in 9 | 55 / 100 | 49 / 100 | 53 / 100 | 49 / 100 |
| **Careful:** each 1.8 s and 3.5 s, 6 s of rest in 9 | 76 / 100 | 77 / 100 | 76 / 100 | 77 / 100 |

**Simulated duels** (`tests/FightTests.cs`): sword against sword, equal armour, the same chances every run. *Calm* waits for a mistake, strikes then, and rests. *Bursts* strikes three or four times and rests. *Spammer* strikes whenever he can. A simple model: it compares rules, and doesn't foretell the game.

| Skill, both | Calm beats spammer | Bursts beat spammer | Bursts beat calm | Length | Blows a minute, calm / spammer |
|---|---|---|---|---|---|
| 0 | 50% | 77% | 65% | 27 s | 14 / 34 |
| 100 | 79% | 91% | 61% | 27 s | 17 / 32 |
| 200 | 96% | 98% | 61% | 25 s | 20 / 30 |
| 300 | 100% | 100% | 73% | 22 s | 24 / 29 |

- The length is that of calm against spammer. Two spammers are even, and exhausted for 70% of a 17 s fight. A spammer of skill 300 still loses 79% of the time to a calm man of skill 100: breath counts for more than skill here. **Open:** is that too much?
- Above skill 100 the calm man wins more often than the 70 to 80% we aimed at. **Open.**
- Two patient masters (skill 300) are still fighting after two minutes in 22% of bursts against calm. Wounds aren't in this model. **Open.**
- **Openings are long enough to use** (UNDECIDED, `Choices`): a broken guard and a missed parry 1.1 s, a parried blow 0.9 s. Seeing one, drawing back and striking takes about 1 s. At 1.0 s for a parried blow the model tips over: a calm man of skill 300 then beats bursts three times in four. Missed parries aren't in this model.
- **A blow that armour stopped** (`ILandedBlows`) counts as shaking a man for 0.15 s instead of 0.5 s. That is only what soldiers and other modules are told. What is seen is the game's own stagger; whether a man shrugs a blow off is answered by Damage's model, which owns it.
- In light armour a fight lasts only 6 to 7 s by Damage's own model, and patience never paid there. **Open.**

Shock, morale and how a charge overrides caution belong to Battle AI; Combat only says how exhausted a man is.

## 7. AI soldiers

- **Same rules for blocks.** The weapon table applies to every soldier, because the hit result is settled in one place for all (Code).
- **Same meaning of parry.** The engine's `DefendParry` stage counts as the soldier's parry. How often they manage it already follows skill, through stats such as `AIParryOnDecideAbility` (50-95%) and `AIBlockOnDecideAbility` (50-99%) (Code).
- **Guard speed and stabs** hold for every soldier (section 5). Watching all guards each tick costs a little time; not measured.
- **Swings.** Soldiers with weapons already use left, right, top and stab, so nothing changes. Only fists have a "down" punch.
- **Weapons that must parry.** Soldiers with daggers would block and be overpowered. They need a higher parry chance and more backing away. The hook is `AgentComponent.OnAIInputSet`, which lets a mod change a soldier's input. It must be switched on for each soldier with `SetHasOnAiInputSetCallback`, and nothing in the code read so far uses it (Code), so it needs a test in game.
- **Sprint** for the first charge, started by Battle AI; Combat offers the ability. While a formation is far from the enemy, the game slows its fast men to keep the lines together (Code), so a sprinter there is held near the average speed.
- **Push:** only soldiers who sprint, to keep large battles cheap.
- **Breath:** every soldier has his own, with the battle's stamina (section 6). See below.
- Soldiers don't lock on. They have their own targets.

### Soldiers under the player's rules

Built in `src/Men.cs`, with the rules in `src/Rules/Soldiers.cs`. **Never run in the game.** All numbers UNDECIDED.

- **They pay like the player:** the same for each blow (section 6), 8 × strain for a block, 20 when overpowered; a parry gives 10 back. Exhaustion weakens and slows them by the same table. The player's bar is one of these too: if he takes over another soldier, he gets that man's breath.
- **They time their parries.** The engine's own parry, a guard that has just come up, no longer counts. A soldier has to have seen the attack for his reaction time, and then parries by a chance. Now and then he times it badly: he still blocks, but pays 8 and stands open for 0.35 s, like the player. `Choices.Parries` brings back the engine's parries.

| Weapon skill | Parries | Times it badly | Reaction | Exhausted: parries | Reaction |
|---|---|---|---|---|---|
| 0 | 5% | 12% | 0.40 s | 4% | 0.57 s |
| 100 | 22% | 9% | 0.33 s | 15% | 0.48 s |
| 200 | 38% | 7% | 0.27 s | 27% | 0.38 s |
| 300 | 55% | 4% | 0.20 s | 39% | 0.29 s |

- **How often it runs.** What a man spends counts at once. Breath that comes back is worked out when somebody asks. Each man's weapon and exhaustion are looked at twice a second, spread evenly over the ticks: 600 men at 60 ticks a second are 20 a tick. His speed changes in quarters of exhaustion, so his stats are seldom worked out again.
- **Cost, measured offline:** 0.2 microseconds to ask about one man, 0.1 to count a block, no garbage. The engine's own part can only be measured in a battle; the test log writes the average for each tick.
- **Not covered:** riders and archers tire from blocks, and pay for their blows and shots. The engine still decides *when* a soldier attacks or guards; being careful when tired is Battle AI's part. When it asks a man only to defend (`IGuardIntent`, *DefendFirst*), a swing he begins all the same is taken back, and written to the log.

## 8. Push and sprint

Push ratio = pusher's speed × mass × athletics, against the other man's mass × athletics × facing × bracing.

| Situation (equal men, athletics 100) | Result |
|---|---|
| Walking into him | Nothing |
| Running into his front | Nudge |
| Sprinting at a man who holds a stab ready | Nudge, and the sprinter stumbles |
| Running into his back | Stagger |
| Sprinting into his front | Stagger |
| Sprinting into his back | Knock-down |
| Athletics 250 sprinting into athletics 50 | Knock-down |
| Athletics 50 sprinting into a braced 250 | Nudge, and the sprinter stumbles |

Only a sprinter can knock someone down.

## 9. Quick step

- **Space, only while locked on**, on foot and with a melee weapon. Otherwise space jumps. It steps the moment you press, so there is no jump while locked.
- 2 m in 0.25 s in the direction of movement, but only 1.2 m towards the enemy; forward closes in, sideways and backward avoid. Without a direction: back.
- It stops short of walls, and 1.2 m from the locked enemy. With less than 0.5 m of room there is no step.
- No invulnerability: it saves you by distance only. The guard is down during the step.
- It costs 15 breath, 20 towards the enemy, and works again after 0.6 s. Not during a swing, when winded, or while being struck.
- An attack pressed during the step starts as it ends:
  - with a **shield**: a **bash**;
  - else with a weapon that stabs (swords, daggers, most spears): a **stab**;
  - else (axes, hammers): a **top swing**, slower to start but with more load.
- Wheel up during the step gives the usual stab or bash after it. A parry click during the step cancels the attack.
- A step into someone is not a push.

## 10. Ownership and contracts

**Patched by Combat** (recorded in `MODULES.md`):
- `InputContext.IsGameKeyDown`, `IsGameKeyDownImmediate`, `IsGameKeyPressed`, `IsGameKeyReleased` (active only while the player controller runs)
- `MissionMainAgentController.ControlTick` and `LookTick`
- `MissionCombatMechanicsHelper.GetDefendCollisionResults`
- `GetBlockDirection` of both versions of `AutoBlockModel`

While locked, the player's "control block direction" option counts as automatic during the controller's own tick. It is put back at the end of each tick, also after an error, and never saved.

**We publish** (contracts 0.2.0)
- `IHitDefence`: how an attack was met, and the strain.
  - Combat alone decides whether a guard holds. Damage alone decides the force left, from the strain.
  - One attack gets one answer per victim, however often the engine asks.
  - The answer to a stopped attack is kept for 0.1 s. A broken guard is kept until the swing ends, 0.6 s at most, because the swing still has to reach the body. A fallen soldier is forgotten at once.
  - The highest strain told is 5, which also stands for "no guard at all".
  - An attack that goes **past** the guard (a stab, or a guard still on its way) is told as `Open` with strain 5: it met nothing. Damage takes nothing off its force. Without Damage the game leaves 30%.
  - While our blocking rules are switched off, it says nothing and the game's own results stand.
- `ICombatPace`: sprint and breath for the player, and for every soldier the guard speed of his weapon and his exhaustion.
- `IBlowStrength` (0.14.0, contracts 0.3.5): the strength of the blow a man has let go, 0.56 to 1, for 3 s or until his next. No answer means 1.
- For Battle AI, from the first moment of a battle. With stamina turned down by F11 they say nothing:
  - `IReadiness`: seconds until he can guard again (his attack and its recovery, a parry timed badly, a stagger, a guard on its way, and the player's own missed parry or broken guard), the guard speed of his weapon, and his breath. **After a block that failed it says 1.75 s although he can block again after 1.0 s** (`Choices.MissedBlockTells`, `MissedBlockOpens`; **UNDECIDED**, Damage asked): the next blow of a lone attacker comes 1.2 to 1.8 s later and should find him open. While a swing is still going, and after a hit, the time is an estimate (`ReleaseUsual`, `StruckTime`); after a parry it is the engine's own figure.
  - `ICommitment`: wind-up and recovery of his swing and stab.
  - `IReadiness.Opened`: the moment a man opens himself, told on the main thread at most one tick late. A listener that fails is written to the log once a battle; Combat and the other listeners go on.
  - `IExhaustion`: breath, the battle's stamina, and how exhausted he is.

**We read** from Damage
- `IKnockDowns` for pushes. Without it: a stagger.
- `ILandedBlows` (contracts 0.3.6): whether armour stopped the blow that has just landed. Asked inside the engine's report of that blow. Without it: an estimate (section 6).
- `IInjuries.Fitness`: a wounded man's guard is weaker. Without it, everyone counts as unhurt.

**No Damage, no sprint.** Nothing in the contracts says whether anyone applies the pace. So the first sprint of a battle compares the player's speed stat before and after. If it didn't rise, sprint is off for that battle and costs no breath.

Only `bridge/` touches the contracts library. It is loaded from the `OverhaulContracts` module, never from a copy of our own; without that module, Combat runs alone.

## 11. The prototype (0.16.7)

**Everything is on from the start of every battle** (the user, 2026-12-26: "Lets keep the combat on as a whole by default"). The first F11 is the newer grappling, a test of its own; the others only turn things down. Each says in words what is on. The next battle starts with everything again.
- **Combat-ready & shooting stance (`Q`):** On foot, tapping `Q` toggles ready stance even with no enemies nearby. With a melee weapon, tapping `Q` auto-locks an enemy under the dot up to **35 m** (breaking at **42 m** or 1.5 s out of sight into untargeted ready stance), and holding `Q` locks or cycles targets without leaving stance. With a bow, crossbow, or thrown weapon, `Q` enters free-aim shooting stance (no target auto-lock). Horseback stays unlocked.
- **Stance gating & movement:** On foot, no melee swings, wheel-up stabs/bashes, or blocks/parries are possible outside ready stance, and bows, crossbows, and thrown weapons require shooting stance to draw/shoot (crossbow reloading is allowed outside stance). While in stance, movement is reduced (`60%` ahead, `50%` sideways, `45%` back) at any distance. Holding **Left Shift** while moving forward temporarily overrides stance speed to sprint (dropping guard and attacks while sprinting).
- **Ranged stamina, live sway & `IAim`:** Drawing, holding full draw, and spanning heavy crossbows drain breath and battle stamina (`Aiming.cs`). Camera bearing and elevation sway physically by skill, bow weight (`Gear`), footing, wounds, and exhaustion while `IAim` zeroes hidden player spread in `Damage` and updates AI archers' spread dynamically as they tire.
- **AI melee & ranged:** Engaged AI melee soldiers and drawing/aiming AI archers adopt the same reduced stance speed (idempotent with `Battle AI`), cannot attack or block while sprinting, and spend breath/stamina on melee and ranged actions.
- **Seizing a rider on foot (`C` hold, built in 0.16.7):** On foot, holding `C` next to a slow/halted enemy rider (<= 1.5 m/s, within 2.0 m) grabs on and pulls through Damage's `IRiderDrag` (`src/RiderSeizing.cs`, `src/Rules/RiderDrag.cs`). Both hands stay occupied while pulling (attack, defend, kick, jump suppressed), breath drains continuously, and releasing `C`, getting hit, running out of breath, or the horse pulling away breaks grip. Nearby AI foot soldiers autonomously pile onto a rider an ally is already dragging (up to 4) or seize a halted heavy rider when their weapon is ineffective (`IHitsNeeded` / chest armour fallback). The first soldier begins only if he and the soldiers already in reach and facing the rider can finish it: he asks Damage with their strength together, counted as it is after 6.5 s of pulling (`SoldierPlansForSeconds`, undecided), because breath drains and a pull ends after 8 s. Offline that means one man for a light rider, two for a medium one, three or four for a cataphract. Nobody walks up to a rider for this. Without Damage or Contracts 0.3.13 it disables cleanly.

| F11 | What is on |
|---|---|
| (start) **Everything** | All of it, with the usual hold |
| 1st press: **New grappling** | All of it, with the contest for control instead of the usual hold (section 14) |
| 2nd: **No grapples** | Everything but taking hold of a man |
| 3rd: **No movement extras** | Also no sprint, quick step, pushing, step with a blow, combat walk. The block, the stance, committed attacks, stamina and timed parries stay |
| 4th: **Only the block** | Our block, guard speed and stabs. No stance, no stamina |
| 5th: **Off** | The game's own combat and controls |
| 6th | Says that it starts over: everything |

`Choices.Stance = false` brings back free movement without the stance, at every step. The quick step is the pushed one; `Choices.StepPlaced` is the other.

**Three paces** (the user, 2026-12-26: "sprinting, running, and combat walking"). All numbers **UNDECIDED** in `Choices.cs`.
- **Combat walk:** by itself, in the stance, or without it while locked on within 5 m of that man, on foot with a melee weapon. 60% of the full pace ahead, 50% sideways, 45% back. It is the engine's speed limit on the player (`Pacing.cs`), set anew each tick and given back when anything ends it. A man who is down keeps Damage's own limit.
- **Run:** otherwise, the game's own pace. Costs nothing, but above 2.6 m/s breath comes back half as fast.
- **Sprint:** Left Shift, also out of the combat walk. 8 breath a second.
- Without a lock the game's own walk key (Caps Lock) does the same; it needs no key of ours. Exhaustion doesn't slow walking or running.
- At the end of a battle the log has the player's real speeds in each direction.

All switches are in `src/Features.cs`. Guard turning, the bash, the dot, the breath bar and the quick step also have their own switch. So do committed attacks, exhaustion, archery and grapples. From 0.16.5 an error with one man skips that man (three times, then he is left out), is counted and logged once; only after 20 in a battle is the part turned off, F11 then names it, and the rest goes on. The next battle starts with everything again (`Rules/Skips.cs`).

After an error in the controls it returns to the game's own controls for the rest of the battle.

**It doesn't have:** armour's effect on breath, sprint and pushes by other soldiers, or an animation for the quick step.

**The module folder** needs `SubModule.xml`, `GUI\`, and the two built libraries in `bin\Win64_Shipping_Client\`.

### Testing it

For **0.16.7, never run in the game**. With Contracts 0.3.13 (0.3.13 brought `IRiderDrag`, 0.3.12 `IInitiative`, 0.3.11 `IHitsNeeded`, 0.3.10 `IFallen`, 0.3.7 `IFocus`; an older one costs only those), Damage and Battle AI on: without Damage there is no sprint, swings keep the game's own speed, tired ones stay strong, nobody is knocked down, and rider seizing stays off. A custom battle on foot, never a campaign save.

**Keys**

| Key | Does |
|---|---|
| **Attack, block or wheel** out of the stance | Takes the stance and locks on; after 0.3 s the button goes ahead if it is still down |
| **Q** | Stance on and off, at once; under the dot it also locks on. Hold for the next enemy |
| **Middle mouse** | Lets go of the lock and keeps the stance; again: locks on |
| **Left mouse** + mouse left, right or up | One swing for each press: it goes by itself at the end of its wind-up, held or not. Right mouse in the wind-up takes it back, for half its breath |
| **Wheel up** | Stab, or a bash with weapons that can't stab |
| **Move the mouse left, right or up, then right mouse** | One short block on that side; just in time it parries. Against a stab: left or right, just in time |
| **Right mouse, hold** | With a shield: keep it up. With a weapon: nothing more than the one block |
| **Space** | Quick step in the stance |
| **Left Shift** + forward | Sprint; the guard is down |
| **C** | Take hold of a man in front of you; hold **C** beside a slow/halted enemy rider to drag him off his horse |
| **Left Alt + wheel up** | Change weapon |
| **F11** | First the new grappling, then things are turned off, step by step |
| **F10** | Another way of looking at the target; the third press turns our controls off, the fourth brings them back |

**First: one enemy, sword against sword, medium armour.**

| # | Do | You should see |
|---|---|---|
| 1 | Start the battle | "EVERYTHING IS ON". Three thin bars just below the middle; full ones fade. On a horse two small bars at the bottom instead |
| 1c | Miss a block on purpose; block well; be knocked down | "too late", "too early" or "wrong side", with OPEN and a red bar that ends when you can act again; "parried" or "blocked"; "Down", then "Getting up", then "You can move". Does the last one come when you really can? |
| 1a | Hold the attack button out of the stance, near an enemy; Q to leave; then only tap it; then the same with right mouse | "locked on to", a short wait, then the swing or the guard. After a tap: ready, no swing |
| 1b | Middle mouse, then swing; middle mouse again | The lock goes, the stance stays, the swing locks on to nobody; then locked again |
| 2 | Q, then four swings at the air, one after another | The breath drops by a fifth and more each time. The stamina doesn't move |
| 3 | Go on swinging with an empty bar | STAMINA flashes, "NO BREATH -20", and stays lower. Every swing is slower. Is that noticeable? |
| 4 | Stand calm for five seconds | The breath is back, only as far as the stamina allows |
| 5 | Hold the attack button; then click it quickly many times | One blow, not a row of them |
| 5a | Block without need, five times quickly | "BLOCKS GETTING WEAK"; each costs more breath |
| 5b | Block just before his swing lands, on its side; then too early; then on the wrong side | Stopped or parried; the other two land, and he may follow up |
| 5c | Block his stab with a sideways move, just in time | Turned aside, or it lands. Is it possible at all? |
| 5d | With a dagger, get chest to chest with a spearman | He blocks hardly anything and draws back slowly |
| 5e | Watch a soldier with a weapon | He raises it only for a moment when a blow comes, never for long |
| 6 | Three or four quick blows on a man with a shield, then on one with a sword | The shield holds long; the sword's blocks get worse |
| 7 | Fight once by swinging without end, and once by waiting, parrying and striking then | The second should be clearly easier |
| 8 | Watch him | Does he strike in bursts and rest? Does he still swing without end? |
| 9 | Stand right against him and swing | "too close" once, and nothing happens to him |
| 10 | Cut at plate | He is hardly hurt, and your sword comes back: you recover a little later |
| 11 | F11, six times | Each time a line that says in words what is on |

**Then:** a shield (it can stay up, and your breath comes back slowly), the quick step to each side, a sprint into a man, and a grapple: **C** close in front of him, forward and back, left mouse, space to throw, C to let go. **After every hold: can you walk, turn, strike and step again?** Then five against five.

**The new grappling** (the same battle; press **F11 once**: "NEW GRAPPLING")

| # | Do | You should see |
|---|---|---|
| 1 | **C** close in front of him | Both stand about 1.2 m apart; the display opens |
| 2 | Do nothing for a few seconds | The gold arrow shows where he pulls away to, and changes. He slowly gains control |
| 3 | Move the mouse the way the gold arrow points, hold W, A, S or D | The bar goes your way; your own direction shows on the right. Does the arrow match his pull? Is the mouse too quick or too slow? |
| 4 | Try to walk, jump, kick, change weapon | Nothing happens |
| 5 | Upper hand: left mouse, then wheel up | A cut and a stab that hit. A mace: a blow to the head. The bar drops a little each time |
| 6 | Upper hand against a long weapon: right mouse | After a few tries he loses it |
| 7 | Bar full: middle mouse | He falls, you kneel in front of him (temporary). The bar is now your breath |
| 8 | Strike until the bar is empty; next time get off with C | Both are free again. **Can you walk, turn, strike and step?** |
| 9 | Let him win | He strikes you, may take your weapon, and may bring you down. You can't get out yet |
| 10 | Look at both men's hands | Is the free hand on the other's wrist? **Do weapons and gear stay in place?** |
| 11 | Let a third man hit one of you; kill him in the hold | It ends at once, nobody stays stuck |
| 12 | F11 five more times, back to "EVERYTHING IS ON" | The usual hold again |

**Seizing a rider on foot** (with Damage 0.21.1+ and Contracts 0.3.13+ on, at "EVERYTHING IS ON" or "NEW GRAPPLING")

| # | Do | You should see |
|---|---|---|
| 1 | Stand beside a halted light enemy rider and hold **C** | Status line shows `"Pulling rider: ..%"`, breath drains, both hands are occupied (cannot swing/block), then `"Unhorsed!"` and he enters Damage's `Thrown` fall |
| 2 | Hold **C** beside a halted heavy cataphract alone | Status line shows `"Needs help (..%)"`; one average man cannot unhorse him alone |
| 3 | Repeat with 1–3 allied foot soldiers beside the halted cataphract | Allies join automatically (weapons held while pulling); combined pull reaches 100% and unhorses him, freeing everyone cleanly |
| 4 | Let three or four foot soldiers whose weapons don't get through stand around a halted cataphract, without pulling yourself | They take hold by themselves within about a second and bring him down; one or two alone keep fighting instead |
| 5 | Hold **C** as the horse accelerates past 1.5 m/s | Brief `"Horse pulling away"`, then `"Horse broke free"`; all controls return immediately |
| 6 | Take a hit while holding **C**, or release **C** mid-pull | `"Grip broken"` (on hit) or silent release; controls, guard and attacks work normally at once |


#### What it records

`Modules\OverhaulCombat\Reports\combat-test.txt` in the game folder. It is written **when the battle ends**, so end the battle before closing the game. Each battle is added below the last.

| For | It writes |
|---|---|
| Every blow of yours, and of a man fighting you | Breath before it, what it cost, speed asked for and the engine's own figure, strength |
| Your blows, your side's and the enemy's, at the end | How many, how many a minute, how they ended, what they cost, and how many seconds fresh and tired swings really took: **are tired ones slower in the engine?** |
| Soldiers asked only to defend | How often, and every swing begun all the same |
| Every blocked hit you give or take | What our rules decided, what the game said, the strain, both weapons' numbers, the guard's way and timing |
| Every attack of yours, and of a man fighting you | Seconds from release to the end, the recovery, degrees turned |
| Sweeps, your guard | Too early, too late or in time; what we asked for and what the engine played |
| Errors | The whole error, and what turned itself off |

#### If something goes wrong

- **A red line at the main menu:** a change didn't attach, and the whole module is off. The reason is in `patch-error.txt` in the same folder.
- **"back to the game's own controls":** an error in our controls. The battle goes on normally.
- **The controls get in your way:** press F10 until it says "off".
- **The game crashes:** note what you were doing and what F11 said. Then turn the module off in the launcher; it changes no game files and no saves.

#### What the first test showed (0.5.2, 2026-12-25, level 0)

- Overheads got through. The guard was asked to go up in time, up to 0.7 s before the hit, but the engine kept the side it already held. Ten times it was asked for another side while it was held, and it never moved. Both times when an attack key had just let go of it, it moved at the next tick. So left and right were caught just as badly; overheads only came first.
- The player couldn't move the guard himself: while locked on, the mouse did nothing to it below level 3, and only left and right above.
- Fixed in 0.6.2. Every sweep from level 3 on would have failed for the same reason.

### Build and check

```powershell
dotnet run --project Combat\tests
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\build.ps1
dotnet run --project Combat\check
powershell -NoProfile -ExecutionPolicy Bypass -File Combat\check\load-check.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\patch-check.ps1 -ModDll Combat\build\OverhaulCombat.dll -Steps "OverhaulCombat.KeyFilter.Apply,OverhaulCombat.PlayerControls.Apply,OverhaulCombat.Guards.Apply,OverhaulCombat.GuardDirection.Apply"
```

- `tests`: the rules alone.
- `check`: what the built bridge publishes, with and without Damage, and together with the Damage build on this PC. Also the guard's turning, and the layouts of the breath bar and the dot against the real widget classes.
- `load-check.ps1`: loads the contracts from a copy of the module folders on .NET Framework, which the game runs on too.
- `patch-check.ps1`: the patches attach to the real game libraries.

### Open for 0.17.0

Begun on the branch `combat-0.17.0` (heavy armour), and paused until the owner has played 0.16.6.

1. **The simulation must use real axes.** It tries a two-handed axe of 3.0 kg, which the game doesn't have. Of the game's 22 the middle one weighs 1.5 kg and the heaviest 2.0 kg. In Damage's model the middle one wins about 45 to 50% against a sword at skill 150, in light armour and mail (`Damage/DESIGN.md`, commit `f2029c2`). So the weapon table in section 3 is probably too hard on it.
2. **Breath of two-handed blows: this file and the code disagree.** The table in section 6 says less per kilo in two hands, but `Swings.Cost` charges 1.3 times as much (`Tuning.LoadTwoHanded`, the number for how hard such a blow is to block). Find out how it got there, decide which is meant, and try it without: Damage's model then puts the middle axe at about 55%. Axes get neither faster nor harder.

## 12. Decided by the user, 2026-12-23

1. **Guard direction.** *Replaced on 2026-12-26: only his hand turns it, see section 2.* While locked, the guard turns by itself to meet the locked enemy's swing, and only his. Others can still hit you.
2. **Weapons without a stab.** Wheel up is a bash.
3. **Breath.** There is a breath bar, as in section 6.
4. **Keys.** Q locks on, Left Shift sprints.
5. **Quick step.** On space only while locked on; otherwise space jumps. Section 9 is the starting point.

**Added by the user later the same day** (`REQUEST.md`), built as in section 5: stabs need a timed movement of the guard across, changing sides takes time by weapon, and distance is hard to close.

My own choices within all this, open to change after the first test: right mouse and a flick to sweep; a shield stops stabs and covers while it turns; the chances for soldiers; the shorter step at the enemy; no direction means a step back; no jump while locked; a shield bashes after a step even when the weapon could stab.

## 13. Committed attacks

The user's rule (2026-12-23, `REQUEST.md`): some lock-in for attacking, parrying and changing guard. An attack has a short wind-up by weapon in which the aim can move; letting go freezes you into it, so an overcommitted stab can be sidestepped.

```
 press ─► WIND-UP ─────────► RELEASE ───────────► RECOVERY ─► free
          aim and lock-on     facing frozen,       stands still,
          still turn you;     only forward,        no guard,
          right mouse         no guard,            no attack
          takes it back       no way back
```

- **For everyone on foot with a melee weapon,** player and soldiers. Riders have only the wind-up, because their facing also steers the horse.
- **No holding (from 0.16.3).** The owner, 2026-12-26: "We should also prevent attack holding, a swing is a swing, not an endless hold." One press gives one swing. It goes at the end of its wind-up, whether the button is still down or not, never sooner. Its side is fixed as the wind-up starts: choose it with the mouse before or with the press. A button that stays down gives no second swing. On foot and mounted, player and soldiers, swings and stabs. Bows, crossbows, thrown weapons and couched or braced lances keep their way (`Fighter.Couches`). Blows inside a hold keep theirs. Off with `Choices.SwingsGo`, or when F11 turns the commitment off. Rules in `Rules/OneSwing.cs`, riders in `RiderSwings.cs`.
- **Taking it back.** As before: right mouse in the wind-up. Soldiers do it only for a reason of ours (`IFocus` or `IGuardIntent` asks for defence only, or he sees a blow coming), once; the engine's wish to guard no longer counts (0.16.5). For both it costs half the blow's breath (`OneSwing.TakenBackCosts`) and 0.6 s before the next swing (`TakenBackRests`), both **UNDECIDED**, and the player's button must come up. Being hit or grabbed in the wind-up costs nothing extra.
- **A man on the ground** (from 0.16.3, when Damage says he is down): a soldier on foot whose target lies there stabs down at him, or swings from above when his weapon has no stab. He begins only where that reaches: arm and weapon must go 1.1 m down (**UNDECIDED**, `StepIn.DownBelow`). He steps in first, also from standing, as near as bodies allow, 1.11 m for an axe. The player's step does the same; his side stays his own. Whether such a blow really touches a lying man only the game can show.
- **When soldiers begin.** The engine lets them raise their weapon far off and wait with it. They can't wait any more, so they begin only when their man will be in reach as the blow lands: his distance, less the step and what the two close in during the wind-up and the swing (0.27 s for a fresh sword), with 0.2 m to spare, 0.6 m for riders (**UNDECIDED**). Not for men sent against a gate or wall. Only a battle can show whether riders time it well.
- **Same rules for both** (0.16.5; the owner, 2026-12-27: "both human and AI should be playing on the same rules"). A soldier's wind-up ends in a swing or is taken back; he can't keep it up. The log gives the length of each one, and a line that sums them up.
- **Which side** (0.16.5; the owner: "There needs to be more of a deadzone between handling which side you turn into"). The mouse must turn 60 units clearly one way, 1.4 times as far as the other way, before a swing or a block changes its side; 25 are enough to confirm the side he has. In between, the side stays (`Choices.SideTurns`, `SideBorder`, **UNDECIDED**). A clear flick still counts at once.
- **The initiative** (0.16.5; the owner: "a good timed block should give initiative to theblocker and not allow continual combos"). After a short block that stopped the blow, the attacker can't begin another for 0.8 s; after one that was as hard to stop as can be, or only just stopped, half of that; after a parry he stands open as before (`Choices.StoppedRests`, `HardRests`, **UNDECIDED**). The blocker may strike at once and gets a little breath. Soldiers use it: 80% of them at skill 300, fewer below. Others learn it from `IInitiative`; it doesn't make the attacker open in `IReadiness`. A blow already on its way, or by a third man, isn't stopped. Rules in `Rules/FirstBlow.cs`, game side in `Initiatives.cs`.
- **Release.** Lock-on stops turning you too. The camera may move on. You can carry the attack forward, not sideways or back.
- **Recovery** starts when the engine ends the swing. It is 1.6 times longer when the attack met nobody, neither body nor guard. Being struck ends it: that is penalty enough.
- Nobody stays frozen in one swing longer than 1.5 s, whatever the engine shows.

**Faster swings, and skill (0.16.5).** The owner, 2026-12-27: "The speed of the swing itself I think should be faster, your ability to combo, or time to start a swing and time to recover should change based on your skill. Swings shouldn't be slow lumbering move throughs." All numbers **UNDECIDED** (`Choices.SwingFaster...`, `Tuning.WindUp...`, `Recover...`).

- **The swing itself,** from release to its end, is 30% faster than the game's for a sword or lighter, 20% for the heaviest (`Swings.Quick`). Skill moves that by 4% either way, no more.
- **It hits no harder.** The speed goes to the engine through `ICombatPace`; the game's formula for the harm doesn't read it, for swings and stabs alike (checked offline up to 1.5 times; only the weapon's own speed raises it, with the square). `IBlowStrength` follows from breath alone, and our strain on a guard has the speed-up taken out.
- **Skill** changes the wind-up, 35% longer without and 35% shorter at 300, the recovery, 25% either way, and how many blows he links. Always the skill of the weapon in hand, the same for player and soldiers. What branches and knacks add comes from `IFighterSkills` (`WindUp`, `Recovery`), which we claim; it is 0 so far.

| Seconds, fresh, on foot | Skill | Wind-up | To the contact | Start to contact | the same without breath | Recovery after a hit / a miss |
|---|---|---|---|---|---|---|
| dagger | 0 | 0.21 | 0.28 | 0.48 | 0.59 | 0.11 / 0.31 |
| dagger | 100 | 0.17 | 0.27 | 0.44 | 0.54 | 0.10 / 0.27 |
| dagger | 200 | 0.14 | 0.26 | 0.40 | 0.48 | 0.08 / 0.23 |
| dagger | 300 | 0.10 | 0.26 | 0.35 | 0.42 | 0.07 / 0.18 |
| sword | 0 | 0.41 | 0.28 | 0.69 | 0.87 | 0.25 / 0.69 |
| sword | 100 | 0.34 | 0.27 | 0.61 | 0.77 | 0.21 / 0.60 |
| sword | 200 | 0.27 | 0.26 | 0.53 | 0.66 | 0.18 / 0.51 |
| sword | 300 | 0.20 | 0.26 | 0.45 | 0.56 | 0.15 / 0.41 |
| great axe | 0 | 0.54 | 0.29 | 0.83 | 1.06 | 0.33 / 0.93 |
| great axe | 100 | 0.45 | 0.28 | 0.73 | 0.93 | 0.29 / 0.80 |
| great axe | 200 | 0.35 | 0.28 | 0.63 | 0.79 | 0.24 / 0.68 |
| great axe | 300 | 0.26 | 0.27 | 0.53 | 0.66 | 0.20 / 0.56 |

The engine needs about 0.24 s to draw any weapon back (shortest in the logs), so a dagger's wind-up, and a master's with a sword, really last that long. "Start to contact" is what a man has to see a blow and block it.

**Can a stab be sidestepped?** The quick step sideways covers half a metre in its first 0.05 s, more than half a man's width. Walking sideways at 3 m/s takes about 0.12 s for that. The time from release to hit is the engine's, so only the game can say whether walking is enough.

**Guard changes and parries**
- A guard on its way to another side gets there first. An attack pressed meanwhile waits for it, 0.45 s at most. A feint can't call the turning guard back halfway.
- A parry that met nothing leaves you open for 1.1 s: no guard, no attack, no step. You can still turn and walk.
- Pressing right mouse while the locked enemy is stabbing is no parry but the start of a sweep, so it leaves no opening. With a shield it is still a parry.
- Soldiers' missed parries are the engine's business and stay as they are.

**Checked against the older rules**

| Older rule | Now |
|---|---|
| Right mouse cancels a readied swing | Only in the wind-up |
| A stab is remembered for 0.45 s during a swing | Stays, and follows the recovery. A swing pressed while frozen is remembered as long. |
| A parry click during the quick step cancels the attack after it | Stays: that attack hasn't begun |
| Quick step, jump, kick, sprint | Not while frozen or open |

The numbers and the rule about moving forward are ours. So is leaving riders' facing free.

### The step with a blow (0.9.0)

The user, 2026-12-26: "We need troops to be able to take a quickstep forward when swinging while moving towards someone". All numbers **UNDECIDED** (`Choices.StepIn`, `Tuning.StepIn...`).

- **When (changed in 0.11.1):** before the release, at the end of the wind-up: 0.25 s of step and 0.05 s of standing still, then the blow goes. When the wind-up is shorter or the blow was held drawn, it waits for the step. The way is fixed as the step begins, so it can be seen and dodged. If he takes the blow back or is hit, the step ends. In 0.10.0 the step came with the release, and in the user's test (2026-12-25) none of 7 such blows touched anybody, one after a step of only 0.09 m, while 32 of 34 without a step did. Placing the body anew (`TeleportToPosition`) during a release seems to make the engine lose the weapon for the rest of the swing. The log now tells of every blow with a step, and why one met nothing.
- **Who:** if he is on foot, faces the man and moves towards him, and the step brings him into reach. The player's forward key counts as moving. Player: the locked man, else the nearest in front (`Choices.PlayerStepsIn`). Soldier: his target.
- **How far:** as far as needed, at most 1.0 m, less when exhausted, in 0.25 s. Reach is weapon length + 0.7 m. The step ends at 90% of that (85% until 0.16.0), never under 1.2 m from middle to middle: 1.44 m with a 0.9 m sword, 2.4 m with a 2 m spear. **Axes, maces and hammers end at 95% (from 0.16.3, UNDECIDED, `Choices.StepEndsAtHead`),** 1.43 m for an axe of 0.81 m: in the owner's duel such an axe hit with its handle from 1.12 to 1.31 m and with its blade from 1.35 to 1.53 m. Which weapons those are comes from their own data: they can swing, and the head begins in the outer half. From 0.16.5 their step also counts what the other comes nearer, and stops at 1.4 m or more (`Choices.HeadKeepsOff`, **UNDECIDED**), unless the weapon is too short for that; nobody walks nearer than that during such a swing.
- He is placed bit by bit (`Lunge.cs`) and stops short of friends, enemies and walls. His own feet stay still meanwhile, and his facing is frozen as in any blow.
- **Cost:** 8 breath a metre. After a miss he recovers 0.2 s a metre longer.
- **Others:** Battle AI reads both numbers from `IStepIn`. `IStepAttack` starts a soldier's blow from that far; off (`Choices.SoldiersStepAttack`) until the log shows that soldiers don't do so by themselves.

### Soldiers' sprint (0.9.0)

`ISprint.TryStart(agent, seconds)`, asked again while it should go on; at most 2 s at a time. 8 breath a second while he really moves. 30% faster, less when he has under 35 breath, 9% when completely exhausted. It is never refused for tiredness, but for 1.5 s after a hit. A blow, a hold, a horse or a fall ends it. We raise his top speed through Damage; Battle AI still has to give him the full step.

**Who moves a soldier:** Battle AI chooses his pace with a smaller step, each tick. Combat only takes steps away while he recovers, stands open, or is in a hold, or while our own step carries him. Nothing of either stays, so nobody is left slow.

## 14. Grappling (built in 0.7.0)

The user's words are in `REQUEST.md` (2026-12-23), and those about fighting with the weapon in a hold in `RULES.md` (2026-12-24). The rules are in `src/Rules/Grapple.cs` and tested offline. The engine side is `src/Grappling.cs`, on from the start of a battle. The numbers are ours, for a first try. **UNDECIDED** marks a setting in `src/Rules/Choices.cs` or `Tuning.cs` that waits for the user (section 16).

### The hold as a contest

The user's brief of 2026-12-26 replaces what happens *in* the hold: both men attack and defend at once, control goes back and forth, and enough of it allows blows, then a takedown. Reaching and closing the hands stay as they are. The rules are in `src/Rules/Contest.cs`, tested in `tests/ContestTests.cs`. The game side is `src/Contesting.cs`. **A battle starts with the older hold described below; the first F11 switches to this one,** and its name is shown. The user, 2026-12-26: "behind a dedicated F11 test level so existing combat testing remains available". Only one of the two is ever active. Not tried in the game yet. **Every number is PROVISIONAL** and in one block of `Tuning.cs`.

- **Eight directions,** read like a plan of the ground. WASD is where a man pulls away to, the mouse where he follows the other. What is right for one is left for the man across from him; back is away from him.
- **Following** the other's direction gains 0.65 control a second between equally strong men, one step beside it 40% of that, further off nothing. A man who doesn't pull away at all is followed at 70% whatever way the mouse points. Strength (body, athletics, breath, wounds) makes that 0.5 to 1.8 times as much. When nobody follows, control slips back to even.
- **Both at once:** the difference counts. Changing direction costs 2 breath and works only every 0.4 s, so jumping between two keys can't be used to escape. Struggling costs 2 breath a second.
- **Tier I from 35% control:** he strikes with one hand (bare hands punch, blunt weapons hit the head, blades stab or cut), or wrenches at the other's weapon. A blow costs him 8% control, a failed try at the weapon 6% and 6 breath; wrenching it away gains him 15%. A tier is lost 12% below where it was gained.
- **Long weapons are a handicap** (the user's idea): a man with one gains control more slowly, 30% less at 2 m, nothing less with a dagger or bare hands. And they are lost more easily.
- **Wrenching a weapon away:** never a dagger, a sword at 18%, a blade of 1.5 m at 39%; two hands on it make it harder, strength counts.
- **Tier II from 75%:** the takedown takes 0.8 s and 15 breath. Then he sits on him and strikes until his breath is gone, or gets off. Sitting costs 3 breath a second. The man below can do nothing yet: escaping is for later (the user).
- **Letting go:** whoever isn't held tight may. Without a decision it ends after 15 s. A third man's hit, a death, or no room ends it at once, and nobody stays bound.
- **Soldiers** follow a new direction after 0.60 s (skill 0) to 0.25 s (skill 300) and go wrong by one step in 45% to 10%; when tired they are slower. With the upper hand they go for the takedown six times in ten, otherwise they strike.

**Keys in this hold.** WASD pull away, the mouse follows (it is a stick: it stays where it was moved). With tier I: left mouse strikes, wheel up stabs, right mouse wrenches at his weapon. With tier II: middle mouse brings him down. C lets go, or gets off him. The camera stays on the man he holds. Space, kick, weapon changes, ordinary movement and attacks do nothing.

**The display** is the Assets agent's (U7), fed only with values of the running contest (`src/GrappleHud.cs`): left the gold arrow, where he pulls away to, and the mouse; right one's own direction; in the middle the control, with marks where tier I begins and tier II at the end; below, what each key does now. On the mount the bar is the breath of the man on top. If it fails, the hold goes on without it.

**Battle AI's wishes** (`IGrapples`, unchanged): *LetGo* and *PushOff* mean "I want out", *Throw* is the takedown, whose `ThrowChance` is 1 with tier II and 0 before. *Attack*, *PullIn* and *Defend* leave him to Combat's rule for soldiers, which also decides when to wrench. The contracts need no change.

**Animations** (2026-12-26). The game can load none of the Assets agent's as they are: the grab (A9) and the held strikes (A15/A16) are Blender files without exports, only the hold (A10) has an FBX and a `.pose` for each man, and the takedown and mount don't exist. An FBX needs the Modding Kit; a `.pose` needs a whole-body loader, and writing the whole body tore weapons and gear off in Dodge Test up to 0.3.7.

**The hold's animation, A10** (`src/HoldClip.cs`, `Features.HoldClips`, from 0.16.1). When the module OverhaulAnimations is on and has both halves, both men play them as whole-body actions; whoever comes back from a blow joins in where the other is. A blow, or being hit, takes a man out of it for as long as it lasts. One man alone never plays it. Without the module, everything is as before and the hands below are used. The clips are fitted to the game's skeleton offline; **the import into the game's format waits for the owner, because the kit's editor opens only from the game's menu** (`animations/README.md`). Never seen in the game.

**TEMPORARY: the hands** (`src/HoldPose.cs`, `Features.HoldPoses`). The engine's own arm control puts each man's free hand on the other's weapon wrist and leans his arms the way he follows. The engine still poses the body, so weapons and gear should stay on. During a blow it lets go, and the engine's own attack plays. **Unproven**; the log says how often the engine took it and how far the hand was from the wrist. The feet don't shift yet, and the grab has no movement but the lunge.

**TEMPORARY: takedown and mount have no animation.** The man below is knocked down through Damage's `IKnockDowns`, and again whenever he gets up; the man on top kneels in front of him. Without Damage the man below only staggers. Blows are the engine's own attacks from there, or Damage's hold hit when the engine doesn't hit.

1000 simulated holds each (`ContestTests`), sword and skill 100 unless it says otherwise:

| | He who took hold mounts | The held man mounts | Nobody | Length | Blows by each | Weapons lost |
|---|---|---|---|---|---|---|
| Equal swords, skill 100 | 20% | 22% | 58% | 14.4 s | 2.3 and 2.3 | 0.00 |
| Skill 250 seizes 50 | 64% | 11% | 25% | 12.1 s | 6.8 and 0.8 | 0.04 |
| Skill 50 seizes 250 | 10% | 64% | 26% | 12.5 s | 0.7 and 6.5 | 0.05 |
| 110 kg seizes 75 kg | 92% | 1% | 7% | 9.3 s | 7.4 and 0.1 | 0.32 |
| Dagger seizes a spear | 39% | 14% | 47% | 13.3 s | 3.8 and 1.7 | 0.71 |
| Mace seizes a sword | 29% | 16% | 55% | 14.4 s | 3.1 and 1.7 | 0.00 |
| Spear seizes a dagger | 11% | 36% | 54% | 13.7 s | 1.4 and 3.3 | 0.68 |

### Can two bodies be held together?

**Not convincingly with what the game has.** Of the 5,232 action names in the game's data, none is a grab, a clinch, a wrestle or a throw for two people. What there is:

| Needed | The game has | Verdict |
|---|---|---|
| Two men kept at arm's length, face to face | `SetTargetPositionAndDirection` holds a man to a place and a facing. The game does so for everyone, the player too, who works a siege engine (Code) | Probably works. Whether it still holds, and looks right, when we move the place each tick: unknown |
| Hands on the other man | `SetHandInverseKinematicsFrame` puts both hands on a point we choose, each tick. War Sails uses it for rudders and oars (Precedent) | Possible. Never seen with a weapon in the hand, or on a moving man |
| Grabbing, holding, struggling | Nothing. Nearest: a hug from the character screen, pushing a ladder | **Missing: needs new animations** |
| Being pushed or pulled | `act_stagger_*` in four directions and three strengths (Precedent) | Good enough |
| Being thrown | Damage's `IKnockDowns` makes him fall by the game's own falls | Good enough; the thrower has **no throwing movement** |
| Rapid dagger stabs | The normal and "quick" stab | Usable, if the engine lets him stab this close |

**So it is a plain hold.** Everything around it is built. The hold itself shows two men close together in their usual stance; hands on each other are left out of this first version. New animations need the game's Modding Kit, a download the user has to agree to.

**The first test decides:** if two men can't be kept together, or it looks poor, that and the animations come before anything else is added.

### Key

**C.** In the game's key lists nothing in a battle on foot uses it (Code). It opens the character page on the campaign map and changes the camera while steering a ship, both of which are elsewhere. Our key is read only on foot, with a melee weapon or bare hands.

### How it goes

```
 C, enemy within 2.2 m
   └► REACH 0.30 s ─► seized? ─ no ─► OPEN 0.6 s, 10 breath
        committed      │ yes
                       ▼
                 COUNTER WINDOW 0.25-0.45 s ─ he presses C ─► both free, the attacker staggers
                       │ no counter
                       ▼
                     HOLD, 4 s at most ─► push off · pull in · throw · stab · time up · third man
```

- **Reach** is a committed attack like any other (section 13): facing frozen, no guard, no way back. A step or a walk to the side makes it miss: at the end he must be within 1.5 m and 35° of where the hands go.
- **The lunge** (**UNDECIDED:** `Choices.GrabLunge`, up to 1.0 m; 0.8.0). In the first battles (2026-12-25) the reach was 1.2 m, and in 209 melee hits no two enemies were ever closer than 1.11 m, where the engine keeps bodies apart; 22 of 32 presses found nobody and 4 of 6 grabs missed. Now the player can start from 2.2 m and lunges to 1.2 m from him. The hands close after 0.30 s, plus 0.15 s for each metre. The direction is fixed at the start, so a step back or aside still helps. It costs 10 breath a metre, and 10 more on a miss. He stops short of other men and walls. Soldiers use their hands' reach without a lunge (`Choices.SoldiersLunge`), since Battle AI brings them close first.
- **Whom:** the locked man if he can be reached, else the nearest in front who can. The message says why not, once in 2 s; the log has every press with distance and angle.
- **It beats a held guard,** a shield too. That is its place in the fight: guard stops swings, a sweep turns stabs, distance and attacks stop grapples. A blow that lands during the reach ends it.
- **A timed parry turns the hands aside:** a right click within the ordinary parry window before they close. The first click counts, and he who reached stands open for 0.6 s. **UNDECIDED:** `Choices.ParryStopsGrab`. A push that makes him stagger ends the reach too. Soldiers counter instead of parrying a grab.
- **He can counter** when he isn't attacking, recovering or stepping, as the user asked. The window opens as the hands close, and is 0.25 s long, 0.45 s at skill 300. A press up to 0.10 s before counts too. Only the first press counts, so tapping the key doesn't help.
- **Soldiers counter by skill:** a chance, and a reaction time. It runs from the start of the reach when he sees it coming, else from the moment the hands close. So a recruit who is seized from behind is always too slow, a master isn't.

| Weapon skill | Chance to counter | Reaction |
|---|---|---|
| 50 | 25% | 0.42 s |
| 150 | 45% | 0.35 s |
| 300 | 75% | 0.25 s |

### In the hold

Both keep their weapon, neither can hold a guard, step, swing freely or change target. Each can do the same things:

| Input | Does | Costs |
|---|---|---|
| **Forward** | Pushes him back a pace, both together. Held for 0.8 s it pushes him off: both free, he staggers | 8 breath a second |
| **Back** | Pulls him along: away from his friends, or into a comrade's reach | 8 breath a second |
| **Space** | Tries to throw him | 20 breath |
| **Wheel up** or left mouse | The weapon's own attack in a hold | By weapon |
| **C** | Lets go. Only for the one who took hold; the other must push himself free, throw, parry, or wait | Nothing |

When both push or pull, the difference in strength decides. Two equal men who push each other get nowhere. A throw or a blow is committed: until it is over he can do nothing else, not even parry. A throw takes 0.4 s.

**The throw: your strength against his breath,** as the user asked.
- **Strength** = weight with armour × athletics, times the breath you have left (half of it still counts when empty). In the campaign a hero's **Vigor** adds or takes up to 15%. Ordinary soldiers have no attributes in this game, so athletics and weight stand for them.
- **His stand** = the same for him, but breath counts more, and he starts with a 30% advantage.

| Situation, otherwise equal | Chance |
|---|---|
| Both fresh | 29% |
| He has half his breath | 59% |
| He is out of breath | 90% |
| Both have half | 34% |
| Athletics 250 against 50, both fresh | 64% |
| Athletics 50 against 250, both fresh | 10% |
| Athletics 50 against 250, he is out of breath | 75% |
| Hero with Vigor 10, both fresh | 40% |
| 80 kg against 110 kg, both fresh | 10% |

- Never below 10% or above 90%.
- **It works:** he falls (`IKnockDowns`, about 2 s), and you are free. Without Damage he only staggers.
- **It fails:** the hold breaks, you stand open for 0.6 s and the breath is gone. So wear him down first.

**It ends by itself** after 4 s, when either man falls or dies, when they are pulled more than 1.9 m apart, or when a wall or a drop has been in the way for 0.4 s. Both then stagger back a step, and neither can be seized again for 2 s. A throw or blow already on its way is still settled. An exhausted man can be seized, and can seize: that is the best moment to throw him.

**Running out of breath doesn't end it.** The user, 2026-12-25: whoever is exhausted can still do everything, also in a grapple, only less well. An exhausted man still pushes, pulls, throws and strikes, but weaker and slower. His grip is weaker too, so he is pushed off more easily. He has less time to slip out and to parry. The older rule, in which an empty bar ended the hold, is kept as a setting (`Choices.HoldEndsWhenEmpty`).

**A third man** may hit either of them. A hit that hurts breaks the hold, and the one who was hit staggers. So grappling is good alone and dangerous in a crowd. Battle AI suggests that at most two soldiers strike at a held man; whether that applies to the player too is the user's choice.

**Not on horseback, not in water, not on ladders,** and one man holds one man.

### Weapons in a hold

| Weapon | Its attack |
|---|---|
| Dagger | A stab every 0.35 s, 6 breath, can't be lost |
| Sword | A stab every 0.54 s, 7.6 breath, lost 18% of the time |
| Great axe | A swing every 0.84 s, 8.2 breath, lost 14% |
| Spear | A stab every 0.84 s, 10.8 breath, lost 31% |
| Bare hands | A punch every 0.45 s, 4 breath |

- **One rule for every weapon** (the user, 2026-12-24): he swings or stabs at the face with what he holds. Speed follows from the weapon's own wind-up and recovery, and each metre above 0.6 m makes it half as slow again.
- **Parry:** a right click within **0.10 s** before it lands (0.15 s at skill 300). One click, one blow; clicking again within 0.3 s doesn't count. A parry gives 10 breath back. Two in a row break the hold, and the one who struck staggers. A soldier parries 15% of blows, 55% at skill 300.
- **Three sides here too** (the user, 2026-12-25). A swing comes from the left, the right or above: the way the player last moved the mouse, a soldier's by chance. The parry must be on that side. By `Choices.Guard` the guard follows the blow by itself, and then only the moment counts, unless he put it on a side with right mouse and the mouse. A stab has no side, only the moment.
- **Losing the weapon** (the user: longer ones go more easily). **UNDECIDED** when and how often. Built: the parry that breaks the hold can wrench it away. "Lost" above is that chance between equal men: nothing up to 0.6 m, 60% at 2 m, times 0.6 with two hands on it, and more against a stronger man.

Damage has already prepared for this: at 0.5 m a dagger does its full damage, a sword about a fifth, the rest next to nothing.

**How a stab reaches Damage** (agreed with Damage, in this order; both are built). Our rules say when a blow lands and whether it was parried. The engine is asked for the attack as the blow starts, and stopped if it is parried. If no hit of its own comes within 0.5 s after our moment, the second way is taken; after three attacks without any hit, at once. **Damage keeps its side of the second way switched off** (`HoldHits`) until the first has been tried, so then blows do nothing. The log counts them.
1. *First choice:* ask the engine for a real quick stab. It then runs through the normal hit, Damage's rules and our `IHitDefence`.
   - **To test at 0.5 m:** the stab must also **hit with the point**. Otherwise the game keeps only 15% of its force and Damage makes it a blunt bump. The column "point" in Damage's `hits.csv` shows it.
   - If it says False there, either Damage makes an exception for short blades in a hold, and we must tell it who is in one, or we take the second way.
2. *Second choice:* the contracts `IHoldHits.TryStab` and `IHoldSwings.TrySwing` (victim, attacker, `HoldTarget`). Combat says **that** a blow got through, Damage alone what it does; it reads the weapon from the attacker's hand and counts the stabs of a hold itself.

### Space has three meanings

| State | Space |
|---|---|
| In a hold | Throw |
| Locked on, free | Quick step |
| Otherwise | Jump |

One state decides, in this order. After a hold ends, space does nothing until it has been let go once, so a late press never turns into a step or a jump.

### Soldiers

When to grapple, and what to do in a hold, belong to Battle AI, through `IGrapples`. From its first wish in a battle on, it decides alone. Until then a cautious rule of ours does (`Choices.SoldiersGrab`, **UNDECIDED**; agreed with Battle AI):
- **He may grab** only an enemy who has just opened himself or is exhausted; and only if he isn't exhausted or badly hurt himself, no second enemy is within 3 m, and he is neither in a tight line nor mounted.
- **He does it** if he has a dagger, the enemy is heavily armoured, or the throw is likely (50%).
- **In the hold** he throws when that is likely, else stabs with a dagger, else pushes. If a second enemy comes or he is exhausted he gets out.
- **When armour stops his blows he reaches for the man** (**UNDECIDED**, from 0.16.2; Damage must be on, which says after each blow whether armour stopped it). With a sword or dagger one stopped blow is enough, with a hammer, a heavy axe or anything in two hands it takes four in a row (`Choices.StopsToGrab`, `StopsToGrabHeavy`; 0 = never). The enemy needn't be open, only not striking. He lunges, waits 6 s instead of 12 s after a failed try, and throws from 20% on (`StoppedLunges`, `StoppedRest`, `StoppedThrows`). The other conditions above stay: never with a second enemy near, never exhausted. A wound, another enemy or 10 s start the count again. *Simulated with Damage 0.20.0's rules, tier 5 swords in tier 5 armour, skill 250, one against one:* before, nobody ever tried, because a sword fights at 1.54 m and a grab without the lunge reaches 1.5 m. Now each man tries every 16 s (older hold; 48% get hold, 7% throw him) or every 27 s (newer; 33% and 4%). **It doesn't end fights sooner:** half are over in about 43 s instead of 34 s with the older hold, because most holds end with both on their feet. Two who both wait for the other do finish more often.
- **One against many stays possible** (**UNDECIDED**): one soldier at a time reaches for a man. After a failed try or a hold no soldier grabs that man for 6 s (`Choices.GrabRest`), and the one who failed tries nobody for 12 s (`GrabRestOwn`). That holds for Battle AI's wishes too, not for the player.

He counters, and parries blows, by a chance.

Breath in a hold is his own from the battle, since exhaustion is on with it; his wounds then take from his strength, like the player's. If exhaustion is switched off, he gets a bar for as long as the hold lasts, which starts lower the more he is wounded. **UNDECIDED:** `Choices.Wounds` can make them take a soldier's strength, or both.

### When the strength branch arrives (UNDECIDED)

For whoever connects these rules to the game. It follows Skills' suggested answer (`Skills/DESIGN.md` §13, question 12), which the user hasn't decided.

- Until then **Vigor keeps counting** in the throw, as above.
- When holds start to use the strength branch, do both in **one step**: claim `SkillEffect.HoldForce` through `IFighterSkills.Claim`, and stop counting Vigor in the throw. If Vigor stayed, strength would count twice (the perk Strong gives a point of it). If it went earlier, throws would be weaker in between.
- To stop counting it, pass no Vigor to `Wrestler` (below 0, as for every soldier). Put that behind one setting in `Choices.cs`, so that it is easy to switch, and keep it in line with Skills' `VigorLeavesThrow`.
- Skills doesn't publish `IFighterSkills` yet. Without it, claim nothing and leave Vigor in.

### How it is built

- **Rules** in `src/Rules/Grapple.cs` and `SoldierGrab.cs`; the engine side in `src/Grappling.cs`, with its own switch in `Features.cs`.
- **Keeping two men together:** both get a place and a facing each tick (`SetTargetPositionAndDirection`), 1.15 to 1.25 m apart, since bodies stop each other at 1.11 m. The log has how far apart and how far off their places they really were.
- **Their input** is ours while it lasts: the player's after his controller, soldiers' through `OnAIInputSet`.
- **Combat must load after Battle AI.** Both change a soldier's input in `OnAIInputSet`, and the later one wins. Battle AI's `SubModule.xml` (0.2.0) asks for that order. If it comes out wrong, a message says so once the test level reaches committing.
- **It always ends** the same way, in `Release`, which gives both men back: death, falling, mounting, water, running away, another weapon, too far apart, no room, a third man's hit, the test level, our controls going off, the end of the battle, or an error. The log says for each man whether the engine let him go.
- **Left out of this version:** hands on the other man, Vigor in the throw, being pulled into someone's reach on purpose.

### Only the user can decide

1. New animations, which need the Modding Kit, or a plain hold with what the game has. *Suggested: test the plain hold first.*
2. May others strike a man who is held, the player included? *Suggested: yes, at most two soldiers at once.*

## 15. Archery (rules written, nothing in the game yet)

The user's words are in `REQUEST.md` (2026-12-23): the arrow is live once nocked and shakes, more wildly at low skill, and it tires faster. Accuracy is rough except for skilled shooters or in mass. The first distances are the manager's (`RULES.md` section 8); the other numbers are ours, for a first try. The rules are in `src/Rules/Aim.cs` and tested offline; version 0.5.2 doesn't use them, so the first combat test is unchanged.

### The rule

**One movement decides everything.** The arrow, the aim and what the player sees move together, and the arrow flies where it points at that instant. No dice for the player.

```
 press ─► DRAW ───────► SETTLE 0.5-1 s ─► STEADY ──────────► FADING ─► out of breath
          arrow nocked:   shake sinks        smallest shake;    shake grows,   shake doubles
          shakes 2.5 ×    from 2.5 × to 1 ×  the moment to      up to 4 ×
                                             let go
 right mouse at any point: the arrow comes off the string, the breath is gone
```

| Bow skill | 30 | 100 | 200 | 300 |
|---|---|---|---|---|
| Hits a standing man half the time at | 15 m | 25 m | 45 m | 70 m |
| Shake in the steady moment (typical, each way) | 1.4° | 0.83° | 0.46° | 0.30° |
| How it moves | Jerky, 4 or 5 changes a second | | | Slow, one sway in 2 s |
| Steady moment | 0.3 s | 0.8 s | 1.4 s | 2 s |
| Breath: each draw, then each second at full draw | 5, 14 | 5, 11 | 5, 8 | 5, 6 |

- **Low skill can't be beaten by timing:** the arrow changes direction faster than a person reacts (about a quarter second). At high skill the sway is slow enough to read, so a good player shoots better than the table. That is the reward for skill, both kinds.
- **Too early:** the arrow is still wild. **Too late:** it is wild again, and the breath is gone for the sword fight that follows. Letting go before the full draw takes the arrow off the string. **UNDECIDED:** it could fly weakly instead (`Choices.LooseEarly`).
- **Breath is the same bar** as in melee (section 6). With a second between arrows, a beginner has 5 shots in a row, a master 8 (6 and 7 at skill 100 and 200). By our own breath costs; Gear's make it depend on the bow.

| Makes the shake worse | Times |
|---|---|
| Walking / running | 1.5 / 2.5 |
| Out of breath | 2 |
| Wounded arm | 1 ÷ fitness, from Damage |
| How heavy the bow is for him | 0.85 to 1.5, by Gear. Without Gear nothing |
| Horse: standing / trot / gallop | 1.1 / 1.5 / 2.2. Riding, and later the scout branch, takes away up to half of what is above 1 |

Crouching or standing still for a second: 0.85. A factor of 2 halves the distance in the first table.

**The bow, from Gear** (`IRangedWeapons.TryGetDraw`, passed on as plain numbers). Gear's figures for breath, the steady moment and the growth of the shake replace ours; the table above is what counts without Gear. Its *shake* is only a factor on ours, for bows. It follows the weight of the bow against what he can draw, and says little about skill itself. Hits on one man at 50 m, by what the shake follows (**UNDECIDED**, `Choices.Shake`):

| | Our skill table | **Both** (built) | Gear's figure alone |
|---|---|---|---|
| Skill 30, hunting bow (27 kg) | 9% | 10% | 23% |
| Skill 100, hunting bow | 21% | 27% | 34% |
| Skill 100, Noble Long Bow (72 kg) | 21% | 11% | 8% |
| Skill 300, hunting bow | 66% | 74% | 44% |
| Skill 300, Noble Long Bow | 66% | 68% | 22% |

With Gear's figure alone a master with a war bow would shoot no better than a beginner with a toy. The limits 0.85 and 1.5 keep skill from counting twice, because skill also makes a bow lighter to draw. They hold for the steady moment only. After it the limited shake grows as in Gear: shake × (1 + growth × seconds), 5 at most. How long the arrow takes to settle stays ours, by skill.

All skills here are the game's points, 0 to about 330, the same in Skills' and Gear's contracts, so nothing is converted. Above 300 nothing gets better.

### What it means in a battle

Our own calculation, for a man 0.5 m wide and 1.75 m tall who stands still, without a shield, at a correctly judged distance. A real battle will be worse for the archer.

| Skill | One arrow at one man: 20 m | 50 m | 100 m | 30 archers at one man, 50 m | One arrow into a dense block, 100 m |
|---|---|---|---|---|---|
| 30 | 37% | 9% | 2% | 3 hits | 19% |
| 100 | 61% | 21% | 6% | 6 | 30% |
| 200 | 88% | 45% | 18% | 14 | 44% |
| 300 | 98% | 66% | 34% | 20 | 49% |

The block is 10 m wide, seems 2.5 m tall to an arrow coming down, and is half gaps.

Average hits when 30 archers each shoot once, at one man / at the block:

| Skill | 15 m | 25 m | 50 m | 75 m | 100 m | 150 m |
|---|---|---|---|---|---|---|
| 30 | 15.0 / 15.0 | 8.2 / 14.4 | 2.6 / 10.5 | 1.2 / 7.6 | 0.7 / 5.7 | 0.3 / 3.4 |
| 100 | 22.5 / 15.0 | 15.0 / 15.0 | 6.2 / 13.7 | 3.2 / 11.2 | 1.9 / 9.2 | 0.9 / 6.4 |
| 160 | 27.3 / 15.0 | 20.8 / 15.0 | 10.8 / 14.8 | 6.1 / 13.7 | 3.8 / 12.0 | 1.8 / 9.1 |
| 220 | 29.3 / 15.0 | 24.9 / 15.0 | 15.0 / 15.0 | 9.5 / 14.7 | 6.2 / 13.7 | 3.2 / 11.2 |
| 300 | 30.0 / 15.0 | 28.4 / 15.0 | 19.9 / 15.0 | 14.0 / 15.0 | 10.1 / 14.8 | 5.6 / 13.4 |

The block never gives more than half, because the formula lets every second arrow fall into a gap. Shot one by one in the test, arrows that pass the first rank reach the next: at 100 m into four ranks, 31% (skill 30), 52% (100), 77% (200) and 93% (300) hit someone. The test prints the whole table for 1, 10, 30 and 100 archers.

- **Mass works without a special rule.** An arrow that misses its man still finds his neighbour.
- **What the game's archers have** (Data): bow 40 at tier 2, 70 at tier 3, 100 to 130 at tier 4, 130 to 160 at tier 5, 220 for a fian champion. So an ordinary tier 4 archer hits a lone man half the time at about 25 m, a fian champion at nearly 50 m.
- **To watch:** soldiers will empty their quivers for little at long range. Battle AI has to know the distance worth shooting at, and Gear plans limited stocks.

### Crossbows, thrown weapons, slings

| | Crossbow | Javelin, throwing axe, knife |
|---|---|---|
| Half the time at (skill 30 / 100 / 200 / 300) | 25 / 33 / 43 / 52 m | 8 / 12 / 18 / 25 m |
| Shake | Small and even; no steady moment to wait for and no fading | Settles during the wind-up, then stays |
| Breath | None to hold. Spanning a heavy one costs 10 | 6 a throw, 4 a second while held back |
| Walking | 1.3 ×; running 2.5 × | 1.2 ×; throwing on the run is normal |
| Price | The reload: long, and standing still for heavy ones (Gear) | Short reach, few of them |

- So **the crossbow is better in unskilled hands and the bow in skilled ones**; they meet at skill 180. The game already treats the crossbow as steady: in the custom battle it never gets unsteady (Code).
- **A throw is a committed attack** (section 13): once let go, facing is frozen, and a man who missed stands open.
- **Slings** follow the thrown row, but settle only while spinning, about 2.5 s as in the game now (Code).

### Can it be done?

| Part | How | Unknown |
|---|---|---|
| **The player's arrow moves** | We already sit in the two methods that turn the player (`ControlTick`, `LookTick`). We add the shake to where he looks. The engine aims the bow along the look, so arrow, hands and flight should follow by themselves | Whether the picture sways too. That is the honest version, and may make people sick at 1.4° |
| **It flies exactly there** | The game adds its own random spread (`WeaponInaccuracy` and the "unsteady" stats). For the player these must be 0 while our shake is on, and so must the separate penalties for moving and turning | Whether a stat of 0 really means none; that part is native |
| **If the two don't agree** | `Mission.OnAgentShootMissile` gets every shot's place, speed and direction **before** the missile is made (Code: checked). A patch in front of it can turn the shot. It is private to the library, and burning pots that are dropped also pass through it, so only real shots may be touched. Siege engines don't | Whether it runs on the main thread |
| **The crosshair** | The game's own opens and closes with its own error. It would show the wrong thing, so it goes, and a small dot shows where the arrow points | How to hide it: it is in a library we may not read yet |

**If the swaying picture is unpleasant:** the camera stays still, only the dot wanders, and the patch above sends the arrow to the dot. Then the arrow model on the bow is off by a degree or so, which hardly shows.

**Lock-on** stays a melee thing. With a bow in hand nothing turns the player.

### Soldiers

**No shake for each man, and no work for each shot.** The game already rolls a random spread for every shot from one number per soldier. We only choose that number, from the same table: his skill, his bow, on foot or mounted, moving or not, wounded or not. It counts as if he always lets go in the steady moment. Skill, bow and horse change seldom, and the game has its own stat for shooting on the move, so this costs a big battle almost nothing.

What has to go: the game gives AI bowmen four times the player's steady time (Code: checked, in the custom battle; the campaign has its own version, which nobody has read). It also adds separate errors for distance, for leading a moving target and for weather. Those are mistakes of judgement, not of the hand. They may stay, but then soldiers do worse than the table, and the table has to be tuned in the game with them included.

If the engine's number doesn't give the distances above, the patch on `OnAgentShootMissile` turns each soldier's shot by our own random angle. That is one small calculation for each arrow.

### Who owns what

| | Owner |
|---|---|
| The rule (skill, bow, state → size of the shake), for the player and for soldiers. It must be **one** formula, or the two drift apart | **Combat** |
| The player's shake, timing, breath and dot | **Combat** |
| The patch on `Mission.OnAgentShootMissile`, if needed | **Combat**; the manager enters it in `MODULES.md` first |
| Putting the number on each soldier: `WeaponInaccuracy`, the unsteady and movement stats, the AI's errors | **Damage**, which owns the stat models |
| What an arrow does when it hits, shields included | **Damage** |
| Draw weight, reload, kinds of arrow, stocks | **Gear** |
| When and how far soldiers shoot | **Battle AI** |

Contract, to be published by Combat and read by Damage like `ICombatPace`: `IAim.TryGetSpread(int agent, out float radians)`. It is in the contracts library; Combat doesn't publish it yet. `SpreadBook` keeps the figures. For the player it says **0**: his shake is real. Without Combat, the game's own archery stands. Without Damage, Combat can only do the player's half, and only through the patch.

`RULES.md` section 9 gives "spread of shots" to Damage. We suggest: Damage **applies** it, Combat says **how large** it is. Damage agrees; the interface still has to go through the manager.

**Settled with Damage**
- **Wounds count once,** in our formula. Damage drops its own rise for a weak arm whenever we give a figure.
- **Our figure covers** skill, the bow's weight, horse and riding, and wounds. Damage keeps the rest as a factor on top: perks, banners, and War Sails' penalties at sea. For the player that factor can't work on a 0, so at first his perks for accuracy do nothing. The Skills module will redo them anyway.
- **How far it is worth shooting** (a suggestion to Battle AI, which decides): as long as an arrow has an 8% chance, 30% for the last ones. At one man that is 87 m and 39 m at skill 100, at a block over 200 m and 102 m. **UNDECIDED.**
- **One figure per state for soldiers, not per moment.** On a horse it is the one for a trot. It is worked out again only when he mounts, changes weapon or is wounded. The unsteady and turning penalties go to 0 for them, the game's own penalty for moving stays.
- **The engine asks in two ways:** the stat, and the callback `Agent.GetWeaponInaccuracy` (Code, read by Damage). Damage answers both from our figure.
- `TryGetSpread` is safe on several threads, like our pace.
- **Never both ways at once.** Whoever's shots are turned by our patch keeps the game's stats untouched, or the spread counts twice. The patch then puts the arrow on our direction instead of adding to the game's.

### How it would be built

1. **A trial that changes nothing,** on its own F11 level: write down for each of the player's shots where he looked, where the arrow went, and the game's own aiming error (`CurrentAimingError`, `CurrentAimingTurbulance`, `GetAimingTimer`; Code). Then the same shots at a wall with all of the player's penalties at 0 (Damage sets them). If the arrows still scatter, the patch is needed.
2. The player's shake and breath, with both kinds of picture to compare.
3. The table for soldiers, with Damage. To check: 30 archers of a known skill against a standing line at 25, 50 and 100 m, counting hits.
4. Crossbows and thrown weapons, then horses. Draw weight when Gear has it.

The rules are in `src/Rules/Aim.cs` and the engine side in `src/Aiming.cs` (with `Features.Archery`), publishing `IAim` through `bridge/Bridge.cs` to `Damage` (where `Tuning.CombatAims` is on by default).

### Decided by the user, 2026-12-26

1. **Camera sway:** the camera/aim physically sways by skill, bow weight, movement, wounds and exhaustion, with zero hidden player spread via `IAim` -> `Damage`.
2. **Shooting stance & stamina:** bows, crossbows and thrown weapons require the `Q` shooting stance on foot at the reduced combat walk speed (crossbow reloading is allowed outside stance); drawing, holding and heavy crossbow spanning drain breath/stamina, and exhaustion slows bow draw speed and widens AI archers' `IAim` spread.

## 16. Options

### The stance: settled

The user, 2026-12-26: "why do we want to remove ready for engaging in combat?", then "have block or attack engage lock on if you're on foot". **The stance stays,** and either button takes it (section 2). Still ours to be judged in the game:

- **The 0.3 s** a button takes to get him ready.
- **One pace for the whole stance.** The three paces were tied to an enemy near the player; now the stance itself slows him, also with nobody around.
- **Q locks on to 35 m,** where it was 12 m before.


Asked for by the user on 2026-12-24: put out the logic and the possibilities, narrow down later. **Nothing here is decided, except where it says so.** *Built* marks the version in the rules; most others are a setting or a number away.

### Around a shield (for a later version, nothing built)

The proposal the user agreed to says a shield "can be hooked, bashed or grappled around"; today it only wears and breaks. **Suggested rules, UNDECIDED:**

- **Hooking it aside:** an axe or a hooked polearm, a swing that the shield stops while its bearer is tired or his shield is half worn, pulls it down for 0.6 s. Costs the attacker as much breath as a hard swing. Heavier shields and stronger men resist.
- **Bashing it:** a kick or a bash that meets a raised shield does no harm, wears it like two sword blows and makes its bearer unable to strike for 0.4 s. It is the answer of a man without an axe.
- **Grabbing around it:** a grab from the shield's side, or on a man whose shield was just hooked or bashed, can't be slipped out of. In the hold the shield arm counts as bound: he can't raise it, and it weighs him down.
- **Stabs from the front:** a shield covers one side and the middle, not all of the front. A spear or a sword's stab aimed past its edge gets through when the shield is on another side and still turning, or when he has just stopped another man's blow. In the simulated duels a spear never beats a shield, because every stab from the front is stopped.

### Grappling

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| How a hold looks | **A. A small trial with the game's own movements.** B. Wait for new paired animations. C. No holds, only a shove and a throw | A: ugly, but shows in five minutes whether it is fun. B: much work first. C: cheap, but not what was asked | A, then B if it is fun |
| What stops a grab | **A. Distance, a step aside, a blow, or a counter** (*built*). B. A raised shield too. C. A dice roll by strength | A: grabs answer a man who only guards. B: shields have no weakness up close. C: feels random | A |
| How to slip out as the hands close | **A. The grapple key in a short window** (*built*). B. Also a quick step. C. No counter, only the struggle | B: easier, one key less to learn. C: grabs become very strong | A |
| How the held man gets free | **A. Pushes off, throws, or parries** (*built*). B. Taps a key. C. Light, agile men push off faster | B: tiring for the fingers. C: gives Agility a use here | A, and C once Skills has the branches |
| How a throw is settled | **A. A chance from strength and breath** (*built*). B. Certain above a limit. C. A timed press | A: wear him down first. B: predictable, no luck. C: favours the player over soldiers | A, with the chance shown on screen |
| Losing the weapon in a hold | **A. By the parry that breaks the hold** (*built*). B. By any parry. C. A key of its own. D. Never | A: rare and earned. B: long weapons are a real risk. C: one more thing to do in four seconds | A |
| Where a lost weapon goes | **A. To the ground, he can pick it up.** B. Into the other man's hand | B: showy, needs an animation | A |
| Weapons that aren't daggers | **A. All strike at the face, long ones slowly** (*built*). B. Long ones only push and throw. C. A pommel or haft blow for long ones | A: one rule. B: simple, but contradicts the wish for all weapons. C: looks best, needs animations | A now, C with animations |
| When someone runs out of breath | A. The hold ends (a setting). **B. It goes on, his moves and grip are weaker, and he can be thrown at 90%** (*built*) | B: a hold is won by endurance, and is deadlier | **Decided: B.** The user on 2026-12-25: exhausted men still act, only less well |
| Others who strike a held man | **A. At most two soldiers at once, the player included** (*built*). B. Never the player. C. No limit | A: grappling in a crowd is dangerous. B: kinder. C: a hold in a crowd is death | A |
| Soldiers who grab | **A. Only when Battle AI wants it** (*built*). B. Never | A: daggers and strong men become dangerous. B: only the player grapples | A |

### Archery

| Question | Options | Effect on play | We recommend |
|---|---|---|---|
| What sways | **A. The whole picture with the arrow.** B. The picture stands still, a dot wanders | A: honest, may make people sick. B: calmer, the arrow model is a little off | Try both; B as the default if A is unpleasant |
| How good archers are | **A. Half the shots hit a man at 15, 25, 45, 70 m** (skill 30, 100, 200, 300; *built*). B. A third further. C. A third shorter | A: one ordinary archer hits at 50 m one time in five. B: closer to the normal game. C: only volleys count | A |
| What the shake follows | **A. Skill, times how heavy the bow is for him** (*built*). B. Skill alone. C. Gear's figure alone | A: war bows need skill, and skill decides. B: heavy bows cost only breath. C: skill hardly counts | A |
| Holding too long | **A. The shake grows, breath drains** (*built*). B. After a time the arrow flies by itself. C. He lowers the bow | A: a bad shot is your own choice. B: harsh, dangerous for friends | A |
| Letting go too early | **A. No shot** (*built*). B. A weak arrow | B: quick shots up close | A until a test shows what the engine does |
| Soldiers' shots | **A. One figure per man, scattered by the game** (*built*). B. The full live arrow for each | A: costs nothing in big battles. B: looks the same from outside | A |
| Mistakes of judgement (distance, moving targets) | **A. Keep the game's.** B. Remove them. C. By skill, ours | A: soldiers do worse than the table. B: exact table, perhaps too good at range | A, then tune the table in the game |
| Volleys | **A. They work by numbers alone** (*built*). B. A bonus for shooting together | B: more damage for no reason one can see | A |
| How far soldiers shoot | **A. While an arrow has an 8% chance, 30% for the last ones** (*built*). B. Always as far as the bow carries. C. Only when it is likely | B: empty quivers early. C: quiet archers | A; Battle AI decides |
| Crossbow against bow | **A. Crossbow better below skill 180** (*built*). B. Always steadier, only slow. C. Only easier to learn | A: a weapon for militia. B: bows lose their masters | A |
| On horseback | **A. 1.5 times the shake at a trot, riding takes off half of the extra** (*built*). B. As on foot. C. Twice | B: horse archers rule. C: they must stand still to hit | A, with the scout branch later |
| Perks for accuracy | **A. Do nothing for the player's live arrow at first.** B. Make his shake smaller | B needs the Skills module | A now, B with Skills |
