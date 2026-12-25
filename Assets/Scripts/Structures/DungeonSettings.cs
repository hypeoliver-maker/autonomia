namespace Autonomia
{
    /// <summary>
    /// How rare the bigger dungeons are, in one place. The world is split into square regions of chunks;
    /// each region has one spot (picked from the seed) that holds a dungeon with the given chance. The spot
    /// still has to fit (flat dry ground for surface ones; for underground ones, soft stone deep under the
    /// ground with a cave breaking into it), so the real
    /// count comes out a bit lower; the dungeon report (Autonomia menu) prints the real numbers.
    ///
    /// A chunk is 20 x 20 blocks; the 10000 x 10000 world has 250000 chunks.
    /// </summary>
    public static class DungeonSettings
    {
        // Underground (mineshafts and hideouts): a region of 4 x 4 chunks (80 x 80 blocks) is about one cave
        // area. 20% of them get a spot and about 7 in 10 spots have a cave running into them, so about 14% of
        // cave areas hold a dungeon and most caves you explore have none (Oliver: 12-17%).
        public static int UndergroundRegion = 4;
        public static float UndergroundChance = 0.20f;
        // Oliver, 22 Dec 2026: a dungeon about every second or third mining trip. A second draw per region on top of the first one, only in new worlds
        // and the unexplored parts of older ones (DungeonLayout.cs). The walkways in the big caves (CaveWalkways.cs) come on top of that.
        public static float MoreUndergroundChance = 0.25f;
        public static int AbandonedMineWeight = 40, GoblinMineWeight = 25, HideoutWeight = 35;
        // Underground dungeons are only found from the caves (Oliver): no stairs to the surface, at least this
        // much rock between their highest block and the ground, and a cave has to break into them in at least
        // MinCaveOpenings places. No more than MaxCaveShare of a dungeon's rooms may already be cave (a dungeon
        // swallowed by a huge cave room would just look like a broken cave).
        public static int UndergroundCover = 8;
        public static int MinCaveOpenings = 4;
        public static float MaxCaveShare = 0.35f;

        // Goblin forts, the small old ones. Only where somebody had been before the fortress came (Kingdom/BigSites.cs): one region of 8 x 8 chunks in every 5 has a spot (one per 320 chunks); about 2 in 3
        // spots are flat and open enough, so about one fort per 500 chunks.
        public static int FortRegion = 8;
        public static float FortChance = 0.2f;

        // Ship crashes: rare. One region of 16 x 16 chunks in every ~8 has a spot (one per 2100 chunks); with
        // the fit check, about one ship per 3000 chunks.
        public static int ShipRegion = 16;
        public static float ShipChance = 0.12f;

        // A new site's crew uses the first N authored posts, up to the number in that layout.
        // Shipwrecks and abandoned mines have no guard posts. Existing rosters never grow.
        public static int HutGuards = 2, PrisonGuards = 2, BunkerGuards = 2;
        public static int FortGuards = 8, MineGuards = 6, HideoutGuards = 3;
        /// <summary>A maze's goblins are counted per chunk of it (SiteGuards numbers 16 to a chunk).</summary>
        public const int MazeGuardsPerChunk = 16;
        public static int GuardCount(StructureKind kind)
        {
            switch (kind)
            {
                case StructureKind.GoblinMaze: case StructureKind.GoblinFortress: return MazeGuardsPerChunk;
                case StructureKind.GoblinHut: return HutGuards;
                case StructureKind.GoblinPrison: return PrisonGuards;
                case StructureKind.GoblinBunker: return BunkerGuards;
                case StructureKind.GoblinFort: return FortGuards;
                case StructureKind.GoblinMineshaft: return MineGuards;
                case StructureKind.GoblinHideout: return HideoutGuards;
                default: return 0;
            }
        }

        // Protect every player, including a friend already inside when the host loads the chunk.
        public static float SpawnMinDistance = 9f;
        // Keep the original quiet zones for random encounters.
        public static float SiteRange = 30f, GuardRange = 32f;
        /// <summary>Caged chickens appear when you come this close.</summary>
        public static float ChickenRange = 48f;

        /// <summary>About one of this kind per this many chunks (before the fit check), for the blueprints and reports.</summary>
        public static int ChunksPer(StructureKind kind)
        {
            float under = UndergroundRegion * UndergroundRegion / (UndergroundChance + MoreUndergroundChance);
            float weights = AbandonedMineWeight + GoblinMineWeight + HideoutWeight;
            switch (kind)
            {
                case StructureKind.GoblinFort: return (int)(FortRegion * FortRegion / FortChance);
                case StructureKind.ShipCrash: return (int)(ShipRegion * ShipRegion / ShipChance);
                case StructureKind.AbandonedMineshaft: return (int)(under * weights / AbandonedMineWeight);
                case StructureKind.GoblinMineshaft: return (int)(under * weights / GoblinMineWeight);
                case StructureKind.GoblinHideout: return (int)(under * weights / HideoutWeight);
                default: return 0;
            }
        }
    }
}
