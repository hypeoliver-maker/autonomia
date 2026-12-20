# Crate upgrades

| Crate | Slots | Grid | Center for direct crafting | Outer eight plates |
|---|---:|---:|---|---|
| Basic | 9 | 9 × 1 | Flint saw | Eight planks instead of plates |
| Iron | 27 | 9 × 3 | Basic crate | Iron |
| Bronze | 81 | 9 × 9 | Iron crate | Bronze |
| Gold | 243 | 27 × 9 | Bronze crate | Gold |

Use the crafting table. Leave the center of the plate ring empty to make an upgrade kit. Hold the kit and right-click the preceding crate tier to expand it in place. A wrong kit does nothing. Iron and bronze casings now require a stick in the center. Smelt gold ore into a gold ingot, then use three hammer strikes on the anvil or an ingot smasher for the plate.

Every crate shows all slots at once. The gold grid scales down when the recipe browser opens. Shift-click transfers across the entire container.

Click **Quick Stack** beside the crate's Sort button to deposit backpack items of types already in the crate. Compatible stacks fill first, then empty slots. Unmatched items and excess quantities stay in their original backpack slots. The hotbar and cursor stack stay untouched.

Click **Sort** beside Storage or Backpack to organize only that area alphabetically. Matching stacks merge up to their normal limits. Backpack sorting skips all nine hotbar slots, including empty slots and partial stacks. Sorting leaves crafting ingredients, the cursor stack and tool charge or wear intact.

Breaking a crate releases the contents as ordinary world stacks. Survival also drops the empty crate. The developer mode rule still suppresses the block item. Collect spills before leaving the world or the usual ten-minute despawn time. Ground items are not saved.

## Maintenance

- The original crate keeps block ID 34. Iron, bronze and gold use appended IDs 115–117. Existing saves use the same world edits and machine slot arrays. An inventory item has no nested storage. Avoid loading upgraded saves in older players.
- `Machines/Crates.cs` defines the kit progression and capacities. Upgrades prepare a larger array and keep the same block entity. The synchronous world edit bypasses destruction for this prepared transition. The selected kit is consumed only after a successful edit.
- `Machines.OnBlockChanged` owns the crate spill. Do not drain it separately in the player interaction path. Crate drops bypass ordinary drop count eviction so consecutive large spills can coexist. Each world stack still has a render object, so very large spills can temporarily increase rendering cost.
- `ContainerUI` passes the original slot array and absolute indices to the shared slot handlers. Pipe routing and Shift-click inspect all slots. Reinforcement tiles follow the existing atlas tiles.

## Verification

With the editor closed, run `Autonomia.EditorTools.CrateTests.Run` via Unity batch mode. It checks craft and fill, invalid and repeated kits, capacities, transfer, wear, charge, save serialization, and a powered route with items in flight. Run the normal self-test and power tests as well.

For a player check, fill a basic crate, upgrade it through all tiers while connected to a pump, then save and reopen the world. Check the last gold slot, Shift-click in both directions, break the crate and count the stacks. Repeat with two full gold crates before picking anything up.
