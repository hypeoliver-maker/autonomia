using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The automatic farming block, the industrial and the advanced one (Oliver, 21 Dec 2026). On power it picks every ripe crop
    /// in the square around it, plants the same crop again and puts the harvest in its output, where an item pump takes it out.
    /// It also plants empty tilled soil. The first five slots are the seed store, one for each crop: seeds can be put in but
    /// never taken out (by hand or by pump), the block needs them to plant. Breaking the block gives everything back.
    /// It fills the store from its own harvest up to SeedReserve, the seeds beyond that go out with the crops.
    /// Slots: 0-4 seeds (CropKind order), then the output. Fuel = ripe crops in reach, FuelMax = all crops in reach,
    /// Interval = FarmState; these three are for the panel and reach friends with the snapshot. Numbers: Farming/FarmSettings.cs.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>What an automatic farming block is doing (BlockEntity.Interval).</summary>
        public enum FarmState { Waiting, Working, OutputFull }

        public const int SeedSlots = Crops.Kinds;

        public static bool IsAutoFarm(BlockType t) => t >= BlockType.AutoFarm && t <= BlockType.AdvancedAutoFarm;
        /// <summary>0, 1, 2 for tier 1, 2, 3: the index into the FarmSettings arrays.</summary>
        public static int FarmTier(BlockType t) => t - BlockType.AutoFarm;
        public static float FarmW(BlockType t) => FarmSettings.Watts[FarmTier(t)];
        public static int FarmSlots(BlockType t) => SeedSlots + FarmSettings.OutputSlots[FarmTier(t)];
        public static FarmState StateOf(BlockEntity e) => (FarmState)Mathf.RoundToInt(e.Interval);
        /// <summary>The next look around the field happens this soon after something came free.</summary>
        const float SoonSeconds = 0.25f;

        /// <summary>What it found on its last look (not saved): crops to pick and soil to plant, nearest first.</summary>
        internal sealed class FarmWork
        {
            public readonly List<Vector3Int> Jobs = new List<Vector3Int>();
            public int Next;
            public float Look;
        }

        static readonly System.Comparison<Vector3Int> Nearest = (a, b) => (a.x * a.x + a.y * a.y + a.z * a.z).CompareTo(b.x * b.x + b.y * b.y + b.z * b.z);

        /// <summary>Looks around when it is time. True if there is something it can do now (then it asks for power).</summary>
        bool FarmHasWork(BlockEntity e, float dt)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return false;
            var work = e.Farm ??= new FarmWork();
            work.Look -= dt;
            if (work.Look <= 0f) LookAround(e, world, work);
            while (work.Next < work.Jobs.Count && !CanDo(e, world, e.Pos + work.Jobs[work.Next])) work.Next++;
            if (work.Next < work.Jobs.Count) { e.Interval = (float)FarmState.Working; return true; }
            if (StateOf(e) == FarmState.Working)
            {
                e.Interval = (float)FarmState.Waiting;
                work.Look = Mathf.Min(work.Look, SoonSeconds);
            }
            return false;
        }

        static void LookAround(BlockEntity e, VoxelWorld world, FarmWork work)
        {
            work.Look = FarmSettings.LookSeconds;
            work.Jobs.Clear();
            work.Next = 0;
            int tier = FarmTier(e.Type), r = FarmSettings.Radius[tier], up = FarmSettings.ReachUp[tier];
            int crops = 0, ripe = 0;
            bool blocked = false;
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    if (!world.IsStreamed((e.Pos.x + x) / Chunk.S, (e.Pos.z + z) / Chunk.S)) continue;
                    for (int y = -up; y <= up; y++)
                    {
                        var off = new Vector3Int(x, y, z);
                        var p = e.Pos + off;
                        if (!world.TryGetBlock(p.x, p.y, p.z, out var b)) continue;
                        if (Crops.IsCrop(b))
                        {
                            crops++;
                            if (!Crops.IsRipe(b)) continue;
                            ripe++;
                            if (HarvestFits(e, Crops.Kind(b))) work.Jobs.Add(off); else blocked = true;
                        }
                        // Its own seeds go into empty tilled soil (the job is the soil block).
                        else if (b == BlockType.TilledSoil && FirstSeed(e) >= 0 && CanPlant(world, p)) work.Jobs.Add(off);
                    }
                }
            work.Jobs.Sort(Nearest);
            e.Fuel = ripe;
            e.FuelMax = crops;
            e.Interval = (float)(work.Jobs.Count > 0 ? FarmState.Working : blocked ? FarmState.OutputFull : FarmState.Waiting);
        }

        static bool CanDo(BlockEntity e, VoxelWorld world, Vector3Int p)
        {
            if (!world.TryGetBlock(p.x, p.y, p.z, out var b)) return false;
            if (Crops.IsRipe(b)) return HarvestFits(e, Crops.Kind(b));
            return b == BlockType.TilledSoil && FirstSeed(e) >= 0 && CanPlant(world, p);
        }

        /// <summary>The seed it plants in empty soil: the crop it has most seeds of. -1 if the store is empty.</summary>
        static int FirstSeed(BlockEntity e)
        {
            int best = -1;
            for (int i = 0; i < SeedSlots; i++)
                if (!e.Slots[i].IsEmpty && (best < 0 || e.Slots[i].count > e.Slots[best].count)) best = i;
            return best;
        }

        /// <summary>
        /// Seeds of this crop the store still takes from the harvest and from pipes (a player may stack in more by hand).
        /// </summary>
        public static int SeedRoom(BlockEntity e, CropKind kind)
        {
            var s = e.Slots[(int)kind];
            return Mathf.Max(0, FarmSettings.SeedReserve[FarmTier(e.Type)] - (s.IsEmpty ? 0 : s.count));
        }

        /// <summary>Is there room for the biggest harvest of this crop? Asked before picking, so nothing is ever lost.</summary>
        static bool HarvestFits(BlockEntity e, CropKind kind)
        {
            const int MostCrops = 2, MostSeeds = 2;
            int free = 0, cropRoom = 0, seedRoom = SeedRoom(e, kind);
            ushort crop = (ushort)Crops.Produce(kind), seed = (ushort)Crops.Seed(kind);
            for (int i = SeedSlots; i < e.Slots.Length; i++)
            {
                var s = e.Slots[i];
                if (s.IsEmpty) free++;
                else if (s.id == crop) cropRoom += ItemInfo.MaxStackOf(crop) - s.count;
                else if (s.id == seed) seedRoom += ItemInfo.MaxStackOf(seed) - s.count;
            }
            return (cropRoom >= MostCrops ? 0 : 1) + (seedRoom >= MostSeeds ? 0 : 1) <= free;
        }

        /// <summary>Works for dt seconds (less when short of power).</summary>
        void RunFarm(BlockEntity e, float dt)
        {
            var work = e.Farm;
            var world = VoxelWorld.Instance;
            if (work == null || world == null || dt <= 0f) return;
            float each = FarmSettings.SecondsPerCrop[FarmTier(e.Type)];
            e.Progress += dt;
            if (e.Progress < each) return;
            world.BeginBatch();
            try
            {
                while (e.Progress >= each && work.Next < work.Jobs.Count)
                {
                    var p = e.Pos + work.Jobs[work.Next++];
                    if (!CanDo(e, world, p)) continue;
                    if (DoJob(e, world, p)) e.Progress -= each;
                }
            }
            finally { world.EndBatch(); }
            if (e.Progress > each) e.Progress = each;   // out of jobs: no saving up
        }

        static bool DoJob(BlockEntity e, VoxelWorld world, Vector3Int p)
        {
            var b = world.GetBlock(p.x, p.y, p.z);
            if (b == BlockType.TilledSoil)
            {
                int slot = FirstSeed(e);
                if (slot < 0 || !Plant(world, p, (CropKind)slot)) return false;
                TakeSeed(e, slot);
                return true;
            }
            var kind = Crops.Kind(b);
            Crops.Harvest(b, Random.value, Random.value, out int crops, out int seeds);
            // On tilled soil the same crop goes straight back in, with one of the seeds it just gave. Wild crops stand on grass: gone.
            bool replant = world.TryGetBlock(p.x, p.y - 1, p.z, out var ground) && ground == BlockType.TilledSoil;
            if (!world.SetBlock(p.x, p.y, p.z, replant ? Crops.Block(kind, 1) : BlockType.Air)) return false;
            if (replant) seeds--;
            int keep = Mathf.Min(seeds, SeedRoom(e, kind));
            if (keep > 0)
            {
                ref var store = ref e.Slots[(int)kind];
                if (store.IsEmpty) store = ItemStack.Of(Crops.Seed(kind), keep); else store.count += keep;
            }
            PutOut(e, ItemStack.Of(Crops.Produce(kind), crops));
            if (seeds > keep) PutOut(e, ItemStack.Of(Crops.Seed(kind), seeds - keep));
            e.Fuel = Mathf.Max(0f, e.Fuel - 1f);
            return true;
        }

        static void TakeSeed(BlockEntity e, int slot)
        {
            if (--e.Slots[slot].count <= 0) e.Slots[slot] = default;
        }

        /// <summary>Into the output: matching stacks first, then empty slots (HarvestFits checked the room).</summary>
        static void PutOut(BlockEntity e, ItemStack stack)
        {
            for (int pass = 0; pass < 2 && !stack.IsEmpty; pass++)
                for (int i = SeedSlots; i < e.Slots.Length && !stack.IsEmpty; i++)
                    if (e.Slots[i].IsEmpty == (pass == 1)) Inventory.Move(ref stack, ref e.Slots[i], stack.count);
        }
    }
}
