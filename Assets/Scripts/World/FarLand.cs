using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Land far away (GameSettings.DistantLand): a chunk there is only a small list of big cube sides, and the lists of 4 x 4 chunks together
    /// make one mesh. A long view has thousands of chunks, and the graphics driver is busy with every single mesh, however small.
    /// </summary>
    public sealed partial class VoxelWorld
    {
        const int RegionChunks = 4;
        const float Patience = 0.4f;   // a region waits this long for more of its chunks, so it is not made sixteen times over

        sealed class Region
        {
            public int X, Z;
            public GameObject Object;
            public Mesh Mesh;
            public bool Building, Stale;
            public float Since;
        }
        readonly Dictionary<int, Region> regions = new Dictionary<int, Region>();
        readonly List<Region> stale = new List<Region>();
        int farMaking;

        sealed class FarJob : ChunkWorkers.Job
        {
            public int Epoch, Version, Level;
            public Chunk Chunk;
            public Around World;
            public ChunkMesher.FarQuad[] Made;
            public override void Run(ChunkWorkers.Mind own) => Made = ChunkMesher.MakeFar(Chunk, World, Level);
        }

        sealed class RegionJob : ChunkWorkers.Job
        {
            public int Epoch;
            public Region Region;
            public readonly List<(Chunk c, ChunkMesher.FarQuad[] quads)> Parts = new List<(Chunk, ChunkMesher.FarQuad[])>(16);
            public ChunkMesher.Scratch Made;
            public override void Run(ChunkWorkers.Mind own)
            {
                Made = ChunkMesher.Rent();
                foreach (var (c, quads) in Parts) ChunkMesher.AddFar(Made, quads, (c.X - Region.X * RegionChunks) * S, (c.Z - Region.Z * RegionChunks) * S);
                ChunkMesher.Close(Made);
            }
        }

        bool ServeFar(Chunk c, int level)
        {
            if (c.FarOn && c.FarLevel == level && c.FarVersion == c.Changes)
            {
                // The player came near and turned round before the near picture was ready: away with what there is of it, for the far one is still up.
                // Is the region's mesh still to come, then AcceptRegion does it.
                if (!regions.TryGetValue(Key(c.X / RegionChunks, c.Z / RegionChunks), out var r) || !r.Stale && !r.Building) ReleaseObject(c);
                return true;
            }
            if (c.FarAsked == c.Changes && c.FarAskedLevel == level || farMaking >= workers.Count * 6) return false;
            var near = Neighbourhood(c.X, c.Z);
            if (near == null) return false;
            var job = new FarJob { Epoch = epoch, Chunk = c, Version = c.Changes, Level = level, World = new Around(near, c.X, c.Z) };
            c.FarAsked = c.Changes; c.FarAskedLevel = level;
            job.World.Hold(); farMaking++;
            workers.Mesh(job);
            return false;
        }

        void AcceptFar(FarJob job)
        {
            job.World.Release();
            if (job.Epoch != epoch) return;
            farMaking--;
            var c = job.Chunk;
            c.FarAsked = 0;
            if (!chunks.TryGetValue(Key(c.X, c.Z), out var now) || now != c) return;
            if (LevelAt(DistanceTo(c), ChunkMesher.Quarter) < ChunkMesher.Half) return;   // the player came near meanwhile
            c.Far = job.Made ?? System.Array.Empty<ChunkMesher.FarQuad>();
            c.FarLevel = job.Level; c.FarVersion = job.Version; c.FarOn = true;
            c.HasMesh = Complete(c);
            Stale(c);
        }

        /// <summary>The mesh of this chunk's region has to be made again.</summary>
        void Stale(Chunk c)
        {
            int x = c.X / RegionChunks, z = c.Z / RegionChunks, key = Key(x, z);
            if (!regions.TryGetValue(key, out var r)) regions[key] = r = new Region { X = x, Z = z };
            if (r.Stale) return;
            r.Stale = true; r.Since = Time.unscaledTime;
            stale.Add(r);
        }

        void BuildRegions()
        {
            for (int i = stale.Count - 1; i >= 0; i--)
            {
                var r = stale[i];
                if (r.Building) continue;
                var job = new RegionJob { Epoch = epoch, Region = r };
                bool whole = true;
                for (int z = 0; z < RegionChunks; z++)
                    for (int x = 0; x < RegionChunks; x++)
                    {
                        chunks.TryGetValue(Key(r.X * RegionChunks + x, r.Z * RegionChunks + z), out var c);
                        if (c != null && c.FarOn) job.Parts.Add((c, c.Far)); else if (c == null || !c.HasMesh) whole = false;
                    }
                if (!whole && Time.unscaledTime - r.Since < Patience) continue;
                stale.RemoveAt(i);
                r.Stale = false; r.Building = true;
                workers.Mesh(job);
            }
        }

        void AcceptRegion(RegionJob job)
        {
            var r = job.Region;
            if (job.Epoch == epoch)
            {
                r.Building = false;
                if (r.Mesh != null) Dispose(r.Mesh);
                r.Mesh = null;
                if (job.Made == null || job.Made.Verts.Count == 0)
                {
                    if (r.Object != null) Dispose(r.Object);
                    r.Object = null;
                    if (!r.Stale) regions.Remove(Key(r.X, r.Z));
                }
                else
                {
                    if (r.Object == null)
                    {
                        r.Object = new GameObject($"Far land {r.X},{r.Z}");
                        r.Object.transform.SetParent(transform, false);
                        r.Object.transform.position = new Vector3(r.X * RegionChunks * S, 0, r.Z * RegionChunks * S);
                        r.Object.AddComponent<MeshFilter>();
                        r.Object.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    r.Mesh = new Mesh { name = "Far land" };
                    ChunkMesher.Fill(r.Mesh, job.Made, true);
                    r.Object.GetComponent<MeshFilter>().sharedMesh = r.Mesh;
                    Dress(r.Object.GetComponent<MeshRenderer>(), r.Mesh);
                }
                foreach (var (c, _) in job.Parts) if (c.FarOn && LevelAt(DistanceTo(c), c.FarLevel) >= ChunkMesher.Half) ReleaseObject(c);   // its near picture is no longer needed (unless the player is on the way there)
            }
            if (job.Made != null) ChunkMesher.GiveBack(job.Made);
        }

        void ClearRegions()
        {
            foreach (var r in regions.Values) { if (r.Mesh != null) Dispose(r.Mesh); if (r.Object != null) Dispose(r.Object); }
            regions.Clear(); stale.Clear(); farMaking = 0;
        }

        /// <summary>For the speed test: nothing is being made and nothing waits to be made.</summary>
        internal bool Quiet => workers != null && meshing == 0 && farMaking == 0 && making.Count == 0 && stale.Count == 0 && urgent.Count == 0 && ready.Count == 0 && workers.Waiting == 0;

        /// <summary>For the speed test: compares what is on the screen with what the blocks say. Every section near by is made afresh and must have as many corners.</summary>
        internal string Faults(out int looked)
        {
            looked = 0;
            int missing = 0, wrong = 0, farWrong = 0, doubled = 0, stuck = 0; string first = null;
            foreach (var p in Circle(WorldSettings.RenderDistanceChunks))
            {
                int cx = middleX + p.x, cz = middleZ + p.y;
                if (cx < 0 || cz < 0 || cx >= Side || cz >= Side) continue;
                looked++;
                if (!chunks.TryGetValue(Key(cx, cz), out var c)) { missing++; first ??= $"no chunk {cx},{cz}"; continue; }
                int distance = DistanceTo(c), see = LevelAt(distance, c.FarOn ? c.FarLevel : ChunkMesher.NoDetails);
                if (!c.HasMesh) { stuck++; first ??= Waits(c, distance, see); }   // nothing is being made, and yet it waits
                if (see >= ChunkMesher.Half)
                {
                    bool good = c.FarOn && c.FarLevel == see && c.FarVersion == c.Changes && (c.Far.Length == 0 || regions.TryGetValue(Key(cx / RegionChunks, cz / RegionChunks), out var r) && r.Mesh != null);
                    if (!good) { farWrong++; first ??= $"far chunk {cx},{cz}"; }
                    if (c.Object != null) { doubled++; first ??= $"near and far at once {cx},{cz}"; }
                    continue;
                }
                if (c.FarOn) { doubled++; first ??= $"far and near at once {cx},{cz}"; }
                if (distance > 5 && (cx * 7 + cz * 3) % 5 != 0) continue;   // all near by, one in five further off
                for (int i = 0; i <= c.MaxY / Chunk.SectionHeight; i++)
                {
                    if (!Wanted(c, i, distance)) continue;
                    var s = c.Sections[i];
                    var made = ChunkMesher.Make(c, this, i * Chunk.SectionHeight, (i + 1) * Chunk.SectionHeight, s != null && s.Level != ChunkMesher.Full);
                    int should = made == null ? 0 : made.Verts.Count, have = s?.Mesh == null ? 0 : s.Mesh.vertexCount;
                    if (made != null) ChunkMesher.GiveBack(made);
                    if (should != have) { wrong++; first ??= $"section {i} of {cx},{cz}: {have} corners, not {should}"; }
                }
            }
            return missing + wrong + farWrong + doubled + stuck == 0 ? null : $"{missing} chunks missing, {wrong} sections wrong, {farWrong} far chunks wrong, {doubled} doubled, {stuck} stuck; first: {first}";
        }

        string Waits(Chunk c, int distance, int see)
        {
            string say = $"stuck {c.X},{c.Z} at {distance}, level {see}, far {c.FarOn} {c.FarLevel} {c.FarVersion}/{c.Changes} asked {c.FarAsked}";
            for (int i = 0; see < ChunkMesher.Half && i <= c.MaxY / Chunk.SectionHeight; i++)
            {
                var s = c.Sections[i];
                int level = s == null ? 0 : Mathf.Min(LevelAt(distance, s.Level), ChunkMesher.NoDetails);
                if (Wanted(c, i, distance) && (s == null || s.Has != s.Want || s.Level != level)) say += s == null ? $"; section {i}: none" : $"; section {i}: has {s.Has}/{s.Want} at level {s.Level}, wants {level}, asked {s.Asked} at {s.AskedLevel}";
            }
            return say;
        }

        /// <summary>For the speed test: the meshes of far land, and their corners.</summary>
        internal (int meshes, long corners) FarCount { get { int n = 0; long k = 0; foreach (var r in regions.Values) if (r.Mesh != null) { n++; k += r.Mesh.vertexCount; } return (n, k); } }
    }
}
