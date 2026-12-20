using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Chunk totem (Oliver, 20 Dec 2026): keeps the chunks picked in its screen loaded, so machines, pipes, pumps,
    /// quarries and liquids in them keep running while the player is far away. It can pick any of the 3 x 3 chunks
    /// around its own (BlockEntity.ChunkMask, saved with it); a new totem keeps only its own chunk. The union of every
    /// totem's chunks goes to VoxelWorld.SetKept: those chunks are never dropped (only their mesh is when far away), and
    /// one missing kept chunk is loaded per machine tick (after loading a world, or a chunk dropped before it was picked).
    /// Two totems picking the same chunk simply share it. Breaking a totem frees its chunks on the next tick, and the
    /// outline goes with them. "Show loaded chunks" in its screen outlines every kept chunk in the world.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>The bit of the totem's own chunk (the centre of its 3 x 3).</summary>
        public const int TotemCentre = 1 << 4;

        /// <summary>Show the outline of every kept chunk (the "Show loaded chunks" button; not saved).</summary>
        public static bool ShowKeptChunks;

        static readonly Color OutlineColour = new Color(0.25f, 1f, 0.85f, 0.95f);
        const float OutlineWidth = 0.14f, RingStep = 8f, Rings = 5, PostBelow = 8f;

        readonly HashSet<Vector2Int> keptChunks = new HashSet<Vector2Int>();
        readonly Dictionary<Vector2Int, int> keptHeight = new Dictionary<Vector2Int, int>();   // y of a totem keeping it (where the outline sits)
        readonly HashSet<Vector2Int> nextKept = new HashSet<Vector2Int>();
        readonly Dictionary<Vector2Int, int> nextHeight = new Dictionary<Vector2Int, int>();
        readonly List<LineRenderer> outline = new List<LineRenderer>();
        bool outlineShown, outlineDirty;

        static int Bit(int dx, int dz) => 1 << ((dz + 1) * 3 + (dx + 1));

        /// <summary>The chunk (x, z) a block is in.</summary>
        public static Vector2Int ChunkOf(Vector3Int p) => new Vector2Int(Mathf.FloorToInt(p.x / (float)Chunk.S), Mathf.FloorToInt(p.z / (float)Chunk.S));

        public static bool InWorld(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < WorldSettings.ChunksPerSide && c.y < WorldSettings.ChunksPerSide;

        /// <summary>Whether the totem keeps the chunk dx, dz (-1..1) from its own.</summary>
        public static bool Keeps(BlockEntity e, int dx, int dz) => e != null && (e.ChunkMask & Bit(dx, dz)) != 0;

        /// <summary>A click on a cell of the totem's 3 x 3: keep that chunk loaded, or stop keeping it.</summary>
        public static void ToggleChunk(BlockEntity e, int dx, int dz)
        {
            if (e == null || dx < -1 || dx > 1 || dz < -1 || dz > 1) return;
            if (!InWorld(ChunkOf(e.Pos) + new Vector2Int(dx, dz))) return;   // past the edge of the world
            e.ChunkMask ^= Bit(dx, dz);
        }

        /// <summary>Every chunk some totem keeps loaded.</summary>
        public IReadOnlyCollection<Vector2Int> KeptChunks => keptChunks;

        public int KeptCount(BlockEntity e)
        {
            int n = 0;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (Keeps(e, dx, dz) && InWorld(ChunkOf(e.Pos) + new Vector2Int(dx, dz))) n++;
            return n;
        }

        void TotemPlaced(Vector3Int p)
        {
            if (entities.TryGetValue(p, out var e)) e.ChunkMask = TotemCentre;
        }

        /// <summary>Each machine tick: the union of the totems' chunks goes to the world, a missing one is loaded, the outline follows.</summary>
        void TickTotems()
        {
            nextKept.Clear();
            nextHeight.Clear();
            foreach (var e in entities.Values)
            {
                if (e.Type != BlockType.ChunkTotem || e.ChunkMask == 0) continue;
                var home = ChunkOf(e.Pos);
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var c = home + new Vector2Int(dx, dz);
                        if (!Keeps(e, dx, dz) || !InWorld(c)) continue;
                        nextKept.Add(c);
                        if (!nextHeight.ContainsKey(c)) nextHeight[c] = e.Pos.y;
                    }
            }
            var world = VoxelWorld.Instance;
            if (!nextKept.SetEquals(keptChunks))
            {
                keptChunks.Clear();
                keptChunks.UnionWith(nextKept);
                world?.SetKept(keptChunks);
                outlineDirty = true;
            }
            keptHeight.Clear();
            foreach (var kv in nextHeight) keptHeight[kv.Key] = kv.Value;
            if (world != null)
                foreach (var c in keptChunks)
                    if (!world.IsLoaded(c.x, c.y)) { world.GetChunk(c.x, c.y); break; }   // one a tick: generating a chunk takes a moment
            if (ShowKeptChunks != outlineShown || outlineDirty) RebuildOutline();
        }

        void RebuildOutline()
        {
            ClearOutline();
            outlineShown = ShowKeptChunks;
            outlineDirty = false;
            if (!ShowKeptChunks) return;
            float S = Chunk.S;
            foreach (var c in keptChunks)
            {
                float y = keptHeight.TryGetValue(c, out var h) ? h : WorldSettings.Height / 2;
                float x0 = c.x * S, z0 = c.y * S, x1 = x0 + S, z1 = z0 + S;
                // Rings every few blocks up from the totem, and a post at each corner: a cage you can read from afar.
                for (int i = 0; i < Rings; i++)
                {
                    float ry = y + 0.06f + i * RingStep;
                    Line(new Vector3(x0, ry, z0), new Vector3(x1, ry, z0), new Vector3(x1, ry, z1), new Vector3(x0, ry, z1), new Vector3(x0, ry, z0));
                }
                float lo = y - PostBelow, hi = y + (Rings - 1) * RingStep + 4f;
                Line(new Vector3(x0, lo, z0), new Vector3(x0, hi, z0));
                Line(new Vector3(x1, lo, z0), new Vector3(x1, hi, z0));
                Line(new Vector3(x1, lo, z1), new Vector3(x1, hi, z1));
                Line(new Vector3(x0, lo, z1), new Vector3(x0, hi, z1));
            }
        }

        static Material outlineMaterial;

        void Line(params Vector3[] points)
        {
            if (outlineMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                outlineMaterial = shader != null ? new Material(shader) : null;
            }
            var line = new GameObject("Kept chunk outline").AddComponent<LineRenderer>();
            if (outlineMaterial != null) line.sharedMaterial = outlineMaterial;
            line.useWorldSpace = true;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = OutlineWidth;
            line.startColor = line.endColor = OutlineColour;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            outline.Add(line);
        }

        void ClearOutline()
        {
            foreach (var l in outline) Kill(l);
            outline.Clear();
            outlineShown = false;
        }

        /// <summary>A new world: no kept chunks, no outline (the toggle stays as the player left it).</summary>
        void ClearTotems()
        {
            ClearOutline();
            keptChunks.Clear();
            keptHeight.Clear();
            outlineDirty = true;
        }

        /// <summary>How many outline lines are up (tests).</summary>
        public int OutlineLines => outline.Count;
    }
}
