using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which placed blocks have what kind of work (speed update, 24 Dec 2026). A big base is mostly crates, crops, torches and
    /// solar panels: every job used to look through all of them ten times a second (the lights: every frame) to find the few it
    /// is about. Each job now has its own list, kept up to date in the only places where the table of machines changes.
    /// A new kind of machine that runs in Machines.Step, glows, hums or has moving parts must be named here too.
    /// </summary>
    public sealed partial class Machines
    {
        internal enum Job { Steps, Pumps, Shines, Moves, Hums, Oil, Totems }
        const int Jobs = 7;

        readonly Dictionary<Vector3Int, BlockEntity>[] lists = NewLists();

        static Dictionary<Vector3Int, BlockEntity>[] NewLists()
        {
            var all = new Dictionary<Vector3Int, BlockEntity>[Jobs];
            for (int i = 0; i < Jobs; i++) all[i] = new Dictionary<Vector3Int, BlockEntity>();
            return all;
        }

        /// <summary>The machines a job is about (read only, main thread only).</summary>
        internal Dictionary<Vector3Int, BlockEntity>.ValueCollection With(Job job) => lists[(int)job].Values;

        static bool Has(BlockType t, Job job)
        {
            switch (job)
            {
                case Job.Steps:   // everything Machines.Step looks at by itself, outside the power networks
                    return t == BlockType.Anvil || t == BlockType.Crank || t == BlockType.Grinder || Quarry.IsController(t) || t == BlockType.Windmill ||
                           t == BlockType.ClayKiln || t == BlockType.TreeTapBlock || Crops.IsGrowing(t) || BlockInfo.IsSapling(t) ||
                           t == BlockType.BerryBushPicked || BlockInfo.IsLight(t);
                case Job.Pumps: return t == BlockType.ItemPump;
                case Job.Shines: return BlockInfo.IsLight(t) || BlockInfo.IsBeacon(t);
                case Job.Moves: return MachineMotion.Moves(t);
                case Job.Hums:   // SoundManager.LoopFor; the last three tell friends about it with their looks, so Hums leaves them out
                    return SoundManager.Hums(t) || Quarry.IsController(t) || t == BlockType.RubberExtractor || t == BlockType.FluidPump;
                case Job.Oil: return t == BlockType.GroundPump || t == BlockType.BeaconLit;
                default: return t == BlockType.ChunkTotem;
            }
        }

        // The jobs of every block id, worked out once.
        static readonly byte[] jobsOf = new byte[256];
        static readonly bool[] jobsKnown = new bool[256];

        static int JobsOf(BlockType t)
        {
            int i = (byte)t;
            if (!jobsKnown[i])
            {
                byte mask = 0;
                for (int j = 0; j < Jobs; j++) if (Has(t, (Job)j)) mask |= (byte)(1 << j);
                jobsOf[i] = mask;
                jobsKnown[i] = true;
            }
            return jobsOf[i];
        }

        /// <summary>Puts a machine in the table (instead of whatever stood in it there).</summary>
        void Place(BlockEntity e)
        {
            Unlist(e.Pos);
            lock (Guard) entities[e.Pos] = e;
            int jobs = JobsOf(e.Type);
            for (int j = 0; jobs != 0; j++, jobs >>= 1) if ((jobs & 1) != 0) lists[j][e.Pos] = e;
        }

        bool Take(Vector3Int p, out BlockEntity e)
        {
            Unlist(p);
            lock (Guard) return entities.Remove(p, out e);
        }

        void Unlist(Vector3Int p)
        {
            if (!entities.TryGetValue(p, out var old)) return;
            int jobs = JobsOf(old.Type);
            for (int j = 0; jobs != 0; j++, jobs >>= 1) if ((jobs & 1) != 0) lists[j].Remove(p);
        }

        void EmptyTable()
        {
            lock (Guard) entities.Clear();
            foreach (var l in lists) l.Clear();
        }
    }
}
