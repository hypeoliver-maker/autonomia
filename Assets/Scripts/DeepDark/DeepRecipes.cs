namespace Autonomia
{
    /// <summary>
    /// Every recipe of the deep dark update, from the ore to the end product (Oliver asked for the whole chain, 25 Dec 2026; the
    /// recipes are mine and easy to change). Small parts fit the 3 x 3 table, big machines the 4 x 4, and only the end products of
    /// tier 3 and the moon need the 5 x 5: the claw, the tier 3 quarry, the rocket, the biggest automatic table. Power armor is
    /// made at the end of tier 2, before there is a 5 x 5 table, so it fits the 4 x 4.
    /// What needs research first: Research.Projects. What upgrades cost: PowerSuit.Upgrades.
    /// </summary>
    public static class DeepRecipes
    {
        static ushort I(ItemId id) => (ushort)id;
        static ushort B(BlockType b) => (ushort)b;

        public static void Add()
        {
            // ---- tier 2: lithium batteries, and what research and power armor are made of ----
            Recipes.AddShaped(2, I(ItemId.LithiumCell), 1, new[] { ".W.", "PLP", "PLP" }, 'W', B(BlockType.GoldCable), 'P', I(ItemId.BauxitePlate), 'L', I(ItemId.LithiumIngot));
            Recipes.AddShaped(2, I(ItemId.ProcessorBlade), 1, new[] { "WWW", "CAC", "PPP" },
                'W', I(ItemId.SiliconWafer), 'C', I(ItemId.AdvancedCircuit), 'A', I(ItemId.AdvancedIndustrialCircuit), 'P', I(ItemId.GoldPlate));
            Recipes.AddShaped(2, I(ItemId.DataCartridge), 1, new[] { "GAG", "WLW", "GGG" },
                'G', I(ItemId.GoldPlate), 'A', I(ItemId.AdvancedIndustrialCircuit), 'W', I(ItemId.SiliconWafer), 'L', I(ItemId.LithiumCell));
            Recipes.AddShaped(2, B(BlockType.ResearchTable), 1, new[] { "GGGG", "WAAW", "PCCP", "P..P" },
                'G', B(BlockType.Glass), 'W', I(ItemId.SiliconWafer), 'A', I(ItemId.AdvancedIndustrialCircuit), 'P', I(ItemId.BauxitePlate), 'C', I(ItemId.BauxiteCasing));
            Recipes.AddShaped(2, B(BlockType.ServerRack), 1, new[] { "PKKP", "CAGC", "CDMC", "PKKP" },
                'P', I(ItemId.BauxitePlate), 'K', I(ItemId.CarbonFiber), 'C', I(ItemId.CopperCasing), 'A', I(ItemId.AdvancedIndustrialCircuit),
                'G', I(ItemId.GoldCoil), 'D', I(ItemId.DenseGoldCable), 'M', I(ItemId.Motor));
            Recipes.AddShaped(2, I(ItemId.Servo), 1, new[] { ".G.", "RMR", ".C." },
                'G', I(ItemId.GoldGear), 'R', I(ItemId.RefinedIronPlate), 'M', I(ItemId.Motor), 'C', I(ItemId.IndustrialCircuit));
            Recipes.AddShaped(2, I(ItemId.ArmorFrame), 1, new[] { "KBK", "BSB", "KBK" }, 'K', I(ItemId.HeavyCompressedCarbon), 'B', I(ItemId.BauxitePlate), 'S', I(ItemId.Servo));
            Recipes.AddShaped(2, I(ItemId.PowerCore), 1, new[] { "DLD", "LAL", "DLD" }, 'D', I(ItemId.GoldCoil), 'L', I(ItemId.LithiumCell), 'A', I(ItemId.AdvancedIndustrialCircuit));
            Recipes.AddShaped(2, B(BlockType.ArmorWorkbench), 1, new[] { "PPPP", "SAAS", "BLLB", "B..B" },
                'P', I(ItemId.BauxitePlate), 'S', I(ItemId.Servo), 'A', I(ItemId.AdvancedIndustrialCircuit), 'B', I(ItemId.BauxiteCasing), 'L', I(ItemId.LithiumCell));
            // Power armor: frames in the shape of the piece, round power cores.
            Recipes.AddShaped(2, I(ItemId.PowerHelmet), 1, new[] { "PFFP", "FCGF", "P..P" },
                'P', I(ItemId.GoldPlate), 'F', I(ItemId.ArmorFrame), 'C', I(ItemId.PowerCore), 'G', B(BlockType.Glass));
            Recipes.AddShaped(2, I(ItemId.PowerChestplate), 1, new[] { "F..F", "FCCF", "PFFP", "PFFP" }, 'P', I(ItemId.GoldPlate), 'F', I(ItemId.ArmorFrame), 'C', I(ItemId.PowerCore));
            Recipes.AddShaped(2, I(ItemId.PowerGreaves), 1, new[] { "PFFP", "FCSF", "F..F", "P..P" },
                'P', I(ItemId.GoldPlate), 'F', I(ItemId.ArmorFrame), 'C', I(ItemId.PowerCore), 'S', I(ItemId.Servo));

            // ---- tier 3: silver electronics and tungsten ----
            Recipes.AddShaped(3, I(ItemId.SilverWire), 6, new[] { "SSS" }, 'S', I(ItemId.SilverIngot));
            Recipes.AddShaped(3, I(ItemId.SilverCoil), 1, new[] { ".W.", "WCW", ".W." }, 'W', I(ItemId.SilverWire), 'C', I(ItemId.GoldCoil));
            Recipes.AddShaped(3, I(ItemId.SilverCircuit), 1, new[] { "WPW", "CTC", "WPW" },
                'W', I(ItemId.SilverWire), 'P', I(ItemId.SilverPlate), 'C', I(ItemId.SilverCoil), 'T', I(ItemId.TitaniumCircuit));
            Recipes.AddShaped(3, I(ItemId.SilverProcessor), 1, new[] { "PCP", "WBW", "PDP" },
                'P', I(ItemId.SilverPlate), 'C', I(ItemId.SilverCircuit), 'W', I(ItemId.SilverWire), 'B', I(ItemId.ProcessorBlade), 'D', I(ItemId.Diamond));
            Recipes.AddShaped(3, I(ItemId.AdvancedCartridge), 2, new[] { "PCP", "XLX", "PPP" },
                'P', I(ItemId.SilverPlate), 'C', I(ItemId.SilverCircuit), 'X', I(ItemId.DataCartridge), 'L', I(ItemId.LithiumCell));
            // A Stalker's eye has seen things: worth four advanced cartridges.
            Recipes.AddShapeless(3, I(ItemId.AdvancedCartridge), 4, I(ItemId.StalkerEye), I(ItemId.DataCartridge), I(ItemId.DataCartridge));
            Recipes.AddShaped(3, B(BlockType.BlastFurnace), 1, new[] { "PCP", "TFT", "PDP" },
                'P', I(ItemId.TitaniumPlate), 'C', I(ItemId.TitaniumCircuit), 'T', I(ItemId.TitaniumCoil), 'F', B(BlockType.IndustrialElectricFurnace), 'D', I(ItemId.Diamond));
            Recipes.AddShaped(3, I(ItemId.TungstenCarbide), 1, new[] { "K", "T", "K" }, 'K', I(ItemId.HeavyCompressedCarbon), 'T', I(ItemId.TungstenPlate));
            Recipes.AddShaped(3, I(ItemId.TungstenBlade), 1, new[] { "C", "C", "P" }, 'C', I(ItemId.TungstenCarbide), 'P', I(ItemId.TitaniumPlate));
            Recipes.AddShaped(3, I(ItemId.RocketNozzle), 1, new[] { ".C.", "T.T", "T.T" }, 'C', I(ItemId.TitaniumCoil), 'T', I(ItemId.TungstenPlate));

            // ---- tier 3: the bigger tables, made at the 4 x 4 ----
            Recipes.AddShaped(3, B(BlockType.HugeCraftingTable), 1, new[] { "PPPP", "PXCP", "PMMP" },
                'P', I(ItemId.TitaniumPlate), 'X', B(BlockType.LargeCraftingTable), 'C', I(ItemId.SilverCircuit), 'M', I(ItemId.TitaniumCasing));
            Recipes.AddShaped(3, B(BlockType.AutoCraftingTable4), 1, new[] { "PEEP", "PXAP", "PMMP" },
                'P', I(ItemId.TitaniumPlate), 'E', I(ItemId.TitaniumCircuit), 'X', B(BlockType.LargeCraftingTable), 'A', B(BlockType.AutoCraftingTable), 'M', I(ItemId.Servo));

            // ---- the end products, at the 5 x 5 ----
            Recipes.AddShaped(3, I(ItemId.PowerClaw), 1, new[] { "B.B.B", "T.T.T", "TSDST", ".PCP.", ".PEP." },
                'B', I(ItemId.TungstenBlade), 'T', I(ItemId.TungstenCarbide), 'S', I(ItemId.Servo), 'D', I(ItemId.DiamondDrill),
                'P', I(ItemId.TitaniumPlate), 'C', I(ItemId.PowerCore), 'E', I(ItemId.SilverCircuit));
            Recipes.AddShaped(3, B(BlockType.TitaniumQuarry), 1, new[] { "PSASP", "GMEMG", "BMQMB", "GMDMG", "PSBSP" },
                'P', I(ItemId.TitaniumPlate), 'S', I(ItemId.SapphireGear), 'A', I(ItemId.SilverProcessor), 'G', I(ItemId.GoldGear), 'M', I(ItemId.TitaniumPlate),
                'E', I(ItemId.SilverCircuit), 'B', I(ItemId.TungstenBlade), 'Q', B(BlockType.AdvancedQuarry), 'D', I(ItemId.DiamondDrill));
            // The rocket: as before, now with silver electronics, lithium batteries and nozzles that do not melt.
            Recipes.AddShaped(3, B(BlockType.Rocket), 1, new[] { "..K..", ".KAK.", "CFLFC", "CFLFC", "PNMNP" },
                'K', I(ItemId.CarbonSupportCasing), 'A', I(ItemId.SilverCircuit), 'C', I(ItemId.BauxiteCasing), 'F', B(BlockType.FluidTank),
                'L', I(ItemId.LithiumCell), 'P', I(ItemId.TitaniumPlate), 'N', I(ItemId.RocketNozzle), 'M', I(ItemId.Motor));
            Recipes.AddShaped(4, B(BlockType.AutoCraftingTable5), 1, new[] { "PLLLP", "PEAEP", "LXIYL", "PEAEP", "PPPPP" },
                'P', I(ItemId.PlatinumPlate), 'L', I(ItemId.LuniteCrystal), 'E', I(ItemId.Servo), 'A', I(ItemId.SilverProcessor),
                'X', B(BlockType.HugeCraftingTable), 'I', I(ItemId.IridiumPlate), 'Y', B(BlockType.AutoCraftingTable4));

            // ---- furnaces ----
            Electric(ItemId.LithiumOreChunk, ItemId.LithiumDust, ItemId.LithiumIngot, 10f, 1f, false);
            Electric(ItemId.SilverOreChunk, ItemId.SilverDust, ItemId.SilverIngot, 15f, 1.5f, false);
            Electric(ItemId.PlatinumOreChunk, ItemId.PlatinumDust, ItemId.PlatinumIngot, 25f, 2f, false);
            Electric(ItemId.TungstenOreChunk, ItemId.TungstenDust, ItemId.TungstenIngot, 40f, 3f, true);
            Electric(ItemId.IridiumOreChunk, ItemId.IridiumDust, ItemId.IridiumIngot, 50f, 3f, true);
        }

        static void Electric(ItemId ore, ItemId dust, ItemId ingot, float seconds, float heat, bool blast)
        {
            foreach (var from in new[] { ore, dust })
                Recipes.Smelting.Add(new SmeltRecipe { Input = I(from), Output = I(ingot), Seconds = seconds, ElectricOnly = true, BlastOnly = blast, Heat = heat });
        }
    }
}
