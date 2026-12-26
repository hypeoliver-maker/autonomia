using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Tier 3 machines (Oliver, 24 Dec 2026), every number in one place. Each titanium machine is the best machine of tier 2 built
    /// up with titanium: it runs through the same code and is only faster, bigger or thriftier. Where titanium and diamonds lie,
    /// and how much of them, is with the other ores in Resources/OreSettings.asset (Nature/OreSettings.cs).
    /// </summary>
    public static class TitaniumSettings
    {
        // ---- machines: [tier 2 machine] -> titanium ------------------------------------------------------------
        // Four times the watts of tier 2, like everything on the ladder in Machines/PowerSettings.cs (Oliver, 26 Dec 2026).
        /// <summary>Electric furnace: 8 x the plain one (industrial: 3 x at 6000 W).</summary>
        public static float FurnaceSpeed = 8f, FurnaceW = 24000f;
        /// <summary>Macerator: three dusts from an ore (the others: two), in 2.5 s (industrial: 6.7 s at 4000 W).</summary>
        public static float MaceratorW = 16000f, MaceratorSeconds = 2.5f;
        public static int MaceratorDust = 3;
        /// <summary>Ingot smasher: a plate every 1.5 s (plain: 6 s at 1000 W).</summary>
        public static float SmasherW = 8000f, SmasherSeconds = 1.5f;
        /// <summary>Battery box: 10 000 Wh (advanced industrial: about 2230), and it takes in and gives out four times as fast.</summary>
        public static float BatteryWh = 10000f, BatteryRateW = 64000f;
        /// <summary>Solar panel: made from this many Industrial Solar Panels, and makes this much more than them together. By day it makes
        /// well over twice what a gasoline generator does (Oliver), counted over day and night a little more, and still less than the turbine.</summary>
        public static int SolarPanels = 2;
        public static float SolarBonus = 1.6f;
        public static float SolarW => IndustrialSettings.AdvancedIndustrialSolarW * SolarPanels * SolarBonus;
        /// <summary>Gasoline turbine: 4 x the gasoline generator, and half as much energy again out of each gasoline (200 Wh, not 133).</summary>
        public static float GeneratorW = 48000f, GasolineSeconds = 15f;
        /// <summary>Refinery: 6 gasoline from the same 100 L (the other: 4), in 4 s (10 s at 4000 W).</summary>
        public static float RefineryW = 16000f, RefinerySeconds = 4f;
        public static int RefineryGasoline = 6;
        /// <summary>Rubber extractor: the same rubber from the same litres, 4 x as fast (20 s at 2000 W).</summary>
        public static float ExtractorW = 8000f, ExtractorSeconds = 5f;
        /// <summary>Charging table: watt-hours a second into tools (gold: 60).</summary>
        public static float ChargeWhPerSecond = 150f;
        /// <summary>Titanium power cable: 4 x golden cable, and it loses next to nothing.</summary>
        public static float CableW = 256000f, CableLossPerBlock = 0.0002f;
        public static int CableMade = 8;   // from 3 titanium ingots and 3 rubber
        /// <summary>Titanium crate: 12 rows of 27 (gold: 9 rows).</summary>
        public const int CrateSlots = 324;
        /// <summary>Uranium reactor (Oliver, 25 Dec 2026: uranium in tier 3; what it is used for is mine). Burns fuel rods only,
        /// and one rod holds as much as 89 gasoline in the titanium turbine.</summary>
        public static float ReactorW = 160000f, RodSeconds = 400f;

        // ---- diamond tools --------------------------------------------------------------------------------------
        /// <summary>The diamond drill: tier 3 like the Voltite drill, but it digs this many times faster and holds more.</summary>
        public static float DrillSpeed = 2f;
        public static int DrillCapacityWh = 1000, DrillCostWh = 3;
        public static int SwordDamage = 24, SwordDurability = 900;
    }

    /// <summary>What the titanium blocks and items are called and look like, asked from Items/Items.cs.</summary>
    public static class Titanium
    {
        /// <summary>The ores of hard stone. Only a tier 3 drill digs them.</summary>
        public static bool IsOre(BlockType t)
        {
            t = BlockInfo.BaseOre(t);   // a vein of uranium may hold one rich block
            return t == BlockType.TitaniumOre || t == BlockType.DiamondOre || t == BlockType.UraniumOre || DeepItems.IsHardOre(t);
        }

        /// <summary>The titanium machines, cable and crate, and the uranium reactor.</summary>
        public static bool IsMade(BlockType t) => t >= BlockType.TitaniumFurnace && t <= BlockType.TitaniumCrate || t == BlockType.UraniumReactor;

        public static string Name(BlockType t)
        {
            switch (t)
            {
                case BlockType.TitaniumFurnace: return "Titanium electric furnace";
                case BlockType.TitaniumSmasher: return "Titanium ingot smasher";
                case BlockType.TitaniumGenerator: return "Titanium gasoline turbine";
                case BlockType.TitaniumCable: return "Titanium power cable";
                case BlockType.TitaniumExtractor: return "Titanium rubber extractor";
                default: return null;   // the rest are named after their id ("Titanium battery box")
            }
        }

        public static string Name(ItemId id)
        {
            switch (id)
            {
                case ItemId.TitaniumOreChunk: return "Titanium ore";
                case ItemId.TitaniumDust: return "Titanium dust";
                case ItemId.TitaniumIngot: return "Titanium ingot";
                case ItemId.TitaniumPlate: return "Titanium plate";
                case ItemId.TitaniumCasing: return "Titanium machine casing";
                case ItemId.TitaniumCircuit: return "Titanium electronic circuit";
                case ItemId.DiamondCircuit: return "Diamond electronic circuit";
                case ItemId.TitaniumCoil: return "Titanium coil";
                case ItemId.TitaniumBatteryCell: return "Titanium battery cell";
                case ItemId.DiamondDrill: return "Diamond drill";
                case ItemId.DiamondSword: return "Diamond sword";
                case ItemId.TitaniumCrateUpgrade: return "Titanium crate upgrade";
                case ItemId.UraniumOreChunk: return "Uranium ore";
                case ItemId.UraniumDust: return "Uranium dust";
                case ItemId.UraniumIngot: return "Uranium ingot";
                case ItemId.UraniumRod: return "Uranium fuel rod";
                default: return null;   // Diamond
            }
        }

        static readonly Color Metal = new Color(0.72f, 0.77f, 0.88f), Violet = new Color(0.47f, 0.42f, 0.80f), Gem = new Color(0.62f, 0.93f, 0.98f), Green = new Color(0.60f, 0.78f, 0.30f);

        public static Color? Colour(BlockType t)
        {
            if (t == BlockType.TitaniumOre) return new Color(0.42f, 0.44f, 0.54f);
            if (t == BlockType.DiamondOre) return new Color(0.42f, 0.62f, 0.66f);
            if (BlockInfo.BaseOre(t) == BlockType.UraniumOre) return new Color(0.40f, 0.52f, 0.27f);
            if (t == BlockType.TitaniumSolarPanel) return new Color(0.28f, 0.28f, 0.62f);
            return IsMade(t) ? Metal : (Color?)null;
        }

        public static Color? Colour(ItemId id)
        {
            switch (id)
            {
                case ItemId.Diamond: case ItemId.DiamondDrill: case ItemId.DiamondSword: return Gem;
                case ItemId.UraniumOreChunk: case ItemId.UraniumDust: case ItemId.UraniumIngot: case ItemId.UraniumRod: return Green;
                case ItemId.TitaniumCircuit: case ItemId.DiamondCircuit: case ItemId.TitaniumCoil: case ItemId.TitaniumBatteryCell: return Violet;
                default: return id >= ItemId.TitaniumOreChunk && id <= ItemId.TitaniumCrateUpgrade ? Metal : (Color?)null;
            }
        }

        public static string Code(ItemId id)
        {
            switch (id)
            {
                case ItemId.TitaniumOreChunk: case ItemId.TitaniumIngot: return "Ti";
                case ItemId.TitaniumDust: return "Ti.";
                case ItemId.TitaniumPlate: return "TiP";
                case ItemId.Diamond: return "Di";
                case ItemId.TitaniumCasing: return "TC";
                case ItemId.TitaniumCircuit: return "TE";
                case ItemId.DiamondCircuit: return "DE";
                case ItemId.TitaniumCoil: return "Tc";
                case ItemId.TitaniumBatteryCell: return "TB";
                case ItemId.DiamondDrill: return "DD";
                case ItemId.DiamondSword: return "DS";
                case ItemId.TitaniumCrateUpgrade: return "TU";
                case ItemId.UraniumOreChunk: case ItemId.UraniumIngot: return "U";
                case ItemId.UraniumDust: return "U.";
                case ItemId.UraniumRod: return "UR";
                default: return null;
            }
        }

        /// <summary>Tooltip lines, or null.</summary>
        public static string Info(ushort id)
        {
            if (id == (ushort)ItemId.DiamondDrill) return "Mines hard stone, " + TitaniumSettings.DrillSpeed.ToString("0.#") + " times as fast as the Voltite drill";
            if (id == (ushort)ItemId.TitaniumOreChunk || id == (ushort)ItemId.TitaniumDust || id == (ushort)ItemId.UraniumOreChunk || id == (ushort)ItemId.UraniumDust) return "Only an electric furnace gets hot enough for it";
            if (id == (ushort)ItemId.UraniumRod) return "Fuel for the uranium reactor";
            if (id == (ushort)ItemId.Diamond) return "From the lower half of the hard stone";
            if (!ItemInfo.IsBlock(id)) return null;
            string W(float w) => w.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " W";
            switch ((BlockType)id)
            {
                case BlockType.TitaniumOre: case BlockType.DiamondOre: case BlockType.UraniumOre: case BlockType.RichUraniumOre: return "Needs a tier 3 drill";
                case BlockType.UraniumReactor: return "Burns uranium fuel rods, makes " + W(TitaniumSettings.ReactorW) + "\nA rod lasts " + TitaniumSettings.RodSeconds.ToString("0") + " seconds";
                case BlockType.TitaniumFurnace: return "Smelts " + TitaniumSettings.FurnaceSpeed.ToString("0.#") + " times as fast as an electric furnace\nUses " + W(TitaniumSettings.FurnaceW);
                case BlockType.TitaniumMacerator: return TitaniumSettings.MaceratorDust + " dusts from every ore\nUses " + W(TitaniumSettings.MaceratorW);
                case BlockType.TitaniumSmasher: return "A plate every " + TitaniumSettings.SmasherSeconds.ToString("0.#") + " seconds\nUses " + W(TitaniumSettings.SmasherW);
                case BlockType.TitaniumBatteryBox: return "Stores " + TitaniumSettings.BatteryWh.ToString("0") + " Wh";
                case BlockType.TitaniumSolarPanel: return "Up to " + W(TitaniumSettings.SolarW) + " in full sun";
                case BlockType.TitaniumGenerator: return "Burns gasoline, makes " + W(TitaniumSettings.GeneratorW);
                case BlockType.TitaniumRefinery: return TitaniumSettings.RefineryGasoline + " gasoline from every " + IndustrialSettings.RefineryOilPerBatch.ToString("0") + " L of oil\nUses " + W(TitaniumSettings.RefineryW);
                case BlockType.TitaniumExtractor: return "Uses " + W(TitaniumSettings.ExtractorW);
                case BlockType.TitaniumCable: return "Carries " + W(TitaniumSettings.CableW);
                case BlockType.TitaniumCrate: return TitaniumSettings.CrateSlots + " slots";
                default: return null;
            }
        }
    }
}
