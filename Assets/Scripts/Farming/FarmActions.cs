using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Farming by hand, all with the right mouse button: the hoe tills grass or dirt, a seed goes into tilled soil, and a ripe
    /// crop is picked (the crop and its seeds go into your inventory). The host runs this for joined friends too (RunRemote).
    /// </summary>
    public sealed partial class BlockInteraction
    {
        /// <summary>True if this right click was about farming (it is used up then).</summary>
        bool UseFarm(VoxelWorld world, Vector3Int cell, BlockType type, ushort held)
        {
            if (Crops.IsCrop(type))
            {
                if (Crops.IsRipe(type)) { pebbleClick = true; PickCrop(world, cell, type); return true; }
                if (ItemInfo.Food(held) > 0) return false;   // eating while you look at the field
                pebbleClick = true;
                Message(Crops.Name(Crops.Kind(type)) + (Crops.Stage(type) == 1 ? " has just sprouted" : " is still growing"));
                return true;
            }
            bool hoe = held == (ushort)ItemId.Hoe, seed = Crops.IsSeed(held);
            if (!hoe && !seed) return false;
            // A tuft of grass in the way does not matter: it is the ground under it that counts.
            var ground = type == BlockType.TallGrass ? cell + Vector3Int.down : cell;
            if (ground.y < 0) return false;
            var soil = world.GetBlock(ground.x, ground.y, ground.z);
            if (soil != BlockType.TilledSoil && !Crops.CanTill(soil)) return false;
            pebbleClick = true;
            if (hoe) Till(world, ground, soil, held);
            else if (soil != BlockType.TilledSoil) Message("Till the ground with a hoe first");
            else if (Machines.Plant(world, ground, Crops.KindOf(held)))
            {
                if (!Dev) gm.Inventory.TakeSelected();
                Sfx.Place(BlockType.TilledSoil, ground + new Vector3(0.5f, 1f, 0.5f));
                SwingTimer = 0.25f;
            }
            return true;
        }

        void Till(VoxelWorld world, Vector3Int ground, BlockType soil, ushort held)
        {
            if (soil == BlockType.TilledSoil) return;   // done already
            var above = ground.y + 1 < Chunk.H ? world.GetBlock(ground.x, ground.y + 1, ground.z) : BlockType.Stone;
            if (!Crops.Clearable(above)) { Message("Something is on top of this ground"); return; }
            world.BeginBatch();
            try
            {
                if (above != BlockType.Air) world.SetBlock(ground.x, ground.y + 1, ground.z, BlockType.Air);
                if (!world.SetBlock(ground.x, ground.y, ground.z, BlockType.TilledSoil)) return;
            }
            finally { world.EndBatch(); }
            TillEffects(ground);
            SwingTimer = 0.25f;
            if (!Dev && gm.Inventory.WearSelected(1)) ToolBroke(held);
        }

        /// <summary>Flying dirt and the sound of tilling (on a joined friend's game: when the tilled block arrives).</summary>
        internal static void TillEffects(Vector3Int ground)
        {
            Vector3 top = ground + new Vector3(0.5f, 1f, 0.5f);
            var player = GameManager.Instance?.Player;
            var fx = player != null ? player.GetComponent<BreakEffects>() : null;
            if (fx != null) for (int i = 0; i < 6; i++) fx.SpawnChip(top + Random.insideUnitSphere * 0.25f, Random.insideUnitSphere * 1.1f + Vector3.up * 1.6f, BlockType.Dirt);
            Sfx.Break(BlockType.Dirt, top);
        }

        void PickCrop(VoxelWorld world, Vector3Int cell, BlockType crop)
        {
            if (!world.SetBlock(cell.x, cell.y, cell.z, BlockType.Air)) return;
            Sfx.Break(crop, cell + Vector3.one * 0.5f);
            Sfx.Pickup();
            SwingTimer = 0.25f;
            if (Dev) return;
            var drops = new List<ItemStack>();
            Crops.Drops(crop, drops);
            Skills.Harvested(crop, drops, 0);
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.count = gm.Inventory.Add(d);
                if (d.count > 0) drops[i] = d; else drops.RemoveAt(i);
            }
            if (drops.Count == 0) return;
            Message("Inventory full");
            DropAt(drops, cell + Vector3.one * 0.5f);   // what did not fit lies on the ground
        }
    }
}
