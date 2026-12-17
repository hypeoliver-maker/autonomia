using UnityEngine;

namespace Autonomia
{
    /// <summary>Builds the placeholder (deliberately plain) block texture atlas at runtime.</summary>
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

        /// <summary>Placeholder look for machine, wire and pipe tiles 26 to 32.</summary>
        static Color MachineColor(int tile, int x, int y, out float spread)
        {
            spread = 0.10f;
            bool edge = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
            switch (tile)
            {
                case 26: // generator: grey casing, orange furnace slot
                    if (x >= 4 && x <= 11 && y >= 3 && y <= 8) return new Color(0.95f, 0.50f, 0.10f);
                    return edge ? new Color(0.20f, 0.20f, 0.22f) : new Color(0.42f, 0.42f, 0.46f);
                case 27: // electric furnace: light casing, glowing blue slot
                    if (x >= 4 && x <= 11 && y >= 3 && y <= 8) return new Color(0.30f, 0.65f, 0.95f);
                    return edge ? new Color(0.30f, 0.30f, 0.34f) : new Color(0.62f, 0.64f, 0.68f);
                case 28: // blast furnace: black brick, red-hot slot
                    if (x >= 4 && x <= 11 && y >= 3 && y <= 8) return new Color(0.90f, 0.20f, 0.08f);
                    return (y % 4 == 0 || (x + (y / 4 % 2) * 4) % 8 == 0) ? new Color(0.05f, 0.05f, 0.06f) : new Color(0.16f, 0.15f, 0.17f);
                case 29: // solar panel: dark blue cells in a grid
                    return (x % 4 == 0 || y % 4 == 0) ? new Color(0.75f, 0.78f, 0.82f) : new Color(0.08f, 0.14f, 0.38f);
                case 30: // copper wire: copper strand on a dark background
                    return (x >= 6 && x <= 9) || (y >= 6 && y <= 9) ? new Color(0.85f, 0.48f, 0.25f) : new Color(0.12f, 0.08f, 0.06f);
                case 31: // insulated wire: copper core inside black rubber
                    if ((x >= 7 && x <= 8) || (y >= 7 && y <= 8)) return new Color(0.85f, 0.48f, 0.25f);
                    return ((x >= 5 && x <= 10) || (y >= 5 && y <= 10)) ? new Color(0.06f, 0.06f, 0.07f) : new Color(0.12f, 0.08f, 0.06f);
                default: // transport pipe: iron pipe with darker bands
                    return ((x >= 4 && x <= 11) || (y >= 4 && y <= 11)) ? ((x + y) % 8 == 0 ? new Color(0.35f, 0.36f, 0.40f) : new Color(0.62f, 0.64f, 0.68f)) : new Color(0.12f, 0.12f, 0.14f);
            }
        }

        // Rough placeholder looks for the tier 0 / tier 1 blocks (tiles 33..40).
        static Color GameplayColor(int tile, int x, int y, out float spread)
        {
            var plank = new Color(0.66f, 0.50f, 0.30f);
            var plankDark = new Color(0.45f, 0.32f, 0.18f);
            spread = 0.12f;
            switch (tile)
            {
                case 33: // planks: horizontal boards
                    return y % 4 == 0 || (x + (y / 4) * 5) % 16 == 0 ? plankDark : plank;
                case 34: // crafting table top: a 3 x 3 grid drawn on wood
                    return (x % 5 == 0 || y % 5 == 0) ? new Color(0.25f, 0.17f, 0.09f) : new Color(0.72f, 0.56f, 0.34f);
                case 35: // crafting table side: planks with a tool rack
                    if (y >= 10 && y <= 12 && x >= 3 && x <= 12) return new Color(0.55f, 0.55f, 0.58f);
                    return y % 4 == 0 ? plankDark : plank;
                case 36: // crate: plank box with a dark frame and a cross brace
                    if (x <= 1 || y <= 1 || x >= 14 || y >= 14 || x == y || x == 15 - y) return plankDark;
                    return plank;
                case 37: // battery box: dark case, green charge bar, copper terminals
                    if (y >= 12 && (x == 4 || x == 11)) return new Color(0.85f, 0.48f, 0.25f);
                    if (y >= 4 && y <= 8 && x >= 3 && x <= 12) return x <= 9 ? new Color(0.25f, 0.85f, 0.30f) : new Color(0.10f, 0.25f, 0.12f);
                    return new Color(0.18f, 0.18f, 0.20f);
                case 38: // rubber log side: pale bark with dark sap streaks
                    spread = 0.14f;
                    return x % 5 == 0 ? new Color(0.30f, 0.27f, 0.18f) : ((x * 3 + y) % 11 == 0 ? new Color(0.85f, 0.78f, 0.40f) : new Color(0.55f, 0.50f, 0.36f));
                case 39: // flint: dark glassy grey-black
                    spread = 0.30f;
                    return (x + y) % 5 == 0 ? new Color(0.45f, 0.45f, 0.50f) : new Color(0.16f, 0.16f, 0.19f);
                case 41: // glass: pale blue-white pane with a frame and a glint
                    spread = 0.04f;
                    if (x == 0 || y == 0 || x == 15 || y == 15) return new Color(0.70f, 0.78f, 0.82f);
                    return (x - y == 3 || x - y == 4) && x < 10 ? new Color(0.95f, 0.98f, 1f) : new Color(0.78f, 0.88f, 0.93f);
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
            var grass = new Color(0.33f, 0.62f, 0.22f);
            var dirt = new Color(0.45f, 0.30f, 0.17f);
            var stone = new Color(0.50f, 0.50f, 0.52f);
            var water = new Color(0.20f, 0.42f, 0.78f);
            var sand = new Color(0.86f, 0.80f, 0.56f);
            var clay = new Color(0.60f, 0.63f, 0.70f);
            var snow = new Color(0.94f, 0.96f, 1.00f);
            var softStone = new Color(0.62f, 0.58f, 0.50f);  // warm, sandy grey: the top layer
            var hardStone = new Color(0.27f, 0.27f, 0.31f);  // dark blue-grey: the bottom layer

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
                            bool fleck = ((x * 7 + y * 13 + tile * 5) % 11) < 3 && ((x + y * 3 + tile) % 4) != 0;
                            baseColor = fleck ? OreColors[tile - 8] : stone;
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
                            tex.SetPixel(tile * Tile + x, y, new Color(mc.r * mv, mc.g * mv, mc.b * mv, 1f));
                            continue;
                        }
                        switch (tile)
                        {
                            case 0: baseColor = grass; break;
                            case 1: baseColor = y >= Tile - 4 ? grass : dirt; break; // green strip on top of the side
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
                            case 22: baseColor = new Color(0.20f, 0.46f, 0.17f); spread = 0.50f; break;
                            case 23: baseColor = new Color(0.36f, 0.62f, 0.22f); spread = 0.40f; break;
                            case 24: baseColor = new Color(0.10f, 0.33f, 0.20f); spread = 0.45f; break;
                            case 25: // lava: orange with hot yellow streaks and dark crust spots
                                baseColor = ((x * 5 + y * 3) % 7 == 0) ? new Color(1.00f, 0.86f, 0.30f)
                                          : ((x + y * 7) % 13 == 0) ? new Color(0.45f, 0.12f, 0.04f)
                                          : new Color(0.98f, 0.45f, 0.10f);
                                spread = 0.18f; break;
                            default: baseColor = stone; break;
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
