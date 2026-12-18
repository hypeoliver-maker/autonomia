namespace Autonomia
{
    /// <summary>One place that makes any structure by kind. The placers go through this (or DungeonPlacer.Blueprint).</summary>
    public static class StructureCatalog
    {
        public static readonly StructureKind[] All =
        {
            StructureKind.GoblinHut, StructureKind.GoblinHouse, StructureKind.GoblinPrison, StructureKind.GoblinBunker,
            StructureKind.GoblinFort, StructureKind.ShipCrash, StructureKind.AbandonedMineshaft, StructureKind.GoblinMineshaft,
            StructureKind.GoblinHideout,
        };

        /// <summary>The structure for this kind and seed. For the dungeons the seed also picks the variant.</summary>
        public static StructureBlueprint Generate(StructureKind kind, int seed)
        {
            switch (kind)
            {
                case StructureKind.GoblinHouse: return GoblinHouse.Generate(seed);
                case StructureKind.GoblinPrison: return GoblinPrison.Generate(seed);
                case StructureKind.GoblinBunker: return GoblinBunker.Generate(seed);
                case StructureKind.GoblinFort: return GoblinFort.Generate(seed);
                case StructureKind.ShipCrash: return ShipCrash.Generate(seed);
                case StructureKind.AbandonedMineshaft: return Mineshaft.Generate(seed, true);
                case StructureKind.GoblinMineshaft: return Mineshaft.Generate(seed, false);
                case StructureKind.GoblinHideout: return GoblinHideout.Generate(seed);
                default: return GoblinHut.Generate(seed);
            }
        }
    }
}
