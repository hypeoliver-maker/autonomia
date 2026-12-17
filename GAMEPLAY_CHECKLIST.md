# Autonomia gameplay roadmap

| # | Task | Status |
|---|---|---|
| 1 | Reduce nighttime goblin spawns and detection | Tested and completed |
| 2 | Investigate and soften unintended environmental noise | Implemented, awaiting Unity testing |
| 3 | Integrate the recipe book and fill crafting grids | Not started |
| 4 | Temporarily disable food and hunger | Not started |
| 5 | Shift-click stack transfers and bulk crafting | Not started |
| 6 | Remove enemy kill notifications | Tested and completed |
| 7 | Minimap, explored map (M), saved waypoints and one home with teleport | Implemented, awaiting playtest |
| 8 | Collect flint and iron pebbles with right-click | Tested and completed |
| 9 | Stone Age distance fog and chunk visibility | Not started |
| 10 | Material-specific footsteps, impact sounds, pickups and machine hum | Implemented, awaiting listening test |
| 11 | Balance exposed cave ores and buried veins | Not started |

Use **Tested and completed** after gameplay checks pass. Record the reason for any **Blocked** task.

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
| C | Powered Material Former for plates | Not started |
| D | Battery Box charging and Basic Drill | Not started |
| D | Basic Chainsaw for logging and combat | Not started |
| E | Death loss, persistent graves and item recovery | Not started |
| F | Improve shaders and terrain lighting | Not started |
| F | Cave darkness, fog and transitions | Not started |
| F | Optimize and profile visual effects | Not started |

### Stage A lighting inspection

The built-in pipeline uses vertex colours for face shading and cave depth, with vertex alpha
controlling sky exposure. VoxelUnlit and VoxelWater apply night tint, fog and up to 16 nearby
lights per fragment. Stage F should preserve the existing mesh data and light budget.

### Stage B crafting

The Tier 1 recipe book includes the hammer, plates and casing. At a crafting table use
`III / ISI / .S.` for a hammer, where I is an iron ingot, S is a stick and a dot is empty.
Put the hammer and one iron, copper or tin ingot anywhere in either grid for one plate.
The hammer stays in its slot until the 90th plate. Eight iron plates around an empty
centre make one casing.

- Generator — casing above a clay kiln, copper coil below.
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
| D | Terrain, machinery and underground atmosphere | In progress |



