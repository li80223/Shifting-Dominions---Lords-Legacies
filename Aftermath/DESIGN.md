# Aftermath: design

What wounds mean between battles: how long soldiers take to recover, and what heroes carry from one battle to the next.

Written on 2026-12-24, first from the code of the skeleton (0.0.1), then checked against the game's code and extended with the module. **Everything here is our suggestion** unless it says otherwise, and nothing has run in the game. Claims about the game come from the approved decompiled v1.5.7 code.

## 1. What was asked for

The owner never asked for this module by name; `MODULES.md` §2 proposed it and it was accepted as a session. What they asked for that touches it (`REQUEST.md`):

- Heavy blows disable, wounds bleed and weaken. That happens in battle and belongs to Damage; what is left of it afterwards comes here.
- Losses are replenished by culture. That belongs to Units; depots there should use our healing speed.

**The scope is healing and heroes' injuries.** Repairing gear belongs to Gear. Tired units were considered and suggested against (§9).

## 2. What the game does today

File names are classes in `TaleWorlds.CampaignSystem` 1.5.7, or `NavalDLC` where it says so.

**Soldiers** (`DefaultPartyHealingModel.GetDailyHealingForRegulars`, applied by `PartyHealCampaignBehavior`)
- **A party heals a fixed number of men a day,** 5 on the march without a surgeon, however many are wounded. So a big party takes far longer than a small one. Light and severe wounds are the same.
- A town or castle adds 10, before the percentages. The surgeon adds 1% per point of Medicine; a garrison in a town gets a tenth of that from its governor.
- Standing still is no better than marching, unless a perk says so (Triage Tent 30%, against Walk It Off 15% on the move). A village helps only with Bush Doctor. Helping Hands adds 2% per 10 men in the party, the only place where size counts.
- The player's party heals every hour, others four times a day, a settlement's own party once a day. Left-overs of a man are saved up, and dropped when nobody is wounded. The healed are taken from the roster lines in turn, from a random start.
- Starving, a quarter of the soldiers fall ill each day (a tenth in a garrison); adrift at sea, another quarter. Wounded men never die of their wounds.
- Prisoners: 1 a day, whatever the care.

**Heroes** (`GetDailyHealingHpForHeroes`)
- 11 health a day, 19 in a town or castle, plus 0.5% per point of the surgeon's Medicine. Heroes without a party get the 11. At 20 health or less a hero counts as wounded. Nothing lasts.
- Captive heroes get 20 a day, more than free ones, but only up to that limit of 20 health.

**After a battle** (`MapEvent.CaptureDefeatedPartyMembers`, `DefaultBattleRewardModel`)
- The loser keeps no soldiers at all. All his wounded are captured and stay wounded, and a quarter of the healthy, all of them after a surrender. The rest vanish.
- **Whoever retreats keeps everyone,** the badly wounded too.
- Felled men in simulated battles live or die by `GetSurvivalChance`, in the healing model.

**What wounded men cost their party:** no speed until they are more than a quarter of it, then at most 5%. Full wages, unless the leader has the Aid Corps perk. An AI lord starts to look for a town or castle when more than a fifth are wounded (`AiVisitSettlementBehavior`).

**War Sails** (`NavalDLCPartyHealingModel`) wraps the model before it and passes everything on, with two additions from one perk, Resilience: 30% faster healing at sea, and part of a hero's lost health back after a victory.

## 3. Soldiers

1. **Two kinds of wounded.** Knocked out without an open wound, a weakened limb or an internal injury: *light*, 3 days on average. With one of them: *serious*, 12 days.
2. **The game's number is read as quality of care,** not as a number of men. 5 a day is ordinary care (1); a town with a good surgeon is about 6. So surgeons, perks, towns and War Sails keep their worth.
3. **How many recover follows from how many are wounded, and how badly.** A thousand wounded take little longer than a hundred.
4. **Never fewer than 40% of what the game would heal,** so that small bands and the last few don't take forever. Resting raises this too.
5. **Where they are.** Towns and castles are in the game's number. A camp adds 20% and a village 40%, which the game gives only with a perk.
6. **Prisoners** get half the care, but never less than the game gives them.
7. **Starving** stays the game's: no one recovers, more fall ill.
8. **When nobody knows how men were wounded** (a simulated battle, another module's roster change), half count as serious.
9. **After a battle.** The winner keeps all his wounded. After a defeat the game's capture stands. On a retreat the lightly wounded walk, and each badly wounded man needs two healthy men to carry him. Those nobody can carry stay behind: the enemy takes three quarters, the others get away and are lost. An orderly retreat costs nobody.
10. **Back to the unit.** Recovered men simply count as fit again in the roster. Which unit they belong to is for Units to know, and so are men left at a depot. Our answer for those is `Healing.ShareFitPerDay`.

## 4. Heroes

1. **Only a hero who was felled gets a lasting injury:** arm, leg or internal, by what Damage says of him. One he walked away with heals with his health. A knock on the head or an open wound alone leaves nothing.
   At most one per battle, the worst. Only in battles the player fights.
2. It lasts **14 days** (limb) or **21 days** (internal) with ordinary care, less in a town or with a surgeon, up to four times as fast. For a captive, half the ordinary care. Nothing heals while starving.
3. Until then he fights at **85%**: an arm costs strength, a leg speed, an internal injury both.
4. **It may leave an old wound for life:** 20% with ordinary care, more the slower it heals, at most 50%. An old wound costs 5%.
5. **At most two old wounds.** Hurt in the same place again, it is one injury again and heals back into the old wound.
6. **However badly hurt, at least 70% is left.** The player must always be able to play.

## 5. What we would own, and where each rule goes

Nothing is wired yet. Our model would be added after War Sails', so its answers already hold everything the game and War Sails say.

| Rule | Goes into | War Sails |
|---|---|---|
| Soldiers and prisoners heal | `PartyHealingModel.GetDailyHealingForRegulars` | Its version runs first; Resilience is then part of the care |
| How well heroes are looked after | Read from `GetDailyHealingHpForHeroes`, which we pass on | It passes this on too |
| Healing after a battle, survival, siege hits, surgery, Medicine experience | The other five methods: passed on | `GetBattleEndHealingAmount` carries its Resilience |
| Light or serious | A mission behaviour, as each man falls, by `IInjuries.Of(agent)` | The same |
| Lasting injuries of heroes | The same, and `CampaignEvents.HeroWounded` for simulated battles if ever wanted | The same |
| Their effect in battle | `AgentStatCalculateModel`: **Damage's**, through a contract | `NavalAgentStatCalculateModel` is wrapped by Damage already |
| Wounded left behind on a retreat | `CampaignEvents.MapEventEnded`, with `MapEvent.RetreatingSide`. No model has it | The same event |
| Who is captured after a defeat | `BattleRewardModel.GetCaptureMemberChancesForWinnerParties`: **Gear's**. We ask for no change | `NavalDLCBattleRewardModel` has its own |
| Later deaths, men unfit for service, sickness (options, §11) | A daily tick per party and the roster's own methods. No model | The same |

- `GetSurgeryChance` is never asked by any code we may read.
- **How to answer.** `ExplainedNumber.Add` is multiplied by every percentage before it. To end at our number, add the factor (ours - the game's) / `BaseNumber`, with a text of its own, so the tooltip still lists what the game counted.
- **Survival** stays passed on, with the kind of damage unchanged. Auto-resolve needs no contract for it (§7).

**Save data.** Per party: how many wounded are serious. Per hero: injuries. Plain strings, as Units does, so that the save still loads without us.

## 6. Alone

Without Damage, nobody says how men were wounded, so the half-and-half rule stands. A felled hero is badly hurt half of the time, and then the kind is random. Without anyone reading a hero's strength, his injuries would only be a line of text: the first version must say who applies them (§7).

## 7. What we need from others, and offer

| Module | We need | We offer |
|---|---|---|
| Damage | Each felled man's injuries. `IInjuries.Of` has them already, until the mission is over. It applies a hero's strength and speed at the start of a battle, since it owns the soldiers' stats | A hero's `Arms` and `Legs`, 0.7 to 1 |
| Auto-resolve | Light or serious for the men it fells | Every blunt hit spares, as in the game |
| Units | Nothing | The healing speed for its depots, and which wounded were known to be serious |
| Technology | How well a settlement can care, later | Nothing |
| Campaign manager | It decides where sickness starts and how it spreads | What sickness does to people, as a state beside wounds (§11) |

**The contracts are in `Contracts/Contracts.cs`** (`af12839`), as shapes only. We neither publish nor read any yet, so there is no `bridge/`. All four fit our rules without a change of shape. What we have to keep to, or would like their comments to say:

| Contract | From, to | How it meets our rules |
|---|---|---|
| `IHeroInjuries` | We publish, Damage reads | `HeroInjuries.Arms` and `Legs`. False for an unknown hero too |
| `ICare` | We publish, Units reads | 1 / `Healing.ShareFitPerDay`, so never under 1. **Infinite while nobody recovers** (starving), which Units must expect. For a settlement the game's model gives no healing of its own, so we have to work it out: the game's 15 a day for a town or castle, 5 and our village care for a village |
| `ISimulatedWounds` | Auto-resolve publishes, we read | `WoundedMen.Add`. Soldiers only, no heroes; **once per party**, and before the map's clock moves on, or we would count the same men as unknown first |
| `ISickness` | We publish, Campaign manager uses | `Sickness.Start` and `Severity`. Our rules know parties only, so at first we refuse settlements. Severity falls to 0 before the last men are well |

- **Light or serious in a simulated battle:** knocked out is light, felled by wounds is serious. The game itself rolls whether a hit was blunt, from the chance Auto-resolve gives, and doesn't tell the result. To know it, Auto-resolve would roll first and answer 0 or 1; otherwise its two numbers are estimates.
- **No contract for survival.** We once asked for `ISurvival`; it isn't needed. For each simulated hit the game asks `CombatSimulationModel.GetBluntDamageChance`, which is Auto-resolve's, and `GetSurvivalChance` answers 1 for a blunt hit (`MapEvent.SimulateSingleTroopHit`, `MapEventSide.ApplySimulationDamageToSelectedTroop`). So Auto-resolve already names who is spared for certain. The game's rule decides the rest by level and surgeon, as Auto-resolve intends. It would only be needed if Auto-resolve wanted another chance for those men.
- `IInjuries.Of` now promises to answer for a fallen man until the mission ends, which is all we need from Damage.

## 8. Risks

- The game asks the healing model for display too. An answer must never change anything.
- The roster is always right about how many are wounded; we only remember how badly. `WoundedMen.Match` brings the two together, and drifts by design: the serious number is an expectation.
- Big parties recover faster and could speed up the war. In the simulation (§12) that only shows from about 1,000 men. Measure in play.
- **Small parties recover more slowly than in the game.** AI lords look for a town when a fifth are wounded, so they may stay there longer.
- **Nearly every cut or stab bleeds,** and bleeding counts as serious. After a played battle far more than half may be serious. If so, ask Damage how much blood was lost instead of whether.
- Damage already spares men it knocks out, so there are more wounded than in the normal game.

## 9. Questions for the owner

None is decided. The code uses the suggested answers, and nothing uses the code yet. §11 lists every switch.

1. Should healing time depend on how many men are wounded? *Suggested: yes; it is the heart of the module.*
2. Do heroes, the player too, keep mild lasting injuries, at most two for life? *Suggested: yes.*
3. Should units get tired after battles and marches? *Suggested: no.*
4. Can wounded men die later? *Suggested: no.*
5. Do lords get injuries only from battles the player fights, at first? *Suggested: yes.*

## 10. Build order

The rules for all steps are written and tested offline. Putting any of them into the game waits for the owner's go-ahead.

1. **Watch only:** log per day what the game heals and what our rule would, in a new campaign. *Written, switched off, never run in the game (§13).*
2. **Soldiers:** wrap the healing model, with the half-and-half rule.
3. **Light and serious from Damage,** through a contract.
4. **Heroes' injuries,** saved and shown; Damage applies them.
5. **Prisoners and depots,** with Units.

## 11. Options

Every open choice is a switch in `Choices` (`src/Rules/Tuning.cs`), marked UNDECIDED; the numbers stand below them. "Cost" is the work still to do in the game.

**On in the code**

| Switch | What it changes | Cost | We suggest |
|---|---|---|---|
| `HealByNumber` | Healing time depends on how many are wounded and how badly. Off: the game's fixed number a day | Small: one model method, one number per party saved | On. It is the heart of the module |
| `RestHelps` | Camps and villages help without a perk | None beyond the first | On. It gives a reason to stop |
| `RetreatLeavesWounded` | A broken party can't bring everyone home. Off: retreating costs nobody, as in the game | Medium: an event, and moving prisoners by hand | On, but only after the healing has been seen in play |
| `HeroesKeepInjuries` | Companions and lords carry mild injuries, at most two for life | Medium: saving, a text to show it, Damage applies it | On |
| `PlayerKeepsInjuries` | The player too | None beyond that | On. It can be turned off alone |

**Off in the code**

| Switch | What it changes | Cost | We suggest |
|---|---|---|---|
| `InjuriesInSimulatedBattles` | Lords also come out injured from battles nobody watches | Small, but only useful once Auto-resolve counts it | Off at first |
| `WoundedDieLater` | 1% of the badly wounded die per day; better care divides it. On the march 14 of 300 wounded, with a good surgeon in a town none | Small | Off. More dead undo what Damage's knock-outs give. The best one to turn on if surgeons should matter more |
| `UnfitRetire` | 5% of the badly wounded recover but go home: 7 of 300 | Small, but a message must explain it | Off. Hard to notice, and feels like a fault |
| `PartiesTire` | A month on the march wears a party out: a quarter less care, 10% less strength. Four days of rest mend it | Large: Map, Battle AI and Damage would have to read it | Off. One more thing to watch |
| `SurgeonHasLimits` | Only 60 men get a surgeon's full care, the rest less: 300 wounded in a town with the best surgeon take 3.1 days instead of 2.3 | None | Off. Turn on if big armies recover too fast |
| `CareHasLimit` | Care beyond four times the ordinary does nothing for soldiers, as for heroes: 4.5 days instead of 2.3 in the same case | None | Off. It takes worth from Medicine |
| `StragglersReturn` | Half of those who got away find the party again after 5 days. **Only the count is written;** nothing holds the men meanwhile | Medium: Units would keep them, as it does for depots | Off |
| `Sickness` | Men fall ill beside the wounded. The worst case: 28 of 200 ill at once, 4 dead, over in a month | Medium: Campaign manager starts it, and it must be saved | Off until Campaign manager needs it |

**Thought of, not built**

- **Leaving the badly wounded in a settlement** to follow later. Units already builds this for its depots. We only give the speed: in a town with ordinary care every lightly and a quarter of the badly wounded are fit each day. Units' own figure until then is a tenth of all.
- **A third, grave kind of wound** with weeks of recovery. Two kinds already give a long tail, and Damage can't tell more kinds apart yet.
- **Healing for gold** (a healer in a town). Technology would have to say which towns have one.
- **Scars that also help,** such as a feared old warrior. Belongs with Skills.

## 12. What the simulation says

`dotnet run --project Aftermath\tests -- --simulate` runs whole days with the game's own rhythm and left-overs. Offline only; the game's side is our own copy of its rule.

Days until 90% of the wounded are fit, half of them badly hurt, the game -> our rules:

| | 5 wounded | 50 wounded | 300 wounded |
|---|---|---|---|
| March | 1.0 -> 2.5 | 9.0 -> 12.5 | 54 -> 19 |
| Camp | 1.0 -> 2.1 | 9.0 -> 10.4 | 54 -> 16 |
| Village | 1.0 -> 1.8 | 9.0 -> 8.9 | 54 -> 14 |
| Three days' march, then a town | 1.0 -> 2.5 | 5.0 -> 6.2 | 20 -> 8.4 |
| Town | 0.3 -> 0.8 | 3.0 -> 4.2 | 18 -> 6.4 |
| Town, surgeon with 100 Medicine | 0.2 -> 0.4 | 1.5 -> 2.6 | 9.0 -> 3.9 |

- **Our rules are slower than the game below about 90 wounded** on the march, 50 in a village and 145 with the best surgeon in a town, and faster above. Most parties stay below. If that feels too slow in play, raise `LeastOfGame`: at 1 nobody is ever slower than in the game.
- **How badly men are hurt matters as much as anything.** 300 wounded on the march take 7 days when all were only knocked out, 27 when all are badly hurt.
- **A season of fighting** (84 days, a battle every 10 that fells a fifth of the fit men, no recruits), men fit on average: 100 men 74 -> 72, 300 men 215 -> 207, 1,000 men 526 -> 686. So normal parties fight about as often as now, and only great hosts gain.
- **Heroes:** felled in 3 battles of 10, a battle every 10 days, for three years: injured 22% of the time, 0.6 old wounds, 97% of his strength on average. Mild, as intended, and perhaps too mild to notice.

## 13. The healing log

`Choices.LogHealing`, **off**. The project's coordinator chose to build it; the owner hasn't been asked about this step, nor about installing it. To use it, set the switch to true, build, and install with the owner's yes.

Once a day it adds a line for the player's party and for up to ten lords' parties with the most wounded to `Modules\OverhaulAftermath\Reports\healing.txt`, which starts over at one megabyte:

`day 12 | PLAYER My party | camp | wounded: game 31, ours 31 | heals a day: game 5.0, ours 7.8 | assumed 50% of new wounded badly hurt`

**How to read it**
- *wounded:* in the roster now, and how many there would be had our rule healed them. The gap between the two is what the rule would change.
- *heals a day:* each rule's rate from now on, for its own number of wounded. The game's never depends on that number.
- *The place* is where the party was at that moment. *starving or adrift* means the game makes men ill; we leave that as it is.
- *assumed:* nobody tells us yet how men were wounded, so half of the new ones count as badly hurt. Damage's report would replace that.

**It only reads.** No model, no patch, no saved data of ours. The game is asked through whichever healing model is active, so War Sails' perk is counted. An error of ours stops the log until the next load and goes to `healing-error.txt`. Garrisons are left out: the game rolls a die when it is asked about a starving one, and another roll would change what happens next.

**Where it is rough**
- One look a day stands for the whole day: a party that rested for an hour counts as resting, and healing that paused during a battle looks like new wounded.
- A few men who leave the party go unnoticed; more than a fifth at once, or a defeat, are taken off our count too.
- It starts from the roster again after each load.

**To check in the game,** in a new campaign: that the file appears after a day with wounded men; that *game* matches the party screen and its healing tooltip; that a day at sea with War Sails looks right; that a save made with the log on loads without the module; and that nothing slows down at midnight.
