using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum Upgrade { Battery, Plating, Saving, NightSight, Oxygen, Shield, Jets, Strength, Servos, Digging, Damage, Wide, Vein, Punch }

    /// <summary>One upgrade of one piece: what it does and what each level costs.</summary>
    public sealed class SuitUpgrade
    {
        public Upgrade Kind;
        public string Name, Does;
        /// <summary>Only a few of these can be switched on at once (PowerSuit.ClawFits).</summary>
        public bool Special;
        public (ushort id, int n)[][] Costs;
        public int Max => Costs.Length;
    }

    /// <summary>
    /// Power armor and the power claw (Oliver, 25 Dec 2026), upgraded piece by piece at a power armor workbench like the Modular
    /// Powersuits mod. Making a piece is quick; the upgrades are the long road: the first two levels take tier 2 material, the
    /// third silver and titanium, the fourth tungsten and diamond, the fifth metal from the moon. Which upgrades a piece has is
    /// in ItemStack.mods: three bits for the level of each, and from bit 24 which specials are switched on.
    /// Every piece has its own battery; the suit's machines draw on all of them together. Every number is in this file or in DeepSettings.
    /// </summary>
    public static class PowerSuit
    {
        // ---- what the levels give ---------------------------------------------------------------------------------------------
        static readonly int[] BaseDefence = { 12, 21, 17 };        // helmet, chestplate, greaves, without any plating: 50 (Kelvar 44, advanced Kelvar 53); with all of it 80
        public static int PlatingDefence = 2;                      // each level, on each piece
        public static float BatteryMore = 0.6f;                    // each level: this share of the first battery on top
        public static float SavingEach = 0.10f;                    // each level: this much less power for what the piece does
        public static float ShieldEach = 0.08f, ShieldWh = 2.5f;   // share of every hit the shield takes, and what one half heart of it costs
        public static float JetsW = 4000f, JetsAfter = 0.25f, JetsClimb = 7.5f, JetsClimbMore = 1.2f, JetsThrust = 42f, JetsControl = 30f, JetsPace = 1.5f, JetsPaceMore = 0.15f;
        public static float GlideSink = 2.2f, GlidePace = 2.1f;    // from level 2: crouch in the air
        public static float StrengthEach = 0.10f;                  // more damage with whatever you hit with
        public static float PaceEach = 0.05f, JumpEach = 0.45f, FallEach = 1.5f, ServosW = 60f;   // speed, blocks a second up at a jump, blocks further you can fall
        public static float NightW = 150f;
        public static readonly float[] NightLevels = { 0f, 0.34f, 0.46f, 0.58f };   // how bright the dark gets, 1 = day

        public static float ClawBaseSpeed = 1.35f, ClawSpeedEach = 0.22f;   // times the diamond drill
        public static float ClawHitWh = 1.5f;
        public static int ClawDigWh = 3;                           // one block, like the diamond drill
        public static int ClawDamage = 22, ClawDamageEach = 4, ClawEmpty = 4;
        public static int ClawFits = 2;                            // specials on at once
        public static readonly int[] VeinBlocks = { 0, 12, 24, 48 };
        public static readonly int[] PunchDamage = { 0, 35, 55, 85 };
        public static float PunchWh = 12f, PunchReach = 4.5f, PunchPush = 14f, PunchEvery = 2f, PunchStamina = 18f;

        // ---- what they cost ---------------------------------------------------------------------------------------------------
        static (ushort, int) A(ItemId id, int n) => ((ushort)id, n);
        static (ushort, int)[] C(params (ushort, int)[] all) => all;

        static SuitUpgrade Battery() => new SuitUpgrade { Kind = Upgrade.Battery, Name = "Bigger battery", Does = "Holds 60% of its first charge more", Costs = new[] {
            C(A(ItemId.LithiumCell, 2), A(ItemId.GoldCoil, 2)), C(A(ItemId.LithiumCell, 4), A(ItemId.PowerCore, 1)),
            C(A(ItemId.LithiumCell, 6), A(ItemId.SilverCoil, 4)), C(A(ItemId.LithiumCell, 10), A(ItemId.SilverCircuit, 3), A(ItemId.TitaniumCoil, 4)),
            C(A(ItemId.HeliumCell, 6), A(ItemId.PlatinumPlate, 6), A(ItemId.LuniteCrystal, 4)) } };
        static SuitUpgrade Saving() => new SuitUpgrade { Kind = Upgrade.Saving, Name = "Better wiring", Does = "Uses 10% less power", Costs = new[] {
            C(A(ItemId.GoldCoil, 3), A(ItemId.IndustrialCircuit, 2)), C(A(ItemId.GoldCoil, 6), A(ItemId.AdvancedIndustrialCircuit, 1)),
            C(A(ItemId.SilverCoil, 4), A(ItemId.SilverWire, 8)), C(A(ItemId.SilverCircuit, 4), A(ItemId.SilverCoil, 8)),
            C(A(ItemId.SilverProcessor, 1), A(ItemId.PlatinumPlate, 8)) } };
        static SuitUpgrade Plating() => new SuitUpgrade { Kind = Upgrade.Plating, Name = "Heavier plating", Does = "+2 defence", Costs = new[] {
            C(A(ItemId.BauxitePlate, 6), A(ItemId.HeavyCompressedCarbon, 2)), C(A(ItemId.BauxitePlate, 10), A(ItemId.HeavyCompressedCarbon, 6)),
            C(A(ItemId.TitaniumPlate, 6), A(ItemId.HeavyCompressedCarbon, 6)), C(A(ItemId.TungstenCarbide, 6), A(ItemId.TitaniumPlate, 6)),
            C(A(ItemId.IridiumPlate, 6), A(ItemId.TungstenCarbide, 8)) } };

        static readonly SuitUpgrade[] helmet =
        {
            Battery(), Saving(), Plating(),
            new SuitUpgrade { Kind = Upgrade.NightSight, Name = "Night vision", Does = "Lights up caves and the night for you (key V)\nIt sees nothing in the hard stone", Costs = new[] {
                C(A(ItemId.AdvancedIndustrialCircuit, 2), A(ItemId.SiliconWafer, 4)), C(A(ItemId.SilverCircuit, 2), A(ItemId.SilverPlate, 4)), C(A(ItemId.SilverProcessor, 1), A(ItemId.Diamond, 2)) } },
            new SuitUpgrade { Kind = Upgrade.Oxygen, Name = "Oxygen", Does = "Air on the moon, as long as there is power\nEach further level uses a quarter less", Costs = new[] {
                C(A(ItemId.TitaniumPlate, 6), A(ItemId.SilverCircuit, 2), A(ItemId.Rubber, 8)), C(A(ItemId.PlatinumPlate, 4), A(ItemId.SilverCircuit, 4)), C(A(ItemId.LuniteCrystal, 6), A(ItemId.PlatinumPlate, 8)) } },
        };
        static readonly SuitUpgrade[] chest =
        {
            Battery(), Saving(), Plating(),
            new SuitUpgrade { Kind = Upgrade.Jets, Name = "Jets", Does = "Hold Space in the air to climb\nFrom level 2: hold the crouch key in the air to glide\nThen stronger", Costs = new[] {
                C(A(ItemId.Motor, 4), A(ItemId.PowerCore, 1), A(ItemId.BauxiteCasing, 4)), C(A(ItemId.CarbonFiber, 12), A(ItemId.Servo, 2)),
                C(A(ItemId.TitaniumPlate, 6), A(ItemId.SilverCoil, 4)), C(A(ItemId.TungstenPlate, 6), A(ItemId.SilverCircuit, 4)), C(A(ItemId.LuniteCrystal, 8), A(ItemId.IridiumPlate, 4)) } },
            new SuitUpgrade { Kind = Upgrade.Shield, Name = "Energy shield", Does = "Takes 8% more off every hit, for power", Costs = new[] {
                C(A(ItemId.Sapphire, 6), A(ItemId.AdvancedIndustrialCircuit, 2)), C(A(ItemId.Sapphire, 12), A(ItemId.PowerCore, 1)),
                C(A(ItemId.SilverCircuit, 3), A(ItemId.Diamond, 2)), C(A(ItemId.SilverProcessor, 1), A(ItemId.Diamond, 6)), C(A(ItemId.LuniteCrystal, 12), A(ItemId.SilverProcessor, 2)) } },
            new SuitUpgrade { Kind = Upgrade.Strength, Name = "Arm motors", Does = "10% more damage with any weapon", Costs = new[] {
                C(A(ItemId.Servo, 2)), C(A(ItemId.Servo, 4), A(ItemId.GoldGear, 4)), C(A(ItemId.TitaniumPlate, 6), A(ItemId.Servo, 4)),
                C(A(ItemId.TungstenCarbide, 6), A(ItemId.SilverCoil, 6)), C(A(ItemId.IridiumPlate, 6), A(ItemId.Servo, 8)) } },
        };
        static readonly SuitUpgrade[] legs =
        {
            Battery(), Saving(), Plating(),
            new SuitUpgrade { Kind = Upgrade.Servos, Name = "Leg motors", Does = "Faster, higher jumps, and you can fall further", Costs = new[] {
                C(A(ItemId.Servo, 2)), C(A(ItemId.Servo, 4), A(ItemId.GoldGear, 4)), C(A(ItemId.Servo, 4), A(ItemId.TitaniumPlate, 6)),
                C(A(ItemId.TungstenPlate, 6), A(ItemId.SilverCoil, 6)), C(A(ItemId.PlatinumPlate, 8), A(ItemId.LuniteCrystal, 6)) } },
        };
        static readonly SuitUpgrade[] claw =
        {
            Battery(), Saving(),
            new SuitUpgrade { Kind = Upgrade.Digging, Name = "Faster digging", Does = "Digs 22% faster than at first", Costs = new[] {
                C(A(ItemId.TitaniumPlate, 4), A(ItemId.Servo, 2)), C(A(ItemId.TungstenPlate, 4), A(ItemId.Servo, 2)), C(A(ItemId.TungstenBlade, 3), A(ItemId.SilverCoil, 4)),
                C(A(ItemId.Diamond, 8), A(ItemId.TungstenBlade, 4)), C(A(ItemId.IridiumPlate, 8), A(ItemId.Diamond, 10)) } },
            new SuitUpgrade { Kind = Upgrade.Damage, Name = "Sharper blades", Does = "+2 hearts of damage", Costs = new[] {
                C(A(ItemId.TitaniumPlate, 4), A(ItemId.TungstenPlate, 2)), C(A(ItemId.TungstenCarbide, 4)), C(A(ItemId.TungstenCarbide, 6), A(ItemId.Diamond, 3)),
                C(A(ItemId.Diamond, 8), A(ItemId.SilverCircuit, 4)), C(A(ItemId.IridiumPlate, 8), A(ItemId.LuniteCrystal, 6)) } },
            new SuitUpgrade { Kind = Upgrade.Wide, Special = true, Name = "Wide cut", Does = "Digs 3 x 3 (key R)\nLevel 2 also digs the 3 x 4 tunnel", Costs = new[] {
                C(A(ItemId.TungstenBlade, 4), A(ItemId.SilverCircuit, 2)), C(A(ItemId.TungstenBlade, 6), A(ItemId.SilverProcessor, 1)) } },
            new SuitUpgrade { Kind = Upgrade.Vein, Special = true, Name = "Vein digging", Does = "Takes a whole vein of ore at once (key R)\n12 blocks, then 24, then 48", Costs = new[] {
                C(A(ItemId.SilverCircuit, 4), A(ItemId.Diamond, 3)), C(A(ItemId.SilverProcessor, 1), A(ItemId.TungstenBlade, 4)), C(A(ItemId.SilverProcessor, 2), A(ItemId.PlatinumPlate, 8)) } },
            new SuitUpgrade { Kind = Upgrade.Punch, Special = true, Name = "Power punch", Does = "Right click: a blow that throws back everything in front of you", Costs = new[] {
                C(A(ItemId.PowerCore, 2), A(ItemId.TungstenPlate, 4)), C(A(ItemId.PowerCore, 3), A(ItemId.SilverCircuit, 4)), C(A(ItemId.LuniteCrystal, 10), A(ItemId.TungstenCarbide, 8)) } },
        };
        static readonly SuitUpgrade[] nothing = new SuitUpgrade[0];

        /// <summary>The upgrades a piece can have. A save knows them by their place in the list, so new ones go last (eight at most).</summary>
        public static SuitUpgrade[] Upgrades(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.PowerHelmet: return helmet;
                case ItemId.PowerChestplate: return chest;
                case ItemId.PowerGreaves: return legs;
                case ItemId.PowerClaw: return claw;
                default: return nothing;
            }
        }

        // ---- asking a piece --------------------------------------------------------------------------------------------------

        public static bool IsArmor(ushort id) => id >= (ushort)ItemId.PowerHelmet && id <= (ushort)ItemId.PowerGreaves;
        public static bool IsPart(ushort id) => id >= (ushort)ItemId.PowerHelmet && id <= (ushort)ItemId.PowerClaw;
        public static bool IsClaw(ushort id) => id == (ushort)ItemId.PowerClaw;

        public static int Level(ItemStack st, int index) => index < 0 || index > 7 ? 0 : st.mods >> index * 3 & 7;
        public static int Level(ItemStack st, Upgrade kind)
        {
            var all = Upgrades(st.id);
            for (int i = 0; i < all.Length; i++) if (all[i].Kind == kind) return Level(st, i);
            return 0;
        }
        /// <summary>The level, or 0 while it is a special that is switched off.</summary>
        public static int Working(ItemStack st, Upgrade kind)
        {
            var all = Upgrades(st.id);
            for (int i = 0; i < all.Length; i++) if (all[i].Kind == kind) return all[i].Special && !On(st, i) ? 0 : Level(st, i);
            return 0;
        }
        public static bool On(ItemStack st, int index) => (st.mods >> 24 + index & 1) != 0;
        public static int SpecialsOn(ItemStack st) { int n = 0; for (int i = 0; i < 8; i++) if (On(st, i)) n++; return n; }

        public static int BaseWh(ushort id) => IsClaw(id) ? DeepSettings.ClawBaseWh : IsArmor(id) ? DeepSettings.SuitBaseWh : 0;
        public static int CapacityWh(ItemStack st) => Mathf.RoundToInt(BaseWh(st.id) * (1f + BatteryMore * Level(st, Upgrade.Battery)));
        /// <summary>What a watt-hour of work costs this piece with its wiring.</summary>
        public static float Thrift(ItemStack st) => 1f - SavingEach * Level(st, Upgrade.Saving);

        public static int Defence(ItemStack st) => !IsArmor(st.id) ? 0 : BaseDefence[st.id - (ushort)ItemId.PowerHelmet] + PlatingDefence * Level(st, Upgrade.Plating);

        // ---- buying --------------------------------------------------------------------------------------------------------------

        public static bool CanPay(Inventory bag, (ushort id, int n)[] cost)
        {
            foreach (var c in cost) if (bag.CountOf(c.id) < c.n) return false;
            return true;
        }

        static void Pay(Inventory bag, (ushort id, int n)[] cost)
        {
            foreach (var c in cost)
            {
                int left = c.n;
                for (int i = 0; i < bag.Slots.Length && left > 0; i++)
                {
                    if (bag.Slots[i].id != c.id || bag.Slots[i].count <= 0) continue;
                    int take = Mathf.Min(left, bag.Slots[i].count);
                    bag.Slots[i].count -= take; left -= take;
                    if (bag.Slots[i].count <= 0) bag.Slots[i] = default;
                }
            }
        }

        /// <summary>The next level of an upgrade, paid from the bag (free: developer mode). A new special is switched on if there is room.</summary>
        public static bool Buy(ref ItemStack st, int index, Inventory bag, bool free)
        {
            var all = Upgrades(st.id);
            if (index < 0 || index >= all.Length) return false;
            int level = Level(st, index);
            if (level >= all[index].Max || !free && !CanPay(bag, all[index].Costs[level])) return false;
            if (!free) Pay(bag, all[index].Costs[level]);
            st.mods += 1 << index * 3;
            if (level == 0 && all[index].Special && SpecialsOn(st) < ClawFits) st.mods |= 1 << 24 + index;
            return true;
        }

        /// <summary>Switches a special on or off. False if too many are on already.</summary>
        public static bool Switch(ref ItemStack st, int index)
        {
            var all = Upgrades(st.id);
            if (index < 0 || index >= all.Length || !all[index].Special || Level(st, index) == 0) return false;
            if (!On(st, index) && SpecialsOn(st) >= ClawFits) return false;
            st.mods ^= 1 << 24 + index;
            return true;
        }

        // ---- the whole suit --------------------------------------------------------------------------------------------------------

        static ItemStack At(ItemStack[] equip, EquipSlot slot) => equip != null && equip.Length > (int)slot ? equip[(int)slot] : default;

        /// <summary>The level of an upgrade on what is worn, 0 when the suit has no power left.</summary>
        public static int Worn(ItemStack[] equip, Upgrade kind)
        {
            if (equip == null) return 0;
            int best = 0;
            for (int i = 0; i < 3 && i < equip.Length; i++) if (IsArmor(equip[i].id)) best = Mathf.Max(best, Level(equip[i], kind));
            return best > 0 && Charge(equip) > 0.01f ? best : 0;
        }

        public static bool Wearing(ItemStack[] equip) => IsArmor(At(equip, EquipSlot.Head).id) || IsArmor(At(equip, EquipSlot.Torso).id) || IsArmor(At(equip, EquipSlot.Legs).id);

        public static float Charge(ItemStack[] equip)
        {
            float wh = 0f;
            for (int i = 0; equip != null && i < 3 && i < equip.Length; i++) if (IsArmor(equip[i].id)) wh += equip[i].ChargeWh;
            return wh;
        }

        public static float Capacity(ItemStack[] equip)
        {
            float wh = 0f;
            for (int i = 0; equip != null && i < 3 && i < equip.Length; i++) if (IsArmor(equip[i].id)) wh += CapacityWh(equip[i]);
            return wh;
        }

        /// <summary>Takes power for what the piece in this slot does: from its own battery first, then from the others. Returns what there was of it, 0 to 1.</summary>
        public static float Draw(ItemStack[] equip, EquipSlot slot, float wh)
        {
            if (equip == null || wh <= 0f) return 1f;
            float need = wh * Thrift(At(equip, slot)), asked = need;
            for (int k = -1; k < 3 && need > 0.00001f; k++)
            {
                int i = k < 0 ? (int)slot : k;
                if (i >= equip.Length || !IsArmor(equip[i].id)) continue;
                float take = Mathf.Min(need, equip[i].ChargeWh);
                if (take <= 0f) continue;
                // Rounded to whole milliwatt-hours: so very small sips still count.
                equip[i].wear = Mathf.Max(0, equip[i].wear - Mathf.Max(1, Mathf.RoundToInt(take * 1000f)));
                need -= take;
            }
            return asked <= 0f ? 1f : Mathf.Clamp01(1f - need / asked);
        }

        /// <summary>What the shield leaves of a hit that got through the armor. Uses power.</summary>
        public static int Shielded(int points, ItemStack[] equip)
        {
            int level = Worn(equip, Upgrade.Shield);
            if (points <= 1 || level == 0) return points;
            int taken = Mathf.Clamp(Mathf.RoundToInt(points * ShieldEach * level), 1, points - 1);
            Draw(equip, EquipSlot.Torso, taken * ShieldWh);
            return points - taken;
        }

        public static float Pace(ItemStack[] equip) => 1f + PaceEach * Worn(equip, Upgrade.Servos);
        public static float Jump(ItemStack[] equip) => JumpEach * Worn(equip, Upgrade.Servos);
        public static float SafeFall(ItemStack[] equip) => FallEach * Worn(equip, Upgrade.Servos);
        public static float Strength(ItemStack[] equip) => 1f + StrengthEach * Worn(equip, Upgrade.Strength);

        /// <summary>One step for one player, where the world is run. flew: seconds with the jets on, walked: seconds on the move.</summary>
        public static void Tick(PlayerState p, float span, float flew, bool walked, bool onMoon)
        {
            var eq = p.Equip;
            if (!Wearing(eq)) return;
            if (flew > 0f && Worn(eq, Upgrade.Jets) > 0) Draw(eq, EquipSlot.Torso, JetsW * flew / 3600f);
            if (walked && Worn(eq, Upgrade.Servos) > 0) Draw(eq, EquipSlot.Legs, ServosW * span / 3600f);
            if (p.NightSight && Worn(eq, Upgrade.NightSight) > 0) Draw(eq, EquipSlot.Head, NightW * span / 3600f);
            int air = Worn(eq, Upgrade.Oxygen);
            if (onMoon && air > 0) Draw(eq, EquipSlot.Head, DeepSettings.OxygenW * (1f - 0.25f * (air - 1)) * span / 3600f);
        }

        // ---- the claw ---------------------------------------------------------------------------------------------------------------

        public static float DigSpeed(ItemStack st) => IsClaw(st.id) ? 1f + ClawSpeedEach * Level(st, Upgrade.Digging) : 1f;
        public const float StrikeStamina = 9f;
        public static int Damage(ItemStack st, bool dev) => dev || st.ChargeWh >= ClawHitWh ? ClawDamage + ClawDamageEach * Level(st, Upgrade.Damage) : ClawEmpty;
        public static int VeinSize(ItemStack st) => VeinBlocks[Mathf.Clamp(Working(st, Upgrade.Vein), 0, VeinBlocks.Length - 1)];

        /// <summary>The digging modes a claw has with what is switched on.</summary>
        public static bool Allows(ItemStack st, DrillMode mode)
        {
            switch (mode)
            {
                case DrillMode.Single: return true;
                case DrillMode.Wide3x3: return Working(st, Upgrade.Wide) >= 1;
                case DrillMode.Tunnel3x4: return Working(st, Upgrade.Wide) >= 2;
                case DrillMode.Vein: return Working(st, Upgrade.Vein) >= 1;
                default: return false;
            }
        }

        /// <summary>The ore of the same kind joined to this one, nearest first, as many as the claw takes at once.</summary>
        public static void VeinCells(VoxelWorld world, Vector3Int start, int most, List<Vector3Int> into, BlockType startsAs = BlockType.Air)
        {
            into.Clear();
            into.Add(start);
            var kind = BlockInfo.BaseOre(startsAs != BlockType.Air ? startsAs : world.GetBlock(start.x, start.y, start.z));
            if (!BlockInfo.IsOre(kind)) return;
            var seen = new HashSet<Vector3Int> { start };
            for (int k = 0; k < into.Count && into.Count < most; k++)
                for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                {
                    var q = into[k] + new Vector3Int(dx, dy, dz);
                    if (into.Count >= most || q.y <= 0 || q.y >= Chunk.H || !seen.Add(q)) continue;
                    if (BlockInfo.BaseOre(world.GetBlock(q.x, q.y, q.z)) == kind) into.Add(q);
                }
        }
    }
}
