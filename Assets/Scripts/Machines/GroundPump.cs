using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Tier 2 oil (Oliver, 19 Dec 2026). Numbers in Items/Tier2Settings.cs.
    ///
    /// Pump (BlockType.GroundPump): placed on the ground, it looks straight down through any blocks for liquid, up to
    /// Tier2Settings.PumpDepth blocks. When it finds water or oil it lays its pipe (PumpPipe blocks) down to it, one block
    /// every PumpLaySeconds, without power. Once the pipe reaches the liquid and the pump has power, it pumps the liquid up
    /// (PumpLps litres a second, one source block is SourceLitres) into the waterproof pipes it touches, which carry it to
    /// tanks or a refinery (the same pipe search as the fluid pump). It drains the lake from the top: the highest source
    /// block connected to the pipe's end goes first, and the pipe follows the liquid down. Lava in the way stops it.
    ///
    /// Beacon: placed like a torch, a very faint red light. Right click fires a straight red line upward (BeaconLineLength
    /// blocks, through blocks) that stays until the beacon is broken (the beacon becomes BeaconLit, so it is saved).
    ///
    /// Refinery: takes oil from waterproof pipes and stores it (RefineryLitres). It does nothing else yet.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>What a pump is doing, for its panel and the tests. Worked out each tick, not saved.</summary>
        public sealed class PumpInfo
        {
            public int Pipe;                 // blocks of pipe laid below the pump
            public int LiquidDepth = -1;     // blocks down to the first liquid (-1 = none within reach)
            public BlockType Liquid;         // that liquid
            public bool Reached;             // the pipe's end is in the liquid
            public string Blocked;           // why the pipe can't go on, or null
            public float Pumped;             // litres pumped since the world was loaded
        }

        readonly Dictionary<Vector3Int, PumpInfo> pumpInfo = new Dictionary<Vector3Int, PumpInfo>();
        readonly List<BlockEntity> groundPumps = new List<BlockEntity>();
        readonly List<Vector3Int> litBeacons = new List<Vector3Int>();
        readonly Dictionary<Vector3Int, LineRenderer> beams = new Dictionary<Vector3Int, LineRenderer>();
        static Material beamMaterial;

        public PumpInfo PumpStatus(Vector3Int p) => pumpInfo.TryGetValue(p, out var i) ? i : null;

        /// <summary>A beacon's red line, if it is showing (for the tests).</summary>
        public LineRenderer BeamAt(Vector3Int p) => beams.TryGetValue(p, out var b) ? b : null;

        /// <summary>Lays pipes and keeps the beacons' red lines in step with the beacons (called 10 times a second).</summary>
        void TickOil(float dt)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return;
            groundPumps.Clear();
            litBeacons.Clear();
            foreach (var e in entities.Values)
            {
                if (e.Type == BlockType.GroundPump) groundPumps.Add(e);
                else if (e.Type == BlockType.BeaconLit) litBeacons.Add(e.Pos);
            }
            // Laying pipe changes blocks (and so the entity list): done after the loop.
            foreach (var p in groundPumps) LayPipe(world, p, dt);
            if (pumpInfo.Count > groundPumps.Count)
            {
                var gone = new List<Vector3Int>();
                foreach (var k in pumpInfo.Keys) if (!entities.TryGetValue(k, out var e) || e.Type != BlockType.GroundPump) gone.Add(k);
                foreach (var k in gone) pumpInfo.Remove(k);
            }
            SyncBeacons();
        }

        // ---- the pump --------------------------------------------------------------------------------

        /// <summary>The lowest block of the pump's pipe (the pump itself while it has none).</summary>
        static Vector3Int PipeEnd(VoxelWorld world, Vector3Int pump)
        {
            var p = pump;
            for (int i = 0; i < Tier2Settings.PumpDepth && p.y > 1; i++)
            {
                var below = p + Vector3Int.down;
                if (world.GetBlock(below.x, below.y, below.z) != BlockType.PumpPipe) break;
                p = below;
            }
            return p;
        }

        PumpInfo Info(BlockEntity pump)
        {
            if (!pumpInfo.TryGetValue(pump.Pos, out var i)) pumpInfo[pump.Pos] = i = new PumpInfo();
            return i;
        }

        /// <summary>Looks down from the pipe's end for liquid and lays one more block of pipe toward it when it is time.</summary>
        void LayPipe(VoxelWorld world, BlockEntity pump, float dt)
        {
            var info = Info(pump);
            var end = PipeEnd(world, pump.Pos);
            info.Pipe = pump.Pos.y - end.y;
            info.Blocked = null;
            info.Reached = false;
            info.LiquidDepth = -1;
            info.Liquid = BlockType.Air;
            int bottom = Mathf.Max(1, pump.Pos.y - Tier2Settings.PumpDepth);
            for (int y = end.y - 1; y >= bottom; y--)
            {
                var b = world.GetBlock(pump.Pos.x, y, pump.Pos.z);
                if (!BlockInfo.IsLiquid(b)) continue;
                info.LiquidDepth = pump.Pos.y - y;
                info.Liquid = b;
                break;
            }
            if (info.LiquidDepth < 0) { pump.Progress = 0f; return; }   // nothing to reach: no pipe
            var next = end + Vector3Int.down;
            var at = world.GetBlock(next.x, next.y, next.z);
            if (Pipeable(at)) { info.Reached = true; pump.Progress = 0f; return; }
            if (at == BlockType.Lava || info.Liquid == BlockType.Lava) { info.Blocked = "Lava in the way: it would melt the pipe"; pump.Progress = 0f; return; }
            if (IsEntityBlock(at) || next.y <= 1) { info.Blocked = "Something is in the way of the pipe"; pump.Progress = 0f; return; }
            pump.Progress += dt;
            if (pump.Progress < Tier2Settings.PumpLaySeconds) return;
            pump.Progress = 0f;
            if (world.SetBlock(next.x, next.y, next.z, BlockType.PumpPipe))
            {
                info.Pipe++;
                if (Pipeable(world.GetBlock(next.x, next.y - 1, next.z))) info.Reached = true;
            }
        }

        /// <summary>The liquid right under the pipe's end, if the pipe has reached a pumpable one.</summary>
        BlockType LakeFluid(VoxelWorld world, BlockEntity pump, out Vector3Int start)
        {
            start = PipeEnd(world, pump.Pos) + Vector3Int.down;
            var b = world.GetBlock(start.x, start.y, start.z);
            return Pipeable(b) ? b : BlockType.Air;
        }

        float GroundPumpDemand(BlockEntity pump)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return 0f;
            var fluid = pump.FluidAmount > 0f ? pump.Fluid : LakeFluid(world, pump, out _);
            if (Pipeable(fluid))
                foreach (var t in ReachOf(pump).Tanks)
                    if (TankRoom(t, fluid) > 0.5f) return Tier2Settings.PumpW;
            if (pump.Running) fluidViewDirty = true;
            return 0f;
        }

        void RunGroundPump(BlockEntity pump, float work)
        {
            float want = Tier2Settings.PumpLps * work, moved = 0f;
            var targets = ReachOf(pump).Tanks;
            for (int guard = 0; want > 0.001f && guard < 8; guard++)
            {
                if (pump.FluidAmount <= 0.001f && !DrawFromLake(pump)) break;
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
            if (moved > 0f) Info(pump).Pumped += moved;
        }

        static readonly Queue<Vector3Int> lakeQueue = new Queue<Vector3Int>();
        static readonly HashSet<Vector3Int> lakeSeen = new HashSet<Vector3Int>();

        /// <summary>
        /// Takes one source block of the liquid under the pipe into the pump: the highest source connected to the pipe's
        /// end (the farthest of those), so the lake drains from the top and the pipe can follow it down.
        /// </summary>
        bool DrawFromLake(BlockEntity pump)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return false;
            var fluid = LakeFluid(world, pump, out var start);
            if (!Pipeable(fluid) || (pump.FluidAmount > 0f && fluid != pump.Fluid)) return false;
            lakeQueue.Clear();
            lakeSeen.Clear();
            lakeQueue.Enqueue(start);
            lakeSeen.Add(start);
            Vector3Int best = start;
            int bestY = int.MinValue, bestDist = -1;
            while (lakeQueue.Count > 0)
            {
                var p = lakeQueue.Dequeue();
                if (LiquidSystem.LevelAt(p.x, p.y, p.z) == 0)
                {
                    int dist = Mathf.Abs(p.x - start.x) + Mathf.Abs(p.z - start.z);
                    if (p.y > bestY || (p.y == bestY && dist > bestDist)) { best = p; bestY = p.y; bestDist = dist; }
                }
                if (lakeSeen.Count >= Tier2Settings.PumpSearchCells) continue;
                foreach (var side in Sides)
                {
                    var q = p + side;
                    if (lakeSeen.Contains(q) || q.y < 1 || q.y >= Chunk.H) continue;
                    if (!world.TryGetBlock(q.x, q.y, q.z, out var b) || b != fluid) continue;
                    lakeSeen.Add(q);
                    lakeQueue.Enqueue(q);
                }
            }
            if (bestY == int.MinValue) return false;   // only flowing liquid here: wait for a source
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.TakeSource(best.x, best.y, best.z);
            else world.SetBlock(best.x, best.y, best.z, BlockType.Air);
            AddFluid(pump, fluid, SourceLitres);
            return true;
        }

        // ---- the beacon's red line -------------------------------------------------------------------

        void SyncBeacons()
        {
            if (beams.Count > 0)
            {
                List<Vector3Int> gone = null;
                foreach (var kv in beams)
                    if (!entities.TryGetValue(kv.Key, out var e) || e.Type != BlockType.BeaconLit) (gone ??= new List<Vector3Int>()).Add(kv.Key);
                if (gone != null)
                    foreach (var p in gone) { Kill(beams[p]); beams.Remove(p); }
            }
            foreach (var p in litBeacons)
                if (!beams.ContainsKey(p)) beams[p] = MakeBeam(p);
        }

        static LineRenderer MakeBeam(Vector3Int p)
        {
            if (beamMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                beamMaterial = shader != null ? new Material(shader) : null;
            }
            var line = new GameObject("Beacon line " + p).AddComponent<LineRenderer>();
            if (beamMaterial != null) line.sharedMaterial = beamMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = Tier2Settings.BeaconLineWidth;
            line.startColor = new Color(1f, 0.08f, 0.06f, 0.95f);
            line.endColor = new Color(1f, 0.12f, 0.08f, 0.75f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            var foot = new Vector3(p.x + 0.5f, p.y + 0.45f, p.z + 0.5f);
            line.SetPosition(0, foot);
            line.SetPosition(1, foot + Vector3.up * Tier2Settings.BeaconLineLength);
            return line;
        }

        static void Kill(LineRenderer line)
        {
            if (line == null) return;
            if (Application.isPlaying) Object.Destroy(line.gameObject);
            else Object.DestroyImmediate(line.gameObject);
        }

        void ClearBeacons()
        {
            foreach (var b in beams.Values) Kill(b);
            beams.Clear();
            pumpInfo.Clear();
        }

        /// <summary>The beacon's right click: fires its red line (it stays until the beacon is broken). False if it was already on.</summary>
        public static bool FireBeacon(VoxelWorld world, Vector3Int p)
        {
            if (world == null || world.GetBlock(p.x, p.y, p.z) != BlockType.Beacon) return false;
            return world.SetBlock(p.x, p.y, p.z, BlockType.BeaconLit);
        }
    }
}
