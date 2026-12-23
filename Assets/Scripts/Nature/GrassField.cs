using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Living grass on the world's grass blocks around the player: small painted tufts that bend with the wind
    /// (Resources/GrassWind.shader, Look/Wind.cs). The field is cut into patches of 10 x 10 blocks; at most one patch is built per
    /// frame, so walking never stutters, and a patch is built again when a block in it changes. Where a tuft stands
    /// depends only on block coordinates, so the grass stays put when you come back. Added to the game by NatureManager.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        const int P = 10;                                   // blocks per patch side
        const int Art = 32, Kinds = 6;                      // tuft pictures
        static int Radius => Mathf.RoundToInt(GameSettings.GrassDistance);      // Settings, Graphics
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
            material = new Material(shader) { mainTexture = Paint() };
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
            if (r < 10) { if (patches.Count > 0) Clear(); return; }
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
                if (!NatureGround.TopSurface(world, x, z, out var surface, out int y) || surface != BlockType.Grass && surface != BlockType.GrassHalf) continue;
                if (BlockInfo.IsPlant(world.GetBlock(x, y, z))) continue;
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
                    int kind = (int)(b % 89u % (uint)(lush > 0.62f ? Kinds : Kinds - 2));
                    Tuft(new Vector3(lx + R(0), foot - 0.02f, lz + R(12)), high, 0.42f + 0.22f * R(20), R(24) * Mathf.PI, kind, tint, R(6));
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

        // Two crossed cards with the same tuft on them.
        void Tuft(Vector3 p, float high, float half, float yaw, int kind, Color32 tint, float own)
        {
            float u0 = kind / (float)Kinds + 0.001f, u1 = (kind + 1) / (float)Kinds - 0.001f;
            for (int q = 0; q < 2; q++)
            {
                float a = yaw + q * Mathf.PI * 0.5f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * half;
                int s = verts.Count;
                verts.Add(p - side); verts.Add(p + side); verts.Add(p + side + Vector3.up * high); verts.Add(p - side + Vector3.up * high);
                uvs.Add(new Vector2(u0, 0)); uvs.Add(new Vector2(u1, 0)); uvs.Add(new Vector2(u1, 1)); uvs.Add(new Vector2(u0, 1));
                for (int k = 0; k < 4; k++) { colors.Add(tint); bends.Add(new Vector2(k < 2 ? 0f : high, own)); }
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
            }
        }

        /// <summary>The tuft pictures: thin leaning blades, dark at the root and sunny at the tip, in the colours of the grass block. The last two carry seed heads.</summary>
        public static Texture2D Paint()
        {
            int w = Art * Kinds;
            var px = new Color[w * Art];
            Color root = new Color32(0x2e, 0x3d, 0x1f, 255), leaf = new Color32(0x5e, 0x74, 0x36, 255), sun = new Color32(0x9a, 0xa6, 0x58, 255), seedCol = new Color32(0xb7, 0xa5, 0x67, 255);
            for (int i = 0; i < px.Length; i++) { px[i] = leaf; px[i].a = 0f; }
            for (int kind = 0; kind < Kinds; kind++)
            {
                var rng = new System.Random(51 + kind * 7);
                int blades = 13 + rng.Next(4);
                for (int b = 0; b < blades; b++)
                {
                    float x = 3f + (Art - 6f) * (b + 0.5f) / blades + (float)rng.NextDouble() * 2f - 1f;
                    float lean = ((float)rng.NextDouble() - 0.5f) * 11f + (x - Art / 2f) * 0.28f;
                    float tall = Mathf.Lerp(12f, 31f, (float)rng.NextDouble()) * (1f - 0.25f * Mathf.Abs(x - Art / 2f) / (Art / 2f));
                    float tone = 0.86f + 0.26f * (float)rng.NextDouble();
                    bool seeds = kind >= Kinds - 2 && b % 4 == 1;
                    if (seeds) tall = 31f;
                    for (int y = 0; y < (int)tall; y++)
                    {
                        float t = y / tall;
                        int cx = Mathf.RoundToInt(x + lean * t * t);
                        Color c = t < 0.45f ? Color.Lerp(root, leaf, t / 0.45f) : Color.Lerp(leaf, sun, (t - 0.45f) / 0.55f * 0.8f);
                        bool head = seeds && t > 0.74f;
                        if (head) c = Color.Lerp(seedCol, sun, (y % 3) * 0.25f);
                        c *= tone; c.a = 1f;
                        int wide = head ? 2 : t < 0.5f ? 2 : 1;
                        for (int k = 0; k < wide; k++)
                        {
                            int at = cx + k;
                            if (at >= 0 && at < Art) px[y * w + kind * Art + at] = k == 1 && !head ? new Color(c.r * 0.84f, c.g * 0.84f, c.b * 0.84f, 1f) : c;
                        }
                    }
                }
            }
            var tex = new Texture2D(w, Art, TextureFormat.RGBA32, false) { name = "Grass tufts", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
