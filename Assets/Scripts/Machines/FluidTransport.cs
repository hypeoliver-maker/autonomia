using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Fluid pipes, tanks and the fluid pump. A fluid pump sits next to a tank or next to a still pool
    /// (a water or oil source block) and, with power, pushes FluidPumpLps litres a second through the fluid
    /// pipes it touches into the nearest tanks with room. One source block is SourceLitres litres: the pump
    /// takes the block out of the world. A tank holds one fluid; a tank on top of another drains into it,
    /// so a stack of tanks fills from the bottom like one tall tank.
    ///
    /// Cheap by design: the pipes a pump reaches and the tanks at their ends are searched only when a pipe,
    /// tank or pump is placed or removed (transportVersion). Fluid moves straight from pump to tank each tick;
    /// the pipes only show it (TransportView draws the fluid in the pipes of running pumps).
    /// </summary>
    public sealed partial class Machines
    {
        public const float TankLitres = 16000f;     // 16 blocks' worth
        public const float FluidPumpLps = 250f;     // litres a second
        public const float FluidPumpW = 40f;
        public const float SourceLitres = 1000f;    // one source block of water or oil
        public const float TankPourLps = 2000f;     // a tank drains into the tank below this fast

        /// <summary>Liquids that go through fluid pipes. Lava would melt them.</summary>
        public static bool Pipeable(BlockType fluid) => fluid == BlockType.Water || fluid == BlockType.Oil || fluid == BlockType.LiquidRubber;

        sealed class FluidReach
        {
            public int Version = -1;
            public readonly List<BlockEntity> Tanks = new List<BlockEntity>();   // nearest first
            public readonly List<Vector3Int> Cells = new List<Vector3Int>();    // the fluid pipes it fills
        }

        readonly HashSet<Vector3Int> fluidPipes = new HashSet<Vector3Int>();
        readonly Dictionary<BlockEntity, FluidReach> reach = new Dictionary<BlockEntity, FluidReach>();
        readonly List<BlockEntity> tanks = new List<BlockEntity>();
        int tanksVersion = -1;
        bool fluidViewDirty = true;

        void ClearFluids()
        {
            fluidPipes.Clear();
            reach.Clear();
            tanks.Clear();
            tanksVersion = -1;
            fluidViewDirty = true;
        }

        public static float TankRoom(BlockEntity tank, BlockType fluid)
        {
            // The refinery (Machines/GroundPump.cs) takes oil only.
            if (tank.Type == BlockType.Refinery)
                return fluid != BlockType.Oil ? 0f : Mathf.Max(0f, Tier2Settings.RefineryLitres - tank.FluidAmount);
            // The rubber extractor (Machines/RubberLine.cs) takes liquid rubber only.
            if (tank.Type == BlockType.RubberExtractor)
                return fluid != BlockType.LiquidRubber ? 0f : Mathf.Max(0f, RubberSettings.ExtractorLitres - tank.FluidAmount);
            return tank.Fluid != BlockType.Air && tank.Fluid != fluid && tank.FluidAmount > 0f ? 0f : TankLitres - tank.FluidAmount;
        }

        static void AddFluid(BlockEntity e, BlockType fluid, float litres)
        {
            if (litres <= 0f) return;
            e.Fluid = fluid;
            e.FluidAmount += litres;
        }

        static void TakeFluid(BlockEntity e, float litres)
        {
            e.FluidAmount -= litres;
            if (e.FluidAmount <= 0.001f) { e.FluidAmount = 0f; e.Fluid = BlockType.Air; }
        }

        FluidReach ReachOf(BlockEntity pump)
        {
            if (!reach.TryGetValue(pump, out var r)) reach[pump] = r = new FluidReach();
            if (r.Version == transportVersion) return r;
            r.Version = transportVersion;
            r.Tanks.Clear();
            r.Cells.Clear();
            var seen = new HashSet<Vector3Int> { pump.Pos };
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(pump.Pos);
            while (queue.Count > 0 && seen.Count < PipeRouting.MaxCells)
            {
                var cell = queue.Dequeue();
                foreach (var side in Sides)
                {
                    var q = cell + side;
                    if (!seen.Add(q)) continue;
                    if (fluidPipes.Contains(q)) { r.Cells.Add(q); queue.Enqueue(q); continue; }
                    // Tanks touching the pump are what it pumps out of, never where it pumps to.
                    // (An automatic tree tap or rubber extractor has no such side: a tank touching it is joined to it.)
                    if ((JoinsTanksDirectly(pump.Type) || cell != pump.Pos && (q - pump.Pos).sqrMagnitude > 1) && entities.TryGetValue(q, out var t) &&
                        (t.Type == BlockType.FluidTank || t.Type == BlockType.Refinery || t.Type == BlockType.RubberExtractor) && !r.Tanks.Contains(t))
                        r.Tanks.Add(t);
                }
            }
            return r;
        }

        /// <summary>True when something at the end of the pump's pipes has room for this fluid.</summary>
        bool CanDeliver(BlockEntity pump, BlockType fluid)
        {
            if (!Pipeable(fluid)) return false;
            foreach (var t in ReachOf(pump).Tanks)
                if (TankRoom(t, fluid) > 0.5f) return true;
            return false;
        }

        /// <summary>
        /// For a pump that can't deliver what it holds: it can't draw anything new either, so if the fluid now at its
        /// intake does have somewhere to go, the leftover (under one source block) is thrown away. True if it was.
        /// </summary>
        bool DumpLeftover(BlockEntity pump, BlockType offered)
        {
            if (pump.FluidAmount <= 0f || !CanDeliver(pump, offered)) return false;
            TakeFluid(pump, pump.FluidAmount);
            return true;
        }

        /// <summary>The fluid the pump would move next: what it holds, else what a source next to it offers.
        /// With asIfEmpty, what it would draw if it held nothing.</summary>
        BlockType PumpFluid(BlockEntity pump, out BlockEntity tank, out Vector3Int block, bool asIfEmpty = false)
        {
            tank = null;
            block = default;
            bool holds = !asIfEmpty && pump.FluidAmount > 0f;
            var world = VoxelWorld.Instance;
            foreach (var side in PumpSides)
            {
                var q = pump.Pos + side;
                if (entities.TryGetValue(q, out var t) && t.Type == BlockType.FluidTank)
                {
                    if (t.FluidAmount > 0f && Pipeable(t.Fluid) && (!holds || t.Fluid == pump.Fluid)) { tank = t; return t.Fluid; }
                    continue;
                }
                if (world == null || !world.TryGetBlock(q.x, q.y, q.z, out var b) || !Pipeable(b)) continue;
                if (LiquidSystem.LevelAt(q.x, q.y, q.z) != 0) continue;            // only still source blocks, not flowing ones
                if (holds && b != pump.Fluid) continue;
                block = q;
                return b;
            }
            return holds ? pump.Fluid : BlockType.Air;
        }

        // Below first, then the sides, the top last: a pump on the edge of a pool drinks from it.
        static readonly Vector3Int[] PumpSides =
        {
            new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), new Vector3Int(0, 1, 0),
        };

        float FluidPumpDemand(BlockEntity pump, float dt)
        {
            var fluid = pump.FluidAmount > 0f ? pump.Fluid : PumpFluid(pump, out _, out _);
            if (CanDeliver(pump, fluid)) return FluidPumpW;
            if (DumpLeftover(pump, PumpFluid(pump, out _, out _, true))) return FluidPumpW;
            if (pump.Running) fluidViewDirty = true;   // it stops: the pipes empty
            return 0f;
        }

        void RunFluidPump(BlockEntity pump, float work)
        {
            float want = FluidPumpLps * work, moved = 0f;
            var targets = ReachOf(pump).Tanks;
            for (int guard = 0; want > 0.001f && guard < 8; guard++)
            {
                if (pump.FluidAmount <= 0.001f && !Refill(pump, want)) break;
                float push = Mathf.Min(want, pump.FluidAmount), pushed = 0f;
                foreach (var t in targets)
                {
                    float n = Mathf.Min(push - pushed, TankRoom(t, pump.Fluid));
                    if (n <= 0f) continue;
                    AddFluid(t, pump.Fluid, n);
                    pushed += n;
                    if (pushed >= push) break;
                }
                if (pushed <= 0f) break;
                TakeFluid(pump, pushed);
                want -= pushed;
                moved += pushed;
            }
            if (moved > 0f || pump.Running) fluidViewDirty = true;
            pump.Running = moved > 0f;
        }

        /// <summary>Fills the pump's small buffer from a tank or a source block next to it.</summary>
        bool Refill(BlockEntity pump, float want)
        {
            var fluid = PumpFluid(pump, out var tank, out var block);
            if (!Pipeable(fluid)) return false;
            if (tank != null)
            {
                float n = Mathf.Min(tank.FluidAmount, Mathf.Max(want, 100f));
                TakeFluid(tank, n);
                AddFluid(pump, fluid, n);
                fluidViewDirty = true;
                return n > 0f;
            }
            var world = VoxelWorld.Instance;
            if (world == null || world.GetBlock(block.x, block.y, block.z) != fluid) return false;
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.TakeSource(block.x, block.y, block.z);
            else world.SetBlock(block.x, block.y, block.z, BlockType.Air);
            AddFluid(pump, fluid, SourceLitres);
            return true;
        }

        void TickTanks(float dt)
        {
            if (tanksVersion != transportVersion)
            {
                tanksVersion = transportVersion;
                tanks.Clear();
                foreach (var e in entities.Values) if (e.Type == BlockType.FluidTank) tanks.Add(e);
            }
            foreach (var t in tanks)
            {
                if (t.FluidAmount <= 0f || !entities.TryGetValue(t.Pos + Vector3Int.down, out var below) || below.Type != BlockType.FluidTank) continue;
                float n = Mathf.Min(TankPourLps * dt, t.FluidAmount, TankRoom(below, t.Fluid));
                if (n <= 0f) continue;
                var fluid = t.Fluid;
                TakeFluid(t, n);
                AddFluid(below, fluid, n);
                fluidViewDirty = true;
            }
        }

        /// <summary>The tanks a fluid pump fills (for tests and the panel).</summary>
        public int TanksReached(BlockEntity pump) => ReachOf(pump).Tanks.Count;
    }
}
