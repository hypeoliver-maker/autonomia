# Autonomia: read this before you touch anything

**`CLAUDE.md` and `AGENTS.md` hold the same rules** (Claude reads the first, Codex the second). Change one, then copy it
over the other, so they never disagree: `cp CLAUDE.md AGENTS.md`.

## One main branch

`main` is the single up-to-date version of the game. The live game is always built from it.

1. **Start from main.** Every new piece of work gets its own branch from the newest `main`, in its own folder:
   `git worktree add Build/<Name>/Src -b <branch> main`. Never start from another agent's branch or from an old folder.
2. **Merge back into main.** When the work is finished and tested: merge `main` into your branch first, build and run the
   checks on the merged code, then `git merge --ff-only <branch>` on main. Work that is not in `main` does not count as finished.
3. **Unfinished work stays on its own branch.** Commit it there; do not leave it lying unsaved in a folder. Tell Oliver what it is.
4. **Publish only main.** Never publish a branch: the next update would drop its work from the live game. Nobody else may have
   published in between: compare the live game with the build you started from.
5. **When two versions clash** and you cannot tell which one is right, stop and ask Oliver.
6. **Never delete** a branch, a tag or a folder that another agent made. `git branch --no-merged main` shows what is still open.
7. **Nothing goes to GitHub** (`git push`) unless Oliver says so.

## Several agents work here AT THE SAME TIME

Oliver runs more than one session (Claude Code and Codex) on this project in parallel. The shared folder
`C:\Users\hypeo\Desktop\Autonomia` stays on `main`: read there, build and edit in your own folder under `Build/`.
Files can change under you while you work. Edits you did not make come from another session, so do not revert or
"clean up" them.

1. **Stay in your own area** (table below). Do not edit files owned by another session without asking Oliver.
2. **Re-read a file right before you edit it.** It may have changed since you last looked.
3. **Commit only your own files**, by name: `git add <your files>`. Never `git add -A`, `git commit -a`,
   `git reset --hard`, `git checkout -- .` or `git stash`: they sweep up or destroy other sessions' unfinished work.
4. **Do not switch branches in the shared folder.** That changes the files under every other running session.
5. **Do not run Unity in batch mode while the editor is open on this project.** Unity locks the project
   (`Temp/UnityLockfile`), and the second instance fails or corrupts the import. Build and test in a copy under `Build/`.
6. If two areas need to meet (for example a new setting that both UI and world generation use), tell Oliver
   and agree the interface first.
7. **Test quietly.** Oliver can hear everything the game plays, including music and sound effects, while you
   test. Mute the game before any playtest, Play build or test scene you start. Only mute for the run itself:
   set `AudioListener.volume = 0` in your test code (`Audio/QuietTests.cs` does it for every automatic check). Do not call
   the `GameSettings` volume setters, because they save to the player's settings and would silence Oliver's own game too.
   Do not start music or sound loops in a headless test. Tell Oliver in your reply that you muted it.

## Publishing

The live game is `C:\Users\hypeo\Desktop\AutonomiaGame\Autonomia.exe` (Oliver's desktop shortcut). A finished update is published
there from `main`, unless Oliver asks to wait or skip it.

- First run the Unity self-test, the checks of the areas you touched, the two-game check (`-mptest`) and `-smoketest` on the exact
  build you publish. If a check fails or the game cannot start, keep the live version and tell Oliver why.
- Look for a running game and for other sessions' pending releases before you replace anything. Let Oliver close the game.
- Back up the worlds and keep the old game folder (`AutonomiaGame-previous-<date>`), so it can be put back.
- Anything that changes what host and friends send each other needs a new `Net.Version`, above the live one.

## Who owns what

| Area | Owner | Files |
|---|---|---|
| Master chat: planning, git, project setup, coordination | the "Autonomia game setup" session | `README.md`, `CLAUDE.md`, `AGENTS.md`, `.gitignore`, `Branding/`, `ProjectSettings/` |
| World, biomes, seed, terrain generation: lakes, ponds, rivers, mountains, bigger world | Opus 5.5 session | `Assets/Scripts/World/` |
| UI and menus | Sonnet 5.5 session (medium effort) | `Assets/Scripts/UI/` |
| Trees (models and blueprints) and chickens | the trees-and-chickens session | `Assets/Scripts/Nature/` |
| The seven kinds of oak, the small rubber tree and its leaves (block 250), the hunting spider's long leap, the brute's second swing | the leap and trees session (26 Dec 2026) built it | `Assets/Scripts/Nature/TreeBlueprint.cs` (every shape), `TreeLayout.cs` (new trees only in places nobody has seen; saplings always grow them), `Assets/Editor/TreeTests.cs`, `Look/AliveShotTrees.cs` (editor check `TreeTests.Run`; pictures: `-batchmode -aliveshot FOLDER -alivepart trees` or `moves`; the ground without the new trees: `-speedtest OUT.txt -speedpart land -oldtrees`). Leap: `Wildlife/SpiderBrain.cs`, swing: `Combat/Goblin.cs`; numbers `Pounce*` and `Brute*` in `Combat/CombatSettings.cs`. Block ids 251-255 are the last free ones |
| Goblin structures (huts, houses, buried prison and bunker): blueprints only, nothing places them in the world yet | the master chat built the first four | `Assets/Scripts/Structures/`, `Assets/Editor/StructureTests.cs` |
| Automatic rubber line (automatic tree tap, liquid rubber, rubber extractor) | the rubber session | `Assets/Scripts/Machines/Rubber*.cs`, `Assets/Editor/RubberTests.cs` (game check: `-rubbertest`; hooks in the fluid pipe, tank, mesher and panel code) |
| The game's look (industrial block textures, night and cave darkness), item icons, items dropped on the ground | the look-and-shader session | `Assets/Scripts/Icons/`, `Assets/Scripts/Drops/`, `Assets/Editor/IconPreview.cs` (block textures live in `World/BlockAtlas.cs`; it may edit the painters there with Oliver's OK) |
| Realistic block textures, 64 px per block (ground, stone, ores, wood, leaves, water) | the texture session (22 Dec 2026) | `Assets/Scripts/World/BlockSheets.cs`, `Assets/Resources/Blocks/` (painted by `node Tools/BlockTextures/paint.js [names]`, never by hand), `Assets/Resources/BlockAtlas.cginc`, `Assets/Editor/BlockSheetTests.cs`; pictures from the game: `-lookshot FOLDER -lookpart blocks` |
| 3D blocks (machine bodies, lumps on ore, raised bark, torches, lanterns) and the moving parts of furnaces, smasher, generators and kiln | the 3D blocks session (23 Dec 2026) built it | `Assets/Scripts/World/MachineShapes.cs`, `ShapeArt.cs`, `BlockRelief.cs`, `ChunkMesherShapes.cs`, `ShapeShot.cs`, `Assets/Scripts/Machines/MachineMotion.cs` (hooks in `ChunkMesher.cs`, `VoxelWorld.cs`, `BlockSheets.cs`, `LightSystem.cs`, `MachinesNet.cs`). Pictures, speed and check: `-batchmode -shapeshot FOLDER -shapepart machines`, `ores`, `wood`, `speed` or `check`. A new machine without a shape there is simply a plain cube |
| Minimap, full map (M), waypoints, one home with teleport | the master chat built it | `Assets/Scripts/Map/`, `Assets/Editor/MapTests.cs` (small hooks in `GameManager`, `GameHud`, `SaveSystem`) |
| Goblin mazes, the bow goblin, sword block and step dodge, hit bits and sounds, the lava frog, cave mushrooms | the deep dungeons session (23 Dec 2026) built it | `Assets/Scripts/Structures/GoblinMaze.cs`, `MazeDungeons.cs`, `Combat/HitFeel.cs`, `Wildlife/LavaFrog.cs`, `Wildlife/DeepTest.cs`, `World/MushroomPatches.cs`, `Assets/Editor/MazeTests.cs` (game checks: `-deeptest FOLDER`, `-mptest froghost` and `frogclient`; pictures: `-deeptest FOLDER -deeppart shots`; hooks in Combat, Player, Net, Structures, World). New rules for the ground hold only where `DungeonLayout.Mazes` says so: places nobody has seen |
| Tier 3 (titanium, diamond and uranium ores, machines, uranium reactor, circuits, cable, crate, diamond tools), the blindhorn and thrown flint, the stonelands, oil and water lakes | the deep dungeons session (24 Dec 2026) built it | `Assets/Scripts/Tier3/Titanium.cs` (every number), `Tier3/TitaniumShapes.cs`, `Wildlife/Blindhorn.cs`, `Wildlife/BlindhornTest.cs`, `Assets/Editor/TitaniumTests.cs`, `GroundTests.cs` (blocks 200-212 and 230, items 420-432 and 465-468: uranium joined on 25 Dec; game checks: `-horntest FOLDER`, `-mptest hornhost` and `hornclient`; pictures: `-horntest FOLDER -hornpart shots`, `-shapeshot FOLDER -shapepart titanium`, `-deeptest FOLDER -deeppart ground`; hooks in Machines, World, Items, Net, Player, Drops, `Combat/Bolt.cs`) |
| The goblin fortress, the fallen dwarf kingdom, the brute, the beast master and its dire wolf, dwarf gold, trading, runes, the goblin totem | the dwarf kingdom session (25 Dec 2026) built it | `Assets/Scripts/Kingdom/` (`KingdomSettings.cs`: every number; `BigSites.cs`: where they stand and how they get into a chunk; `SiteVolume.cs`, `GoblinFortress.cs`, `DwarfKingdom.cs`: the buildings), `Combat/GoblinBrute.cs`, `Combat/BeastMaster.cs`, `Machines/Upgrades.cs`, `Assets/Editor/KingdomTests.cs` (blocks 213-226, items 445-455; flags, horns, teeth and spikes are drawn by `ChunkMesherFort.cs`; editor checks `KingdomTests.Plans`, `.Places`, `.Works`; game checks: `-kingtest FOLDER`, `-mptest kinghost` and `kingclient`; pictures: `-kingtest FOLDER -kingpart shots`, `fort`, `king` or `panels`; hooks in Combat, Wildlife, Structures, World, Machines, Net, UI, Items, Icons). New ground rules hold only where `DungeonLayout.Kingdoms` says so: places nobody has seen. What a player may not dig is in `Mining.Unbreakable` |
| Combat numbers (stamina, step dodge, enemy attacks, health) and food | the combat session built it | `Assets/Scripts/Combat/CombatSettings.cs`, `Combat/CombatTests.cs`, `Items/Meals.cs`, `Player/PlayerStamina.cs`, `Player/PlayerFood.cs` (hooks in `Goblin.cs`, `GoblinBrains.cs`, `Wildlife/`, `PlayerHealth.cs`, `UI/GameHud.cs`, `Net/`) |
| Sound effects (footsteps, mining, pickups, machine hum), made in code | the master chat built it | `Assets/Scripts/Audio/`, `Assets/Editor/SoundTests.cs` (one-line `Sfx.` calls in Player, Combat, Drops, Nature) |
| Music that follows your depth and fades between areas (songs, volumes and fade time at the top of `MusicPlayer.cs`) | the music session (25 Dec 2026) built it | `Assets/Scripts/Audio/MusicPlayer.cs`, `Audio/MusicTest.cs`, `Assets/Editor/MusicTools.cs`, `Assets/Resources/Music/` (game check: `-musictest`; hooks in `SoundManager`, `OptionsMenu`, `GameSettings`) |
| Farming: wild crops, tilling and planting, growing, the three automatic farming blocks | the farming session built it | `Assets/Scripts/Farming/`, `Assets/Scripts/Icons/FarmIcons.cs`, `Assets/Editor/FarmingTests.cs`, `Assets/Editor/FarmPreview.cs` (all numbers in `FarmSettings.cs`; small hooks in Machines, Net, UI, World, Player) |
| Item book (dev mode item list next to the inventory) | the master chat built it | `Assets/Scripts/ItemBook/` (hook in `UI/ContainerUI.cs`) |
| Goats, pigs, deer, foxes and rabbits: simple flee and berry-follow AI (chickens use the same `AnimalMind`), feeding, babies and saving (`AnimalFarm`) | the animals session built it | `Assets/Scripts/Animals/` (small hooks in `Net/`, `Player/BlockInteraction.cs`, `Nature/Chicken.cs`) |
| Bears, wolves and fish, and when and where every wild animal appears (`WildlifeDirector`: chickens, goats, pigs, deer, foxes, rabbits, wolves, bears; all numbers in `WildlifeSettings.cs`) | the wildlife session built it | `Assets/Scripts/Wildlife/` (game checks: `-wildlifetest`, `-wildcount`, `-wildshots`, `-mptest wildhost` and `wildclient`; hooks in Net, Animals, Nature, Core) |
| Golems: shy wood and stone creatures that hide as blocks and peek when not watched (every number in `GolemSettings`; `GolemDisguise.cs` draws the hidden block the same way the chunk mesher does) | the golem session (23 Dec 2026) built it | `Assets/Scripts/Golems/` (game checks: `-golemtest`, `-mptest golemhost` and `golemclient`; small hooks in `Core/GameManager.cs`, `Net/`, `Player/BlockInteraction.cs`) |
| The asteroid: countdown per difficulty, its place and growth in the sky, the text when you look at it (every number in `AsteroidSettings`; the days are `SharedClock.Seconds` + `Slept`) | the asteroid session (25 Dec 2026) built it | `Assets/Scripts/Asteroid/`, `Assets/Resources/Asteroid.cginc` (check and pictures: `-batchmode -asteroidtest FOLDER`; hooks in `SkyGradient.shader`, `SkyUnlit.shader`, `Home/Sleep.cs`, Net, Save). `Nature/AsteroidField.cs` is only small rocks flying past |
| Rocket, moon and aliens (`Goblin.Alien`), wooden walkways in big caves | the overnight session (22 Dec 2026) built it | `Assets/Scripts/Rocket/`, `Assets/Scripts/World/Moon.cs`, `Assets/Scripts/Structures/CaveWalkways.cs` (game checks: `-moontest`, `-mptest moonhost` and `moonclient`; hooks in Player, Net, Combat, World, Look) |
| Cave details (roof spikes and pillars in tier 2 caves, cave pebbles) and half blocks | the cave details session (22 Dec 2026) built it | `Assets/Scripts/World/CaveDetailSettings.cs` (all amounts), `CaveDetails.cs`, `DetailLayout.cs`, `HalfBlocks.cs`, `RoofSpikes.cs`, `ChunkMesherCaves.cs` in the same folder, `Assets/Editor/CaveDetailTests.cs` (game checks: `-cavetest`, `-mptest cavehost` and `caveclient`; pictures: `-caveshots FOLDER`; anything that walks uses `HalfBlocks` for the real standing height) |
| Title menu and its moving scenes, new world screen, settings, character and class screens, the player's own model, classes (every number in `ClassSettings`), difficulty (only saved so far) | the menu session (22 Dec 2026) built it | `Assets/Scripts/Menu/`, `Character/`, `Classes/`, `UI/TitleScreen.cs`, `UI/OptionsMenu.cs`, `Save/GameSettings.cs`, `Net/RemoteAvatar.cs`, `Assets/Editor/MenuTests.cs`, `FigurePreview.cs` (game checks: `-classtest`, `-mptest lookhost` and `lookclient`; pictures: `-menushot FOLDER -menupart ui`, `scenes` or `find`; with `-batchmode` the scenes need no window). Ask for a key with `Keys.Of(KeyCode.E)`, never the bare key; a new sound says which `SoundGroup` it is; one-line `Classes.` calls in Player, Combat, Skills, Net, Lighting, Weather |
| Skills (combat, stamina, running, sneaking, mining, harvesting: every number in `SkillSettings`), the Skills panel, level-up sound and notification, sneak screen; everything held in one hand (swords, knife, food, blocks) | the skills session built it | `Assets/Scripts/Skills/`, `Assets/Scripts/Models/HandView.cs`, `HeldModels.cs`, `Assets/Editor/HeldPreview.cs` (one-line `Skills.` calls in `Player/BlockInteraction.cs`, `Farming/`, `Combat/Goblin.cs`, `Wildlife/`, `Net/`). The panel tells the player nothing but the levels, on purpose |
| Building pieces and furniture ("Hearth and Home"): every plank, stone, plaster, roof, window, door, ladder, bed, lamp and joke, the saws' and chisel's recipes, sleeping | the Hearth and Home session (22-23 Dec 2026) built it | `Assets/Scripts/Home/`, `Assets/Editor/HomeTests.cs`, `Assets/Resources/Home/` (painted by `node Tools/HomeTextures/paint.js`, never by hand). A piece is block 195-197 plus a state in `Home.cs`; its item id is 500 + its number in `HomeBlocks.cs`, so pieces are only ever added at the end (game checks: `-hometest`, `-mptest homehost` and `homeclient`; pictures: `-lookshot FOLDER -lookpart home`; hooks in World, Net, Player, Items, Save, Lighting) |
| Zip line (anchors, cables, riding, the trolley; every number in `ZipSettings`) and the factory and laboratory building pieces (350-366, at the end of `HomeBlocks.cs`), steel (items 470-472) | the zip line session (25 Dec 2026) built it | `Assets/Scripts/ZipLine/` (game checks: `-ziptest FOLDER`, `-mptest ziphost -ziprun FOLDER` and `zipclient`; pictures: `-ziptest FOLDER -zippart shots`; hooks in Player, Net, Core, Save, Home, Items). Cables are saved in the world as `zips` |
| The deep dark: silver, tungsten, lithium, the moon's ores, research and server racks, power armor and power claw, automatic crafting tables, the 5 x 5 table, the titanium quarry, the dark of the hard stone, the jungle with glowbacks and rotjaws, the Stalker, air, meteors and guards on the moon | the deep dark session (25 Dec 2026) built it | `Assets/Scripts/DeepDark/` (`DeepSettings.cs` and `PowerSuit.cs`: every number; `DeepRecipes.cs`: every recipe), `Assets/Editor/DeepDarkTests.cs` (blocks 231-249, items 1600-1639; editor checks `DeepDarkTests.Ground` and `.Works`; game checks: `-darktest FOLDER -darkpart scare`, `life`, `suit`, `moon`, `light`, `-mptest darkhost -darkrun FOLDER` and `darkclient`; pictures: `-darkpart shots` or `panels`; hooks in Machines, Net, Player, World, Lighting, UI, Items, Icons, Structures). In the hard stone no lamp works: a new light has `a = 0` in `_PtCol` unless it is a glowback. An item that needs research is named in `Research.cs` |
| Speed: chunk sections, background workers, far land, packed chunks, the lists of machines per job, presets and the Optimization page | the speed session (24 Dec 2026) built it | `Assets/Scripts/World/ChunkWorkers.cs`, `VoxelWorldStream.cs`, `FarLand.cs`, `ChunkMesherFar.cs`, `SpeedTest.cs`, `Machines/MachineLists.cs` (hooks in `Chunk.cs`, `VoxelWorld.cs`, `ChunkMesher*.cs`, `Machines.cs`, `Save/GameSettings.cs`, `UI/OptionsMenu.cs`). **World generation and meshing run on several threads at once**: no shared scratch lists there (`[ThreadStatic]` or a lock), no Unity calls, and the same result whatever the order. A new kind of machine goes into `MachineLists.cs`. Checks: `-batchmode -nographics -speedtest OUT.txt -speedpart check` (is the picture right?), `land` (checksums: the ground may not change by accident), `dig`, `factory`; in a window `walk` and `compare` |
| Flowing liquids, soft grass, the five flowers, swaying crops; the three goblin huts and the 14 goblin pieces (370-383, end of `HomeBlocks.cs`); your own two arms: idle scenes, sword combo, running, ladders, landing, the camera movement slider | the alive session (25 Dec 2026) built it | `Assets/Scripts/World/LiquidSurface.cs`, `Assets/Resources/LiquidRise.cginc`, `Nature/MeadowPlants.cs`, `Assets/Scripts/Home/GoblinShapes.cs`, `Structures/GoblinHuts.cs`, `Models/Arms.cs`, `HandMotion.cs` (what the body does), `Fidgets.cs` (every idle scene as key frames), `HandView.cs`, `ToolView.cs`, `DrillView.cs`, `Look/AliveShot*.cs` (check and pictures: `-batchmode -aliveshot FOLDER -alivepart water`, `plants`, `huts` or `hands`). The new huts stand only in places nobody has seen |
| How mining stone and wood feels: hit and break sounds, crack steps, chips, swings that land in time, the clink of the wrong tool, drops that fly to whoever broke the block | the hit feedback session (26 Dec 2026) built it | `Assets/Scripts/Player/MineFeel.cs` (every number and the rhythm of the blows), `BreakEffects.cs` (cracks and all chips, one mesh), `MineTest.cs`, `MineSpeed.cs`, `Tools/MineSounds/render.js` (makes the sounds of Stone, SoftStone, Planks, Clink and Knock, never by hand; trees and rain keep their old files, SoundTests checks that) (game checks: `-minetest FOLDER`, `-mptest minehost` and `mineclient` with `-bandrun FOLDER`; pictures: `-minetest FOLDER -minepart shots`; frames a second while mining: `-batchmode -minespeedtest OUT.txt`; hooks in `BlockInteraction.cs`, `Models/`, `Drops/`, `Audio/`, Net). A tool that swings calls `BlockInteraction.Blow()` when it lands. Everything that is not rock or wood digs as it always did |
| Machine screens (one shared look: pictures that fill up red, almost no text), the power ladder and the combat tiers (hardened goblins in the regular stone, claws that go through armor) | the panels and balance session (26 Dec 2026) built it | `Assets/Scripts/UI/MachinePanels.cs` (one case per machine), `UI/MachineFace.cs` (the parts), `UI/PanelArt.cs` (the pixel pictures, also as text), `UI/PanelShot.cs`. Pictures of every machine screen: `-panelshot -shotdir FOLDER` (a window, quits by itself). Numbers: the table at the top of `Machines/PowerSettings.cs` and the tiers in `Combat/CombatSettings.cs`; check: `BalanceTests.Run`. After changing a combat number run `-combattest duel ENEMY -fights 20` (`deep` before a goblin: the hardened one) and compare with the balance goal in `README.md` |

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
- Working agreement from the README: Oliver designs, tests and gives feedback; the agents (Claude, Codex) write all the code in
  small steps, and each step must run before the next one starts.
- Headless check: `Autonomia.EditorTools.AutonomiaEditorTools.SelfTest` (see `Assets/Editor/`). Run it only
  when the Unity editor is closed.
