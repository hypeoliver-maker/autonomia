using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Which stone layer an ore lives in. Veins only replace that layer's stone, so they stop at its border.</summary>
    public enum StoneLayer { Soft, Regular, Hard }

    /// <summary>
    /// Every number that decides how much ore the world has, in one asset: Assets/Resources/OreSettings.asset.
    /// Select it in the Project window and change the numbers in the Inspector; no code changes needed.
    /// New worlds (and parts of a world you haven't visited yet) use the new numbers.
    ///
    /// The budget model: each ore has "tries per chunk" (veins per 16 x 16 column of the world), a vein size
    /// and a height band. Ore per chunk is about tries x average size. Check the real result with the menu
    /// Autonomia > Ore report (100 chunks).
    /// If the asset is missing, the defaults below are used.
    /// </summary>
    [CreateAssetMenu(fileName = "OreSettings", menuName = "Autonomia/Ore settings")]
    public class OreSettings : ScriptableObject
    {
        [Serializable]
        public class OreEntry
        {
            [Tooltip("Just a label for you.")] public string Note;
            public BlockType Ore = BlockType.IronOre;
            public StoneLayer Layer = StoneLayer.Soft;
            [Tooltip("Veins per chunk (16 x 16 column) on average. 0.5 = one vein in every second chunk.")]
            public float TriesPerChunk = 1f;
            public int MinSize = 6, MaxSize = 10;
            [Tooltip("Vein starts only appear between these heights (absolute y). Soft stone runs from about 330 to the dirt at about 540.")]
            public int MinY = 340, MaxY = 530;
            [Tooltip("0 = veins may sit anywhere. Above 0: no two veins of this ore start closer than this many blocks (for the big 'chunky' veins).")]
            public int MinSpacing;
            [Tooltip("Random number stream for this ore. Give every ore its own number and never reuse one, or two ores share positions.")]
            public uint NoiseId = 220;
        }

        [Header("Rich ore")]
        [Tooltip("Chance that a vein holds exactly one rich ore block.")]
        [Range(0f, 1f)] public float RichChance = 0.15f;
        [Tooltip("A rich ore block drops this many times a normal one.")]
        public int RichMultiplier = 3;

        [Header("Cave bonus (ore you can see in cave walls)")]
        [Tooltip("Chance per bare cave-wall block to start a small vein of that layer's ore. 0.025 = 2.5%.")]
        [Range(0f, 0.2f)] public float CaveWallChance = 0.025f;
        public int CaveVeinMin = 2, CaveVeinMax = 5;

        [Header("Big veins")]
        [Tooltip("How much a spaced vein may wander inside its grid cell. Bigger = less regular but fewer veins fit.")]
        public int SpacingJitter = 8;

        [Header("Ores per layer")]
        public List<OreEntry> Ores = new List<OreEntry>();

        static OreSettings current;

        /// <summary>The settings in use: the asset in Resources, or the built-in defaults.</summary>
        public static OreSettings Current
        {
            get
            {
                if (current == null)
                {
                    current = Resources.Load<OreSettings>("OreSettings");
                    if (current == null) current = CreateDefault();
                }
                return current;
            }
        }

        /// <summary>Use these settings instead of the asset (the ore report and tests). Null goes back to the asset.</summary>
        public static void Override(OreSettings s) => current = s;

        public static OreSettings CreateDefault()
        {
            var s = CreateInstance<OreSettings>();
            s.name = "OreSettings (defaults)";
            s.Ores = DefaultOres();
            return s;
        }

        /// <summary>
        /// Starting values (Oliver, Dec 2026): copper and tin like Minecraft iron (many small veins), iron and
        /// coal "chunky" (few big veins, kept apart), about 40 ore per chunk each. Cobaltine stays a rare find.
        /// Regular and hard stone have no ores yet: add entries with Layer = Regular / Hard when they are defined.
        /// </summary>
        public static List<OreEntry> DefaultOres() => new List<OreEntry>
        {
            new OreEntry { Note = "Copper: many small veins",     Ore = BlockType.CopperOre,    Layer = StoneLayer.Soft, TriesPerChunk = 5f,    MinSize = 6,  MaxSize = 10, MinY = 350, MaxY = 530, MinSpacing = 0,  NoiseId = 220 },
            new OreEntry { Note = "Tin: many small veins, lower", Ore = BlockType.TinOre,       Layer = StoneLayer.Soft, TriesPerChunk = 5f,    MinSize = 6,  MaxSize = 10, MinY = 336, MaxY = 440, MinSpacing = 0,  NoiseId = 221 },
            new OreEntry { Note = "Iron: few big veins",          Ore = BlockType.IronOre,      Layer = StoneLayer.Soft, TriesPerChunk = 1f,    MinSize = 32, MaxSize = 48, MinY = 340, MaxY = 520, MinSpacing = 24, NoiseId = 222 },
            new OreEntry { Note = "Coal: few big veins, higher",  Ore = BlockType.CoalOre,      Layer = StoneLayer.Soft, TriesPerChunk = 1f,    MinSize = 32, MaxSize = 48, MinY = 400, MaxY = 535, MinSpacing = 24, NoiseId = 223 },
            new OreEntry { Note = "Cobaltine: rare, deep",        Ore = BlockType.CobaltineOre, Layer = StoneLayer.Soft, TriesPerChunk = 0.12f, MinSize = 1,  MaxSize = 3,  MinY = 336, MaxY = 362, MinSpacing = 0,  NoiseId = 224 },
        };

        /// <summary>The stone block each layer is made of (the only block its ores replace).</summary>
        public static BlockType StoneOf(StoneLayer layer) =>
            layer == StoneLayer.Soft ? BlockType.SoftStone : layer == StoneLayer.Regular ? BlockType.Stone : BlockType.HardStone;
    }
}
