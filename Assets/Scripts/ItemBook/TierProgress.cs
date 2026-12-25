using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// How far the world has got (Oliver, 25 Dec 2026). Collecting the first stone of a tier opens that whole tier, and every
    /// tier before it, for everyone in the world. The host (or the player alone) watches everyone's pockets and tells the
    /// friends (NetServer.SendTier). Saved with the world.
    /// </summary>
    public static class TierProgress
    {
        /// <summary>The highest tier opened, 0 to 4.</summary>
        public static int Reached { get; private set; }

        static float nextLook;

        public static void Load(SaveData d)
        {
            nextLook = 0f;
            Reached = d.tierReached > 0 ? Mathf.Min(d.tierReached - 1, ItemCatalog.Tiers - 1) : FromOldSave(d);
        }

        public static void Store(SaveData d) => d.tierReached = Reached + 1;   // 0 in a save = from before there were tiers to open

        /// <summary>A joined friend hears from the host that a tier has opened.</summary>
        public static void Hear(int tier)
        {
            if (tier <= Reached) return;
            Reached = tier;
            GameManager.Instance?.ShowToast(Notice(tier));
        }

        static string Notice(int tier) => "Tier " + tier + " unlocked";

        /// <summary>Called every frame by the game that owns the world.</summary>
        public static void Watch(GameManager gm)
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.5f;
            Check(gm);
        }

        public static void Check(GameManager gm)
        {
            var me = gm.Local;
            int tier = Best(Best(Best(Best(0, me.Inventory.Slots), me.Grid2), me.Grid3), Best(0, me.Grid5) > 0 ? me.Grid5 : me.Grid4);
            tier = Mathf.Max(tier, ItemCatalog.StoneTier(me.Held.id));
            var server = NetServer.Instance;
            if (server != null)
                foreach (var p in server.Players)
                    if (p.Welcomed) tier = Mathf.Max(Best(tier, p.Inventory.Slots), ItemCatalog.StoneTier(p.Held.id));
            if (tier <= Reached) return;
            Reached = tier;
            gm.ShowToast(Notice(tier));
            server?.SendTier(tier);
        }

        static int Best(int tier, ItemStack[] stacks)
        {
            if (stacks == null) return tier;
            foreach (var st in stacks) if (!st.IsEmpty) tier = Mathf.Max(tier, ItemCatalog.StoneTier(st.id));
            return tier;
        }

        // A world from before this: open what its players and machines show they have already reached. Plain crates are left
        // out, the world fills some of those with loot itself.
        static int FromOldSave(SaveData d)
        {
            int tier = 0;
            void Own(ItemStack[] stacks)
            {
                if (stacks == null) return;
                foreach (var st in stacks) if (!st.IsEmpty) tier = Mathf.Max(tier, ItemCatalog.TierOf(st.id));
            }
            Own(d.items); Own(d.equip); Own(d.pendingReturns?.ToArray());
            if (d.players != null)
                foreach (var p in d.players) { Own(p.items); Own(p.equip); Own(p.pendingReturns); }
            if (d.machines != null)
                foreach (var m in d.machines)
                {
                    if ((BlockType)m.type == BlockType.Crate) continue;
                    tier = Mathf.Max(tier, ItemCatalog.TierOf(m.type));
                    Own(m.slots);
                }
            return Mathf.Min(tier, ItemCatalog.Tiers - 1);
        }
    }
}
