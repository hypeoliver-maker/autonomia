using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which logs of a tree an axe cuts when it fells it. Felling costs one use of the axe per log. An axe with fewer
    /// uses left than the tree has logs breaks partway: it cuts the trunk from the bottom up, one log per use, and the
    /// rest of the tree stays standing (BlockInteraction.FellTree). So the wood you get always matches the wear.
    /// </summary>
    public static class TreeCut
    {
        /// <summary>Uses left on this tool stack, or int.MaxValue if it never wears out.</summary>
        public static int UsesLeft(ItemStack held)
        {
            if (!held.IsEmpty && held.id == (ushort)ItemId.Chainsaw) return Mathf.FloorToInt(held.ChargeWh / Chainsaw.CutWh + 0.01f);   // one log per charge
            int dur = held.IsEmpty ? 0 : ItemInfo.Durability(held.id);
            return dur <= 0 ? int.MaxValue : Mathf.Max(0, dur - held.wear);
        }

        /// <summary>
        /// The logs cut with this many uses, lowest first: by height, then (at the same height) nearest the foot of the
        /// trunk, so branches go last. logs[0] is the foot (the block the player hit). All of them if uses is enough.
        /// </summary>
        public static List<Vector3Int> Plan(List<Vector3Int> logs, int uses)
        {
            var order = new List<Vector3Int>(logs);
            if (uses >= order.Count) return order;
            var foot = logs[0];
            order.Sort((a, b) =>
            {
                int c = a.y.CompareTo(b.y);
                if (c != 0) return c;
                int da = (a.x - foot.x) * (a.x - foot.x) + (a.z - foot.z) * (a.z - foot.z);
                int db = (b.x - foot.x) * (b.x - foot.x) + (b.z - foot.z) * (b.z - foot.z);
                c = da.CompareTo(db);
                if (c != 0) return c;
                c = a.x.CompareTo(b.x);
                return c != 0 ? c : a.z.CompareTo(b.z);
            });
            order.RemoveRange(Mathf.Max(0, uses), order.Count - Mathf.Max(0, uses));
            return order;
        }
    }
}
