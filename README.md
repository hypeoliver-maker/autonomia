# Autonomia (working title)

Open-world survival automation game in Unity, Tekkit style. This README is the design diary and the source of truth. Nothing here has to work yet; Claude Code implements it step by step.

**How we work:** Oliver designs, tests and gives feedback. Claude Code writes all the code. Build in small steps, and each step must run before the next one starts.

## Core idea

- Survival plus automation, inspired by Tekkit: Buildcraft (pipes) and Industrial Craft (power and machines).
- Eco-style asteroid timer: a meteorite will kill you unless you stop it. It is visible in the sky and gets bigger as the timer runs down. The first nights it looks like a shooting star far away, by day it is hard to see, and it grows a little every day. Look at it to read how many days are left. It always hangs in the same place in the sky. Nothing happens at zero yet. Every number is in `Asteroid/Asteroid.cs`.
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
- **Lithium** for batteries (lithium cells, data cartridges, power cores).
- **Research** (from the end of tier 2): an AI research table, with server racks cabled to it, a small data center. It takes data cartridges and a lot of power. Without power it stops, but nothing is lost. What is found out counts for everybody in the world. It locks only the big things: power armor, power claw, tier 3 quarry, rocket, reactor. What is already built keeps working.
- **Power armor** (end of tier 2): made as a plain set, then improved piece by piece at the armor workbench: battery, wiring, plating, night vision (key V), oxygen, jets with gliding, energy shield, arm motors, leg motors. No ore scanner (too strong). Getting the set is quick, the upgrades are the long part.
- The 3 x 3 automatic crafting table really works by itself: pipes in, power, pipes out. The 4 x 4 comes in tier 3, the 5 x 5 on the moon.

### Tier 3: Hard stone
- Its ores: titanium, silver (for electronics), tungsten (needs the super-hot blast furnace), in the lower half diamonds, and uranium only in the jungles. Little ore: long tunnels from find to find, but 6 to 10 ores in every vein. Only a tier 3 drill digs them.
- **Always dark.** You see a few blocks round you and no more. Torches, lamps and night vision do nothing down there.
- **The jungle in the hard stone**: a big cave with trees, vines, a small ruin with treasure, and all the uranium. The only light is the **glowback**, a gentle animal that glows and grows beside uranium. Packs of **rotjaws** hunt there. Tunnels with moss on the floor lead to it. Radiation does not hurt you.
- **The Stalker**: tall, thin and black with pale eyes. It shows itself at the edge of your view and is gone when you look, a few times, before it ever hunts. It hits hard, runs when it is hurt and comes back. It stays away from the light of the glowbacks.
- **5 x 5 crafting table**, only for the big end products: power claw, tier 3 quarry, rocket and the automatic 5 x 5 table. Small parts stay at the small tables.
- **Power claw**: digs like a drill and hits like a weapon. Modules: 3 x 3, whole veins, power punch (two of them on at once), and digging speed, damage, battery, wiring. The **titanium quarry** digs the ores of tier 3; the advanced quarry stops at tier 2.
- Titanium machines: electric furnace, macerator, smasher, battery box, solar panel, gasoline turbine, refinery, rubber extractor, charging table, cable and crate (324 slots). They need titanium and diamond circuits. The diamond drill digs twice as fast as the Voltite drill; the diamond sword is the strongest. All numbers are in `Tier3/Titanium.cs`.
- Uranium is found here and the player starts building nuclear reactors.
- Heavy industry tier leading up to space: the rocket needs its research, silver electronics, lithium cells and tungsten nozzles.
- All numbers of this update: `DeepDark/DeepSettings.cs` and `DeepDark/PowerSuit.cs`.

### Tier 4: The Moon
- Build a rocket and make rocket fuel (from oil).
- No air: with the oxygen upgrade of the power armor you can stay as long as it has power, without it about 25 seconds. Beside your rocket you can breathe.
- Meteor showers break what you built (never the rocket) and leave **iridium**. Aliens guard the crystals of **lunite**. Also there: platinum and helium-3 (a better fuel for the reactor).
- Idea for tier 5, not locked in: ores in the meteorite itself.
- Endgame: destroy the meteorite on the moon.
- Idea, not locked in: a giant laser that needs a huge amount of power, and the power has to be generated on the moon itself.

## Drill and stone layers
- Each stone layer has its own rare "diamond moment" find that makes the player say "holy shit, I found it".
- The drill is not a hard lock. A normal pickaxe can still mine the next rock type, but very slowly and it wears the pickaxe fast, like deepslate in Minecraft. The drill makes it practical.

## Automation
- Buildcraft-style pipes are the main way to move items.
- No wooden pipes. A separate machine block, powered by electricity, pulls items out of a crate and pushes them into the pipe (name not decided).
- Storage containers are called **crates**, not chests.
- Power: generators, solar panels, windmills and battery boxes. Every tier is four times the one before it, on both sides (Oliver, 26 Dec 2026), and one generator runs two furnaces of its own tier but not one of the next: coal generator 3000 W, gasoline generator 12000 W, titanium turbine 48000 W, uranium reactor 160000 W; electric furnace 1500 W, industrial 6000 W, titanium 24000 W. Solar is free for ever, so it never beats the generator of its own tier: the best tier 2 panel makes 9900 W at noon and about half of that over a whole day. The tier 3 panel (31680 W at noon) is well ahead of the gasoline generator. The gasoline generator is the heart of tier 2 and easy to make; oil runs out. The table is at the top of `Machines/PowerSettings.cs`.
- Machine screens explain themselves with pictures, not text: in on the left, the machine's own picture in the middle filling up red (a flame, ore turning to dust, an ingot turning into a plate, a battery, a sun), out on the right, its power under it. Words only when something is wrong; the rest is told when the mouse is over it. A new machine uses the same parts (`UI/MachineFace.cs`, pictures in `UI/PanelArt.cs`).

## Survival
- Food (Valheim and Vintage Story style): there is no hunger bar and you cannot starve. You always have ten hearts and 50 stamina; food adds to them. Three different foods count at once, each for 5 to 30 minutes, giving extra hearts, extra stamina and healing that fade slowly at first and fast at the end. Below half, you can eat the same food again. Raw food does nearly nothing, cooked food is decent, and meals (bread, garden salad, chicken soup, hearty stew, fish and greens, hunter's sandwich) are what you want before a fight. Every number is in `Items/Meals.cs`.
- Combat: hitting something costs stamina (heavier weapons cost more; a miss is free), and so does the step dodge. With a sword in hand, hold the right mouse button to block: hits hurt a quarter less and you walk slower. Walk and press jump while you block for the step dodge: a hop of nearly two blocks that makes every blow already on its way miss, for 20 of your 50 stamina. Only a sword can block or dodge. Stamina comes back after a second's rest, faster the emptier it is (Valheim's rule). Sprinting uses a little (about 17 seconds on a full bar without food; then you walk until some is back). Walking, jumping and digging are free.
- Every enemy shows its attack before it lands, with its own timer: melee attacks are slow, big and easy to see coming (0.6 seconds for a wolf, over a second for an elite or a bear), and each one hurts more than it used to, so standing still costs as much as before. Bow goblins are common; crossbow goblins are rare and hurt twice as much.
- Hitting something shows and sounds: swords swoosh, and bright bits fly off, red from goblins, bears and wolves, green from spiders.
- Lava kills ten hearts in about three seconds.
- Balance goal, by tier (Oliver, 26 Dec 2026). **Tier 0:** wolves are the only enemy meant for a flint axe: one alone can be beaten, a pack kills you. **Tier 1:** goblins: a lone one beats a flint axe more often than not, an iron sword and iron armor handle a small party. **Tier 2:** goblins in the regular stone are hardened (iron helmet and shoulder plates, 1.4 times the health, 1.3 times the damage), so a goblin mine down there cannot be won with iron armor; sapphire armor wins one in four, Kelvar half. A spider nest needs some of tier 2's kit and is hard even then. **Bears** are a threat in every tier, because their claws go through 70 % of all plain armor; only power armor stops them, and in it you slaughter them. The **polar bear** of the far north is a step above that: also in the first power armor you can lose to it. No single blow kills a player who has all hearts. Every number is in `Combat/CombatSettings.cs`, armor in `Items/Armor.cs`; `-combattest duel ENEMY` in a built game lets a bot fight it in every armor and prints how often it dies.
- Armor, share of a blow it stops: iron 14 %, ruby 20, refined iron 27, sapphire 35, Kelvar 44, advanced Kelvar 53, platinum 62, power armor 50 to 80 with its plating.
- Bears, wolves and fish are never seen to appear or vanish (Oliver, 26 Dec 2026). They come and go only where nobody has a clear line to them, whichever way anybody looks: bears and wolves 80 to 124 blocks from every player, with 160 blocks between two bears and between two packs; fish in schools of three or four, 64 to 150 blocks away and first in large, empty water a player is walking to, 48 blocks apart, and they swim in round every headland: every player gets a school at their end of the water, by turns where there is room for only one. One bear or pack at a time and one school at a time, also after opening a save, joining a friend or coming back to a place. Joined players see them from as far as the host does. Every distance and cap is in `Wildlife/WildlifeSettings.cs`.
- Wolves howl from far away (more than 70 blocks) or while they are out of sight, so you hear a pack before you meet it. In a pack one begins and others join in; the further away, the softer and duller.
- Polar bears live only in the snow of the north: 1.3 times the size of a brown bear, more health, a harder and longer blow, faster, and they come for you from twice as far after one short growl.
- Goblin mazes: behind some mineshafts (tier 1) and at the end of some wooden cave walkways (tier 2) lies a maze full of goblins, with a guarded treasure room at the far end and small crates in some dead ends. Tier 2 mazes have two floors. Only in parts of a world nobody has seen yet.
- Lava frog: very rare, in the tier 2 lava lakes. It lies still with only its face out, close to the shore. Stand in front of it and its tongue pulls you into the lava. Low health, not clever.
- Blindhorn: only in tier 1 caves, semi-rare. A plated beast without eyes that hunts by sound: sprinting is loud, walking less, sneaking nearly silent, and standing still it cannot find you. It charges what it hears in a straight line. Its plates stop almost every blow, but when it runs into a wall it is stuck for a few seconds with its back open, and hits count double. Throw a flint (right click) and it charges that instead; it also runs over goblins. It leaves meat, ores and rubies.
- Goblin fortress: one in every few big stretches of open land (about 80 in a world), a hundred blocks wide. A wall with a walk and four towers, flags with a tusked skull, pennants on poles, horns and crooked spikes everywhere, a gate that is a goblin's face (you walk in through its open mouth, between the teeth), a yard with fires and tents, and a keep of three floors: crooked passages that look alike, dead ends, and 17 or more rooms (sleeping halls, mess, smithy, stores, prison, fighting pit, kennel, treasury, the chief's hall under the skull tower). About 70 goblins. Nothing breaks its walls, so you have to find the way. One goblin totem stands beside the chief's seat.
- The hunting spider leaps (Oliver, 26 Dec 2026, like the big stinger in Satisfactory): from 5 to 12 blocks away it stops, crouches for half a second, screeches and flies at you. Step aside while it is in the air; then it needs a moment to get up.
- Two goblins that only live in dungeons. The brute: huge, 240 health, slow, with a spiked ball on a chain that nearly kills in one blow and that it swings for a second and a half first. It strides forward into that blow, so step aside or well back. About one time in three it is not done: the ball comes back from the side, quicker and for less (Oliver, 26 Dec 2026, like the brute in Valheim). The beast master: a bear's skin and hood, keeps a few blocks away, points his staff for a weak shot and raises it to call a dire wolf. Only one wolf at a time, but six seconds after it falls comes the next, so go for the master. The dire wolf bites more than twice as hard as a wolf (wolves are a tier 0 threat, this one is not), has half its health, and attacks alone.
- Goblin totem: one in every fortress and one in the big underground goblin mine (tier 2). It is what the chunk totem is made of.
- The fallen dwarf kingdom: very rare (about ten in a world), behind a giant carved gate in a mountainside. A dark hall as deep as it is high, bridges, stairs, a pool at the bottom, and ruined rooms on three levels, all of stone nothing breaks. About 36 hunting spiders live there, each on its own, no nest. In one workshop the light still burns: the last dwarf, a craftsman, sells runes for gold coins. The coins are found in the crates of every other dungeon, and on brutes and beast masters, never in the kingdom.
- Runes: upgrades for powered machines, three slots beside the machine's panel. Speed (faster, more power), thrift (less power), bounty (more comes out of ore and other raw things, slower, much more power) in three strengths, and storage for battery boxes.
- Cave mushrooms: rare, in big groups on the cave floors of tier 1 and tier 2. Eat them raw or roast them in a furnace.
- Farming: five crops grow wild in small, rare patches, each in its own biome: beetroot (hills), kale (spruce forest), onion (mountains), beans (oak forest), wheat (plains). Right click picks one and gives its seeds. Till grass or dirt with a hoe, plant the seeds; every crop has three stages and takes 4 to 6 minutes. No water needed. Wheat cannot be eaten raw: three make dough, and a furnace bakes it into bread.
- Automatic farming block (tier 1), Industrial automatic farming block (tier 2) and Advanced automatic farming block (tier 3): powered; each harvests every ripe crop in a radius (9 x 9, 15 x 15 and 23 x 23 blocks) and plants it again. The harvest leaves by item pump and pipes. The seeds it needs are in a locked store: they can go in, but only come out when the block is broken.
- Enemies: goblins, mostly in caves.
- The player spawns with a recipe book in hotbar slot 0 showing all crafting recipes (like NEI/JEI in Minecraft).

## Classes and characters
- The first time you enter a world you make your character (gender, hair, face, beard, eyes, skin; ginger is one of the hair colours) and pick a class. In a friend's world you do the same when you join for the first time. The look can be changed later in the game menu, the class cannot.
- Survivor: no bonuses, no penalties. Every old world is a Survivor's.
- Engineer: every craft has a 10% chance to come out double (its special trait; not for recipes you can turn back). Knives and saws last twice as long in recipes, enemies notice it from 20% less far, Sneaking starts at 25. 20% less damage, two hearts fewer.
- Miner: sees in the dark (special trait). Digs rock 20% faster, Mining starts at 25. 40% less stamina that comes back 35% slower.
- Brawler: 15% chance to block a hit completely, 30% below half health (special trait). 20% more damage, three hearts more, Combat starts at 25. Food runs out 40% faster, runs 15% slower.
- Every number is in `Classes/PlayerClass.cs` (`ClassSettings`); the class screen writes its texts from them.

## Difficulty and timer
Chosen when a world is made and saved with it. So far it only sets the asteroid timer.

| Difficulty | Asteroid timer |
|---|---|
| Peaceful | No asteroid (sandbox) |
| Easy | 365 days |
| Normal | 240 days (about 8 months) |
| Hard | 180 days (6 months) for now (may change once the game's difficulty is known) |

Days are in-game days, each as long as a Minecraft day (20 real minutes).

## World generation
- Randomly generated, limited in size but still very big, like Vintage Story. Seed-based generation is a suggestion, not yet confirmed.
- Only chunks near the player are loaded. A placeable chunk loader block keeps an area running so machines and pipes keep working.
- About 500 blocks deep, deeper than Minecraft.
- Layer split: soft stone about 100, regular stone about 250 (biggest), hard stone about 150 (smallest). Soft stone is a thin crust on top, hard stone goes all the way down.
- Caves exist in every layer, but never cross between different rock types. Deeper layers can only be reached by digging through.
- Stonelands: a barren biome, rarer than the mountains: only stone, no grass, wood or water, with coal, copper, tin and iron on the surface and lakes of lava.
- Goblin huts come in three kinds: a round mud hut with a straw roof, a stepped hide tent with a fire inside, and a wooden cabin on stilts. They are small dungeons, so you may break them; the fortress and the dwarf kingdom stay unbreakable.
- Your hands are part of a body: the right arm is always there, the left comes in when it has something to do. Stand still and you look at what you hold: a gem goes up to the light, a hand runs along a blade, a block is tossed. The camera leans a little with blows, sprinting and hard landings; the slider "Camera movement" turns that down to nothing.
- Stone and wood answer every blow: their own sound for a hit and for the break, cracks that grow a step at a time, a few chips, and a last blow that lands exactly when the block gives way. What you broke pops out and flies to you, if you are near and have room. The wrong tool only gives a dull clink: no cracks, no text. Kept quiet and small on purpose, because you mine thousands of blocks.
- Underground lakes: a big cave with a lake of oil in tier 2 (rare, not very rare), and one of water in tier 1 (rarer). Like the stonelands they only appear in parts of a world nobody has seen yet.
- Trees (Oliver, 26 Dec 2026): seven kinds of oak (young, round, tall, wide, forked, pale and the rare big one, the only one with a trunk of 2 x 2). A rubber tree is a small slim tree with one full round crown of broad smooth leaves in a calm deep green (Oliver, 26 Dec 2026: no pointed or red leaves), so you know it from far off. Woods somebody has seen keep their old trees; saplings grow the new ones.
- Biomes: plains in the middle, ice in the north, desert in the south. Only these three for now. Trees and rubber trees can be found in the ice and desert too.

## Technical notes
- Engine: Unity.
- Decide early how blocks and chunks are stored, because pipes and machines are painful to fix later. Tell Claude Code this up front.
- Get save and load working early, since the world has a timer and test worlds will otherwise be lost.
- Performance: render distance limit and fog for big open caves.
- The world is drawn in pieces of 20 x 20 x 32 blocks, only their visible sides. Background threads make the land and the pieces; far land is drawn in coarser steps and its blocks are kept packed.
- Pipes and machines are data, worked through ten times a second; only what is near the player gets moving parts.
- Settings have three presets: Potato (slow computers), Standard (how the game is meant to look) and NASA Database (48 chunks of view). The page Optimization has every distance and work limit.

## Suggested build order
1. A block world you can walk around in.
2. Stone layers and caves.
3. Mining and the tier 0 chain (chop, clay, kiln, bloomery, iron pickaxe).
4. Save and load.
5. One machine and pipes.
6. Everything after that, tier by tier.
