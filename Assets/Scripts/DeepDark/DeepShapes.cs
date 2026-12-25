using static Autonomia.ShapeArt;

namespace Autonomia
{
    /// <summary>
    /// The 3D bodies of the research table, the server rack and the armor workbench, in the measure of World/MachineShapes.cs
    /// (32 to a block, y down, d out of the face). Their pictures are in World/MachineArt.cs.
    /// </summary>
    static class DeepShapes
    {
        internal static MachineShapes.Relief Make(MachineShapes.Relief r, BlockType type, int kind)
        {
            if (kind == 0) return Lid(r, type);
            MachineShapes.Casing(r, Violet);
            if (kind == 3)
            {
                r.Sink(6, 7, 26, 25, 2.2f, TitaniumDark, 0.8f);
                for (int i = 0; i < 5; i++) r.Box(7, 8.4f + i * 3.3f, 25, 10.2f + i * 3.3f, -2.2f, 0.1f, Pale, 0.94f);
                return type == BlockType.ArmorWorkbench ? r : r.Box(7, 26.2f, 25, 27f, 0f, 0.4f, Ice, 1f, true);
            }
            switch (type)
            {
                case BlockType.ResearchTable:   // a screen leaning a little out of its frame, a slot for the cartridges
                    return r.Sink(4, 4.8f, 28, 20.2f, 1.4f, Own, 1.2f).Frame(4, 4.8f, 28, 20.2f, 1.2f, 2f, Dark).Box(4, 23, 17, 24.4f, 0f, 1.6f, Pale).Box(4, 26.2f, 17, 27.6f, 0f, 1.6f, Pale);
                case BlockType.ServerRack:   // blades that stand out by turns
                    r.Sink(4, 4.6f, 28, 27.6f, 3f, Black, 1f, Dark);
                    for (int i = 0; i < 6; i++) r.Box(4.6f, 5.2f + i * 3.7f, 27.4f, 8.3f + i * 3.7f, -3f, i % 2 == 0 ? -0.6f : -0.2f, Own, 1.1f).Box(5.2f, 5.8f + i * 3.7f, 6.4f, 7.7f + i * 3.7f, -0.6f, 0.6f, Violet);
                    return r;
                default:   // the suit on its screen, a tool on each side
                    r.Sink(9, 4.8f, 23, 26.6f, 1.6f, Own, 1.2f).Frame(9, 4.8f, 23, 26.6f, 1.2f, 1.6f, Violet);
                    foreach (float x in new[] { 3.4f, 25.4f }) r.Box(x, 6, x + 3.2f, 16, 0f, 1.6f, Steel).Box(x + 0.8f, 16, x + 2.4f, 21, 0f, 1.2f, Copper);
                    return r;
            }
        }

        static MachineShapes.Relief Lid(MachineShapes.Relief r, BlockType type)
        {
            r.Frame(2.4f, 2.4f, 29.6f, 29.6f, 2f, 0.8f, Violet);
            switch (type)
            {
                case BlockType.ResearchTable:   // the table of light, and a small dish at the back that listens
                    return r.Sink(5.5f, 5.5f, 26.5f, 26.5f, 1f, Own, 1.2f).Frame(5.5f, 5.5f, 26.5f, 26.5f, 1.4f, 1.2f, Dark).Box(13, 14, 19, 18, -1f, 1f, Pale).Box(14, 15.4f, 18, 16.6f, 1f, 1.05f, Black);
                case BlockType.ServerRack:   // two fans in their rings
                    foreach (float y in new[] { 10.2f, 21.8f }) r.Ring(16, y, 5.8f, 4.4f, 0f, 1.4f, Dark);
                    return r;
                default:   // the stand, and an arm on both sides that reaches over it
                    r.Disc(16, 16, 11.5f, 0f, 1f, Dark).Ring(16, 16, 10f, 8.8f, 1f, 1.4f, Ice).Disc(16, 16, 7.4f, 1f, 1.8f, Pale);
                    foreach (bool left in new[] { true, false })
                        r.Box(left ? 1.4f : 27.6f, 13.6f, left ? 4.4f : 30.6f, 18.4f, 0f, 8f, Violet).Box(left ? 1.8f : 21f, 14.6f, left ? 11f : 30.2f, 17.4f, 8f, 9.6f, Pale).Box(left ? 9f : 21.4f, 15.2f, left ? 10.6f : 23f, 16.8f, 4.8f, 8f, Copper);
                    return r;
            }
        }
    }
}
