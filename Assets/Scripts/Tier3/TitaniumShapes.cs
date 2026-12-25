using static Autonomia.ShapeArt;

namespace Autonomia
{
    /// <summary>
    /// The 3D bodies of the titanium machines, in the measure of World/MachineShapes.cs (pixels, 32 to a block, y down). All of
    /// them share one build: a pale plinth and corner posts, violet bands, and a strip of ice blue light, so tier 3 is known at a
    /// glance. The moving parts are in Tier3/TitaniumMotion.cs.
    /// </summary>
    static class TitaniumShapes
    {
        internal static MachineShapes.Quad[] Make(MachineShapes.Relief r, BlockType type, int kind)
        {
            if (type == BlockType.TitaniumCable) return null;
            if (type == BlockType.TitaniumCrate) return Crate(r, kind).Done();
            return (kind == 0 ? Lid(r, type) : kind == 3 ? Side(r, type) : Front(r, type)).Done();
        }

        // Posts at the four corners, and a violet band along the foot with a line of light over it.
        static MachineShapes.Relief Posts(MachineShapes.Relief r, bool foot)
        {
            foreach (float x in new[] { 0.6f, 28.4f })
                r.Box(x, 1f, x + 3f, 31f, 0f, 1.1f, Pale).Box(x + 0.6f, 4f, x + 2.4f, 7f, 1.1f, 1.5f, Violet);
            if (foot) r.Box(3.6f, 29.2f, 28.4f, 31f, 0f, 1f, Violet);
            return r;
        }

        static MachineShapes.Relief Side(MachineShapes.Relief r, BlockType type)
        {
            Posts(r, true);
            if (type == BlockType.TitaniumChargingTable) return Cells(r);
            r.Sink(6, 8, 26, 25, 2f, TitaniumDark, 0.8f);
            if (type == BlockType.TitaniumRefinery || type == BlockType.TitaniumExtractor)
                for (int i = 0; i < 3; i++) r.Box(8.5f + i * 5.5f, 8, 11.5f + i * 5.5f, 25, -2f, 0.6f, i == 1 ? Violet : Pale);   // pipes
            else
                for (int i = 0; i < 4; i++) r.Box(7.5f, 9.6f + i * 3.9f, 24.5f, 11.4f + i * 3.9f, -2f, 0.1f, Pale, 0.94f);           // cooling fins
            return r.Box(7, 26.4f, 25, 27.2f, 0f, 0.4f, Ice, 1f, true);
        }

        static MachineShapes.Relief Cells(MachineShapes.Relief r)
        {
            r.Sink(5, 7, 27, 24, 2.6f, VioletDark, 0.8f);
            for (int i = 0; i < 3; i++)
                r.Box(6.6f + i * 6.8f, 9.4f, 11.6f + i * 6.8f, 23f, -2.6f, 0.4f, Pale).Box(8f + i * 6.8f, 11.4f, 10.2f + i * 6.8f, 21f, 0.4f, 0.7f, Ice, 1f, true)
                 .Box(7.8f + i * 6.8f, 8.2f, 10.4f + i * 6.8f, 9.4f, -2.2f, 0f, Violet);
            return r.Box(7, 26, 25, 27.4f, 0f, 0.5f, Violet);
        }

        static MachineShapes.Relief Lid(MachineShapes.Relief r, BlockType type)
        {
            if (type == BlockType.TitaniumSolarPanel)
            {
                r.Sink(3, 3, 29, 29, 1.3f, Own, 1.1f);
                foreach (float x in new[] { 11f, 20f }) r.Box(x, 3, x + 1, 29, -1.3f, -0.3f, Pale);
                foreach (float y in new[] { 11f, 20f }) r.Box(3, y, 29, y + 1, -1.3f, -0.2f, Violet);
                return r.Frame(3, 3, 29, 29, 1.6f, 0.9f, Pale);
            }
            foreach (float x in new[] { 1f, 26f })
                foreach (float y in new[] { 1f, 26f }) r.Box(x, y, x + 5, y + 5, 0f, 0.9f, Pale);
            switch (type)
            {
                case BlockType.TitaniumFurnace:   // a grate over the glow, between two thick coils
                    r.Sink(8, 9, 24, 23, 3.5f, VioletDark, 0.9f, TitaniumDark);
                    for (int i = 0; i < 4; i++) r.Box(8, 9.7f + i * 3.5f, 24, 11.4f + i * 3.5f, -2f, 0.4f, Pale);
                    foreach (float y in new[] { 3f, 25.4f })
                    {
                        r.Box(7, y, 25, y + 3.4f, 0f, 2.6f, Violet);
                        for (int i = 0; i < 3; i++) r.Box(9f + i * 5.5f, y - 0.5f, 11f + i * 5.5f, y + 3.9f, 0f, 3.2f, Pale);
                    }
                    return r;
                case BlockType.TitaniumMacerator:   // a hopper with three rollers set with diamond teeth
                    r.Sink(8, 8, 24, 24, 7f, Black, 0.8f, TitaniumDark).Frame(8, 8, 24, 24, 2.4f, 3.4f, Pale).Frame(8, 8, 24, 24, 0.8f, 3.9f, Violet);
                    for (int k = 0; k < 3; k++)
                    {
                        float y = 8.5f + k * 5.2f;
                        r.Box(8, y, 24, y + 4.6f, -7f, -3f, TitaniumDark);
                        for (int i = 0; i < 5; i++) r.Box(8.9f + i * 3.1f, y + 1.2f, 10.5f + i * 3.1f, y + 3.4f, -3f, -1.6f, Ice, 0.9f);
                    }
                    return r;
                case BlockType.TitaniumSmasher:   // the press cylinder, held by four bolts (the ram's rod comes up through it)
                    r.Disc(16, 16, 9.5f, 0f, 1.8f, TitaniumDark).Disc(16, 16, 7f, 1.8f, 5f, Pale).Disc(16, 16, 3.2f, 5f, 6f, Violet);
                    return r.Box(7.6f, 15, 9.4f, 17, 1.8f, 4f, Violet).Box(22.6f, 15, 24.4f, 17, 1.8f, 4f, Violet);
                case BlockType.TitaniumBatteryBox:   // two terminals and a gauge of light between them
                    return r.Disc(9.5f, 16, 5f, 0f, 1.8f, Violet).Disc(9.5f, 16, 2.6f, 1.8f, 4.4f, Pale)
                        .Disc(22.5f, 16, 5f, 0f, 1.8f, TitaniumDark).Disc(22.5f, 16, 2.6f, 1.8f, 4.4f, Pale).Box(15.3f, 8, 16.7f, 24, 0f, 0.8f, Ice, 1f, true);
                case BlockType.TitaniumGenerator:   // the turbine's case, and one exhaust
                    r.Disc(14.5f, 17.5f, 10f, 0f, 2.4f, Pale).Disc(14.5f, 17.5f, 7.2f, 2.4f, 3.6f, TitaniumDark).Disc(14.5f, 17.5f, 3f, 3.6f, 5f, Violet);
                    return r.Box(22.4f, 3, 27.4f, 8, 0f, 6.5f, TitaniumDark).Box(21.8f, 2.4f, 28f, 8.6f, 5f, 6.5f, Pale).Box(23.4f, 4, 26.4f, 7, 6.5f, 6.55f, Black);
                case BlockType.UraniumReactor:   // the cap over the core, and four fuel rod ports
                    r.Disc(16, 16, 9f, 0f, 2.6f, Pale).Disc(16, 16, 6.6f, 2.6f, 4.4f, TitaniumDark).Disc(16, 16, 3.6f, 4.4f, 4.8f, Ice);
                    foreach (float x in new[] { 6.5f, 25.5f })
                        foreach (float y in new[] { 6.5f, 25.5f }) r.Disc(x, y, 2.8f, 0f, 3.6f, Violet).Disc(x, y, 1.4f, 3.6f, 4.2f, Pale);
                    return r;
                case BlockType.TitaniumRefinery:   // three columns, the tallest in the back
                    return r.Disc(10.5f, 19.5f, 7f, 0f, 4f, Pale).Disc(10.5f, 19.5f, 5f, 4f, 5.4f, Violet).Disc(22.5f, 22.5f, 4.4f, 0f, 3f, TitaniumDark)
                        .Disc(22.5f, 9f, 4.2f, 0f, 8f, Pale).Disc(22.5f, 9f, 3f, 8f, 8.05f, Black).Box(12, 8, 19, 10, 1f, 3f, Violet);
                case BlockType.TitaniumExtractor:   // a bowl of rubber under a ring
                    return r.Disc(16, 16, 10.5f, 0f, 1.4f, Pale).Disc(16, 16, 8f, 1.4f, 2.4f, Violet).Disc(16, 16, 6f, 2.4f, 3f, Cream, 0.95f);
                default:   // charging table: a coil in three steps to stand on, low enough not to trip over
                    return r.Disc(16, 16, 13f, 0f, 0.5f, Pale).Disc(16, 16, 10.5f, 0.5f, 0.8f, Violet).Disc(16, 16, 7.5f, 0.8f, 1.1f, Pale)
                        .Box(14.6f, 12, 17.4f, 20, 1.1f, 1.3f, Ice, 1f, true).Box(12, 14.6f, 20, 17.4f, 1.1f, 1.3f, Ice, 1f, true);
            }
        }

        static MachineShapes.Relief Front(MachineShapes.Relief r, BlockType type)
        {
            if (type == BlockType.TitaniumChargingTable) return Cells(Posts(r, true));
            if (type == BlockType.TitaniumSmasher)   // the plain smasher's press, so the same ram fits (Machines/MachineMotion.cs)
            {
                r.Sink(4, 3, 28, 28, 11f, Black, 1.5f, TitaniumDark).Frame(4, 3, 28, 28, 1.4f, 1.4f, Pale);
                r.Box(5.5f, 3, 8, 23, -8f, -4.5f, Pale, 0.9f).Box(24, 3, 26.5f, 23, -8f, -4.5f, Pale, 0.9f);
                r.Box(4, 23, 28, 28, -11f, -1.5f, TitaniumDark).Box(9, 21.8f, 23, 23, -9.5f, -2.8f, Violet, 0.95f);
                return r.Box(6, 25, 26, 26, -1.5f, -1.1f, Ice, 1f, true);
            }
            Posts(r, true);
            switch (type)
            {
                case BlockType.TitaniumFurnace:   // a wide oven with four rods of white heat, a screen over it
                    r.Box(5, 3, 27, 9.4f, 0f, 1.2f, Pale).Box(6.4f, 4.2f, 16, 8.2f, 1.2f, 1.4f, Black).Box(18, 4.6f, 20, 6.6f, 1.2f, 2f, Violet).Box(21.6f, 4.6f, 23.6f, 6.6f, 1.2f, 2f, Violet);
                    r.Sink(5, 12, 27, 27, 9f, VioletDark, 0.6f, TitaniumDark).Frame(5, 12, 27, 27, 1.1f, 1.4f, Violet);
                    for (int i = 0; i < 4; i++) r.Box(7.1f + i * 4.9f, 12, 9.3f + i * 4.9f, 27, -7f, -4.8f, TitaniumDark, 0.7f);
                    return r;
                case BlockType.TitaniumMacerator:   // jaws with diamond teeth
                    r.Sink(5, 6, 27, 21, 6f, Black, 1.2f, TitaniumDark).Frame(5, 6, 27, 21, 1.1f, 1.4f, Violet);
                    r.Box(5, 6, 27, 9, -6f, -1.6f, Pale, 0.9f).Box(5, 18, 27, 21, -6f, -1.6f, Pale, 0.9f);
                    for (int i = 0; i < 5; i++)
                        r.Box(6.2f + i * 4.2f, 9, 8.6f + i * 4.2f, 12.8f, -5f, -2f, Ice, 0.95f).Box(8.3f + i * 3.8f, 14.4f, 10.5f + i * 3.8f, 18, -5f, -2f, Ice, 0.85f);
                    return r.Box(7, 24, 25, 25.6f, 0f, 0.8f, Ice, 1f, true);
                case BlockType.TitaniumBatteryBox:   // six cells behind a violet frame
                    r.Sink(5, 5, 27, 25, 2.6f, VioletDark, 0.8f).Frame(5, 5, 27, 25, 1f, 1.2f, Pale);
                    for (int i = 0; i < 3; i++)
                        for (int j = 0; j < 2; j++)
                            r.Box(6.6f + i * 6.8f, 6.4f + j * 9.4f, 11.6f + i * 6.8f, 14.2f + j * 9.4f, -2.6f, 0.2f, Pale)
                             .Box(7.8f + i * 6.8f, 8f + j * 9.4f, 10.4f + i * 6.8f, 12.8f + j * 9.4f, 0.2f, 0.5f, Ice, 1f, true);
                    return r;
                case BlockType.TitaniumSolarPanel:   // the inverter: fins and a meter
                    for (int i = 0; i < 4; i++) r.Box(6, 5.4f + i * 2.8f, 26, 7f + i * 2.8f, 0f, 1f, Pale);
                    return r.Sink(6, 18, 26, 26, 1.6f, Black, 1.2f, TitaniumDark).Box(8, 23, 20, 24.4f, -1.6f, -1.2f, Ice, 1f, true).Box(8, 20, 14, 21.4f, -1.6f, -1.2f, Violet);
                case BlockType.TitaniumGenerator:   // one great intake; the fan in it is the moving part
                    r.Sink(5.5f, 4.5f, 26.5f, 25.5f, 5f, Black, 1.2f, TitaniumDark).Frame(5.5f, 4.5f, 26.5f, 25.5f, 1.4f, 1.6f, Pale);
                    foreach (float x in new[] { 5.5f, 23.1f })                       // corners, so the hole looks round
                        foreach (float y in new[] { 4.5f, 22.1f }) r.Box(x, y, x + 3.4f, y + 3.4f, -5f, 0.4f, Violet);
                    return r;
                case BlockType.UraniumReactor:   // a deep window on the glowing core, the rods standing in front of the light
                    r.Sink(5, 4, 27, 24, 5f, Black, 1.2f, TitaniumDark).Frame(5, 4, 27, 24, 1.4f, 1.6f, Pale);
                    r.Box(6, 6, 26, 23, -3.4f, -2.6f, Ice, 1f, true);
                    for (int i = 0; i < 4; i++) r.Box(8.6f + i * 4.5f, 5, 9.9f + i * 4.5f, 23, -2.6f, -1.2f, TitaniumDark, 0.8f);
                    return r.Box(7, 25.6f, 19, 27f, 0f, 0.6f, Ice, 1f, true).Box(22, 24.8f, 25, 27.8f, 0f, 1.2f, Violet);
                case BlockType.TitaniumRefinery:   // two glass columns, the pipes between them
                    foreach (float x in new[] { 5f, 18f }) r.Sink(x, 4, x + 9f, 22, 2.2f, Own, 1f).Frame(x, 4, x + 9f, 22, 0.9f, 1.2f, Pale);
                    return r.Box(12, 7, 20, 9, 1.2f, 2.8f, Violet).Box(12, 13, 20, 15, 1.2f, 2.8f, Violet).Box(7, 25, 19, 26.4f, 0f, 0.6f, Ice, 1f, true).Box(22, 24.4f, 25, 27.4f, 0f, 1.2f, Violet);
                default:   // rubber extractor: the sight glass over two rollers
                    return r.Sink(5, 4, 27, 15, 1.6f, Own, 1f).Frame(5, 4, 27, 15, 0.9f, 1.2f, Violet).Sink(5, 17, 27, 28, 4f, TitaniumDark, 0.7f)
                        .Disc(10.8f, 22.5f, 4.4f, -4f, -0.2f, Pale).Disc(21.2f, 22.5f, 4.4f, -4f, -0.2f, Pale)
                        .Disc(10.8f, 22.5f, 1.6f, -0.2f, 0.6f, Violet).Disc(21.2f, 22.5f, 1.6f, -0.2f, 0.6f, Violet);
            }
        }

        static MachineShapes.Relief Crate(MachineShapes.Relief r, int kind)
        {
            foreach (float x in new[] { 0.6f, 27.4f })
                foreach (float y in new[] { 0.6f, 27.4f }) r.Box(x, y, x + 4, y + 4, 0f, 0.8f, Pale);
            return kind == 2 ? r.Box(11, 2, 21, 17, 0f, 1.4f, Pale).Box(14, 7, 18, 12, 1.4f, 1.8f, Violet) : r;
        }
    }
}
