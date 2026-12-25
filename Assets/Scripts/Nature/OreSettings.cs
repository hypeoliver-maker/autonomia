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
    /// Where a vein may start, next to lava. Near: the first block touches lava on any side (bauxite).
    /// Wall: the first block has lava right beside it, in the wall of the lava lake (sapphire, like diamonds by lava).
    /// </summary>
    public enum LavaRule { None, Near, Wall }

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
            [Tooltip("Tier 2: the tier 1 ore this ore's rate is measured against. When set, VeinsPerChunk is ignored: the veins come from the 'Tier 2 rates' share of that tier 1 ore's blocks per chunk (veins x average size).")]
            public BlockType RateOf = BlockType.Air;
            [Tooltip("Near: veins start touching lava. Wall: veins start in the wall right beside lava. None: anywhere.")]
            public LavaRule Lava = LavaRule.None;
            [Tooltip("Lava ores: the share of veins that start anywhere instead of next to lava (0 = only next to lava). A chunk without lava gets only this share.")]
            [Range(0f, 1f)] public float AwayFromLava = 0f;
            [Tooltip("Tier 2 only: extra factor on the veins from the Tier 2 rates share, to make the real blocks per chunk match it. Lava ores need it: they get no cave bonus (the tier 1 ore they are measured against does) and some chunks have no lava. 1 = none.")]
            public float RateBoost = 1f;
            [Tooltip("How often this ore shows up in caves, as a factor (1 = normal, 0.34 = 66% less, 1.2 = 20% more). Above 1 it raises the ore's cave bonus (veins starting in cave walls). Below 1 it lowers its cave bonus the same way, and a normal vein that would touch a cave is kept only with this chance, otherwise it moves into solid stone, so the ore's total per chunk stays the same. Oliver, 20 Dec 2026: tin 0.34 (it was the main cave ore), iron 1.2, tier 1 ruby 1.05.")]
            public float CaveChance = 1f;
        }

        [Header("Rich ore")]
        [Tooltip("Chance that a vein holds exactly one rich ore block.")]
        [Range(0f, 1f)] public float RichChance = 0.15f;
        [Tooltip("A rich ore block drops this many times a normal one.")]
        public int RichMultiplier = 3;

        [Header("Cave bonus (ore you can see in cave walls)")]
        [Tooltip("Chance per bare cave-wall block to start a vein of that layer's ore (same size and shape rules as the ore's normal veins). 0.025 = 2.5%. Strip-mine-only ores (cobaltine) are never picked; 19 Dec 2026 it went from 0.0123 to 0.0097 when tin left the caves, then to 0.0141 when tin came back (balance pass), so coal, iron and copper keep the same cave ore.")]
        [Range(0f, 0.2f)] public float CaveWallChance = 0.0141f;
        [Tooltip("The same chance in regular stone (tier 2). Its caves are far bigger, so at the soft stone's chance most tier 2 ore came from cave walls (tier 2 coal was 129% of tier 1). Set so the cave bonus adds about as much on top of the veins as in soft stone (Oliver, 19 Dec 2026).")]
        [Range(0f, 0.2f)] public float CaveWallChanceRegular = 0.003f;

        [Header("Solid wall mining")]
        [Tooltip("Share of the old cave bonus and naturally exposed veins to keep. Rejected natural veins retry in stone.")]
        [Range(0f,1f)] public float CaveExposure = 0.65f;
        [Tooltip("Extra buried blocks per chunk before placement losses. Tin includes its ordinary vein budget because some cave tin was already reassigned to stone. Tier two uses the corresponding ore shares. Rare gems and cobaltine keep their original budgets.")]
        [Min(0)] public float BuriedCopper = 210f, BuriedIron = 190f, BuriedCoal = 120f, TinBlockBudget = 128f;
        [Tooltip("Regular stone has more ore kinds and less solid space. Adjust the extra budget independently.")]
        [Min(0)] public float RegularBuriedScale = 0.80f;
        [HideInInspector]
        [Range(0f, 1f)] public float WallTarget = 0.70f;
        [Tooltip("Clearance in blocks from air or liquid for added wall veins and the tunnel survey.")]
        [Range(1, 4)] public int WallReach = 2;

        public float BuriedVeins(OreEntry e)
        {
            bool derived = e.RateOf != BlockType.Air;
            float blocks = (derived ? e.RateOf : e.Ore) switch
            {
                BlockType.CopperOre => BuriedCopper,
                BlockType.IronOre => BuriedIron,
                BlockType.CoalOre => BuriedCoal,
                BlockType.TinOre => TinBlockBudget,
                _ => 0f
            };
            if (derived) blocks *= Tier2Share(e.Ore) * (e.Lava == LavaRule.None ? RegularBuriedScale : 1f) * e.RateBoost;
            // Tin already includes veins moved from the caves. Count them once.
            if (e.Ore == BlockType.TinOre || e.Ore == BlockType.TinOreT2)
                blocks -= VeinsOf(e) * e.AverageSize;
            return e.AverageSize > 0 ? Mathf.Max(0, blocks / e.AverageSize) : 0f;
        }

        [Header("Placement")]
        [Tooltip("How many spots a vein tries before it is skipped, when it would come out below its minimum size.")]
        public int PlaceTries = 8;
        [Tooltip("Strip-mine-only ores (cobaltine): how many spots a vein tries before it is skipped. More than PlaceTries, because every spot next to a cave is off limits, and no ore may be lost.")]
        public int StripMineTries = 40;

        [Header("Guaranteed ore (the game needs it: cobaltine for the industrial drill)")]
        [Tooltip("This ore is guaranteed everywhere in the world: one chunk in every GuaranteeRegion x GuaranteeRegion chunks gets extra veins until it holds GuaranteeMinBlocks.")]
        public BlockType GuaranteedOre = BlockType.CobaltineOre;
        [Tooltip("Side of the guarantee region, in chunks (4 = 80 x 80 blocks).")]
        public int GuaranteeRegion = 4;
        [Tooltip("At least this many blocks of the guaranteed ore in the chosen chunk of every region. The industrial drill needs 3 cobaltine (1 block = 1 cobaltine).")]
        public int GuaranteeMinBlocks = 6;

        [Header("Tier 2 rates (share of the tier 1 ore's blocks per chunk; Oliver, 19 Dec 2026)")]
        [Tooltip("Tier 2 has more ore types, so each tier 1 ore is rarer there. 0.65 = 65% of the tier 1 rate (Oliver started them at 60%; raised to 65% so tier 2 holds more ore than tier 1, as he asked). The ore report (Autonomia > Tier 2 report) prints the totals: tier 2 must hold more ore blocks per chunk than tier 1.")]
        public float Tier2Iron = 0.65f;
        public float Tier2Copper = 0.65f, Tier2Tin = 0.65f, Tier2Coal = 0.65f, Tier2Ruby = 0.65f;
        [Tooltip("Zinc and nickel: share of tier 1 copper (they spawn like copper).")]
        public float Tier2Zinc = 0.65f, Tier2Nickel = 0.65f;
        [Tooltip("Bauxite: share of tier 1 iron (it behaves like iron, in long veins next to lava).")]
        public float Tier2Bauxite = 0.4f;
        [Tooltip("Gold: share of tier 1 copper.")]
        public float Tier2Gold = 0.2f;
        [Tooltip("Sapphire: share of tier 1 ruby (only in the wall beside lava).")]
        public float Tier2Sapphire = 0.1f;

        /// <summary>The 'Tier 2 rates' share for a tier 2 ore (0 if it has none).</summary>
        public float Tier2Share(BlockType ore)
        {
            switch (ore)
            {
                case BlockType.IronOreT2: return Tier2Iron;
                case BlockType.CopperOreT2: return Tier2Copper;
                case BlockType.TinOreT2: return Tier2Tin;
                case BlockType.CoalOreT2: return Tier2Coal;
                case BlockType.RubyOreT2: return Tier2Ruby;
                case BlockType.ZincOre: return Tier2Zinc;
                case BlockType.NickelOre: return Tier2Nickel;
                case BlockType.BauxiteOre: return Tier2Bauxite;
                case BlockType.GoldOre: return Tier2Gold;
                case BlockType.SapphireOre: return Tier2Sapphire;
                default: return 0f;
            }
        }

        /// <summary>
        /// Veins per chunk the generator uses: VeinsPerChunk, or for a tier 2 ore with RateOf set, its share of that
        /// tier 1 ore's planned blocks per chunk divided by its own average vein size.
        /// </summary>
        public float VeinsOf(OreEntry e)
        {
            if (e == null) return 0f;
            if (e.RateOf == BlockType.Air) return e.VeinsPerChunk;
            OreEntry src = null;
            foreach (var o in Ores) if (o != null && o.Ore == e.RateOf && o.Layer == StoneLayer.Soft && o.RateOf == BlockType.Air) { src = o; break; }
            if (src == null || e.AverageSize <= 0f) return 0f;
            return Tier2Share(e.Ore) * Mathf.Max(0f, e.RateBoost) * src.VeinsPerChunk * src.AverageSize / e.AverageSize;
        }

        [Header("Ores per layer")]
        public List<OreEntry> Ores = new List<OreEntry>();

        static OreSettings current;

        /// <summary>The settings in use: the asset in Resources, or the built-in defaults.</summary>
        public static OreSettings Current
        {
            get
            {
                // not "== null": Unity calls what it has destroyed null, as it does while the game closes, and a chunk worker
                // asking then would load it off the main thread and crash the game
                if (ReferenceEquals(current, null))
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
        /// Oliver, 19 Dec 2026 (tier 2): ruby is rare in the whole soft stone, veins of 2-4. Regular stone (tier 2) holds coal,
        /// copper, iron, ruby and tin (own blocks, tier 1 vein rules), zinc and nickel (like copper), bauxite (long veins, almost
        /// only next to lava), gold (2-4) and sapphire (2-4, in the wall beside lava); no cobaltine. Their rates are shares of the
        /// tier 1 rates (the "Tier 2 rates" block). Hard stone has no ores yet: add entries with Layer = Hard when they are defined.
        /// </summary>
        public static List<OreEntry> DefaultOres() => new List<OreEntry>
        {
            new OreEntry { Note = "Copper: small veins",          Ore = BlockType.CopperOre,    Layer = StoneLayer.Soft, Shape = VeinShape.Lump,   VeinsPerChunk = 8.14f, MinSize = 3, MaxSize = 6,  AverageSize = 4.5f, MinY = 350, MaxY = 530, NoiseId = 220 },
            new OreEntry { Note = "Tin: anywhere in soft stone, caves too", Ore = BlockType.TinOre, Layer = StoneLayer.Soft, Shape = VeinShape.Lump, VeinsPerChunk = TinVeins, MinSize = 3, MaxSize = 6, AverageSize = 4.5f, MinY = 330, MaxY = 560, NoiseId = 221, CaveChance = TinCave,
                           StripMineOnly = false, DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f },
            new OreEntry { Note = "Iron: ribbons into the wall",  Ore = BlockType.IronOre,      Layer = StoneLayer.Soft, Shape = VeinShape.Ribbon, VeinsPerChunk = 3.98f, MinSize = 5, MaxSize = 12, AverageSize = 8f,   RibbonLength = 6, MinY = 340, MaxY = 520, NoiseId = 222, CaveChance = IronCave },
            new OreEntry { Note = "Coal: round blobs, higher",    Ore = BlockType.CoalOre,      Layer = StoneLayer.Soft, Shape = VeinShape.Blob,   VeinsPerChunk = 1.86f, MinSize = 7, MaxSize = 16, AverageSize = 11f,  MinY = 400, MaxY = 535, NoiseId = 223 },
            new OreEntry { Note = "Cobaltine: strip mining only, lower half of soft stone", Ore = BlockType.CobaltineOre, Layer = StoneLayer.Soft, Shape = VeinShape.Lump, VeinsPerChunk = CobaltineVeins, MinSize = 2, MaxSize = 4, AverageSize = 3f, MinY = 330, MaxY = 450, NoiseId = 224,
                           StripMineOnly = true, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.5f },
            new OreEntry { Note = "Ruby: rare gem, 2-4 a vein, the whole soft stone", Ore = BlockType.RubyOre, Layer = StoneLayer.Soft, Shape = VeinShape.Lump, VeinsPerChunk = RubyVeins, MinSize = 2, MaxSize = 4, AverageSize = 3f, MinY = 330, MaxY = 560, NoiseId = 225, CaveChance = RubyCave,
                           DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f },

            // ---- tier 2: regular stone (Oliver, 19 Dec 2026). Veins per chunk come from the "Tier 2 rates" block (RateOf). ----
            T2("Coal (tier 2): round blobs",   BlockType.CoalOreT2,   BlockType.CoalOre,   VeinShape.Blob,   7, 16, 11f,  6, 226),
            T2("Iron (tier 2): ribbons",       BlockType.IronOreT2,   BlockType.IronOre,   VeinShape.Ribbon, 5, 12, 8f,   6, 227, cave: IronCave),
            T2("Copper (tier 2): small veins", BlockType.CopperOreT2, BlockType.CopperOre, VeinShape.Lump,   3, 6,  4.5f, 6, 228),
            T2("Tin (tier 2): small veins",    BlockType.TinOreT2,    BlockType.TinOre,    VeinShape.Lump,   3, 6,  4.5f, 6, 229, cave: TinCave),
            T2("Ruby (tier 2): rare gem",      BlockType.RubyOreT2,   BlockType.RubyOre,   VeinShape.Lump,   2, 4,  3f,   6, 230),
            T2("Zinc: like copper",            BlockType.ZincOre,     BlockType.CopperOre, VeinShape.Lump,   3, 6,  4.5f, 6, 231),
            T2("Nickel: like copper",          BlockType.NickelOre,   BlockType.CopperOre, VeinShape.Lump,   3, 6,  4.5f, 6, 232),
            T2("Bauxite: long ribbons next to lava", BlockType.BauxiteOre, BlockType.IronOre, VeinShape.Ribbon, 6, 14, 10f, 12, 233, LavaRule.Near, 0f, 1.55f),
            T2("Gold: rare, 2-4 a vein",       BlockType.GoldOre,     BlockType.CopperOre, VeinShape.Lump,   2, 4,  3f,   6, 234),
            T2("Sapphire: in the wall beside lava", BlockType.SapphireOre, BlockType.RubyOre, VeinShape.Lump, 2, 4, 3f, 6, 235, LavaRule.Wall, 0f, 1.45f),

            // ---- tier 3 gate (Oliver, 21 Dec 2026): Voltite deep in the regular stone, like cobaltine deep in the soft stone. ----
            // Veins of 2-4, only in the lower half of the regular stone, strip mining only (never touching cave air or liquid),
            // rarer than cobaltine (1.2 veins a chunk against cobaltine's 4.03, same vein sizes). Only an explosive charge frees it.
            new OreEntry { Note = "Voltite: strip mining only, lower half of regular stone, rarer than cobaltine", Ore = BlockType.Voltite, Layer = StoneLayer.Regular,
                           Shape = VeinShape.Lump, VeinsPerChunk = VoltiteVeins, MinSize = 2, MaxSize = 4, AverageSize = 3f, MinY = 1, MaxY = 560, NoiseId = 236,
                           StripMineOnly = true, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.5f },

            // ---- tier 3 (Oliver, 24 Dec 2026): hard stone holds only these and the three below. Few veins, so it is long from find to find, but 6 to 10 blocks in each. ----
            new OreEntry { Note = "Titanium (tier 3): few veins, 6-10 in each", Ore = BlockType.TitaniumOre, Layer = StoneLayer.Hard, Shape = VeinShape.Lump,
                           VeinsPerChunk = 9f, MinSize = 6, MaxSize = 10, AverageSize = 8f, MinY = 1, MaxY = 560, NoiseId = 237, DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f },
            new OreEntry { Note = "Diamond (tier 3): fewer still, lower half of the hard stone, 6-10 in each", Ore = BlockType.DiamondOre, Layer = StoneLayer.Hard, Shape = VeinShape.Lump,
                           VeinsPerChunk = 3.5f, MinSize = 6, MaxSize = 10, AverageSize = 8f, MinY = 1, MaxY = 560, NoiseId = 238, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.5f },
            // The deep dark (Oliver, 25 Dec 2026): uranium only grows in the underground jungles now (DeepDark/Jungle.cs), silver and tungsten take its place.
            new OreEntry { Note = "Lithium (tier 2): lower two thirds of the regular stone, 3-6 in each", Ore = BlockType.LithiumOre, Layer = StoneLayer.Regular, Shape = VeinShape.Lump,
                           VeinsPerChunk = 3.2f, MinSize = 3, MaxSize = 6, AverageSize = 4.5f, MinY = 1, MaxY = 560, NoiseId = 241, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.66f },
            new OreEntry { Note = "Silver (tier 3): the whole hard stone, 5-9 in each", Ore = BlockType.SilverOre, Layer = StoneLayer.Hard, Shape = VeinShape.Lump,
                           VeinsPerChunk = 6.5f, MinSize = 5, MaxSize = 9, AverageSize = 7f, MinY = 1, MaxY = 560, NoiseId = 242, DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f },
            new OreEntry { Note = "Tungsten (tier 3): lower half of the hard stone, 5-8 in each", Ore = BlockType.TungstenOre, Layer = StoneLayer.Hard, Shape = VeinShape.Lump,
                           VeinsPerChunk = 3f, MinSize = 5, MaxSize = 8, AverageSize = 6.5f, MinY = 1, MaxY = 560, NoiseId = 243, DepthByLayer = true, LayerFrom = 0f, LayerTo = 0.5f },
        };

        /// <summary>Voltite veins per chunk (Oliver: a rare find, rarer than cobaltine).</summary>
        const float VoltiteVeins = 1.2f;

        /// <summary>A tier 2 entry: the whole regular stone layer, veins from the Tier 2 rates share of the tier 1 ore 'rateOf'.</summary>
        static OreEntry T2(string note, BlockType ore, BlockType rateOf, VeinShape shape, int min, int max, float avg, int ribbon, uint noise,
                           LavaRule lava = LavaRule.None, float away = 0f, float boost = 1f, float cave = 1f) => new OreEntry
        {
            Note = note, Ore = ore, Layer = StoneLayer.Regular, Shape = shape, VeinsPerChunk = 0f, MinSize = min, MaxSize = max, AverageSize = avg,
            RibbonLength = ribbon, MinY = 1, MaxY = 560, NoiseId = noise, DepthByLayer = true, LayerFrom = 0f, LayerTo = 1f,
            RateOf = rateOf, Lava = lava, AwayFromLava = away, RateBoost = boost, CaveChance = cave,
        };

        /// <summary>Ruby in tier 1 (Oliver, 19 Dec 2026): rare, 2-4 a vein, anywhere in the soft stone, rarer than iron, coal, copper and tin.</summary>
        const float RubyVeins = 1.5f;

        /// <summary>Cave chance (Oliver, 20 Dec 2026): tin was the main cave ore, so 66% less in caves; iron 20% more; tier 1 ruby 5% more.
        /// Tin and iron in both tiers, ruby in tier 1 only. Tin's total per chunk is unchanged (its cave veins move into solid stone).</summary>
        const float TinCave = 0.34f, IronCave = 1.2f, RubyCave = 1.05f;

        // Starting values, set from the ore report (19 Dec 2026). Tin: ~48 blocks per chunk (since the balance pass about
        // 9.7 of them from the cave bonus, so fewer normal veins).
        // Cobaltine: about a quarter of tin's blocks per chunk.
        // 20 Dec 2026: tin in caves 66% less (CaveChance 0.34), so its normal veins 8.65 -> 9.85 keep it at ~48 blocks per chunk.
        const float TinVeins = 9.85f, CobaltineVeins = 4.03f;

        /// <summary>The stone block each layer is made of (the only block its ores replace).</summary>
        public static BlockType StoneOf(StoneLayer layer) =>
            layer == StoneLayer.Soft ? BlockType.SoftStone : layer == StoneLayer.Regular ? BlockType.Stone : BlockType.HardStone;
    }
}
