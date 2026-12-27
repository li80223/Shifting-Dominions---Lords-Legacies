# Troop armour: guide for agents

Changes what ordinary soldiers wear and carry, by data alone: no library, no patches. Module id `OverhaulTroopArmour`. It needs War Sails and none of our other modules. How it behaves and why: `DESIGN.md`.

| File | For |
|---|---|
| `plan.json` | **Everything to tune:** the target share, the Cataphract variant, which parts are on, every change |
| `SubModule.xml` | The module's name and version. The generator adds the data files to a copy |
| `make/` | The generator and its checks |
| `build.ps1` | Runs both |
| `build/` | Made on each PC, never in git: the generated files repeat outfits from the game |

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File TroopArmour\build.ps1 -All
```

- It writes `build\OverhaulTroopArmour`, which is the whole module folder to install, and `build\summary.md` with every change in numbers. It installs nothing.
- `-All` also tries both Cataphract variants and each part alone. Without it, only what `plan.json` says.
- **After a game update, build again.** The files repeat whole outfits, so an old build would undo what the update changed.

## Traps

- **An entry replaces all of a troop's outfits.** So each entry repeats his civilian clothes and horse, and a troop has one entry only, in the file of the first part that changes him. The generator sees to both.
- **War Sails names some soldiers a second time.** The generator starts from the game's merged data and checks what each troop ends up with. It must load after War Sails; `SubModule.xml` asks for that.
- **Custom battles don't load every character.** An entry for one that isn't there would make a troop with nothing but clothes. The generator only gives each kind of game the troops it has.
- **A man's armour comes from one outfit, his weapons from others.** Slots 0 and 1 are drawn together, slots 2 and 3 together, armour and horse together. Change a spear or shield with that in mind.
- The share of a lord's army is an estimate from a simple model, never measured in a running campaign.
- "Passed" means the game's merging code gives the right data. It says nothing about looks in the game.
