using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>The five crops. The order is the order of their blocks and items: never change it.</summary>
    public enum CropKind { Beetroot, Kale, Onion, Beans, Wheat }

    /// <summary>
    /// What the crop blocks and items are (Oliver, 21 Dec 2026). Each crop has three growth stages, a block each
    /// (BlockType.Beetroot1..3 and so on): 1 a sprout, 2 half grown, 3 ripe. Wild crops are ripe. Picking a ripe crop
    /// gives the crop and its seeds; a seed goes into ground tilled with the hoe. Numbers in Farming/FarmSettings.cs.
    /// </summary>
    public static class Crops
    {
        public const int Kinds = 5, Stages = 3;

        // ---- blocks --------------------------------------------------------------------------------------
        public static bool IsCrop(BlockType b) => b >= BlockType.Beetroot1 && b <= BlockType.Wheat3;
        public static CropKind Kind(BlockType b) => (CropKind)((b - BlockType.Beetroot1) / Stages);
        /// <summary>1, 2 or 3 (ripe).</summary>
        public static int Stage(BlockType b) => (b - BlockType.Beetroot1) % Stages + 1;
        public static BlockType Block(CropKind kind, int stage) => (BlockType)((int)BlockType.Beetroot1 + (int)kind * Stages + stage - 1);
        public static bool IsRipe(BlockType b) => IsCrop(b) && Stage(b) == Stages;
        /// <summary>Stage 1 or 2: a block entity that counts the seconds until its next stage (Farming/FarmGrowth.cs).</summary>
        public static bool IsGrowing(BlockType b) => IsCrop(b) && Stage(b) < Stages;
        /// <summary>Ground the hoe tills.</summary>
        public static bool CanTill(BlockType b) => b == BlockType.Grass || b == BlockType.Dirt;
        /// <summary>What may stand in a crop's place or above ground you till: nothing, or a tuft of grass.</summary>
        public static bool Clearable(BlockType b) => b == BlockType.Air || b == BlockType.TallGrass;
        /// <summary>What a crop stays rooted in: tilled soil, and grass or dirt for the wild ones.</summary>
        public static bool Holds(BlockType ground) => ground == BlockType.TilledSoil || CanTill(ground);

        // ---- items ---------------------------------------------------------------------------------------
        public static ItemId Produce(CropKind kind) => (ItemId)((int)ItemId.Beetroot + (int)kind);
        public static ItemId Seed(CropKind kind) => (ItemId)((int)ItemId.BeetrootSeeds + (int)kind);
        public static bool IsProduce(ushort id) => id >= (ushort)ItemId.Beetroot && id <= (ushort)ItemId.Wheat;
        public static bool IsSeed(ushort id) => id >= (ushort)ItemId.BeetrootSeeds && id <= (ushort)ItemId.WheatSeeds;
        public static CropKind KindOf(ushort item) =>
            (CropKind)(IsSeed(item) ? item - (ushort)ItemId.BeetrootSeeds : item - (ushort)ItemId.Beetroot);

        static readonly string[] Names = { "Beetroot", "Kale", "Onion", "Beans", "Wheat" };
        public static string Name(CropKind kind) => Names[(int)kind];
        public static string SeedName(CropKind kind) => kind == CropKind.Beans ? "Bean seeds" : Names[(int)kind] + " seeds";
        public static string BlockName(BlockType b)
        {
            int stage = Stage(b);
            return Name(Kind(b)) + (stage == Stages ? "" : stage == 1 ? " (sprout)" : " (growing)");
        }

        static readonly string[] BiomeNames = { "plains", "oak forest", "spruce forest", "snow", "desert", "stonelands", "hills", "mountains" };
        /// <summary>"mountains": where it grows wild, for the tooltip.</summary>
        public static string WildPlace(CropKind kind) => BiomeNames[(int)FarmSettings.WildBiome[(int)kind]];

        public static Color Colour(CropKind kind)
        {
            switch (kind)
            {
                case CropKind.Beetroot: return new Color(0.55f, 0.10f, 0.28f);
                case CropKind.Kale: return new Color(0.20f, 0.44f, 0.28f);
                case CropKind.Onion: return new Color(0.80f, 0.56f, 0.26f);
                case CropKind.Beans: return new Color(0.40f, 0.62f, 0.22f);
                default: return new Color(0.86f, 0.70f, 0.28f);
            }
        }

        // ---- growing and picking ---------------------------------------------------------------------------

        /// <summary>Seconds this plant spends in stage 1, and again in stage 2 (a little different for every spot).</summary>
        public static float StageSeconds(BlockType crop, Vector3Int p)
        {
            uint h = Noise.Mix(unchecked((uint)p.x * 73856093u ^ (uint)p.y * 19349663u ^ (uint)p.z * 83492791u ^ (uint)Stage(crop) * 0x9E3779B9u));
            float spread = 1f + FarmSettings.GrowSpread * (((h >> 8) & 0xFFFF) / 32767.5f - 1f);
            return FarmSettings.GrowSeconds[(int)Kind(crop)] * 0.5f * spread;
        }

        /// <summary>What picking (or breaking) a crop gives: a ripe one the crop and seeds, a young one just its seed back.</summary>
        public static void Harvest(BlockType crop, float cropRoll, float seedRoll, out int produce, out int seeds)
        {
            bool ripe = IsRipe(crop);
            produce = !ripe ? 0 : cropRoll < FarmSettings.ExtraCropChance[(int)Kind(crop)] ? 2 : 1;
            seeds = ripe && seedRoll < FarmSettings.ExtraSeedChance ? 2 : 1;
        }

        public static void Drops(BlockType crop, List<ItemStack> into)
        {
            Harvest(crop, Random.value, Random.value, out int produce, out int seeds);
            var kind = Kind(crop);
            if (produce > 0) into.Add(ItemStack.Of(Produce(kind), produce));
            into.Add(ItemStack.Of(Seed(kind), seeds));
        }
    }
}
