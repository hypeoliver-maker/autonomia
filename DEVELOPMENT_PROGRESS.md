# Autonomia development checkpoint

**Paused 17 December 2026 at Oliver's request.** Phase 3 stages A–C are implemented with automated coverage. Stage D is in progress. Resume from the working tree, not from HEAD alone. No development or Unity test was started during this checkpoint.

## Resume here

1. Read `AGENTS.md`, `CLAUDE.md`, this file, `GAMEPLAY_CHECKLIST.md` and the design diary in `README.md`. Run `git status --short --branch` again. Multiple Codex and Claude sessions share this checkout. Re-read each file immediately before editing. The older checklist understates work done in Phase 3, especially the Basic Drill, charging and visuals. The generator recipe also gained a gear.
2. **The very next operation was a visual check, before more code changes.** Use the isolated Unity copy to capture the generated hut exterior and dungeon interior with its lights, then compare them to the daylight conveyor render. The last successful capture is [line.png](Build/Phase3-b73e/line.png). It shows a copper ingot inside the pipe, a pump, battery, crates, furnace and sample ores on a test platform. The hut and underground captures have not been made.
3. Use a fresh game world at seed **12345**. In the last run, hut key **134777** was chunk **269,277** near X 5390, Z 5550. Dungeon key **134769** was chunk **269,269** with stairs at X 5389–5390, Z 5380–5386. Keys use X × 500 + Z. Use generated ground height at local (10,6), subtract six for dungeon floor. Approach from outside 30 blocks in survival to see guards. Dev mode suppresses them. Inspect entrance clearance, light falloff, unlit visibility, loot and the transition back to daylight. Let chunk meshes and light updates settle before capturing. For a test harness, use the existing render runner in the copy as a starting point.
4. Finish Phase 3 validation on the **combined** source. Rerun the self-test, structure tests, technology/transport and site checks, icon coverage, Windows build and standalone smoke test. Profile movement through regions with machines and lights. Only then update Stage D and reconcile stale rows in the checklist. No Phase 3 Windows build has been verified yet.

## Workspace and preservation

- Shared checkout is `C:\Users\hypeo\Desktop\Autonomia`. Git branch is `world-generation-and-seed`, HEAD `6208ee2` (Goblins, combat and breaking animation, plus all sessions' pending work). Git identity is configured. Nothing was staged or committed at the pause.
- Before adding this handoff, Git showed **26 modified tracked files**, **three new scripts with three new .meta files** and **GAMEPLAY_CHECKLIST.md** untracked. This handoff is an additional untracked file. The changes span several assignments. All 32 changed or new asset files matched the isolated Phase 3 copy by SHA-256 at checkpoint. The latest source is saved locally. Git diff whitespace check passed. Windows line-ending conversion warnings were present.
- **Recommend a reviewed checkpoint commit** such as `Checkpoint gameplay, industrial automation and seeded exploration`. Review the diff and untracked files with Oliver first. Stage only confirmed files by explicit path, including new script metadata, and inspect the staged diff. Never sweep up other sessions' work, stash, switch branches, revert or reset. Do not commit the scratch copy or logs.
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
- Hammer recipe `III / ISI / .S.` uses five iron ingots and two sticks. Hammer plus one iron, copper or tin ingot in either grid gives one matching plate. The hammer stays until use 90. Eight iron plates around an empty centre make one casing. Generator, electric furnace and Battery Box use casings. Solar panels require a generator.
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

### Phase 3 D — implemented, awaiting final validation

Original runtime atlas changes include muted vegetation, stone strata, clustered ore colours, cooler worn steel, copper patina, machine and pump details, framed pipe glass and ruin masonry. Chunk face colour now smooths underground exposure and darkens ruin walls. VoxelUnlit and VoxelWater add distance haze computed at vertices. VoxelLights skips out-of-radius lights before square root. LightSystem reuses the 16-light budget for loaded site torches. No external texture pack was copied.

## Files in progress

All paths below are relative to the project root. This is the observed worktree inventory, not permission to stage files automatically.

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

New untracked scripts with matching .meta files are `Assets/Scripts/Machines/ItemTransport.cs` (partial Machines), `Assets/Scripts/Machines/PipeRouting.cs` and `Assets/Scripts/Structures/WorldSites.cs`. New root documents are `GAMEPLAY_CHECKLIST.md` and `DEVELOPMENT_PROGRESS.md`. Keep item and block IDs append-only. Preserve existing .meta files.

## Validation evidence and known issues

- Phases 1 and 2 used isolated Unity copies. Phase 1 passed 91 self-test checks and 14 focused Play Mode checks. Phase 2 passed 101 self-test checks, icon coverage and 50 Play Mode checks, including save recovery. Windows builds and combat smoke tests completed for both. Many tests invoke gameplay methods directly. Manual input and long-session balance remain open.
- Phase 3 scratch project **Build/Phase3-b73e/Play** is ignored by Git. It contains temporary editor runners under Assets/Editor, logs in its parent directory, local sample saves and line.png. They remain on this computer for continuation. Do not copy its generated folders back. Refresh only source inputs in an isolated test copy when needed. Multiple runners share a session flag and assume the project's disabled domain reload. Use one entry point per invocation.
- Built-in entry points are `Autonomia.EditorTools.AutonomiaEditorTools.SelfTest`, `Autonomia.EditorTools.StructureTests.Run`, `Autonomia.EditorTools.IconPreview.Export` and `Autonomia.EditorTools.BuildTools.BuildWindows`. The built game accepts `-batchmode -nographics -smoketest`. Check test logs and exit codes. The smoke test forces close combat and does not measure encounter frequency.
- Phase 3 stageA.log passed 103 checks **before** the subsequent stages. tech.log, paths.log and transport.log passed. The transport runner passed 58 checks including all recipes present then, normal-stone mining, battery charge, no passive extraction, insufficient power, cross-chunk vertical routing, breakage, full containers, rerouting, machine input/output, cargo sprite and a mid-trip disk reload.
- sites.log and details.log failed initially because two neighbouring sites produced four guards. The spacing fix passed spaced.log using `Autonomia.EditorTools.SiteDetails.Run`. In 160 candidate chunks at seed 12345 it found 38 huts, 13 bunkers and 8 prisons. Stairs, guard count, player edits, depleted loot, defeated guards and border meshing passed. blueprints.log passed the separate structure suite. These are sample counts, not guaranteed rates.
- visual.log passed eight checks using `Autonomia.EditorTools.RenderChecks.Run` with Direct3D 11 and an RTX 4060 Ti. Both voxel shaders were supported and the window/metal alpha check passed. A daytime test image was inspected. **Do not use -nographics for screenshots.** No final cave image, FPS baseline or broad manual gameplay test exists.
- Unity Editor repeatedly logged a SearchDatabase startup ArgumentOutOfRangeException during Play Mode. Checks still completed. C# compilation had eight existing obsolete-API warnings. No game compilation error was outstanding at the pause.
- **Risks to check, not confirmed failures** — multiple pumps competing for the last destination space or scarce power, sustained route search cost, exact cargo appearance at bends, disconnect/reconnect under load, old saved worlds with construction near new sites, collision and lighting at stair entrances, live guards after leaving and returning. The pump rechecks capacity but does not reserve a slot across pumps. A stalled item stays in its pump.
- Earlier audit flagged delete-then-move save replacement, no backup recovery, world exit after a failed save, no terrain generator version, unsaved loose drops/time/weather, synchronous chunk generation and remeshing, world-wide machine ticking, and the 20,000-node electrical traversal cap. The cursor/grid recovery fix addresses an independent problem. Avoid claiming these other risks were fixed.

## Remaining roadmap and open decisions

1. Finish Phase 3 D review and combined validation above. Oliver has not selected the next development priority beyond that. Keep further work to one agreed stage at a time.
2. Phase 2 C is outstanding. Powered Extractor converts one Raw Rubber to three Rubber. Powered Material Former converts one registered ingot to its plate without hammer wear. Both need casings, power checks, timed processing, input/output UI, persistent progress and pipe endpoints. The Item Pump is a different machine.
3. Phase 2 D still needs the rechargeable Basic Chainsaw for logging and melee. Reuse the now-existing Battery Box and charged stack convention. Phase 2 E needs consistent 50% item loss, a safe persistent grave with recoverable inventory and no duplication. Decide rounding and treatment of the locked recipe book before implementing. Phase 2 F overlaps the current visual work. Profile and assess remaining lighting and quality options before adding effects.
4. Earlier backlog remains open for inventory-integrated recipe book with ingredient autofill, temporary hunger/food disable, Shift-click transfers and maximum crafting, minimap and discovered world map, named waypoints and safe home teleport, Stone Age fog with real chunk visibility savings, material-specific steps/impacts and lower cave exposure versus more viable buried veins. Ore **textures** changed, ore distribution did not.
5. Longer-term README goals include geographic biomes, farming, chunk loaders, later mining tiers, oil, nuclear power, persistent world time and difficulty, the asteroid threat, rocket and Moon. Current sky asteroids are decorative. The day defaults to 600 seconds versus 1,200 in the diary.
6. No material decision is pending for the drill. Open design questions are whether the Item Pump name should stay, whether current gear costs, tool capacities and site density feel right, and when to replace fallback item icons. The earlier audio report still needs Oliver's listening confirmation.
