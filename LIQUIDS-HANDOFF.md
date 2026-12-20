# Liquids and oil: status

**Done and checked outside Unity, not yet played in the game. Not committed.**

## Checked
- The whole game compiles (plain .NET build against Unity's DLLs; Unity itself was not run).
- Physics harness (runs the real LiquidSystem code against a small fake world): 19 of 19 checks pass:
  spread 7 with levels 1-7, draining, falling, drop search, infinite water, oil slower and finite, lava spread 4,
  water + lava = stone, lava + oil = fire, fire burns out, oil floats, save and load, drained liquid leaves no edits in the save.
- Oil harness (real world generator, 4 seeds): about 9.5 pools per 100 chunks in regular stone, about 0.1 in soft and in hard
  stone, average about 106 blocks, springs 1 per 38-47 chunks, 0 oil blocks touching open space in 12 real pools.

## Still to do
1. Play-test in the game (dev mode, F1): F7 oil numbers, F8 water / F9 oil / F10 lava at the cursor. Look at flowing
   liquid drawing, oil swimming, fire, saving mid-flow.
2. Commit. My liquid changes share files with other sessions' unfinished edits (BlockType, BlockAtlas, ChunkMesher,
   VoxelWorld, WorldGenerator, Items, Mining, PlayerController, SaveSystem, GameManager), so they can't be committed
   on their own without sweeping that work in. Commit together once Oliver says so.
3. Delete this file.
