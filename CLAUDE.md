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

## Who owns what

| Area | Owner | Files |
|---|---|---|
| Master chat: planning, git, project setup, coordination | the "Autonomia game setup" session | `README.md`, `CLAUDE.md`, `.gitignore`, `Branding/`, `ProjectSettings/` |
| World, biomes, seed, terrain generation | Opus 5.5 session | `Assets/Scripts/World/` |
| UI and menus | Sonnet 5.5 session (medium effort) | `Assets/Scripts/UI/` |

Anything not in the table (player, inventory, saving, ...) belongs to whoever Oliver asked to build it. If the
owner is unclear, ask Oliver before editing. Update this table when the split changes.

## Project basics

- Unity 6.7 LTS (6000.7.0f1), built-in render pipeline, legacy Input Manager. Open with the Autonomia shortcut on
  Oliver's desktop, or Unity Hub.
- `README.md` is the game design diary and the source of truth for what the game is.
- Working agreement from the README: Oliver designs, tests and gives feedback; Claude writes all the code in
  small steps, and each step must run before the next one starts.
- Headless check: `Autonomia.EditorTools.AutonomiaEditorTools.SelfTest` (see `Assets/Editor/`). Run it only
  when the Unity editor is closed.
