using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The materials the 3D parts of blocks are made of (MachineShapes, ChunkMesherShapes): one atlas tile (BlockInfo.ShapeTile)
    /// with 4 x 4 small patches of metal, wood, brick and glowing things. Parts have their own colour this way without a new
    /// texture or material.
    /// </summary>
    public static class ShapeArt
    {
        public const int Own = -1;   // not a patch: the part shows the block's own picture
        public const int Steel = 0, Dark = 1, Black = 2, Bronze = 3, Gold = 4, Copper = 5, Wood = 6, WoodDark = 7,
                         Brick = 8, Red = 9, Teal = 10, Amber = 11, Hot = 12, HotYellow = 13, Coal = 14, Cream = 15;

        // The second tile: the tier 3 machines (Tier3/TitaniumShapes.cs). Pale metal, metal coloured violet by heat, and blue-white light.
        public const int Pale = 16, TitaniumDark = 17, Violet = 18, VioletDark = 19, Ice = 20;

        // And the casing of all machines (World/MachineArt.cs): the sheet, its frame and foot, farm green, pump blue, oil.
        public const int Plate = 21, Frame = 22, Foot = 23, Leaf = 24, Blue = 25, Oil = 26;

        static readonly int[] Colours =
        {
            0x9aa09c, 0x4b545b, 0x14191d, 0xb27a42, 0xd9ad42, 0xb5653a, 0xa9804f, 0x6b4a30,
            0x8d4f3a, 0xa8402f, 0x4fa99d, 0xffbe55, 0xf0662a, 0xffd86e, 0x26282c, 0xe2d8b4,
            0xb9c4da, 0x525a78, 0x7c6cd6, 0x3d3670, 0x9deeff, 0xa9afae, 0x646c71, 0x3a4147,
            0x5f8a5c, 0x3f7480, 0x7a4a1c, 0xb9c4da, 0xb9c4da, 0xb9c4da, 0xb9c4da, 0xb9c4da,
        };

        const int Patch = BlockAtlas.Size / 4;

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int sheet = 0; sheet < 2; sheet++)
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int kind = sheet * 16 + y / Patch * 4 + x / Patch, px = x % Patch, py = y % Patch, rgb = Colours[kind];
                    var c = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
                    float light = 0.95f + 0.10f * BlockAtlas.Hash(x, y, 1201);
                    switch (kind)
                    {
                        case Wood: case WoodDark: light = 0.86f + 0.24f * BlockAtlas.Hash(x, y / 3, 1202); break;          // grain
                        case Brick: light = py % 4 == 0 || (px + py / 4 * 3) % 6 == 0 ? 0.70f : 0.90f + 0.22f * BlockAtlas.Hash(px / 3, y / 4, 1203); break;
                        case Coal: light = 0.65f + 0.95f * BlockAtlas.Hash(x / 2, y / 2, 1204); break;
                        case Black: light = 0.9f + 0.2f * BlockAtlas.Hash(x, y, 1205); break;
                        case Ice: case Amber: case Hot: case HotYellow: light = 0.97f + 0.06f * BlockAtlas.Hash(x, y, 1206); break;
                        default: light = 0.90f + 0.13f * BlockAtlas.Hash(x / 4, y, 1207) + 0.05f * BlockAtlas.Hash(x, y, 1208); break;   // brushed metal
                    }
                    pixels[(y * BlockInfo.TileCount + BlockInfo.ShapeTile + sheet) * size + x] =
                        new Color(Mathf.Clamp01(c.r * light), Mathf.Clamp01(c.g * light), Mathf.Clamp01(c.b * light), 1f);
                }
        }

        /// <summary>A place in a patch, as a part of the whole tile (0..1). s and t in pixels: a pixel here is a pixel of the machine pictures.</summary>
        public static Vector2 Uv(int kind, float s, float t)
        {
            const float edge = 0.6f;
            int sheet = kind / 16;   // the second tile lies right of the first
            kind %= 16;
            return new Vector2(sheet + (kind % 4 * Patch + Mathf.Clamp(s, edge, Patch - edge)) / BlockAtlas.Size, (kind / 4 * Patch + Mathf.Clamp(t, edge, Patch - edge)) / BlockAtlas.Size);
        }
    }
}
