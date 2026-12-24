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
            if (c.FarOn && c.FarLevel == level && c.FarVersion == c.Changes) return true;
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
                foreach (var (c, _) in job.Parts) if (c.FarOn) ReleaseObject(c);   // its near picture is no longer needed
            }
            if (job.Made != null) ChunkMesher.GiveBack(job.Made);
        }

        void ClearRegions()
        {
            foreach (var r in regions.Values) { if (r.Mesh != null) Dispose(r.Mesh); if (r.Object != null) Dispose(r.Object); }
            regions.Clear(); stale.Clear(); farMaking = 0;
        }

        /// <summary>For the speed test: the meshes of far land, and their corners.</summary>
        internal (int meshes, long corners) FarCount { get { int n = 0; long k = 0; foreach (var r in regions.Values) if (r.Mesh != null) { n++; k += r.Mesh.vertexCount; } return (n, k); } }
    }
}
