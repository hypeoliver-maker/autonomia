using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Everything that can sit in an inventory slot. Ids 1..255 are blocks (BlockType, so a block in
    /// your hand is just its block id); ids from 256 up are items that are not blocks (tools, ingots,
    /// food...). Ids are saved: only ever add new ones at the end.
    /// </summary>
    public enum ItemId : ushort
    {
        None = 0,
        RecipeBook = 256,
        Flint,
        IronPebble,
        Stick,
        FlintAxe,
        IronAxe,
        IronPickaxe,
        TreeTap,
        Rubber,
        Charcoal,
        Coal,
        IronOreChunk,
        CopperOreChunk,
        TinOreChunk,
        Cobaltine,
        IronIngot,
        CopperIngot,
        TinIngot,
        BatteryCell,
        RawChicken,
        CookedChicken,
        Cheeseburger,      // dev mode only: fills health and food completely
        QuantumDrill,      // dev mode only: breaks anything very fast, never wears out
        TinWire,           // a crafting part (not placed in the world)
        TinWireCoil,       // tin wire wound around a copper core: the heart of a battery cell
        ElectronicCircuit, // the game's stand-in for redstone: a part for electric machines
        SiliconWafer,      // glass smelted again in the electric furnace: needed for solar panels
        CopperCoil,        // copper wire around an iron core: the heart of a generator
        DenseCopperCoil,   // a coil of coils, for later (tier 2) machines
        RawRubber,         // sticky sap from a tree tap: smelt it into rubber
        LanternHelmet,     // keep it in your inventory: lights your way (H turns the lamp on and off)
        IronSword,         // the first real weapon (goblins!)
        Hammer,
        IronPlate,
        CopperPlate,
        TinPlate,
        MachineCasing,
        IronGear,
        AdvancedCircuit,
        BasicDrill,
        IndustrialDrill,
        Chisel,            // iron plate on a stick: right click marble or sandstone to cut it into its other forms
        QuantumCircuit,    // found only in the crate of a crashed ship: a part for later recipes
        GoblinRelic,       // the special find in a goblin fort's treasure room (what it does is not decided yet)
        Berries,           // picked from a berry bush (right click it); it grows them back
        FlintKnifeHead,    // two flint knapped together (or one flint, worked with a flint knife)
        FlintKnife,        // cuts planks into sticks, knaps flint; a weak first weapon
        FlintSaw,          // saws logs into planks: needed for most wooden things
        Ruby,              // a red gem from ruby ore (no smelting): makes tools a little faster than iron
        RubyPickaxe,
        RubyAxe,
        RubySword,
        CactusSubstance,   // smelted from cactus (desert): makes an item pipe waterproof
        // Dusts (grinder and macerator, Machines/Processing.cs): each smelts back into its ingot.
        IronDust,
        CopperDust,
        TinDust,
        CoalDust,          // ground coal: thin carbon plating, refined iron
        BronzeDust,        // tin dust + copper dust
        RefinedIronDust,   // coal dust + iron dust
        BronzeIngot,
        RefinedIronIngot,
        BronzePlate,
        RefinedIronPlate,
        BronzeCasing,      // 8 bronze plates around a stick: the casing of the bronze machines
        IndustrialCircuit, // the electronic circuit with a tin coil and refined iron
        ThinCarbonPlating, // 2 coal dust pressed together: part of a solar panel
        Sapphire,          // a blue gem from sapphire ore, beside lava in regular stone: a better ruby (what it makes is not decided yet)
        IronCrateUpgrade,
        BronzeCrateUpgrade,
        GoldCrateUpgrade,
        GoldIngot,
        GoldPlate,
        RelicOfWar,        // 1 ruby, 3 gold plates, 2 refined iron: the heart of the chunk totem (Machines/ChunkTotem.cs)
        // Grid monitor parts (Machines/GridMonitor.cs).
        BauxiteIngot,      // smelted from bauxite ore
        BauxitePlate,      // a bauxite ingot on the anvil or in the ingot smasher
        BauxiteCasing,     // "Bauxite plate casing": 8 bauxite plates around a stick, like the bronze casing
        GoldCoil,          // 4 gold plates around a copper coil
        // Industrial tier 2 (Oliver, 21 Dec 2026).
        AdvancedIndustrialCircuit, // the industrial electronic circuit with a gold coil: for the advanced industrial machines
        DenseGoldCable,    // golden power cable wound around a gold coil
        CarbonSupportCasing, // "Carbon machine support casing": thin carbon plating around a machine casing
        Gasoline,          // made from oil in the refinery; the gasoline generator burns it
        // Tier 3 (Tier3/, numbers in Tier3/Tier3Settings.cs).
        // The live game of 21 Dec 2026 already saved these four ids (337-340): never move them. New items go after VoltiteDrill.
        Voltite,           // the white crystal an explosive charge frees from Voltite ore: the gate to tier 3
        OilCanister,       // retired: the first version of the charge used it. Kept so saved worlds load; nothing makes or uses it now
        ExplosiveCharge,   // gasoline in a machine casing: right click it against Voltite to blow that block free
        VoltiteDrill,      // tier 3 drill: mines the hard stone layer
        // Armor (Items/Armor.cs): 7 tiers of helmet, chestplate and greaves in this order. Keep the 21 together and in order.
        // GoldCoil + 5 .. + 8 are the tier 3 items of the live game (Voltite, OilCanister, ExplosiveCharge, VoltiteDrill): saved worlds already hold them.
        IronHelmet = GoldCoil + 9,
        IronChestplate,
        IronGreaves,
        RubyHelmet,
        RubyChestplate,
        RubyGreaves,
        RefinedHelmet,
        RefinedChestplate,
        RefinedGreaves,
        SapphireHelmet,
        SapphireChestplate,
        SapphireGreaves,
        KelvarHelmet,
        KelvarChestplate,
        KelvarGreaves,
        AdvancedKelvarHelmet,
        AdvancedKelvarChestplate,
        AdvancedKelvarGreaves,
        PlatinumHelmet,
        PlatinumChestplate,
        PlatinumGreaves,
        HeavyCompressedCarbon, // 4 thin carbon plating pressed together: what Kelvar armor is made of
        TitaniumPlatinumPlate, // placeholder material for the endgame armor (no platinum or titanium ore yet)
        Jetpack,           // back slot (Items/Packs.cs)
        BatteryPack,       // back slot (Items/Packs.cs)
        Hoverpack,         // back slot (Items/Packs.cs)
        Wristwatch,        // wrist slot (Items/Packs.cs)
        RawFish = 368,    // 341-367 reserved for armor and equipment
        CookedFish,
        NickelIngot = 370,
        NickelWire,
        NickelWireCoil,
        NickelBatteryCell,
        CopperCasing,
        CarbonFiber,
        // Animals from here on: goats, pigs, deer, foxes and rabbits (Assets/Scripts/Animals/).
        RawMeat = 390,             // from goats, pigs, deer and foxes (Assets/Scripts/Animals/)
        CookedMeat,
        // Farming (Oliver, 21 Dec 2026; Assets/Scripts/Farming/). Crops and seeds are in the order of CropKind.
        Hoe = 392,                 // right click grass or dirt: tilled soil for seeds
        Beetroot = 393, Kale = 394, Onion = 395, Beans = 396, Wheat = 397,
        BeetrootSeeds = 398, KaleSeeds = 399, OnionSeeds = 400, BeanSeeds = 401, WheatSeeds = 402,
        // The overnight pass (22 Dec 2026)
        Motor = 403, Chainsaw = 404,
        // Cooking (the combat update, 22 Dec 2026): what each does is in Items/Meals.cs
        Dough = 405, Bread = 406, GardenSalad = 407, ChickenSoup = 408, HeartyStew = 409, FishAndGreens = 410, HunterSandwich = 411,
        CaveMushroom = 412, RoastedMushroom = 413,   // from the caves of tier 1 and 2 (World/MushroomPatches.cs); roasted in any furnace
        // Hearth and Home (22 Dec 2026). Every building piece has the item id 500 + its number in Home/HomeBlocks.cs (500-1523).
        IronSaw = 480, SapphireSaw = 481, RubySaw = 482,
        // Gears beyond iron, and the windmill's part (Oliver, 22 Dec 2026). Ids from 440: 405-439 are left to other branches.
        WoodenGear = 440, BronzeGear = 441, GoldGear = 442, SapphireGear = 443,
        WindTurbine = 444,         // goes in a windmill and wears out as it spins (Machines/Windmill.cs)
        // Tier 3 (Oliver, 24 Dec 2026; Tier3/Titanium.cs). Kept together: 420-432.
        UraniumOreChunk = 465, UraniumDust = 466, UraniumIngot = 467, UraniumRod = 468,   // tier 3 uranium
        SteelDust = 470, SteelIngot = 471, SteelPlate = 472,   // refined iron with more carbon: zip lines and factory pieces
        TitaniumOreChunk = 420, TitaniumDust = 421, TitaniumIngot = 422, TitaniumPlate = 423, Diamond = 424,
        TitaniumCasing = 425, TitaniumCircuit = 426, DiamondCircuit = 427, TitaniumCoil = 428, TitaniumBatteryCell = 429,
        DiamondDrill = 430, DiamondSword = 431, TitaniumCrateUpgrade = 432,

        // Dwarf gold and the runes the last dwarf sells (Oliver, 25 Dec 2026; Kingdom/). Kept together: 445-455.
        GoldCoin = 445, SpeedRune1 = 446, SpeedRune2 = 447, SpeedRune3 = 448, ThriftRune1 = 449, ThriftRune2 = 450, ThriftRune3 = 451,
        BountyRune1 = 452, BountyRune2 = 453, BountyRune3 = 454, StorageRune = 455,

        // The deep dark (Oliver, 25 Dec 2026; DeepDark/DeepItems.cs). Ids from 1600: 500-1523 are building pieces.
        LithiumOreChunk = 1600, LithiumDust = 1601, LithiumIngot = 1602, SilverOreChunk = 1603, SilverDust = 1604, SilverIngot = 1605, SilverPlate = 1606,
        TungstenOreChunk = 1607, TungstenDust = 1608, TungstenIngot = 1609, TungstenPlate = 1610, LithiumCell = 1611, SilverWire = 1612, SilverCoil = 1613,
        SilverCircuit = 1614, ProcessorBlade = 1615, SilverProcessor = 1616, TungstenCarbide = 1617, TungstenBlade = 1618, Servo = 1619, ArmorFrame = 1620,
        PowerCore = 1621, DataCartridge = 1622, AdvancedCartridge = 1623, PowerHelmet = 1624, PowerChestplate = 1625, PowerGreaves = 1626, PowerClaw = 1627,
        RocketNozzle = 1628, PlatinumOreChunk = 1629, PlatinumDust = 1630, PlatinumIngot = 1631, PlatinumPlate = 1632, LuniteCrystal = 1633, HeliumCell = 1634,
        IridiumOreChunk = 1635, IridiumDust = 1636, IridiumIngot = 1637, IridiumPlate = 1638, StalkerEye = 1639,
    }

    public enum ToolKind { None, Axe, Pickaxe, Drill }

    /// <summary>Names, looks, stack sizes, tools, food and fuel for every item id.</summary>
    public static class ItemInfo
    {
        public const int MaxStack = 64;

        public static bool IsBlock(ushort id) => id > 0 && id < 256;

        public static string Name(ushort id)
        {
            if (IsBlock(id)) return BlockName((BlockType)id);
            if (HomeBlocks.OfItem(id) is HomeDef piece) return piece.Name;
            if (Titanium.Name((ItemId)id) is string made) return made;
            if (Runes.Name((ItemId)id) is string rune) return rune;
            if (DeepItems.Name((ItemId)id) is string deep) return deep;
            switch ((ItemId)id)
            {
                case ItemId.SteelDust: return "Steel dust";
                case ItemId.SteelIngot: return "Steel ingot";
                case ItemId.SteelPlate: return "Steel plate";
                case ItemId.IronSaw: return "Iron saw";
                case ItemId.SapphireSaw: return "Sapphire saw";
                case ItemId.RubySaw: return "Ruby saw";
                case ItemId.RecipeBook: return "Recipe book";
                case ItemId.FlintAxe: return "Flint axe";
                case ItemId.IronAxe: return "Iron axe";
                case ItemId.IronSword: return "Iron sword";
                case ItemId.IronPickaxe: return "Iron pickaxe";
                case ItemId.TreeTap: return "Tree tap";
                case ItemId.IronPebble: return "Iron pebble";
                case ItemId.IronOreChunk: return "Iron ore";
                case ItemId.CopperOreChunk: return "Copper ore";
                case ItemId.TinOreChunk: return "Tin ore";
                case ItemId.IronIngot: return "Iron ingot";
                case ItemId.CopperIngot: return "Copper ingot";
                case ItemId.TinIngot: return "Tin ingot";
                case ItemId.IronGear: return "Iron gear";
                case ItemId.WoodenGear: return "Wooden gear";
                case ItemId.BronzeGear: return "Bronze gear";
                case ItemId.GoldGear: return "Gold gear";
                case ItemId.SapphireGear: return "Sapphire gear";
                case ItemId.WindTurbine: return "Wind turbine";
                case ItemId.AdvancedCircuit: return "Advanced electronic circuit";
                case ItemId.QuantumCircuit: return "Quantum component";
                case ItemId.GoblinRelic: return "Goblin war relic";
                case ItemId.CactusSubstance: return "Cactus substance";
                case ItemId.BasicDrill: return "Drill";
                case ItemId.IndustrialDrill: return "Advanced drill";
                case ItemId.IronPlate: return "Iron plate";
                case ItemId.CopperPlate: return "Copper plate";
                case ItemId.TinPlate: return "Tin plate";
                case ItemId.MachineCasing: return "Machine casing";
                case ItemId.RawFish: return "Raw fish";
                case ItemId.CookedFish: return "Cooked fish";
                case ItemId.BatteryCell: return "Battery cell";
                case ItemId.NickelBatteryCell: return "Industrial battery cell";
                case ItemId.NickelIngot: return "Nickel ingot";
                case ItemId.NickelWire: return "Nickel wire";
                case ItemId.NickelWireCoil: return "Nickel wiring coil";
                case ItemId.CopperCasing: return "Copper casing";
                case ItemId.CarbonFiber: return "Carbon fiber";
                case ItemId.RawChicken: return "Raw chicken";
                case ItemId.CookedChicken: return "Cooked chicken";
                case ItemId.RawMeat: return "Raw meat";
                case ItemId.CookedMeat: return "Cooked meat";
                case ItemId.QuantumDrill: return "Quantum drill";
                case ItemId.Motor: return "Motor";
                case ItemId.Dough: return "Dough";
                case ItemId.Bread: return "Bread";
                case ItemId.GardenSalad: return "Garden salad";
                case ItemId.ChickenSoup: return "Chicken soup";
                case ItemId.HeartyStew: return "Hearty stew";
                case ItemId.FishAndGreens: return "Fish and greens";
                case ItemId.HunterSandwich: return "Hunter's sandwich";
                case ItemId.CaveMushroom: return "Cave mushroom";
                case ItemId.RoastedMushroom: return "Roasted mushroom";
                case ItemId.Chainsaw: return "Chainsaw";
                case ItemId.TinWire: return "Tin wire";
                case ItemId.TinWireCoil: return "Tin wire coil";
                case ItemId.ElectronicCircuit: return "Electronic circuit";
                case ItemId.SiliconWafer: return "Silicon wafer";
                case ItemId.CopperCoil: return "Copper coil";
                case ItemId.DenseCopperCoil: return "Dense copper coil";
                case ItemId.RawRubber: return "Raw rubber";
                case ItemId.LanternHelmet: return "Lantern helmet";
                case ItemId.FlintKnifeHead: return "Flint knife head";
                case ItemId.FlintKnife: return "Flint knife";
                case ItemId.FlintSaw: return "Flint saw";
                case ItemId.RubyPickaxe: return "Ruby pickaxe";
                case ItemId.RubyAxe: return "Ruby axe";
                case ItemId.RubySword: return "Ruby sword";
                case ItemId.IronDust: return "Iron dust";
                case ItemId.CopperDust: return "Copper dust";
                case ItemId.TinDust: return "Tin dust";
                case ItemId.CoalDust: return "Coal dust";
                case ItemId.BronzeDust: return "Bronze dust";
                case ItemId.RefinedIronDust: return "Refined iron dust";
                case ItemId.BronzeIngot: return "Bronze ingot";
                case ItemId.RefinedIronIngot: return "Refined iron ingot";
                case ItemId.BronzePlate: return "Bronze plate";
                case ItemId.RefinedIronPlate: return "Refined iron plate";
                case ItemId.BronzeCasing: return "Bronze casing";
                case ItemId.IndustrialCircuit: return "Industrial electronic circuit";
                case ItemId.ThinCarbonPlating: return "Thin carbon plating";
                case ItemId.Sapphire: return "Sapphire";
                case ItemId.IronCrateUpgrade: return "Iron crate upgrade";
                case ItemId.BronzeCrateUpgrade: return "Bronze crate upgrade";
                case ItemId.GoldCrateUpgrade: return "Gold crate upgrade";
                case ItemId.GoldIngot: return "Gold ingot";
                case ItemId.GoldPlate: return "Gold plate";
                case ItemId.RelicOfWar: return "Relic of War";
                case ItemId.BauxiteIngot: return "Bauxite ingot";
                case ItemId.BauxitePlate: return "Bauxite plate";
                case ItemId.BauxiteCasing: return "Bauxite plate casing";
                case ItemId.GoldCoil: return "Gold coil";
                case ItemId.AdvancedIndustrialCircuit: return "Advanced industrial electronic circuit";
                case ItemId.DenseGoldCable: return "Dense gold cable";
                case ItemId.CarbonSupportCasing: return "Carbon machine support casing";
                case ItemId.Gasoline: return "Gasoline";
                case ItemId.Voltite: return "Voltite";
                case ItemId.OilCanister: return "Oil canister (old)";
                case ItemId.ExplosiveCharge: return "Explosive charge";
                case ItemId.VoltiteDrill: return "Voltite drill";
                default: return Crops.IsSeed(id) ? Crops.SeedName(Crops.KindOf(id)) : Armor.NameOf(id) ?? ((ItemId)id).ToString();
            }
        }

        static string BlockName(BlockType b)
        {
            if (Titanium.Name(b) is string made) return made;
            if (Runes.Name(b) is string old) return old;
            if (DeepItems.Name(b) is string deep) return deep;
            switch (b)
            {
                case BlockType.Crate: return "Crate";
                case BlockType.RuinBrick: return "Ruin brick";
                case BlockType.Anvil: return "Anvil";
                case BlockType.Quarry: return "Quarry";
                case BlockType.ItemPump: return "Item pump";
                case BlockType.TransportPipe: return "Item pipe";
                case BlockType.ValvePipe: return "Valve pipe (one way)";
                case BlockType.SortingPipe: return "Sorting pipe";
                case BlockType.GoldPipe: return "Gold pipe (fast)";
                case BlockType.TeleportPipe: return "Teleport pipe";
                case BlockType.TeleportCable: return "Teleport power cable";
                case BlockType.FluidPipe: return "Waterproof pipe";
                case BlockType.FluidTank: return "Tank";
                case BlockType.FluidPump: return "Fluid pump";
                case BlockType.SoftStone: return "Soft stone";
                case BlockType.HardStone: return "Hard stone";
                case BlockType.Stone: return "Stone";
                case BlockType.Oil: return "Oil";
                case BlockType.Fire: return "Fire";
                case BlockType.OilStone: return "Oil-stained stone";
                case BlockType.ClayKiln: return "Clay kiln";
                case BlockType.CraftingTable: return "Crafting table";
                case BlockType.BatteryBox: return "Battery box";
                case BlockType.IndustrialBatteryBox: return "Industrial battery box";
                case BlockType.IndustrialSolarPanel: return "Industrial solar panel";
                case BlockType.AdvancedIndustrialSolarPanel: return "Advanced industrial solar panel";
                case BlockType.RubberLog: return "Rubber log";
                case BlockType.ElectricFurnace: return "Electric furnace";
                case BlockType.SolarPanel: return "Solar panel";
                case BlockType.CopperWire: return "Copper wire";
                case BlockType.InsulatedCopperWire: return "Insulated copper wire";
                case BlockType.FlintPebble: return "Flint";
                case BlockType.IronPebble: return "Iron pebble";
                case BlockType.StonePebble: case BlockType.RegularStonePebble: case BlockType.HardStonePebble: return "Stone pebble";
                case BlockType.GrassHalf: return "Half grass block";
                case BlockType.DirtHalf: return "Half dirt block";
                case BlockType.SoftStoneHalf: return "Half soft stone";
                case BlockType.StoneHalf: return "Half stone";
                case BlockType.HardStoneHalf: return "Half hard stone";
                case BlockType.RoofSpike: return "Stone spike";
                case BlockType.SaplingOak: return "Oak sapling";
                case BlockType.SaplingPine: return "Pine sapling";
                case BlockType.SaplingRubber: return "Rubber sapling";
                case BlockType.BerryBushPicked: return "Berry bush (picked)";
                case BlockType.CaveMushroom: return "Cave mushrooms";
                case BlockType.LooseStick: return "Stick";
                case BlockType.WoodDoor: case BlockType.WoodDoorTop: case BlockType.WoodDoorOpen: case BlockType.WoodDoorOpenTop: return "Wooden door";
                case BlockType.WoodFence: return "Wooden fence";
                case BlockType.WoodGate: case BlockType.WoodGateOpen: return "Wooden gate";
                case BlockType.WoodRoof: case BlockType.WoodRoofEast: case BlockType.WoodRoofSouth: case BlockType.WoodRoofWest: return "Wooden roof";
                case BlockType.RubyOre: return "Ruby ore";
                case BlockType.CoalOreT2: return "Coal ore (tier 2)";
                case BlockType.IronOreT2: return "Iron ore (tier 2)";
                case BlockType.CopperOreT2: return "Copper ore (tier 2)";
                case BlockType.TinOreT2: return "Tin ore (tier 2)";
                case BlockType.RubyOreT2: return "Ruby ore (tier 2)";
                case BlockType.BeaconLit: return "Beacon (line on)";
                case BlockType.AutoTreeTap: return "Automatic tree tap";
                case BlockType.GroundPump: return "Pump";
                case BlockType.GoldCable: return "Golden power cable";
                case BlockType.LargeCraftingTable: return "4x4 crafting table";
                case BlockType.AutoCraftingTable: return "Automatic crafting table (3x3)";
                case BlockType.AutoFarm: return "Automatic farming block";
                case BlockType.IndustrialAutoFarm: return "Industrial automatic farming block";
                case BlockType.AdvancedAutoFarm: return "Tier 3 automatic farming block";
                case BlockType.MoonDust: return "Moon dust";
                case BlockType.MoonRock: return "Moon rock";
                case BlockType.RocketPad: return "Launch platform";
                case BlockType.Rocket: case BlockType.RocketHull: return "Rocket";
                default:
                {
                    if (Crops.IsCrop(b)) return Crops.BlockName(b);
                    // CoalOre -> "Coal ore", PineNeedles -> "Pine needles"
                    string s = b.ToString();
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < s.Length; i++)
                    {
                        if (i > 0 && char.IsUpper(s[i])) { sb.Append(' '); sb.Append(char.ToLower(s[i])); }
                        else sb.Append(s[i]);
                    }
                    return sb.ToString();
                }
            }
        }

        /// <summary>Main colour of the item's (rough) inventory icon.</summary>
        public static Color Colour(ushort id)
        {
            if (IsBlock(id)) return BlockColour((BlockType)id);
            if (Titanium.Colour((ItemId)id) is Color metal) return metal;
            if (Runes.Colour((ItemId)id) is Color rune) return rune;
            if (DeepItems.Colour((ItemId)id) is Color deep) return deep;
            switch ((ItemId)id)
            {
                case ItemId.RecipeBook: return new Color(0.55f, 0.25f, 0.15f);
                case ItemId.Flint: return new Color(0.2f, 0.2f, 0.24f);
                case ItemId.IronPebble: return new Color(0.55f, 0.36f, 0.26f);
                case ItemId.Stick: return new Color(0.55f, 0.40f, 0.22f);
                case ItemId.FlintAxe: return new Color(0.35f, 0.35f, 0.40f);
                case ItemId.IronAxe:
                case ItemId.IronPickaxe: return new Color(0.78f, 0.78f, 0.80f);
                case ItemId.TreeTap: return new Color(0.62f, 0.48f, 0.28f);
                case ItemId.Rubber: return new Color(0.12f, 0.12f, 0.12f);
                case ItemId.Charcoal: return new Color(0.15f, 0.12f, 0.10f);
                case ItemId.Coal: return new Color(0.06f, 0.06f, 0.07f);
                case ItemId.IronOreChunk: return new Color(0.70f, 0.55f, 0.45f);
                case ItemId.CopperOreChunk: return new Color(0.80f, 0.50f, 0.30f);
                case ItemId.TinOreChunk: return new Color(0.72f, 0.74f, 0.76f);
                case ItemId.Cobaltine: return new Color(0.15f, 0.35f, 0.95f);
                case ItemId.IronIngot: return new Color(0.85f, 0.85f, 0.88f);
                case ItemId.CopperIngot: return new Color(0.90f, 0.52f, 0.28f);
                case ItemId.TinIngot: return new Color(0.80f, 0.82f, 0.86f);
                case ItemId.IronGear: return new Color(0.52f, 0.56f, 0.62f);
                case ItemId.AdvancedCircuit: return new Color(0.12f, 0.52f, 0.58f);
                case ItemId.QuantumCircuit: return new Color(0.55f, 0.25f, 0.90f);
                case ItemId.GoblinRelic: return new Color(0.85f, 0.68f, 0.18f);
                case ItemId.CactusSubstance: return new Color(0.42f, 0.62f, 0.28f);
                case ItemId.BasicDrill: return new Color(0.89f, 0.58f, 0.15f);
                case ItemId.Motor: return new Color(0.62f, 0.40f, 0.26f);
                case ItemId.Chainsaw: return new Color(0.90f, 0.36f, 0.16f);
                case ItemId.IndustrialDrill: return new Color(0.24f, 0.42f, 0.81f);
                case ItemId.Hammer: return new Color(0.45f, 0.40f, 0.34f);
                case ItemId.Chisel: return new Color(0.70f, 0.71f, 0.74f);
                case ItemId.GoldIngot: case ItemId.GoldPlate: case ItemId.GoldCrateUpgrade: return new Color(.93f,.68f,.18f);
                case ItemId.IronCrateUpgrade:
                case ItemId.IronPlate: return new Color(0.64f, 0.65f, 0.69f);
                case ItemId.CopperPlate: return new Color(0.84f, 0.43f, 0.23f);
                case ItemId.TinPlate: return new Color(0.70f, 0.84f, 0.92f);
                case ItemId.MachineCasing: return new Color(0.28f, 0.35f, 0.42f);
                case ItemId.BatteryCell: return new Color(0.25f, 0.75f, 0.30f);
                case ItemId.RawFish: return new Color(.25f,.73f,.70f);
                case ItemId.CookedFish: return new Color(.94f,.55f,.21f);
                case ItemId.NickelBatteryCell: return new Color(0.30f, 0.58f, 0.72f);
                case ItemId.NickelIngot: case ItemId.NickelWire: case ItemId.NickelWireCoil: return new Color(0.65f, 0.70f, 0.61f);
                case ItemId.CopperCasing: return new Color(0.76f, 0.38f, 0.20f);
                case ItemId.CarbonFiber: return new Color(0.20f, 0.23f, 0.26f);
                case ItemId.RawChicken: return new Color(0.95f, 0.70f, 0.65f);
                case ItemId.CookedChicken: return new Color(0.70f, 0.42f, 0.18f);
                case ItemId.RawMeat: return new Color(0.78f, 0.24f, 0.22f);
                case ItemId.CookedMeat: return new Color(0.45f, 0.24f, 0.12f);
                case ItemId.Dough: return new Color(0.93f, 0.86f, 0.70f);
                case ItemId.Bread: return new Color(0.78f, 0.52f, 0.24f);
                case ItemId.GardenSalad: return new Color(0.35f, 0.62f, 0.22f);
                case ItemId.ChickenSoup: return new Color(0.90f, 0.70f, 0.28f);
                case ItemId.HeartyStew: return new Color(0.52f, 0.26f, 0.12f);
                case ItemId.FishAndGreens: return new Color(0.90f, 0.58f, 0.32f);
                case ItemId.HunterSandwich: return new Color(0.70f, 0.42f, 0.18f);
                case ItemId.CaveMushroom: return new Color(0.80f, 0.56f, 0.28f);
                case ItemId.RoastedMushroom: return new Color(0.50f, 0.28f, 0.12f);
                case ItemId.Cheeseburger: return new Color(0.95f, 0.75f, 0.20f);
                case ItemId.QuantumDrill: return new Color(0.70f, 0.30f, 0.95f);
                case ItemId.TinWire: return new Color(0.70f, 0.72f, 0.76f);
                case ItemId.TinWireCoil: return new Color(0.80f, 0.60f, 0.45f);
                case ItemId.ElectronicCircuit: return new Color(0.15f, 0.45f, 0.20f);
                case ItemId.SiliconWafer: return new Color(0.35f, 0.38f, 0.55f);
                case ItemId.CopperCoil: return new Color(0.80f, 0.45f, 0.22f);
                case ItemId.DenseCopperCoil: return new Color(0.60f, 0.30f, 0.12f);
                case ItemId.RawRubber: return new Color(0.85f, 0.78f, 0.40f);
                case ItemId.IronSword: return new Color(0.80f, 0.80f, 0.84f);
                case ItemId.LanternHelmet: return new Color(0.80f, 0.62f, 0.22f);
                case ItemId.Berries: return new Color(0.78f, 0.12f, 0.22f);
                case ItemId.FlintKnifeHead: return new Color(0.24f, 0.25f, 0.30f);
                case ItemId.FlintKnife: return new Color(0.30f, 0.30f, 0.35f);
                case ItemId.FlintSaw: return new Color(0.34f, 0.34f, 0.38f);
                case ItemId.Ruby: return new Color(0.80f, 0.08f, 0.18f);
                case ItemId.RubyPickaxe: case ItemId.RubyAxe: case ItemId.RubySword: return new Color(0.72f, 0.14f, 0.20f);
                case ItemId.IronDust: return new Color(0.58f, 0.58f, 0.60f);
                case ItemId.CopperDust: return new Color(0.86f, 0.50f, 0.30f);
                case ItemId.TinDust: return new Color(0.78f, 0.82f, 0.86f);
                case ItemId.CoalDust: return new Color(0.16f, 0.16f, 0.18f);
                case ItemId.BronzeDust: return new Color(0.74f, 0.52f, 0.24f);
                case ItemId.RefinedIronDust: return new Color(0.42f, 0.45f, 0.52f);
                case ItemId.BronzeIngot: return new Color(0.80f, 0.56f, 0.26f);
                case ItemId.RefinedIronIngot: return new Color(0.70f, 0.74f, 0.82f);
                case ItemId.BronzeCrateUpgrade:
                case ItemId.BronzePlate: return new Color(0.72f, 0.50f, 0.24f);
                case ItemId.RefinedIronPlate: return new Color(0.58f, 0.63f, 0.72f);
                case ItemId.SteelDust: return new Color(0.34f, 0.37f, 0.40f);
                case ItemId.SteelIngot: return new Color(0.66f, 0.69f, 0.71f);
                case ItemId.SteelPlate: return new Color(0.55f, 0.59f, 0.62f);
                case ItemId.BronzeCasing: return new Color(0.55f, 0.38f, 0.18f);
                case ItemId.IndustrialCircuit: return new Color(0.50f, 0.30f, 0.12f);
                case ItemId.ThinCarbonPlating: return new Color(0.10f, 0.10f, 0.12f);
                case ItemId.Sapphire: return new Color(0.16f, 0.32f, 0.86f);
                case ItemId.RelicOfWar: return new Color(0.62f, 0.12f, 0.20f);
                case ItemId.BauxiteIngot: return new Color(0.78f, 0.45f, 0.28f);
                case ItemId.BauxitePlate: return new Color(0.72f, 0.42f, 0.26f);
                case ItemId.BauxiteCasing: return new Color(0.56f, 0.32f, 0.20f);
                case ItemId.GoldCoil: return new Color(0.86f, 0.62f, 0.20f);
                case ItemId.AdvancedIndustrialCircuit: return new Color(0.80f, 0.60f, 0.16f);
                case ItemId.DenseGoldCable: return new Color(0.92f, 0.70f, 0.18f);
                case ItemId.CarbonSupportCasing: return new Color(0.16f, 0.17f, 0.20f);
                case ItemId.Gasoline: return new Color(0.92f, 0.78f, 0.22f);
                case ItemId.Voltite: return new Color(0.90f, 0.95f, 1.00f);
                case ItemId.OilCanister: return new Color(0.20f, 0.18f, 0.22f);
                case ItemId.ExplosiveCharge: return new Color(0.80f, 0.20f, 0.12f);
                case ItemId.VoltiteDrill: return new Color(0.88f, 0.92f, 0.98f);
                case ItemId.Hoe: return new Color(0.35f, 0.35f, 0.40f);
                default:
                    if (Crops.IsSeed(id)) return Color.Lerp(Crops.Colour(Crops.KindOf(id)), new Color(0.55f, 0.42f, 0.25f), 0.5f);
                    return Crops.IsProduce(id) ? Crops.Colour(Crops.KindOf(id)) : Armor.ColourOf(id) ?? Color.magenta;
            }
        }

        static Color BlockColour(BlockType b)
        {
            if (HalfBlocks.IsHalf(b)) b = HalfBlocks.FullOf(b);
            if (b == BlockType.RoofSpike || b == BlockType.RegularStonePebble) b = BlockType.Stone;
            if (b == BlockType.HardStonePebble) b = BlockType.HardStone;
            if (Titanium.Colour(b) is Color metal) return metal;
            if (Runes.Colour(b) is Color old) return old;
            if (DeepItems.Colour(b) is Color deep) return deep;
            switch (b)
            {
                case BlockType.Grass: return new Color(0.35f, 0.65f, 0.2f);
                case BlockType.Dirt: return new Color(0.5f, 0.33f, 0.18f);
                case BlockType.Stone: return new Color(0.5f, 0.5f, 0.52f);
                case BlockType.Oil: return new Color(0.06f, 0.05f, 0.07f);
                case BlockType.Fire: return new Color(1f, 0.55f, 0.1f);
                case BlockType.OilStone: return new Color(0.32f, 0.32f, 0.33f);
                case BlockType.SoftStone: return new Color(0.62f, 0.58f, 0.50f);
                case BlockType.HardStone: return new Color(0.27f, 0.27f, 0.31f);
                case BlockType.Sand: return new Color(0.86f, 0.8f, 0.56f);
                case BlockType.Clay: return new Color(0.6f, 0.63f, 0.7f);
                case BlockType.Snow: return new Color(0.94f, 0.96f, 1f);
                case BlockType.Log: return new Color(0.38f, 0.25f, 0.14f);
                case BlockType.RubberLog: return new Color(0.55f, 0.50f, 0.36f);
                case BlockType.PineLog: return new Color(0.42f, 0.29f, 0.20f);
                case BlockType.HomeCube: case BlockType.HomeShape: case BlockType.HomeDecor: return new Color(0.66f, 0.50f, 0.30f);
                case BlockType.Planks: return new Color(0.66f, 0.50f, 0.30f);
                case BlockType.CraftingTable: return new Color(0.72f, 0.56f, 0.34f);
                case BlockType.IronCrate: return Colour((ushort)ItemId.IronPlate);
                case BlockType.BronzeCrate: return Colour((ushort)ItemId.BronzePlate);
                case BlockType.GoldCrate: return Colour((ushort)ItemId.GoldPlate);
                case BlockType.Crate: return new Color(0.58f, 0.42f, 0.24f);
                case BlockType.ClayKiln: return new Color(0.72f, 0.38f, 0.22f);
                case BlockType.RuinBrick: return new Color(0.4f, 0.42f, 0.43f);
                case BlockType.Anvil: return new Color(.32f,.34f,.38f);
                case BlockType.Quarry: return new Color(0.75f, 0.41f, 0.18f);
                case BlockType.AdvancedQuarry: return new Color(0.86f, 0.56f, 0.13f);
                case BlockType.Windmill: return new Color(0.41f, 0.49f, 0.63f);
                case BlockType.ChargingTable: return new Color(0.72f, 0.40f, 0.24f);
                case BlockType.IndustrialChargingTable: return new Color(0.50f, 0.64f, 0.74f);
                case BlockType.AdvancedChargingTable: return new Color(0.92f, 0.73f, 0.24f);
                case BlockType.ItemPump: return new Color(0.35f, 0.42f, 0.44f);
                case BlockType.TransportPipe: return new Color(0.47f, 0.53f, 0.55f);
                case BlockType.ValvePipe: return new Color(0.40f, 0.55f, 0.70f);
                case BlockType.SortingPipe: return new Color(0.35f, 0.78f, 0.82f);
                case BlockType.GoldPipe: return new Color(0.90f, 0.70f, 0.22f);
                case BlockType.TeleportPipe: return new Color(0.58f, 0.36f, 0.86f);
                case BlockType.TeleportCable: return new Color(0.78f, 0.45f, 0.95f);
                case BlockType.FluidPipe: return new Color(0.62f, 0.42f, 0.24f);
                case BlockType.FluidTank: return new Color(0.55f, 0.70f, 0.72f);
                case BlockType.FluidPump: return new Color(0.42f, 0.50f, 0.50f);
                case BlockType.Generator: return new Color(0.40f, 0.40f, 0.44f);
                case BlockType.ElectricFurnace: return new Color(0.55f, 0.55f, 0.60f);
                case BlockType.SolarPanel: return new Color(0.10f, 0.18f, 0.45f);
                case BlockType.BatteryBox: return new Color(0.20f, 0.20f, 0.22f);
                case BlockType.IndustrialBatteryBox: return new Color(0.66f, 0.44f, 0.20f);
                case BlockType.IndustrialSolarPanel: return new Color(0.16f, 0.22f, 0.45f);
                case BlockType.Macerator: return new Color(0.62f, 0.44f, 0.22f);
                case BlockType.IngotSmasher: return new Color(0.48f, 0.50f, 0.54f);
                case BlockType.Crank: return new Color(0.55f, 0.56f, 0.60f);
                case BlockType.CopperWire: return new Color(0.85f, 0.48f, 0.25f);
                case BlockType.InsulatedCopperWire: return new Color(0.10f, 0.10f, 0.10f);
                case BlockType.Glass: return new Color(0.78f, 0.88f, 0.93f);
                case BlockType.Grinder: return new Color(0.52f, 0.54f, 0.58f);
                case BlockType.Torch: return new Color(1.00f, 0.62f, 0.15f);
                case BlockType.Lantern: return new Color(0.95f, 0.75f, 0.30f);
                case BlockType.Marble: case BlockType.PolishedMarble: case BlockType.MarbleBricks:
                case BlockType.MarblePillar: case BlockType.ChiseledMarble: return new Color(0.89f, 0.88f, 0.86f);
                case BlockType.Sandstone: case BlockType.SmoothSandstone: case BlockType.SandstoneBricks:
                case BlockType.ChiseledSandstone: return new Color(0.85f, 0.76f, 0.56f);
                case BlockType.Basalt: case BlockType.PolishedBasalt: case BlockType.BasaltBricks: return new Color(0.24f, 0.24f, 0.27f);
                case BlockType.Ice: return new Color(0.70f, 0.85f, 0.95f);
                case BlockType.Cactus: return new Color(0.30f, 0.55f, 0.25f);
                case BlockType.TallGrass: return new Color(0.36f, 0.62f, 0.22f);
                case BlockType.Flower: return new Color(0.90f, 0.35f, 0.40f);
                case BlockType.Leaves:
                case BlockType.LeavesLight:
                case BlockType.PineNeedles: return new Color(0.2f, 0.46f, 0.17f);
                case BlockType.RubberLeaves: return new Color(0.10f, 0.36f, 0.22f);
                case BlockType.SaplingOak: return new Color(0.30f, 0.62f, 0.20f);
                case BlockType.SaplingPine: return new Color(0.12f, 0.40f, 0.24f);
                case BlockType.SaplingRubber: return new Color(0.62f, 0.66f, 0.34f);
                case BlockType.BerryBush: return new Color(0.30f, 0.45f, 0.20f);
                case BlockType.BerryBushPicked: return new Color(0.24f, 0.38f, 0.18f);
                case BlockType.CaveMushroom: return new Color(0.80f, 0.56f, 0.28f);
                case BlockType.LooseStick: return new Color(0.55f, 0.40f, 0.22f);
                case BlockType.Beacon: case BlockType.BeaconLit: return new Color(0.85f, 0.18f, 0.20f);
                case BlockType.GroundPump: return new Color(0.40f, 0.46f, 0.48f);
                case BlockType.PumpPipe: return new Color(0.55f, 0.36f, 0.20f);
                case BlockType.Refinery: return new Color(0.46f, 0.40f, 0.30f);
                case BlockType.ChunkTotem: return new Color(0.55f, 0.20f, 0.22f);
                case BlockType.GridMonitor: return new Color(0.30f, 0.42f, 0.40f);
                case BlockType.GoldCable: return new Color(0.90f, 0.68f, 0.20f);
                case BlockType.AdvancedIndustrialBatteryBox: return new Color(0.85f, 0.66f, 0.26f);
                case BlockType.IndustrialElectricFurnace: return new Color(0.66f, 0.44f, 0.20f);
                case BlockType.AdvancedIndustrialSolarPanel: return new Color(0.80f, 0.66f, 0.28f);
                case BlockType.GasolineGenerator: return new Color(0.60f, 0.40f, 0.20f);
                case BlockType.IndustrialMacerator: return new Color(0.82f, 0.64f, 0.26f);
                case BlockType.LargeCraftingTable: return new Color(0.48f, 0.36f, 0.23f);
                case BlockType.AutoCraftingTable: return new Color(0.43f, 0.52f, 0.53f);
                case BlockType.AutoTreeTap: return new Color(0.60f, 0.65f, 0.67f);
                case BlockType.RubberExtractor: return new Color(0.62f, 0.60f, 0.50f);
                case BlockType.LiquidRubber: return new Color(0.93f, 0.89f, 0.76f);
                case BlockType.Voltite: return new Color(0.86f, 0.92f, 1.00f);
                case BlockType.TilledSoil: return new Color(0.34f, 0.22f, 0.13f);
                case BlockType.AutoFarm: return new Color(0.50f, 0.56f, 0.50f);
                case BlockType.IndustrialAutoFarm: return new Color(0.66f, 0.46f, 0.22f);
                case BlockType.AdvancedAutoFarm: return new Color(0.84f, 0.66f, 0.26f);
                case BlockType.MoonDust: return new Color(0.50f, 0.50f, 0.52f);
                case BlockType.MoonRock: return new Color(0.34f, 0.34f, 0.36f);
                case BlockType.RocketPad: return new Color(0.34f, 0.35f, 0.38f);
                case BlockType.Rocket: case BlockType.RocketHull: return new Color(0.86f, 0.87f, 0.90f);
                default:
                    if (Crops.IsCrop(b)) return Crops.IsRipe(b) ? Crops.Colour(Crops.Kind(b)) : new Color(0.34f, 0.60f, 0.24f);
                    return BlockInfo.IsWoodPiece(b) ? new Color(0.66f, 0.50f, 0.30f) : BlockInfo.IsOre(b) ? new Color(0.5f, 0.5f, 0.52f) : new Color(0.6f, 0.6f, 0.6f);
            }
        }

        /// <summary>Two letters drawn on the icon so items with similar colours can be told apart.</summary>
        public static string Code(ushort id)
        {
            var worn = Armor.CodeOf(id);
            if (worn != null) return worn;
            if (Titanium.Code((ItemId)id) is string made) return made;
            if (Runes.Code((ItemId)id) is string rune) return rune;
            if (DeepItems.Code((ItemId)id) is string deep) return deep;
            switch ((ItemId)id)
            {
                case ItemId.RecipeBook: return "Bk";
                case ItemId.FlintAxe: return "FA";
                case ItemId.IronAxe: return "IA";
                case ItemId.IronPickaxe: return "IP";
                case ItemId.TreeTap: return "Tp";
                case ItemId.IronOreChunk: return "Fe";
                case ItemId.CopperOreChunk: return "Cu";
                case ItemId.TinOreChunk: return "Sn";
                case ItemId.IronIngot: return "Fe";
                case ItemId.CopperIngot: return "Cu";
                case ItemId.TinIngot: return "Sn";
                case ItemId.Hammer: return "Hm";
                case ItemId.Chisel: return "Ch";
                case ItemId.QuantumCircuit: return "QC";
                case ItemId.GoblinRelic: return "GR";
                case ItemId.CactusSubstance: return "CS";
                case ItemId.IronPlate: return "FeP";
                case ItemId.CopperPlate: return "CuP";
                case ItemId.TinPlate: return "SnP";
                case ItemId.MachineCasing: return "MC";
                case ItemId.Cobaltine: return "Co";
                case ItemId.QuantumDrill: return "QD";
                case ItemId.TinWire: return "tw";
                case ItemId.TinWireCoil: return "TC";
                case ItemId.ElectronicCircuit: return "EC";
                case ItemId.SiliconWafer: return "Si";
                case ItemId.CopperCoil: return "CC";
                case ItemId.DenseCopperCoil: return "DC";
                case ItemId.RawRubber: return "rR";
                case ItemId.IronSword: return "Sw";
                case ItemId.LanternHelmet: return "LH";
                case ItemId.FlintKnifeHead: return "KH";
                case ItemId.FlintKnife: return "Kn";
                case ItemId.FlintSaw: return "Sa";
                case ItemId.Ruby: return "Ru";
                case ItemId.RubyPickaxe: return "RP";
                case ItemId.RubyAxe: return "RA";
                case ItemId.RubySword: return "RS";
                case ItemId.IronDust: return "Fe.";
                case ItemId.CopperDust: return "Cu.";
                case ItemId.TinDust: return "Sn.";
                case ItemId.CoalDust: return "C.";
                case ItemId.BronzeDust: return "Br.";
                case ItemId.RefinedIronDust: return "RF.";
                case ItemId.BronzeIngot: return "Br";
                case ItemId.RefinedIronIngot: return "RF";
                case ItemId.BronzePlate: return "BrP";
                case ItemId.RefinedIronPlate: return "RFP";
                case ItemId.SteelDust: return "St.";
                case ItemId.SteelIngot: return "St";
                case ItemId.SteelPlate: return "StP";
                case ItemId.BronzeCasing: return "BC";
                case ItemId.IndustrialCircuit: return "IC";
                case ItemId.ThinCarbonPlating: return "CP";
                case ItemId.Sapphire: return "Sa";
                case ItemId.RelicOfWar: return "RW";
                case ItemId.BauxiteIngot: return "Al";
                case ItemId.BauxitePlate: return "AlP";
                case ItemId.BauxiteCasing: return "AC";
                case ItemId.GoldCoil: return "GC";
                case ItemId.AdvancedIndustrialCircuit: return "AI";
                case ItemId.DenseGoldCable: return "DG";
                case ItemId.CarbonSupportCasing: return "CS";
                case ItemId.Gasoline: return "Gs";
                case ItemId.Voltite: return "Vo";
                case ItemId.OilCanister: return "Oi";
                case ItemId.ExplosiveCharge: return "EX";
                case ItemId.VoltiteDrill: return "VD";
            }
            if (IsBlock(id))
            {
                var b = (BlockType)id;
                if (BlockInfo.IsOre(b)) return BlockInfo.BaseOre(b).ToString().Substring(0, 2) + (BlockInfo.IsRichOre(b) ? "+" : "");
                switch (b)
                {
                    case BlockType.CraftingTable: return "CT";
                    case BlockType.Crate: return "Cr";
                    case BlockType.ClayKiln: return "Kn";
                    case BlockType.Generator: return "Gn";
                    case BlockType.ElectricFurnace: return "EF";
                    case BlockType.SolarPanel: return "So";
                    case BlockType.BatteryBox: return "Bx";
                    case BlockType.IndustrialBatteryBox: return "IB";
                    case BlockType.IndustrialSolarPanel: return "AS";
                    case BlockType.Macerator: return "Ma";
                    case BlockType.IngotSmasher: return "Sm";
                    case BlockType.AdvancedIndustrialBatteryBox: return "AB";
                    case BlockType.IndustrialElectricFurnace: return "IF";
                    case BlockType.AdvancedIndustrialSolarPanel: return "IS";
                    case BlockType.GasolineGenerator: return "GG";
                    case BlockType.IndustrialMacerator: return "IM";
                    case BlockType.GoldCable: return "GW";
                    case BlockType.ValvePipe: return "VP";
                    case BlockType.SortingPipe: return "SP";
                    case BlockType.GoldPipe: return "GP";
                    case BlockType.TeleportPipe: return "TP";
                    case BlockType.TeleportCable: return "TC";
                    case BlockType.LargeCraftingTable: return "4T";
                    case BlockType.AutoCraftingTable: return "AT";
                    case BlockType.Crank: return "Ck";
                    case BlockType.CopperWire: return "Wi";
                    case BlockType.InsulatedCopperWire: return "IW";
                    case BlockType.Grinder: return "Gr";
                    case BlockType.Torch: return "To";
                    case BlockType.Lantern: return "La";
                    case BlockType.SaplingOak: return "So";
                    case BlockType.SaplingPine: return "Sp";
                    case BlockType.SaplingRubber: return "Sr";
                }
            }
            return "";
        }

        public static int MaxStackOf(ushort id) => IsTool(id) || id == (ushort)ItemId.WindTurbine || id == (ushort)ItemId.RecipeBook || id == (ushort)ItemId.LanternHelmet || Armor.IsEquipment(id) ? 1 : MaxStack;

        // ---- tools ------------------------------------------------------------------------------

        public static bool IsTool(ushort id) => Tool(id) != ToolKind.None || id == (ushort)ItemId.TreeTap ||
            id == (ushort)ItemId.PowerClaw || id == (ushort)ItemId.IronSword || id == (ushort)ItemId.RubySword || id == (ushort)ItemId.DiamondSword || id == (ushort)ItemId.Chisel || id == (ushort)ItemId.Hammer ||
            id == (ushort)ItemId.Hoe || IsCraftingTool(id);

        /// <summary>Tools that sit in the crafting grid and wear a little each craft instead of being used up.</summary>
        public static bool IsCraftingTool(ushort id) =>
            id == (ushort)ItemId.FlintKnife || id == (ushort)ItemId.Chisel || HomeBlocks.IsSaw(id);

        public static ToolKind Tool(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.FlintAxe:
                case ItemId.RubyAxe:
                case ItemId.Chainsaw:
                case ItemId.IronAxe: return ToolKind.Axe;
                case ItemId.BasicDrill:
                case ItemId.IndustrialDrill:
                case ItemId.VoltiteDrill:
                case ItemId.DiamondDrill:
                case ItemId.PowerClaw:
                case ItemId.RubyPickaxe:
                case ItemId.IronPickaxe: return ToolKind.Pickaxe;
                case ItemId.QuantumDrill: return ToolKind.Drill;
                default: return ToolKind.None;
            }
        }

        /// <summary>0 = none/flint, 1 = iron (can mine soft stone), 9 = quantum drill.</summary>
        public static int ToolTier(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.IronAxe:
                case ItemId.BasicDrill:
                case ItemId.RubyAxe:
                case ItemId.RubyPickaxe:
                case ItemId.IronPickaxe: return 1;
                case ItemId.Chainsaw:
                case ItemId.IndustrialDrill: return 2;
                case ItemId.DiamondDrill:
                case ItemId.PowerClaw:
                case ItemId.VoltiteDrill: return 3;
                case ItemId.QuantumDrill: return 9;
                default: return 0;
            }
        }

        public static int CapacityWh(ushort id) => id == (ushort)ItemId.DiamondDrill ? TitaniumSettings.DrillCapacityWh : id == (ushort)ItemId.BasicDrill ? 50 : id == (ushort)ItemId.IndustrialDrill ? 150 :
                                                   id == (ushort)ItemId.VoltiteDrill ? Tier3Settings.DrillCapacityWh : id == (ushort)ItemId.Chainsaw ? Chainsaw.CapacityWh : PowerSuit.IsPart(id) ? PowerSuit.BaseWh(id) : Packs.CapacityWh(id);
        /// <summary>The Wh this very thing holds: power armor and the claw hold more with a better battery (DeepDark/PowerSuit.cs).</summary>
        public static int CapacityWh(ItemStack st) => PowerSuit.IsPart(st.id) ? PowerSuit.CapacityWh(st) : CapacityWh(st.id);
        public static int MiningCostWh(ushort id) => id == (ushort)ItemId.DiamondDrill ? TitaniumSettings.DrillCostWh : id == (ushort)ItemId.BasicDrill ? 1 : id == (ushort)ItemId.IndustrialDrill ? 2 :
                                                     id == (ushort)ItemId.VoltiteDrill ? Tier3Settings.DrillCostWh : id == (ushort)ItemId.Chainsaw ? Chainsaw.CutWh : id == (ushort)ItemId.PowerClaw ? PowerSuit.ClawDigWh : 0;
        public static bool IsPoweredTool(ushort id) => CapacityWh(id) > 0;

        /// <summary>How many times a tool can be used before it breaks (0 = never breaks).</summary>
        public static int Durability(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.FlintAxe: return BalanceSettings.FlintAxeDurability;     // wears out fast (README)
                case ItemId.IronAxe: return 300;
                case ItemId.IronPickaxe: return BalanceSettings.IronPickaxeDurability;
                case ItemId.IronSword: return 250;
                case ItemId.RubyAxe: return 420;
                case ItemId.RubyPickaxe: return 420;
                case ItemId.RubySword: return 350;
                case ItemId.DiamondSword: return TitaniumSettings.SwordDurability;
                case ItemId.Hammer: return 90;
                case ItemId.Chisel: return 160;
                case ItemId.TreeTap: return 40;
                case ItemId.FlintKnife: return 60;   // crafts (sticks, knife heads) and hits
                case ItemId.FlintSaw: return 80;     // crafts (planks and wooden things)
                case ItemId.IronSaw: return 300;
                case ItemId.RubySaw: return 600;
                case ItemId.SapphireSaw: return 1200;
                case ItemId.Hoe: return FarmSettings.HoeDurability;   // blocks of ground it tills
                case ItemId.WindTurbine: return WindmillSettings.TurbineSeconds;   // seconds of spinning at full output
                default: return 0;
            }
        }

        // ---- food and fuel ----------------------------------------------------------------------

        /// <summary>How good a food is, or 0 if you can't eat it. What it does: Items/Meals.cs.</summary>
        public static int Food(ushort id) => Meals.Quality(id);

        /// <summary>Heat units a fuel gives a clay kiln (one smelt costs about 1: see SmeltRecipe.Heat). 0 if it doesn't burn.</summary>
        public static float HeatUnits(ushort id)
        {
            switch (id)
            {
                case (ushort)ItemId.Coal: return 10f;
                case (ushort)ItemId.Charcoal: return 8f;
                case (ushort)ItemId.Stick: return 0.5f;
                case (ushort)BlockType.Log:
                case (ushort)BlockType.PineLog:
                case (ushort)BlockType.RubberLog: return 3f;
                case (ushort)BlockType.Planks: return 1.5f;
                case (ushort)BlockType.CraftingTable:
                case (ushort)BlockType.Crate: return 1.5f;
                default: return HomeBlocks.IsPlanks(id) ? 1.5f : 0f;
            }
        }

        /// <summary>Extra tooltip lines shown under the name in the inventory: burn time for fuel, mining tier for pickaxes and drills. Null if none.</summary>
        public static string ExtraInfo(ushort id)
        {
            string s = null;
            var tool = Tool(id);
            if (tool == ToolKind.Pickaxe || tool == ToolKind.Drill) s = "Mining tier " + ToolTier(id);
            if (id == (ushort)ItemId.VoltiteDrill) s += "\nMines hard stone";
            if (id == (ushort)ItemId.ExplosiveCharge) s = "Right click against Voltite to blast it free";
            if (id == (ushort)BlockType.Voltite) s = "Too hard for any tool: free it with an explosive charge";
            if (HomeBlocks.OfItem(id) is HomeDef piece) s = piece.Tip;
            if (HomeBlocks.IsSaw(id)) s = HomeBlocks.PlanksPerLog(id) + " planks from a log\nCuts everything made of wood";
            if (id == (ushort)ItemId.Chisel) s = "Cuts everything made of stone\nRight click a stone block to change it where it stands";
            if (id == (ushort)ItemId.Hoe) s = "Right click grass or dirt to till it";
            if (Crops.IsSeed(id)) s = "Right click tilled soil to plant it\nGrows wild in the " + Crops.WildPlace(Crops.KindOf(id));
            int farm = id - (ushort)BlockType.AutoFarm;
            if (farm >= 0 && farm < 3) s = "Harvests and replants crops " + FarmSettings.Radius[farm] + " blocks around it\nUses " + FarmSettings.Watts[farm].ToString("0") + " W";
            string food = Meals.Describe(id);
            if (food != null) s = s == null ? food : s + "\n" + food;
            if (id == (ushort)ItemId.Dough) s = "Bake it in a kiln or furnace";
            if (id == (ushort)ItemId.Flint) s = "Right-click to throw it: it makes a noise where it lands";
            if (id == (ushort)ItemId.WindTurbine) s = "Fit it in a windmill. It wears out as it spins";
            if (id == (ushort)BlockType.Windmill) s = "Up to " + WindmillSettings.PeakW.ToString("0") + " W, best " + WindmillSettings.FullHeight + " blocks above the ground\nNeeds a wind turbine";
            if (Machines.IsChargingTable((BlockType)Mathf.Min(id, 255))) s = "Stand on it or put a tool in it to charge fast\nStores " + Machines.CapacityWh((BlockType)id).ToString("0") + " Wh";
            if (id == (ushort)BlockType.AdvancedQuarry) s = Quarry.AdvancedWidth + " x " + Quarry.AdvancedWidth + ", mines stone and tier 2 ores\nUses " + Quarry.AdvancedWatts.ToString("0") + " W";
            if ((Titanium.Info(id) ?? Runes.Info(id) ?? DeepItems.Info(id)) is string more) s = s == null ? more : s + "\n" + more;
            float burn = FuelSeconds(id);
            if (burn > 0f) s = (s == null ? "" : s + "\n") + "Burn time " + burn.ToString("0.#") + "s";
            return s;
        }

        /// <summary>Seconds of burning in a generator (the clay kiln uses HeatUnits), or 0 if it doesn't burn.</summary>
        public static float FuelSeconds(ushort id)
        {
            switch (id)
            {
                case (ushort)ItemId.Coal: return 80f;
                case (ushort)ItemId.Charcoal: return 80f;
                case (ushort)ItemId.Stick: return 5f;
                case (ushort)BlockType.Log:
                case (ushort)BlockType.PineLog:
                case (ushort)BlockType.RubberLog: return 30f;
                case (ushort)BlockType.Planks: return 15f;
                case (ushort)BlockType.CraftingTable:
                case (ushort)BlockType.Crate: return 15f;
                default: return HomeBlocks.IsPlanks(id) ? 15f : 0f;
            }
        }
    }
}
