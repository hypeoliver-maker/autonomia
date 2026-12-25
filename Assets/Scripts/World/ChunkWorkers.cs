using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The threads that make land and chunk meshes while the game goes on. The main thread only hands out work and puts the results in
    /// (VoxelWorld.Stream), so walking, falling and digging never wait for them.
    /// Rules for the code that runs here: no Unity objects, no VoxelWorld.Instance, and scratch data per thread ([ThreadStatic]).
    /// Every worker has a WorldGenerator of its own, because a generator remembers what it worked out (ponds, caves, lakes).
    /// </summary>
    public sealed class ChunkWorkers
    {
        /// <summary>What one thread knows of the world, for itself alone.</summary>
        public sealed class Mind { public WorldGenerator Generator; public MazeDungeons Mazes; public BigSites Big; public ChunkWorkers Crew; public bool Ending => Crew.stop; }

        /// <summary>One piece of work. What it gets to work with belongs to the thread it runs on.</summary>
        public abstract class Job
        {
            public Exception Failed;
            public abstract void Run(Mind own);
        }

        readonly ConcurrentQueue<Job> meshes = new ConcurrentQueue<Job>(), land = new ConcurrentQueue<Job>();
        readonly ConcurrentQueue<Job> done = new ConcurrentQueue<Job>();
        readonly SemaphoreSlim waiting = new SemaphoreSlim(0);
        readonly Thread[] threads;
        volatile bool stop;
        public int Count { get; }

        /// <summary>As many as this computer can spare: two threads stay free for the game itself and the graphics card's driver.</summary>
        public static int Fitting => Mathf.Clamp(SystemInfo.processorCount - 2, 1, 8);
        /// <summary>As many as the next world gets: the player's own number, else what fits.</summary>
        public static int Wanted => GameSettings.Workers > 0 ? GameSettings.Workers : Fitting;
        /// <summary>Pieces of work nobody has begun yet.</summary>
        public int Waiting => meshes.Count + land.Count;

        public ChunkWorkers(int count, int seed, SaveData save)
        {
            Count = Mathf.Clamp(count, 1, 16);
            _ = OreSettings.Current; _ = MachineShapes.Shaped(BlockType.Stone);   // loaded on the main thread, only read by the workers
            // The save is read while the main thread waits here, so nothing can change it meanwhile.
            threads = new Thread[Count];
            var minds = new Mind[Count];
            System.Threading.Tasks.Parallel.For(0, Count, i =>
            {
                var g = new WorldGenerator(seed, save);
                minds[i] = new Mind { Crew = this, Generator = g, Mazes = save == null ? null : MazeDungeons.Apart(save, g), Big = save == null ? null : BigSites.Apart(save, g) };
            });
            for (int i = 0; i < Count; i++)
            {
                var own = minds[i];
                threads[i] = new Thread(() => Work(own)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Chunk worker " + i };
                threads[i].Start();
            }
        }

        public void Mesh(Job job) { meshes.Enqueue(job); waiting.Release(); }
        public void Land(Job job) { land.Enqueue(job); waiting.Release(); }
        public bool Take(out Job job) => done.TryDequeue(out job);

        // Threads told to stop that may still be at their last piece: leaving a world does not wait for them.
        static readonly System.Collections.Generic.List<Thread> leaving = new System.Collections.Generic.List<Thread>();

        /// <summary>The threads end after the piece they are at; what is still waiting is forgotten. Nobody waits for them here.</summary>
        public void Stop()
        {
            stop = true; waiting.Release(Count);
            lock (leaving) { leaving.RemoveAll(t => !t.IsAlive); leaving.AddRange(threads); }
        }

        /// <summary>
        /// Waits for every thread that was told to stop: the last world's and any left just before it. For when the game closes: a
        /// thread still at work then takes the whole program down with it.
        /// </summary>
        public static void WaitForStopped()
        {
            var end = DateTime.UtcNow.AddSeconds(5);
            lock (leaving)
            {
                foreach (var t in leaving) { var left = end - DateTime.UtcNow; t.Join(left > TimeSpan.Zero ? left : TimeSpan.Zero); }
                leaving.RemoveAll(t => !t.IsAlive);
            }
        }

        void Work(Mind own)
        {
            while (true)
            {
                waiting.Wait();
                if (stop) return;
                if (!meshes.TryDequeue(out var job) && !land.TryDequeue(out job)) continue;   // what can be shown comes before new land
                try { job.Run(own); }
                catch (Exception e) { job.Failed = e; }
                done.Enqueue(job);
            }
        }
    }

    /// <summary>
    /// What the mesher sees of the world: a chunk and the eight round it. Made on the main thread, read on any. On the main thread a
    /// VoxelWorld itself can stand in for it.
    /// </summary>
    public sealed class Around
    {
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        readonly VoxelWorld live;
        readonly int cx, cz;
        readonly Chunk[] near;
        readonly byte[][] blocks;

        Around(VoxelWorld live) { this.live = live; }
        public static implicit operator Around(VoxelWorld world) => new Around(world);

        /// <summary>near: the 3 x 3 chunks, row by row; null outside the world.</summary>
        public Around(Chunk[] near, int cx, int cz)
        {
            this.near = near; this.cx = cx; this.cz = cz;
            blocks = new byte[9][];
            for (int i = 0; i < 9; i++) blocks[i] = near[i]?.Blocks;
        }

        public Chunk GetChunk(int x, int z) => !(live is null) ? live.GetChunk(x, z) : near[(z - cz + 1) * 3 + x - cx + 1];

        public BlockType GetBlock(int x, int y, int z)
        {
            if (!(live is null)) return live.GetBlock(x, y, z);
            if (y < 0) return BlockType.Stone;
            if (y >= WorldSettings.Height || x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return BlockType.Air;
            int px = x / S, pz = z / S, i = (pz - cz + 1) * 3 + px - cx + 1;
            var b = i >= 0 && i < 9 ? blocks[i] : null;
            return b == null ? BlockType.Air : (BlockType)b[Chunk.Index(x - px * S, y, z - pz * S)];
        }

        /// <summary>While somebody reads them, the blocks of these chunks are not packed away.</summary>
        public void Hold() { foreach (var c in near) if (c != null) c.Readers++; }
        public void Release() { foreach (var c in near) if (c != null) c.Readers--; }
    }
}
