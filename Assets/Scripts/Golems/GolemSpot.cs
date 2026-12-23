using UnityEngine;

namespace Autonomia
{
    /// <summary>Where a golem can stand, hide and look from.</summary>
    static class GolemSpot
    {
        public static readonly Vector3Int[] Sides = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        static BlockType At(VoxelWorld w, Vector3Int c) => w.TryGetBlock(c.x, c.y, c.z, out var b) ? b : BlockType.Stone;

        /// <summary>Nothing in the way of walking through this cell (grass and flowers are not).</summary>
        public static bool Open(VoxelWorld w, Vector3Int c) =>
            w.TryGetBlock(c.x, c.y, c.z, out var b) && !BlockInfo.IsSolid(b) && !BlockInfo.IsLiquid(b) && b != BlockType.Fire;

        /// <summary>A block it can stand on: not leaves, and no fence, gate or door (golems do not climb into pens).</summary>
        public static bool Floor(VoxelWorld w, Vector3Int c)
        {
            var b = At(w, c);
            return BlockInfo.IsSolid(b) && !BlockInfo.IsLeaves(b) && !BlockInfo.IsWoodPiece(b);
        }

        public static bool Stand(VoxelWorld w, Vector3Int c) => Open(w, c) && Floor(w, c + Vector3Int.down);

        static bool Rock(BlockType b) => b == BlockType.SoftStone || b == BlockType.Stone || b == BlockType.HardStone;
        static bool Earth(BlockType b) => b == BlockType.Grass || b == BlockType.Dirt || b == BlockType.Snow;

        /// <summary>Tests: a yard built in the sky stands in for both the woods and a cave.</summary>
        internal static bool Anywhere;

        /// <summary>Under the ground, with a roof somewhere above it: a cave, not an open pit.</summary>
        public static bool InCave(VoxelWorld w, Vector3Int c)
        {
            if (c.y > w.Generator.Height(c.x, c.z) - 5) return false;
            for (int up = 1; up <= 24; up++)
                if (BlockInfo.IsSolid(At(w, c + new Vector3Int(0, up, 0)))) return true;
            return false;
        }

        static bool Woods(VoxelWorld w, Vector3Int c)
        {
            var biome = w.Generator.Biomes.At(c.x, c.z);
            return (biome == Biome.OakForest || biome == Biome.SpruceForest) && c.y > w.Generator.Height(c.x, c.z) - 3;
        }

        /// <summary>A trunk that is a real tree: follow it up and there are leaves.</summary>
        static bool Tree(VoxelWorld w, Vector3Int trunk)
        {
            for (int up = 0; up < 14; up++)
            {
                var c = trunk + new Vector3Int(0, up, 0);
                var b = At(w, c);
                if (BlockInfo.IsLeaves(b)) return true;
                if (!BlockInfo.IsLog(b)) return false;
                if (up > 1) foreach (var s in Sides) if (BlockInfo.IsLeaves(At(w, c + s))) return true;
            }
            return false;
        }

        /// <summary>
        /// Is this cell a hiding place? A wood golem hides against a tree in the woods, a stone golem against the rock of a
        /// cave, with room to get away. 'disguise' is the block it will pass for.
        /// </summary>
        public static bool Hiding(VoxelWorld w, Vector3Int c, GolemKind kind, out BlockType disguise)
        {
            disguise = BlockType.Air;
            if (!w.TryGetBlock(c.x, c.y, c.z, out var here) || here != BlockType.Air) return false;
            if (!w.TryGetBlock(c.x, c.y + 1, c.z, out var above) || above != BlockType.Air) return false;
            var under = At(w, c + Vector3Int.down);
            if (kind == GolemKind.Wood ? !Earth(under) : !Rock(under) && under != BlockType.Dirt) return false;
            if (!Anywhere && !(kind == GolemKind.Wood ? Woods(w, c) : InCave(w, c))) return false;
            int open = 0;
            BlockType beside = BlockType.Air;
            foreach (var s in Sides)
            {
                if (Open(w, c + s) || Open(w, c + s + Vector3Int.up)) open++;
                var b = At(w, c + s);
                if (beside != BlockType.Air) continue;
                if (kind == GolemKind.Wood ? BlockInfo.IsLog(b) && Tree(w, c + s) : Rock(b)) beside = b;
            }
            if (beside == BlockType.Air || open < 2) return false;
            disguise = beside;
            return true;
        }

        /// <summary>Nothing solid between the two points (leaves are solid to the eye).</summary>
        public static bool Sees(VoxelWorld w, Vector3 eye, Vector3 spot)
        {
            Vector3 d = spot - eye;
            int steps = Mathf.CeilToInt(d.magnitude / .25f);
            for (int i = 1; i < steps; i++)
            {
                var q = eye + d * (i / (float)steps);
                if (w.TryGetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z), out var b) && BlockInfo.IsOpaque(b)) return false;
            }
            return true;
        }
    }
}
