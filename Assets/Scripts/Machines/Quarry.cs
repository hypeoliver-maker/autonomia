using System;
using UnityEngine;

namespace Autonomia
{
    // One controller owns one survey. Origin, Forward and Span are sufficient to
    // reconstruct every position, including on the far side of a chunk seam.
    // Two controllers share the code: the quarry (16 x 16, down to the regular
    // stone) and the advanced quarry (32 x 32, through the regular stone).
    // The titanium quarry (tier 3, DeepDark/) goes on through the hard stone to the floor of the world.
    [Serializable]
    public sealed partial class Quarry
    {
        public const int Tier = 2, MiningTier = Tier - 1, Width = 16, Cells = Width * Width;
        public const float Watts = 8000f, BufferWh = 100f, Seconds = 1f;
        // The advanced quarry (Oliver, 22 Dec 2026): needs a tier 2 coated cable or a golden cable to run at full speed.
        public const int AdvancedTier = 3, AdvancedWidth = 32;
        public const float AdvancedWatts = 24000f, AdvancedSeconds = 0.4f;
        public const int TitaniumTier = 4;
        public int Technology = Tier, Span = Width;
        /// <summary>The big ones: 32 x 32, and columns they cannot finish are left alone.</summary>
        public bool Advanced => Technology >= AdvancedTier;
        public bool Titanium => Technology == TitaniumTier;
        public int Count => Span * Span;
        public float PowerDraw => Titanium ? DeepSettings.QuarryW : Advanced ? AdvancedWatts : Watts;
        public float StrokeSeconds => Titanium ? AdvancedSeconds / DeepSettings.QuarrySpeed : Advanced ? AdvancedSeconds : Seconds;
        public static bool IsController(BlockType t) => t == BlockType.Quarry || t == BlockType.AdvancedQuarry || t == BlockType.TitaniumQuarry;
        public static int SpanOf(BlockType t) => t == BlockType.AdvancedQuarry || t == BlockType.TitaniumQuarry ? AdvancedWidth : Width;
        public static int TierOf(BlockType t) => t == BlockType.TitaniumQuarry ? TitaniumTier : t == BlockType.AdvancedQuarry ? AdvancedTier : Tier;
        public Vector3Int Origin, Forward;
        public int StartY, Floor, Layer, Cursor, Mined, RemainingColumns;
        public bool Started, Paused, Complete;
        public int[] Bottom = new int[Cells];
        public int Skipped;   // advanced quarry: columns it left alone (something built, poured or too hard in them)
        public Vector3Int Right => new Vector3Int(Forward.z, 0, -Forward.x);

        public static Vector3Int Facing(Vector3 look) => Mathf.Abs(look.x) > Mathf.Abs(look.z)
            ? (look.x > 0 ? Vector3Int.right : Vector3Int.left)
            : (look.z > 0 ? Vector3Int.forward : Vector3Int.back);

        public static RectInt Bounds(Vector3Int p, Vector3Int forward, int span = Width)
        {
            var right = new Vector3Int(forward.z, 0, -forward.x);
            var first = p + forward - right * (span/2);
            var last = first + (forward + right) * (span-1);
            return new RectInt(Mathf.Min(first.x,last.x), Mathf.Min(first.z,last.z), span, span);
        }

        public Vector3Int Cell(int index)
        {
            int row = index / Span, col = index % Span;
            if ((row & 1) != 0) col = Span-1-col;
            var p = Origin + Forward * (1+row) + Right * (col-Span/2);
            p.y = Layer;
            return p;
        }

        public static bool ValidSite(Vector3Int p, Vector3Int forward, int span = Width)
        {
            var area = Bounds(p, forward, span);
            int limit = WorldSettings.SizeBlocks;
            if (forward.y != 0 || forward.sqrMagnitude != 1 || (uint)p.x >= limit || (uint)p.z >= limit ||
                area.xMin < 0 || area.yMin < 0 || area.xMax > limit || area.yMax > limit) return false;
            foreach (var e in Machines.Instance.AllEntities)
            {
                if (!IsController(e.Type)) continue;
                if (e.Pos == p || area.Contains(new Vector2Int(e.Pos.x,e.Pos.z))) return false;
                if (e.Quarry == null) continue;
                var other = Bounds(e.Pos,e.Quarry.Forward,e.Quarry.Span);
                if (area.Overlaps(other) || other.Contains(new Vector2Int(p.x,p.z))) return false;
            }
            return true;
        }

        public static bool Loaded(VoxelWorld world, Vector3Int p, Vector3Int forward, int span = Width)
        {
            var area = Bounds(p,forward,span);
            if (!world.IsStreamed(p.x/Chunk.S, p.z/Chunk.S)) return false;
            for (int x=area.xMin/Chunk.S; x<=(area.xMax-1)/Chunk.S; x++)
            for (int z=area.yMin/Chunk.S; z<=(area.yMax-1)/Chunk.S; z++)
                if (!world.IsStreamed(x,z)) return false;
            return true;
        }

        // Positive allowlist, independent of player drill and developer overrides.
        // The quarry never takes gold, uranium or oil stone, even at the surface.
        // The advanced one takes everything a tier 2 drill mines, but never
        // uranium, Voltite or hard stone. The titanium one also takes hard stone and the
        // ores of tier 3; Voltite still wants an explosive charge.
        public static bool Allowed(BlockType type, int technology = Tier)
        {
            if (technology == TitaniumTier)
                switch (BlockInfo.BaseOre(type))
                {
                    case BlockType.HardStone: case BlockType.HardStoneHalf: case BlockType.HardStonePebble:
                    case BlockType.TitaniumOre: case BlockType.DiamondOre: case BlockType.UraniumOre: case BlockType.SilverOre: case BlockType.TungstenOre:
                    case BlockType.CaveMushroom: case BlockType.JungleMoss: case BlockType.JungleLog: case BlockType.JungleLeaves:
                    case BlockType.JungleVine: case BlockType.JungleFern: return true;
                }
            if (technology >= AdvancedTier)
                switch (BlockInfo.BaseOre(type))
                {
                    case BlockType.Stone: case BlockType.OilStone: case BlockType.GoldOre: case BlockType.RubyOre:
                    case BlockType.CoalOreT2: case BlockType.IronOreT2: case BlockType.CopperOreT2: case BlockType.TinOreT2:
                    case BlockType.RubyOreT2: case BlockType.BauxiteOre: case BlockType.SapphireOre: case BlockType.LithiumOre:
                    case BlockType.StoneHalf: case BlockType.RegularStonePebble: case BlockType.RoofSpike: return true;
                }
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
        internal static Quarry Restore(string json, Vector3Int origin, BlockType block = BlockType.Quarry)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var q = new Quarry { Technology = 0, Span = 0, Bottom = null };
            try { JsonUtility.FromJsonOverwrite(json,q); }
            catch (ArgumentException) { return null; }
            if (q.Technology != TierOf(block) || q.Span != SpanOf(block) || q.Origin != origin ||
                q.Forward.y != 0 || q.Forward.sqrMagnitude != 1 || !ValidSite(origin,q.Forward,q.Span) ||
                q.Bottom == null || q.Bottom.Length != q.Count || (uint)q.Cursor >= q.Count ||
                (uint)q.StartY >= Chunk.H || (uint)q.Floor >= Chunk.H || q.Layer > q.StartY ||
                q.Layer < -1 || !(q.Stroke >= 0 && q.Stroke < q.StrokeSeconds)) return null;
            q.RemainingColumns = 0;
            foreach (int y in q.Bottom)
            {
                if (y < -1 || y >= Chunk.H) return null;
                if (y >= 0) q.RemainingColumns++;
            }
            if (q.RemainingColumns == 0 || q.Layer < q.Floor) q.Complete = true;
            return q;
        }

        public static Quarry Survey(VoxelWorld world, Vector3Int origin, Vector3Int forward, BlockType block = BlockType.Quarry)
        {
            var q = new Quarry { Technology = TierOf(block), Span = SpanOf(block), Origin = origin, Forward = forward, Floor = Chunk.H };
            q.RemainingColumns = q.Count;
            q.Bottom = new int[q.Count];
            for (int i=0; i<q.Count; i++)
            {
                var p = q.Cell(i);
                var c = world.GetChunk(p.x/Chunk.S,p.z/Chunk.S);
                int x = p.x%Chunk.S, z = p.z%Chunk.S;
                // The quarry stops where the regular stone starts, the advanced one where the hard stone does.
                int bottom = q.Titanium ? 1 : q.Advanced ? c.HardTop[x+z*Chunk.S] : c.SoftBottom[x+z*Chunk.S];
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
