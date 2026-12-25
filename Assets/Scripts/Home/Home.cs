using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What stands where: the state (piece, direction, setting: see HomeBlocks) of every position that holds one of the three home
    /// blocks. VoxelWorld keeps the block itself, this keeps the rest. It is saved with the world and sent to friends with each block.
    /// Change a piece with VoxelWorld.SetHome, never here.
    /// </summary>
    public static class Home
    {
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        static readonly Dictionary<long, ushort> states = new Dictionary<long, ushort>();
        /// <summary>Things that move or make light, wherever they are.</summary>
        public static readonly HashSet<Vector3Int> Lit = new HashSet<Vector3Int>(), Live = new HashSet<Vector3Int>();
        /// <summary>A piece was put down, changed or taken away (before, after; 0 = nothing).</summary>
        public static event System.Action<Vector3Int, ushort, ushort> Changed;

        static long Key(int x, int y, int z) => ((long)x << 34) | ((long)(uint)z << 12) | (uint)y;   // y < 4096, z < 4 million
        static Vector3Int At(long k) => new Vector3Int((int)(k >> 34), (int)(k & 4095), (int)((k >> 12) & 0x3FFFFF));

        public static ushort Get(int x, int y, int z)
        {
            if (y < 0 || x < 0 || z < 0) return 0;
            lock (states) return states.TryGetValue(Key(x, y, z), out var s) ? s : (ushort)0;   // the mesh workers ask too (World/ChunkWorkers.cs)
        }
        public static ushort Get(Vector3Int p) => Get(p.x, p.y, p.z);
        public static HomeDef DefAt(Vector3Int p) { var s = Get(p); return s == 0 ? null : HomeBlocks.Def(s); }
        public static int Count => states.Count;

        // Whoever breaks a block often asks for its drops only after it is gone.
        static readonly Queue<(Vector3Int at, ushort state)> gone = new Queue<(Vector3Int, ushort)>();
        /// <summary>The piece at p, or the one that stood there a moment ago.</summary>
        public static ushort GetOrLast(Vector3Int p)
        {
            var s = Get(p);
            if (s != 0) return s;
            foreach (var g in gone) if (g.at == p) s = g.state;
            return s;
        }

        /// <summary>The ordinary block that breaks and sounds like whatever stands at p (any other block: itself).</summary>
        public static BlockType Like(BlockType t, Vector3Int p) => HomeBlocks.IsHome(t) ? HomeBlocks.Like(HomeBlocks.Def(GetOrLast(p))) : t;

        /// <summary>What you get back for the piece that stands (or just stood) at p.</summary>
        public static void Drops(Vector3Int p, List<ItemStack> into)
        {
            ushort s = GetOrLast(p);
            var d = s == 0 ? null : HomeBlocks.Def(s);
            if (d == null) return;
            int flag = HomeBlocks.FlagOf(s);
            into.Add(ItemStack.Of(d.Item, d.Shape == HomeShape.Slab && flag == 2 ? 2 : 1));
            if (d.Shape == HomeShape.Pot && flag > 0 && flag < HomeShapes.PotBlocks.Length) into.Add(ItemStack.Of(HomeShapes.PotBlocks[flag]));
        }

        public static void Clear() { lock (states) states.Clear(); Lit.Clear(); Live.Clear(); gone.Clear(); }

        /// <summary>Only for VoxelWorld.</summary>
        public static ushort Set(int x, int y, int z, ushort state)
        {
            var p = new Vector3Int(x, y, z);
            long k = Key(x, y, z);
            states.TryGetValue(k, out var before);
            if (before == state) return before;
            if (state == 0)
            {
                lock (states) states.Remove(k);
                gone.Enqueue((p, before));
                if (gone.Count > 64) gone.Dequeue();
            }
            else lock (states) states[k] = state;
            Note(p, state);
            Changed?.Invoke(p, before, state);
            return before;
        }

        static void Note(Vector3Int p, ushort state)
        {
            if (state != 0 && LightOf(state).radius > 0f) Lit.Add(p); else Lit.Remove(p);
            if (state != 0 && HomeShapes.IsLive(HomeBlocks.Def(state))) Live.Add(p); else Live.Remove(p);
        }

        // ---- saving ----

        public static long[] Export()
        {
            var a = new long[states.Count];
            int i = 0;
            foreach (var kv in states)   // x and z need 14 bits each, y 9
            {
                var p = At(kv.Key);
                a[i++] = ((long)p.x << 42) | ((long)p.z << 28) | ((long)p.y << 16) | kv.Value;
            }
            return a;
        }

        public static void Import(long[] packed)
        {
            if (packed == null) return;
            foreach (long v in packed)
            {
                ushort s = (ushort)(v & 0xFFFF);
                if (HomeBlocks.Def(s) == null) continue;
                var p = new Vector3Int((int)(v >> 42), (int)((v >> 16) & 4095), (int)((v >> 28) & 0x3FFF));
                lock (states) states[Key(p.x, p.y, p.z)] = s;
                Note(p, s);
            }
        }

        // ---- light ----

        static readonly Color Flame = new Color(1f, 0.62f, 0.30f), Soft = new Color(1f, 0.72f, 0.42f);

        /// <summary>How far and in what colour it lights (radius 0 = not at all).</summary>
        public static (float radius, Color colour, Vector3 at) LightOf(ushort state)
        {
            var d = HomeBlocks.Def(state);
            if (d == null) return default;
            int flag = HomeBlocks.FlagOf(state);
            switch (d.Shape)
            {
                case HomeShape.Chandelier: return flag == 1 ? default : (13f, Soft * 1.7f, new Vector3(0.5f, 0.3f, 0.5f));
                case HomeShape.Candles: return flag == 1 ? default : (6.5f, Soft * 1.1f, new Vector3(0.5f, 0.6f, 0.5f));
                case HomeShape.WallLantern: return (10f, Soft * 1.45f, new Vector3(0.5f, 0.4f, 0.5f));
                case HomeShape.Hearth: return (flag & 1) != 0 ? (12f, Flame * 1.75f, new Vector3(0.5f, d.Kind == 1 ? 0.6f : 0.35f, 0.5f)) : default;
                default: return default;
            }
        }

        /// <summary>Is there a lit hearth close by? (you heal faster there)</summary>
        public static bool Cosy(Vector3 p)
        {
            foreach (var l in Lit)
                if ((l + Vector3.one * 0.5f - p).sqrMagnitude < 36f && DefAt(l)?.Shape == HomeShape.Hearth) return true;
            return false;
        }

        // ---- boxes: what you bump into, stand on and aim at ----

        static readonly List<Bounds> found = new List<Bounds>();

        /// <summary>The solid boxes of the block at (x, y, z), in world space. A normal solid block is one whole box.</summary>
        public static void Solids(VoxelWorld world, int x, int y, int z, List<Bounds> into)
        {
            var t = world.GetBlock(x, y, z);
            if (!BlockInfo.IsSolid(t)) return;
            if (t != BlockType.HomeShape) { into.Add(new Bounds(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), Vector3.one)); return; }
            HomeShapes.Boxes(Get(x, y, z), x, y, z, into, true);
        }

        /// <summary>
        /// Does this ray hit the piece at 'cell' within its own shape? face: the side of the box it hits (so what you place goes there).
        /// </summary>
        public static bool RayHits(Vector3Int cell, Vector3 origin, Vector3 dir, float maxDist, out float dist, out Vector3Int face)
        {
            dist = float.MaxValue; face = Vector3Int.up;
            var s = Get(cell);
            found.Clear();
            HomeShapes.Boxes(s, cell.x, cell.y, cell.z, found, false);
            bool hit = false;
            foreach (var b in found)
            {
                float near = 0f, far = maxDist; int axis = -1; bool miss = false;
                for (int i = 0; i < 3 && !miss; i++)
                {
                    if (Mathf.Abs(dir[i]) < 1e-6f) { miss = origin[i] < b.min[i] || origin[i] > b.max[i]; continue; }
                    float a = (b.min[i] - origin[i]) / dir[i], c = (b.max[i] - origin[i]) / dir[i];
                    if (a > c) (a, c) = (c, a);
                    if (a > near) { near = a; axis = i; }
                    far = Mathf.Min(far, c);
                    miss = near > far;
                }
                if (miss || near >= dist) continue;
                dist = near; hit = true;
                face = Vector3Int.zero;
                if (axis >= 0) face[axis] = dir[axis] > 0 ? -1 : 1; else face = Vector3Int.up;
            }
            return hit;
        }

        /// <summary>One box around the whole piece (the outline you see when aiming at it).</summary>
        public static Bounds Outline(Vector3Int cell)
        {
            found.Clear();
            HomeShapes.Boxes(Get(cell), cell.x, cell.y, cell.z, found, false);
            if (found.Count == 0) return new Bounds(cell + Vector3.one * 0.5f, Vector3.one);
            var b = found[0];
            for (int i = 1; i < found.Count; i++) b.Encapsulate(found[i]);
            return b;
        }

        /// <summary>A ladder or ivy at this point?</summary>
        public static bool Climbable(Vector3 p)
        {
            var d = DefAt(Vector3Int.FloorToInt(p));
            return d != null && (d.Shape == HomeShape.Ladder || d.Shape == HomeShape.Ivy);
        }

        /// <summary>The other half of a two-block piece (door: above or below, bed: head or foot), or null.</summary>
        public static Vector3Int? OtherHalf(Vector3Int p, ushort state)
        {
            var d = HomeBlocks.Def(state);
            int flag = HomeBlocks.FlagOf(state);
            if (d == null) return null;
            if (d.Shape == HomeShape.Door) return p + ((flag & 1) != 0 ? Vector3Int.down : Vector3Int.up);
            if (d.Shape == HomeShape.Bed) return p + Forward(HomeBlocks.RotOf(state)) * ((flag & 1) != 0 ? -1 : 1);   // 1 = head
            return null;
        }

        /// <summary>The way a piece faces away from the player who placed it: 0 = +z, 1 = +x, 2 = -z, 3 = -x.</summary>
        public static Vector3Int Forward(int rot) => rot == 0 ? new Vector3Int(0, 0, 1) : rot == 1 ? new Vector3Int(1, 0, 0) : rot == 2 ? new Vector3Int(0, 0, -1) : new Vector3Int(-1, 0, 0);
        public static int RotTo(Vector3 dir) => Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? (dir.x > 0 ? 1 : 3) : (dir.z > 0 ? 0 : 2);
    }
}
