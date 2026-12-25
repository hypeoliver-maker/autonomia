# Autonomia: read this before you touch anything

## WARNING: several Claude agents work in this folder AT THE SAME TIME

Oliver runs more than one Claude Code session on this project in parallel, all in this same folder
(`C:\Users\hypeo\Desktop\Autonomia`) and, right now, on the same git branch. Files can change under you
while you work. Edits you did not make are normal: they come from another session, so do not revert or
"clean up" them.

Rules that follow from this:

1. **Stay in your own area** (table below). Do not edit files owned by another session without asking Oliver.
2. **Re-read a file right before you edit it.** It may have changed since you last looked.
3. **Commit only your own files**, by name: `git add <your files>`. Never `git add -A`, `git commit -a`,
   `git reset --hard`, `git checkout -- .` or `git stash`: they sweep up or destroy other sessions' unfinished work.
4. **Do not switch or create branches** in this folder without telling Oliver. Switching branches changes the
   files under every other running session.
5. **Do not run Unity in batch mode while the editor is open on this project.** Unity locks the project
   (`Temp/UnityLockfile`), and the second instance fails or corrupts the import. Ask first.
6. If two areas need to meet (for example a new setting that both UI and world generation use), tell Oliver
   and agree the interface first.
7. **Test quietly.** Oliver can hear everything the game plays, including music and sound effects, while you
   test. Mute the game before any playtest, Play build or test scene you start. Only mute for the run itself:
   set `AudioListener.volume = 0` in your test code. Do not call the `GameSettings` volume setters, because
   they save to the player's settings and would silence Oliver's own game too. Do not start music or sound
   loops in a headless test. Tell Oliver in your reply that you muted it.

## Who owns what

| Area | Owner | Files |
|---|---|---|
| Master chat: planning, git, project setup, coordination | the "Autonomia game setup" session | `README.md`, `CLAUDE.md`, `.gitignore`, `Branding/`, `ProjectSettings/` |
| World, biomes, seed, terrain generation: lakes, ponds, rivers, mountains, bigger world | Opus 5.5 session | `Assets/Scripts/World/` |
| UI and menus | Sonnet 5.5 session (medium effort) | `Assets/Scripts/UI/` |
| Trees (models and blueprints) and chickens | the trees-and-chickens session | `Assets/Scripts/Nature/` |
| Goblin structures (huts, houses, buried prison and bunker): blueprints only, nothing places them in the world yet | the master chat built the first four | `Assets/Scripts/Structures/`, `Assets/Editor/StructureTests.cs` |
| The game's look (industrial block textures, night and cave darkness), item icons, items dropped on the ground | the look-and-shader session | `Assets/Scripts/Icons/`, `Assets/Scripts/Drops/`, `Assets/Editor/IconPreview.cs` (block textures live in `World/BlockAtlas.cs`; it may edit the painters there with Oliver's OK) |
| Minimap, full map (M), waypoints, one home with teleport | the master chat built it | `Assets/Scripts/Map/`, `Assets/Editor/MapTests.cs` (small hooks in `GameManager`, `GameHud`, `SaveSystem`) |
| Sound effects (footsteps, mining, pickups, machine hum), made in code | the master chat built it | `Assets/Scripts/Audio/`, `Assets/Editor/SoundTests.cs` (one-line `Sfx.` calls in Player, Combat, Drops, Nature) |
| Item book (dev mode item list next to the inventory) | the master chat built it | `Assets/Scripts/ItemBook/` (hook in `UI/ContainerUI.cs`) |
| Goats, pigs, deer, foxes and rabbits: simple flee and berry-follow AI (chickens use the same `AnimalMind`), feeding, babies and saving (`AnimalFarm`) | the animals session built it | `Assets/Scripts/Animals/` (small hooks in `Net/`, `Player/BlockInteraction.cs`, `Nature/Chicken.cs`) |

Anything not in the table (player, inventory, saving, ...) belongs to whoever Oliver asked to build it. If the
owner is unclear, ask Oliver before editing. Update this table when the split changes.

**Where areas touch:** trees and chickens must know where land and water are, so they depend on the world
generator (`Assets/Scripts/World/`). The world session owns that code. If you are the trees-and-chickens
session, read the world API, do not edit it, and ask Oliver if you need a new hook (for example a "what is
the surface block here" or "is this water" query). If you are the world session, tell Oliver before changing
the names or meaning of anything the Nature code calls. Block ids in `BlockType.cs` may only ever be added at
the end of the list, never renumbered, because saved worlds store them.

## Project basics

- Unity 6.7 LTS (6000.7.0f1), built-in render pipeline, legacy Input Manager. Open with the Autonomia shortcut on
  Oliver's desktop, or Unity Hub.
- `README.md` is the game design diary and the source of truth for what the game is.
- Working agreement from the README: Oliver designs, tests and gives feedback; Claude writes all the code in
  small steps, and each step must run before the next one starts.
- Headless check: `Autonomia.EditorTools.AutonomiaEditorTools.SelfTest` (see `Assets/Editor/`). Run it only
  when the Unity editor is closed.
