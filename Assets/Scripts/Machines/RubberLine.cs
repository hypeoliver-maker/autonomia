using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The automatic rubber line (Oliver, 21 Dec 2026; numbers in Machines/RubberSettings.cs):
    /// automatic tree tap -> waterproof pipes -> tank -> (waterproof pipes) -> rubber extractor -> rubber.
    ///
    /// Automatic tree tap: sits on the side of a rubber log, needs no power, and draws liquid rubber slowly and for ever: it
    /// is gentle, so (unlike the tree tap) it never drains the tree. It fills the nearest tanks with room, touching it or at
    /// the end of its waterproof pipes, or an extractor joined directly.
    /// Rubber extractor: draws liquid rubber by itself out of the tanks it touches or reaches through waterproof pipes (no
    /// fluid pump needed) and, with power, turns it into rubber. An item pump takes the rubber out, like at the refinery.
    ///
    /// Liquid rubber (BlockType.LiquidRubber) only exists inside tanks, pipes and machines, never as a block in the world.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>Machines that fill or empty tanks without a pump: a tank right next to them counts as joined.</summary>
        static bool JoinsTanksDirectly(BlockType t) => t == BlockType.AutoTreeTap || IsExtractor(t);

        public static bool IsExtractor(BlockType t) => t == BlockType.RubberExtractor || t == BlockType.TitaniumExtractor;
        public static float ExtractorW(BlockType t) => t == BlockType.TitaniumExtractor ? TitaniumSettings.ExtractorW : RubberSettings.ExtractorW;
        public static float ExtractorSeconds(BlockType t) => t == BlockType.TitaniumExtractor ? TitaniumSettings.ExtractorSeconds : RubberSettings.ExtractorSeconds;

        /// <summary>The fluid drawn in the pipes a running machine fills or empties.</summary>
        BlockType PipeFluid(BlockEntity e)
        {
            if (JoinsTanksDirectly(e.Type)) return BlockType.LiquidRubber;
            return Pipeable(e.Fluid) ? e.Fluid : PumpFluid(e, out _, out _);
        }

        readonly List<BlockEntity> rubberMachines = new List<BlockEntity>();
        int rubberVersion = -1;

        /// <summary>
        /// Is the tap on a rubber log? Never generates a chunk: while the tree's chunk is not loaded nothing can have cut it
        /// down, so what was last seen still counts.
        /// </summary>
        public bool OnRubberTree(BlockEntity tap)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return false;
            if (tap.TapSupport != Vector3Int.zero) return Log(tap.Pos + tap.TapSupport);
            foreach (var side in Sides) if (side.y == 0 && Log(tap.Pos + side)) return true;
            return false;

            bool Log(Vector3Int p) => world.TryGetBlock(p.x, p.y, p.z, out var b) ? b == BlockType.RubberLog : !tap.TreeGone;
        }

        void TickRubber(float dt)
        {
            if (rubberVersion != transportVersion)
            {
                rubberVersion = transportVersion;
                rubberMachines.Clear();
                foreach (var e in entities.Values) if (JoinsTanksDirectly(e.Type)) rubberMachines.Add(e);
            }
            foreach (var e in rubberMachines)
                if (e.Type == BlockType.AutoTreeTap) TickAutoTap(e, dt); else FeedExtractor(e, dt);
        }

        void TickAutoTap(BlockEntity tap, float dt)
        {
            if ((tap.Retry -= dt) <= 0f) { tap.Retry = 1f; tap.TreeGone = !OnRubberTree(tap); }
            tap.Fluid = BlockType.LiquidRubber;
            if (!tap.TreeGone) tap.FluidAmount = Mathf.Min(RubberSettings.TapLitres, tap.FluidAmount + RubberSettings.TapLps * dt);
            bool room = false;
            foreach (var t in ReachOf(tap).Tanks)
            {
                float free = TankRoom(t, BlockType.LiquidRubber);
                if (free <= 0.001f) continue;
                room = true;
                if (tap.FluidAmount < RubberSettings.TapPourLitres) break;
                float n = Mathf.Min(free, tap.FluidAmount);
                AddFluid(t, BlockType.LiquidRubber, n);
                tap.FluidAmount -= n;
                fluidViewDirty = true;
            }
            SetFlowing(tap, room && !tap.TreeGone);
        }

        void FeedExtractor(BlockEntity e, float dt)
        {
            float want = Mathf.Min(RubberSettings.ExtractorIntakeLps * dt, TankRoom(e, BlockType.LiquidRubber));
            if (want <= 0f) return;
            foreach (var t in ReachOf(e).Tanks)
            {
                if (t.Type != BlockType.FluidTank || t.Fluid != BlockType.LiquidRubber || t.FluidAmount <= 0f) continue;
                float n = Mathf.Min(want, t.FluidAmount);
                TakeFluid(t, n);
                AddFluid(e, BlockType.LiquidRubber, n);
                fluidViewDirty = true;
                if ((want -= n) <= 0f) return;
            }
        }

        void SetFlowing(BlockEntity e, bool on)
        {
            if (e.Running != on) fluidViewDirty = true;   // the pipes fill or empty
            e.Running = on;
        }

        /// <summary>True if the extractor holds a batch of liquid rubber and its output slot has room.</summary>
        public static bool CanExtract(BlockEntity e)
        {
            if (e == null || !IsExtractor(e.Type) || e.Slots == null || e.Slots.Length < 1) return false;
            if (e.Fluid != BlockType.LiquidRubber || e.FluidAmount < RubberSettings.ExtractorLitresPerBatch - 0.001f) return false;
            var o = e.Slots[0];
            ushort rubber = (ushort)ItemId.Rubber;
            return o.IsEmpty || (o.id == rubber && o.wear == 0 && o.count + RubberSettings.ExtractorRubberPerBatch <= ItemInfo.MaxStackOf(rubber));
        }

        /// <summary>Runs an extractor for this many seconds of full power (less when the network is short).</summary>
        void RunExtractor(BlockEntity e, float work)
        {
            SetFlowing(e, work > 0f);
            if (work <= 0f) return;
            e.Progress += work;
            if (e.Progress < ExtractorSeconds(e.Type)) return;
            e.Progress = 0f;
            if (!CanExtract(e)) return;
            TakeFluid(e, RubberSettings.ExtractorLitresPerBatch);
            if (e.Slots[0].IsEmpty) e.Slots[0] = ItemStack.Of(ItemId.Rubber, RubberSettings.ExtractorRubberPerBatch);
            else e.Slots[0].count += RubberSettings.ExtractorRubberPerBatch;
            AddBounty(e, ref e.Slots[0], RubberSettings.ExtractorRubberPerBatch);
        }
    }
}
