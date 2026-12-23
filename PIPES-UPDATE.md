# Pipes and cables update (22 Dec 2026)

Branch `pipes-update`, Net `mp31`, new blocks 190-194. This is the analysis of how BuildCraft pipes and cables work
(written from what the mod is known for, not from its source code), and what the game does with it.

## 1. How BuildCraft does it

**Look.** A pipe is a thin glass-like tube: a small core in the middle of the block and an arm toward each neighbour it
connects to. You can see through it and you can walk your cursor past it. The coloured rim is what tells the pipes apart.
The hit box follows the shape: a lone pipe is a small cube, a joined pipe is a plus-shaped cross.

**Items in pipes.** Items travel along the pipe one by one at a fixed speed. At every junction the pipe picks where the item
goes next. Nothing pulls items out of a chest by itself: something has to *extract*.

**The pipes**

| BuildCraft pipe | What it does | Ours |
|---|---|---|
| Wooden | Pulls items out of a chest next to it, but only when an engine feeds it power, and the engine needs a redstone signal | Item pump (no power; an On/Off switch in its panel plays the part of the signal) |
| Cobblestone / stone | Plain transport; stone takes the long way round less often | Transport pipe (already in the game) |
| Iron | One-way valve; a wrench rotates the output side | **Valve pipe** (one way) |
| Gold | Speeds items up (so they cross long runs fast) | **Gold pipe**, 2.5 times as fast |
| Diamond | 6 sides x 9 slots of filter; an item leaves through the side that lists it, otherwise through a side with an empty filter | **Sorting pipe** (same rule) |
| Obsidian / Void / Lapis / Daizuli | Suck up drops, destroy items, colour sorting, round robin | Not built (follow-ups) |
| Teleport | Frequency based, items are sent between pipes with the same setting | **Teleport pipe**: a number, two pipes per number |

**The wooden pipe and the engine.** The engine makes power ("kinesis"), the wooden pipe turns that into extraction speed. The
engine only runs while a redstone signal is on. So "pump = a block you point at a chest, that you can switch off" is the
BuildCraft idea. Ours needs no power at all; you asked for a pump that works by itself, so the signal is the switch in the panel.

**Power cables (kinesis pipes).** Power pipes lose a little energy per block, and the better material loses less: a cobblestone
power pipe loses far more than a gold one. This is exactly why you upgrade to gold. Ours: **copper wire loses 1.0 % per block,
insulated copper 0.6 %, gold cable 0.08 %**, and a grid never loses more than 60 % to wires.

## 2. What was built

* **Thin pipes and wires.** Pipes are now a core plus arms drawn as an open frame, nearly see-through (the old pipe was almost a solid block). The
  hover outline and the hit test use the same box (`Machines/ThinShape.cs`), so you can reach a block behind a pipe if you aim past it.
* **Item pump.** Needs no power, has a front (it faces away from the chest you place it on, or the way you look), takes from every other
  side, sends out of the front. Panel: On/Off, speed, Front/Turn.
* **Valve pipe.** Items go through it only one way, along its facing; the arrow in the pipe shows the way; Turn button in the panel.
* **Gold pipe.** Items move 2.5 times as fast.
* **Sorting pipe.** Panel with 6 side tabs and 9 filter cells per side. Put an item in the cell by clicking with it in your hand; click with an empty
  hand to clear. A side that lists the item takes it; if no side lists it, it leaves through a side with an empty filter.
* **Teleport pipe.** Click it, type a number. Two pipes with the same number are one pipe, however far apart. A third pipe is refused.
  You get 2 per craft: 1 quantum component, 4 glass (2 on each side), 1 transport pipe.
* **Teleport power cable.** The same for power: 2 per craft with a gold cable instead of the pipe. Joins two grids with no loss.
* **Quantum component.** The quantum circuit is renamed (it is the one found in crashed ship crates). It is now used.
* **Wire loss.** Per block, shown in the wire's hover message and in the Grid Monitor ("lost in wires").

## 3. How wire loss is worked out

At every grid change the game walks the wires out from the generators and batteries and works out, for each machine, how much of the power
survives the path (loss per block, one block at a time). The grid delivers the average over its machines. It is a simple model: it
does not weigh machines by how much they draw. Teleport cables are free.

## 4. Not built

Void, obsidian, round-robin and colour pipes; an extraction filter on the pump; real redstone-style signals (only the switch).
