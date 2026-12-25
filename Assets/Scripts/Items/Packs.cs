using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The back slot items (Oliver, 21 Dec 2026). Every number can be changed here.
    /// Jetpack: burns gasoline, hard to steer (momentum). Hoverpack: electric, hangs still in the air, easy to steer.
    /// Battery pack: a tier 1 battery on the back that recharges the player's drills.
    /// </summary>
    public static class PackSettings
    {
        // Jetpack (fuel is stored in the item, in thousandths of a second of thrust)
        public static float JetpackFuelSeconds = 40f;          // how much a full tank holds: seconds of thrust
        public static float JetpackSecondsPerGasoline = 10f;   // 1 gasoline = 10 s, so 4 gasoline fill it
        public static float JetpackThrust = 40f;               // upward acceleration while thrusting (gravity pulls with 28)
        public static float JetpackMaxClimb = 9f;              // fastest it climbs (blocks per second)
        public static float JetpackAirControl = 8f;            // how fast the sideways speed can change in the air: low = momentum
        public static float JetpackSpeedFactor = 1.6f;         // top sideways speed, times walking speed

        // Hoverpack (power is stored in the item like a drill's: Wh, charged in a battery box)
        public static float HoverpackWh = 40f;                 // capacity
        public static float HoverpackW = 1200f;                // power while hovering or climbing: 40 Wh = 2 minutes
        public static float HoverpackClimb = 3.5f;             // Space while hovering
        public static float HoverpackDescend = 3.5f;           // Left Ctrl while hovering

        // Battery pack: the same battery as the battery box (PowerSettings.BatteryWh), worn on the back
        public static float BatteryPackWh => PowerSettings.BatteryWh;
        public static float BatteryPackChargeW = 600f;         // how fast it recharges a drill while worn
    }

    public enum PackKind { None, Jetpack, Hoverpack, BatteryPack }

    /// <summary>What the back slot does: flight fuel and power, drill charging. Runs where the world is run (single player and the host).</summary>
    public static class Packs
    {
        const float Step = 0.25f;   // fuel and power are taken in quarter second steps (one inventory update each, not one per frame)

        public static PackKind KindOf(ItemStack s)
        {
            if (s.IsEmpty) return PackKind.None;
            switch ((ItemId)s.id)
            {
                case ItemId.Jetpack: return PackKind.Jetpack;
                case ItemId.Hoverpack: return PackKind.Hoverpack;
                case ItemId.BatteryPack: return PackKind.BatteryPack;
            }
            return PackKind.None;
        }

        /// <summary>The Wh a pack holds (the hoverpack and battery pack are batteries like the drill: ItemInfo.CapacityWh asks here).</summary>
        public static int CapacityWh(ushort id) =>
            id == (ushort)ItemId.BatteryPack ? Mathf.RoundToInt(PackSettings.BatteryPackWh) :
            id == (ushort)ItemId.Hoverpack ? Mathf.RoundToInt(PackSettings.HoverpackWh) : 0;

        public static float FuelSeconds(ItemStack s) => s.id == (ushort)ItemId.Jetpack ? s.wear / 1000f : 0f;

        /// <summary>Pours gasoline into a worn jetpack (up to max items). False if this is not a jetpack and gasoline.</summary>
        public static bool Refuel(ref ItemStack jetpack, ref ItemStack gasoline, int max)
        {
            if (KindOf(jetpack) != PackKind.Jetpack || gasoline.IsEmpty || gasoline.id != (ushort)ItemId.Gasoline) return false;
            int cap = Mathf.RoundToInt(PackSettings.JetpackFuelSeconds * 1000f), per = Mathf.Max(1, Mathf.RoundToInt(PackSettings.JetpackSecondsPerGasoline * 1000f));
            for (int used = 0; used < max && gasoline.count > 0 && jetpack.wear < cap; used++)
            {
                jetpack.wear = Mathf.Min(cap, jetpack.wear + per);
                gasoline.count--;
            }
            if (gasoline.count <= 0) gasoline = default;
            return true;
        }

        /// <summary>Wh in battery packs carried in the bag (the hoverpack draws on them when its own battery is empty).</summary>
        public static float CarriedWh(PlayerState p)
        {
            float wh = 0f;
            foreach (var s in p.Inventory.Slots) if (s.id == (ushort)ItemId.BatteryPack) wh += s.ChargeWh;
            return wh;
        }

        /// <summary>Can this player's worn pack thrust right now? (jetpack: fuel left; hoverpack: power in it or in a carried battery pack)</summary>
        public static bool CanFly(PlayerState p)
        {
            var pack = p.Equip[(int)EquipSlot.Pack];
            switch (KindOf(pack))
            {
                case PackKind.Jetpack: return pack.wear > 0;
                case PackKind.Hoverpack: return pack.ChargeWh > 0.001f || CarriedWh(p) > 0.001f;
            }
            return false;
        }

        /// <summary>Charge (0..1) and a short text for the HUD and the character screen, or null with no pack worn.</summary>
        public static string Describe(ItemStack pack, out float fraction)
        {
            fraction = 0f;
            switch (KindOf(pack))
            {
                case PackKind.Jetpack:
                    fraction = FuelSeconds(pack) / Mathf.Max(0.01f, PackSettings.JetpackFuelSeconds);
                    return "Jetpack  fuel " + FuelSeconds(pack).ToString("0") + " s";
                case PackKind.Hoverpack:
                    fraction = pack.ChargeWh / Mathf.Max(0.01f, CapacityWh(pack.id));
                    return "Hoverpack  " + pack.ChargeWh.ToString("0.0") + " Wh";
                case PackKind.BatteryPack:
                    fraction = pack.ChargeWh / Mathf.Max(0.01f, CapacityWh(pack.id));
                    return "Battery pack  " + pack.ChargeWh.ToString("0") + " Wh";
            }
            return null;
        }

        /// <summary>
        /// One frame for one player, where the world is run: the pack burns fuel or power for the time they thrusted
        /// (p.Thrusting: the local player's controller, or a friend's pose), and a battery pack recharges their drills.
        /// </summary>
        public static void Tick(PlayerState p, float dt)
        {
            if (p.DevMode) { p.PackClock = 0f; p.ThrustTime = 0f; return; }
            p.PackClock += dt;
            if (p.Thrusting) p.ThrustTime += dt;
            if (p.PackClock < Step) return;
            float span = p.PackClock, thrust = p.ThrustTime;
            p.PackClock = 0f; p.ThrustTime = 0f;
            // Power armor (DeepDark/PowerSuit.cs): with jets in the chestplate it is the suit that flies, not the pack.
            var went = p.Position - p.SuitFeet; went.y = 0f; p.SuitFeet = p.Position;
            bool jets = PowerSuit.Worn(p.Equip, Upgrade.Jets) > 0;
            PowerSuit.Tick(p, span, thrust, went.magnitude > span, Moon.Contains(p.Position));
            if (jets) thrust = 0f;
            ref var pack = ref p.Equip[(int)EquipSlot.Pack];
            switch (KindOf(pack))
            {
                case PackKind.Jetpack:
                    if (thrust > 0f) pack.wear = Mathf.Max(0, pack.wear - Mathf.RoundToInt(thrust * 1000f));
                    break;
                case PackKind.Hoverpack:
                    if (thrust > 0f)
                    {
                        float need = PackSettings.HoverpackW * thrust / 3600f;
                        float own = Mathf.Min(need, pack.ChargeWh);
                        pack.ChargeWh -= own;
                        need -= own;
                        for (int i = 0; i < p.Inventory.Slots.Length && need > 0.0001f; i++)   // then from battery packs in the bag
                        {
                            if (p.Inventory.Slots[i].id != (ushort)ItemId.BatteryPack) continue;
                            float take = Mathf.Min(need, p.Inventory.Slots[i].ChargeWh);
                            p.Inventory.Slots[i].ChargeWh -= take;
                            need -= take;
                        }
                    }
                    break;
                case PackKind.BatteryPack:
                    ChargeTools(p, ref pack, PackSettings.BatteryPackChargeW * span / 3600f);
                    break;
            }
        }

        /// <summary>The battery pack gives up to 'budget' Wh to the drills in the bag, the one in hand first. The same Wh the battery box moves (ChargeWh).</summary>
        static void ChargeTools(PlayerState p, ref ItemStack pack, float budget)
        {
            if (pack.ChargeWh <= 0f) return;
            var slots = p.Inventory.Slots;
            int sel = p.Inventory.Selected;
            for (int k = -1; k < slots.Length && budget > 0f && pack.ChargeWh > 0f; k++)
            {
                int i = k < 0 ? sel : k;
                if (k >= 0 && i == sel) continue;
                if (slots[i].IsEmpty || !ItemInfo.IsPoweredTool(slots[i].id) || KindOf(slots[i]) != PackKind.None || slots[i].id == (ushort)ItemId.Hoverpack) continue;
                float room = ItemInfo.CapacityWh(slots[i]) - slots[i].ChargeWh;
                float give = Mathf.Min(Mathf.Min(room, budget), pack.ChargeWh);
                if (give <= 0f) continue;
                slots[i].ChargeWh += give;
                pack.ChargeWh -= give;
                budget -= give;
            }
            for (int i = 0; i < 3 && budget > 0f && pack.ChargeWh > 0f; i++)   // and the power armor on your body
            {
                ref var worn = ref p.Equip[i];
                if (!PowerSuit.IsArmor(worn.id)) continue;
                float give = Mathf.Min(Mathf.Min(PowerSuit.CapacityWh(worn) - worn.ChargeWh, budget), pack.ChargeWh);
                if (give <= 0f) continue;
                worn.ChargeWh += give; pack.ChargeWh -= give; budget -= give;
            }
        }
    }
}
