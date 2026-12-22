using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The tier 2 pipes (Oliver, 22 Dec 2026), made after the pipes of BuildCraft:
    ///  - valve pipe: items only go through one way (a flow direction you set), like BuildCraft's iron pipe;
    ///  - sorting pipe: a filter for each of its six sides, like the diamond pipe: an item only leaves through a side whose
    ///    filter has it, and an item nobody claims leaves through the sides with an empty filter;
    ///  - gold pipe: items move 2.5 times as fast (BuildCraft's gold pipe);
    ///  - teleport pipe: two with the same number (1 to 999) are joined however far apart they are, in the item network;
    ///  - teleport power cable: the same, in the power grid (Machines.cs RebuildNetworks).
    /// The pipes are plain cells in the item pipe index (ItemTransport.cs); the valve, sorting and teleport pipes also have a
    /// block entity that keeps their facing, filters or number, and a small panel (Machines/PipeUI.cs).
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>Items a sorting pipe's filter holds for one side.</summary>
        public const int FilterSlots = 9;
        public const int MaxChannel = 999;
        /// <summary>How many times faster than a normal pipe a gold pipe moves items.</summary>
        public const float GoldPipeSpeed = 2.5f;

        public static bool IsTeleport(BlockType t) => t == BlockType.TeleportPipe || t == BlockType.TeleportCable;

        /// <summary>Pipes that keep their own settings in a block entity.</summary>
        public static bool IsPipeEntity(BlockType t) => t == BlockType.ValvePipe || t == BlockType.SortingPipe || IsTeleport(t);

        // ---- teleport pipes -------------------------------------------------------------------------

        readonly Dictionary<long, List<BlockEntity>> linkGroups = new Dictionary<long, List<BlockEntity>>();
        bool linksDirty = true;

        static long LinkKey(BlockType t, int channel) => (long)t * 1000000L + channel;

        void RebuildLinks()
        {
            linksDirty = false;
            linkGroups.Clear();
            foreach (var e in entities.Values)
            {
                if (!IsTeleport(e.Type) || e.Channel <= 0) continue;
                long key = LinkKey(e.Type, e.Channel);
                if (!linkGroups.TryGetValue(key, out var list)) linkGroups[key] = list = new List<BlockEntity>(2);
                list.Add(e);
            }
        }

        /// <summary>The other teleport pipe (or cable) on the same number, or null while there is none.</summary>
        public BlockEntity PartnerOf(BlockEntity e)
        {
            if (e == null || e.Channel <= 0 || !IsTeleport(e.Type)) return null;
            if (linksDirty) RebuildLinks();
            if (!linkGroups.TryGetValue(LinkKey(e.Type, e.Channel), out var list)) return null;
            foreach (var o in list) if (o != e) return o;
            return null;
        }

        /// <summary>How many teleport pipes of this kind (other than 'except') already use the number.</summary>
        public int OnChannel(BlockType type, int channel, BlockEntity except)
        {
            if (linksDirty) RebuildLinks();
            if (channel <= 0 || !linkGroups.TryGetValue(LinkKey(type, channel), out var list)) return 0;
            int n = 0;
            foreach (var o in list) if (o != except) n++;
            return n;
        }

        /// <summary>Is this teleport pipe joined to another one right now? (A joined friend's game reads what the host sent.)</summary>
        public bool Linked(BlockEntity e) => Net.IsClient ? e.Mode == 1 : PartnerOf(e) != null;

        // ---- sorting pipes --------------------------------------------------------------------------

        /// <summary>Index of a side in Sides (+x, -x, +y, -y, +z, -z), -1 if d is not a unit step.</summary>
        public static int SideIndex(Vector3Int d)
        {
            for (int i = 0; i < Sides.Length; i++) if (Sides[i] == d) return i;
            return -1;
        }

        /// <summary>The label of a side for the sorting pipe panel: north is +z, as on the map.</summary>
        public static readonly string[] SideNames = { "East", "West", "Up", "Down", "North", "South" };

        /// <summary>
        /// May this item leave a sorting pipe through side d? A side whose filter lists the item lets it out; a side with a
        /// filter that does not list it does not; a side with no filter takes whatever no other side claims.
        /// </summary>
        public static bool PassesSide(BlockEntity sorter, Vector3Int d, ushort item)
        {
            int side = SideIndex(d);
            if (side < 0) return false;
            var f = sorter.Filter;
            if (f == null || f.Length < 6 * FilterSlots) return true;
            bool any = false;
            for (int i = 0; i < FilterSlots; i++)
            {
                int id = f[side * FilterSlots + i];
                if (id == item) return true;
                if (id != 0) any = true;
            }
            if (any) return false;   // a filter that does not list it
            for (int i = 0; i < f.Length; i++)
                if (f[i] == item && i / FilterSlots != side) return false;   // another side claims it
            return true;
        }

        // ---- speed and hops -------------------------------------------------------------------------

        /// <summary>How many times PipeSpeed an item moves in this cell (gold pipes are faster).</summary>
        public static float SpeedAt(VoxelWorld world, Vector3Int cell) =>
            world != null && world.GetBlock(cell.x, cell.y, cell.z) == BlockType.GoldPipe ? GoldPipeSpeed : 1f;

        /// <summary>
        /// An item that reaches cell number seg of its path and finds the next cell is not next to it (a teleport pipe to the
        /// pipe it is joined to) arrives there at once. Returns the index it carries on from.
        /// </summary>
        public static int SkipLinks(Vector3Int[] path, int seg)
        {
            while (seg < path.Length - 1 && (path[seg + 1] - path[seg]).sqrMagnitude > 1) seg++;
            return seg;
        }

        // ---- settings from the panels ---------------------------------------------------------------

        public const int PipeChannel = 0, PipeFilter = 1, PipeTurn = 2, PipeMode = 3;

        /// <summary>The next flow direction after d (a turn button: east, west, up, down, north, south, ...).</summary>
        public static Vector3Int NextFacing(Vector3Int d) => Sides[(Mathf.Max(-1, SideIndex(d)) + 1) % Sides.Length];

        /// <summary>
        /// A pipe panel changed something (the host does this, also for a friend's click). what: PipeChannel (arg = number),
        /// PipeFilter (arg = slot 0..53, value = item id, 0 clears), PipeTurn (valve pipe and item pump), PipeMode (item pump: arg 0 on, 1 off).
        /// False if the change is refused (a number that already has two pipes, or the wrong block).
        /// </summary>
        public bool SetPipe(BlockEntity e, int what, int arg, float value)
        {
            if (e == null) return false;
            switch (what)
            {
                case PipeChannel:
                    if (!IsTeleport(e.Type) || arg < 0 || arg > MaxChannel) return false;
                    if (arg > 0 && OnChannel(e.Type, arg, e) >= 2) return false;   // two pipes only: a third would be a crossed line
                    e.Channel = arg;
                    linksDirty = true;
                    networksDirty = true;
                    transportVersion++;
                    return true;
                case PipeFilter:
                    if (e.Type != BlockType.SortingPipe || arg < 0 || arg >= 6 * FilterSlots) return false;
                    if (e.Filter == null || e.Filter.Length != 6 * FilterSlots) e.Filter = new int[6 * FilterSlots];
                    e.Filter[arg] = Mathf.Clamp(Mathf.RoundToInt(value), 0, ushort.MaxValue);
                    return true;
                case PipeTurn:
                    if (e.Type != BlockType.ValvePipe && e.Type != BlockType.ItemPump) return false;
                    e.Facing = NextFacing(e.Facing);
                    e.Job = null;
                    e.Retry = 0f;
                    VoxelWorld.Instance?.MarkChanged(e.Pos.x, e.Pos.y, e.Pos.z);   // the arms or the front are drawn by the mesher
                    transportVersion++;
                    return true;
                case PipeMode:
                    if (e.Type != BlockType.ItemPump) return false;
                    e.Mode = arg == 0 ? 0 : 1;
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The way a new valve pipe or item pump faces when a player puts it down. A pump has its back against the block it was
        /// placed on if that block gives items (a crate, a machine), so it sends out of the other side; anything else faces the way
        /// the player looks (the nearest of the six directions).
        /// </summary>
        public static Vector3Int PlaceFacing(BlockType type, Vector3Int at, Vector3Int hit, Vector3 look)
        {
            var d = at - hit;
            if (type == BlockType.ItemPump && d.sqrMagnitude == 1 && PipeRouting.OutputStart(Instance != null && VoxelWorld.Instance != null ?
                    VoxelWorld.Instance.GetBlock(hit.x, hit.y, hit.z) : BlockType.Air) >= 0) return d;
            float ax = Mathf.Abs(look.x), ay = Mathf.Abs(look.y), az = Mathf.Abs(look.z);
            if (ax >= ay && ax >= az) return look.x > 0 ? Vector3Int.right : Vector3Int.left;
            if (ay >= az) return look.y > 0 ? Vector3Int.up : Vector3Int.down;
            return look.z > 0 ? new Vector3Int(0, 0, 1) : new Vector3Int(0, 0, -1);
        }

        /// <summary>The number of a teleport pipe at pos (the mesher and the outline read it without making an entity).</summary>
        public int ChannelAt(Vector3Int pos) => entities.TryGetValue(pos, out var e) ? e.Channel : 0;
    }
}
