namespace Autonomia
{
    /// <summary>
    /// Balance numbers from Oliver's balance pass (19 Dec 2026), in one place. Change them here; no other code needs
    /// to change. World numbers (flint, stone pebbles) only affect chunks that are generated after the change.
    /// Ore amounts (tin in caves included) live in Assets/Resources/OreSettings.asset (Nature/OreSettings.cs).
    /// </summary>
    public static class BalanceSettings
    {
        // ---- flint (World/WorldGenerator.cs ScatterPebbles) -------------------------------------------
        /// <summary>
        /// Flint lying by the water: the chance per dry shore column, out of 8000, right at a lake or pond (rivers get
        /// FlintRiverShare of it, and it fades to nothing FlintReach blocks from the water). Was 400; cut by a third.
        /// </summary>
        public static float FlintChance = 268f;
        public static float FlintRiverShare = 0.5f;

        // ---- stone pebbles (World/WorldGenerator.cs ScatterPebbles) -------------------------------------
        /// <summary>
        /// Stone pebbles on the shore of rivers and lakes (dry land next to the water, never in it): the chance per
        /// column, out of 8000, right at the water's edge, fading to nothing StonePebbleReach blocks away.
        /// Picking one up (or breaking it) gives one soft stone.
        /// </summary>
        public static float StonePebbleChance = 320f;
        public static int StonePebbleReach = 4;

        // ---- sticks (Items/Mining.cs and Player/BlockInteraction.cs) ------------------------------------
        /// <summary>Chance a leaf block you break by hand drops a stick. Was 40/256 (about 15.6%); cut by 90%.</summary>
        public static float LeafStickChance = 0.0156f;
        /// <summary>Chance each leaf block of a felled tree drops a stick. Was 40/256 (about 15.6%); cut by 90%.</summary>
        public static float FelledTreeStickChance = 0.0156f;

        // ---- tool durability (Items/Items.cs ItemInfo.Durability) ---------------------------------------
        /// <summary>Uses before a flint axe breaks. Felling costs one use per log, so a partly used axe cuts only part of a tree.</summary>
        public static int FlintAxeDurability = 30;
        /// <summary>Uses before an iron pickaxe breaks.</summary>
        public static int IronPickaxeDurability = 120;
    }
}
