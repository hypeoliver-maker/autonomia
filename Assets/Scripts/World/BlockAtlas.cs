using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Builds the block texture atlas at runtime. Nature (grass, dirt, sand, trees, water) looks natural;
    /// stone is a duller grey, and machines and man-made blocks are worn, gritty industrial steel.
    /// </summary>
    public static class BlockAtlas
    {
        const int Tile = 16;

        // Fleck colors for tiles 8..16: coal, iron, copper, tin, zinc, nickel, gold, cobaltine, uranium.
        static readonly Color[] OreColors =
        {
            new Color(0.08f, 0.08f, 0.09f),
            new Color(0.80f, 0.60f, 0.48f),
            new Color(0.85f, 0.48f, 0.25f),
            new Color(0.82f, 0.84f, 0.86f),
            new Color(0.62f, 0.72f, 0.76f),
            new Color(0.62f, 0.70f, 0.60f),
            new Color(0.96f, 0.82f, 0.20f),
            new Color(0.15f, 0.35f, 0.90f),
            new Color(0.45f, 0.90f, 0.25f),
        };

        // ---- Industrial look: worn steel, grime, rust, hazard stripes (machines and man-made blocks). ----
        static readonly Color SteelDark = new Color(0.095f, 0.115f, 0.14f);
        static readonly Color Steel = new Color(0.29f, 0.34f, 0.37f);
        static readonly Color SteelLight = new Color(0.59f, 0.64f, 0.65f);
        static readonly Color Rust = new Color(0.40f, 0.24f, 0.14f);
        static readonly Color HazardYellow = new Color(0.80f, 0.60f, 0.12f);
        static readonly Color Copper = new Color(0.71f, 0.40f, 0.24f);

        /// <summary>Repeatable 0..1 noise for one pixel of one tile.</summary>
        static float Hash(int x, int y, int salt)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        /// <summary>
        /// A riveted steel plate: dark seam round the edge, lit top-left bevel, shaded bottom-right,
        /// a rivet in each corner, grime that gathers towards the bottom and a few rust specks.
        /// (Texture y runs upwards: y = 0 is the bottom row.)
        /// </summary>
        static Color Plate(int x, int y, int salt, Color body)
        {
            if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) return SteelDark;
            if ((x == 2 || x == Tile - 3) && (y == 2 || y == Tile - 3)) return SteelLight;          // rivet head
            if ((x == 3 || x == Tile - 2) && (y == 1 || y == Tile - 4)) return SteelDark;           // rivet shadow
            Color c = body;
            if (x == 1 || y == Tile - 2) c = Color.Lerp(c, SteelLight, 0.45f);
            else if (x == Tile - 2 || y == 1) c = Color.Lerp(c, SteelDark, 0.45f);
            float n = Hash(x, y, salt);
            c = Color.Lerp(c, SteelDark, Mathf.Clamp01((7f - y) / 7f) * 0.35f + n * 0.12f);
            // Broken diagonal scuffs catch light on the upper edge of the steel.
            if ((x + 2 * y + salt) % 13 == 0 && n > 0.6f) c = Color.Lerp(c, SteelLight, 0.42f);
            if (n > 0.965f) c = Color.Lerp(c, Rust, 0.8f);
            return c;
        }

        /// <summary>Diagonal yellow and black warning stripes.</summary>
        static Color Hazard(int x, int y) => ((x + y) / 2) % 2 == 0 ? HazardYellow : SteelDark;

        /// <summary>Dark steel floor grating, the background of wires and pipes.</summary>
        static Color Grate(int x, int y) => (x % 4 == 0 || y % 4 == 0) ? SteelDark * 0.7f : SteelDark * 1.6f;

        /// <summary>Machine, wire and pipe tiles 26 to 32: heavy, worn, industrial steel.</summary>
        static Color MachineColor(int tile, int x, int y, out float spread)
        {
            spread = 0.06f;
            switch (tile)
            {
                case 26: // generator: dark riveted casing, fire behind a grate, a hazard band above it
                    if (x >= 4 && x <= 11 && y >= 3 && y <= 8)
                    {
                        if (x == 4 || x == 11 || y == 3 || y == 8) return SteelDark;
                        if (x % 2 == 1) return new Color(0.20f, 0.20f, 0.22f); // grate bars
                        return Color.Lerp(new Color(1.00f, 0.78f, 0.25f), new Color(0.75f, 0.18f, 0.04f), (y - 4) / 3f);
                    }
                    if (y >= 10 && y <= 11 && x >= 3 && x <= 12) return Hazard(x, y);
                    return Plate(x, y, tile, Steel * 0.85f);
                case 27: // electric furnace: lighter steel, a window onto a glowing heating coil, vents, power light
                    if (x >= 3 && x <= 12 && y >= 3 && y <= 9)
                    {
                        if (x == 3 || x == 12 || y == 3 || y == 9) return SteelDark;
                        bool coil = ((y == 5 || y == 7) && x >= 5 && x <= 10) || (x == 10 && y == 6) || (x == 5 && (y == 4 || y == 8));
                        if (coil) return new Color(1.00f, 0.45f, 0.12f);
                        return (y == 4 || y == 6 || y == 8) ? new Color(0.28f, 0.10f, 0.04f) : new Color(0.08f, 0.06f, 0.06f);
                    }
                    if (y == 12 && x >= 4 && x <= 9 && x % 2 == 0) return SteelDark;           // vent slots
                    if (y == 12 && (x == 11 || x == 12)) return new Color(0.25f, 0.85f, 0.90f); // power light
                    return Plate(x, y, tile, Steel * 1.1f);
                case 28: // blast furnace: sooty black iron plates around a red-hot mouth
                    if (x >= 4 && x <= 11 && y >= 3 && y <= 8)
                    {
                        if (y == 8) return SteelDark; // lintel
                        return Color.Lerp(new Color(1.00f, 0.55f, 0.12f), new Color(0.70f, 0.10f, 0.03f), (y - 3) / 4f);
                    }
                    {
                        Color b = Plate(x, y, tile, new Color(0.20f, 0.19f, 0.20f));
                        if (y % 5 == 0) b = SteelDark;                                              // plate seams
                        if (x >= 4 && x <= 11 && y >= 9 && y <= 11) b = Color.Lerp(b, Color.black, 0.5f); // soot
                        return b;
                    }
                case 29: // solar panel: dark cells in a grey grid inside a steel frame
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) return SteelDark;
                    if (x == 1 || y == 1 || x == Tile - 2 || y == Tile - 2) return Steel;
                    if (x % 4 == 1 || y % 4 == 1) return new Color(0.45f, 0.47f, 0.50f);
                    return (x - y == 4 && x < 10) ? new Color(0.30f, 0.38f, 0.55f) : new Color(0.06f, 0.10f, 0.22f);
                // Wires are thin cables (see ChunkMesher.AddWire). Their sides read this tile with x running
                // along the cable and y across it, so the pattern repeats every 4 or 8 pixels and joins up from
                // block to block. The cut end of a cable reads a small square at the bottom of the tile.
                case 30: // bare copper wire, 4 px thick (rows 6..9): twisted strands, a little green patina
                    spread = 0.03f;
                    if (y <= 3 && x >= 6 && x <= 9) // cut end: strand ends
                        return ((x + y) % 2 == 0) ? Copper * 1.3f : Copper * 0.7f;
                    {
                        int r = Mathf.Clamp(y - 6, 0, 3);
                        int twist = (x + r) % 4;
                        Color c = twist == 0 ? Copper * 0.55f : twist == 1 ? Copper * 1.35f : Copper;
                        if (r == 0 || r == 3) c *= 0.8f;
                        if (Hash(x, r, tile) > 0.93f) c = Color.Lerp(c, new Color(0.27f, 0.48f, 0.40f), 0.7f);
                        return c;
                    }
                case 31: // insulated wire, 6 px thick (rows 5..10): black rubber wrapped round in a spiral,
                         // an orange binding ring every 8 px, darker edges so it reads round
                    spread = 0.03f;
                    {
                        var rubber = new Color(0.085f, 0.085f, 0.095f);
                        var rim = new Color(0.035f, 0.035f, 0.04f);
                        if (y <= 5 && x >= 5 && x <= 10) // cut end: copper core in the rubber
                        {
                            int dx = x - 5;
                            if (y == 5 || y == 0 || dx == 0 || dx == 5) return rim;
                            if ((dx == 2 || dx == 3) && (y == 2 || y == 3)) return (dx + y) % 2 == 0 ? Copper * 1.3f : Copper;
                            return rubber * 0.7f;
                        }
                        int r = Mathf.Clamp(y - 5, 0, 5);
                        if (r == 0 || r == 5) return rim;
                        if (x % 8 == 3) return r == 1 || r == 4 ? new Color(0.62f, 0.33f, 0.12f) : new Color(0.86f, 0.50f, 0.18f);
                        float lift = r == 2 || r == 3 ? 1.2f : 0.9f;        // a soft highlight down the middle
                        int wrap = (x + r) % 4;                             // diagonal turns of the wrapped tape:
                        float seam = wrap == 0 ? 0.35f : wrap == 1 ? 2.3f : wrap == 2 ? 1.55f : 1.1f;  // gap, lit edge, falling off
                        return rubber * lift * seam;
                    }
                default: // Iron pipe windows. The transparent chunk pass reads the pane opacity.
                    int edge = Mathf.Min(Mathf.Min(x, 15 - x), Mathf.Min(y, 15 - y));
                    if (edge == 0) return SteelDark;
                    if (edge == 1) return (x + y) % 5 == 0 ? SteelLight : Steel;
                    if (x + y == 13 && x < 8) return new Color(0.76f, 0.9f, 0.93f, 0.55f);
                    return new Color(0.34f, 0.55f, 0.62f, 0.13f);
            }
        }

        // Tier 0 / tier 1 blocks (tiles 33..43): weathered wood, steel fittings, worn machines.
        static Color GameplayColor(int tile, int x, int y, out float spread)
        {
            var plank = new Color(0.50f, 0.41f, 0.30f);     // weathered, a bit grey
            var plankDark = new Color(0.27f, 0.22f, 0.16f);
            spread = 0.10f;
            switch (tile)
            {
                case 47: // Staggered ashlar with damp joints and chipped edges.
                    int u = (x + (y / 4 % 2) * 4) % 8;
                    if (u == 0 || y % 4 == 0 || (u == 1 && Hash(x, y, tile) > 0.78f)) return new Color(0.18f, 0.21f, 0.22f);
                    return Color.Lerp(new Color(0.35f, 0.40f, 0.41f), new Color(0.49f, 0.46f, 0.39f),
                        Hash((x + (y / 4 % 2) * 4) / 8, y / 4, tile)) * (y % 4 == 3 ? 1.18f : 1f);
                case 46: // Pump intake, copper impeller and striped housing.
                    if (y == 2 || y == 13) return Hazard(x, y);
                    int dx = x - 8, dy = y - 8;
                    int radius = dx * dx + dy * dy;
                    if (radius < 4) return SteelLight;
                    if (radius < 19) return dx * dy > 0 ? Copper : SteelDark;
                    if (radius < 26) return SteelLight;
                    return Plate(x, y, tile, Steel * 0.74f);
                case 33: // planks: horizontal boards, nailed down
                    if (y % 4 == 0 || (x + (y / 4) * 5) % 16 == 0) return plankDark;
                    if ((x == 2 || x == 13) && y % 4 == 2) return SteelDark; // nail heads
                    return plank;
                case 34: // crafting table top: a steel work surface with a scribed 3 x 3 grid, wooden rim
                    spread = 0.06f;
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) return plankDark;
                    if (x % 5 == 0 || y % 5 == 0) return SteelDark * 1.3f;
                    return Color.Lerp(Color.Lerp(Steel, SteelLight, 0.3f), SteelDark, Hash(x, y, tile) * 0.2f);
                case 35: // crafting table side: planks with a steel tool rack and hanging tools
                    if (y >= 10 && y <= 11 && x >= 2 && x <= 13) return Steel;
                    if (y >= 6 && y <= 9 && (x == 4 || x == 8 || x == 11)) return SteelLight;
                    return y % 4 == 0 ? plankDark : plank;
                case 36: // crate: boards with bolted steel corner brackets and a steel band
                    if ((x <= 3 || x >= 12) && (y <= 3 || y >= 12))
                        return ((x == 2 || x == 13) && (y == 2 || y == 13)) ? SteelLight : Steel;
                    if (x <= 1 || y <= 1 || x >= 14 || y >= 14) return plankDark;
                    if (y == 7 || y == 8) return Steel * 0.8f;
                    return y % 4 == 0 ? Color.Lerp(plank, plankDark, 0.5f) : plank;
                case 37: // battery box: dark riveted case, copper terminals, charge bar, warning stripes
                    spread = 0.06f;
                    if (y >= 12 && y <= 14 && (x == 4 || x == 11)) return Copper;
                    if (y >= 5 && y <= 9 && x >= 3 && x <= 12)
                    {
                        if (y == 5 || y == 9 || x == 3 || x == 12) return SteelDark;
                        return x <= 9 ? new Color(0.25f, 0.85f, 0.30f) : new Color(0.08f, 0.20f, 0.10f);
                    }
                    if (y >= 2 && y <= 3 && x >= 2 && x <= 13) return Hazard(x, y);
                    return Plate(x, y, tile, new Color(0.22f, 0.22f, 0.24f));
                case 38: // rubber log side: pale bark with dark sap streaks (nature: unchanged)
                    spread = 0.14f;
                    return x % 5 == 0 ? new Color(0.30f, 0.27f, 0.18f) : ((x * 3 + y) % 11 == 0 ? new Color(0.85f, 0.78f, 0.40f) : new Color(0.55f, 0.50f, 0.36f));
                case 39: // flint: dark glassy grey-black
                    spread = 0.30f;
                    return (x + y) % 5 == 0 ? new Color(0.45f, 0.45f, 0.50f) : new Color(0.16f, 0.16f, 0.19f);
                case 42: // grinder: riveted steel, a dark mouth full of grinding teeth, warning stripes
                    spread = 0.06f;
                    if (y >= 6 && y <= 11 && x >= 3 && x <= 12)
                    {
                        if (y == 6 || y == 11 || x == 3 || x == 12) return SteelDark;
                        return ((x + y) % 3 == 0) ? new Color(0.75f, 0.75f, 0.78f) : new Color(0.08f, 0.08f, 0.09f);
                    }
                    if (y >= 2 && y <= 3 && x >= 2 && x <= 13) return Hazard(x, y);
                    return Plate(x, y, tile, Steel);
                case 44: // torch: a brown stick topped by a bright flame (the block glows by itself)
                    spread = 0.06f;
                    if (y >= 10) return y >= 13 ? new Color(1.00f, 0.95f, 0.60f) : new Color(1.00f, 0.62f, 0.15f);
                    return y == 9 ? new Color(0.22f, 0.12f, 0.06f) : (x % 5 == 0 ? new Color(0.30f, 0.19f, 0.10f) : new Color(0.46f, 0.31f, 0.17f));
                case 45: // lantern: dark iron frame around a warm glowing glass
                    spread = 0.05f;
                    if (x <= 1 || x >= Tile - 2 || y <= 1 || y >= Tile - 2 || (x == 7 || x == 8)) return SteelDark;
                    return Color.Lerp(new Color(1.00f, 0.85f, 0.40f), new Color(1.00f, 0.55f, 0.12f), Mathf.Abs(y - 8f) / 7f);
                case 43: // tree tap: light wood spout with a dark sap drop
                    spread = 0.10f;
                    return (x >= 6 && x <= 9 && y <= 5) ? new Color(0.85f, 0.78f, 0.40f) : new Color(0.72f, 0.56f, 0.34f);
                case 41: // glass: a grimy pane in a steel frame, with a glint
                    spread = 0.04f;
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) return SteelDark;
                    if (x == 1 || y == 1 || x == Tile - 2 || y == Tile - 2) return Steel;
                    if ((x - y == 3 || x - y == 4) && x < 10) return new Color(0.90f, 0.93f, 0.95f);
                    return Color.Lerp(new Color(0.66f, 0.74f, 0.78f), new Color(0.40f, 0.42f, 0.40f), Mathf.Clamp01((5f - y) / 5f) * 0.5f);
                default: // 40 iron pebble: rusty brown with orange specks
                    spread = 0.25f;
                    return (x * 7 + y * 3) % 6 == 0 ? new Color(0.85f, 0.45f, 0.20f) : new Color(0.45f, 0.30f, 0.24f);
            }
        }

        public static Texture2D Create()
        {
            var tex = new Texture2D(Tile * BlockInfo.TileCount, Tile, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockAtlas",
            };

            var rng = new System.Random(1234);
            var grass = new Color(0.39f, 0.55f, 0.29f);
            var dirt = new Color(0.45f, 0.345f, 0.25f);
            var stone = new Color(0.42f, 0.445f, 0.46f);
            var water = new Color(0.22f, 0.45f, 0.60f);
            var sand = new Color(0.81f, 0.745f, 0.585f);
            var clay = new Color(0.60f, 0.63f, 0.70f);
            var snow = new Color(0.94f, 0.96f, 1.00f);
            var softStone = new Color(0.56f, 0.55f, 0.525f);  // warm, concrete-like grey: the top layer
            var hardStone = new Color(0.24f, 0.24f, 0.27f);  // dark blue-grey: the bottom layer

            for (int tile = 0; tile < BlockInfo.TileCount; tile++)
            {
                for (int y = 0; y < Tile; y++)
                {
                    for (int x = 0; x < Tile; x++)
                    {
                        Color baseColor;
                        float spread = 0.24f;
                        if (tile >= 8 && tile <= 16)
                        {
                            // Ore: stone with a few colored flecks (deterministic per pixel).
                            float vein = Hash((x + y / 3) / 3, y / 2, tile);
                            bool fleck = vein > 0.77f && Hash(x, y, tile + 91) > 0.15f;
                            baseColor = fleck ? OreColors[tile - 8] * (y % 2 == 1 ? 1.18f : 0.90f) : stone;
                            spread = fleck ? 0.10f : 0.24f;
                            float ov = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                            tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * ov, baseColor.g * ov, baseColor.b * ov, 1f));
                            continue;
                        }
                        if (tile == 17)
                        {
                            // Clay kiln: fired terracotta bricks with dark mortar lines.
                            bool mortar = y % 4 == 0 || (x + (y / 4 % 2) * 4) % 8 == 0;
                            baseColor = mortar ? new Color(0.30f, 0.17f, 0.12f) : new Color(0.72f, 0.38f, 0.22f);
                            spread = 0.12f;
                            float kv = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                            tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * kv, baseColor.g * kv, baseColor.b * kv, 1f));
                            continue;
                        }
                        if (tile >= 33)
                        {
                            Color gc = GameplayColor(tile, x, y, out float gs);
                            float gv = 1f - gs / 2f + (float)rng.NextDouble() * gs;
                            tex.SetPixel(tile * Tile + x, y, new Color(gc.r * gv, gc.g * gv, gc.b * gv, 1f));
                            continue;
                        }
                        if (tile >= 26 && tile <= 32)
                        {
                            Color mc = MachineColor(tile, x, y, out float ms);
                            float mv = 1f - ms / 2f + (float)rng.NextDouble() * ms;
                            tex.SetPixel(tile * Tile + x, y, new Color(mc.r * mv, mc.g * mv, mc.b * mv, tile == 32 ? mc.a : 1f));
                            continue;
                        }
                        switch (tile)
                        {
                            case 0: baseColor = grass; break;
                            case 1: baseColor = y >= Tile - 3 - (int)(Hash(x / 2, 0, tile) * 3) ? grass : dirt; break; // green strip on top of the side
                            case 2: baseColor = dirt; break;
                            case 3: baseColor = stone; break;
                            case 4: baseColor = water; spread = 0.12f; break;
                            case 5: baseColor = sand; spread = 0.12f; break;
                            case 6: baseColor = clay; spread = 0.14f; break;
                            case 7: baseColor = snow; spread = 0.06f; break;
                            case 18: baseColor = softStone; spread = 0.22f; break;
                            case 19: baseColor = hardStone; spread = 0.30f; break;
                            // Trees: log side (bark stripes), log end (rings), three kinds of leaves.
                            case 20: baseColor = x % 4 == 0 ? new Color(0.24f, 0.15f, 0.08f) : new Color(0.38f, 0.25f, 0.14f); spread = 0.14f; break;
                            case 21:
                                {
                                    float d = Mathf.Max(Mathf.Abs(x - 7.5f), Mathf.Abs(y - 7.5f));
                                    baseColor = d > 6.5f ? new Color(0.38f, 0.25f, 0.14f)
                                        : ((int)d % 3 == 0 ? new Color(0.50f, 0.36f, 0.20f) : new Color(0.66f, 0.50f, 0.30f));
                                    spread = 0.10f;
                                    break;
                                }
                            case 22: baseColor = new Color(0.255f, 0.43f, 0.21f); spread = 0.50f; break;
                            case 23: baseColor = new Color(0.39f, 0.57f, 0.27f); spread = 0.40f; break;
                            case 24: baseColor = new Color(0.155f, 0.325f, 0.245f); spread = 0.45f; break;
                            case 25: // lava: orange with hot yellow streaks and dark crust spots
                                baseColor = ((x * 5 + y * 3) % 7 == 0) ? new Color(1.00f, 0.86f, 0.30f)
                                          : ((x + y * 7) % 13 == 0) ? new Color(0.45f, 0.12f, 0.04f)
                                          : new Color(0.98f, 0.45f, 0.10f);
                                spread = 0.18f; break;
                            default: baseColor = stone; break;
                        }
                        // Coarse chips read as strata from a distance, with finer pits at arm's length.
                        if (tile == 3 || tile == 18 || tile == 19)
                        {
                            spread = 0.12f;
                            baseColor *= 0.89f + 0.22f * Hash((x + y / 3) / 4, y / 2, tile);
                            if (Hash(x, y, tile + 42) > 0.954f) baseColor *= 0.69f;
                        }
                        if (tile == 0 || tile == 2 || tile >= 22 && tile <= 24)
                        {
                            spread *= 0.5f;
                            baseColor *= 0.91f + 0.18f * Hash(x / 2, y / 2, tile);
                        }
                        float v = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                        tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * v, baseColor.g * v, baseColor.b * v, 1f));
                    }
                }
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
