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
        public WorldSites Sites { get; private set; }

        readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        WorldGenerator generator;
        Material material;
        Material waterMaterial;
        Material[] materials;
        Transform viewer;

        // Caves are only meshed near the player's height (see ChunkMesher.Build). The view moves in
        // steps of ViewStep blocks; when it moves, nearby chunks are rebuilt, nearest first.
        const int ViewStep = 24, ViewReach = 48;
        int viewStep = int.MinValue;
        int viewLo = WorldSettings.Height, viewHi = WorldSettings.Height;
        int unloadCountdown;

        // Player edits (mined / placed blocks), kept per chunk so they survive the chunk being dropped and
        // regenerated, and so they can be saved. chunk key -> (local block index -> block id).
        readonly Dictionary<int, Dictionary<int, byte>> edits = new Dictionary<int, Dictionary<int, byte>>();

        static int Key(int cx, int cz) => cx * Side + cz;

        // Chunks a chunk totem keeps loaded (Machines/ChunkTotem.cs): never dropped while far away (only their mesh is),
        // and they count as streamed, so machines, pipes, quarries and liquids in them keep running.
        readonly HashSet<int> kept = new HashSet<int>();

        /// <summary>Replaces the set of kept chunks (chunk coordinates; outside the world is ignored).</summary>
        public void SetKept(IEnumerable<Vector2Int> list)
        {
            kept.Clear();
            foreach (var p in list)
                if (p.x >= 0 && p.y >= 0 && p.x < Side && p.y < Side) kept.Add(Key(p.x, p.y));
        }

        public bool IsKept(int cx, int cz) => kept.Contains(Key(cx, cz));

        public int LoadedMeshCount
        {
            get
            {
                int n = 0;
                foreach (var c in chunks.Values) if (c.HasMesh) n++;
                return n;
            }
        }

        public void Init(int seed, Material mat, SaveData save = null)
        {
            Instance = this;
            foreach (var c in chunks.Values) ReleaseObject(c);
            chunks.Clear();
            edits.Clear();
            kept.Clear();
            Rockets.Clear();
            Home.Clear();
            Sites = save == null ? null : new WorldSites(save);
            Seed = seed;
            Mining.Seed = seed;
            if (Machines.Instance != null) Machines.Instance.Clear();
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.Clear();
            generator = new WorldGenerator(seed, save);
            Details = save == null ? null : new CaveDetails(generator, Sites, save);
            material = mat;
            // Water uses its own see-through shader with the same block atlas.
            var waterShader = Resources.Load<Shader>("VoxelWater");
            if (waterMaterial == null && waterShader != null) waterMaterial = new Material(waterShader);
            if (waterMaterial != null && mat != null) waterMaterial.mainTexture = mat.mainTexture;
            ApplyWaterLook(fancyWater);
            materials = waterMaterial != null ? new[] { material, waterMaterial } : new[] { material, material };
        }

        /// <summary>Roof spikes, pillars, half blocks and cave pebbles in new land (null in a bare test world).</summary>
        public CaveDetails Details { get; private set; }

        public void SetViewer(Transform t) => viewer = t;

        static bool fancyWater;
        /// <summary>Mirroring water (VoxelWaterFancy) or the plain one, for every world (Look/Look.cs).</summary>
        public static void ApplyWaterLook(bool fancy)
        {
            fancyWater = fancy;
            var w = Instance;
            if (w == null || w.waterMaterial == null) return;
            var s = Resources.Load<Shader>(fancy ? "VoxelWaterFancy" : "VoxelWater");
            if (s != null && s.isSupported) w.waterMaterial.shader = s;
        }

        public Chunk GetChunk(int cx, int cz)
        {
            int key = Key(cx, cz);
            if (!chunks.TryGetValue(key, out var c))
            {
                c = new Chunk(cx, cz);
                generator.Fill(c);
                Sites?.Stamp(c, key, edits.ContainsKey(key));
                Details?.Stamp(c);
                // Mushrooms grow only where nobody had been before they came, as with the mazes: a cave you know does not change.
                if (Sites != null && Sites.Dungeons.Layout.Mazes(cx, cz)) MushroomPatches.Stamp(c, generator);
                ApplyEdits(c, key);
                chunks[key] = c;
                if (LiquidSystem.Instance != null) LiquidSystem.Instance.OnChunkLoaded(cx, cz); // liquid that waited for this chunk flows on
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

        /// <summary>Block at world coordinates if its chunk is loaded (never generates one). Liquids use this.</summary>
        public bool TryGetBlock(int x, int y, int z, out BlockType b)
        {
            b = BlockType.Air;
            if (y < 0 || y >= WorldSettings.Height || x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return false;
            if (!chunks.TryGetValue(Key(x / S, z / S), out var c)) return false;
            b = (BlockType)c.Blocks[Chunk.Index(x % S, y, z % S)];
            return true;
        }

        public bool IsLoaded(int cx, int cz) => chunks.ContainsKey(Key(cx, cz));

        // Power network lookups can briefly cache chunks far outside the streamed area.
        // Match the unload radius so those reads cannot act as chunk loaders.
        internal bool IsStreamed(int cx, int cz)
        {
            if (!IsLoaded(cx,cz)) return false;
            if (kept.Contains(Key(cx, cz))) return true;   // a chunk totem keeps it running
            if (viewer == null) return true;
            int radius = WorldSettings.RenderDistanceChunks + 2;
            if (Mathf.Abs(cx - Mathf.FloorToInt(viewer.position.x) / S) <= radius &&
                Mathf.Abs(cz - Mathf.FloorToInt(viewer.position.z) / S) <= radius) return true;
            return NearRemotePlayer(cx, cz, RemoteRadius + 1);
        }

        // ---- multiplayer (Assets/Scripts/Net/) ----

        /// <summary>Host: where the joined friends stand. Chunks around them stay loaded and running like the host's own.</summary>
        public static readonly List<Vector3> RemoteViewers = new List<Vector3>();
        /// <summary>How many chunks around a friend the host keeps loaded (their own game draws its own view).</summary>
        public const int RemoteRadius = 4;
        /// <summary>Every block change (host: sent to the joined friends, see NetServer).</summary>
        public static event System.Action<int, int, int, BlockType> BlockSet;

        bool NearRemotePlayer(int cx, int cz, int radius)
        {
            foreach (var p in RemoteViewers)
                if (Mathf.Abs(cx - Mathf.FloorToInt(p.x) / S) <= radius && Mathf.Abs(cz - Mathf.FloorToInt(p.z) / S) <= radius) return true;
            return false;
        }

        static readonly System.Diagnostics.Stopwatch remoteLoadClock = new System.Diagnostics.Stopwatch();

        /// <summary>
        /// Generates missing chunks around each friend, so their machines, pipes and drops run on the host. Nearest
        /// first (the one they stand in comes before the corners), and only for about 3 ms a frame (at least one chunk):
        /// a friend walking into new land far from the host must not make the host's game stutter.
        /// </summary>
        void LoadAroundRemotePlayers()
        {
            remoteLoadClock.Restart();
            bool first = true;
            foreach (var p in RemoteViewers)
            {
                int pcx = Mathf.Clamp(Mathf.FloorToInt(p.x) / S, 0, Side - 1), pcz = Mathf.Clamp(Mathf.FloorToInt(p.z) / S, 0, Side - 1);
                for (int ring = 0; ring <= RemoteRadius; ring++)
                    for (int dz = -ring; dz <= ring; dz++)
                        for (int dx = -ring; dx <= ring; dx++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                            int cx = pcx + dx, cz = pcz + dz;
                            if (cx < 0 || cz < 0 || cx >= Side || cz >= Side || chunks.ContainsKey(Key(cx, cz))) continue;
                            if (!first && remoteLoadClock.Elapsed.TotalMilliseconds > 3.0) return;
                            GetChunk(cx, cz);
                            first = false;
                        }
            }
        }

        /// <summary>Redraws the block at (x, y, z) without changing it (a liquid level changed).</summary>
        public void MarkChanged(int x, int y, int z)
        {
            int cx = x / S, cz = z / S, lx = x - cx * S, lz = z - cz * S;
            if (!chunks.TryGetValue(Key(cx, cz), out var c)) return;
            Rebuild(c);
            if (lx == 0) TouchNeighbour(cx - 1, cz, y, BlockType.Stone);
            if (lx == S - 1) TouchNeighbour(cx + 1, cz, y, BlockType.Stone);
            if (lz == 0) TouchNeighbour(cx, cz - 1, y, BlockType.Stone);
            if (lz == S - 1) TouchNeighbour(cx, cz + 1, y, BlockType.Stone);
        }

        internal bool HasEdit(Vector3Int p) =>
            edits.TryGetValue(Key(p.x / S, p.z / S), out var own) && own.ContainsKey(Chunk.Index(p.x % S, p.y, p.z % S));

        /// <summary>Drops the remembered edit at (x, y, z) without changing the block: the block is back to
        /// what the generator makes there (liquid that ran into an open cave and drained away again).</summary>
        public void ForgetEdit(int x, int y, int z)
        {
            if (edits.TryGetValue(Key(x / S, z / S), out var own)) own.Remove(Chunk.Index(x % S, y, z % S));
        }

        // ---- player edits ----

        void ApplyEdits(Chunk c, int key)
        {
            if (edits.TryGetValue(key, out var own))
            {
                foreach (var kv in own)
                {
                    c.Blocks[kv.Key] = kv.Value;
                    if (kv.Value == (byte)BlockType.Rocket) Rockets.Add(new Vector3Int(c.X * S + kv.Key % S, kv.Key / (S * S), c.Z * S + kv.Key / S % S));
                    int y = kv.Key / (S * S);
                    if (kv.Value != (byte)BlockType.Air) { if (y > c.MaxY) c.MaxY = y; if (y < c.MinY) c.MinY = y; }
                    else if (y - 1 < c.MinY) c.MinY = Mathf.Max(0, y - 1);
                    if (kv.Value == (byte)BlockType.Air || !BlockInfo.IsOpaque((BlockType)kv.Value) || BlockInfo.IsLiquid((BlockType)kv.Value)) c.Open[y] = true; // the mesher skips closed slices
                }
            }
            // Older saves can have drained water before reeds were introduced.
            if (own != null)
                foreach (var kv in own)
                    if (kv.Value != (byte)BlockType.Water && kv.Key + S*S < c.Blocks.Length &&
                        c.Blocks[kv.Key + S*S] == (byte)BlockType.Reeds)
                        c.Blocks[kv.Key + S*S] = (byte)BlockType.Air;
            // The same for a wild crop (new in the farming update) over ground a player dug away or built on before.
            if (own != null)
                foreach (var kv in own)
                    if (kv.Key + S*S < c.Blocks.Length && Crops.IsCrop((BlockType)c.Blocks[kv.Key + S*S]) && !Crops.Holds((BlockType)kv.Value))
                        c.Blocks[kv.Key + S*S] = (byte)BlockType.Air;
            // And mushrooms over a floor that is gone.
            if (own != null)
                foreach (var kv in own)
                    if (kv.Key + S*S < c.Blocks.Length && c.Blocks[kv.Key + S*S] == (byte)BlockType.CaveMushroom && !BlockInfo.IsSolid((BlockType)kv.Value))
                        c.Blocks[kv.Key + S*S] = (byte)BlockType.Air;
            // A hole mined at the edge of a neighbouring chunk exposes faces of this chunk: let the mesher see them.
            for (int d = 0; d < 4; d++)
            {
                int dx = d == 0 ? 1 : d == 1 ? -1 : 0, dz = d == 2 ? 1 : d == 3 ? -1 : 0;
                int nx = c.X + dx, nz = c.Z + dz;
                if (nx < 0 || nz < 0 || nx >= Side || nz >= Side) continue;
                if (!edits.TryGetValue(Key(nx, nz), out var nb)) continue;
                foreach (var kv in nb)
                {
                    if (kv.Value != (byte)BlockType.Air) continue;
                    int lx = kv.Key % S, lz = (kv.Key / S) % S, y = kv.Key / (S * S);
                    bool touches = (dx == 1 && lx == 0) || (dx == -1 && lx == S - 1) || (dz == 1 && lz == 0) || (dz == -1 && lz == S - 1);
                    if (touches && y - 1 < c.MinY) c.MinY = Mathf.Max(0, y - 1);
                }
            }
        }

        /// <summary>
        /// Changes one block, remembers the edit and rebuilds the affected chunk meshes right away
        /// (plus the neighbouring chunk when the block is on a chunk border). Returns false if out of range.
        /// </summary>
        public bool SetBlock(int x, int y, int z, BlockType type)
        {
            if (y < 0 || y >= Chunk.H || x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return false;
            int cx = x / S, cz = z / S, lx = x - cx * S, lz = z - cz * S;
            var c = GetChunk(cx, cz);
            int idx = Chunk.Index(lx, y, lz);
            if (c.Blocks[idx] == (byte)type) return true;
            var before = (BlockType)c.Blocks[idx];
            c.Blocks[idx] = (byte)type;
            ushort oldPiece = HomeBlocks.IsHome(before) && !HomeBlocks.IsHome(type) ? Home.Set(x, y, z, 0) : (ushort)0;
            if (type == BlockType.Rocket) Rockets.Add(new Vector3Int(x, y, z));
            else if (before == BlockType.Rocket) Rockets.Remove(new Vector3Int(x, y, z));
            BlockSet?.Invoke(x, y, z, type);   // before the knock-on changes below, so friends get them in the same order
            if (Machines.Instance != null) Machines.Instance.OnBlockChanged(x, y, z, before, type);
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.OnBlockChanged(x, y, z, before, type); // wakes liquid next to it

            int key = Key(cx, cz);
            if (!edits.TryGetValue(key, out var own)) edits[key] = own = new Dictionary<int, byte>();
            own[idx] = (byte)type;
            // A drained pond must not leave stalks hanging in the air.
            if (before == BlockType.Water && type != BlockType.Water && y+1 < Chunk.H &&
                c.Blocks[idx+S*S] == (byte)BlockType.Reeds)
                SetBlock(x, y+1, z, BlockType.Air);

            // Mushrooms whose floor is dug away come loose.
            if (!BlockInfo.IsSolid(type) && y + 1 < Chunk.H && c.Blocks[idx + S * S] == (byte)BlockType.CaveMushroom)
            {
                SetBlock(x, y + 1, z, BlockType.Air);
                if (Net.IsAuthority) DroppedItems.Spawn(ItemStack.Of(ItemId.CaveMushroom), new Vector3(x + .5f, y + 1.3f, z + .5f));
            }

            if (type != BlockType.Air) { if (y > c.MaxY) c.MaxY = y; if (y < c.MinY) c.MinY = y; }
            else if (y - 1 < c.MinY) c.MinY = Mathf.Max(0, y - 1);
            if (type == BlockType.Air || !BlockInfo.IsOpaque(type) || BlockInfo.IsLiquid(type)) c.Open[y] = true; // the mesher skips closed slices

            Rebuild(c);
            if (lx == 0) TouchNeighbour(cx - 1, cz, y, type);
            if (lx == S - 1) TouchNeighbour(cx + 1, cz, y, type);
            if (lz == 0) TouchNeighbour(cx, cz - 1, y, type);
            if (lz == S - 1) TouchNeighbour(cx, cz + 1, y, type);
            Autonomia.Rockets.OnBlockChanged(this, new Vector3Int(x, y, z), before, type);
            RoofSpikes.OnBlockChanged(this, x, y, z, before, type);   // a spike comes off with the rock it hangs from
            // A door or bed goes as a whole.
            if (oldPiece != 0 && Home.OtherHalf(new Vector3Int(x, y, z), oldPiece) is Vector3Int other && Home.DefAt(other) == HomeBlocks.Def(oldPiece) &&
                Home.OtherHalf(other, Home.Get(other)) == new Vector3Int(x, y, z)) SetBlock(other.x, other.y, other.z, BlockType.Air);
            return true;
        }

        /// <summary>Puts down a building piece or piece of furniture, or changes the one that stands there (Home/HomeBlocks.cs explains the state).</summary>
        public bool SetHome(int x, int y, int z, ushort state)
        {
            if (y < 0 || y >= Chunk.H || x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return false;
            var type = HomeBlocks.TypeOf(state);
            if (type == BlockType.Air) return false;
            bool same = GetBlock(x, y, z) == type;
            if (Home.Set(x, y, z, state) == state && same) return true;
            if (!same) return SetBlock(x, y, z, type);
            BlockSet?.Invoke(x, y, z, type);
            MarkChanged(x, y, z);
            return true;
        }
        public bool SetHome(Vector3Int p, ushort state) => SetHome(p.x, p.y, p.z, state);

        /// <summary>The foot blocks of the rockets standing in loaded chunks (Rocket/RocketView.cs draws them).</summary>
        public readonly HashSet<Vector3Int> Rockets = new HashSet<Vector3Int>();

        /// <summary>Every placed block of this kind, loaded or not.</summary>
        public List<Vector3Int> EditedCells(BlockType type)
        {
            var list = new List<Vector3Int>();
            foreach (var chunk in edits)
                foreach (var kv in chunk.Value)
                    if (kv.Value == (byte)type) { int cx = chunk.Key / Side, cz = chunk.Key % Side; list.Add(new Vector3Int(cx * S + kv.Key % S, kv.Key / (S * S), cz * S + kv.Key / S % S)); }
            return list;
        }

        void TouchNeighbour(int cx, int cz, int y, BlockType type)
        {
            if (cx < 0 || cz < 0 || cx >= Side || cz >= Side) return;
            if (!chunks.TryGetValue(Key(cx, cz), out var n)) return;   // not loaded: it will see the edit when generated
            if (type == BlockType.Air && y - 1 < n.MinY) n.MinY = Mathf.Max(0, y - 1);
            Rebuild(n);
        }

        int batchDepth;
        readonly HashSet<Chunk> batchDirty = new HashSet<Chunk>();

        /// <summary>
        /// Changes many blocks at once (a falling tree): call SetBlock as often as needed between
        /// BeginBatch and EndBatch, and each touched chunk is rebuilt only once at the end.
        /// </summary>
        public void BeginBatch() => batchDepth++;

        public void EndBatch()
        {
            if (--batchDepth > 0) return;
            batchDepth = 0;
            var list = new List<Chunk>(batchDirty);
            batchDirty.Clear();
            foreach (var c in list) Rebuild(c);
        }

        void Rebuild(Chunk c)
        {
            if (batchDepth > 0) { batchDirty.Add(c); return; }
            if (!c.HasMesh) return;
            c.HasMesh = false;
            EnsureMesh(c.X, c.Z);
        }

        /// <summary>All edits as packed numbers, for saving. Pass them back to ImportEdits after Init.</summary>
        public long[] ExportEdits()
        {
            var list = new List<long>();
            foreach (var chunk in edits)
                foreach (var e in chunk.Value)
                    list.Add(((long)chunk.Key * (S * S * Chunk.H) + e.Key) * 256 + e.Value);
            return list.ToArray();
        }

        public void ImportEdits(long[] packed)
        {
            if (packed == null) return;
            long per = (long)S * S * Chunk.H;
            foreach (long p in packed)
            {
                byte block = (byte)(p % 256);
                long rest = p / 256;
                int key = (int)(rest / per), idx = (int)(rest % per);
                if (!edits.TryGetValue(key, out var d)) edits[key] = d = new Dictionary<int, byte>();
                d[idx] = block;
            }
            foreach (var kv in chunks) ApplyEdits(kv.Value, kv.Key);
        }

        /// <summary>Dry, grassy ground as close to the middle of the world as possible.</summary>
        public Vector3 SpawnPoint()
        {
            generator.FindSpawn(out int x, out int z);
            int y = generator.Height(x, z) + 1;
            return new Vector3(x + 0.5f, y + 0.01f + (HalfBlocks.IsHalf(GetBlock(x, y, z)) ? HalfBlocks.Height : 0f), z + 0.5f);
        }

        /// <summary>The seed's world generator, for code that needs to ask about terrain (heights, water).</summary>
        public WorldGenerator Generator => generator;

        /// <summary>For the speed check (ShapeShot.cs): the built chunks, and one's mesh made anew without showing it.</summary>
        internal IEnumerable<Chunk> Built { get { foreach (var c in chunks.Values) if (c.HasMesh && c.Object != null) yield return c; } }
        internal Mesh MeshOf(Chunk c) => ChunkMesher.Build(c, this, viewLo, viewHi);

        /// <summary>Builds (or rebuilds) the mesh for one chunk right now.</summary>
        public Chunk EnsureMesh(int cx, int cz)
        {
            var c = GetChunk(cx, cz);
            if (c.HasMesh) return c;

            var mesh = ChunkMesher.Build(c, this, viewLo, viewHi);
            if (c.Object == null)
            {
                c.Object = new GameObject($"Chunk {cx},{cz}");
                c.Object.transform.SetParent(transform, false);
                c.Object.transform.position = new Vector3(cx * S, 0, cz * S);
                c.Object.AddComponent<MeshFilter>();
                c.Object.AddComponent<MeshRenderer>();
            }
            var mf = c.Object.GetComponent<MeshFilter>();
            var oldMesh = mf.sharedMesh;
            mf.sharedMesh = mesh;
            if (oldMesh != null) Destroy(oldMesh);
            var mr = c.Object.GetComponent<MeshRenderer>();
            mr.sharedMaterials = materials;
            c.HasMesh = true;
            c.BarkOld = true;
            if (c.Bark != null) RaiseBark(c);   // the player is right here: a felled log takes its bark along at once
            return c;
        }

        // ---- raised bark (ChunkMesherShapes.cs) --------------------------------------------------------------
        // Only for the chunks round the player, one new chunk a frame: from further away nobody can see it, and a forest is full of logs.

        const int BarkChunks = 1;
        readonly List<Chunk> barked = new List<Chunk>();

        void RaiseBark(Chunk c)
        {
            c.BarkOld = false;
            var mesh = ChunkMesher.BuildBark(c.Logs);
            if (c.Bark == null)
            {
                c.Bark = new GameObject("Bark");
                c.Bark.transform.SetParent(c.Object.transform, false);
                c.Bark.AddComponent<MeshFilter>();
                var mr = c.Bark.AddComponent<MeshRenderer>();
                mr.sharedMaterial = materials[0];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                barked.Add(c);
            }
            var mf = c.Bark.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
            mf.sharedMesh = mesh;
        }

        static void DropBark(Chunk c)
        {
            if (c.Bark == null) return;
            var mesh = c.Bark.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) { if (mesh != null) Destroy(mesh); Destroy(c.Bark); }
            else { if (mesh != null) DestroyImmediate(mesh); DestroyImmediate(c.Bark); }
            c.Bark = null;
        }

        void ShowBark(int pcx, int pcz)
        {
            bool wanted = GameSettings.FancyLook;   // the plain look is for slower computers
            for (int i = barked.Count - 1; i >= 0; i--)
            {
                var c = barked[i];
                if (c.Bark != null && wanted && Mathf.Max(Mathf.Abs(c.X - pcx), Mathf.Abs(c.Z - pcz)) <= BarkChunks) continue;
                DropBark(c); c.BarkOld = true;
                barked.RemoveAt(i);
            }
            if (!wanted) return;
            for (int dz = -BarkChunks; dz <= BarkChunks; dz++)
                for (int dx = -BarkChunks; dx <= BarkChunks; dx++)
                {
                    if (pcx + dx < 0 || pcz + dz < 0 || pcx + dx >= Side || pcz + dz >= Side) continue;
                    if (!chunks.TryGetValue(Key(pcx + dx, pcz + dz), out var c) || !c.BarkOld || c.Object == null || c.Logs == null) continue;
                    RaiseBark(c);
                    return;
                }
        }

        /// <summary>The menu scenes (Menu/MenuScenes.cs): where the next one plays. Its land is built and kept while the viewer is still elsewhere.</summary>
        public static Vector3? Ahead;
        /// <summary>Chunks still missing there (counted once a frame), and how many more than usual are built in a frame.</summary>
        public static int AheadLeft { get; private set; }
        public static int Boost;
        bool aheadTurn;

        bool NearAhead(Chunk c, int reach) =>
            Ahead.HasValue && Mathf.Max(Mathf.Abs(c.X - Mathf.FloorToInt(Ahead.Value.x) / S), Mathf.Abs(c.Z - Mathf.FloorToInt(Ahead.Value.z) / S)) <= reach;

        void BuildAhead(int r)
        {
            AheadLeft = 0;
            if (!Ahead.HasValue) return;
            int ax = Mathf.FloorToInt(Ahead.Value.x) / S, az = Mathf.FloorToInt(Ahead.Value.z) / S, bestX = -1, bestZ = -1, bestD = int.MaxValue;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int d = dx * dx + dz * dz, cx = ax + dx, cz = az + dz;
                    if (d > r * r || cx < 0 || cz < 0 || cx >= Side || cz >= Side) continue;
                    if (chunks.TryGetValue(Key(cx, cz), out var c) && c.HasMesh) continue;
                    AheadLeft++;
                    if (d < bestD) { bestD = d; bestX = cx; bestZ = cz; }
                }
            aheadTurn = !aheadTurn;
            if (bestX >= 0 && aheadTurn) EnsureMesh(bestX, bestZ);   // every other frame: the scene on the screen must stay smooth
        }

        float mazeTime;

        void Update()
        {
            if (viewer == null || generator == null) return;

            int pcx = Mathf.Clamp(Mathf.FloorToInt(viewer.position.x) / S, 0, Side - 1);
            int pcz = Mathf.Clamp(Mathf.FloorToInt(viewer.position.z) / S, 0, Side - 1);
            int r = WorldSettings.RenderDistanceChunks;

            int step = Mathf.FloorToInt(viewer.position.y / ViewStep);
            if (step != viewStep)
            {
                viewStep = step;
                viewLo = step * ViewStep - ViewReach;
                viewHi = step * ViewStep + ViewStep + ViewReach;
                // Rebuild everything in view (the old meshes stay up until their replacement is ready).
                foreach (var ch in chunks.Values) ch.HasMesh = false;
            }

            // Mesh the nearest chunks that are still missing, a couple per frame so there are no hitches.
            for (int built = 0; built < MeshesPerFrame + Boost; built++)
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

            BuildAhead(r);
            // A bit costs about as much as making a chunk, so only a few a second: a region of 160 x 160 blocks needs some ten of them.
            if (Time.unscaledTime >= mazeTime) { mazeTime = Time.unscaledTime + 0.25f; Sites?.Dungeons.Mazes.Ahead(pcx, pcz, r + 4); }
            ShowBark(pcx, pcz);

            // Occasionally drop chunks that are well outside the view.
            if (--unloadCountdown <= 0)
            {
                unloadCountdown = 30;
                List<int> remove = null;
                foreach (var kv in chunks)
                {
                    var c = kv.Value;
                    if (Mathf.Max(Mathf.Abs(c.X - pcx), Mathf.Abs(c.Z - pcz)) <= r + 2 || NearAhead(c, r + 2)) continue;
                    // A totem, or a joined friend standing nearby, keeps the data (and so the machines) but not the mesh.
                    if (kept.Contains(kv.Key) || NearRemotePlayer(c.X, c.Z, RemoteRadius + 1)) { ReleaseObject(c); c.HasMesh = false; continue; }
                    ReleaseObject(c);
                    (remove ?? (remove = new List<int>())).Add(kv.Key);
                }
                if (remove != null)
                    foreach (var k in remove) { Sites?.Unload(k); chunks.Remove(k); }
            }
            if (RemoteViewers.Count > 0) LoadAroundRemotePlayers();
        }

        static void ReleaseObject(Chunk c)
        {
            if (c.Object == null) return;
            DropBark(c);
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
