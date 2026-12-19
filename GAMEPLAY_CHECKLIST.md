# Autonomia gameplay roadmap

| # | Task | Status |
|---|---|---|
| 1 | Reduce nighttime goblin spawns and detection | Tested and completed |
| 2 | Investigate and soften unintended environmental noise | Automated checks passed, awaiting listening test |
| 3 | Integrate the recipe book and fill crafting grids | Passed automated Windows UI and recipe checks |
| 4 | Temporarily disable food and hunger | Not started |
| 5 | Shift-click stack transfers and bulk crafting | Passed automated UI, capacity and wear checks |
| 6 | Remove enemy kill notifications | Tested and completed |
| 7 | Minimap, explored map (M), saved waypoints and one home with teleport | Implemented, awaiting playtest |
| 8 | Collect flint and iron pebbles with right-click | Tested and completed |
| 9 | Stone Age distance fog and chunk visibility | Not started |
| 10 | Material-specific footsteps, impact sounds, pickups and machine hum | Updated and checked programmatically, listening test pending |
| 11 | Balance exposed cave ores and buried veins | Ore rework in 26152be, balance needs playtesting |
| 12 | Tier 2 Quarry | Automated checks passed, manual playtest pending |
| 13 | Three-hit anvil forging | Automated checks passed, manual playtest pending |
| 14 | Original effects, goblin voices, storms and silent inventory | 302 clips checked, in-game listening pending |

Use **Tested and completed** after gameplay checks pass. Record the reason for any **Blocked** task.

## Sound playtest

- In survival let a swordsman and a crossbowman spot you separately. Listen for occasional chuckles from the right direction. Repeatedly breaking line of sight should not cause chatter.
- Use F6 in developer mode to cycle to a thunderstorm. Compare short and long lightning delays and move under a roof during a rumble. Check rain, machine loops and speech against the volume controls.
- Open and close inventory with E, scroll the hotbar and use number keys. These actions should be silent. Check footsteps, breaking wood, anvil hits and multiple generators together.

## Anvil playtest

- Find the anvil and hammer in the item book. Check the pointed horn, hand position, recoil and impact sounds. The ingot should spread and get thinner on each hit, flash hot and cool back to its own colour.
- Try iron, copper and tin. Aim away during a swing, save after two strikes, finish on reload and right-click with a full bag. Free a slot and collect the plate once. Break a loaded anvil with another tool and pick up the contents.

## Quarry playtest

- Face each direction with the controller selected. Check the green footprint, red overlap warning, frame feet on slopes and clearance around the gantry. Right-click to Start, Pause and Resume.
- Feed 4 kW. Verify the motor, moving head, cracks, sparks of rock and panel counts. Check the target position when water, a tree or a player block stops work. Clear it manually.
- Try both an Iron Pipe directly to a crate and an Item Pump followed by Iron Pipes. Fill the crate and all 27 slots. Shift-click output, save during a stroke, travel away and return. Dismantle and collect the loose contents before leaving.

## Gameplay polish checks for Oliver

- In survival press E, search for planks, inspect the log and rubber log variants and fill the grid. Test a three-wide recipe at a crafting table. In developer mode Ctrl-click inspects and ordinary clicks still give items.
- Try Shift-left transfers in a crate, kiln, generator and Battery Box. Test a full bag, partial stacks, a worn hammer and a charged drill. Hover and press 2–9 to swap with the hotbar. Slot 1 stays locked. Double-click to gather, left-drag to divide, right-drag for singles.
- Shift-click the result of eight logs. Expect 32 planks. Test hammer breakage on the last plate.
- Mine, release and switch targets on stone, wood, glass and cables. Listen for footstep cadence, mining fatigue, quieter UI and distinct final breaks with different SFX settings.
- Explore a new area for the sparser structures. Try a tap on each horizontal rubber log face and reopen the world. Check the bucket against the clicked trunk.

## First assignment verification

Unity 6000.7.0f1 passed 91 self-test checks and the structure suite on an isolated project copy.
A temporary headless Play Mode runner passed 14 checks using the gameplay methods directly.
It advanced spawn checks, tested sight through a wall and pursuit distance, verified a lethal sword
hit without a kill message, and checked repeated pickup, full inventory, stack limits and dev mode.
It also checked thunder gain, cancellation and the generated waveform.
The Windows build completed its combat smoke test. Three forced spawns killed the stationary
player in two seconds. This checks close combat, not natural encounter frequency.

For the remaining listening check, use F1 to enable developer mode and F6 to cycle to Storm.
Compare outdoors with a one-block roof, adjust SFX volume during a rumble and return to the title.
Confirm the reported noise is gone and that outdoor thunder still sounds natural.

## Phase 2

| Stage | Feature | Status |
|---|---|---|
| A | First-person camera only | Tested and completed |
| A | Inspect terrain shaders and lighting | Tested and completed |
| B | Craftable hammer with 90 uses | Tested and completed |
| B | Iron, copper and tin plates | Tested and completed |
| B | Machine casing | Tested and completed |
| B | Require casings in machine recipes | Tested and completed |
| B | Preserve crafting and cursor overflow on close and save | Tested and completed |
| C | Powered Extractor for raw rubber | Not started |
| C | Powered Material Former for plates | Superseded by anvil-only production |
| D | Battery Box charging and Basic Drill | Tested and completed in Phase 3 A |
| D | Basic Chainsaw for logging and combat | Not started |
| E | Death loss, persistent graves and item recovery | Not started |
| F | Improve shaders and terrain lighting | Implemented and rendered in Phase 3 D |
| F | Cave darkness, fog and transitions | Dungeon and stairs inspected, manual traversal pending |
| F | Optimize and profile visual effects | Initial CPU sample complete, continuous FPS and GPU profiling pending |

### Stage A lighting inspection

The built-in pipeline uses vertex colours for face shading and cave depth, with vertex alpha
controlling sky exposure. VoxelUnlit and VoxelWater apply night tint, fog and up to 16 nearby
lights per fragment. Stage F should preserve the existing mesh data and light budget.

### Stage B crafting

The Tier 1 recipe book includes the hammer, anvil and casing. At a crafting table use
`III / ISI / .S.` for a hammer, where I is an iron ingot, S is a stick and a dot is empty.
Craft the anvil with `III / .I. / III`. Right-click it with one iron, copper or tin ingot.
Left-click three times with the hammer and right-click to take the plate.
The hammer lasts 90 finished plates. Eight iron plates around an empty
centre make one casing.

- Generator — casing above a clay kiln, iron gear on the left and copper coil below.
- Electric furnace — copper wire above a clay kiln, casing on the left and copper ingot on the right.
- Battery Box — replace the bottom middle plank in the old recipe with a casing.
- Solar panel — still consumes a generator, so it already includes a casing.

### Stage A and B verification

Unity 6000.7.0f1 passed 101 self-test checks and the icon coverage check. Temporary headless
Play Mode checks verified the camera, swing animation, respawn, all 32 crafting recipes,
blocked outputs and a disk save/load of a worn hammer, plate and casings. These checks called
gameplay methods directly. Manual mouse and keyboard playtesting remains open.
The Windows build succeeded and its standalone combat smoke test finished.

Closing a panel or saving returns the cursor and grid contents to inventory. If space runs out,
the world retains the remaining items and retries every half second during play with panels closed.
The final Play Mode run passed 50 checks, including partial stacks, two saves with an open table,
world isolation, worn hammer recovery and a second reload after recovery.
Unity Editor logged a SearchDatabase startup exception before the checks ran.

## Phase 3

| Stage | Feature | Status |
|---|---|---|
| A | Iron gears and Advanced Circuit | Tested and completed |
| A | Basic and Industrial Drills, charge and mining tiers | Tested and completed |
| B | Iron Pipes, visible transport and powered Item Pump | Tested and completed |
| C | Seeded huts, dungeons, encounters and loot | Tested and completed |
| D | Terrain, machinery and underground atmosphere | Tested and completed |

### Stage D verification on 18 December 2026

Unity 6000.7.0f1 rendered [nine block designs](Build/Workshop-19fa/workshop.png),
[pipe cargo](Build/Workshop-19fa/line.png), [a hut](Build/Workshop-19fa/hut.png) and the
[dungeon](Build/Workshop-19fa/dungeon.png) at seed 12345. Heat and gauges are decorative.
The isolated Windows build passed its combat smoke test. See DEVELOPMENT_PROGRESS.md
for the test counts, CPU sample and manual survival checks.



