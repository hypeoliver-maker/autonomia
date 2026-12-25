using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Living grass on the world's grass blocks around the player: small painted tufts that bend with the wind
    /// (Resources/GrassWind.shader, Look/Wind.cs), and the tall grass and flowers among them (MeadowPlants.cs). The field is cut into patches of 10 x 10 blocks; at most one patch is built per
    /// frame, so walking never stutters, and a patch is built again when a block in it changes. Where a tuft stands
    /// depends only on block coordinates, so the grass stays put when you come back. Added to the game by NatureManager.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        const int P = 10;                                   // blocks per patch side
        const int PlantsOnly = 26;                          // with the grass turned off, tall grass and flowers still show this far
        static int Radius => Mathf.RoundToInt(GameSettings.GrassDistance);      // Settings, Graphics
        bool lawn = true;
        float thick = 1f;

        sealed class Patch { public GameObject Go; public Mesh Mesh; public bool Dirty; }
        readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
        readonly Stack<Patch> spare = new Stack<Patch>();
        readonly List<Vector2Int> gone = new List<Vector2Int>();
        readonly List<Vector3> verts = new List<Vector3>(4096);
        readonly List<Vector2> uvs = new List<Vector2>(4096), bends = new List<Vector2>(4096);
        readonly List<Color32> colors = new List<Color32>(4096);
        readonly List<int> tris = new List<int>(8192);
        Material material;
        VoxelWorld world;
        int seed;

        public int PatchCount => patches.Count;

        void Start()
        {
            var shader = Resources.Load<Shader>("GrassWind");
            if (shader == null) { enabled = false; return; }
            material = new Material(shader) { mainTexture = MeadowPlants.Paint() };
            VoxelWorld.BlockSet += OnBlock;
        }

        void OnDestroy()
        {
            VoxelWorld.BlockSet -= OnBlock;
            Clear();
            while (spare.Count > 0) Destroy(spare.Pop().Mesh);
        }

        void OnBlock(int x, int y, int z, BlockType type)
        {
            if (patches.TryGetValue(new Vector2Int(x / P, z / P), out var p)) p.Dirty = true;
        }

        void Clear()
        {
            foreach (var p in patches.Values) Park(p);
            patches.Clear();
        }

        void Park(Patch p) { if (p.Go != null) p.Go.SetActive(false); p.Dirty = false; spare.Push(p); }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame && !MenuScenes.Running || gm.World == null || gm.World.Generator == null || gm.Player == null) { if (patches.Count > 0) Clear(); return; }
            if (world != gm.World || seed != gm.World.Seed || thick != GameSettings.GrassDensity) { Clear(); world = gm.World; seed = world.Seed; thick = GameSettings.GrassDensity; }
            var eye = gm.Player.transform.position;
            int r = Radius;
            if (lawn != r >= 10) { lawn = r >= 10; Clear(); }
            if (!lawn) r = PlantsOnly;
            Shader.SetGlobalVector("_GrassAt", new Vector4(eye.x, eye.y, eye.z, r));

            var here = new Vector2Int(Mathf.FloorToInt(eye.x / P), Mathf.FloorToInt(eye.z / P));
            int reach = r / P + 1;
            gone.Clear();
            foreach (var kv in patches) if (Mathf.Max(Mathf.Abs(kv.Key.x - here.x), Mathf.Abs(kv.Key.y - here.y)) > reach + 1) gone.Add(kv.Key);
            foreach (var k in gone) { Park(patches[k]); patches.Remove(k); }

            // The nearest patch that is missing or changed, one per frame.
            Vector2Int best = default; int bestD = int.MaxValue;
            for (int x = -reach; x <= reach; x++)
            for (int z = -reach; z <= reach; z++)
            {
                int d = x * x + z * z;
                if (d >= bestD) continue;
                var k = new Vector2Int(here.x + x, here.y + z);
                if (k.x < 0 || k.y < 0 || (k.x + 1) * P > WorldSettings.SizeBlocks || (k.y + 1) * P > WorldSettings.SizeBlocks) continue;
                if (patches.TryGetValue(k, out var had) && !had.Dirty) continue;
                if (!world.IsLoaded(k.x * P / Chunk.S, k.y * P / Chunk.S)) continue;
                best = k; bestD = d;
            }
            if (bestD != int.MaxValue) Build(best);
        }

        void Build(Vector2Int k)
        {
            if (!patches.TryGetValue(k, out var p))
            {
                p = spare.Count > 0 ? spare.Pop() : new Patch();
                patches[k] = p;
            }
            p.Dirty = false;
            verts.Clear(); uvs.Clear(); bends.Clear(); colors.Clear(); tris.Clear();
            uint salt = Noise.SubSeed(seed, 110);
            for (int lz = 0; lz < P; lz++)
            for (int lx = 0; lx < P; lx++)
            {
                int x = k.x * P + lx, z = k.y * P + lz;
                bool grown = Plants(x, z, lx, lz);
                if (!lawn) continue;
                if (!NatureGround.TopSurface(world, x, z, out var surface, out int y)) continue;
                if (grown && MeadowPlants.Is(surface)) surface = world.GetBlock(x, --y - 1, z);     // the lawn goes on between the flowers
                if (surface != BlockType.Grass && surface != BlockType.GrassHalf) continue;
                uint h = Noise.Mix(salt ^ Noise.Mix(unchecked((uint)x * 0x27d4eb2du + 5u)) ^ Noise.Mix(unchecked((uint)z * 0x165667b1u + 9u)));
                // Meadows and short lawns: slow patches of longer and shorter, thicker and thinner grass.
                float lush = Mathf.Clamp01(0.52f + 0.75f * Noise.Gradient(x * 0.043f, z * 0.043f, 912u));
                int count = 1 + (int)(lush * 2.2f + ((h >> 28) & 7) / 7f);
                if (thick < 0.99f) count = (int)(count * thick + ((h >> 20) & 0xFF) / 256f);
                float warmth = Noise.Gradient(x * .115f, z * .115f, 179u);      // the same warm and cool patches as the ground (ChunkMesher)
                float foot = surface == BlockType.GrassHalf ? y - HalfBlocks.Height : y;
                bool shaded = Covered(x, y, z);
                for (int i = 0; i < count; i++)
                {
                    uint b = Noise.Mix(h + (uint)i * 0x9E3779B9u + 1u);
                    float R(int s) => ((b >> s) & 0xFF) / 255f;
                    float high = Mathf.Lerp(0.26f, 0.50f, R(16)) + 0.40f * lush * lush * R(8);
                    float light = (0.90f + 0.16f * R(4)) * (shaded ? 0.72f : 1f);
                    var tint = new Color32(Byte((222 + warmth * 64) * light), Byte((245 + warmth * 20) * light), Byte((225 - warmth * 44) * light), 255);
                    // Seed heads only here and there in the longest grass.
                    int kind = lush > 0.72f && b % 13u == 0 ? MeadowPlants.Short - 1 : (int)(b % 89u % (uint)(MeadowPlants.Short - 1));
                    Tuft(new Vector3(lx + R(0), foot - 0.02f, lz + R(12)), high, 0.42f + 0.22f * R(20), R(24) * Mathf.PI, MeadowPlants.ShortTuft(kind), tint, R(6));
                }
            }
            if (p.Mesh == null) p.Mesh = new Mesh { name = "Grass" };
            p.Mesh.Clear();
            if (verts.Count > 0)
            {
                p.Mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                p.Mesh.SetVertices(verts); p.Mesh.SetUVs(0, uvs); p.Mesh.SetUVs(1, bends); p.Mesh.SetColors(colors); p.Mesh.SetTriangles(tris, 0);
                var bounds = p.Mesh.bounds; bounds.Expand(1.5f); p.Mesh.bounds = bounds;     // room to bend
            }
            if (p.Go == null)
            {
                p.Go = new GameObject("Grass patch");
                p.Go.transform.SetParent(transform, false);
                p.Go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = p.Go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            p.Go.transform.position = new Vector3(k.x * P, 0f, k.y * P);
            p.Go.SetActive(verts.Count > 0);
        }

        bool Covered(int x, int y, int z)
        {
            for (int up = y + 1; up < y + 12; up++) if (BlockInfo.IsLeaves(world.GetBlock(x, up, z))) return true;
            return false;
        }

        static byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        /// <summary>The tall grass and flowers in this column, wherever they stand: also under a roof, on a ledge or in a room deep down.</summary>
        bool Plants(int x, int z, int lx, int lz)
        {
            var c = world.GetChunk(x / Chunk.S, z / Chunk.S);
            int cx = x % Chunk.S, cz = z % Chunk.S;
            bool any = false;
            // By themselves they grow on the surface only; where somebody dug they can stand anywhere.
            int low = Mathf.Max(1, world.HasEdits(x / Chunk.S, z / Chunk.S) ? c.MinY : c.GroundAt(cx, cz) - 12);
            for (int y = Mathf.Min(c.MaxY, Chunk.H - 1); y >= low; y--)
            {
                var b = (BlockType)c.Blocks[Chunk.Index(cx, y, cz)];
                if (!MeadowPlants.Is(b)) continue;
                any = true;
                float foot = y - 1f + HalfBlocks.Fill((BlockType)c.Blocks[Chunk.Index(cx, y - 1, cz)]) - 0.02f;
                float light = Covered(x, y, z) ? 0.76f : 1f, warmth = Noise.Gradient(x * .115f, z * .115f, 179u);
                int first = colors.Count;
                if (b == BlockType.TallGrass) TallGrass(x, z, new Vector3(lx, foot, lz), light, warmth);
                else Flowers(b, x, z, new Vector3(lx, foot, lz), light);
                var sky = ChunkMesher.SmallLight(c, cx, y, cz);
                if (sky.a < 255)
                    for (int i = first; i < colors.Count; i++) { var own = colors[i]; colors[i] = new Color32((byte)(own.r * sky.r / 255), (byte)(own.g * sky.g / 255), (byte)(own.b * sky.b / 255), sky.a); }
            }
            return any;
        }

        /// <summary>Tests: how many corners of plants stand in this cell, and how much sky reaches them (0 to 255).</summary>
        internal (int corners, int sky) Drawn(Vector3Int cell)
        {
            var k = new Vector2Int(cell.x / P, cell.z / P);
            if (!patches.TryGetValue(k, out var p) || p.Mesh == null) return (0, 0);
            int n = 0, sky = 0;
            var v = p.Mesh.vertices; var col = p.Mesh.colors32;
            for (int i = 0; i < v.Length; i++)
            {
                var d = v[i] + new Vector3(k.x * P, 0f, k.y * P) - (cell + new Vector3(.5f, .5f, .5f));
                if (Mathf.Abs(d.x) < .6f && Mathf.Abs(d.z) < .6f && Mathf.Abs(d.y) < .6f) { n++; sky = Mathf.Max(sky, col[i].a); }
            }
            return (n, sky);
        }

        void TallGrass(int x, int z, Vector3 at, float light, float warmth)
        {
            uint h = Noise.Mix(unchecked((uint)x * 73856093u ^ (uint)z * 83492791u ^ 0x5bd1e995u));
            for (int i = 0; i < 3; i++)
            {
                uint b = Noise.Mix(h + (uint)i * 0x9E3779B9u);
                float R(int s) => ((b >> s) & 0xFF) / 255f;
                float a = i * 2.1f + R(0) * 1.4f, r = i == 0 ? 0.06f : 0.20f, l = light * (0.88f + 0.14f * R(4));
                var tint = new Color32(Byte((214 + warmth * 60) * l), Byte((240 + warmth * 20) * l), Byte((218 - warmth * 44) * l), 255);
                Tuft(at + new Vector3(0.5f + Mathf.Cos(a) * r, 0f, 0.5f + Mathf.Sin(a) * r), (i == 0 ? 0.80f : 0.58f) + 0.22f * R(8), 0.36f + 0.14f * R(16), R(20) * Mathf.PI,
                     MeadowPlants.TallTuft((int)(b % 61u % MeadowPlants.Tall)), tint, R(6));
            }
        }

        void Flowers(BlockType b, int x, int z, Vector3 at, float light)
        {
            var kind = MeadowPlants.KindAt(x, z);
            byte l = Byte(255f * light);
            var tint = new Color32(l, l, l, 255);
            for (int i = MeadowPlants.Stems(b, x, z) - 1; i >= 0; i--)
            {
                var s = MeadowPlants.StemOf(x, z, i, kind);
                float own = (s.Own & 255) / 255f;
                var foot = at + new Vector3(s.X, 0f, s.Z);
                if (kind == FlowerKind.Lupine) { Tuft(foot, s.High + 0.10f, 0.24f * s.Size, s.Yaw, MeadowPlants.Lupine((int)(s.Own >> 9 & 1)), tint, own); continue; }
                Tuft(foot, s.High, 0.17f * s.Size, s.Yaw, MeadowPlants.StemPicture(kind), tint, own);
                float half = kind == FlowerKind.Poppy ? 0.175f : kind == FlowerKind.Daisy ? 0.155f : kind == FlowerKind.Cornflower ? 0.145f : 0.125f;
                float cup = kind == FlowerKind.Poppy ? 0.075f : kind == FlowerKind.Daisy ? 0.012f : 0.05f;
                Head(foot + Vector3.up * s.High, half * s.Size, cup * s.Size, s.Yaw, 0.30f + 0.35f * own, MeadowPlants.Head(kind, (int)(s.Own >> 9 & 1)), tint, s.High, own);
            }
        }

        // The petals: a shallow bowl of four triangles, tipped a little to one side like a flower looking for the sun.
        void Head(Vector3 p, float half, float cup, float yaw, float tip, Rect art, Color32 tint, float high, float own)
        {
            var turn = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(tip * Mathf.Rad2Deg, Vector3.right);
            int s = verts.Count;
            verts.Add(p + Vector3.up * 0.005f); uvs.Add(art.center);
            for (int k = 0; k < 4; k++)
            {
                float sx = k == 0 || k == 3 ? -1f : 1f, sz = k < 2 ? -1f : 1f;
                verts.Add(p + turn * new Vector3(sx * half, cup, sz * half));
                uvs.Add(new Vector2(sx < 0f ? art.xMin : art.xMax, sz < 0f ? art.yMin : art.yMax));
            }
            for (int k = 0; k < 5; k++) { colors.Add(tint); bends.Add(new Vector2(high, own)); }
            for (int k = 0; k < 4; k++) { tris.Add(s); tris.Add(s + 1 + (k + 1) % 4); tris.Add(s + 1 + k); }
        }

        // Two crossed cards with the same tuft on them.
        void Tuft(Vector3 p, float high, float half, float yaw, Rect art, Color32 tint, float own)
        {
            float u0 = art.xMin, u1 = art.xMax;
            for (int q = 0; q < 2; q++)
            {
                float a = yaw + q * Mathf.PI * 0.5f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * half;
                int s = verts.Count;
                verts.Add(p - side); verts.Add(p + side); verts.Add(p + side + Vector3.up * high); verts.Add(p - side + Vector3.up * high);
                uvs.Add(new Vector2(u0, art.yMin)); uvs.Add(new Vector2(u1, art.yMin)); uvs.Add(new Vector2(u1, art.yMax)); uvs.Add(new Vector2(u0, art.yMax));
                for (int k = 0; k < 4; k++) { colors.Add(tint); bends.Add(new Vector2(k < 2 ? 0f : high, own)); }
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
            }
        }
    }
}
