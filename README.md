# Autonomia (working title)

Open-world survival automation game in Unity, Tekkit style. This README is the design diary and the source of truth. Nothing here has to work yet; Claude Code implements it step by step.

**How we work:** Oliver designs, tests and gives feedback. Claude Code writes all the code. Build in small steps, and each step must run before the next one starts.

## Core idea

- Survival plus automation, inspired by Tekkit: Buildcraft (pipes) and Industrial Craft (power and machines).
- Eco-style asteroid timer: a meteorite will kill you unless you stop it. It is visible in the sky and gets bigger as the timer runs down.
- Progression is gated by tools and tech, not boss fights (Valheim-style gates, Vintage Story-style execution).
- Look: 100% blocky, Minecraft style. No Blender at first.
- Placeholder, ugly textures are fine at first. Priority is that the game runs properly.
- Later polish idea: textures with depth, like 3D Minecraft texture packs (e.g. parallax mapping).

## Tiers

### Tier 0: Stone Age (current focus)
- Surface only, no real mining.
- Chop trees with a flint axe, Vintage Story style: hit the base for about 30 to 60 seconds depending on tree size, the whole tree comes down, and the axe wears out fast.
- Find rubber trees (needed later).
- Make flint tools. Flint cannot mine iron.
- Find iron pebbles lying on the surface.
- Mine clay by hand. Build a 4x4 clay charcoal kiln and a clay bloomery.
- Put iron pebbles and charcoal in the bloomery to get the first iron, then make the iron pickaxe. The pickaxe is the gate to tier 1.

### Tier 1: Soft stone
- Needs the iron pickaxe.
- Ores: iron, copper, coal, and maybe tin, zinc and nickel.
- Diamond moment: a rare special metal called **Cobaltine**, used to build the **drill**.
- Tech: basic power generator (burns coal), basic electric furnace, a very weak and expensive solar panel, and a basic battery.
- Pipes start here, made from iron (copper is reserved for electric wire). Zinc is a support metal (brass with copper, galvanizing, batteries), not a pipe metal.
- Automatic rubber: an automatic tree tap on a rubber tree pours liquid rubber through waterproof pipes into a tank, and a powered rubber extractor draws it out and makes rubber. The tap needs no power and never drains its tree. An item pump moves the rubber on. (Recipes and speeds are placeholders, in `RubberSettings.cs`.)

### Tier 2: Regular stone
- Not 100% decided yet.
- Gold (good for electronics, maybe a first simple computer) and oil as the diamond moment.
- Oil is extracted with a pump, which brings in plastic production and fluids as a new mechanic.
- Macerator (or similar) to double ore production.

### Tier 3: Hard stone
- Uranium is found here and the player starts building nuclear reactors.
- Heavy industry tier leading up to space. The rest is open. Idea (not confirmed): a rare, dangerous glowing ore needed for the rocket engine.

### Tier 4: The Moon
- Build a rocket and make rocket fuel (from oil).
- Endgame: destroy the meteorite on the moon.
- Idea, not locked in: a giant laser that needs a huge amount of power, and the power has to be generated on the moon itself.

## Drill and stone layers
- Each stone layer has its own rare "diamond moment" find that makes the player say "holy shit, I found it".
- The drill is not a hard lock. A normal pickaxe can still mine the next rock type, but very slowly and it wears the pickaxe fast, like deepslate in Minecraft. The drill makes it practical.

## Automation
- Buildcraft-style pipes are the main way to move items.
- No wooden pipes. A separate machine block, powered by electricity, pulls items out of a crate and pushes them into the pipe (name not decided).
- Storage containers are called **crates**, not chests.
- Power is generator, solar and battery. No windmills.

## Survival
- Food (not 100% decided, for now): kill chickens for meat; find crops in the wild, plant their seeds, later grow grain for flour and bread. Simple growing system.
- Farming: five crops grow wild in small, rare patches, each in its own biome: beetroot (hills), kale (spruce forest), onion (mountains), beans (oak forest), wheat (plains). Right click picks one and gives its seeds. Till grass or dirt with a hoe, plant the seeds; every crop has three stages and takes 4 to 6 minutes. No water needed. Wheat cannot be eaten raw and has no use yet (flour and bread come later).
- Automatic farming block (tier 1), Industrial automatic farming block (tier 2) and Advanced automatic farming block (tier 3): powered; each harvests every ripe crop in a radius (9 x 9, 15 x 15 and 23 x 23 blocks) and plants it again. The harvest leaves by item pump and pipes. The seeds it needs are in a locked store: they can go in, but only come out when the block is broken.
- Enemies: goblins, mostly in caves.
- The player spawns with a recipe book in hotbar slot 0 showing all crafting recipes (like NEI/JEI in Minecraft).

## Difficulty and timer
| Difficulty | Asteroid timer |
|---|---|
| Peaceful | No asteroid (sandbox) |
| Easy | 365 days |
| Normal | about 8 months |
| Hard | 6 months for now (may change once the game's difficulty is known) |

Days are in-game days, each as long as a Minecraft day (20 real minutes).

## World generation
- Randomly generated, limited in size but still very big, like Vintage Story. Seed-based generation is a suggestion, not yet confirmed.
- Only chunks near the player are loaded. A placeable chunk loader block keeps an area running so machines and pipes keep working.
- About 500 blocks deep, deeper than Minecraft.
- Layer split: soft stone about 100, regular stone about 250 (biggest), hard stone about 150 (smallest). Soft stone is a thin crust on top, hard stone goes all the way down.
- Caves exist in every layer, but never cross between different rock types. Deeper layers can only be reached by digging through.
- Biomes: plains in the middle, ice in the north, desert in the south. Only these three for now. Trees and rubber trees can be found in the ice and desert too.

## Technical notes
- Engine: Unity.
- Decide early how blocks and chunks are stored, because pipes and machines are painful to fix later. Tell Claude Code this up front.
- Get save and load working early, since the world has a timer and test worlds will otherwise be lost.
- Performance: render distance limit and fog for big open caves.

## Suggested build order
1. A block world you can walk around in.
2. Stone layers and caves.
3. Mining and the tier 0 chain (chop, clay, kiln, bloomery, iron pickaxe).
4. Save and load.
5. One machine and pipes.
6. Everything after that, tier by tier.
