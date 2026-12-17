using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Owns all chunk data and streams chunk meshes in and out around the player.
    /// Chunk data is created on demand from the seed. Because nothing can be edited yet, data
    /// far from the player is simply dropped and regenerated later. Save/load (step 4) must
    /// keep edited chunks instead of dropping them.
    /// </summary>
    public sealed class VoxelWorld : MonoBehaviour
    {
        const int S = WorldSettings.ChunkSize;
        const int Side = WorldSettings.ChunksPerSide;
        const int MeshesPerFrame = 2;

        public static VoxelWorld Instance { get; private set; }

        public int Seed { get; private set; }

        readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        WorldGenerator generator;
        Material material;
        Material waterMaterial;
        Material[] materials;
        Transform viewer;
        int unloadCountdown;

        static int Key(int cx, int cz) => cx * Side + cz;

        public int LoadedMeshCount
        {
            get
            {
                int n = 0;
                foreach (var c in chunks.Values) if (c.HasMesh) n++;
                return n;
            }
        }

        public void Init(int seed, Material mat)
        {
            Instance = this;
            foreach (var c in chunks.Values) ReleaseObject(c);
            chunks.Clear();
            Seed = seed;
            generator = new WorldGenerator(seed);
            material = mat;
            // Water uses its own see-through shader with the same block atlas.
            var waterShader = Resources.Load<Shader>("VoxelWater");
            if (waterMaterial == null && waterShader != null) waterMaterial = new Material(waterShader);
            if (waterMaterial != null && mat != null) waterMaterial.mainTexture = mat.mainTexture;
            materials = waterMaterial != null ? new[] { material, waterMaterial } : new[] { material, material };
        }

        public void SetViewer(Transform t) => viewer = t;

        public Chunk GetChunk(int cx, int cz)
        {
            int key = Key(cx, cz);
            if (!chunks.TryGetValue(key, out var c))
            {
                c = new Chunk(cx, cz);
                generator.Fill(c);
                chunks[key] = c;
            }
            return c;
        }

        /// <summary>Block at world coordinates. Outside the fixed world it is air; below it is solid.</summary>
        public BlockType GetBlock(int x, int y, int z)
        {
            if (y < 0) return BlockType.Stone;
            if (y >= WorldSettings.Height) return BlockType.Air;
            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return BlockType.Air;
            int cx = x / S, cz = z / S;
            var c = GetChunk(cx, cz);
            return (BlockType)c.Blocks[Chunk.Index(x - cx * S, y, z - cz * S)];
        }

        /// <summary>Dry, grassy ground as close to the middle of the world as possible.</summary>
        public Vector3 SpawnPoint()
        {
            generator.FindSpawn(out int x, out int z);
            return new Vector3(x + 0.5f, generator.Height(x, z) + 1.01f, z + 0.5f);
        }

        /// <summary>The seed's world generator, for code that needs to ask about terrain (heights, water).</summary>
        public WorldGenerator Generator => generator;

        /// <summary>Builds (or rebuilds) the mesh for one chunk right now.</summary>
        public Chunk EnsureMesh(int cx, int cz)
        {
            var c = GetChunk(cx, cz);
            if (c.HasMesh) return c;

            var mesh = ChunkMesher.Build(c, this);
            if (c.Object == null)
            {
                c.Object = new GameObject($"Chunk {cx},{cz}");
                c.Object.transform.SetParent(transform, false);
                c.Object.transform.position = new Vector3(cx * S, 0, cz * S);
                c.Object.AddComponent<MeshFilter>();
                c.Object.AddComponent<MeshRenderer>();
            }
            var mf = c.Object.GetComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = c.Object.GetComponent<MeshRenderer>();
            mr.sharedMaterials = materials;
            c.HasMesh = true;
            return c;
        }

        void Update()
        {
            if (viewer == null || generator == null) return;

            int pcx = Mathf.Clamp(Mathf.FloorToInt(viewer.position.x) / S, 0, Side - 1);
            int pcz = Mathf.Clamp(Mathf.FloorToInt(viewer.position.z) / S, 0, Side - 1);
            int r = WorldSettings.RenderDistanceChunks;

            // Mesh the nearest chunks that are still missing, a couple per frame so there are no hitches.
            for (int built = 0; built < MeshesPerFrame; built++)
            {
                int bestX = -1, bestZ = -1, bestD = int.MaxValue;
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int d = dx * dx + dz * dz;
                        if (d > r * r || d >= bestD) continue;
                        int cx = pcx + dx, cz = pcz + dz;
                        if (cx < 0 || cz < 0 || cx >= Side || cz >= Side) continue;
                        if (chunks.TryGetValue(Key(cx, cz), out var existing) && existing.HasMesh) continue;
                        bestD = d; bestX = cx; bestZ = cz;
                    }
                }
                if (bestX < 0) break;
                EnsureMesh(bestX, bestZ);
            }

            // Occasionally drop chunks that are well outside the view.
            if (--unloadCountdown <= 0)
            {
                unloadCountdown = 30;
                List<int> remove = null;
                foreach (var kv in chunks)
                {
                    var c = kv.Value;
                    if (Mathf.Max(Mathf.Abs(c.X - pcx), Mathf.Abs(c.Z - pcz)) <= r + 2) continue;
                    ReleaseObject(c);
                    (remove ?? (remove = new List<int>())).Add(kv.Key);
                }
                if (remove != null)
                    foreach (var k in remove) chunks.Remove(k);
            }
        }

        static void ReleaseObject(Chunk c)
        {
            if (c.Object == null) return;
            var mf = c.Object.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                if (Application.isPlaying) Destroy(mf.sharedMesh); else DestroyImmediate(mf.sharedMesh);
            }
            if (Application.isPlaying) Destroy(c.Object); else DestroyImmediate(c.Object);
            c.Object = null;
        }
    }
}
