# Autonomia development checkpoint

## Sound effects playtest

- [Windows audio build](Build/SoundMix-72b6/Standalone/Autonomia.exe) · [Goblin voices](Build/SoundMix-72b6/GoblinVoices.wav) · [Thunder](Build/SoundMix-72b6/Storm.wav) · [Workshop and terrain](Build/SoundMix-72b6/Workshop.wav).
- `Tools/RenderEffects.py` generates 302 original WAVs in `Assets/Resources/Sound` from seeded noise, simulated vocal pulses, resonant filters, impacts and reflections. No third-party recordings or audio models are used. Python, NumPy, SciPy and SoundFile are only needed for re-rendering. Keep the WAVs and their .meta files together. Unity loads the audio through SoundLib and caches it in SoundManager.
- Inventory open, close and hotbar selection are silent. Warriors chuckle twice in pairs and crossbowmen snicker when acquiring a target. Bombers have a growl. The roll is 56% when available with a 32-second per-creature and 8-second shared cooldown. Voice position follows the speaker. WeatherSystem selects one of four stereo thunder recordings by lightning delay and muffles them under cover. Rain and thunder follow the SFX slider and the listener applies master volume once.
- Unity SoundTests checked all 302 clips. The isolated play-mode test covered silent inventory transitions, goblin detection and cooldowns, delayed thunder, shelter, rain and anvil impacts. The known Unity SearchDatabase exception appeared during editor startup. Listen in a busy base and during storms before final balance sign-off.

**Earlier builds.** [Quarry and anvil](Build/Forge-703d/Standalone/Autonomia.exe) and [visual comparison](Build/Foundry-49c7/Compare.html). All builds share the saves folder. Use a disposable world to avoid loading newer block IDs in an older version.

## Anvil and hammer

- Anvil ID 88 follows the wood pieces. Craft at the table with seven iron ingots in `III / .I. / III`. Right-click with an iron, copper or tin ingot, aim at the anvil with a hammer and click three times. Right-click the plate to collect it. Right-click with a different item to pick up unfinished metal. Removing it resets progress.
- `Machines/Anvil.cs` uses BlockEntity.Slots[0] and Progress for one item and zero to two strikes. One durability point is spent on the finishing hit. The existing hammer lasts 90 plates. No new save schema is needed. There are no grid recipes for plates. Already made plates, developer access and dungeon loot are unchanged.
- `Models/ToolView.cs` animates the hammer and queues one follow-up swing. `Player/BlockInteraction.cs` checks the current aim and station identity at contact. `World/ChunkMesher.cs` builds the stepped horn in the chunk. `Machines/AnvilView.cs` renders only the nearby workpiece, flattening, heat and sparks. Impact sounds reuse the metal contact system. The item book shows the forging steps and links to the hammer and anvil recipes.
- Isolated Unity tests covered iron, copper and tin, inventory capacity, wear, a miss, saving after two hits, finishing on reload, single collection and dismantling. [Hammer](Build/Forge-703d/ready.png) · [Impact](Build/Forge-703d/strike.png) · [Plate](Build/Forge-703d/finished.png). Check swing rhythm, loudness and usability by hand. The Unity editor sometimes logs an existing SearchDatabase exception on entering play mode.

## Tier 2 Quarry

- Controller 64 uses the 3×3 recipe `GAG / MDM / CBC`. G is Iron Gear, A Advanced Circuit, M Machine Casing, D Industrial Drill (consumed), C Dense Copper Coil, B Battery Box. Face the excavation when placing. Right-click the controller and press Start.
- `Machines/Quarry.cs` and `QuarryMining.cs` track a 16×16 serpentine survey. Check the actual chunk's SoftBottom per column and a Tier 1 allowlist including natural marble and sandstone. Edits, trees, structures and liquids obstruct. A cave never grants access to deeper shared ores. Only remove a block after its entire Mining.Drops result fits. Use the normal ground pickups on dismantling.
- `QuarryPower.cs` shares the existing network and rotates priority. Nominal 4 kW for one second per block, 100 Wh ceiling, no drilling on a disconnected grid. All 27 output slots support Shift-click and powered pump extraction. A direct Iron Pipe can dispatch one item per half second through the same reservation and transit system. Pause stops direct dispatch, external pumps can still drain the buffer.
- `Machines.cs` saves the survey in EntitySave.quarryJson and uses ordinary slots and energy. Missing or unsupported surveys stay offline. `QuarryRig.cs` draws a non-colliding truss, moving bridge, shaft, cutter, cracks and dust near the player. Follow the remaining checks in GAMEPLAY_CHECKLIST.md.
- `Autonomia.EditorTools.QuarryTests.Run` covers the recipe, power, storage, pump, save state and uneven floors. Isolated Unity play mode also checked two controllers, unloading, world reloads, in-flight cargo, full crates, obstructions and dismantling. A synthetic 511-block pit produced 511 drops and left every buried test vein intact. The cached readiness check allocated zero managed bytes over 10,000 calls. This excludes rendering and chunk rebuilds. [Unity capture](Build/Quarry-b413/site.png) on a staged site.
- The Windows player passed the smoke test. A separate disposable player used synthetic mouse events to verify Start, Pause, Resume, Shift-click and manual collection from slot 27. [Panel capture](Build/Forge-703d/panel.png). Use Standalone for play and leave UiCheck for diagnostics. SelfTest recorded 168 passing checks and IconPreview reported full coverage.

## Visual overhaul

- Original runtime artwork in `Assets/Scripts/World/BlockAtlas.cs` covers the landscape, ore, timber, foliage, masonry, water, lava, workbench, glass and lights. `MachinePanels.cs` supplies darker hardware and copper fittings. Keep this script and its .meta together when staging. No outside pack assets or new block IDs.
- The world texture is 70 tiles wide at 32 px each. The six hand-built mip levels stop at one pixel per tile to prevent colour mixing across tile boundaries. The 16 px preview used by drops and icons matches mip 1. Cables, pipe windows, tap swatches, small pebbles, oil and fire retain their legacy sampling layout.
- `ChunkMesher.cs` varies the orientation of natural surfaces by world coordinate, tints exposed turf in broad patches and shades floor edges where adjacent opaque blocks rise above them. This uses the existing UVs and vertex colours with no extra render pass. It adds neighbouring block reads during meshing. No terrain shape or save data changed in this pass.
- The ignored folder `Build/Foundry-49c7` holds the local captures, test copy and logs. Unity passed 48 render checks on Direct3D 11, 107 self-test checks, icon coverage, the Windows build and its standalone combat smoke test. The known Unity SearchDatabase exception appeared during editor startup. Still check camera movement, distant sparkle and streaming frame times in a long play session. Use the existing world to inspect familiar builds.

## Resume here

1. Read `AGENTS.md`, `CLAUDE.md`, this file, `GAMEPLAY_CHECKLIST.md` and the design diary in `README.md`. Run `git status --short --branch`. Several sessions share this checkout. Re-read each file immediately before editing.
2. Try the controls and listening checks in GAMEPLAY_CHECKLIST.md. No new world is needed for controls, audio or taps. For structure density, explore fresh terrain or start a clean world for comparison.
3. In the new seed **12345** sample, hut key **197240** is chunk **394,240** and dungeon key **196876** is chunk **393,376**. Keys use X × 500 + Z. Use ground height at local (10,6), subtract six for dungeon floor. Approach from outside 30 blocks in survival to see guards. The older screenshot locations 134777 and 134769 are useful for legacy saves.
4. Local Unity captures show [the workshop](Build/Workshop-19fa/workshop.png), [conveyor](Build/Workshop-19fa/line.png), [hut](Build/Workshop-19fa/hut.png), [stairs](Build/Workshop-19fa/stairs.png), [lit dungeon](Build/Workshop-19fa/dungeon.png), [point lights disabled](Build/Workshop-19fa/unlit.png) and [exit](Build/Workshop-19fa/exit.png). The workshop is a test platform. The hut and dungeon are procedurally generated.

## Gameplay polish update

### Controls and implementation

- `Assets/Scripts/UI/ContainerUI.cs`, `Inventory/Inventory.cs` and `Core/GameManager.cs` route Shift-left between bag and hotbar, or into filtered slots when a machine is open. Shift-left moves grid and container contents back to the bag. Compatible stacks merge before empty slots are used. The existing book occupies hotbar key 1. Hover and press 2–9 to swap. Right-click splits or places one, double-click gathers, left-drag distributes equal portions and right-drag places singles. Dragging commits on release. Remainders stay on the cursor.
- `Items/Recipes.cs` locks bulk crafting to the first matched recipe and checks space for each full batch before calling TryCraft. Each successful craft costs normal hunger in survival. Autofill plans one craft using inventory and old grid contents on copies, preserving tool wear and charge. It commits only if everything fits.
- `ItemBook/ItemBook.cs` keeps the book beside the 2×2 inventory or 3×3 crafting table in survival. Search or scroll, click an entry, cycle alternate recipes, inspect counts and missing slots, then fill. Smelting entries identify the required machine. Items without a recipe remain inspectable. Developer mode retains spawning and Ctrl-click inspects.
- `Player/BreakEffects.cs` and `Assets/Resources/BreakCrack.shader` reveal a single generated 48 px branching mask with progress. A narrow edge helps it show on darker surfaces. Small blocks use fitted bounds, with the central body used for multipart blocks. The hand animation is unchanged.
- `Audio/SoundLib.cs`, `Audio/SoundManager.cs` and `UI/UiKit.cs` replace piercing material tones, pickup sweeps and the separate menu beep with generated contact, surface friction and debris sounds. Soft stone, ore and clay have distinct profiles. Steps use distance and speed. Hits stop before the final break, repeated events are rate limited, and the pool skips busy voices.
- `Structures/WorldSites.cs` ranks the original candidates deterministically and keeps isolated sites. Minimum separation along at least one axis is 9 chunks for two new huts, 14 for two new dungeons and 7 for a mixed pair. Existing saved sites retain their original layout and spacing. Edited chunks without a site stay protected. First-time dungeon loot adds three iron plates in a bunker or four in a prison to one crate.
- `Player/BlockInteraction.cs`, `Machines/Machines.cs` and `World/ChunkMesher.cs` store the horizontal offset from tap to clicked trunk before meshing and save it on EntitySave. The mesh previously placed the plate on the opposite side. Production and collection now use the same trunk. Older taps without a stored direction use neighbouring logs. Re-place an ambiguous legacy tap to record the exact face.

### Validation

Local logs and temporary test runners are under `Build/Polish-67ac` and `Build/Polish-67ac/Release`. The main project has no injected test input. The batch editor did not draw the full UI, so a separate temporary Windows test player sent synthetic events through ContainerUI.

- 85 inventory and crafting assertions passed, including all 38 recipes, eight logs producing 32 planks, partial output space, a blocked autofill and the final two hammer uses. Ten Windows UI interactions passed, including search-filtered survival browsing, autofill, number swaps, both drag modes and Shift-crafting.
- 12 GPU checks passed. Dark crack coverage increased across all 11 sampled progress values. Unity inspected 297 clips for invalid samples, levels, length and loop joins. Subjective listening and continuous play remain open.
- Seed 12345 over all 250,000 chunks gave 458 hut and 244 dungeon candidates, previously 3,024 and 2,060. These are counts before terrain rejection. A sample of 160 new candidates produced 33 huts, six bunkers and two prisons. The density, blueprint and site suites passed, including regeneration of both original example sites, saved edits and looted crates.
- 22 Play Mode checks passed for the tap and survival book, including raycasts, competing adjacent logs, chunk edges, mesh coordinates, collection attribution and disk reload for all four faces. The 107 self-test and 58 transport assertions passed. The pre-existing editor SearchDatabase startup exception appeared again during Play Mode. Manual checks are listed in GAMEPLAY_CHECKLIST.md.

## Workspace and preservation

- Shared branch `world-generation-and-seed` was at `26152be` during validation. Commit `adc1585` includes the earlier checkpoint. Other sessions subsequently added the map, waypoints, home, sound effects, developer item book, drill model and modes, thin wire geometry and the ore rework. The dev item book is separate from recipe autofill.
- Claude's pending glass, map, lighting, oil and liquid work is in the build. See `LIQUIDS-HANDOFF.md` for outstanding tests. Liquid simulation, flow persistence, oil balance and pool sealing have no dedicated verification here. Let the owning session handle its untracked files and metadata.
- Nothing staged or committed during this pass. Recommend a reviewed checkpoint commit after coordinating shared files. Review individual hunks of BlockAtlas, BlockType, ChunkMesher, GameManager and VoxelWater with the other sessions before staging. Include MachinePanels.cs and its .meta together. Never sweep up unrelated changes or commit scratch builds.
- Unity 6000.7.0f1, built-in pipeline, legacy Input Manager. No main-project Unity lock was present at inspection. Check again before running anything. Never open a second Unity instance against a locked project. Keep the shared Library, Temp, Obj and generated settings untouched. Preserve all GUIDs.
- Oliver approved focused cross-area edits to camera help, crafting UI, overflow saves, Battery Box and pump UI, world/pipe meshes, seeded placement with existing blueprints, atlas and voxel shading. Keep existing item icon fallbacks. Other ownership boundaries remain in force.

## What exists

### Baseline from the existing project

One Main scene bootstraps GameManager at runtime. It creates a title panorama and opens a world by seed. VoxelWorld streams 20 × 20 × 640 byte-array chunks in a 10,000-block square, normally within eight chunks. WorldGenerator builds terrain, water, three rock layers, caves, ores, trees and pebbles. ChunkMesher skips hidden faces and limits deep geometry by viewer height. Edits are packed separately from generated terrain.

The existing game includes first-person voxel movement, swimming, fall/lava damage, health, hunger, food, death/respawn, combat, chickens, three goblin types, drops, trees, saplings, rubber taps, day/night, weather, procedural icons and textures, lighting, menus and multiple JSON worlds. Inventory has 36 slots, nine on the hotbar and a locked recipe book in slot 0. IMGUI provides 2×2 and 3×3 crafting, crates, clay kilns, generators, electric furnaces, solar panels and batteries. Raw rubber smelts into Rubber. The grinder is still a placeholder.

### First assignment

- **Tested and completed** — one surface goblin after about 60 seconds of quiet night at 32–52 blocks, cave cap six, 8-block detection and 15-block pursuit with 3D distance and sight checks. Removed the goblin defeat toast. Combat, drops and weapon wear remain. Right-click collects one flint or iron pebble directly, leaves it if full and suppresses accidental placement during that click. Dev mode retains its no-pickup rule.
- **Implemented, awaiting listening test** — generated thunder had 309 samples outside full scale. Reduced measured peak from 1.516 to 0.541, softened onset, reduced indoor volume, fixed skipped roof layers, followed SFX changes and cancelled stale thunder. Intentional rain and thunder remain. The exact noise Oliver heard is unconfirmed. Use F1 then F6 to cycle to Storm and compare outdoors, a thin roof, SFX controls and world exit.

### Phase 2 completed work

- Removed F5 switching, camera offsets, help text and local hidden body creation. Retained optional body code and the independent first-person hand and mining animation. Inspected shaders and lighting.
- Hammer recipe `III / ISI / .S.` uses five iron ingots and two sticks. Plates now require the anvil described above. Eight iron plates around an empty centre make one casing. Generator, electric furnace and Battery Box use casings. Solar panels require a generator.
- Recipes.TryCraft checks the whole output before consuming anything. Hunger cost remains on successful survival crafts. Closing a panel or saving gathers cursor and both grids. SaveData.pendingReturns retains overflow per world, including wear. GameHud retries every half second while panels are closed and play is unpaused.

### Phase 3 A — technology

- Four iron ingots in a cross around an empty centre produce two iron gears. Gears are used in generators, drills, pumps and loot. No steel progression exists. Advanced Circuit takes one ElectronicCircuit, one DenseCopperCoil, four TinIngots and one normal CopperWire.
- The prior project only had the developer Quantum Drill. Added a Basic Drill from an iron pickaxe, two iron gears, electronic circuit and battery cell. The Industrial Drill consumes a Basic Drill, Advanced Circuit and **three Cobaltine**. Cobaltine was the only matching registered rare drill material. Upgrading carries existing charge forward. A newly made Basic Drill starts empty.
- Basic stores 50 Wh and spends 1 Wh per block. Industrial stores 150 Wh and spends 2 Wh. The Basic Drill is tier 1 for soft stone, Industrial is tier 2 and mines regular Stone in 1.4 seconds. Both reject hard stone and uranium. The old iron pickaxe still mines deeper layers slowly, as intended in README. Quantum Drill stays a separate dev tool.
- ItemStack.ChargeWh stores milli-Wh in the existing wear field **only for powered tools**, preserving state through inventory moves, drops and saves. Never apply durability damage to these tools. Battery Box gained one filtered slot with charging up to 1.8 kW from stored Wh. Slot bars and hover text show charge. BlockInteraction checks power, resets breaking on tool/dev-mode changes and debits on actual block removal.

### Phase 3 B — industrial transport

- Reused TransportPipe block ID 31 as Iron Pipe. One glass between two iron plates yields one pipe. Item Pump block ID 47 uses one electronic circuit, iron gear, machine casing, iron pipe and copper wire. Connect a crate or kiln/furnace output directly to a pump, power it and run iron pipes to a separate destination. Adjacent containers are treated as supply. Passive pipes never extract.
- Machines runs at about 10 Hz. Furnaces have priority and can run slowly. Pumps need a full 400 W each. PipeRouting searches all six directions breadth-first using an indexed pipe set and block entities, so routes can cross chunks without terrain generation. Destinations include crates, kiln inputs/fuel, electric furnace inputs and generator fuel.
- One in-flight stack of one item belongs to the pump's slot. EntitySave stores slots, route, progress and power state. Pipe coordinates also persist via entity records. Invalid paths can reroute or stall with the item intact. The UI lets players retrieve cargo. Visible atlas sprites travel at 2.5 blocks per second within 64 blocks of the viewer. Pipe windows share the transparent water submesh. No independent energy system was introduced.

### Phase 3 C — exploration

- WorldSites stamps huts and two underground layouts using GoblinHut, GoblinBunker and rotated GoblinPrison. GoblinHouse remains blueprint-only. A world opened with SaveData enables sites. Bare World.Init calls and the title panorama skip them. Order is generator.Fill, Sites.Stamp, ApplyEdits. Each layout and staircase fits inside one owner chunk. Cross-border meshes use the existing neighbour queries.
- Region candidates use Noise.SubSeed layers 681/682 and spans of 11/7 chunks for dungeons/huts. Reject unsuitable terrain, the central spawn area and previously edited chunks without a known site. Exclude huts within three chunks of a dungeon candidate. Dungeons have a two-wide staircase, sealed old hatch, ruin brick ID 48, fixed torch lights and loot. Huts sometimes get a crate.
- SaveData.sites prevents refilling crates. Machines.SeedCrate registers initial loot without recursively generating the chunk. Tree tap updates run outside enumeration because ground queries may generate loot. Site guard IDs use chunk key × 4 + marker index. Two guards appear on approach between 9 and 30 blocks, subject to the six-goblin cap. Dead guards persist via defeatedGuards. Live guards may respawn at their posts when revisited. Nearby sites suppress routine spawning.

### Phase 3 D — texture and atmosphere pass verified

Original runtime atlas changes include muted vegetation, stone strata, clustered ore colours, cooler worn steel, copper patina, machine and pump details, framed pipe glass and ruin masonry. Chunk face colour now smooths underground exposure and darkens ruin walls. VoxelUnlit and VoxelWater add distance haze computed at vertices. VoxelLights skips out-of-radius lights before square root. LightSystem reuses the 16-light budget for loaded site torches. No external texture pack was copied.

The 18 December pass adds `Assets/Scripts/World/MachinePanels.cs` and its metadata. The file draws original 32 × 32 faces for the generator, electric and blast furnaces, solar panel, grinder, Battery Box, Item Pump, crate and clay kiln. The three reference images informed the pale steel, hatches, recessed vents and warm accents. No external artwork was imported. The dials, charge bars and heat colours are painted details. Actual state still comes from the machine UI. The grinder and blast furnace artwork does not add processing behaviour.

- `World/BlockType.cs` keeps existing block IDs and front tile numbers. Add future terrain tiles at the end of the base range and increase `BaseTileCount`. The 19 additional tiles follow that range. `World/ChunkMesher.cs` selects front/back on ±Z and service panels on ±X. Placement has no orientation state.
- The original Phase 3 bake in `World/BlockAtlas.cs` used 16 px terrain enlarged for a 32 px machine atlas. The visual overhaul above replaces this with native terrain and bounded mip levels.
- `Assets/Resources/VoxelWater.shader` selects water by tile index 4 in the shared transparent pass, so blue glass or pipe windows cannot trigger water ripples. Coordinate with the liquid owner if the atlas layout changes.

## Earlier checkpoint file inventory

These paths describe the original 17 December checkpoint now in Git. For the new work see the Phase 3 D section above.

| Area | Modified tracked files |
|---|---|
| Regression checks | `Assets/Editor/AutonomiaEditorTools.cs` |
| Shaders | `Assets/Resources/VoxelLights.cginc`, `VoxelUnlit.shader`, `VoxelWater.shader` |
| Combat | `Assets/Scripts/Combat/Goblin.cs`, `GoblinSpawner.cs` |
| World lifecycle and saves | `Assets/Scripts/Core/GameManager.cs`, `Assets/Scripts/Save/SaveSystem.cs` |
| Items and inventory | `Assets/Scripts/Inventory/Inventory.cs`, `Assets/Scripts/Items/Items.cs`, `Mining.cs`, `Recipes.cs` |
| Simulation and lighting | `Assets/Scripts/Machines/Machines.cs`, `Assets/Scripts/Lighting/LightSystem.cs` |
| Player | `Assets/Scripts/Player/BlockInteraction.cs`, `BreakEffects.cs`, `PlayerModel.cs` |
| Structures | `Assets/Scripts/Structures/GoblinLoot.cs` |
| UI | `Assets/Scripts/UI/ContainerUI.cs`, `GameHud.cs`, `OptionsMenu.cs` |
| Weather | `Assets/Scripts/Weather/WeatherSystem.cs` |
| World | `Assets/Scripts/World/BlockAtlas.cs`, `BlockType.cs`, `ChunkMesher.cs`, `VoxelWorld.cs` |

The earlier checkpoint includes `Assets/Scripts/Machines/ItemTransport.cs` (partial Machines), `Assets/Scripts/Machines/PipeRouting.cs`, `Assets/Scripts/Structures/WorldSites.cs` and matching metadata. Keep item and block IDs append-only. Preserve existing .meta files.

## Validation on 18 December

- Isolated Unity 6000.7.0f1 project under `Build/Workshop-19fa/Play`. The parent directory holds ignored logs, renders and the test build. Do not copy generated folders back. The temporary runners live only in its Assets/Editor folder. Run one at a time with the editor closed.
- Passed 107 self-test checks, structure suite, drill, map, generated sound and icon coverage. TransportChecks passed 58 checks including 38 recipe checks, powered transfer, mining, routing and cargo reload. SiteDetails passed 14 checks and reproduced 38 huts, 13 bunkers and eight prisons in 160 candidate chunks. See `finalself.log`, `structures.log`, `drill.log`, `maps.log`, `audio.log`, `icons.log`, `transport.log` and `sites.log`.
- RenderChecks passed 47 checks on Direct3D 11 with an RTX 4060 Ti, including face selection, underside mapping, opaque machine panels, transparent pipes, matching low and high resolution terrain, shader support and dungeon lighting. The unlit comparison suppresses point lights while retaining the torch model. The editor still logs a Unity SearchDatabase startup exception before Play Mode checks. The command-line C# compile reported nine warnings and no errors.
- `finalview.log` recorded a synthetic 64-step movement sample across a platform with 32 extra generators and torches. The editor averaged 25.316 ms per World.Update including chunk streaming, 0.051 ms per LightSystem.Update at the 16-light cap and 0.019 ms per Machines.Step. These direct calls omit normal frame scheduling and GPU time. Profile streaming in a running player before changing mesh budgets.
- Windows Mono build succeeded (92 MB). The standalone combat smoke test logged three forced goblins, health 20 to 0 in two seconds and SMOKETEST FINISHED. See `windows.log` and `smoke.log`. No interactive survival or listening session was performed.

## Earlier validation evidence and known issues

- Phases 1 and 2 used isolated Unity copies. Phase 1 passed 91 self-test checks and 14 focused Play Mode checks. Phase 2 passed 101 self-test checks, icon coverage and 50 Play Mode checks, including save recovery. Windows builds and combat smoke tests completed for both. Many tests invoke gameplay methods directly. Manual input and long-session balance remain open.
- Phase 3 scratch project **Build/Phase3-b73e/Play** is ignored by Git. It contains temporary editor runners under Assets/Editor, logs in its parent directory, local sample saves and line.png. They remain on this computer for continuation. Do not copy its generated folders back. Refresh only source inputs in an isolated test copy when needed. Multiple runners share a session flag and assume the project's disabled domain reload. Use one entry point per invocation.
- Built-in entry points are `Autonomia.EditorTools.AutonomiaEditorTools.SelfTest`, `Autonomia.EditorTools.StructureTests.Run`, `Autonomia.EditorTools.IconPreview.Export` and `Autonomia.EditorTools.BuildTools.BuildWindows`. The built game accepts `-batchmode -nographics -smoketest`. Check test logs and exit codes. The smoke test forces close combat and does not measure encounter frequency.
- Phase 3 stageA.log passed 103 checks **before** the subsequent stages. tech.log, paths.log and transport.log passed. The transport runner passed 58 checks including all recipes present then, normal-stone mining, battery charge, no passive extraction, insufficient power, cross-chunk vertical routing, breakage, full containers, rerouting, machine input/output, cargo sprite and a mid-trip disk reload.
- sites.log and details.log failed initially because two neighbouring sites produced four guards. The spacing fix passed spaced.log using `Autonomia.EditorTools.SiteDetails.Run`. In 160 candidate chunks at seed 12345 it found 38 huts, 13 bunkers and 8 prisons. Stairs, guard count, player edits, depleted loot, defeated guards and border meshing passed. blueprints.log passed the separate structure suite. These are sample counts, not guaranteed rates.
- The earlier visual.log passed eight checks and captured a daylight scene. The 18 December renders above supersede that visual review.
- Unity Editor repeatedly logged a SearchDatabase startup ArgumentOutOfRangeException during Play Mode. Checks still completed. C# compilation had eight existing obsolete-API warnings. No game compilation error was outstanding at the pause.
- **Risks to check, not confirmed failures** — multiple pumps competing for the last destination space or scarce power, sustained route search cost, exact cargo appearance at bends, disconnect/reconnect under load, old saved worlds with construction near new sites, collision and lighting at stair entrances, live guards after leaving and returning. The pump rechecks capacity but does not reserve a slot across pumps. A stalled item stays in its pump.
- Earlier audit flagged delete-then-move save replacement, no backup recovery, world exit after a failed save, no terrain generator version, unsaved loose drops/time/weather, synchronous chunk generation and remeshing, world-wide machine ticking, and the 20,000-node electrical traversal cap. The cursor/grid recovery fix addresses an independent problem. Avoid claiming these other risks were fixed.

## Remaining roadmap and open decisions

1. Review the survival checks above with Oliver. Choose the next assignment with him. The most expensive measured operation was streaming fresh chunks.
2. Phase 2 C still includes the Powered Extractor for Raw Rubber. It needs casings, power checks, timed processing, input/output UI, persistent progress and pipe endpoints. Anvil-only plate production supersedes the earlier Material Former proposal.
3. Phase 2 D still needs the rechargeable Basic Chainsaw for logging and melee. Reuse the now-existing Battery Box and charged stack convention. Phase 2 E needs consistent 50% item loss, a safe persistent grave with recoverable inventory and no duplication. Decide rounding and treatment of the locked recipe book before implementing. Phase 2 F overlaps the current visual work. Profile and assess remaining lighting and quality options before adding effects.
4. Earlier backlog remains open for temporary hunger/food disable and Stone Age fog with real chunk visibility savings. Playtest the map, sound mix and ore distribution before further balancing.
5. Longer-term README goals include geographic biomes, farming, chunk loaders, later mining tiers, oil, nuclear power, persistent world time and difficulty, the asteroid threat, rocket and Moon. Current sky asteroids are decorative. The day defaults to 600 seconds versus 1,200 in the diary.
6. No material decision is pending for the drill. Open design questions are whether the Item Pump name should stay, whether current gear costs, tool capacities and site density feel right, and when to replace fallback item icons. The earlier audio report still needs Oliver's listening confirmation.
