using System;
using UnityEngine;

namespace Autonomia
{
    // One controller owns one survey. Origin and Forward are sufficient to
    // reconstruct all 256 positions, including on the far side of a chunk seam.
    [Serializable]
    public sealed partial class Quarry
    {
        public const int Tier = 2, MiningTier = Tier - 1, Width = 16, Cells = Width * Width;
        public const float Watts = 4000f, BufferWh = 100f, Seconds = 1f;
        public int Technology = Tier, Span = Width;
        public Vector3Int Origin, Forward;
        public int StartY, Floor, Layer, Cursor, Mined, RemainingColumns;
        public bool Started, Paused, Complete;
        public int[] Bottom = new int[Cells];
        public Vector3Int Right => new Vector3Int(Forward.z, 0, -Forward.x);

        public static Vector3Int Facing(Vector3 look) => Mathf.Abs(look.x) > Mathf.Abs(look.z)
            ? (look.x > 0 ? Vector3Int.right : Vector3Int.left)
            : (look.z > 0 ? Vector3Int.forward : Vector3Int.back);

        public static RectInt Bounds(Vector3Int p, Vector3Int forward)
        {
            var right = new Vector3Int(forward.z, 0, -forward.x);
            var first = p + forward - right * (Width/2);
            var last = first + (forward + right) * (Width-1);
            return new RectInt(Mathf.Min(first.x,last.x), Mathf.Min(first.z,last.z), Width, Width);
        }

        public Vector3Int Cell(int index)
        {
            int row = index / Width, col = index % Width;
            if ((row & 1) != 0) col = Width-1-col;
            var p = Origin + Forward * (1+row) + Right * (col-Width/2);
            p.y = Layer;
            return p;
        }

        public static bool ValidSite(Vector3Int p, Vector3Int forward)
        {
            var area = Bounds(p, forward);
            int limit = WorldSettings.SizeBlocks;
            if (forward.y != 0 || forward.sqrMagnitude != 1 || (uint)p.x >= limit || (uint)p.z >= limit ||
                area.xMin < 0 || area.yMin < 0 || area.xMax > limit || area.yMax > limit) return false;
            foreach (var e in Machines.Instance.AllEntities)
            {
                if (e.Type != BlockType.Quarry) continue;
                if (e.Pos == p || area.Contains(new Vector2Int(e.Pos.x,e.Pos.z))) return false;
                if (e.Quarry == null) continue;
                var other = Bounds(e.Pos,e.Quarry.Forward);
                if (area.Overlaps(other) || other.Contains(new Vector2Int(p.x,p.z))) return false;
            }
            return true;
        }

        public static bool Loaded(VoxelWorld world, Vector3Int p, Vector3Int forward)
        {
            var area = Bounds(p,forward);
            if (!world.IsStreamed(p.x/Chunk.S, p.z/Chunk.S)) return false;
            for (int x=area.xMin/Chunk.S; x<=(area.xMax-1)/Chunk.S; x++)
            for (int z=area.yMin/Chunk.S; z<=(area.yMax-1)/Chunk.S; z++)
                if (!world.IsStreamed(x,z)) return false;
            return true;
        }

        // Positive allowlist, independent of player drill and developer overrides.
        // Gold, uranium and oil stone can never be taken, even at the surface.
        public static bool Allowed(BlockType type)
        {
            switch (BlockInfo.BaseOre(type))
            {
                case BlockType.Grass: case BlockType.Dirt: case BlockType.TilledSoil: case BlockType.Snow:
                case BlockType.Clay: case BlockType.Sand: case BlockType.SoftStone:
                case BlockType.Marble: case BlockType.Sandstone:
                case BlockType.FlintPebble: case BlockType.IronPebble: case BlockType.StonePebble:
                case BlockType.GrassHalf: case BlockType.DirtHalf: case BlockType.SoftStoneHalf:
                case BlockType.CoalOre: case BlockType.IronOre: case BlockType.CopperOre:
                case BlockType.TinOre: case BlockType.ZincOre: case BlockType.NickelOre:
                case BlockType.CobaltineOre: return true;
                default: return false;
            }
        }

        // Overwrite a constructed instance so the scratch buffers survive loading.
        // An invalid or newer survey stays offline. The controller still owns its slots.
        internal static Quarry Restore(string json, Vector3Int origin)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var q = new Quarry { Technology = 0, Span = 0, Bottom = null };
            try { JsonUtility.FromJsonOverwrite(json,q); }
            catch (ArgumentException) { return null; }
            if (q.Technology != Tier || q.Span != Width || q.Origin != origin ||
                q.Forward.y != 0 || q.Forward.sqrMagnitude != 1 || !ValidSite(origin,q.Forward) ||
                q.Bottom == null || q.Bottom.Length != Cells || (uint)q.Cursor >= Cells ||
                (uint)q.StartY >= Chunk.H || (uint)q.Floor >= Chunk.H || q.Layer > q.StartY ||
                q.Layer < -1 || !(q.Stroke >= 0 && q.Stroke < Seconds)) return null;
            q.RemainingColumns = 0;
            foreach (int y in q.Bottom)
            {
                if (y < -1 || y >= Chunk.H) return null;
                if (y >= 0) q.RemainingColumns++;
            }
            if (q.RemainingColumns == 0 || q.Layer < q.Floor) q.Complete = true;
            return q;
        }

        public static Quarry Survey(VoxelWorld world, Vector3Int origin, Vector3Int forward)
        {
            var q = new Quarry { Origin = origin, Forward = forward, Floor = Chunk.H, RemainingColumns = Cells };
            for (int i=0; i<Cells; i++)
            {
                var p = q.Cell(i);
                var c = world.GetChunk(p.x/Chunk.S,p.z/Chunk.S);
                int x = p.x%Chunk.S, z = p.z%Chunk.S;
                int bottom = c.SoftBottom[x+z*Chunk.S];
                q.Bottom[i] = bottom;
                q.Floor = Mathf.Min(q.Floor,bottom);
                int y = c.MaxY;
                while (y >= bottom && c.Blocks[Chunk.Index(x,y,z)] == 0) y--;
                q.StartY = Mathf.Max(q.StartY,y);
            }
            q.Layer = q.StartY;
            return q;
        }
    }
}
