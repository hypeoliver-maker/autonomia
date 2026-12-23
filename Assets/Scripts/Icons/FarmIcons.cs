using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Native 32 px icons of the farming update: the hoe, the five crops and their seeds. A crop block shows the picture of its crop.
    /// Drawn without an outline: Bake (Parts.cs) puts the dark edge round it.
    /// </summary>
    public static partial class ItemIcons
    {
        sealed partial class Parts
        {
            /// <summary>Draws a farming icon into ink. False if the id is something else.</summary>
            bool Farm(ushort key)
            {
                if (key == (ushort)BlockType.CaveMushroom || key == (ushort)ItemId.CaveMushroom || key == (ushort)ItemId.RoastedMushroom)
                {
                    System.Array.Clear(ink, 0, ink.Length);
                    Mushrooms(key == (ushort)ItemId.RoastedMushroom);
                    return true;
                }
                bool crop = ItemInfo.IsBlock(key) && Crops.IsCrop((BlockType)key);
                if (!crop && key != (ushort)ItemId.Hoe && !Crops.IsProduce(key) && !Crops.IsSeed(key)) return false;
                System.Array.Clear(ink, 0, ink.Length);
                if (crop) Crop(Crops.Kind((BlockType)key));
                else if (key == (ushort)ItemId.Hoe) Hoe();
                else if (Crops.IsProduce(key)) Crop(Crops.KindOf(key));
                else Seeds(Crops.KindOf(key));
                return true;
            }

            /// <summary>A round thing lit from the upper left, in four flat tones.</summary>
            void Ball(float cx, float cy, float rx, float ry, int dark, int mid, int face, int light)
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = (x + .5f - cx) / rx, v = (y + .5f - cy) / ry;
                    if (u * u + v * v > 1f) continue;
                    float lit = u * .6f + v * .8f;
                    float gx = u + .35f, gy = v + .42f;
                    Dot(x, y, gx * gx + gy * gy < .07f ? light : lit > .5f ? dark : lit > .05f ? mid : face);
                }
            }

            /// <summary>Two cave mushrooms, a big one before a small one; roasted ones are dark with grill marks.</summary>
            void Mushrooms(bool roasted)
            {
                void One(float x, float cap, float foot, float r)
                {
                    int stem = roasted ? 0xc9a878 : 0xf1ead2, shade = roasted ? 0x9c7a4e : 0xcfc3a0;
                    Stroke(x, cap, x, foot, r * .34f, shade); Stroke(x - r * .08f, cap, x - r * .08f, foot, r * .24f, stem);
                    // the upper half of a ball
                    for (int y = 0; y < Cell; y++)
                    for (int px = 0; px < Cell; px++)
                    {
                        float u = (px + .5f - x) / r, v = (y + .5f - cap) / (r * .95f);
                        if (u * u + v * v > 1f || v > .28f) continue;
                        float lit = u * .6f + v * .8f;
                        int dark = roasted ? 0x3f2010 : 0x8a5a24, mid = roasted ? 0x5f3318 : 0xb8732c, face = roasted ? 0x7c4722 : 0xd39443, light = roasted ? 0xa9693a : 0xf6d692;
                        float gx = u + .35f, gy = v + .55f;
                        Dot(px, y, v > .12f ? dark : gx * gx + gy * gy < .05f ? light : lit > .25f ? dark : lit > -.15f ? mid : face);
                    }
                }
                One(23f, 13f, 27f, 6f);
                One(12.5f, 14f, 28f, 9.5f);
                if (roasted) { Stroke(7f, 12f, 11f, 7f, .7f, 0x2c1509); Stroke(12f, 13f, 17f, 7.5f, .7f, 0x2c1509); }
            }

            void Stroke(float ax, float ay, float bx, float by, float half, int c)
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                    if (SegDist(x + .5f, y + .5f, ax, ay, bx, by, out _) <= half) Dot(x, y, c);
            }

            void Hoe()
            {
                // a long handle from the lower left, a narrow flint blade bent down from its top
                Stroke(5f, 27f, 22f, 8f, 1.7f, 0x6f4a28);
                Stroke(4.6f, 26.4f, 21.5f, 7.5f, .8f, 0xa97a45);
                Stroke(8.5f, 23.2f, 10.5f, 21f, 1.9f, 0x4a2f1c);
                Face(0x474b55, 26,4, 27,9, 23,10, 14,9, 10,13, 9,18, 3,17, 4,10, 10,4, 18,3);
                Face(0x767c88, 26,4, 26,6, 17,6, 11,8, 7,13, 6,17, 3,17, 4,10, 10,4, 18,3);
                Face(0xb9bdc2, 18,3, 18,4, 11,6, 6,11, 5,15, 3,16, 4,10, 10,4);
                Box(3,16,7,2,0xe3e2d8);
                Stroke(20f, 5f, 24.5f, 9.5f, 1.2f, 0xb59a63);
                Stroke(20f, 9.5f, 24f, 5f, .8f, 0xd9c08a);
            }

            void Crop(CropKind kind)
            {
                switch (kind)
                {
                    case CropKind.Beetroot:
                        Face(0x24592a, 4,3, 9,2, 14,10, 13,13, 9,11, 5,8);
                        Face(0x35793a, 5,4, 9,3, 13,10, 10,10, 6,8);
                        Face(0x24592a, 16,1, 21,2, 22,7, 18,13, 15,12, 14,6);
                        Face(0x53994b, 16,2, 20,3, 20,7, 17,11, 15,6);
                        Face(0x24592a, 24,4, 29,5, 28,10, 22,14, 18,14);
                        Face(0x35793a, 24,5, 28,6, 26,9, 21,13);
                        Stroke(7f, 5f, 14.5f, 14f, .7f, 0xd4527c); Stroke(18.5f, 4f, 16.5f, 14f, .7f, 0xd4527c); Stroke(26.5f, 7f, 18.5f, 14f, .7f, 0xd4527c);
                        Stroke(16f, 25f, 18.5f, 30f, .9f, 0x7a1c40);
                        Ball(16f, 20f, 8.6f, 7.6f, 0x5e1230, 0x7f1b41, 0xa62a58, 0xe58aa8);
                        Box(12,23,6,1,0x5e1230); Box(17,26,3,1,0x4a1026);
                        break;
                    case CropKind.Kale:
                        // one big frilly leaf
                        Stroke(16f, 18f, 16f, 29.5f, 1.6f, 0x8fb98a); Stroke(15.4f, 20f, 15.4f, 29f, .6f, 0xcfe5b4);
                        for (int i = 0; i < 15; i++)
                        {
                            float a = i / 15f * Mathf.PI * 2f;
                            Ball(16f + Mathf.Sin(a) * (8.4f + (i & 1)), 13f - Mathf.Cos(a) * (8.6f - (i & 1)), 3.2f, 3.2f, 0x1e4f42, 0x2f6d56, i % 3 == 0 ? 0x5f9c74 : 0x3f8064, 0x8cc494);
                        }
                        Face(0x2f6d56, 16,4, 23,8, 24,15, 20,21, 12,21, 8,15, 9,8);
                        Face(0x3f8064, 16,4, 10,8, 9,15, 13,20, 16,19);
                        Stroke(16f, 5f, 16f, 22f, .8f, 0xcfe5b4);
                        for (int i = 0; i < 3; i++) { Stroke(16f, 19f - i * 4.5f, 22f - i, 14f - i * 4f, .55f, 0xa9cfa0); Stroke(16f, 19f - i * 4.5f, 10f + i, 14f - i * 4f, .55f, 0xa9cfa0); }
                        break;
                    case CropKind.Onion:
                        Stroke(15f, 12f, 13f, 3f, 1.3f, 0x4d9148); Stroke(17f, 12f, 20f, 2.5f, 1.3f, 0x35703c); Stroke(16f, 12f, 16.4f, 2f, 1f, 0x7fb863);
                        Face(0xc98a3c, 14,9, 18,9, 22,15, 10,15);
                        Ball(16f, 20f, 9.4f, 7.8f, 0x9a5b20, 0xc07f34, 0xe0a550, 0xfbe3ae);
                        Stroke(16f, 11f, 16f, 27f, .5f, 0xb8732c);
                        Stroke(14f, 11f, 10.5f, 19f, .5f, 0xb8732c); Stroke(10.5f, 19f, 13f, 26f, .5f, 0xb8732c);
                        Stroke(18f, 11f, 21.5f, 19f, .5f, 0x9a5b20); Stroke(21.5f, 19f, 19f, 26f, .5f, 0x9a5b20);
                        Box(14,28,1,2,0xe9d9ae); Box(16,28,1,3,0xe9d9ae); Box(18,28,1,2,0xe9d9ae);
                        break;
                    case CropKind.Beans:
                        // two pods, the front one open
                        Face(0x4f7f24, 20,3, 25,6, 27,14, 24,23, 19,28, 18,24, 21,15, 19,7);
                        Face(0x7fb23e, 20,4, 24,7, 25,14, 22,22, 20,25, 22,15);
                        Face(0x5e8f35, 9,3, 14,8, 16,16, 13,25, 6,29, 5,25, 9,16, 7,7);
                        Face(0xb7dc70, 9,5, 13,9, 14,16, 11,24, 7,27, 10,16);
                        Ball(11.3f, 10.5f, 2.1f, 2.4f, 0x8a4f35, 0xa8644a, 0xc98468, 0xf3cdb4);
                        Ball(12f, 16.5f, 2.2f, 2.5f, 0x8a4f35, 0xa8644a, 0xc98468, 0xf3cdb4);
                        Ball(10.2f, 22.3f, 2.1f, 2.4f, 0x8a4f35, 0xa8644a, 0xc98468, 0xf3cdb4);
                        Stroke(9f, 4f, 12f, 1.8f, .8f, 0x3d6b22); Stroke(20f, 4f, 17.5f, 2f, .8f, 0x3d6b22);
                        break;
                    default:   // wheat: a tied sheaf of three ears
                        Stroke(16f, 30f, 8f, 13f, .8f, 0xb88a34); Stroke(16f, 30f, 16f, 11f, .8f, 0xd9b257); Stroke(16f, 30f, 24f, 13f, .8f, 0xb88a34);
                        Stroke(14f, 30f, 12f, 17f, .7f, 0xd9b257); Stroke(18f, 30f, 20f, 17f, .7f, 0xd9b257);
                        Ear(9.5f, 16f, 5f, 4.5f); Ear(22.5f, 16f, 27f, 4.5f); Ear(16f, 14f, 16f, 2f);
                        Box(12,22,8,2,0x9c4b2a); Box(12,22,8,1,0xc56a3c);
                        break;
                }
            }

            void Ear(float ax, float ay, float bx, float by)
            {
                float dx = bx - ax, dy = by - ay, len = Mathf.Sqrt(dx * dx + dy * dy);
                dx /= len; dy /= len;
                for (int i = 0; i < 4; i++)
                {
                    float t = i / 4f * len + 1f, x = ax + dx * t, y = ay + dy * t;
                    Stroke(x, y, x - dy * 2.2f + dx * 2f, y + dx * 2.2f + dy * 2f, 1f, 0xe7b94c);
                    Stroke(x, y, x + dy * 2.2f + dx * 2f, y - dx * 2.2f + dy * 2f, 1f, 0xc58f2d);
                }
                Stroke(ax, ay, bx, by, .7f, 0xf7dc85);
            }

            // A little heap of seeds, each crop its own shape and colour.
            void Seeds(CropKind kind)
            {
                int dark, mid, face, light; float rx, ry;
                switch (kind)
                {
                    case CropKind.Beetroot: dark = 0x6b4a33; mid = 0x8b6547; face = 0xae8560; light = 0xdcb78d; rx = 2.9f; ry = 2.7f; break;   // knobbly brown
                    case CropKind.Kale: dark = 0x3a2a2c; mid = 0x54393a; face = 0x74504c; light = 0xb08d80; rx = 2.2f; ry = 2.2f; break;       // small dark balls
                    case CropKind.Onion: dark = 0x17181e; mid = 0x272a33; face = 0x3d424e; light = 0x9aa2b0; rx = 2.1f; ry = 3f; break;         // black slivers
                    case CropKind.Beans: dark = 0x8a4f35; mid = 0xa8644a; face = 0xc98468; light = 0xf7d6bf; rx = 4f; ry = 3f; break;            // big speckled beans
                    default: dark = 0xa5762b; mid = 0xc7963c; face = 0xe5bb5e; light = 0xfbe9b0; rx = 2f; ry = 3.3f; break;                       // golden grains
                }
                float[] at = { 16f,10f, 11f,14f, 21f,14.5f, 16f,16.5f, 7f,19f, 12f,20.5f, 20.5f,20f, 25.5f,19.5f, 16f,24f, 9f,25f, 23f,25f };
                for (int i = 0; i < at.Length; i += 2)
                {
                    bool turned = (i / 2 * 5 + (int)kind) % 3 == 0;
                    Ball(at[i], at[i + 1], (turned ? ry : rx) + .9f, (turned ? rx : ry) + .9f, Edge, Edge, Edge, Edge);
                    Ball(at[i], at[i + 1], turned ? ry : rx, turned ? rx : ry, dark, mid, face, light);
                    if (kind == CropKind.Beans) Dot((int)at[i], (int)at[i + 1] + 1, 0xf7ead0);
                    if (kind == CropKind.Beetroot) Dot((int)at[i] + 1, (int)at[i + 1] - 1, dark);
                }
            }
        }
    }
}
