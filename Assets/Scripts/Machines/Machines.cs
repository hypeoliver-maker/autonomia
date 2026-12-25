using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>A placed block that holds things or runs: crate, clay kiln, generator, furnace, battery, solar panel.</summary>
    public sealed class BlockEntity
    {
        public Vector3Int Pos;
        public Quarry Quarry;
        internal AnvilView Workpiece;
        internal CrankView CrankArm;  // the turning arm of a crank (not saved)
        internal WindmillView Rotor;  // the turning turbine of a windmill (not saved)
        public Vector3Int TapSupport; // unit offset from the tap to its clicked log, zero for legacy saves
        public Vector3Int Facing;     // the side its front faces (Machines/Facing.cs), zero for older saves
        public int ChunkMask;         // chunk totem: the chunks it keeps loaded, bit (dz + 1) * 3 + (dx + 1) of the 3 x 3 around it
        public BlockType Type;
        public ItemStack[] Slots;
        public ItemStack[] Runes;     // its rune slots, null for a machine that takes none (Machines/Upgrades.cs)
        public float Bonus;           // bounty runes: the part of an extra piece it has saved up
        public float Fuel, FuelMax;   // seconds of burning left / of the current fuel item
        public float Progress;        // seconds of smelting done on the current item
        public float Energy;          // battery box: watt-hours stored
        public Vector3Int[] Route;     // old saves only (the first item pump kept its cargo route here)
        public float Retry;
        public Network Net;           // power network it belongs to (power blocks only)
        public float Interval;        // item pump: seconds between two items (0 = the default)
        public int Channel;           // teleport pipe or cable: its number, 0 = none yet (Machines/PipeKinds.cs)
        public int Mode;              // item pump: 0 on, 1 off. Teleport pipes: 1 = joined to another (set by the host, for a friend's panel)
        public int[] Filter;          // sorting pipe: the item ids let out of each side, FilterSlots a side, 0 = empty
        public BlockType Fluid;       // tank, fluid pump: the liquid held (Air = empty)
        public float FluidAmount;     // litres of it
        public bool Running;          // pumps: moved something in the last tick (sound and looks)
        internal bool TreeGone;       // automatic tree tap: no rubber log there when it last looked (not saved)
        public int Hum = -1;          // a joined friend's game: the hum the host says it makes, -1 for none (SoundManager.LoopFor)
        public bool Busy;             // a joined friend's game: the host says it is at work (Machines.Works)
        internal int Charge;          // battery box: how many of its lights are lit (Machines.ChargeOf, not saved)
        internal PumpJob Job;         // item pump: the next item it will send (not saved)
        internal Machines.FarmWork Farm;   // automatic farming block: what it found around it (not saved)
        // Power this tick, written by the grid tick only for the grid monitor and the panels to read (not saved).
        // Makers: watts made; batteries: + charging, - discharging; machines: watts used. PowerWantW: peak or watts asked for.
        public float PowerW, PowerWantW;
        internal Recipe Recipe;       // automatic crafting table: what Filter makes (DeepDark/AutoCrafting.cs)
        internal int[] RecipeFor;
    }

    /// <summary>Power blocks joined by wire (or touching each other). Watts are worked out per network.</summary>
    public sealed class Network
    {
        public readonly List<BlockEntity> Members = new List<BlockEntity>();
        internal int FirstQuarry;
        internal float QuarryTime;
        public float CapacityW;       // the weakest wire limits how much power the network can move
        public float Transmittance = 1f;   // the share of the power that gets through the wires (1 = none lost; Machines/WireLoss.cs)
        public float LossW;           // watts lost in the wires this tick (what the generators made minus what the network has)
        public float SupplyW, DemandW, DeliveredW, StoredWh, StorageWh;
    }

    [Serializable]
    public class EntitySave
    {
        public int x, y, z;
        public byte type;
        public ItemStack[] slots, runes;   // runes: Machines/Upgrades.cs
        public float bonus;
        public float fuel, fuelMax, progress, energy;
        public Vector3Int[] route;
        public Vector3Int tapSupport;
        public Vector3Int facing;   // the side a machine's front faces, zero in older saves
        public int chunkMask;       // chunk totem: which of the 3 x 3 chunks around it it keeps loaded
        public float interval, fluidAmount;
        public int channel, mode;
        public int[] filter;
        public byte fluid;
        public string quarryJson; // only the controller carries a survey
    }

    /// <summary>
    /// Keeps and runs every block entity. Power, in real units (all numbers in Machines/PowerSettings.cs):
    /// generator 3000 W while burning; electric furnace uses 1500 W and smelts 50% faster than it used to;
    /// solar panel 150 W in full daylight, industrial solar panel 1125 W; battery box stores 670 Wh,
    /// industrial battery box 1330 Wh, each moves up to 4000 W; macerator and ingot smasher 1000 W;
    /// copper wire carries 4000 W, insulated copper wire 16000 W. When the network is short of
    /// power, furnaces and other machines run slower instead of stopping. The grinder needs no power:
    /// it is turned by the crank on top of it (Machines/Processing.cs).
    /// </summary>
    public sealed partial class Machines : MonoBehaviour
    {
        public static Machines Instance { get; private set; }

        public const float SmeltSeconds = 10f;
        // The numbers live in Machines/PowerSettings.cs; these names are kept for the code that reads them.
        public static float GeneratorW => PowerSettings.GeneratorW;
        public static float FurnaceW => PowerSettings.FurnaceW;
        public static float SolarW => PowerSettings.SolarW;
        public static float BatteryWh => PowerSettings.BatteryWh;
        public static float BatteryRateW => PowerSettings.BatteryRateW;
        public static float WireW => PowerSettings.WireW;
        public static float InsulatedWireW => PowerSettings.InsulatedWireW;

        /// <summary>Battery boxes, all three kinds, and the charging tables made from them (Machines/ChargingTable.cs).</summary>
        public static bool IsBattery(BlockType t) => t == BlockType.BatteryBox || t == BlockType.IndustrialBatteryBox || t == BlockType.AdvancedIndustrialBatteryBox || t == BlockType.TitaniumBatteryBox || IsChargingTable(t);
        /// <summary>Watt-hours a battery box holds (0 for anything else).</summary>
        public static float CapacityWh(BlockType t) =>
            IsChargingTable(t) ? CapacityWh(ChargerBattery(t)) :
            t == BlockType.TitaniumBatteryBox ? TitaniumSettings.BatteryWh :
            t == BlockType.AdvancedIndustrialBatteryBox ? PowerSettings.AdvancedIndustrialBatteryWh :
            t == BlockType.IndustrialBatteryBox ? PowerSettings.IndustrialBatteryWh : t == BlockType.BatteryBox ? PowerSettings.BatteryWh : 0f;
        /// <summary>The most a battery box takes in or gives out.</summary>
        public static float RateW(BlockType t) =>
            IsChargingTable(t) ? RateW(ChargerBattery(t)) :
            t == BlockType.TitaniumBatteryBox ? TitaniumSettings.BatteryRateW :
            t == BlockType.AdvancedIndustrialBatteryBox ? PowerSettings.AdvancedIndustrialBatteryRateW :
            t == BlockType.IndustrialBatteryBox ? PowerSettings.IndustrialBatteryRateW : PowerSettings.BatteryRateW;
        /// <summary>Solar panels, all three kinds.</summary>
        public static bool IsSolar(BlockType t) => t == BlockType.SolarPanel || t == BlockType.IndustrialSolarPanel || t == BlockType.AdvancedIndustrialSolarPanel || t == BlockType.TitaniumSolarPanel;
        /// <summary>Output in full sun.</summary>
        public static float PeakSolarW(BlockType t) =>
            t == BlockType.TitaniumSolarPanel ? TitaniumSettings.SolarW :
            t == BlockType.AdvancedIndustrialSolarPanel ? IndustrialSettings.AdvancedIndustrialSolarW :
            t == BlockType.IndustrialSolarPanel ? PowerSettings.IndustrialSolarW : t == BlockType.SolarPanel ? PowerSettings.SolarW : 0f;

        // ---- industrial tier 2 (Oliver, 21 Dec 2026; numbers in Machines/IndustrialSettings.cs) --------
        /// <summary>The coal generator and the gasoline generator.</summary>
        public static bool IsGenerator(BlockType t) => t == BlockType.Generator || t == BlockType.GasolineGenerator || t == BlockType.TitaniumGenerator || t == BlockType.UraniumReactor;
        /// <summary>Watts a generator makes while it burns.</summary>
        public static float GeneratorOutputW(BlockType t) => t == BlockType.UraniumReactor ? TitaniumSettings.ReactorW : t == BlockType.TitaniumGenerator ? TitaniumSettings.GeneratorW : t == BlockType.GasolineGenerator ? IndustrialSettings.GasolineGeneratorW : GeneratorW;
        /// <summary>Seconds one item burns in this generator (0 = it is not fuel here): the gasoline generator burns gasoline only, the reactor fuel rods only, the coal generator everything else.</summary>
        public static float GeneratorFuelSeconds(BlockType generator, ushort id)
        {
            if (generator == BlockType.UraniumReactor) return id == (ushort)ItemId.UraniumRod ? TitaniumSettings.RodSeconds : id == (ushort)ItemId.HeliumCell ? DeepSettings.HeliumSeconds : 0f;
            if (generator == BlockType.TitaniumGenerator) return id == (ushort)ItemId.Gasoline ? TitaniumSettings.GasolineSeconds : 0f;
            if (generator == BlockType.GasolineGenerator) return id == (ushort)ItemId.Gasoline ? IndustrialSettings.GasolineSeconds : 0f;
            return id == (ushort)ItemId.Gasoline ? 0f : ItemInfo.FuelSeconds(id);
        }
        /// <summary>The electric furnace and the industrial one.</summary>
        public static bool IsElectricFurnace(BlockType t) => t == BlockType.ElectricFurnace || t == BlockType.IndustrialElectricFurnace || t == BlockType.TitaniumFurnace || t == BlockType.BlastFurnace;
        /// <summary>Watts a furnace asks for while it smelts.</summary>
        public static float FurnaceDrawW(BlockType t) => t == BlockType.BlastFurnace ? DeepSettings.BlastW : t == BlockType.TitaniumFurnace ? TitaniumSettings.FurnaceW : t == BlockType.IndustrialElectricFurnace ? IndustrialSettings.IndustrialFurnaceW : FurnaceW;
        /// <summary>How much faster than the electric furnace it smelts.</summary>
        public static float FurnaceSpeedOf(BlockType t) => t == BlockType.BlastFurnace ? DeepSettings.BlastSpeed : t == BlockType.TitaniumFurnace ? TitaniumSettings.FurnaceSpeed : t == BlockType.IndustrialElectricFurnace ? IndustrialSettings.SpeedFactor : 1f;

        readonly Dictionary<Vector3Int, BlockEntity> entities = new Dictionary<Vector3Int, BlockEntity>();
        /// <summary>Held while an entity is added or removed, and by the mesh workers while they look one up (World/ChunkWorkers.cs).</summary>
        internal static readonly object Guard = new object();
        readonly List<Network> networks = new List<Network>();
        bool networksDirty = true;
        DayNightCycle sky;
        readonly List<BlockEntity> taps = new List<BlockEntity>();

        void Awake() => Instance = this;

        public static bool IsEntityBlock(BlockType t) =>
            Titanium.IsMade(t) && t != BlockType.TitaniumCable ||   // tier 3 (Tier3/Titanium.cs)
            t == BlockType.BlastFurnace || DeepItems.IsMachine(t) && t != BlockType.HugeCraftingTable || t == BlockType.AutoCraftingTable ||   // DeepDark/
            t == BlockType.Anvil || Quarry.IsController(t) || t == BlockType.Windmill || IsChargingTable(t) || t == BlockType.ItemPump || Crates.IsCrate(t) || t == BlockType.ClayKiln || t == BlockType.Generator || t == BlockType.ElectricFurnace ||
            t == BlockType.BatteryBox || t == BlockType.SolarPanel || t == BlockType.TreeTapBlock || BlockInfo.IsLight(t) ||
            BlockInfo.IsSapling(t) ||   // a sapling is an entity so its growth time is counted and saved
            t == BlockType.BerryBushPicked ||   // so is a picked berry bush, growing its berries back
            t == BlockType.FluidTank || t == BlockType.FluidPump ||
            t == BlockType.IndustrialBatteryBox || t == BlockType.IndustrialSolarPanel ||
            t == BlockType.AdvancedIndustrialBatteryBox || t == BlockType.IndustrialElectricFurnace || t == BlockType.AdvancedIndustrialSolarPanel ||
            t == BlockType.GasolineGenerator || t == BlockType.IndustrialMacerator ||   // industrial tier 2 (Machines/Industrial.cs)
            t == BlockType.Grinder || t == BlockType.Crank || t == BlockType.Macerator || t == BlockType.IngotSmasher ||
            t == BlockType.GroundPump || t == BlockType.Refinery || BlockInfo.IsBeacon(t) ||   // tier 2 oil (Machines/GroundPump.cs)
            JoinsTanksDirectly(t) ||   // automatic tree tap, rubber extractor (Machines/RubberLine.cs)
            t == BlockType.ChunkTotem ||   // keeps chunks loaded (Machines/ChunkTotem.cs)
            t == BlockType.GridMonitor ||  // shows its power network (Machines/GridMonitor.cs)
            IsPipeEntity(t) ||  // valve, sorting and teleport pipes keep their settings (Machines/PipeKinds.cs)
            Crops.IsGrowing(t) || IsAutoFarm(t);   // growing crops count their time, and the farming blocks (Farming/)

        /// <summary>Every placed block entity (read-only use: the light system looks for torches and lanterns here).</summary>
        public Dictionary<Vector3Int, BlockEntity>.ValueCollection AllEntities => entities.Values;

        public static bool IsPowerBlock(BlockType t) =>
            Titanium.IsMade(t) && t != BlockType.TitaniumCrate ||
            t == BlockType.BlastFurnace || t == BlockType.ResearchTable || t == BlockType.ServerRack || DeepItems.AutoSize(t) > 0 ||
            Quarry.IsController(t) || t == BlockType.Windmill || IsChargingTable(t) || t == BlockType.TeleportCable || t == BlockType.CopperWire || t == BlockType.InsulatedCopperWire || t == BlockType.Generator ||
            t == BlockType.ElectricFurnace || t == BlockType.BatteryBox || t == BlockType.SolarPanel || t == BlockType.FluidPump ||
            t == BlockType.IndustrialBatteryBox || t == BlockType.IndustrialSolarPanel || t == BlockType.Macerator || t == BlockType.IngotSmasher ||
            t == BlockType.GroundPump || t == BlockType.GridMonitor ||
            t == BlockType.GoldCable || t == BlockType.AdvancedIndustrialBatteryBox || t == BlockType.IndustrialElectricFurnace ||   // industrial tier 2
            t == BlockType.AdvancedIndustrialSolarPanel || t == BlockType.GasolineGenerator || t == BlockType.IndustrialMacerator ||
            t == BlockType.RubberExtractor ||
            t == BlockType.Refinery || IsAutoFarm(t);   // the refinery now needs power to turn oil into gasoline

        static int SlotCount(BlockType t)
        {
            if (Crates.IsCrate(t)) return Crates.Capacity(t);
            if (IsAutoFarm(t)) return FarmSlots(t);   // the locked seed store, then the output
            if (DeepItems.AutoSize(t) is int size && size > 0) return size * size + 1;   // the recipe, then what it made
            switch (t)
            {
                case BlockType.ClayKiln: return 3;        // input, fuel, output
                case BlockType.Anvil: return 1;        // one ingot or finished plate, Progress counts blows
                case BlockType.TitaniumQuarry:
                case BlockType.Quarry:
                case BlockType.AdvancedQuarry: return 27;
                case BlockType.ResearchTable: return 2;        // data cartridges, advanced ones
                case BlockType.ServerRack: return DeepSettings.RackSlots;
                case BlockType.ArmorWorkbench: return 1;       // the piece on it
                case BlockType.Windmill:                  // the turbine
                case BlockType.ChargingTable:             // a tool to charge
                case BlockType.IndustrialChargingTable:
                case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable: return 1;
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.TitaniumBatteryBox: case BlockType.AdvancedIndustrialBatteryBox: return 1;   // rechargeable tool
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher: return 2;   // input, output
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor: return 1;       // fuel
                case BlockType.TitaniumRefinery: case BlockType.Refinery: return 1;        // the gasoline it made
                case BlockType.TitaniumExtractor: case BlockType.RubberExtractor: return 1; // the rubber it made
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                case BlockType.ElectricFurnace: return 2; // input, output
                case BlockType.TreeTapBlock: return 1;    // raw rubber collected so far
                default: return 0;
            }
        }

        /// <summary>How many times each rubber tree has been tapped (key: the tree's lowest log, see RubberTrees). A tree is drained after TreeMaxCollects.</summary>
        public readonly Dictionary<Vector3Int, int> RubberUse = new Dictionary<Vector3Int, int>();
        public const int TreeMaxCollects = 18;
        public const int TapBatch = 3;   // raw rubber a tap gives per day

        /// <summary>Seconds between two fills of a tap, even before the sky has spawned.</summary>
        public float TapDaySeconds => DayNightCycle.DaySeconds;

        /// <summary>How long a picked berry bush takes to grow its berries back: one game day.</summary>
        public float BerryRegrowSeconds => TapDaySeconds;

        public int TreeUsed(Vector3Int key) => RubberUse.TryGetValue(key, out var n) ? n : 0;

        public void Clear()
        {
            foreach (var e in entities.Values)
            {
                e.Quarry?.RemoveRig();
                AnvilView.Remove(e);
                CrankView.Remove(e);
                WindmillView.Remove(e);
            }
            MachineMotion.ForgetAll();
            ClearTransport();
            RubberUse.Clear();
            EmptyTable();
            cropsDue.Clear();
            uprooted.Clear();
            networks.Clear();
            networksDirty = true;
        }

        /// <summary>The entity at a block (made on first use), or null if the block isn't one.</summary>
        public BlockEntity Get(Vector3Int p)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return null;
            var t = world.GetBlock(p.x, p.y, p.z);
            if (!IsEntityBlock(t)) return null;
            if (entities.TryGetValue(p, out var e) && e.Type == t) return e;
            e = new BlockEntity { Pos = p, Type = t, Slots = new ItemStack[SlotCount(t)], Runes = RuneRack(t) };
            Place(e);
            if (BlockInfo.IsLight(t)) e.Fuel = e.FuelMax = LightSystem.BurnSeconds(t);   // a new torch starts full
            if (IsPowerBlock(t)) networksDirty = true;
            return e;
        }

        // Called during chunk generation, before GetBlock is safe for this chunk.
        internal void SeedCrate(Vector3Int p, ItemStack[] loot)
        {
            if (entities.ContainsKey(p)) return;
            var slots = new ItemStack[SlotCount(BlockType.Crate)];
            Array.Copy(loot, slots, Mathf.Min(loot.Length, slots.Length));
            Place(new BlockEntity { Pos = p, Type = BlockType.Crate, Slots = slots });
        }

        /// <summary>Called by the world whenever a block changes.</summary>
        public void OnBlockChanged(int x, int y, int z, BlockType before, BlockType after)
        {
            var p = new Vector3Int(x, y, z);
            // A prepared upgrade (or its rollback) has already resized this same entity.
            // Neither the pipe topology nor its outstanding destination reservations change.
            if (Crates.IsCrate(before) && Crates.IsCrate(after) &&
                entities.TryGetValue(p, out var kept) && kept.Type == after) return;
            TransportBlockChanged(p, before, after);
            if (IsEntityBlock(before) && before != after && Take(p, out var removed))
            {
                if (Crates.IsCrate(before))
                    DroppedItems.SpawnAll(new List<ItemStack>(removed.Slots), p + Vector3.one * .5f, true);
                removed.Quarry?.RemoveRig();
                AnvilView.Remove(removed);
                CrankView.Remove(removed);
                MachineMotion.Forget(removed);
                WindmillView.Remove(removed);
                RemoveCargoVisual(removed);
            }
            if (IsEntityBlock(after)) Get(p);
            GroundChanged(p, before, after);   // a crop on top may have lost its soil (Farming/FarmGrowth.cs)
            if (after == BlockType.ChunkTotem && before != after) TotemPlaced(p);   // a new totem keeps its own chunk loaded
            if (IsPowerBlock(before) || IsPowerBlock(after)) networksDirty = true;
        }

        /// <summary>Takes everything out of an entity (when it is broken): contents go to the player.</summary>
        public List<ItemStack> TakeContents(Vector3Int p)
        {
            var list = new List<ItemStack>();
            if (!entities.TryGetValue(p, out var e) || e.Slots == null) return list;
            foreach (var s in e.Slots) if (!s.IsEmpty) list.Add(s);
            for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = default;
            if (e.Runes != null)
                for (int i = 0; i < e.Runes.Length; i++) { if (!e.Runes[i].IsEmpty) list.Add(e.Runes[i]); e.Runes[i] = default; }
            return list;
        }

        // ---- saving ------------------------------------------------------------------------------

        public EntitySave[] Export()
        {
            var list = new List<EntitySave>();
            foreach (var e in entities.Values)
                list.Add(new EntitySave
                {
                    x = e.Pos.x, y = e.Pos.y, z = e.Pos.z, type = (byte)e.Type, tapSupport = e.TapSupport, facing = e.Facing, chunkMask = e.ChunkMask,
                    slots = (ItemStack[])e.Slots.Clone(), runes = (ItemStack[])e.Runes?.Clone(), bonus = e.Bonus, route = e.Route, fuel = e.Fuel, fuelMax = e.FuelMax, progress = e.Progress, energy = e.Energy,
                    interval = e.Interval, fluid = (byte)e.Fluid, fluidAmount = e.FluidAmount, channel = e.Channel, mode = e.Mode, filter = e.Filter,
                    quarryJson = e.Quarry == null ? null : JsonUtility.ToJson(e.Quarry),
                });
            ExportTransport(list);
            // How often each rubber tree was tapped is saved as extra entries of type RubberLog (progress = the count).
            foreach (var kv in RubberUse)
                list.Add(new EntitySave { x = kv.Key.x, y = kv.Key.y, z = kv.Key.z, type = (byte)BlockType.RubberLog, progress = kv.Value });
            return list.ToArray();
        }

        public void Import(EntitySave[] saved)
        {
            Clear();
            if (saved == null) return;
            foreach (var s in saved)
            {
                var t = (BlockType)s.type;
                if (ImportTransport(s)) continue;
                if (t == BlockType.RubberLog) { RubberUse[new Vector3Int(s.x, s.y, s.z)] = Mathf.RoundToInt(s.progress); continue; }
                if (!IsEntityBlock(t)) continue;
                var e = new BlockEntity
                {
                    Pos = new Vector3Int(s.x, s.y, s.z), Type = t, TapSupport = s.tapSupport, Facing = s.facing, ChunkMask = s.chunkMask,
                    Slots = s.slots != null && s.slots.Length == SlotCount(t) ? (ItemStack[])s.slots.Clone() : new ItemStack[SlotCount(t)],
                    Runes = RuneRack(t, s.runes), Bonus = s.bonus, Route = s.route, Fuel = s.fuel, FuelMax = s.fuelMax, Progress = s.progress, Energy = s.energy,
                    Interval = s.interval, Fluid = (BlockType)s.fluid, FluidAmount = s.fluidAmount,
                    Channel = s.channel, Mode = s.mode, Filter = GoodFilter(t, s.filter) ? s.filter : null,
                };
                if (Quarry.IsController(t))
                {
                    e.Quarry = Quarry.Restore(s.quarryJson,e.Pos,t);
                    e.Energy = Mathf.Clamp(e.Energy,0,Quarry.BufferWh);
                }
                // A saved battery never holds more than its box takes (power audit: older saves held up to 1000 Wh).
                if (IsBattery(t)) e.Energy = Mathf.Clamp(e.Energy, 0f, CapacityWh(e));
                Place(e);
            }
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------------

        /// <summary>One entity as a snapshot, for a friend's copy of the world (same fields as a save).</summary>
        public EntitySave ExportOne(BlockEntity e) => new EntitySave
        {
            x = e.Pos.x, y = e.Pos.y, z = e.Pos.z, type = (byte)e.Type, tapSupport = e.TapSupport, facing = e.Facing, chunkMask = e.ChunkMask,
            slots = (ItemStack[])e.Slots.Clone(), runes = (ItemStack[])e.Runes?.Clone(), bonus = e.Bonus, fuel = e.Fuel, fuelMax = e.FuelMax, progress = e.Progress, energy = e.Energy,
            interval = e.Interval, fluid = (byte)e.Fluid, fluidAmount = e.FluidAmount, channel = e.Channel, filter = e.Filter,
            mode = IsTeleport(e.Type) ? (PartnerOf(e) != null ? 1 : 0) : e.Mode,   // a teleport pipe tells the friend whether it is joined
            quarryJson = e.Quarry == null ? null : JsonUtility.ToJson(e.Quarry),
        };

        /// <summary>A joined friend's game: copies the host's snapshot into its own entity (which only shows things).</summary>
        public void ApplySnapshot(EntitySave s)
        {
            var p = new Vector3Int(s.x, s.y, s.z);
            var e = Get(p);
            if (e == null || (byte)e.Type != s.type) return;   // the block here is different now: a newer change is on its way
            bool reshape = e.Facing != s.facing || e.TapSupport != s.tapSupport;
            if (s.slots != null && s.slots.Length == e.Slots.Length) Array.Copy(s.slots, e.Slots, e.Slots.Length);
            if (e.Runes != null && s.runes != null && s.runes.Length == e.Runes.Length) Array.Copy(s.runes, e.Runes, e.Runes.Length);
            e.Fuel = s.fuel; e.FuelMax = s.fuelMax; e.Progress = s.progress; e.Energy = s.energy;
            e.Facing = s.facing; e.TapSupport = s.tapSupport; e.ChunkMask = s.chunkMask;
            e.Interval = s.interval; e.Fluid = (BlockType)s.fluid; e.FluidAmount = s.fluidAmount;
            e.Channel = s.channel; e.Mode = s.mode; e.Filter = GoodFilter(e.Type, s.filter) ? s.filter : null;
            linksDirty = true;
            if (!string.IsNullOrEmpty(s.quarryJson))
            {
                // The host checked the site; Restore would refuse it here (this quarry's own block already stands on it).
                if (e.Quarry == null) e.Quarry = new Quarry();
                JsonUtility.FromJsonOverwrite(s.quarryJson, e.Quarry);
            }
            if (reshape) VoxelWorld.Instance?.MarkChanged(p.x, p.y, p.z);   // a machine's front or a tap's side is drawn by the mesher
        }

        // ---- running -----------------------------------------------------------------------------

        float tickTimer;

        void Update()
        {
            var gm = GameManager.Instance;
            // Machines only run where the world is owned: single player or the host. A friend's copy just shows them.
            if (gm == null || !gm.InGame || (gm.Paused && !Net.Online)) return;
            if (Net.IsClient) { UpdateFriendView(Time.deltaTime); return; }   // a friend's copy only shows them (MachinesNet.cs)
            tickTimer += Time.deltaTime;
            if (tickTimer < 0.1f) return;
            float dt = tickTimer;
            tickTimer = 0f;
            Step(dt);
        }

        /// <summary>Runs every machine for dt seconds (the game calls this 10 times a second; tests call it directly).</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            if (networksDirty) RebuildNetworks();
            List<Vector3Int> burntOut = null;
            List<BlockEntity> grown = null;
            List<Vector3Int> ripe = null;
            taps.Clear();
            foreach (var e in With(Job.Steps))
            {
                if (e.Type == BlockType.Anvil) AnvilView.Refresh(e);
                else if (e.Type == BlockType.Crank) CrankView.Refresh(e);
                else if (e.Type == BlockType.Grinder) { if (!CanProcess(e)) e.Progress = 0f; }   // turned by its crank (TurnCrank)
                else if (Quarry.IsController(e.Type) && e.Quarry != null) TickQuarryOutput(e,dt);
                else if (e.Type == BlockType.Windmill) RefreshWindmill(e, dt);
                else if (e.Type == BlockType.ClayKiln) TickKiln(e, dt);
                else if (e.Type == BlockType.TreeTapBlock) taps.Add(e);
                else if (Crops.IsGrowing(e.Type)) TickCrop(e, dt);
                else if (BlockInfo.IsSapling(e.Type))
                {
                    e.Progress += dt;
                    if (e.Progress >= SaplingGrowth.GrowSeconds(e.Type)) (grown ?? (grown = new List<BlockEntity>())).Add(e);
                }
                else if (e.Type == BlockType.BerryBushPicked)
                {
                    e.Progress += dt;
                    if (e.Progress >= BerryRegrowSeconds) (ripe ?? (ripe = new List<Vector3Int>())).Add(e.Pos);
                }
                else if (BlockInfo.IsLight(e.Type))
                {
                    e.Fuel -= dt;
                    if (e.Fuel <= 0f) (burntOut ?? (burntOut = new List<Vector3Int>())).Add(e.Pos);
                }
            }
            // Tap queries may generate a neighbouring chunk and register its loot.
            foreach (var tap in taps) TickTap(tap, dt);
            // Torches and lanterns that ran out disappear (done after the loop: removing them changes the dictionary).
            if (burntOut != null && VoxelWorld.Instance != null)
                foreach (var p in burntOut) VoxelWorld.Instance.SetBlock(p.x, p.y, p.z, BlockType.Air);
            // Saplings whose time is up become trees (also after the loop). If there is no room yet, try again in 10 s.
            if (grown != null && VoxelWorld.Instance != null)
                foreach (var e in grown)
                    if (!SaplingGrowth.TryGrow(VoxelWorld.Instance, e.Pos, e.Type)) e.Progress = SaplingGrowth.GrowSeconds(e.Type) - 10f;
            // Picked berry bushes whose berries have grown back.
            if (ripe != null && VoxelWorld.Instance != null)
                foreach (var p in ripe) VoxelWorld.Instance.SetBlock(p.x, p.y, p.z, BlockType.BerryBush);
            FinishCrops(dt);   // crops moving on a stage, and those that lost their ground
            foreach (var n in networks) TickNetwork(n, dt);
            TickTransport(dt);   // items moving through pipes, tanks draining into the tank below
        }

        static bool CanSmelt(ItemStack input, ItemStack output, bool electric, bool blast = false)
        {
            if (input.IsEmpty) return false;
            var r = Recipes.SmeltFor(input.id);
            if (r == null || r.ElectricOnly && !electric || r.BlastOnly && !blast) return false;
            return output.IsEmpty || (output.id == r.Output && output.count + r.Count <= ItemInfo.MaxStackOf(r.Output));
        }

        /// <summary>Seconds to smelt one of this item (10 for most things).</summary>
        public static float SmeltTime(ItemStack input)
        {
            var r = input.IsEmpty ? null : Recipes.SmeltFor(input.id);
            return r == null ? SmeltSeconds : r.Seconds;
        }

        static void FinishSmelt(ref ItemStack input, ref ItemStack output)
        {
            var r = Recipes.SmeltFor(input.id);
            input.count--;
            if (input.count <= 0) input = default;
            if (output.IsEmpty) output = ItemStack.Of(r.Output, r.Count);
            else output.count += r.Count;
        }

        /// <summary>
        /// Is this machine doing its work right now, so that its parts move (Machines/MachineMotion.cs)? An electric machine without
        /// power stands still, and a kiln with heat left but nothing to smelt has no fire. A friend's game goes by what the host says.
        /// </summary>
        public static bool Works(BlockEntity e)
        {
            if (Net.IsClient) return e.Busy;
            switch (e.Type)
            {
                case BlockType.ClayKiln: return e.Progress > 0f && e.Fuel >= HeatCost(e.Slots[0]);
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor: return e.Fuel > 0f;
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher:
                case BlockType.Macerator: case BlockType.IndustrialMacerator: case BlockType.TitaniumMacerator:
                case BlockType.Refinery: case BlockType.TitaniumRefinery: return e.PowerW > 0f;
                case BlockType.ItemPump: case BlockType.FluidPump: case BlockType.GroundPump:
                case BlockType.RubberExtractor: case BlockType.TitaniumExtractor:
                case BlockType.ResearchTable: case BlockType.ServerRack:
                case BlockType.AutoFarm: case BlockType.IndustrialAutoFarm: case BlockType.AdvancedAutoFarm: return e.Running;
                default: return false;
            }
        }

        /// <summary>The little lights on a battery box.</summary>
        internal const int ChargeLights = 8;

        /// <summary>How many of them are lit, 0 only when it is empty. It takes a little more than the edge to change one, so none flickers.</summary>
        internal static int ChargeOf(BlockEntity e)
        {
            if (Net.IsClient) return e.Charge;   // the host says so (MachinesNet)
            float full = e.Energy / CapacityWh(e.Type) * ChargeLights;
            if (full <= 0.001f) e.Charge = 0;
            else if (e.Charge == 0 || Mathf.Abs(full - (e.Charge - 0.5f)) > 0.6f) e.Charge = Mathf.Clamp(Mathf.CeilToInt(full), 1, ChargeLights);
            return e.Charge;
        }

        /// <summary>Heat units one smelt of this item costs (1 for most things).</summary>
        public static float HeatCost(ItemStack input)
        {
            var r = input.IsEmpty ? null : Recipes.SmeltFor(input.id);
            return r == null ? 1f : r.Heat;
        }

        /// <summary>
        /// Clay kiln: fuel fills a pool of heat units (e.Fuel; coal gives 10, a log 3) and every smelt
        /// takes its own heat cost from the pool when it finishes, so one coal smelts many items.
        /// </summary>
        static void TickKiln(BlockEntity e, float dt)
        {
            bool can = CanSmelt(e.Slots[0], e.Slots[2], false);
            float cost = HeatCost(e.Slots[0]);
            if (can && e.Fuel < cost && !e.Slots[1].IsEmpty && ItemInfo.HeatUnits(e.Slots[1].id) > 0f)
            {
                e.Fuel += ItemInfo.HeatUnits(e.Slots[1].id);
                e.FuelMax = Mathf.Max(e.Fuel, ItemInfo.HeatUnits(e.Slots[1].id));
                e.Slots[1].count--;
                if (e.Slots[1].count <= 0) e.Slots[1] = default;
            }
            if (can && e.Fuel >= cost)
            {
                e.Progress += dt;
                if (e.Progress >= SmeltTime(e.Slots[0]))
                {
                    e.Progress = 0f;
                    e.Fuel -= cost;
                    FinishSmelt(ref e.Slots[0], ref e.Slots[2]);
                    Sfx.MachineComplete(e.Pos);
                }
            }
            else if (!can) e.Progress = 0f;
        }

        /// <summary>The electric furnace wastes less heat than a kiln: smelting takes 30% less than the kiln's time per heat unit.</summary>
        /// Since Oliver's power pass it is also PowerSettings.FurnaceSpeed (1.5) times faster.
        public static float ElectricSmeltTime(ItemStack input) =>
            SmeltTime(input) * Mathf.Max(0.3f, HeatCost(input) * 0.7f) / Mathf.Max(0.01f, PowerSettings.FurnaceSpeed);

        /// <summary>Progress uses base furnace work seconds; industrial speed is already included in the accumulated work.</summary>
        public static float SmeltProgress(BlockEntity e) => Mathf.Clamp01(e.Progress /
            (IsElectricFurnace(e.Type) ? ElectricSmeltTime(e.Slots[0]) : SmeltTime(e.Slots[0])));

        /// <summary>
        /// A tree tap on a rubber log fills with TapBatch (3) raw rubber once per game day, then waits until
        /// it is emptied. A tree that has been tapped TreeMaxCollects (18) times is drained: its taps stay empty.
        /// </summary>
        void TickTap(BlockEntity e, float dt)
        {
            var world = VoxelWorld.Instance;
            var tree = TapTree(world, e.Pos);
            if (tree == null || e.Slots[0].count >= TapBatch) { e.Progress = 0f; return; }
            e.Progress += dt;
            if (e.Progress < TapDaySeconds) return;
            e.Progress = 0f;
            if (TreeUsed(tree.Value) >= TreeMaxCollects) return;   // drained: nothing more comes out
            e.Slots[0] = ItemStack.Of(ItemId.RawRubber, TapBatch);
            Sfx.MachineComplete(e.Pos);
        }

        // Meshing must not create entities or generate the neighbouring chunk.
        public Vector3Int TapOffset(Vector3Int pos)
        {
            lock (Guard) return entities.TryGetValue(pos, out var tap) ? tap.TapSupport : Vector3Int.zero;
        }

        Vector3Int? TapTree(VoxelWorld world, Vector3Int pos)
        {
            var dir = TapOffset(pos);
            if (dir == Vector3Int.zero) return RubberTrees.KeyNextTo(world, pos);
            var log = pos + dir;
            return world.GetBlock(log.x,log.y,log.z) == BlockType.RubberLog
                ? RubberTrees.Gather(world,log,null) : (Vector3Int?)null;
        }

        /// <summary>Called when the player empties a tap: counts one collection against its tree. Returns how many are left (0 = drained now).</summary>
        public int RegisterCollect(Vector3Int tapPos)
        {
            var tree = TapTree(VoxelWorld.Instance, tapPos);
            if (tree == null) return TreeMaxCollects;
            int used = TreeUsed(tree.Value) + 1;
            RubberUse[tree.Value] = used;
            return Mathf.Max(0, TreeMaxCollects - used);
        }

        /// <summary>True if the tree this tap sits on has been tapped out.</summary>
        public bool IsDrained(Vector3Int tapPos)
        {
            var tree = TapTree(VoxelWorld.Instance, tapPos);
            return tree != null && TreeUsed(tree.Value) >= TreeMaxCollects;
        }

        /// <summary>1 at noon, 0 at night (from the sky), less under clouds. Full sun if there is no day/night cycle.</summary>
        float Daylight()
        {
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            float d = sky == null ? 1f : Mathf.Clamp01(1f - sky.Night);
            return d * (1f - 0.75f * WeatherSystem.Overcast); // clouds and storms cut solar power
        }

        readonly List<BlockEntity> gridGenerators = new List<BlockEntity>(), gridFurnaces = new List<BlockEntity>(), gridBatteries = new List<BlockEntity>(),
            gridPumps = new List<BlockEntity>(), gridProcessors = new List<BlockEntity>(), gridRefineries = new List<BlockEntity>(),
            gridExtractors = new List<BlockEntity>(), gridFarms = new List<BlockEntity>(), gridMills = new List<BlockEntity>();
        static List<BlockEntity> Emptied(List<BlockEntity> l) { l.Clear(); return l; }

        void TickNetwork(Network n, float dt)
        {
            float solar = 0f, demand = 0f, storage = 0f, stored = 0f, daylight = -1f;
            // The same lists every time: hundreds of networks ten times a second would leave a lot for the garbage collector.
            var generators = Emptied(gridGenerators); var furnaces = Emptied(gridFurnaces); var batteries = Emptied(gridBatteries);
            var pumps = Emptied(gridPumps); var processors = Emptied(gridProcessors); var refineries = Emptied(gridRefineries);
            var extractors = Emptied(gridExtractors); var farms = Emptied(gridFarms); var mills = Emptied(gridMills);
            var autos = Emptied(gridAutos); Emptied(gridTables); Emptied(gridRacks);
            foreach (var e in n.Members)
            {
                e.PowerW = e.PowerWantW = 0f;   // the grid monitor's numbers (written below, never read by the grid)
                switch (e.Type)
                {
                    case BlockType.SolarPanel:
                    case BlockType.IndustrialSolarPanel:
                    case BlockType.TitaniumSolarPanel: case BlockType.AdvancedIndustrialSolarPanel:
                        if (daylight < 0f) daylight = Daylight();
                        e.PowerWantW = PeakSolarW(e.Type); e.PowerW = PeakSolarW(e.Type) * daylight;
                        solar += PeakSolarW(e.Type) * daylight;
                        break;
                    case BlockType.Windmill:
                        e.PowerWantW = WindmillSettings.PeakW; e.PowerW = WindmillOutputW(e);
                        solar += e.PowerW; mills.Add(e);
                        break;
                    case BlockType.Generator:
                    case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor: generators.Add(e); break;
                    case BlockType.ElectricFurnace:
                    case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                        if (CanSmelt(e.Slots[0], e.Slots[1], true, e.Type == BlockType.BlastFurnace)) { demand += e.PowerWantW = DrawW(e); furnaces.Add(e); }
                        else e.Progress = 0f;
                        break;
                    case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                        if (CanAutoCraft(e)) { demand += e.PowerWantW = DrawW(e); autos.Add(e); }
                        else e.Progress = 0f;
                        break;
                    case BlockType.ResearchTable: gridTables.Add(e); break;
                    case BlockType.ServerRack: gridRacks.Add(e); break;
                    case BlockType.TitaniumRefinery: case BlockType.Refinery:
                        // Like the furnace: asks for power only while it has oil to refine and room for the gasoline (Machines/Industrial.cs).
                        if (CanRefine(e)) { demand += e.PowerWantW = DrawW(e); refineries.Add(e); }
                        else e.Progress = 0f;
                        break;
                    case BlockType.TitaniumExtractor: case BlockType.RubberExtractor:
                        // The same with liquid rubber and rubber (Machines/RubberLine.cs).
                        if (CanExtract(e)) { demand += e.PowerWantW = DrawW(e); extractors.Add(e); }
                        else { e.Progress = 0f; SetFlowing(e, false); }
                        break;
                    case BlockType.AutoFarm:
                    case BlockType.IndustrialAutoFarm:
                    case BlockType.AdvancedAutoFarm:
                        // Asks for power only while there is something to pick or plant (Farming/FarmMachine.cs).
                        if (FarmHasWork(e, dt)) { demand += e.PowerWantW = DrawW(e); farms.Add(e); }
                        else { e.Progress = 0f; e.Running = false; }
                        break;
                    case BlockType.Macerator:
                    case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                    case BlockType.TitaniumSmasher: case BlockType.IngotSmasher:
                        // Like the furnace: asks for power only while it has work it can finish (Machines/Processing.cs).
                        if (CanProcess(e)) { demand += e.PowerWantW = DrawW(e); processors.Add(e); }
                        else e.Progress = 0f;
                        break;
                    case BlockType.FluidPump:
                    case BlockType.GroundPump:
                        // A pump only asks for power while it has something to move (see ItemTransport, FluidTransport).
                        float pumpW = PumpDemand(e, dt);
                        if (pumpW > 0f) { demand += pumpW; pumps.Add(e); e.PowerWantW = pumpW; }
                        else e.Running = false;
                        break;
                    case BlockType.BatteryBox:
                    case BlockType.IndustrialBatteryBox:
                    case BlockType.TitaniumBatteryBox: case BlockType.AdvancedIndustrialBatteryBox:
                    case BlockType.ChargingTable:
                    case BlockType.IndustrialChargingTable:
                    case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable:
                        e.Running = false;
                        e.Energy = Mathf.Clamp(e.Energy, 0f, CapacityWh(e));   // never more than the box holds
                        batteries.Add(e); storage += CapacityWh(e); stored += e.Energy;
                        break;
                }
            }

            if (gridTables.Count > 0 || gridRacks.Count > 0) demand += ResearchDemand();   // DeepDark/AutoCrafting.cs
            // Generators only burn when something wants the power (a machine, or a battery with room).
            float requested = demand + QuarryDemand(n);
            bool wanted = requested > solar || stored < storage - 0.01f;
            // A turbine only wears while something can take its power: a machine asking, or room in a battery.
            if (mills.Count > 0 && (requested > 0f || stored < storage - 0.01f)) foreach (var w in mills) WearTurbine(w, dt);
            float gen = 0f;
            foreach (var g in generators)
            {
                float outW = GeneratorOutputW(g.Type);
                if (g.Fuel <= 0f && wanted && !g.Slots[0].IsEmpty && GeneratorFuelSeconds(g.Type, g.Slots[0].id) > 0f)
                {
                    g.FuelMax = g.Fuel = GeneratorFuelSeconds(g.Type, g.Slots[0].id);
                    g.Slots[0].count--;
                    if (g.Slots[0].count <= 0) g.Slots[0] = default;
                }
                g.PowerWantW = outW;
                if (g.Fuel > 0f) { g.Fuel -= dt; gen += outW; g.PowerW = outW; }
            }

            float made = gen + solar;
            float supply = made * n.Transmittance;   // what is left of it after the wires (Machines/WireLoss.cs)
            float cap = n.CapacityW;
            demand += AllocateQuarries(n, batteries, supply, demand, dt);
            float delivered;
            if (supply >= demand)
            {
                delivered = Mathf.Min(demand, cap);
                float surplus = Mathf.Min(supply - delivered, cap - delivered);
                foreach (var b in batteries)
                {
                    if (surplus <= 0f) break;
                    float capacity = CapacityWh(b);
                    float w = Mathf.Min(surplus, RateW(b.Type), (capacity - b.Energy) * 3600f / dt);
                    b.Energy = Mathf.Min(capacity, b.Energy + w * dt / 3600f);
                    b.PowerW = w;
                    surplus -= w;
                }
            }
            else
            {
                float deficit = Mathf.Min(demand, cap) - supply, fromBatteries = 0f;
                foreach (var b in batteries)
                {
                    if (deficit <= 0f) break;
                    float w = Mathf.Min(deficit, RateW(b.Type), b.Energy * 3600f / dt);
                    b.Energy = Mathf.Max(0f, b.Energy - w * dt / 3600f);
                    b.PowerW = -w;
                    deficit -= w; fromBatteries += w;
                }
                delivered = Mathf.Min(supply + fromBatteries, cap);
            }

            float share = demand > 0f ? delivered / demand : 0f;
            foreach (var f in furnaces)
            {
                f.Progress += dt * share * FurnaceSpeedOf(f.Type) * Runes.Speed(f);
                if (f.Progress >= ElectricSmeltTime(f.Slots[0]))
                {
                    f.Progress = 0f;
                    var recipe = Recipes.SmeltFor(f.Slots[0].id);
                    FinishSmelt(ref f.Slots[0], ref f.Slots[1]);
                    if (Runes.Bountiful(recipe)) AddBounty(f, ref f.Slots[1], recipe.Count);
                    Sfx.MachineComplete(f.Pos);
                }
            }
            // Short of power, macerators, ingot smashers and pumps (like furnaces) run slower instead of stopping.
            foreach (var p in processors) RunProcessor(p, dt * share * Runes.Speed(p));
            foreach (var p in pumps) RunPump(p, dt * share);
            foreach (var r in refineries) RunRefinery(r, dt * share * Runes.Speed(r));
            foreach (var x in extractors) RunExtractor(x, dt * share * Runes.Speed(x));
            foreach (var f in farms) { f.Running = share > 0f; RunFarm(f, dt * share * Runes.Speed(f)); }
            foreach (var a in autos) { a.PowerW = a.PowerWantW * share; RunAutoTable(a, dt * share * Runes.Speed(a)); }
            if (gridTables.Count > 0 || gridRacks.Count > 0) RunResearch(dt, share);
            // What each machine got, for the grid monitor: its share of what it asked for (these add up to the delivered power).
            foreach (var f in furnaces) f.PowerW = f.PowerWantW * share;
            foreach (var p in processors) p.PowerW = p.PowerWantW * share;
            foreach (var p in pumps) p.PowerW = p.PowerWantW * share;
            foreach (var r in refineries) r.PowerW = r.PowerWantW * share;
            foreach (var x in extractors) x.PowerW = x.PowerWantW * share;
            foreach (var f in farms) f.PowerW = f.PowerWantW * share;
            foreach (var q in readyQuarries) q.PowerW *= share;
            n.SupplyW = made; n.LossW = made - supply; n.DemandW = requested; n.DeliveredW = delivered;
            n.StorageWh = storage;
            n.StoredWh = 0f;
            foreach (var b in batteries)
            {
                ChargeFrom(b, dt);
                n.StoredWh += b.Energy;
            }
        }

        static readonly Vector3Int[] Sides =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        void RebuildNetworks()
        {
            networksDirty = false;
            networks.Clear();
            var world = VoxelWorld.Instance;
            if (world == null) return;
            foreach (var e in entities.Values) e.Net = null;

            var seen = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            foreach (var start in new List<BlockEntity>(entities.Values))
            {
                if (!IsPowerBlock(start.Type) || seen.Contains(start.Pos)) continue;
                var net = new Network { CapacityW = InsulatedWireW };
                float weakest = float.MaxValue;   // the weakest cable in the net (a net with no cable at all keeps InsulatedWireW)
                var cells = new List<Vector3Int>();
                queue.Clear();
                queue.Enqueue(start.Pos);
                seen.Add(start.Pos);
                while (queue.Count > 0 && seen.Count < 20000)
                {
                    var p = queue.Dequeue();
                    var t = world.GetBlock(p.x, p.y, p.z);
                    if (t == BlockType.CopperWire) weakest = Mathf.Min(weakest, WireW);
                    else if (t == BlockType.InsulatedCopperWire) weakest = Mathf.Min(weakest, InsulatedWireW);
                    else if (t == BlockType.GoldCable) weakest = Mathf.Min(weakest, PowerSettings.GoldWireW);
                    else if (t == BlockType.TitaniumCable) weakest = Mathf.Min(weakest, TitaniumSettings.CableW);
                    else if (t == BlockType.TeleportCable) weakest = Mathf.Min(weakest, PowerSettings.TeleportCableW);
                    cells.Add(p);
                    if (t == BlockType.TeleportCable && entities.TryGetValue(p, out var tc))
                    {
                        // Two teleport cables on the same number are one cable, however far apart (Machines/PipeKinds.cs).
                        var other = PartnerOf(tc);
                        if (other != null && seen.Add(other.Pos)) queue.Enqueue(other.Pos);
                    }
                    if (IsEntityBlock(t))
                    {
                        var e = Get(p);
                        if (e != null) { e.Net = net; net.Members.Add(e); }
                    }
                    foreach (var d in Sides)
                    {
                        var q = p + d;
                        if (seen.Contains(q) || !IsPowerBlock(world.GetBlock(q.x, q.y, q.z))) continue;
                        seen.Add(q);
                        queue.Enqueue(q);
                    }
                }
                if (weakest < float.MaxValue) net.CapacityW = weakest;
                net.Transmittance = WireTransmittance(world, net, cells);
                networks.Add(net);
            }
        }

        /// <summary>The network a wire or machine at p belongs to (for the wire info message).</summary>
        public Network NetworkAt(Vector3Int p)
        {
            if (networksDirty) RebuildNetworks();
            foreach (var n in networks)
                foreach (var m in n.Members)
                    if ((m.Pos - p).sqrMagnitude <= 0) return n;
            // A plain wire: find a machine connected to it.
            var world = VoxelWorld.Instance;
            var seen = new HashSet<Vector3Int> { p };
            var q = new Queue<Vector3Int>();
            q.Enqueue(p);
            while (q.Count > 0 && seen.Count < 5000)
            {
                var c = q.Dequeue();
                if (entities.TryGetValue(c, out var e) && e.Net != null) return e.Net;
                foreach (var d in Sides)
                {
                    var n2 = c + d;
                    if (seen.Contains(n2) || !IsPowerBlock(world.GetBlock(n2.x, n2.y, n2.z))) continue;
                    seen.Add(n2); q.Enqueue(n2);
                }
            }
            return null;
        }
    }
}
