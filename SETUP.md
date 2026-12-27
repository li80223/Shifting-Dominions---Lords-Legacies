# Setting up: a new person, a new PC, a new agent

For people joining the project and the agents that help them. An agent can do most of it; the parts marked **You** are for the person.

## 1. What you need

| | For |
|---|---|
| Windows, Bannerlord v1.5.7 and the War Sails expansion | Building most modules, all checks against the game |
| The mod **Bannerlord.Harmony** (Steam Workshop item 2859188632) | Map, Combat, Units, Skills |
| .NET 10 SDK | All builds and tests |
| Git 2.30 or newer (`git --version`), and access to this repository | Everything |

Without the game you can still read, design, and run the offline tests of every module except Map: they use no game files.

**You:** install these yourself, or tell your agent it may. Agents don't download anything without your yes.

## 2. Get the project

**The repository is public:** anyone can read what you push, and what was once public can't be taken back. Pushing needs an invitation from the owner.

**You:** accept that invitation on GitHub if you want to contribute. Then, in PowerShell, in whatever folder you like:

```powershell
git clone https://github.com/li80223/Shifting-Dominions---Lords-Legacies.git
```

The repository uses Git's newer SHA-256 format, which GitHub offers as a public preview. Git itself handles it, but some apps with their own Git code may not. **If an app hangs or can't read the repository, suspect that first:** update it, or use `git` in a terminal.

Set the name and address your commits will carry, in the project folder. Anyone can read them, so use GitHub's no-reply address (GitHub → Settings → Emails):

```powershell
git config user.name "<your GitHub login>"
git config user.email "<your no-reply address>"
```

Keep the project outside the game folder and outside OneDrive or other synced folders. Have one copy per PC.

## 3. Tell it where your game is

Nothing in the project knows your folders. Builds and checks read two environment variables: `GameFolder`, the folder that holds `Modules` and `bin`, and `HarmonyBin`, the folder that holds `0Harmony.dll`. This finds both through Steam and checks the rest. It changes nothing:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\setup.ps1
```

If every line says `OK`, store the two folders for your Windows user, so that every new shell and agent has them. Restart open apps afterwards:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\setup.ps1 -Save
```

- **Not found, or not on Steam?** Add `-Game '<path>'` and `-Harmony '<path>'`.
- **For one shell only:** `. .\tools\setup.ps1`, with the leading dot.
- **Agents:** if a line says `MISS`, ask the person. Don't search the whole disk and don't guess.

## 4. First check

From the project root. The first `dotnet build` on a PC downloads one Microsoft package from NuGet; an agent asks before it.

```powershell
dotnet build Contracts -c Release -o Contracts\build
dotnet run --project Damage\tests
powershell -NoProfile -ExecutionPolicy Bypass -File Damage\build.ps1
dotnet run --project Damage\check
```

The first two need no game. If all four end without an error, you are ready. Nothing has been installed: getting a module into the game is a separate step. Tell your agents once whether they may do that on your PC; on the owner's they may, without asking (`AGENTS.md`, *Installing a module*).

## 5. What isn't in the repository

- **`_reference/`**, the decompiled game code. It belongs to TaleWorlds and is never shared. The `DESIGN.md` files say in our own words what was learned from it, which is enough for most work. If you do need it, ask the owner first; you would make your own from your own copy of the game, only for the libraries approved in `MODULES.md` §6.
- **The painter's database** behind the map. The owner paints; `regions.json` is the result.
- **`build/` folders**, and lists of game data made by our tools. Each PC makes its own.
- **The history before the project was shared.** It starts anew with the first upload. Older commit ids in `STATUS.md`, `HANDOFFS.md` and the `DESIGN.md` files point into the owner's backup and can't be looked up here.
- **The painter's map data** (`RegionPainter/map.json`). It comes from the game's own map, so it stays on the owner's PC. The mod doesn't need it; the painter page and `Export-Regions.ps1` do.
- **`REQUEST.md`**, the owner's requests in their own words. It stays on the owner's PC. Many guides point to it; without it, go by the `DESIGN.md` files and `RULES.md`, and ask the owner when those don't settle something. You may keep a `REQUEST.md` of your own for your agents: git will ignore it. It records what you asked for, not what the owner decided.
- **Chats and agents' memories.** What matters from them is in the `.md` files.

## 6. How to arrange your agents

The layout is the same in every app: **one agent for one module, and one that coordinates.**

| Agent | Works in | Reads |
|---|---|---|
| Coordinator | No module. Keeps your overview, starts the others, passes notes on | `STATUS.md`, `MODULES.md`, `HANDOFFS.md` |
| One per module you work on | That module's folder only | Root `AGENTS.md`, then `<module>/AGENTS.md` and `DESIGN.md` |

Start small: one agent on one module is fine, and needs no coordinator. Agents on one PC share your one copy, so `AGENTS.md`, *Working alongside others*, matters. Two agents don't work on the same module, except on Combat, where the owner has two (`MODULES.md` §6).

### Which file each app reads

| App | Reads by itself | To start |
|---|---|---|
| **Claude Code** (desktop app, terminal, IDE) | `CLAUDE.md`, which points to `AGENTS.md` | Open the project folder. In the desktop app, one session per module |
| **Claude project** (claude.ai) | Its own project instructions; a session in the repository also reads `CLAUDE.md` | Make a project of your own, connect this repository, paste the instructions below. One thread per module. Threads in the cloud have no game: they can design and run offline tests, not build most modules |
| **Codex** (ChatGPT's coding agent: app, terminal, IDE) | `AGENTS.md` from the project root down to the folder you start it in | Open the project folder, one task per module. Start in the root, and tell it to read the module's guide |
| **ChatGPT in the browser** | Nothing by itself | Good for design talk, not for changes. Give it `AGENTS.md`, `STATUS.md` and the module's `DESIGN.md`, and have a coding agent put the results in the files |
| **Gemini CLI** | `GEMINI.md`, which imports `AGENTS.md` | Start it in the project root |
| **Antigravity** (Google's newer agent, app or `agy` in a terminal) | `AGENTS.md` and `GEMINI.md`, from the folder you start it in up to the project root | Open the project folder, one conversation per module |
| **Any other** | Often `AGENTS.md` | If not, make "Read AGENTS.md first" your first message |

**Check it once:** ask the agent "Which rules must you ask me about before acting?" It should name downloading, running the game and reading `_reference`. If it can't, it hasn't read `AGENTS.md`.

### Project instructions to paste

For a Claude project, a ChatGPT project or custom instructions. Fill in the brackets. These stay in your app, so your own paths may stand here; they never go into the repository.

```
This is the Bannerlord Overhaul mod, shared through the GitHub repository li80223/Shifting-Dominions---Lords-Legacies.
Read AGENTS.md in the repository first, then the AGENTS.md of the module you work on. Its rules apply.

- I am a contributor. The owner of the repository decides what the mod should be; ask me, and I ask them.
- My copy of the project is in [folder]. My game is in [folder], also stored in the environment variable GameFolder.
- Check with tools\setup.ps1 that both exist before you build or test. Ask me if they don't.
- Commit often in small working steps, only your own module's folder, then pull and push to main.
- You [may / may not] install our own modules into my game without asking; follow AGENTS.md, "Installing a module".
- Ask me before downloading anything. I run the game myself.
- Write what the next person needs into the repository's .md files, not only into this chat.
```

### First message to a module agent

```
Work on the [Damage] module. Read AGENTS.md, SETUP.md §3, STATUS.md and Damage/AGENTS.md first.
Run tools\setup.ps1 and the module's offline tests, and tell me in ten lines at most what works,
what is open and what you would do next. Change nothing yet.
```

### First message to a coordinator

```
You coordinate my agents on this project and change no module yourself. Read AGENTS.md, SETUP.md,
STATUS.md, MODULES.md and HANDOFFS.md. Tell me what works, what waits on the owner,
and which modules are free to take. Keep my line in "Who is working on what" up to date.
```

## 7. Taking over a module

1. Agree it with the owner, and add your line to *Who is working on what* in `STATUS.md`. Push it.
2. Read `<module>/AGENTS.md`, `DESIGN.md`, and `git log -- <module>`.
3. Run its checks before changing anything, so that you know what a pass looks like on your PC.
4. Look at its row in `STATUS.md` and at `HANDOFFS.md` for notes addressed to it.
5. A module marked *skeleton* gets no features until the owner says so (`MODULES.md` §8).

When you stop: push, note what is open in `HANDOFFS.md`, and remove your line.

## 8. For the owner

- **Inviting:** GitHub → this repository → Settings → Collaborators → Add people. On a personal account, collaborators can push to it and see its whole history.
- **Shared chats and memory:** each person's Claude, ChatGPT or Gemini project is their own. The repository is the only thing everyone shares.
