# Testing the recorder

First run in the game. The recorder only watches; it changes nothing. Use a **new campaign**, never `save001`.

1. **Launcher, Mods tab.** Tick the game's own modules as usual: Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, BirthAndDeath and War Sails (NavalDLC), whichever you normally play with. Tick **Overhaul Campaign Manager** below them, last. Untick the other mods for this first run, so that any trouble has one possible cause.
2. **Start a new sandbox campaign** and save it under a new name.
3. **Let 5 in-game weeks pass,** for example by waiting in a town at full speed.
4. **Save, quit to the main menu, load that save,** and let 2 more weeks pass. This tests whether it carries on after loading.
5. **Look at the report:** `Modules\OverhaulCampaignManager\Reports\campaign-<letters>.txt` in the game's folder.

A good report:

- begins with lines starting with `#`, then the headings, then `start` and a small number;
- gains one line starting with `week` for each in-game week, and several with `world`, `player` and `realm`;
- shows several real powers (six or more would be no surprise at the start), your real number of fit men, and state `Open` or `Narrowing`;
- has a second `start` line where you loaded, and goes on below it in the same file.

A bad sign: no file, no new `week` lines after 7 days, or numbers that are plainly wrong (0 real powers, 0 fit men while you have some). An error stops only the recorder. It is written in the game's own log, under `OverhaulCampaignManager`.

**Switch off:** delete `recorder-on.txt` in `Modules\OverhaulCampaignManager`, then load a campaign. The reports stay.
**Uninstall:** close the game, untick the mod, and delete the folder `Modules\OverhaulCampaignManager`. Copy its `Reports` folder first if you want to keep it. The save should load without the mod; the game may mention that a module is missing.
