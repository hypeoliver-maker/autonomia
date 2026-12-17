namespace Autonomia
{
    /// <summary>One place that makes any structure by kind. The future placer should go through this.</summary>
    public static class StructureCatalog
    {
        public static readonly StructureKind[] All =
        {
            StructureKind.GoblinHut, StructureKind.GoblinHouse, StructureKind.GoblinPrison, StructureKind.GoblinBunker,
        };

        public static StructureBlueprint Generate(StructureKind kind, int seed)
        {
            switch (kind)
            {
                case StructureKind.GoblinHouse: return GoblinHouse.Generate(seed);
                case StructureKind.GoblinPrison: return GoblinPrison.Generate(seed);
                case StructureKind.GoblinBunker: return GoblinBunker.Generate(seed);
                default: return GoblinHut.Generate(seed);
            }
        }
    }
}
