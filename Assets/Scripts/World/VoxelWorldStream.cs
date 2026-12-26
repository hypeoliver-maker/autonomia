using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Brings land and chunk meshes in and out round the player. The work itself is done by ChunkWorkers; here it is decided what is needed
    /// next (nearest first), and what is ready is put into the world, for at most GameSettings.BuildTime milliseconds a frame.
    /// A chunk is drawn in sections of 32 blocks high: those with ground surface from any distance, caves only near the player's height.
    /// </summary>
    public sealed partial class VoxelWorld
    {
        /// <summary>Caves are drawn this many blocks above and below the player.</summary>
        const int CaveReach = 48;
        /// <summary>Beyond the chunks that are drawn in full detail and simulated, the blocks are kept packed (Chunk.Pack).</summary>
        const int PackAfter = 4;

        ChunkWorkers workers;
        /// <summary>Land and meshes still waiting for a worker (shown on the Optimization page).</summary>
        public int WaitingJobs => workers == null ? 0 : workers.Waiting;
        int epoch;   // goes up with every world: results for an older one are thrown away
        readonly HashSet<int> making = new HashSet<int>();
        int meshing;
        readonly List<Chunk> urgent = new List<Chunk>();

        // ---- the work ----

        sealed class LandJob : ChunkWorkers.Job
        {
            public int Epoch, X, Z;
            public Chunk Made;
            public override void Run(ChunkWorkers.Mind own) { var c = new Chunk(X, Z); own.Generator.Fill(c); Made = c; }
        }

        sealed class MeshJob : ChunkWorkers.Job
        {
            public int Epoch;
            public Chunk Chunk;
            public Around World;
            public int Level;
            public readonly List<Chunk.Section> Targets = new List<Chunk.Section>(4);   // thrown away meanwhile? Then so is the result
            public readonly List<int> Sections = new List<int>(4), Versions = new List<int>(4);
            public readonly List<ChunkMesher.Scratch> Made = new List<ChunkMesher.Scratch>(4);
            public override void Run(ChunkWorkers.Mind own)
            {
                foreach (int s in Sections) Made.Add(ChunkMesher.Make(Chunk, World, s * Chunk.SectionHeight, (s + 1) * Chunk.SectionHeight, Level != ChunkMesher.Full));
            }
        }

        /// <summary>Where the goblin maze of a region lies. A chunk can only be finished when that is known, and it takes making several chunks.</summary>
        sealed class MazeJob : ChunkWorkers.Job
        {
            public int Epoch, X, Z;
            public bool Deep;
            public MazeDungeons.Plan Made;
            public override void Run(ChunkWorkers.Mind own) => own.Mazes.TryPlan(X, Z, Deep, () => own.Ending, out Made);
        }

        /// <summary>The same for the goblin fortress and the dwarf kingdom, which take a big square of chunks each (Kingdom/BigSites.cs).</summary>
        sealed class BigJob : ChunkWorkers.Job
        {
            public int Epoch, X, Z;
            public BigKind Kind;
            public BigSites.Plan Made;
            public override void Run(ChunkWorkers.Mind own) => Made = own.Big.PlanFor(Kind, X, Z);
        }

        readonly HashSet<(BigKind, int, int)> planningBig = new HashSet<(BigKind, int, int)>();

        bool BigKnown(int cx, int cz)
        {
            var big = Sites?.Dungeons.Big;
            if (big == null || !Sites.Dungeons.Layout.Kingdoms(cx, cz)) return true;
            bool all = true;
            for (var kind = BigKind.Fortress; kind <= BigKind.Kingdom; kind++)
            {
                int x = cx / BigSites.Region(kind), z = cz / BigSites.Region(kind);
                if (big.Knows(kind, x, z)) continue;
                all = false;
                if (planningBig.Add((kind, x, z))) workers.Land(new BigJob { Epoch = epoch, Kind = kind, X = x, Z = z });
            }
            return all;
        }

        /// <summary>Everything a chunk needs to be finished that takes more than the chunk itself. Asks for all of it at once.</summary>
        bool SitesKnown(int cx, int cz) { bool mazes = MazesKnown(cx, cz); return BigKnown(cx, cz) && mazes; }

        readonly HashSet<(int, int, bool)> planning = new HashSet<(int, int, bool)>();
        readonly List<LandJob> unplanned = new List<LandJob>();

        /// <summary>True when the mazes of this chunk's region are known; otherwise a worker goes and finds out.</summary>
        bool MazesKnown(int cx, int cz)
        {
            var mazes = Sites?.Dungeons.Mazes;
            if (mazes == null || !Sites.Dungeons.Layout.Mazes(cx, cz)) return true;
            int x = MazeDungeons.RegionOf(cx), z = MazeDungeons.RegionOf(cz);
            bool all = true;
            for (int k = 0; k < 2; k++)
            {
                if (mazes.Knows(x, z, k == 1)) continue;
                all = false;
                if (planning.Add((x, z, k == 1))) workers.Land(new MazeJob { Epoch = epoch, X = x, Z = z, Deep = k == 1 });
            }
            return all;
        }

        void StartWorkers(SaveData save)
        {
            StopWorkers();
            if (Application.isPlaying) workers = new ChunkWorkers(ChunkWorkers.Wanted, Seed, save);
        }

        void StopWorkers(bool wait = false)
        {
            workers?.Stop(); workers = null;
            if (wait) ChunkWorkers.WaitForStopped();
            epoch++; meshing = 0; ClearRegions(); making.Clear(); planning.Clear(); planningBig.Clear(); unplanned.Clear(); urgent.Clear(); scan = 0; aheadScan = 0;
        }

        void OnDestroy() => StopWorkers(true);
        void OnApplicationQuit() => StopWorkers(true);

        // ---- what is to be drawn ----

        int caveLow = 0, caveHigh = -1;   // sections with caves to draw
        int middleX, middleZ;             // the player's chunk

        bool Wanted(Chunk c, int section, int distance)
        {
            if (section * Chunk.SectionHeight > c.MaxY) return false;
            return section >= c.SurfaceLow || section >= caveLow && section <= caveHigh && distance <= GameSettings.CaveChunks;
        }

        int DistanceTo(Chunk c)
        {
            int d = Mathf.Max(Mathf.Abs(c.X - middleX), Mathf.Abs(c.Z - middleZ));
            if (Ahead.HasValue) d = Mathf.Min(d, Mathf.Max(Mathf.Abs(c.X - Mathf.FloorToInt(Ahead.Value.x) / S), Mathf.Abs(c.Z - Mathf.FloorToInt(Ahead.Value.z) / S)));
            return d;
        }

        /// <summary>How detailed a chunk is drawn this far away (ChunkMesher.Full to Quarter). One chunk of give, so walking to and fro does not redraw the same chunks.</summary>
        static int LevelAt(int distance, int now)
        {
            int far = GameSettings.DistantLand;
            if (far > 0 && distance > far * 2 + (now >= ChunkMesher.Quarter ? 0 : 1)) return ChunkMesher.Quarter;
            if (far > 0 && distance > far + (now >= ChunkMesher.Half ? 0 : 1)) return ChunkMesher.Half;
            return distance > GameSettings.DetailChunks + (now >= ChunkMesher.NoDetails ? 0 : 1) ? ChunkMesher.NoDetails : ChunkMesher.Full;
        }

        /// <summary>Queues what this chunk still lacks. True when nothing is missing any more.</summary>
        bool Serve(int cx, int cz)
        {
            if (!chunks.TryGetValue(Key(cx, cz), out var c)) { AskLand(cx, cz); return false; }
            int distance = DistanceTo(c);
            int see = LevelAt(distance, c.FarOn ? c.FarLevel : ChunkMesher.NoDetails);
            if (see >= ChunkMesher.Half) return c.HasMesh = ServeFar(c, see);
            MeshJob job = null;
            bool all = true;
            for (int i = c.MaxY / Chunk.SectionHeight; i >= 0; i--)
            {
                if (!Wanted(c, i, distance)) continue;
                var s = c.SectionAt(i);
                int level = Mathf.Min(LevelAt(distance, s.Level), ChunkMesher.NoDetails);
                if (s.Has == s.Want && s.Level == level) continue;
                all = false;
                if (s.Asked == s.Want && s.AskedLevel == level) continue;   // being made
                if (job == null)
                {
                    if (meshing >= workers.Count * 4) return false;
                    var near = Neighbourhood(cx, cz);
                    if (near == null) return false;
                    job = new MeshJob { Epoch = epoch, Chunk = c, Level = level, World = new Around(near, cx, cz) };
                }
                if (job.Level != level) continue;   // the next look takes it
                s.Asked = s.Want; s.AskedLevel = level;
                job.Sections.Add(i); job.Versions.Add(s.Want); job.Targets.Add(s);
            }
            if (job != null) { job.World.Hold(); meshing++; workers.Mesh(job); }
            if (all && c.FarOn) { c.FarOn = false; c.Far = null; Stale(c); }   // the near picture is up
            c.HasMesh = all;
            return all;
        }

        readonly Chunk[] nine = new Chunk[9];

        /// <summary>The chunk and the eight round it (null outside the world), or null while one is still to be made.</summary>
        Chunk[] Neighbourhood(int cx, int cz)
        {
            bool all = true;
            for (int i = 0; i < 9; i++)
            {
                int x = cx + i % 3 - 1, z = cz + i / 3 - 1;
                nine[i] = null;
                if (x < 0 || z < 0 || x >= Side || z >= Side || chunks.TryGetValue(Key(x, z), out nine[i])) continue;
                AskLand(x, z); all = false;
            }
            return all ? (Chunk[])nine.Clone() : null;
        }

        bool LandFull => making.Count - unplanned.Count >= workers.Count * 3 || making.Count >= 200;

        void AskLand(int cx, int cz)
        {
            int key = Key(cx, cz);
            if (LandFull || !making.Add(key)) return;
            SitesKnown(cx, cz);   // asked for at the same time, so the land does not have to wait for it later
            workers.Land(new LandJob { Epoch = epoch, X = cx, Z = cz });
        }

        // ---- what is ready ----

        readonly Stopwatch clock = new Stopwatch();
        readonly Queue<ChunkWorkers.Job> ready = new Queue<ChunkWorkers.Job>();

        void PutIn(double milliseconds)
        {
            clock.Restart();
            while (workers.Take(out var got)) ready.Enqueue(got);
            while (ready.Count > 0)
            {
                Accept(ready.Dequeue());
                if (clock.Elapsed.TotalMilliseconds >= milliseconds) return;
            }
        }

        void Accept(ChunkWorkers.Job job)
        {
            if (job.Failed != null) UnityEngine.Debug.LogException(job.Failed);
            if (job is LandJob land)
            {
                if (land.Epoch != epoch) return;
                int key = Key(land.X, land.Z);
                if (chunks.ContainsKey(key)) { making.Remove(key); land.Made?.Forget(); return; }   // somebody could not wait and made it on the spot
                if (land.Made != null && !SitesKnown(land.X, land.Z)) { unplanned.Add(land); return; }
                making.Remove(key);
                if (land.Made == null) GetChunk(land.X, land.Z); else Settle(land.Made, key);
            }
            else if (job is MazeJob maze)
            {
                if (maze.Epoch != epoch) return;
                planning.Remove((maze.X, maze.Z, maze.Deep));
                if (maze.Failed == null && !Sites.Dungeons.Mazes.Knows(maze.X, maze.Z, maze.Deep)) Sites.Dungeons.Mazes.Learn(maze.X, maze.Z, maze.Deep, maze.Made);
                else if (maze.Failed != null) Sites.Dungeons.Mazes.PlanFor(maze.X, maze.Z, maze.Deep);
                Replan();
            }
            else if (job is BigJob site)
            {
                if (site.Epoch != epoch) return;
                planningBig.Remove((site.Kind, site.X, site.Z));
                if (site.Failed != null) Sites.Dungeons.Big.PlanFor(site.Kind, site.X, site.Z);
                else if (!Sites.Dungeons.Big.Knows(site.Kind, site.X, site.Z)) Sites.Dungeons.Big.Learn(site.Kind, site.X, site.Z, site.Made);
                Replan();
            }
            else if (job is FarJob far) AcceptFar(far);
            else if (job is RegionJob region) AcceptRegion(region);
            else if (job is MeshJob mesh)
            {
                mesh.World.Release();
                if (mesh.Epoch != epoch) { foreach (var m in mesh.Made) if (m != null) ChunkMesher.GiveBack(m); return; }
                meshing--;
                var c = mesh.Chunk;
                bool here = chunks.TryGetValue(Key(c.X, c.Z), out var now) && now == c;
                for (int i = 0; i < mesh.Sections.Count; i++)
                {
                    var made = i < mesh.Made.Count ? mesh.Made[i] : null;
                    var s = mesh.Targets[i];
                    if (here && c.Sections[mesh.Sections[i]] != s) { }
                    else if (here && s.Has == mesh.Versions[i] && s.Asked == s.Has && s.Level == s.AskedLevel) { }   // ordered at another level since, and that one was ready first
                    else if (here && mesh.Failed == null) Show(c, mesh.Sections[i], made, mesh.Versions[i], mesh.Level);
                    else if (here && mesh.Versions[i] >= s.Has) { s.Has = mesh.Versions[i]; s.Level = mesh.Level; }   // reported above; do not try for ever
                    if (made != null) ChunkMesher.GiveBack(made);
                }
                if (here && !c.HasMesh) Serve(c.X, c.Z);
            }
        }

        // Land that waited for a plan and has it now.
        void Replan()
        {
            for (int i = unplanned.Count - 1; i >= 0; i--)
                if (SitesKnown(unplanned[i].X, unplanned[i].Z)) { ready.Enqueue(unplanned[i]); unplanned.RemoveAt(i); }
        }

        /// <summary>Puts one section on the screen. An older picture than the one that is up is not used.</summary>
        void Show(Chunk c, int index, ChunkMesher.Scratch made, int version, int level)
        {
            var s = c.SectionAt(index);
            if (version < s.Has) return;
            s.Has = version; s.Level = level;
            var had = s.Logs;
            s.Logs = made != null && made.Logs.Count > 0 && level == ChunkMesher.Full ? made.Logs.ToArray() : null;
            if (had != null || s.Logs != null) c.BarkOld = true;
            if (made == null) { Hide(s); return; }
            if (c.Object == null)
            {
                c.Object = new GameObject($"Chunk {c.X},{c.Z}");
                c.Object.transform.SetParent(transform, false);
                c.Object.transform.position = new Vector3(c.X * S, 0, c.Z * S);
            }
            if (s.Object == null)
            {
                s.Object = new GameObject("Section " + index);
                s.Object.transform.SetParent(c.Object.transform, false);
                s.Object.AddComponent<MeshFilter>();
                s.Object.AddComponent<MeshRenderer>();
            }
            // A new mesh every time: the old one may still be on its way to the screen, and one without a copy in memory cannot be changed.
            var old = s.Mesh;
            s.Mesh = new Mesh { name = "Section" };
            ChunkMesher.Fill(s.Mesh, made, !KeepReadable && Application.isPlaying);
            s.Object.GetComponent<MeshFilter>().sharedMesh = s.Mesh;
            Dress(s.Object.GetComponent<MeshRenderer>(), s.Mesh);
            if (old != null) Dispose(old);
        }

        void Dress(Renderer r, Mesh m) { if (m.subMeshCount == 2) r.sharedMaterials = materials; else r.sharedMaterials = solidOnly ??= new[] { material }; }
        Material[] solidOnly;

        /// <summary>For tests that look at the corners of a mesh.</summary>
        public static bool KeepReadable;

        static void Dispose(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        static void Hide(Chunk.Section s)
        {
            if (s.Object != null) Dispose(s.Object);
            if (s.Mesh != null) Dispose(s.Mesh);
            s.Object = null; s.Mesh = null;
        }

        static void HideAll(Chunk c)
        {
            for (int i = 0; i < c.Sections.Length; i++) if (c.Sections[i] != null) { Hide(c.Sections[i]); c.Sections[i] = null; }
        }

        // ---- changed blocks ----

        /// <summary>
        /// The block at height y changed. now: its section is drawn again on the spot, so a mined block is gone at once; what it can
        /// change further off (the shade under leaves, a spike hanging down) follows a moment later.
        /// </summary>
        void Redraw(Chunk c, int y, bool now)
        {
            c.Changes++;
            if (batchDepth > 0) { if (!batchDirty.TryGetValue(c, out var list)) batchDirty[c] = list = new HashSet<int>(); list.Add(y / Chunk.SectionHeight); foreach (int far in new[] { y - 12, y - 1, y + 1, y + RoofSpikes.Longest }) list.Add(Mathf.Clamp(far, 0, Chunk.H - 1) / Chunk.SectionHeight); return; }
            int own = y / Chunk.SectionHeight;
            int low = Mathf.Max(0, y - 12) / Chunk.SectionHeight, high = Mathf.Min(Chunk.H - 1, y + RoofSpikes.Longest) / Chunk.SectionHeight;
            for (int i = low; i <= high; i++)
            {
                bool touches = i == own || i == Mathf.Max(0, y - 1) / Chunk.SectionHeight || i == Mathf.Min(Chunk.H - 1, y + 1) / Chunk.SectionHeight;
                c.SectionAt(i).Want++;
                if (now && touches) DrawNow(c, i);
            }
            Later(c);
        }

        void Later(Chunk c)
        {
            if (c.HasMesh) { c.HasMesh = false; urgent.Add(c); }
            if (workers == null && c.Object != null) EnsureMesh(c.X, c.Z);
        }

        readonly Stopwatch drawClock = new Stopwatch();
        double drawMake, drawShow; int drawn;
        /// <summary>For the speed test.</summary>
        internal string[] DrawTimes() => new[] { drawn + " sections", (drawMake / System.Math.Max(1, drawn)).ToString("0.00") + " ms making", (drawShow / System.Math.Max(1, drawn)).ToString("0.00") + " ms showing" };

        void DrawNow(Chunk c, int section)
        {
            if (c.FarOn || c.Object == null && !c.HasMesh || !Wanted(c, section, DistanceTo(c))) return;
            var s = c.SectionAt(section);
            int level = Mathf.Min(LevelAt(DistanceTo(c), s.Level), ChunkMesher.NoDetails);
            drawClock.Restart();
            var made = ChunkMesher.Make(c, this, section * Chunk.SectionHeight, (section + 1) * Chunk.SectionHeight, level != ChunkMesher.Full);
            s.Asked = s.Want; s.AskedLevel = level;
            drawMake += drawClock.Elapsed.TotalMilliseconds; drawClock.Restart();
            Show(c, section, made, s.Want, level);
            drawShow += drawClock.Elapsed.TotalMilliseconds; drawn++;
            if (made != null) ChunkMesher.GiveBack(made);
        }

        /// <summary>Draws one chunk completely right now (tests, and places where nobody may see it missing).</summary>
        public Chunk EnsureMesh(int cx, int cz)
        {
            var c = GetChunk(cx, cz);
            if (c.HasMesh) return c;
            int distance = viewer == null ? 0 : DistanceTo(c);
            for (int i = 0; i <= c.MaxY / Chunk.SectionHeight; i++)
            {
                if (!Wanted(c, i, distance)) continue;
                var s = c.SectionAt(i);
                if (s.Has == s.Want) continue;
                var made = ChunkMesher.Make(c, this, i * Chunk.SectionHeight, (i + 1) * Chunk.SectionHeight, Mathf.Min(LevelAt(distance, s.Level), ChunkMesher.NoDetails) != ChunkMesher.Full);
                Show(c, i, made, s.Want, Mathf.Min(LevelAt(distance, s.Level), ChunkMesher.NoDetails));
                if (made != null) ChunkMesher.GiveBack(made);
            }
            c.HasMesh = true;
            return c;
        }

        // ---- every frame ----

        static readonly List<Vector2Int> order = new List<Vector2Int>();
        static int orderFor = -1;

        /// <summary>The chunks of a circle, nearest first.</summary>
        static List<Vector2Int> Circle(int r)
        {
            if (orderFor == r) return order;
            orderFor = r; order.Clear();
            for (int z = -r; z <= r; z++) for (int x = -r; x <= r; x++) if (x * x + z * z <= r * r) order.Add(new Vector2Int(x, z));
            order.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            return order;
        }

        int scan, aheadScan, lookVersion, lastRadius;

        /// <summary>Goes on from the first chunk of the circle that is not finished. Returns true when the whole circle is.</summary>
        bool Look(int mx, int mz, int r, ref int from)
        {
            var list = Circle(r);
            bool gapless = true;
            for (int i = from, looks = 0; i < list.Count && looks < 500; i++, looks++)
            {
                int cx = mx + list[i].x, cz = mz + list[i].y;
                bool finished = cx < 0 || cz < 0 || cx >= Side || cz >= Side || chunks.TryGetValue(Key(cx, cz), out var c) && c.HasMesh || Serve(cx, cz);
                if (finished) { if (gapless) from = i + 1; continue; }
                gapless = false;
                if (LandFull && meshing >= workers.Count * 4) break;
            }
            return from >= list.Count;
        }

        void Stream(int pcx, int pcz, int r)
        {
            int height = Mathf.FloorToInt(viewer.position.y);
            int low = Mathf.Clamp(height - CaveReach, 0, Chunk.H - 1) / Chunk.SectionHeight, high = Mathf.Clamp(height + CaveReach, 0, Chunk.H - 1) / Chunk.SectionHeight;
            if (pcx != middleX || pcz != middleZ || low != caveLow || high != caveHigh || r != lastRadius || lookVersion != GameSettings.VideoVersion)
            {
                middleX = pcx; middleZ = pcz; caveLow = low; caveHigh = high; lastRadius = r; lookVersion = GameSettings.VideoVersion;
                foreach (var c in chunks.Values) if (c.HasMesh) c.HasMesh = Complete(c);
                scan = aheadScan = 0;
            }
            PutIn(GameSettings.BuildTime + Boost * 4);
            for (int i = urgent.Count - 1; i >= 0; i--)
            {
                var c = urgent[i];
                if (!chunks.TryGetValue(Key(c.X, c.Z), out var now) || now != c || c.HasMesh) { urgent.RemoveAt(i); continue; }
                int dx = c.X - pcx, dz = c.Z - pcz;
                if (dx * dx + dz * dz > r * r && !NearAhead(c, r) || Serve(c.X, c.Z)) urgent.RemoveAt(i);
            }
            BuildRegions();
            Look(pcx, pcz, r, ref scan);
            AheadLeft = 0;
            if (Ahead.HasValue)
            {
                Look(Mathf.FloorToInt(Ahead.Value.x) / S, Mathf.FloorToInt(Ahead.Value.z) / S, r, ref aheadScan);
                AheadLeft = Circle(r).Count - aheadScan;
            }
        }

        bool Complete(Chunk c)
        {
            int distance = DistanceTo(c);
            int see = LevelAt(distance, c.FarOn ? c.FarLevel : ChunkMesher.NoDetails);
            if (see >= ChunkMesher.Half) return c.FarOn && c.FarLevel == see && c.FarVersion == c.Changes;
            if (c.FarOn) return false;
            for (int i = c.MaxY / Chunk.SectionHeight; i >= 0; i--)
            {
                if (!Wanted(c, i, distance)) continue;
                var s = c.Sections[i];
                if (s == null || s.Has != s.Want || s.Level != Mathf.Min(LevelAt(distance, s.Level), ChunkMesher.NoDetails)) return false;
            }
            return true;
        }

        readonly List<int> sweep = new List<int>();

        /// <summary>A part of all chunks every frame: drops what is far off, hides caves out of reach and packs what is only looked at.</summary>
        void Tidy(int pcx, int pcz, int r)
        {
            if (sweep.Count == 0) sweep.AddRange(chunks.Keys);
            int packs = 0, drops = 0;
            for (int n = Mathf.Max(20, chunks.Count / 60); n > 0 && sweep.Count > 0 && drops < 12 && packs < 10; n--)
            {
                int key = sweep[sweep.Count - 1];
                sweep.RemoveAt(sweep.Count - 1);
                if (!chunks.TryGetValue(key, out var c)) continue;
                int away = Mathf.Max(Mathf.Abs(c.X - pcx), Mathf.Abs(c.Z - pcz));
                // A totem, or a joined friend standing nearby, keeps the data (and so the machines) but not the mesh.
                bool runs = kept.Contains(key) || NearRemotePlayer(c.X, c.Z, RemoteRadius + 1);
                if (away > r + 2 && !NearAhead(c, r + 2))
                {
                    if (c.Object != null || c.FarOn) drops++;
                    ReleaseObject(c); c.HasMesh = false;
                    if (c.FarOn) { c.FarOn = false; c.Far = null; Stale(c); }
                    if (runs || c.Readers > 0) continue;
                    Sites?.Unload(key); chunks.Remove(key); c.Forget();
                    continue;
                }
                int distance = DistanceTo(c);
                for (int i = 0; i < c.Sections.Length; i++)
                {
                    var s = c.Sections[i];
                    if (s?.Object == null || Wanted(c, i, distance)) continue;
                    if (i * Chunk.SectionHeight <= c.MaxY && (i + 1 >= caveLow && i <= caveHigh + 1) && distance <= GameSettings.CaveChunks + 1) continue;   // may be back in a moment
                    Hide(s); c.Sections[i] = null; drops++;
                }
                if (!c.Packed && c.HasMesh && !runs && distance > Mathf.Max(SimChunks + 2, GameSettings.DetailChunks + 1) + PackAfter) { c.Pack(); if (c.Packed) packs++; }
            }
        }

        /// <summary>Machines, plants and liquids run this many chunks round a player, however far the view goes.</summary>
        static int SimChunks => Mathf.Min(GameSettings.SimulationChunks, WorldSettings.RenderDistanceChunks);
    }
}
