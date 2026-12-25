using UnityEngine;

namespace Autonomia
{
    /// <summary>What the blocks and items of the deep dark update are called and look like, asked from Items/Items.cs.</summary>
    public static class DeepItems
    {
        public static bool IsOre(BlockType t) => t >= BlockType.LithiumOre && t <= BlockType.IridiumOre;
        /// <summary>The ores a tier 3 drill is needed for: silver and tungsten, and everything on the moon.</summary>
        public static bool IsHardOre(BlockType t) => t >= BlockType.SilverOre && t <= BlockType.IridiumOre;
        public static bool IsMoonOre(BlockType t) => t >= BlockType.PlatinumOre && t <= BlockType.IridiumOre;
        public static bool IsMachine(BlockType t) => t >= BlockType.HugeCraftingTable && t <= BlockType.TitaniumQuarry;
        public static bool IsJungle(BlockType t) => t >= BlockType.JungleMoss && t <= BlockType.JungleFern;
        /// <summary>The automatic crafting tables: 3, 4 or 5 slots wide (0 = not one).</summary>
        public static int AutoSize(BlockType t) => t == BlockType.AutoCraftingTable ? 3 : t == BlockType.AutoCraftingTable4 ? 4 : t == BlockType.AutoCraftingTable5 ? 5 : 0;

        public static string Name(BlockType t)
        {
            switch (t)
            {
                case BlockType.HeliumOre: return "Helium-3 ice";
                case BlockType.HugeCraftingTable: return "5x5 crafting table";
                case BlockType.AutoCraftingTable4: return "Automatic crafting table (4x4)";
                case BlockType.AutoCraftingTable5: return "Automatic crafting table (5x5)";
                case BlockType.ResearchTable: return "AI research table";
                case BlockType.ServerRack: return "Server rack";
                case BlockType.ArmorWorkbench: return "Power armor workbench";
                case BlockType.BlastFurnace: return "Super-hot blast furnace";
                default: return null;   // the rest are named after their id ("Silver ore")
            }
        }

        public static string Name(ItemId id)
        {
            switch (id)
            {
                case ItemId.LithiumOreChunk: return "Lithium ore";
                case ItemId.LithiumDust: return "Lithium dust";
                case ItemId.LithiumIngot: return "Lithium ingot";
                case ItemId.SilverOreChunk: return "Silver ore";
                case ItemId.SilverDust: return "Silver dust";
                case ItemId.SilverIngot: return "Silver ingot";
                case ItemId.SilverPlate: return "Silver plate";
                case ItemId.TungstenOreChunk: return "Tungsten ore";
                case ItemId.TungstenDust: return "Tungsten dust";
                case ItemId.TungstenIngot: return "Tungsten ingot";
                case ItemId.TungstenPlate: return "Tungsten plate";
                case ItemId.LithiumCell: return "Lithium battery cell";
                case ItemId.SilverWire: return "Silver wire";
                case ItemId.SilverCoil: return "Silver coil";
                case ItemId.SilverCircuit: return "Silver electronic circuit";
                case ItemId.ProcessorBlade: return "Processor blade";
                case ItemId.SilverProcessor: return "Silver AI processor";
                case ItemId.TungstenCarbide: return "Tungsten carbide";
                case ItemId.TungstenBlade: return "Tungsten blade";
                case ItemId.Servo: return "Servo motor";
                case ItemId.ArmorFrame: return "Powered armor frame";
                case ItemId.PowerCore: return "Power core";
                case ItemId.DataCartridge: return "Data cartridge";
                case ItemId.AdvancedCartridge: return "Advanced data cartridge";
                case ItemId.PowerHelmet: return "Power armor helmet";
                case ItemId.PowerChestplate: return "Power armor chestplate";
                case ItemId.PowerGreaves: return "Power armor greaves";
                case ItemId.PowerClaw: return "Power claw";
                case ItemId.RocketNozzle: return "Tungsten rocket nozzle";
                case ItemId.PlatinumOreChunk: return "Platinum ore";
                case ItemId.PlatinumDust: return "Platinum dust";
                case ItemId.PlatinumIngot: return "Platinum ingot";
                case ItemId.PlatinumPlate: return "Platinum plate";
                case ItemId.LuniteCrystal: return "Lunite crystal";
                case ItemId.HeliumCell: return "Helium-3 cell";
                case ItemId.IridiumOreChunk: return "Iridium ore";
                case ItemId.IridiumDust: return "Iridium dust";
                case ItemId.IridiumIngot: return "Iridium ingot";
                case ItemId.IridiumPlate: return "Iridium plate";
                case ItemId.StalkerEye: return "Stalker's eye";
                default: return null;
            }
        }

        static readonly Color Silver = new Color(0.86f, 0.90f, 0.94f), Tungsten = new Color(0.36f, 0.44f, 0.40f), Lithium = new Color(0.86f, 0.74f, 0.80f),
            Platinum = new Color(0.90f, 0.89f, 0.82f), Iridium = new Color(0.76f, 0.73f, 0.92f), Suit = new Color(0.30f, 0.36f, 0.46f), Data = new Color(0.25f, 0.75f, 0.85f);

        public static Color? Colour(BlockType t)
        {
            switch (t)
            {
                case BlockType.LithiumOre: return new Color(0.55f, 0.48f, 0.52f);
                case BlockType.SilverOre: return new Color(0.50f, 0.54f, 0.58f);
                case BlockType.TungstenOre: return new Color(0.22f, 0.28f, 0.25f);
                case BlockType.PlatinumOre: return new Color(0.60f, 0.59f, 0.54f);
                case BlockType.LuniteOre: return new Color(0.44f, 0.46f, 0.80f);
                case BlockType.HeliumOre: return new Color(0.72f, 0.62f, 0.36f);
                case BlockType.IridiumOre: return new Color(0.36f, 0.32f, 0.40f);
                case BlockType.JungleMoss: return new Color(0.16f, 0.33f, 0.22f);
                case BlockType.JungleLog: return new Color(0.24f, 0.25f, 0.21f);
                case BlockType.JungleLeaves: case BlockType.JungleVine: case BlockType.JungleFern: return new Color(0.17f, 0.42f, 0.27f);
            }
            return IsMachine(t) ? new Color(0.45f, 0.55f, 0.66f) : (Color?)null;
        }

        public static Color? Colour(ItemId id)
        {
            if (id >= ItemId.LithiumOreChunk && id <= ItemId.LithiumIngot || id == ItemId.LithiumCell) return Lithium;
            if (id >= ItemId.SilverOreChunk && id <= ItemId.SilverPlate || id >= ItemId.SilverWire && id <= ItemId.SilverCircuit) return Silver;
            if (id >= ItemId.TungstenOreChunk && id <= ItemId.TungstenPlate || id == ItemId.TungstenCarbide || id == ItemId.TungstenBlade || id == ItemId.RocketNozzle) return Tungsten;
            if (id >= ItemId.PlatinumOreChunk && id <= ItemId.PlatinumPlate) return Platinum;
            if (id >= ItemId.IridiumOreChunk && id <= ItemId.IridiumPlate) return Iridium;
            if (id == ItemId.LuniteCrystal) return new Color(0.62f, 0.70f, 1f);
            if (id == ItemId.HeliumCell) return new Color(1f, 0.88f, 0.55f);
            if (id == ItemId.StalkerEye) return new Color(0.92f, 0.95f, 0.85f);
            if (id >= ItemId.ProcessorBlade && id <= ItemId.SilverProcessor || id == ItemId.DataCartridge || id == ItemId.AdvancedCartridge) return Data;
            return id >= ItemId.Servo && id <= ItemId.PowerClaw ? Suit : (Color?)null;
        }

        public static string Code(ItemId id)
        {
            string name = Name(id);
            if (name == null) return null;
            int space = name.IndexOf(' ');
            return space < 0 ? name.Substring(0, 2) : name.Substring(0, 1) + char.ToUpperInvariant(name[space + 1]);
        }

        static string W(float w) => w.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " W";

        /// <summary>Tooltip lines, or null.</summary>
        public static string Info(ushort id)
        {
            string s = InfoOf(id);
            return Research.Needs(id) is ResearchProject p ? (s == null ? "" : s + "\n") + (Research.Has(p) ? "Researched" : "Needs research: " + p.Name) : s;
        }

        static string InfoOf(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.TungstenOreChunk: case ItemId.TungstenDust: case ItemId.IridiumOreChunk: case ItemId.IridiumDust: return "Only the super-hot blast furnace melts it";
                case ItemId.SilverOreChunk: case ItemId.SilverDust: case ItemId.LithiumOreChunk: case ItemId.LithiumDust: case ItemId.PlatinumOreChunk: case ItemId.PlatinumDust: return "Only an electric furnace gets hot enough for it";
                case ItemId.DataCartridge: return "Research at an AI research table uses these up";
                case ItemId.AdvancedCartridge: return "For the harder research of tier 3";
                case ItemId.ProcessorBlade: return "Goes in a server rack\n" + DeepSettings.BladeWork.ToString("0.#") + " calculation a second for " + W(DeepSettings.BladeW);
                case ItemId.SilverProcessor: return "Goes in a server rack\n" + DeepSettings.SilverWork.ToString("0.#") + " calculations a second for " + W(DeepSettings.SilverW);
                case ItemId.HeliumCell: return "Fuel for the uranium reactor, better than a fuel rod";
                case ItemId.StalkerEye: return "It still looks at you";
                case ItemId.PowerHelmet: case ItemId.PowerChestplate: case ItemId.PowerGreaves: case ItemId.PowerClaw: return "Upgrade it at a power armor workbench\nCharge it on a charging table";
            }
            if (!ItemInfo.IsBlock(id)) return null;
            var b = (BlockType)id;
            int auto = AutoSize(b);
            if (auto > 0) return "Crafts one thing over and over\nItems come in and go out through pipes\nUses " + W(DeepSettings.AutoW[auto - 3]);
            switch (b)
            {
                case BlockType.LithiumOre: return "Needs an industrial drill";
                case BlockType.SilverOre: case BlockType.TungstenOre: case BlockType.PlatinumOre: case BlockType.LuniteOre: case BlockType.HeliumOre: return "Needs a tier 3 drill";
                case BlockType.IridiumOre: return "Only where a meteor came down on the moon\nNeeds a tier 3 drill";
                case BlockType.BlastFurnace: return "Melts tungsten and iridium, and everything an electric furnace does\nUses " + W(DeepSettings.BlastW);
                case BlockType.ResearchTable: return "Wire it to server racks and feed it data cartridges\nWhat it finds out, everyone in the world can make";
                case BlockType.ServerRack: return "Holds " + DeepSettings.RackSlots + " processors, wired to an AI research table";
                case BlockType.ArmorWorkbench: return "Upgrades power armor and the power claw, piece by piece";
                case BlockType.TitaniumQuarry: return Quarry.AdvancedWidth + " x " + Quarry.AdvancedWidth + ", digs hard stone and every ore of tier 3\nUses " + W(DeepSettings.QuarryW);
                default: return null;
            }
        }
    }
}
