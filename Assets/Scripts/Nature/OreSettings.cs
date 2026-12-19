using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Autonomia
{
    /// <summary>Which stone layer an ore lives in. Veins only grow through that layer's stone, so they stop at its border.</summary>
    public enum StoneLayer { Soft, Regular, Hard }

    /// <summary>
    /// The shape a vein grows in.
    /// Blob: a roughly round lump (coal). Ribbon: a long 1-2 block thick band that runs straight into the
    /// wall, RibbonLength blocks deep (iron). Lump: a small random cluster (copper, tin, cobaltine).
    /// </summary>
    public enum VeinShape { Lump, Blob, Ribbon }

    /// <summary>
    /// Every number that decides how much ore the world has, in one asset: Assets/Resources/OreSettings.asset.
    /// Select it in the Project window and change the numbers in the Inspector; no code changes needed.
    /// New worlds (and parts of a world you haven't visited yet) use the new numbers.
    ///
    /// The budget model: each ore has veins per chunk, a vein size (min, max, average) and a height band.
    /// Ore per chunk is about veins x average size, plus the cave bonus. MinSize is a hard rule: a vein that
    /// would come out smaller (cut by a cave, the chunk edge or the layer border) is re-rolled somewhere else
    /// or skipped, never placed small.
    /// If you change a vein size, change VeinsPerChunk by the opposite ratio to keep the same amount of ore.
    /// Check the real result with the menu Autonomia > Ore report.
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
            public VeinShape Shape = VeinShape.Lump;
            [Tooltip("Veins per chunk on average. 0.5 = one vein in every second chunk.")]
            [FormerlySerializedAs("TriesPerChunk")] public float VeinsPerChunk = 1f;
            [Tooltip("Hard minimum: no vein of this ore is ever smaller.")]
            public int MinSize = 3;
            public int MaxSize = 6;
            [Tooltip("The average vein size to aim for (between min and max). Sizes are rolled to average this.")]
            public float AverageSize = 4.5f;
            [Tooltip("Ribbon only: how many blocks deep the ribbon runs into the wall.")]
            public int RibbonLength = 6;
            [Tooltip("Vein starts only appear between these heights (absolute y). Soft stone runs from about 330 to the dirt at about 540.")]
            public int MinY = 340, MaxY = 530;
            [Tooltip("Random number stream for this ore. Give every ore its own number and never reuse one, or two ores share positions.")]
            public uint NoiseId = 220;
            [Tooltip("Strip mining only: no block of a vein, nor any of its 6 neighbours, may be air (cave or open) or liquid. A vein that would touch one is re-rolled somewhere else (up to StripMineTries spots). These ores never show up in the cave bonus either.")]
            public bool StripMineOnly;
            [Tooltip("Height band as a share of the stone layer at each column (0 = the layer's bottom, 1 = its top) instead of MinY..MaxY. Every block of the vein stays inside it.")]
            public bool DepthByLayer;
            [Range(0f, 1f)] public float LayerFrom = 0f;
            [Range(0f, 1f)] public float LayerTo = 1f;
        }

        [Header("Rich ore")]
        [Tooltip("Chance that a vein holds exactly one rich ore block.")]
        [Range(0f, 1f)] public float RichChance = 0.15f;
        [Tooltip("A rich ore block drops this many times a normal one.")]
        public int RichMultiplier = 3;

        [Header("Cave bonus (ore you can see in cave walls)")]
        [Tooltip("Chance per bare cave-wall block to start a vein of that layer's ore (same size and shape rules as the ore's normal veins). 0.025 = 2.5%. Strip-mine-only ores (tin, cobaltine) are never picked; 19 Dec 2026 it went from 0.0123 to 0.0097 when tin left the caves, then to 0.0141 when tin came back (balance pass), so coal, iron and copper keep the same cave ore.")]
        [Range(0f, 0.2f)] public float CaveWallChance = 0.0141f;

        [Header("Placement")]
        [Tooltip("How many spots a vein tries before it is skipped, when it would come out below its minimum size.")]
        public int PlaceTries = 8;
        [Tooltip("Strip-mine-only ores (tin, cobaltine): how many spots a vein tries before it is skipped. More than PlaceTries, because every spot next to a cave is off limits, and no ore may be lost.")]
        public int StripMineTries = 40;

        [Header("Guaranteed ore (the game needs it: cobaltine for the industrial drill)")]
        [Tooltip("This ore is guaranteed everywhere in the world: one chunk in every GuaranteeRegion x GuaranteeRegion chunks gets extra veins until it holds GuaranteeMinBlocks.")]
        public BlockType GuaranteedOre = BlockType.CobaltineOre;
        [Tooltip("Side of the guarantee region, in chunks (4 = 80 x 80 blocks).")]
        public int GuaranteeRegion = 4;
        [Tooltip("At least this many blocks of the guaranteed ore in the chosen chunk of every region. The industrial drill needs 3 cobaltine (1 block = 1 cobaltine).")]
        public int GuaranteeMinBlocks = 6;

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
        /// Oliver, Dec 2026: fewer specks, real clusters. Coal round blobs of 7-16 (about 11), iron ribbons of
        /// 5-12 (about 8) running up to 6 deep into the wall, copper and tin small veins of 3-6 (about 4.5).
        /// Veins per chunk are set so each ore's total per chunk matches the earlier settings
        /// (coal ~47, iron ~53, copper ~51, tin ~46 blocks per chunk). Cobaltine stays a rare find.
        /// Oliver, 19 Dec 2026: same vein sizes, fewer veins (iron -25%, copper -15%, coal -40%). Tin +5%, and a third
        /// of it now sits in the upper soft stone (440-525) where you actually dig, not only deep down. Ruby: a rare
        /// gem in veins of 1-2, in the lower half of the soft stone.
        /// Balance pass, 19 Dec 2026: tin is back in caves (cave walls and the cave bonus); only cobaltine is strip mining only.
        /// Oliver, 19 Dec 2026 (earlier): tin and cobaltine are strip-mining ores: never in caves (no block of theirs touches
        /// air or liquid; a vein that would is re-rolled elsewhere, so none is lost) and never in the cave bonus.
        /// Tin anywhere in the soft stone, same 3-6 veins and the same ~48 blocks per chunk as before (the cave bonus
        /// tin moved into normal veins). Cobaltine (the industrial drill needs 3) in veins of 2-4, only in the
        /// lower half of the soft stone (about 110 blocks: the layer is ~220 thick), about a quarter of tin's total.
        /// Regular and hard stone have no ores yet: add entries with Layer = Regular / Hard when they are defined.
        /// </summary>
        public static List<OreEntry> DefaultOres() => new List<OreEntry>
        {
            new OreEntry { Note = "Copper: small veins",          Ore = BlockType.CopperOre,    Layer = StoneLayer.Soft, Shape = VeinShape.Lump,   VeinsPerChunk = 8.14f, MinSize = 3, MaxSize = 6,  AverageSize = 4.5f, MinY = 350, MaxY = 530, NoiseId = 220 },
            new OreEntry { Note = "Tin: anywhere in soft stone, caves too", Ore = BlockType.TinOre, Layer = StoneLayer.Soft, Shape = VeinShape.Lump, VeinsPerChunk = TinVeins, MinSize = 3, MaxSize = 6, AverageSize = 4.5f, MinY = 330, MaxY = 560, NoiseId = 221,
                           StripMineOnly = false, DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f },
            new OreEntry { Note = "Iron: ribbons into the wall",  Ore = BlockType.IronOre,      Layer = StoneLayer.Soft, Shape = VeinShape.Ribbon, VeinsPerChunk = 3.98f, MinSize = 5, MaxSize = 12, AverageSize = 8f,   RibbonLength = 6, MinY = 340, MaxY = 520, NoiseId = 222 },
            new OreEntry { Note = "Coal: round blobs, higher",    Ore = BlockType.CoalOre,      Layer = StoneLayer.Soft, Shape = VeinShape.Blob,   VeinsPerChunk = 1.86f, MinSize = 7, MaxSize = 16, AverageSize = 11f,  MinY = 400, MaxY = 535, NoiseId = 223 },
            new OreEntry { Note = "Cobaltine: strip mining only, lower half of soft stone", Ore = BlockType.CobaltineOre, Layer = StoneLayer.Soft, Shape = VeinShape.Lump, VeinsPerChunk = CobaltineVeins, MinSize = 2, MaxSize = 4, AverageSize = 3f, MinY = 330, MaxY = 450, NoiseId = 224,
                           StripMineOnly = true, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.5f },
            new OreEntry { Note = "Ruby: rare gem, 1-2 a vein",   Ore = BlockType.RubyOre,      Layer = StoneLayer.Soft, Shape = VeinShape.Lump,   VeinsPerChunk = 0.3f,  MinSize = 1, MaxSize = 2, AverageSize = 1.5f, MinY = 336, MaxY = 430, NoiseId = 225 },
        };

        // Starting values, set from the ore report (19 Dec 2026). Tin: ~48 blocks per chunk (since the balance pass about
        // 9.7 of them from the cave bonus, so fewer normal veins).
        // Cobaltine: about a quarter of tin's blocks per chunk.
        const float TinVeins = 8.65f, CobaltineVeins = 4.03f;

        /// <summary>The stone block each layer is made of (the only block its ores replace).</summary>
        public static BlockType StoneOf(StoneLayer layer) =>
            layer == StoneLayer.Soft ? BlockType.SoftStone : layer == StoneLayer.Regular ? BlockType.Stone : BlockType.HardStone;
    }
}
