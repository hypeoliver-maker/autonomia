using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// One column of blocks. Blocks are stored in a flat byte array (one byte per block),
    /// indexed as (y * S + z) * S + x, so machines and pipes can later be added as extra layers
    /// on top of this same chunk grid.
    /// </summary>
    public sealed class Chunk
    {
        public const int S = WorldSettings.ChunkSize;
        public const int H = WorldSettings.Height;

        public readonly int X;
        public readonly int Z;
        /// <summary>
        /// One byte a block. Of far away chunks only a packed copy is kept (Pack): most of a chunk is long runs of the same stone, so
        /// it takes some kilobytes instead of 250. Asking for the blocks unpacks them again.
        /// </summary>
        public byte[] Blocks => blocks ?? Unpack();
        byte[] blocks;
        byte[] packed;
        const int Volume = S * S * H;
        static readonly System.Collections.Concurrent.ConcurrentBag<byte[]> spare = new System.Collections.Concurrent.ConcurrentBag<byte[]>();
        static byte[] Fresh() => spare.TryTake(out var b) ? b : new byte[Volume];

        /// <summary>Main thread: how many workers are reading this chunk right now (Around.Hold).</summary>
        internal int Readers;
        internal bool Packed => blocks == null;

        /// <summary>Main thread only, and only while nobody reads the chunk.</summary>
        internal void Pack()
        {
            if (blocks == null || Readers > 0) return;
            var b = blocks;
            var o = packer ??= new byte[Volume * 2];
            var wide = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(b);
            int n = 0;
            for (int i = 0; i < Volume;)
            {
                byte v = b[i];
                int end = i + 1, most = System.Math.Min(Volume, i + 65535);
                while (end < most && (end & 7) != 0 && b[end] == v) end++;
                if ((end & 7) == 0)
                {
                    ulong all = v * 0x0101010101010101UL;
                    while (end + 8 <= most && wide[end >> 3] == all) end += 8;
                    while (end < most && b[end] == v) end++;
                }
                if (n + 3 > o.Length) return;   // no gain: it stays as it is
                int run = end - i;
                o[n++] = v; o[n++] = (byte)run; o[n++] = (byte)(run >> 8);
                i = end;
            }
            if (n > Volume / 2) return;
            packed = new byte[n];
            System.Buffer.BlockCopy(o, 0, packed, 0, n);
            Forget();
        }
        [System.ThreadStatic] static byte[] packer;

        byte[] Unpack()
        {
            lock (this)
            {
                if (blocks != null) return blocks;
                var b = Fresh();
                int at = 0;
                for (int i = 0; i < packed.Length; i += 3)
                {
                    int run = packed[i + 1] | packed[i + 2] << 8;
                    new System.Span<byte>(b, at, run).Fill(packed[i]);
                    at += run;
                }
                packed = null;
                return blocks = b;
            }
        }

        /// <summary>The chunk is dropped (or packed): its block list serves the next one.</summary>
        internal void Forget()
        {
            if (blocks == null || Readers > 0) return;
            if (spare.Count < 64) { System.Array.Clear(blocks, 0, Volume); spare.Add(blocks); }
            blocks = null;
        }

        /// <summary>Highest y that contains a solid block (used to skip empty sky when meshing).</summary>
        public int MaxY;

        /// <summary>Lowest y with an open (air or water) block in this chunk, minus one. For information.</summary>
        public int MinY;

        /// <summary>
        /// Open[y] is true when the slice at height y has any air or water in it. The mesher skips
        /// slices where this slice, the ones above and below, and the same slice of the four
        /// neighbouring chunks are all closed: nothing can be seen there. Anything that digs a block
        /// (mining) must set Open[y] = true for that block's chunk, then rebuild the mesh.
        /// </summary>
        public readonly bool[] Open = new bool[H];

        /// <summary>Ground height (top solid block before caves) for this chunk's columns plus a
        /// one-column border: index (z + 1) * (S + 2) + (x + 1), x and z from -1 to S.</summary>
        public readonly short[] Ground = new short[(S + 2) * (S + 2)];

        /// <summary>Per column (x + z * S): where hard stone ends and where soft stone begins.</summary>
        public readonly short[] HardTop = new short[S * S];
        public readonly short[] SoftBottom = new short[S * S];

        public int GroundAt(int x, int z) => Ground[(z + 1) * (S + 2) + (x + 1)];

        /// <summary>Works out Open[] and MinY from the blocks. Call after generating or carving.</summary>
        public void UpdateOpenSlices()
        {
            MinY = H;
            for (int y = 0; y < H; y++)
            {
                bool open = false;
                int start = y * S * S, end = start + S * S;
                for (int i = start; i < end; i++)
                {
                    byte b = Blocks[i];
                    if (b == (byte)BlockType.Air || b == (byte)BlockType.Water) { open = true; break; }
                }
                Open[y] = open;
                if (open && MinY == H) MinY = y > 0 ? y - 1 : 0;
            }
        }

        /// <summary>The mesh is cut into sections this many blocks high: digging redraws one of them, and caves far above or below are not drawn at all.</summary>
        public const int SectionHeight = 32, SectionCount = H / SectionHeight;

        internal sealed class Section
        {
            public GameObject Object;            // null while there is nothing to see in it
            public Mesh Mesh;
            public int Want = 1, Has, Asked;     // how often its blocks changed; of which of those the mesh is; which one is being made
            public int Level, AskedLevel;        // how detailed it is drawn (ChunkMesher.Full to Quarter)
            public ChunkMesher.LogFace[] Logs;
        }
        /// <summary>Seen from far away: its sides in big steps, and whether the mesh of its region has them (World/FarLand.cs).</summary>
        internal ChunkMesher.FarQuad[] Far;
        internal bool FarOn;
        internal int FarLevel, FarVersion, FarAsked, FarAskedLevel;
        /// <summary>Goes up with every changed block.</summary>
        internal int Changes = 1;

        internal readonly Section[] Sections = new Section[SectionCount];
        internal Section SectionAt(int i) => Sections[i] ??= new Section();

        int surfaceLow = -1;
        /// <summary>The lowest section with ground surface in it: from there up a chunk is drawn from any distance.</summary>
        internal int SurfaceLow
        {
            get
            {
                if (surfaceLow >= 0) return surfaceLow;
                int low = H;
                foreach (short g in Ground) if (g < low) low = g;
                return surfaceLow = Mathf.Clamp(low - 3, 0, H - 1) / SectionHeight;
            }
        }

        /// <summary>The meshes of the sections that are drawn.</summary>
        public System.Collections.Generic.IEnumerable<Mesh> Meshes { get { foreach (var s in Sections) if (s != null && s.Mesh != null) yield return s.Mesh; } }

        /// <summary>Holds the sections (each a child with its own mesh).</summary>
        public GameObject Object;
        /// <summary>The visible sides of its logs (from the last mesh), and their raised bark while the player is near (VoxelWorld.ShowBark).</summary>
        internal ChunkMesher.LogFace[] Logs;
        internal GameObject Bark;
        internal bool BarkOld;
        public bool HasMesh;

        public Chunk(int x, int z)
        {
            X = x;
            Z = z;
            blocks = Fresh();
        }

        public static int Index(int x, int y, int z) => (y * S + z) * S + x;
    }
}
