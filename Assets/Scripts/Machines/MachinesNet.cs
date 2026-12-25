using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Multiplayer: what a joined friend sees of the machines near them. Machines only run on the host; a friend's copy
    /// gets (Net/NetServer.cs sends it, Net/NetClient.cs hands it here):
    /// - Pipe items: "this item started on this route at this point" and "it ended". The friend's game moves it along
    ///   the route itself at PipeSpeed, so an item costs one message when it starts, not one per step.
    /// - Visible state of pumps, tanks, quarries, cranks and anvils, only when it changes: running or not, fluid level,
    ///   the quarry's place, stroke and power, the crank's turn, the anvil's blows; and whether the other machines hum or work.
    ///   In between the friend's game animates
    ///   (the quarry stroke goes on, the crank arm turns to its step, the anvil metal is struck).
    /// The friend's game also runs the views the host runs in its machine tick (crank arm, anvil metal, quarry rig, the
    /// fluid in pipes and tanks), which otherwise never ran there.
    /// </summary>
    public sealed partial class Machines
    {
        static int nextPipeItemId = 1;

        // ---- host: pipe items ---------------------------------------------------------------------------

        readonly List<PipeItem> pipeStarts = new List<PipeItem>();
        readonly List<int> pipeEnds = new List<int>();
        readonly HashSet<int> pipeSeen = new HashSet<int>();

        /// <summary>Host: writes the pipe items near 'at' that this friend doesn't know yet (or that took a new route), and
        /// the ones they know that ended or left the range. False when there is nothing to say.</summary>
        public bool WritePipeChanges(Vector3 at, float range, Dictionary<int, int> sent, BinaryWriter w)
        {
            pipeStarts.Clear(); pipeEnds.Clear(); pipeSeen.Clear();
            float r2 = range * range;
            foreach (var it in moving)
            {
                if (it.NetId == 0) it.NetId = nextPipeItemId++;
                var cell = it.Path[Mathf.Min(it.Seg, it.Path.Length - 1)];
                if ((cell - at).sqrMagnitude > r2) continue;
                pipeSeen.Add(it.NetId);
                if (sent.TryGetValue(it.NetId, out int v) && v == it.Version) continue;
                sent[it.NetId] = it.Version;
                pipeStarts.Add(it);
            }
            foreach (var id in sent.Keys) if (!pipeSeen.Contains(id)) pipeEnds.Add(id);
            foreach (var id in pipeEnds) sent.Remove(id);
            if (pipeStarts.Count == 0 && pipeEnds.Count == 0) return false;
            w.Write((ushort)pipeStarts.Count);
            foreach (var it in pipeStarts)
            {
                w.Write(it.NetId);
                w.Write(it.Stack.id);
                w.Write((ushort)Mathf.Min(it.Seg, ushort.MaxValue));
                w.Write(it.T);
                WriteRoute(w, it.Path);
            }
            w.Write((ushort)pipeEnds.Count);
            foreach (var id in pipeEnds) w.Write(id);
            return true;
        }

        // A route is a chain of neighbouring cells: the first cell, then one byte per step (the side), 255 + a cell for a jump.
        static void WriteRoute(BinaryWriter w, Vector3Int[] path)
        {
            w.Write((ushort)path.Length);
            w.Write(path[0].x); w.Write(path[0].y); w.Write(path[0].z);
            for (int i = 1; i < path.Length; i++)
            {
                int side = System.Array.IndexOf(Sides, path[i] - path[i - 1]);
                if (side >= 0) { w.Write((byte)side); continue; }
                w.Write((byte)255); w.Write(path[i].x); w.Write(path[i].y); w.Write(path[i].z);
            }
        }

        static Vector3Int[] ReadRoute(BinaryReader r)
        {
            var path = new Vector3Int[r.ReadUInt16()];
            path[0] = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            for (int i = 1; i < path.Length; i++)
            {
                byte side = r.ReadByte();
                path[i] = side == 255 ? new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()) : path[i - 1] + Sides[side];
            }
            return path;
        }

        // ---- host: visible machine state --------------------------------------------------------------------

        /// <summary>Blocks whose looks depend on state that only the host's machine tick changes.</summary>
        static bool Shows(BlockEntity e) =>
            e.Type == BlockType.Anvil || e.Type == BlockType.Crank || (Quarry.IsController(e.Type) && e.Quarry != null) || e.Type == BlockType.Windmill ||
            e.Type == BlockType.FluidTank || e.Type == BlockType.FluidPump || e.Type == BlockType.GroundPump ||
            JoinsTanksDirectly(e.Type) || SoundManager.Hums(e.Type) || MachineMotion.Moves(e.Type);

        // Machines that move and also tell which liquid runs through them, for the pipes.
        static bool TellsFluid(BlockType t) => t == BlockType.FluidPump || t == BlockType.GroundPump || JoinsTanksDirectly(t);

        static int LookHash(BlockEntity e)
        {
            unchecked
            {
                int h = (int)e.Type * 7919;
                if (MachineMotion.Moves(e.Type)) h = h * 31 + (Works(e) ? 1 : 0);
                if (MachineMotion.Gauged(e.Type)) h = h * 31 + ChargeOf(e);
                if (SoundManager.Hums(e.Type)) return h * 31 + SoundManager.LoopFor(e);
                if (MachineMotion.Moves(e.Type) && !TellsFluid(e.Type)) return h;
                switch (e.Type)
                {
                    case BlockType.Anvil: h = h * 31 + e.Slots[0].id; h = h * 31 + Mathf.RoundToInt(e.Progress); break;
                    case BlockType.Crank: h = h * 31 + Mathf.RoundToInt(e.Progress); break;
                    case BlockType.Windmill: h = h * 31 + e.Slots[TurbineSlot].id; h = h * 31 + Mathf.RoundToInt(e.FuelMax * 200f); h = h * 31 + e.Slots[TurbineSlot].wear / 30; break;
                    case BlockType.Quarry: case BlockType.TitaniumQuarry:
                    case BlockType.AdvancedQuarry:
                        var q = e.Quarry;
                        h = h * 31 + q.Cursor; h = h * 31 + q.Layer; h = h * 31 + (int)q.TargetType; h = h * 31 + QuarryFlags(q);
                        h = h * 31 + Mathf.FloorToInt(q.Stroke * 4f);   // a few updates per block mined, the stroke is drawn in between
                        break;
                    case BlockType.FluidTank: h = h * 31 + (int)e.Fluid; h = h * 31 + Mathf.RoundToInt(e.FluidAmount / TankLitres * 128f); break;
                    default: h = h * 31 + (int)e.Fluid; h = h * 31 + (e.Running ? 1 : 0); break;
                }
                return h;
            }
        }

        static int QuarryFlags(Quarry q) => (q.Moving ? 1 : 0) | (q.Complete ? 2 : 0) | (q.Started ? 4 : 0) | (q.Paused ? 8 : 0);

        /// <summary>Host: writes the visible state of machines near 'at' that changed since this friend was last told. The
        /// number of records written.</summary>
        public int WriteLookChanges(Vector3 at, float range, Dictionary<Vector3Int, int> sent, BinaryWriter w)
        {
            int n = 0;
            float r2 = range * range;
            foreach (var e in entities.Values)
            {
                if (!Shows(e) || (e.Pos - at).sqrMagnitude > r2) continue;
                int h = LookHash(e);
                if (sent.TryGetValue(e.Pos, out int old) && old == h) continue;
                sent[e.Pos] = h;
                n++;
                w.Write(e.Pos.x); w.Write(e.Pos.y); w.Write(e.Pos.z);
                w.Write((byte)e.Type);
                if (MachineMotion.Moves(e.Type)) w.Write(Works(e));
                if (MachineMotion.Gauged(e.Type)) w.Write((byte)ChargeOf(e));
                if (SoundManager.Hums(e.Type)) { w.Write((sbyte)SoundManager.LoopFor(e)); continue; }
                if (MachineMotion.Moves(e.Type) && !TellsFluid(e.Type)) continue;
                switch (e.Type)
                {
                    case BlockType.Anvil: w.Write(e.Slots[0].id); w.Write(e.Progress); break;
                    case BlockType.Crank: w.Write(e.Progress); break;
                    case BlockType.Windmill: w.Write(e.Slots[TurbineSlot].id); w.Write(e.Slots[TurbineSlot].wear); w.Write(e.FuelMax); w.Write(e.Facing.x); w.Write(e.Facing.z); break;
                    case BlockType.Quarry: case BlockType.TitaniumQuarry:
                    case BlockType.AdvancedQuarry:
                        var q = e.Quarry;
                        w.Write(q.Cursor); w.Write(q.Layer); w.Write(q.Stroke); w.Write((byte)q.TargetType); w.Write((byte)QuarryFlags(q));
                        break;
                    case BlockType.FluidTank: w.Write((byte)e.Fluid); w.Write(e.FluidAmount); break;
                    default: w.Write((byte)e.Fluid); w.Write(e.Running); break;
                }
            }
            if (sent.Count > 4 * entities.Count + 64) sent.Clear();   // forget machines long gone (they get sent again once)
            return n;
        }

        // ---- a friend's game ------------------------------------------------------------------------------

        /// <summary>A friend's game: pipe items starting (at host time t) and ending.</summary>
        public void ApplyPipeChanges(double t, BinaryReader r)
        {
            int starts = r.ReadUInt16();
            for (int i = 0; i < starts; i++)
            {
                int id = r.ReadInt32();
                ushort item = r.ReadUInt16();
                int seg = r.ReadUInt16();
                float along = r.ReadSingle();
                var path = ReadRoute(r);
                moving.RemoveAll(m => m.NetId == id);
                if (path.Length < 2) continue;
                // Where it is at the moment this game draws (a little behind the host, like everything it moves).
                along += (float)(NetClient.RenderTime - t) * PipeSpeed;
                while (along >= 1f && seg < path.Length - 2) { along -= 1f; seg = Mathf.Min(SkipLinks(path, seg + 1), path.Length - 2); }
                moving.Add(new PipeItem { Stack = new ItemStack { id = item, count = 1 }, Path = path, Seg = seg, T = along, NetId = id });
            }
            int ends = r.ReadUInt16();
            for (int i = 0; i < ends; i++)
            {
                int id = r.ReadInt32();
                moving.RemoveAll(m => m.NetId == id);
            }
        }

        /// <summary>A friend's game: the visible state of n machines.</summary>
        public void ApplyLooks(BinaryReader r, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var pos = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                var type = (BlockType)r.ReadByte();
                entities.TryGetValue(pos, out var e);
                bool here = e != null && e.Type == type;
                bool moves = MachineMotion.Moves(type);
                if (moves)
                {
                    bool busy = r.ReadBoolean();
                    if (here) e.Busy = busy;
                }
                if (MachineMotion.Gauged(type))
                {
                    int charge = r.ReadByte();
                    if (here) e.Charge = charge;
                }
                if (SoundManager.Hums(type))
                {
                    int hum = r.ReadSByte();
                    if (here) e.Hum = hum;
                    continue;
                }
                if (moves && !TellsFluid(type)) continue;
                switch (type)
                {
                    case BlockType.Anvil:
                    {
                        ushort id = r.ReadUInt16();
                        float blows = r.ReadSingle();
                        if (!here) break;
                        ushort before = e.Slots[0].id;
                        bool struck = blows > e.Progress + 0.5f && before == id;
                        bool finished = before != 0 && id != before && Anvil.Plate(before) == (ItemId)id;
                        e.Slots[0] = id == 0 ? default : new ItemStack { id = id, count = 1 };
                        e.Progress = blows;
                        AnvilView.Refresh(e);
                        if ((struck || finished) && e.Workpiece != null) { e.Workpiece.Hit(finished); Sfx.Forge(e.Pos + Vector3.up, finished); }
                        break;
                    }
                    case BlockType.Crank:
                    {
                        float turns = r.ReadSingle();
                        if (!here) break;
                        bool turned = Mathf.RoundToInt(turns) != Mathf.RoundToInt(e.Progress);
                        e.Progress = turns;
                        CrankView.Turned(e);
                        if (turned) Sfx.Mining(BlockType.Grinder, e.Pos + Vector3Int.down, 0.5f);
                        break;
                    }
                    case BlockType.Windmill:
                    {
                        ushort turbine = r.ReadUInt16();
                        int wear = r.ReadInt32();
                        float site = r.ReadSingle();
                        var facing = new Vector3Int(r.ReadInt32(), 0, r.ReadInt32());
                        if (!here) break;
                        e.Slots[TurbineSlot] = turbine == 0 ? default : new ItemStack { id = turbine, count = 1, wear = wear };
                        e.FuelMax = site; e.Facing = facing;
                        break;
                    }
                    case BlockType.Quarry: case BlockType.TitaniumQuarry:
                    case BlockType.AdvancedQuarry:
                    {
                        int cursor = r.ReadInt32(), layer = r.ReadInt32();
                        float stroke = r.ReadSingle();
                        var target = (BlockType)r.ReadByte();
                        int flags = r.ReadByte();
                        if (!here || e.Quarry == null) break;
                        var q = e.Quarry;
                        // It moved on to the next block: the one it was cutting is done (dust and sound; the block itself
                        // arrives with the host's block changes).
                        if ((cursor != q.Cursor || layer != q.Layer) && q.Rig != null && q.TargetType != BlockType.Air) q.Rig.Cut(q.Target, q.TargetType);
                        q.Cursor = cursor; q.Layer = layer; q.Stroke = stroke; q.TargetType = target;
                        q.Moving = (flags & 1) != 0; q.Complete = (flags & 2) != 0; q.Started = (flags & 4) != 0; q.Paused = (flags & 8) != 0;
                        break;
                    }
                    case BlockType.FluidTank:
                    {
                        var fluid = (BlockType)r.ReadByte();
                        float amount = r.ReadSingle();
                        if (!here) break;
                        e.Fluid = fluid; e.FluidAmount = amount;
                        fluidViewDirty = true;
                        break;
                    }
                    default:
                    {
                        var fluid = (BlockType)r.ReadByte();
                        bool running = r.ReadBoolean();
                        if (!here) break;
                        e.Fluid = fluid; e.Running = running;
                        fluidViewDirty = true;
                        break;
                    }
                }
            }
        }

        float lookTimer;

        /// <summary>
        /// A friend's game, every frame: pipe items move on along their routes, a working quarry's stroke goes on between
        /// the host's updates, and (10 times a second) the views the host's machine tick keeps up to date here.
        /// </summary>
        void UpdateFriendView(float dt)
        {
            var itemWorld = VoxelWorld.Instance;
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                var it = moving[i];
                it.T += PipeSpeed * dt * SpeedAt(itemWorld, it.Path[Mathf.Min(it.Seg, it.Path.Length - 1)]);   // gold pipes are faster
                while (it.T >= 1f && it.Seg < it.Path.Length - 1) { it.T -= 1f; it.Seg = SkipLinks(it.Path, it.Seg + 1); }
                if (it.Seg >= it.Path.Length - 1) { moving[i] = moving[moving.Count - 1]; moving.RemoveAt(moving.Count - 1); }   // arrived
            }
            if ((lookTimer -= dt) > 0f) return;
            lookTimer = 0.1f;
            // The normal block stream and join snapshot carry BeaconLit. Clients never run TickOil.
            litBeacons.Clear();
            var world = VoxelWorld.Instance;
            foreach (var e in entities.Values)
            {
                switch (e.Type)
                {
                    case BlockType.BeaconLit: litBeacons.Add(e.Pos); break;
                    case BlockType.Anvil: AnvilView.Refresh(e); break;
                    case BlockType.Crank: CrankView.Refresh(e); break;
                    case BlockType.Windmill: WindmillView.Refresh(e); break;
                    case BlockType.Quarry: case BlockType.TitaniumQuarry:
                    case BlockType.AdvancedQuarry:
                        var q = e.Quarry;
                        if (q == null || world == null) break;
                        if (q.Moving && !q.Complete) q.Stroke = Mathf.Min(q.Stroke + 0.1f, q.StrokeSeconds - 0.01f);
                        q.RefreshRig(Quarry.Loaded(world, e.Pos, q.Forward, q.Span));
                        break;
                    case BlockType.FluidPump:
                    case BlockType.GroundPump:
                    case BlockType.AutoTreeTap:
                    case BlockType.TitaniumExtractor: case BlockType.RubberExtractor:
                        if (e.Running) ReachOf(e);   // the pipes it fills, for drawing the fluid in them
                        break;
                }
            }
            SyncBeacons();
            if (tanksVersion != transportVersion)
            {
                tanksVersion = transportVersion;
                tanks.Clear();
                foreach (var e in entities.Values) if (e.Type == BlockType.FluidTank) tanks.Add(e);
                fluidViewDirty = true;
            }
        }

        // ---- for tests --------------------------------------------------------------------------------------

        /// <summary>Where the first item in a pipe is drawn, if there is one (tests).</summary>
        public bool FirstPipeItem(out Vector3 pos)
        {
            pos = default;
            if (moving.Count == 0) return false;
            var it = moving[0];
            int seg = Mathf.Min(it.Seg, it.Path.Length - 2);
            pos = Vector3.Lerp(it.Path[seg], it.Path[seg + 1], Mathf.Clamp01(it.T)) + Vector3.one * 0.5f;
            return true;
        }

        /// <summary>How much fluid is drawn in pipes and tanks (vertices of that mesh; tests).</summary>
        public int FluidVertices => fluidMesh != null ? fluidMesh.vertexCount : 0;
    }
}
