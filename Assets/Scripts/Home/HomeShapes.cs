using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The form of every home piece, in sixteenths of a block. A piece is drawn as if you look at it along +z: z = 0 is the side
    /// towards you, z = 16 the wall behind it, x runs to the right. HomeMesh turns it.
    /// </summary>
    public static class HomeShapes
    {
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Roll(float a) => Quaternion.Euler(0, 0, a);
        static int Iron => HomeArt.Sheet(HomeTile.Iron);
        static int Brass => HomeArt.Sheet(HomeTile.Brass);

        /// <summary>Pieces with moving parts: their parts are separate models (Home/HomeLive.cs).</summary>
        public static bool IsLive(HomeDef d) => d != null && (d.Shape == HomeShape.Fish || d.Shape == HomeShape.GoblinHead || d.Shape == HomeShape.Duck || d.Shape == HomeShape.Clock ||
            d.Shape == HomeShape.Weathervane || d.Shape == HomeShape.Skep || d.Shape == HomeShape.Hearth || d.Shape == HomeShape.Chimney);

        /// <summary>The point each moving part turns about, or null where there is no such part.</summary>
        public static Vector3? Pivot(HomeDef d, int part)
        {
            switch (d.Shape)
            {
                case HomeShape.Fish: return part == 1 ? P(8, 8, 13) : part == 2 ? P(12.2f, 8, 13) : (Vector3?)null;       // front half, tail
                case HomeShape.GoblinHead: return part == 1 ? P(8, 5.5f, 13) : part == 2 ? P(8, 5.4f, 11) : (Vector3?)null;  // head, jaw
                case HomeShape.Duck: return part == 1 ? P(8, 0, 8) : (Vector3?)null;
                case HomeShape.Clock: return part == 1 ? P(8, 9, 12.4f) : part == 2 ? P(8, 9, 12.2f) : part == 3 ? P(8, 3.4f, 13.4f) : (Vector3?)null;   // hours, minutes, pendulum
                case HomeShape.Weathervane: return part == 1 ? P(8, 12, 8) : (Vector3?)null;
                case HomeShape.Skep: return part >= 1 && part <= 3 ? P(8, 9, 8) : (Vector3?)null;
                default: return null;
            }
        }

        /// <summary>Everything at once: for icons, dropped items and the thing in your hand.</summary>
        public static void DrawAll(HomeMesh m, HomeDef d, int flag)
        {
            Draw(m, d, flag);
            for (int part = 1; Pivot(d, part) != null; part++) DrawPart(m, d, part);
        }

        // ---- the standing pieces ------------------------------------------------------------------------------------------

        public static void Draw(HomeMesh m, HomeDef d, int flag)
        {
            int t = d.Tile, t2 = d.Tile2;
            switch (d.Shape)
            {
                case HomeShape.Cube: Cube(m, t); break;
                case HomeShape.Item: for (int i = 0; i < 3; i++) m.Bar(t, 2 + i * 0.4f, i * 2.4f, 3 + i * 0.3f, 14 - i * 0.3f, i * 2.4f + 2.2f, 13 - i * 0.4f); break;
                case HomeShape.Beam: Beam(m, t, t2, flag); break;
                case HomeShape.Post: Post(m, t, t2, flag); break;
                case HomeShape.Timber: Timber(m, d, flag); break;
                case HomeShape.Stairs: Stairs(m, t, flag); break;
                case HomeShape.Slab:
                    if (flag == 2) Cube(m, t);
                    else if (flag == 1) m.Box(t, 0, 8, 0, 16, 16, 16, Hidden(m) & ~2);
                    else m.Box(t, 0, 0, 0, 16, 8, 16, Hidden(m) & ~1);
                    break;
                case HomeShape.Brace: m.Rod(t, P(8, 1.2f, 17.2f), P(8, 17.2f, 1.2f), 3.4f, 0, t2); m.Bar(t, 6, 0, 14.4f, 10, 6, 16); m.Bar(t, 6, 14.4f, 0, 10, 16, 6); break;
                case HomeShape.Door: Door(m, d, flag); break;
                case HomeShape.Fence: Fence(m, d); break;
                case HomeShape.Gate: Gate(m, d, flag); break;
                case HomeShape.Window: Window(m, d); break;
                case HomeShape.Shutter: Shutter(m, d, flag); break;
                case HomeShape.Ladder:
                    m.Bar(t, 1.5f, 0, 13.6f, 3.7f, 16, 15.8f); m.Bar(t, 12.3f, 0, 13.6f, 14.5f, 16, 15.8f);
                    for (int i = 0; i < 4; i++) m.Bar(t, 0.8f, 1.3f + i * 4, 13f, 15.2f, 2.9f + i * 4, 14.6f);
                    break;
                case HomeShape.Table: Table(m, d); break;
                case HomeShape.Chair:
                    m.Bar(t, 2.5f, 7, 2.5f, 13.5f, 8.6f, 13.5f);
                    foreach (float x in new[] { 2.7f, 11.5f }) { m.Bar(t2, x, 0, 2.7f, x + 1.8f, 7, 4.5f); m.Bar(t2, x, 0, 11.7f, x + 1.8f, 19, 13.5f); m.Bar(t2, x + 0.4f, 2.6f, 4.5f, x + 1.4f, 3.8f, 11.7f); }
                    m.Bar(t, 4.5f, 16, 12.1f, 11.5f, 18.6f, 13.1f); m.Bar(t, 4.5f, 11.4f, 12.1f, 11.5f, 13.6f, 13.1f);
                    m.Bar(HomeArt.Sheet(HomeTile.ClothRed), 3.4f, 8.6f, 3.2f, 12.6f, 9.5f, 11.4f);
                    break;
                case HomeShape.Shelf: Shelf(m, d, flag); break;
                case HomeShape.Cabinet: Cabinet(m, d); break;
                case HomeShape.Bookshelf: Bookshelf(m, d); break;
                case HomeShape.Screen: Screen(m, d); break;
                case HomeShape.Wall: Wall(m, t); break;
                case HomeShape.Arch: Arch(m, t); break;
                case HomeShape.Pillar: Pillar(m, d); break;
                case HomeShape.Rough: GoblinShapes.Rough(m, d, HiddenFlat(m)); break;
                case HomeShape.Tuft: GoblinShapes.Tuft(m, d); break;
                case HomeShape.CrookedPost: GoblinShapes.Post(m); break;
                case HomeShape.Bones: GoblinShapes.Bones(m, flag); break;
                case HomeShape.Junk: GoblinShapes.Junk(m, flag); break;
                case HomeShape.SkullPole: GoblinShapes.SkullPole(m, flag); break;
                case HomeShape.Roof:
                    if (d.Kind == 2 && (flag & 2) != 0) { RoofHeights(m, out float r00, out _, out float r01, out float r11); GoblinShapes.Steep(m, d, (flag & 1) != 0, r00 == 0 && r01 == 0, r00 == 0 && r11 == 0); }
                    else Roof(m, d);
                    break;
                case HomeShape.Ridge: Ridge(m, d); break;
                case HomeShape.Bed: Bed(m, d, flag); break;
                case HomeShape.Armchair: Armchair(m, d); break;
                case HomeShape.Curtain: Curtain(m, d, flag); break;
                case HomeShape.Rug: m.Box(t2, 0.5f, 0, 0.5f, 15.5f, 0.7f, 15.5f, 3); m.Lying(t, 0.5f, 0.5f, 15.5f, 15.5f, 0.7f); break;
                case HomeShape.BearRug: BearRug(m, t); break;
                case HomeShape.Mat: m.Bar(HomeArt.Sheet(HomeTile.Straw), 1, 0, 2.8f, 15, 0.75f, 13.2f, 3); m.Quad(t + (flag & 3), P(1, 0.78f, 2.8f), P(1, 0.78f, 13.2f), P(15, 0.78f, 13.2f), P(15, 0.78f, 2.8f), new Vector2(0, 0.19f), new Vector2(0, 0.81f), new Vector2(1, 0.81f), new Vector2(1, 0.19f), Vector3.up); break;
                case HomeShape.Painting:
                    m.Bar(t, 0.6f, 0.6f, 14.6f, 15.4f, 2.4f, 16); m.Bar(t, 0.6f, 13.6f, 14.6f, 15.4f, 15.4f, 16); m.Bar(t, 0.6f, 2.4f, 14.6f, 2.4f, 13.6f, 16); m.Bar(t, 13.6f, 2.4f, 14.6f, 15.4f, 13.6f, 16);
                    m.Bar(t2, 2.2f, 2.2f, 14.9f, 13.8f, 13.8f, 15.9f, 32);
                    m.Picture(HomeArt.Quarter((flag & 7) < 4 ? HomeTile.ArtA : HomeTile.ArtB, flag & 3), 2.7f, 2.7f, 13.3f, 13.3f, 14.85f);
                    break;
                case HomeShape.Chandelier: Chandelier(m, flag != 1); break;
                case HomeShape.Candles: Candle(m, 5.2f, 0, 6.5f, 7, 2.4f, flag != 1); Candle(m, 10.2f, 0, 5.4f, 4.4f, 2.2f, flag != 1); Candle(m, 9.4f, 0, 10.4f, 9, 2.6f, flag != 1); m.Bar(Brass, 3, 0, 3, 13, 0.6f, 13); break;
                case HomeShape.WallLantern: Lantern(m, flag); break;
                case HomeShape.Pot: Pot(m, d, flag); break;
                case HomeShape.Planter: Planter(m, d, flag); break;
                case HomeShape.Barrel:
                    foreach (float y in new[] { 0f, 13f }) { m.Bar(t, 3, y, 3, 13, y + 3, 13); m.Bar(t, 2.2f, y, 4.6f, 13.8f, y + 3, 11.4f); m.Bar(t, 4.6f, y, 2.2f, 11.4f, y + 3, 13.8f); }
                    m.Bar(t, 2.2f, 3, 2.2f, 13.8f, 13, 13.8f, 3); m.Bar(t, 1.2f, 3, 4.2f, 14.8f, 13, 11.8f, 0); m.Bar(t, 4.2f, 3, 1.2f, 11.8f, 13, 14.8f, 0);
                    foreach (float y in new[] { 3.2f, 11.4f }) { m.Bar(t2, 2, y, 2, 14, y + 1.3f, 14); m.Bar(t2, 1, y, 4, 15, y + 1.3f, 12); m.Bar(t2, 4, y, 1, 12, y + 1.3f, 15); }
                    m.Dab(57, 7, 7, 0.6f, 9, 9, 1.4f);
                    break;
                case HomeShape.Hearth: Hearth(m, d, flag); break;
                case HomeShape.Chimney: Chimney(m, d); break;
                case HomeShape.ZipAnchor: ZipGantry(m, t, t2); break;
                case HomeShape.GlassTank: GlassTank(m, t, t2); break;
                case HomeShape.Ivy: Ivy(m, t); break;
                case HomeShape.Skep:
                    m.Bar(t2, 1.5f, 3, 1.5f, 14.5f, 4.4f, 14.5f); foreach (float x in new[] { 2.2f, 12f }) foreach (float z in new[] { 2.2f, 12f }) m.Bar(t2, x, 0, z, x + 1.8f, 3, z + 1.8f);
                    for (int i = 0; i < 5; i++) { float r = new[] { 5.4f, 5.6f, 5.0f, 3.9f, 2.2f }[i], y = 4.4f + i * 2.1f; m.Bar(t, 8 - r, y, 8 - r * 0.72f, 8 + r, y + 2.1f, 8 + r * 0.72f); m.Bar(t, 8 - r * 0.72f, y, 8 - r, 8 + r * 0.72f, y + 2.1f, 8 + r); }
                    m.Dab(21, 6.8f, 4.5f, 2.3f, 9.2f, 6.6f, 2.8f);
                    break;
                case HomeShape.Weathervane:
                    m.Bar(t, 7.4f, 0, 7.4f, 8.6f, 12, 8.6f); m.Bar(t, 5.5f, 0, 5.5f, 10.5f, 1, 10.5f);
                    m.Bar(t, 2.5f, 7.6f, 7.7f, 13.5f, 8.2f, 8.3f); m.Bar(t, 7.7f, 7.6f, 2.5f, 8.3f, 8.2f, 13.5f);
                    m.Bar(t2, 1.6f, 7.2f, 7.4f, 2.8f, 8.6f, 8.6f); m.Bar(t2, 13.2f, 7.2f, 7.4f, 14.4f, 8.6f, 8.6f); m.Bar(t2, 7.4f, 7.2f, 1.6f, 8.6f, 8.6f, 2.8f); m.Bar(t2, 7.4f, 7.2f, 13.2f, 8.6f, 8.6f, 14.4f);
                    break;
                case HomeShape.Fish: Plaque(m, t, 1, 4, 15, 12); m.Bar(Brass, 5.5f, 4.6f, 14, 10.5f, 5.8f, 14.6f); break;
                case HomeShape.GoblinHead: Plaque(m, t, 3, 1.5f, 13, 14.5f); m.Bar(Brass, 5.8f, 2, 14, 10.2f, 3, 14.6f); break;
                case HomeShape.GoblinStatue: Statue(m, flag); break;
                case HomeShape.Dartboard: Dartboard(m, t, flag); break;
                case HomeShape.Clock:
                    m.Bar(HomeArt.Sheet(HomeTile.DarkBeam), 3, 4, 13, 13, 14, 16); m.Bar(HomeArt.Sheet(HomeTile.DarkBeam), 4.4f, 14, 13.4f, 11.6f, 15.2f, 16); m.Bar(HomeArt.Sheet(HomeTile.DarkBeam), 6, 15.2f, 13.6f, 10, 16, 16);
                    m.Picture(t, 3.8f, 4.8f, 12.2f, 13.2f, 12.9f);
                    break;
            }
        }

        /// <summary>One moving part, in the same place as if it stood still.</summary>
        public static void DrawPart(HomeMesh m, HomeDef d, int part)
        {
            switch (d.Shape)
            {
                case HomeShape.Fish:
                    if (part == 1)
                    {
                        // a fat trout, head to the left
                        m.Dab(31, 3.4f, 6.4f, 12.3f, 11, 9.9f, 13.9f); m.Dab(30, 3.8f, 9.9f, 12.5f, 10.2f, 10.8f, 13.7f); m.Dab(20, 3.8f, 5.6f, 12.5f, 10, 6.4f, 13.7f);
                        m.Dab(31, 2.2f, 6.9f, 12.5f, 3.4f, 9.3f, 13.7f); m.Dab(26, 1.7f, 7.0f, 12.7f, 2.3f, 7.8f, 13.5f); m.Dab(26, 1.7f, 8.2f, 12.7f, 2.4f, 8.8f, 13.5f);
                        m.Dab(54, 3.2f, 8.5f, 12f, 4.6f, 9.8f, 12.5f); m.Dab(21, 3.6f, 8.8f, 11.8f, 4.3f, 9.5f, 12.1f);
                        m.Dab(30, 5.6f, 10.8f, 12.9f, 8.8f, 12, 13.3f); m.Dab(30, 6, 4.4f, 12.9f, 7.6f, 5.6f, 13.3f); m.Dab(51, 5.4f, 7.2f, 12, 6.8f, 8.2f, 12.4f);
                        for (int i = 0; i < 4; i++) m.Dab(30, 5.8f + i * 1.35f, 8.8f - i % 2 * 0.7f, 12.15f, 6.4f + i * 1.35f, 9.4f - i % 2 * 0.7f, 12.4f);
                    }
                    else { m.Dab(31, 11, 7, 12.5f, 12.9f, 9.3f, 13.7f); m.Dab(30, 12.6f, 8.6f, 12.8f, 14.8f, 11, 13.4f); m.Dab(30, 12.6f, 5.4f, 12.8f, 14.8f, 7.8f, 13.4f); m.Dab(30, 12.4f, 7.4f, 12.8f, 13.6f, 9, 13.4f); }
                    break;
                case HomeShape.GoblinHead:
                    if (part == 1)
                    {
                        m.Dab(22, 4.6f, 5.6f, 9.6f, 11.4f, 12, 14.2f); m.Dab(23, 5.2f, 12, 10.2f, 10.8f, 12.8f, 14);
                        m.Dab(22, P(2.6f, 9.4f, 12.6f), P(5, 2.4f, 1), Quaternion.Euler(0, 18, -14)); m.Dab(22, P(13.4f, 9.4f, 12.6f), P(5, 2.4f, 1), Quaternion.Euler(0, -18, 14));
                        m.Dab(26, P(3.2f, 9.3f, 12), P(2.8f, 1.1f, 0.6f), Quaternion.Euler(0, 18, -14)); m.Dab(26, P(12.8f, 9.3f, 12), P(2.8f, 1.1f, 0.6f), Quaternion.Euler(0, -18, 14));
                        m.Dab(25, 5.4f, 9, 9.2f, 7.2f, 10.5f, 9.7f); m.Dab(25, 8.8f, 9, 9.2f, 10.6f, 10.5f, 9.7f); m.Dab(21, 6.2f, 9.2f, 8.95f, 6.9f, 10.2f, 9.3f); m.Dab(21, 9.1f, 9.2f, 8.95f, 9.8f, 10.2f, 9.3f);
                        m.Dab(24, 5.2f, 10.5f, 9, 7.4f, 11.1f, 9.8f); m.Dab(24, 8.6f, 10.5f, 9, 10.8f, 11.1f, 9.8f);
                        m.Dab(23, 7.1f, 7.2f, 7.4f, 8.9f, 9, 9.8f); m.Dab(24, 5.6f, 6.4f, 9.35f, 10.4f, 6.9f, 9.7f); m.Dab(3, 6, 5.6f, 9.2f, 6.7f, 6.6f, 9.7f); m.Dab(3, 9.3f, 5.6f, 9.2f, 10, 6.6f, 9.7f);
                    }
                    else { m.Dab(22, 5.4f, 3.7f, 9.8f, 10.6f, 5.5f, 13.4f); m.Dab(7, 5.9f, 5.3f, 9.9f, 10.1f, 5.7f, 12); m.Dab(3, 7.2f, 5.4f, 9.6f, 7.9f, 6.2f, 10.1f); }
                    break;
                case HomeShape.Duck:
                    m.Dab(12, 4.8f, 0.4f, 5, 11.2f, 4.2f, 12.4f); m.Dab(12, 5.4f, 4.2f, 5.8f, 10.6f, 5, 11.8f); m.Dab(12, 6.2f, 3.6f, 11.8f, 9.8f, 6, 13.8f);
                    m.Dab(12, 5.6f, 4.4f, 3.4f, 10.4f, 8.9f, 7.8f); m.Dab(5, 6.2f, 8.9f, 4, 9.8f, 9.5f, 7.2f);
                    m.Dab(13, 6.6f, 5.4f, 1.6f, 9.4f, 6.5f, 3.6f); m.Dab(39, 6.8f, 5.1f, 2, 9.2f, 5.4f, 3.6f);
                    foreach (float x in new[] { 5.3f, 10.2f }) { m.Dab(54, x, 6.9f, 4.4f, x + 0.5f, 8.3f, 5.8f); m.Dab(21, x - 0.05f, 7.2f, 4.6f, x + 0.55f, 8, 5.4f); }
                    m.Dab(34, 4.3f, 1.6f, 6.6f, 4.9f, 3.6f, 11); m.Dab(34, 11.1f, 1.6f, 6.6f, 11.7f, 3.6f, 11);
                    break;
                case HomeShape.Clock:
                    if (part == 1) m.Dab(21, 7.6f, 9, 12.3f, 8.4f, 11.4f, 12.55f);
                    else if (part == 2) m.Dab(21, 7.75f, 9, 12.1f, 8.25f, 12.4f, 12.35f);
                    else { m.Bar(Brass, 7.7f, 0.8f, 13.9f, 8.3f, 4, 14.3f); m.Bar(Brass, 7, 0.2f, 13.6f, 9, 1.8f, 14.5f); }
                    break;
                case HomeShape.Weathervane:   // an arrow with a cockerel on it, pointing along +z
                    m.Bar(Brass, 7.6f, 12, 1.5f, 8.4f, 12.8f, 14.5f); m.Bar(Brass, P(7.6f, 11.2f, 13), P(8.4f, 13.6f, 15.4f), Quaternion.Euler(45, 0, 0)); m.Bar(Brass, 7.6f, 11, 0.8f, 8.4f, 13.8f, 2.8f);
                    m.Bar(Brass, 7.5f, 13.6f, 5.6f, 8.5f, 16.8f, 10); m.Bar(Brass, 7.5f, 16, 8.8f, 8.5f, 19.4f, 10.8f); m.Dab(6, 7.6f, 19.2f, 8.8f, 8.4f, 20.2f, 10.6f); m.Bar(Brass, 7.6f, 17.6f, 10.8f, 8.4f, 18.3f, 12);
                    m.Bar(Brass, P(7.5f, 15.4f, 3.4f), P(8.5f, 19, 6.2f), Quaternion.Euler(-24, 0, 0)); m.Bar(Brass, 7.7f, 12.6f, 7.4f, 8.3f, 13.8f, 8.2f);
                    break;
                case HomeShape.Skep:   // a bee out on its round
                    float a = part * 2.1f, bx = 8 + Mathf.Cos(a) * 6.4f, bz = 8 + Mathf.Sin(a) * 6.4f, by = 8 + part * 1.6f;
                    m.Dab(12, bx - 0.5f, by, bz - 0.7f, bx + 0.5f, by + 0.8f, bz + 0.7f); m.Dab(21, bx - 0.55f, by - 0.03f, bz - 0.2f, bx + 0.55f, by + 0.85f, bz + 0.2f); m.Dab(55, bx - 1, by + 0.8f, bz - 0.3f, bx + 1, by + 0.95f, bz + 0.3f);
                    break;
            }
        }

        // Which faces of a full-width block are covered by the blocks around it.
        static int Hidden(HomeMesh m) => (m.Opaque(0, 1, 0) ? 1 : 0) | (m.Opaque(0, -1, 0) ? 2 : 0) | (m.Opaque(1, 0, 0) ? 4 : 0) | (m.Opaque(-1, 0, 0) ? 8 : 0) | (m.Opaque(0, 0, 1) ? 16 : 0) | (m.Opaque(0, 0, -1) ? 32 : 0);

        static int HiddenFlat(HomeMesh m) { m.Rot = 0; return Hidden(m); }

        static void Cube(HomeMesh m, int tile) { m.Rot = 0; m.Box(tile, 0, 0, 0, 16, 16, 16, Hidden(m)); }

        // ---- walls and timber ---------------------------------------------------------------------------------------------

        // axis: 0 standing, 1 along x, 2 along z
        static void Beam(HomeMesh m, int side, int end, int axis)
        {
            m.Rot = 0;
            int hide = Hidden(m), ends = axis == 0 ? 3 : axis == 1 ? 12 : 48;
            float b = 1.1f;   // rounded edges: a beam is not a crate
            for (int f = 0; f < 6; f++)
            {
                if ((hide & (1 << f)) != 0) continue;
                bool cap = (ends & (1 << f)) != 0;
                m.Bar(cap ? end : side, P(0, 0, 0), P(16, 16, 16) + (axis == 0 ? P(0, 0.02f, 0) : axis == 1 ? P(0.02f, 0, 0) : P(0, 0, 0.02f)), Quaternion.identity, 63 & ~(1 << f), -1, m.X * 3 + m.Z + (axis == 0 ? 0 : m.Y));
            }
            _ = b;
        }

        static void Post(HomeMesh m, int side, int end, int axis)
        {
            m.Rot = 0;
            if (axis == 0) m.Bar(side, 5, 0, 5, 11, 16, 11, (m.Opaque(0, 1, 0) ? 1 : 0) | (m.Opaque(0, -1, 0) ? 2 : 0), end);
            else if (axis == 1) m.Bar(side, 0, 5, 5, 16, 11, 11, 0, end);
            else m.Bar(side, 5, 5, 0, 11, 11, 16, 0, end);
        }

        public const int Patterns = 9;
        public static readonly string[] PatternNames = { "plain", "cross", "slope up", "slope down", "upright", "rail", "framed", "framed cross", "small frame with a rail" };

        // Plaster with timber standing out of it. The frame goes round the whole wall: only where the timber wall ends is there a border.
        static void Timber(HomeMesh m, HomeDef d, int pattern)
        {
            m.Rot = 0;
            int hide = Hidden(m), wood = d.Tile2;
            m.Box(d.Tile, 0, 0, 0, 16, 16, 16, hide);
            const float o = 0.85f, w = 3.2f;
            for (int f = 2; f < 6; f++)
            {
                if ((hide & (1 << f)) != 0) continue;
                // the face as you look at it from outside: u to the right, v up, out towards you
                Vector3 L(float u, float v, float q) => f == 2 ? P(16 + q, v, u) : f == 3 ? P(-q, v, 16 - u) : f == 4 ? P(16 - u, v, 16 + q) : P(u, v, -q);
                Vector3Int right = f == 2 ? new Vector3Int(0, 0, 1) : f == 3 ? new Vector3Int(0, 0, -1) : f == 4 ? new Vector3Int(-1, 0, 0) : new Vector3Int(1, 0, 0);
                bool Goes(int du, int dv) { var n = m.Near(right.x * du, dv, right.z * du, out _); return n != null && n.Shape == HomeShape.Timber; }
                void Strip(float u0, float v0, float u1, float v1, float q = o)
                {
                    Vector3 a = L(u0, v0, 0), b = L(u1, v1, q);
                    m.Bar(wood, Vector3.Min(a, b), Vector3.Max(a, b), Quaternion.identity, 1 << (f ^ 1), -1, f * 5 + (int)(u0 + v0 * 2));
                }
                bool all = pattern >= 6;
                bool left = all || !Goes(-1, 0), rightB = all || !Goes(1, 0), top = all || !Goes(0, 1), low = all || !Goes(0, -1);
                float uL = left ? w : 0, uR = rightB ? 16 - w : 16, vB = low ? w : 0, vT = top ? 16 - w : 16;
                // corner posts reach round the corner so the two sides meet
                float eL = left && !m.Opaque(-right.x, 0, -right.z) ? -o : 0, eR = rightB && !m.Opaque(right.x, 0, right.z) ? 16 + o : 16;
                if (left) Strip(eL, 0, w, 16);
                if (rightB) Strip(16 - w, 0, eR, 16);
                if (top) Strip(uL, 16 - w, uR, 16, o * 0.94f);
                if (low) Strip(uL, 0, uR, w, o * 0.94f);
                void Slope(bool up, float q)
                {
                    const float k = 3.6f;
                    Vector3 F(float u, float v, float z) => L(up ? u : 16 - u, v, z);
                    var outw = L(0, 0, 1) - L(0, 0, 0);
                    Vector2 G(float u, float v) => new Vector2((u + v) / 32f, 0.4f + (v - u) / 32f);
                    void Half(float u1, float v1, float u2, float v2) => m.Quad(wood, F(0, 0, q), F(u1, v1, q), F(u2, v2, q), F(16, 16, q), G(0, 0), G(u1, v1), G(u2, v2), G(16, 16), outw, m.X + m.Z, m.Y);
                    Half(k, 0, 16, 16 - k); Half(0, k, 16 - k, 16);
                    void Edge(float u1, float v1, float u2, float v2, float s) => m.Quad(wood, F(u1, v1, 0), F(u1, v1, q), F(u2, v2, q), F(u2, v2, 0), new Vector2(0, 0.1f), new Vector2(0, 0.16f), new Vector2(1, 0.16f), new Vector2(1, 0.1f), (F(0, s, 0) - F(0, 0, 0)) + (F(-s, 0, 0) - F(0, 0, 0)));
                    Edge(k, 0, 16, 16 - k, -1); Edge(0, k, 16 - k, 16, 1);
                }
                switch (pattern)
                {
                    case 1: case 7: Slope(true, o * 0.8f); Slope(false, o * 0.68f); break;
                    case 2: Slope(true, o * 0.8f); break;
                    case 3: Slope(false, o * 0.8f); break;
                    case 4: Strip(8 - w / 2, vB, 8 + w / 2, vT, o * 0.9f); break;
                    case 5: case 8: Strip(uL, 8 - w / 2, uR, 8 + w / 2, o * 0.9f); break;
                }
            }
        }

        // The upper half of a stair as four quarters (bit x + 2 z), after a look at the stairs beside it.
        static int StairQuarters(HomeMesh m, int flag)
        {
            bool Meets(int dz, out int side, out bool free)
            {
                side = 0; free = false;
                var n = m.Near(0, 0, dz, out var s);
                if (n == null || n.Shape != HomeShape.Stairs || HomeBlocks.FlagOf(s) != flag) return false;
                int turn = (HomeBlocks.RotOf(s) - m.Rot) & 3;
                if ((turn & 1) == 0) return false;
                side = turn == 1 ? 1 : -1;   // rises towards our +x or -x
                int look = dz > 0 ? -side : side;
                var b = m.Near(look, 0, 0, out var bs);
                free = b == null || b.Shape != HomeShape.Stairs || HomeBlocks.RotOf(bs) != m.Rot || HomeBlocks.FlagOf(bs) != flag;
                return true;
            }
            if (Meets(1, out int behind, out bool ok) && ok) return behind > 0 ? 8 : 4;
            if (Meets(-1, out int front, out ok) && ok) return 12 | (front > 0 ? 2 : 1);
            return 12;
        }

        static void Stairs(HomeMesh m, int t, int flag)
        {
            bool down = (flag & 1) != 0;
            float y0 = down ? 8 : 0, h0 = down ? 0 : 8;
            m.Box(t, 0, y0, 0, 16, y0 + 8, 16, Hidden(m) & (down ? ~2 : ~1));
            int q = StairQuarters(m, flag);
            void Part(float x0, float z0, float x1, float z1) => m.Box(t, x0, h0, z0, x1, h0 + 8, z1, (down ? 1 : 2) | (down && m.Opaque(0, -1, 0) ? 2 : 0) | (!down && m.Opaque(0, 1, 0) ? 1 : 0) |
                (x1 == 16 && m.Opaque(1, 0, 0) ? 4 : 0) | (x0 == 0 && m.Opaque(-1, 0, 0) ? 8 : 0) | (z1 == 16 && m.Opaque(0, 0, 1) ? 16 : 0));
            if ((q & 12) == 12) { Part(0, 8, 16, 16); if ((q & 1) != 0) Part(0, 0, 8, 8); if ((q & 2) != 0) Part(8, 0, 16, 8); }
            else if ((q & 4) != 0) Part(0, 8, 8, 16); else Part(8, 8, 16, 16);
        }

        // ---- roofs ----------------------------------------------------------------------------------------------------------

        // Heights of the corners (0,0) (1,0) (0,1) (1,1) in local x, z.
        static void RoofHeights(HomeMesh m, out float a, out float b, out float c, out float d)
        {
            a = b = 0; c = d = 16;
            bool Meets(int dz, out int side)
            {
                side = 0;
                var n = m.Near(0, 0, dz, out var s);
                if (n == null || n.Shape != HomeShape.Roof) return false;
                int turn = (HomeBlocks.RotOf(s) - m.Rot) & 3;
                if ((turn & 1) == 0) return false;
                side = turn == 1 ? 1 : -1;
                int look = dz > 0 ? -side : side;
                var o = m.Near(look, 0, 0, out var os);
                return o == null || o.Shape != HomeShape.Roof || HomeBlocks.RotOf(os) != m.Rot;
            }
            if (Meets(1, out int behind)) { if (behind > 0) c = 0; else d = 0; }          // the outside of a corner: only one corner stays high
            else if (Meets(-1, out int front)) { if (front > 0) b = 16; else a = 16; }     // the inside of a corner: only one stays low
        }

        static void Roof(HomeMesh m, HomeDef d)
        {
            RoofHeights(m, out float h00, out float h10, out float h01, out float h11);
            int t = d.Tile, wood = d.Tile2;
            Vector3 A = P(0, h00, 0), B = P(16, h10, 0), C = P(0, h01, 16), D = P(16, h11, 16);
            Vector2 U(float x, float y) => new Vector2(x, y);
            int cu = m.Rot % 2 == 0 ? m.X : m.Z, cv = m.Y;
            // each half of a corner has its own rows of shingles, running level along its own eave
            void Half(Vector3 p, Vector3 q, Vector3 r)
            {
                var n = Vector3.Cross(q - p, r - p); if (n.y < 0) n = -n;
                bool sideways = Mathf.Abs(n.x) > Mathf.Abs(n.z);
                Vector2 G(Vector3 v) => new Vector2((sideways ? v.z : v.x) / 16f, v.y / 16f);
                m.Quad(t, p, q, r, r, G(p), G(q), G(r), G(r), n, sideways ? m.Z : cu, cv, false, 0.93f);
            }
            if (h00 == 0 && h10 == 0 && h01 == 16 && h11 == 16) m.Quad(t, A, C, D, B, U(0, 0), U(0, 1), U(1, 1), U(1, 0), P(0, 1, -1), cu, cv, false, 0.93f);
            else if (h01 == 0 && h11 == 16 || h10 == 16 && h00 == 0) { Half(A, C, D); Half(A, D, B); }   // folded from the near left to the far right
            else { Half(B, D, C); Half(B, C, A); }
            if (d.Kind != 0) { GoblinShapes.Slope(m, d, h00, h10, h01, h11); return; }
            if (!m.Opaque(0, -1, 0)) m.Box(wood, 0, 0, 0, 16, 1, 16, 61);
            // the closed sides: gable ends and the high back
            void Side(int x, int z, Vector3 p, Vector3 q, float hp, float hq)
            {
                if (hp <= 0 && hq <= 0 || m.Opaque(x, 0, z)) return;
                var n = m.Near(x, 0, z, out var s);
                if (n != null && n.Shape == HomeShape.Roof && HomeBlocks.RotOf(s) == m.Rot && x != 0) return;   // the roof goes on
                m.Quad(wood, P(p.x, 0, p.z), P(p.x, hp, p.z), P(q.x, hq, q.z), P(q.x, 0, q.z), U(0, 0), U(0, hp / 16f), U(1, hq / 16f), U(1, 0), P(x, 0, z), m.X + m.Z, m.Y);
            }
            Side(-1, 0, C, A, h01, h00); Side(1, 0, B, D, h10, h11); Side(0, 0 + 1, D, C, h11, h01);
            if (h00 > 0 || h10 > 0) Side(0, -1, A, B, h00, h10);
            // a board along the edge of the gable, and shingles that hang a little over the eave
            if (h00 == 0 && h10 == 0 && h01 == 16 && h11 == 16)
            {
                foreach (int x in new[] { -1, 1 })
                {
                    var n = m.Near(x, 0, 0, out var s);
                    if (n != null && (n.Shape == HomeShape.Roof || n.Shape == HomeShape.Ridge) || m.Opaque(x, 0, 0)) continue;
                    float at = x < 0 ? -0.35f : 16.35f;
                    m.Rod(d.Id >= HomeBlocks.RoofOf(3, 0) && d.Id < HomeBlocks.RoofOf(4, 0) ? t : HomeArt.Sheet(HomeTile.DarkBeam), P(at, -0.9f, 0), P(at, 15.1f, 16), 2.2f);
                }
            }
        }

        // A steel gantry, two and a half blocks high: the cable hangs from the middle of its beam and you pass between the posts.
        static void ZipGantry(HomeMesh m, int plate, int iron)
        {
            const float top = ZipSettings.Height * 16f;
            int yellow = HomeArt.Swatch(12), dark = HomeArt.Swatch(0);
            foreach (float x in new[] { 0.4f, 13.2f })
            {
                m.Bar(plate, x, 1, 6.6f, x + 2.4f, top + 1.6f, 9.4f);
                m.Bar(iron, x - 0.4f, 0, 5, x + 2.8f, 1, 11);                       // the foot plate
                for (int i = 0; i < 4; i++) m.Bar(i % 2 == 0 ? yellow : dark, x - 0.1f, 4 + i * 2, 6.5f, x + 2.5f, 6 + i * 2, 9.5f);   // warning stripes
            }
            m.Bar(plate, 0, top + 0.6f, 6.4f, 16, top + 3.4f, 9.6f);                // the beam
            m.Rod(iron, new Vector3(2.4f, top - 6f, 8), new Vector3(6.2f, top + 1f, 8), 1.1f);
            m.Rod(iron, new Vector3(13.6f, top - 6f, 8), new Vector3(9.8f, top + 1f, 8), 1.1f);
            m.Bar(dark, 6.6f, top - 1.2f, 6.2f, 9.4f, top + 1f, 9.8f);              // the clamp that holds the cable
            m.Bar(yellow, 7.2f, top + 3.4f, 7.2f, 8.8f, top + 4.6f, 8.8f);
        }

        // A tall glass tank of something green, on a steel foot with a steel lid.
        static void GlassTank(HomeMesh m, int liquid, int plate)
        {
            bool under = m.Near(0, -1, 0, out _)?.Shape == HomeShape.GlassTank, over = m.Near(0, 1, 0, out _)?.Shape == HomeShape.GlassTank;
            float y0 = under ? 0 : 2.5f, y1 = over ? 16 : 13.5f;
            if (!under) m.Box(plate, 1, 0, 1, 15, 2.5f, 15);
            if (!over) { m.Box(plate, 1, 13.5f, 1, 15, 16, 15); m.Bar(HomeArt.Swatch(1), 6, 15.5f, 6, 10, 17, 10); }
            m.Box(liquid, 2.4f, y0, 2.4f, 13.6f, y1, 13.6f, 3);
            foreach (int x in new[] { 1, 14 }) foreach (int z in new[] { 1, 14 }) m.Bar(plate, x, y0, z, x + 1, y1, z + 1);
        }

        // Two short slopes that meet in the middle, half a block high. It runs along local x.
        static void Ridge(HomeMesh m, HomeDef d)
        {
            Vector2 U(float x, float y) => new Vector2(x, y);
            m.Quad(d.Tile, P(0, 0, 0), P(0, 8, 8), P(16, 8, 8), P(16, 0, 0), U(0, 0), U(0, 0.5f), U(1, 0.5f), U(1, 0), P(0, 1, -1), m.X + m.Z, 0, false, 0.93f);
            m.Quad(d.Tile, P(16, 0, 16), P(16, 8, 8), P(0, 8, 8), P(0, 0, 16), U(0, 0), U(0, 0.5f), U(1, 0.5f), U(1, 0), P(0, 1, 1), m.X + m.Z, 0, false, 0.93f);
            foreach (int x in new[] { -1, 1 })
            {
                var n = m.Near(x, 0, 0, out _);
                float at = x < 0 ? 0 : 16;
                if (n == null || n.Shape != HomeShape.Ridge) m.Quad(d.Tile2, P(at, 0, 0), P(at, 8, 8), P(at, 0, 16), P(at, 0, 16), U(0, 0), U(0.5f, 0.5f), U(1, 0), U(1, 0), P(x, 0, 0));
            }
            if (!m.Opaque(0, -1, 0)) m.Box(d.Tile2, 0, 0, 0, 16, 1, 16, 61);
            m.Bar(d.Tile, 0, 7.2f, 6.6f, 16, 8.7f, 9.4f, 12);
            if (d.Kind == 1) GoblinShapes.RidgeLocks(m, d.Tile);
        }

        // ---- doors, windows, fences -----------------------------------------------------------------------------------------

        static void Door(HomeMesh m, HomeDef d, int flag)
        {
            bool top = (flag & 1) != 0, open = (flag & 2) != 0, left = (flag & 4) != 0;
            // across the door: s from hinge to handle, q through it
            void B(int tile, float s0, float y0, float q0, float s1, float y1, float q1)
            {
                if (open) { q0 = 1.5f + (q0 - 8); q1 = 1.5f + (q1 - 8); }
                float a0 = open ? q0 : s0, a1 = open ? q1 : s1, z0 = open ? s0 : q0, z1 = open ? s1 : q1;
                if (left) (a0, a1) = (16 - a1, 16 - a0);
                m.Bar(tile, a0, y0, z0, a1, y1, z1);
            }
            for (int i = 0; i < 4; i++)
            {
                float s = i * 4;   // upright boards; the two middle ones leave a small window open at the top
                if (top && (i == 1 || i == 2)) { B(d.Tile, s, 0, 6.9f, s + 3.85f, 5, 9.1f); B(d.Tile, s, 12, 6.9f, s + 3.85f, 16, 9.1f); }
                else B(d.Tile, s + (i == 0 ? 0 : 0.0f), 0, 6.9f, s + (i == 3 ? 4 : 3.85f), 16, 9.1f);
            }
            if (top)
            {
                B(d.Tile2, 3.2f, 4.2f, 6.4f, 12.8f, 5.4f, 9.6f); B(d.Tile2, 3.2f, 11.6f, 6.4f, 12.8f, 12.8f, 9.6f); B(d.Tile2, 3.2f, 5.4f, 6.4f, 4.4f, 11.6f, 9.6f); B(d.Tile2, 11.6f, 5.4f, 6.4f, 12.8f, 11.6f, 9.6f);
                B(Iron, 7.6f, 5.4f, 7.6f, 8.4f, 11.6f, 8.4f); B(Iron, 4.4f, 8, 7.6f, 11.6f, 8.8f, 8.4f);
                B(Iron, 0, 13.4f, 6.4f, 13, 14.8f, 9.6f);
            }
            else
            {
                B(d.Tile2, 0, 0, 6.5f, 16, 2.2f, 9.5f); B(Iron, 0, 4, 6.4f, 13, 5.4f, 9.6f);
                B(Brass, 13, 13.4f, 5.4f, 14.4f, 14.8f, 10.6f); B(Iron, 12.6f, 12.4f, 6.4f, 14.8f, 15.8f, 9.6f);
            }
        }

        static bool Joins(HomeMesh m, int dx, int dz)
        {
            if (m.Opaque(dx, 0, dz)) return true;
            var n = m.Near(dx, 0, dz, out var s);
            if (n == null) return false;
            return n.Shape == HomeShape.Fence || n.Shape == HomeShape.Wall || n.Shape == HomeShape.Gate && ((HomeBlocks.RotOf(s) - m.Rot) & 1) == (dx != 0 ? 0 : 1);
        }

        // A picket fence: pointed boards on two rails.
        static void Fence(HomeMesh m, HomeDef d)
        {
            m.Rot = 0;
            bool e = Joins(m, 1, 0), w = Joins(m, -1, 0), n = Joins(m, 0, 1), s = Joins(m, 0, -1);
            if (!m.InWorld) e = w = true;
            if (!(e && w && !n && !s) && !(n && s && !e && !w) || !m.InWorld || (m.X + m.Z) % 3 == 0) { m.Bar(d.Tile2, 6.2f, 0, 6.2f, 9.8f, 15, 9.8f); m.Bar(d.Tile2, 5.8f, 15, 5.8f, 10.2f, 16, 10.2f); }
            void Arm(int f)
            {
                void B(int tile, float a0, float y0, float q0, float a1, float y1, float q1)
                {
                    if (f == 0) m.Bar(tile, 8 + a0, y0, q0, 8 + a1, y1, q1); else if (f == 1) m.Bar(tile, 8 - a1, y0, q0, 8 - a0, y1, q1);
                    else if (f == 2) m.Bar(tile, q0, y0, 8 + a0, q1, y1, 8 + a1); else m.Bar(tile, q0, y0, 8 - a1, q1, y1, 8 - a0);
                }
                B(d.Tile2, 0, 4, 7.4f, 8, 5.6f, 8.6f); B(d.Tile2, 0, 10, 7.4f, 8, 11.6f, 8.6f);
                B(d.Tile, 2.6f, 1, 6.6f, 5.0f, 13, 7.4f); B(d.Tile, 3.2f, 13, 6.6f, 4.4f, 14.2f, 7.4f); B(d.Tile, 6.2f, 1, 6.6f, 8f, 13, 7.4f); B(d.Tile, 6.8f, 13, 6.6f, 8f, 14.2f, 7.4f);
            }
            if (e) Arm(0); if (w) Arm(1); if (n) Arm(2); if (s) Arm(3);
        }

        static void Gate(HomeMesh m, HomeDef d, int flag)
        {
            m.Bar(d.Tile2, 0, 0, 6.6f, 2, 16, 9.4f); m.Bar(d.Tile2, 14, 0, 6.6f, 16, 16, 9.4f);
            void Wing(bool right)
            {
                void B(int tile, float a0, float y0, float a1, float y1, float q0 = 7.3f, float q1 = 8.7f)
                {
                    if ((flag & 1) != 0) { float x = right ? 14 : 2; m.Bar(tile, x - 0.7f, y0, 8 + a0 - 2, x + 0.7f, y1, 8 + a1 - 2); return; }
                    m.Bar(tile, right ? 16 - a1 : a0, y0, q0, right ? 16 - a0 : a1, y1, q1);
                }
                B(d.Tile, 2, 3, 8, 4.8f); B(d.Tile, 2, 11, 8, 12.8f);
                for (int i = 0; i < 3; i++) B(d.Tile, 2.4f + i * 1.95f, 2, 3.9f + i * 1.95f, 13.4f + i * 0.7f, 6.7f, 7.4f);
            }
            Wing(false); Wing(true);
            if ((flag & 1) == 0) m.Bar(Iron, 6.6f, 8, 6.2f, 9.4f, 9, 6.8f);
        }

        static void Window(HomeMesh m, HomeDef d)
        {
            bool Goes(int dx, int dy) { var n = m.Near(dx, dy, 0, out var s); return n != null && n.Shape == HomeShape.Window && ((HomeBlocks.RotOf(s) - m.Rot) & 1) == 0; }
            bool l = !Goes(-1, 0), r = !Goes(1, 0), t = !Goes(0, 1), b = !Goes(0, -1);
            const float w = 2.1f, q0 = 5.6f, q1 = 10.4f;
            if (l) m.Bar(d.Tile, 0, 0, q0, w, 16, q1); if (r) m.Bar(d.Tile, 16 - w, 0, q0, 16, 16, q1);
            float x0 = l ? w : 0, x1 = r ? 16 - w : 16, y0 = b ? w : 0, y1 = t ? 16 - w : 16;
            if (b) { m.Bar(d.Tile, x0, 0, q0, x1, w, q1); m.Bar(d.Tile, l ? -0.4f : 0, 0, 3.6f, r ? 16.4f : 16, 1.4f, 5.6f); }
            if (t) m.Bar(d.Tile, x0, 16 - w, q0, x1, 16, q1);
            int glass = HomeArt.Sheet(HomeTile.Glass);
            m.Quad(glass, P(x0, y0, 8), P(x0, y1, 8), P(x1, y1, 8), P(x1, y0, 8), new Vector2(x0, y0) / 16f, new Vector2(x0, y1) / 16f, new Vector2(x1, y1) / 16f, new Vector2(x1, y0) / 16f, Vector3.back, m.X + m.Z, m.Y, true, 1f);
            if (d.Kind == 1)
            {
                m.Bar(d.Tile, 7.3f, y0, 7.1f, 8.7f, y1, 8.9f); m.Bar(d.Tile, x0, 7.3f, 7.1f, x1, 8.7f, 8.9f);
                if (!l) m.Bar(d.Tile, 0, y0, 7.1f, 0.8f, y1, 8.9f); if (!r) m.Bar(d.Tile, 15.2f, y0, 7.1f, 16, y1, 8.9f);
                return;
            }
            // lead in diamonds, cut off at the frame
            foreach (int way in new[] { 1, -1 })
                for (float c = -16; c <= 32; c += 16f / 3f)
                {
                    // the line y = way * (x - 8) + 8 + (c - 8)
                    float k = c - way * 8f, a = x0, e = x1;
                    float A(float y) => (y - k) / way;
                    a = Mathf.Max(a, Mathf.Min(A(y0), A(y1))); e = Mathf.Min(e, Mathf.Max(A(y0), A(y1)));
                    if (e - a < 0.3f) continue;
                    m.Rod(Iron, P(a, way * a + k, 8 + way * 0.12f), P(e, way * e + k, 8 + way * 0.12f), 0.75f);
                }
        }

        static void Shutter(HomeMesh m, HomeDef d, int flag)
        {
            bool open = (flag & 1) != 0;
            foreach (bool right in new[] { false, true })
            {
                float Sx(float a) => right ? 16 - a : a;
                void B(int tile, float a0, float y0, float a1, float y1, float z0, float z1)
                {
                    if (open) { a0 -= 7.6f; a1 -= 7.6f; }   // folded back against the wall beside the window
                    float p = Sx(a0), q = Sx(a1); m.Bar(tile, Mathf.Min(p, q), y0, z0, Mathf.Max(p, q), y1, z1);
                }
                B(d.Tile2, 0.2f, 0.3f, 1.6f, 15.7f, 14.2f, 15.8f); B(d.Tile2, 6.4f, 0.3f, 7.8f, 15.7f, 14.2f, 15.8f); B(d.Tile2, 1.6f, 0.3f, 6.4f, 1.9f, 14.2f, 15.8f); B(d.Tile2, 1.6f, 14.1f, 6.4f, 15.7f, 14.2f, 15.8f); B(d.Tile2, 1.6f, 7.4f, 6.4f, 8.6f, 14.2f, 15.8f);
                for (int i = 0; i < 9; i++) { float y = 2.2f + i * 1.35f; if (y > 6.4f && y < 8.6f) continue; float c = (open ? -7.6f : 0) + 4f; var mid = P(Sx(c), y + 0.5f, 15); m.Bar(d.Tile, mid - P(2.4f, 0.75f, 0.2f), mid + P(2.4f, 0.75f, 0.2f), Quaternion.Euler(38, 0, 0)); }
            }
        }

        static void Screen(HomeMesh m, HomeDef d)
        {
            bool Goes(int dx, int dy) { var n = m.Near(dx, dy, 0, out var s); return n != null && n.Shape == HomeShape.Screen && ((HomeBlocks.RotOf(s) - m.Rot) & 1) == 0; }
            const float w = 1.8f;
            float x0 = Goes(-1, 0) ? 0 : w, x1 = Goes(1, 0) ? 16 : 16 - w, y0 = Goes(0, -1) ? 0 : w, y1 = Goes(0, 1) ? 16 : 16 - w;
            if (x0 > 0) m.Bar(d.Tile, 0, 0, 6.4f, w, 16, 9.6f); if (x1 < 16) m.Bar(d.Tile, 16 - w, 0, 6.4f, 16, 16, 9.6f);
            if (y0 > 0) m.Bar(d.Tile, x0, 0, 6.4f, x1, w, 9.6f); if (y1 < 16) m.Bar(d.Tile, x0, 16 - w, 6.4f, x1, 16, 9.6f);
            // crosses and little squares, as if cut out of one board
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++)
            {
                float cx = 4 + i * 8, cy = 4 + j * 8;
                foreach (int a in new[] { 45, -45 }) m.Bar(d.Tile, P(cx - 0.6f, cy - 4.9f, 7.5f + a * 0.002f), P(cx + 0.6f, cy + 4.9f, 8.5f + a * 0.002f), Roll(a));
                m.Bar(d.Tile, P(cx - 1.7f, cy - 1.7f, 7.2f), P(cx + 1.7f, cy + 1.7f, 8.8f), Roll(45));
            }
            m.Bar(d.Tile, 7.4f, y0, 7.4f, 8.6f, y1, 8.6f); m.Bar(d.Tile, x0, 7.4f, 7.4f, x1, 8.6f, 8.6f);
        }

        // ---- stone ----------------------------------------------------------------------------------------------------------

        static void Wall(HomeMesh m, int t)
        {
            m.Rot = 0;
            bool e = Joins(m, 1, 0), w = Joins(m, -1, 0), n = Joins(m, 0, 1), s = Joins(m, 0, -1);
            if (!m.InWorld) e = w = true;
            bool line = e && w && !n && !s || n && s && !e && !w;
            var over = m.Near(0, 1, 0, out _);
            if (!line || !m.InWorld || over != null && over.Shape == HomeShape.Wall) m.Box(t, 4, 0, 4, 12, 16, 12);
            if (e) Arm(12, 5, 16, 11, line ? 8 : 12, 5); if (w) Arm(0, 5, 4, 11, 0, 5); if (n) Arm(5, 12, 11, 16, 5, line ? 8 : 12); if (s) Arm(5, 0, 11, 4, 5, 0);
            void Arm(float x0, float z0, float x1, float z1, float _, float __)
            {
                if (line) { if (x1 == 16) x0 = 8; else if (x0 == 0 && z0 == 5) x1 = 8; else if (z1 == 16) z0 = 8; else z1 = 8; }
                m.Box(t, x0, 0, z0, x1, 13, z1, line ? (z0 == 5 ? 12 : 48) : 0);
            }
        }

        // The curve of an arch: open below y = sqrt(r^2 - x^2). It leans on the solid side; with walls on both sides it closes by itself.
        static void Arch(HomeMesh m, int t)
        {
            bool l = m.Opaque(-1, 0, 0), r = m.Opaque(1, 0, 0), whole = l && r, mirror = l && !r;
            const int steps = 8;
            float R = whole ? 7f : 14f;
            float Cut(float x) { float q = whole ? x - 8 : mirror ? 16 - x : x; return Mathf.Abs(q) >= R ? 0 : Mathf.Sqrt(R * R - q * q) * (whole ? 1.35f : 1f); }
            int cu = m.X + m.Z;
            for (int i = 0; i < steps; i++)
            {
                float x0 = i * 16f / steps, x1 = x0 + 16f / steps;
                float a = Cut(x0), b = Cut(x1);
                Vector2 U(float x, float y) => new Vector2(x / 16f, y / 16f);
                m.Quad(t, P(x0, a, 0), P(x0, 16, 0), P(x1, 16, 0), P(x1, b, 0), U(x0, a), U(x0, 16), U(x1, 16), U(x1, b), Vector3.back, cu, m.Y);
                m.Quad(t, P(x0, a, 16), P(x0, 16, 16), P(x1, 16, 16), P(x1, b, 16), U(x0, a), U(x0, 16), U(x1, 16), U(x1, b), Vector3.forward, cu, m.Y);
                m.Quad(t, P(x0, a, 0), P(x0, a, 16), P(x1, b, 16), P(x1, b, 0), U(0, x0), U(16, x0), U(16, x1), U(0, x1), new Vector3(a - b, 0, 0) * 0.4f + (mirror ? Vector3.right : Vector3.left) * 0.01f + Vector3.down, cu, 0);
            }
            int hide = Hidden(m);
            m.Box(t, 0, mirror || whole ? 0 : 15.9f, 0, 16, 16, 16, 63 & ~8 | hide & 8);
            m.Box(t, 0, !mirror || whole ? 0 : 15.9f, 0, 16, 16, 16, 63 & ~4 | hide & 4);
            m.Box(t, 0, 0, 0, 16, 16, 16, 62 | hide & 1);
        }

        static void Pillar(HomeMesh m, HomeDef d)
        {
            m.Rot = 0;
            bool Same(int dy) { var n = m.Near(0, dy, 0, out _); return n != null && n.Shape == HomeShape.Pillar; }
            float y0 = 0, y1 = 16;
            if (!Same(-1)) { m.Box(d.Tile, 0.5f, 0, 0.5f, 15.5f, 3, 15.5f); m.Box(d.Tile, 2, 3, 2, 14, 4.6f, 14); y0 = 4.6f; }
            if (!Same(1)) { m.Box(d.Tile, 0.5f, 13, 0.5f, 15.5f, 16, 15.5f); m.Box(d.Tile, 2, 11.4f, 2, 14, 13, 14); y1 = 11.4f; }
            m.Box(d.Tile, 3, y0, 4.6f, 13, y1, 11.4f, 3); m.Box(d.Tile, 4.6f, y0, 3, 11.4f, y1, 13, 3); m.Box(d.Tile, 3.7f, y0, 3.7f, 12.3f, y1, 12.3f, 3);
        }

        static void Chimney(HomeMesh m, HomeDef d)
        {
            m.Rot = 0;
            if (d.Kind == 2) { GoblinShapes.TentPoles(m); return; }
            bool up = m.Near(0, 1, 0, out _)?.Shape == HomeShape.Chimney;
            m.Box(d.Tile, 2, 0, 2, 14, 16, 5, up ? 1 : 0); m.Box(d.Tile, 2, 0, 11, 14, 16, 14, up ? 1 : 0); m.Box(d.Tile, 2, 0, 5, 5, 16, 11, up ? 1 : 0); m.Box(d.Tile, 11, 0, 5, 14, 16, 11, up ? 1 : 0);
            if (up) return;
            m.Box(d.Tile, 1, 13, 1, 15, 16, 4); m.Box(d.Tile, 1, 13, 12, 15, 16, 15); m.Box(d.Tile, 1, 13, 4, 4, 16, 12); m.Box(d.Tile, 12, 13, 4, 15, 16, 12);
            m.Bar(d.Tile2, 5, 16, 5, 11, 18.5f, 6.2f); m.Bar(d.Tile2, 5, 16, 9.8f, 11, 18.5f, 11); m.Bar(d.Tile2, 5, 16, 6.2f, 6.2f, 18.5f, 9.8f); m.Bar(d.Tile2, 9.8f, 16, 6.2f, 11, 18.5f, 9.8f);
            m.Dab(21, 5, 13, 5, 11, 13.4f, 11);
        }

        static void Hearth(HomeMesh m, HomeDef d, int flag)
        {
            if (d.Kind == 1) { GoblinShapes.FirePit(m, flag); return; }
            int t = d.Tile; bool lit = flag == 1 || !m.InWorld;
            m.Box(t, 0, 0, 0, 3, 13, 16); m.Box(t, 13, 0, 0, 16, 13, 16); m.Box(t, 3, 0, 13, 13, 13, 16); m.Box(t, 3, 11, 0, 13, 13, 13); m.Box(t, 3, 0, 0, 13, 1, 13);
            m.Bar(d.Tile2, -0.8f, 13, -1, 16.8f, 15.2f, 16); m.Box(t, 0, 15.2f, 3, 16, 16, 16);
            m.Dab(40, 3.05f, 1, 12.6f, 12.95f, 11, 13); // soot
            int log = 20;   // bark of the block atlas
            m.Bar(log, P(3.6f, 1.6f, 4), P(12.4f, 4, 6.4f), Quaternion.Euler(0, 8, 0)); m.Bar(log, P(3.6f, 1.6f, 8), P(12.4f, 4, 10.4f), Quaternion.Euler(0, -6, 0)); m.Bar(log, P(4, 3.8f, 6), P(12, 6, 8.2f), Quaternion.Euler(0, 26, 6));
            m.Bar(Iron, 3.4f, 1, 2.2f, 12.6f, 2, 3); m.Bar(Iron, 4, 1, 2, 4.8f, 5, 3); m.Bar(Iron, 11.2f, 1, 2, 12, 5, 3);
            if (!lit) return;
            m.Glow = true;
            m.Dab(39, 4.2f, 1.1f, 4, 11.8f, 1.8f, 11);
            m.Dab(39, P(8, 6.4f, 8), P(5.4f, 5, 3), Quaternion.Euler(0, 20, 0)); m.Dab(36, P(7.4f, 7, 7.2f), P(3.6f, 5.6f, 2.4f), Quaternion.Euler(0, -25, 4)); m.Dab(37, P(8.2f, 6.6f, 6.4f), P(2.2f, 4.6f, 1.8f), Quaternion.Euler(0, 30, -6)); m.Dab(38, P(8, 5.4f, 5.8f), P(1.2f, 2.8f, 1.2f), Quaternion.Euler(0, 45, 0));
            m.Dab(36, P(4.9f, 5.2f, 7), P(1.4f, 3.4f, 1.4f), Quaternion.Euler(0, 40, 8)); m.Dab(36, P(11.2f, 5, 7.6f), P(1.4f, 3, 1.4f), Quaternion.Euler(0, 20, -8));
            m.Glow = false;
        }

        // ---- furniture ------------------------------------------------------------------------------------------------------

        static void Table(HomeMesh m, HomeDef d)
        {
            m.Rot = 0;
            bool Same(int dx, int dz) => m.Near(dx, 0, dz, out _)?.Shape == HomeShape.Table;
            bool e = Same(1, 0), w = Same(-1, 0), n = Same(0, 1), s = Same(0, -1);
            m.Box(d.Tile, 0, 13.8f, 0, 16, 16, 16, (e ? 4 : 0) | (w ? 8 : 0) | (n ? 16 : 0) | (s ? 32 : 0));
            const float a = 1, b = 3.6f;
            if (!w && !s) m.Bar(d.Tile2, a, 0, a, b, 13.8f, b); if (!e && !s) m.Bar(d.Tile2, 16 - b, 0, a, 16 - a, 13.8f, b);
            if (!w && !n) m.Bar(d.Tile2, a, 0, 16 - b, b, 13.8f, 16 - a); if (!e && !n) m.Bar(d.Tile2, 16 - b, 0, 16 - b, 16 - a, 13.8f, 16 - a);
            float x0 = w ? 0 : b, x1 = e ? 16 : 16 - b, z0 = s ? 0 : b, z1 = n ? 16 : 16 - b;
            if (!s) m.Bar(d.Tile2, x0, 11.4f, 1.6f, x1, 13.8f, 2.8f); if (!n) m.Bar(d.Tile2, x0, 11.4f, 13.2f, x1, 13.8f, 14.4f);
            if (!w) m.Bar(d.Tile2, 1.6f, 11.4f, z0, 2.8f, 13.8f, z1); if (!e) m.Bar(d.Tile2, 13.2f, 11.4f, z0, 14.4f, 13.8f, z1);
        }

        static void Armchair(HomeMesh m, HomeDef d)
        {
            bool Same(int dx) { var n = m.Near(dx, 0, 0, out var s); return n != null && n.Shape == HomeShape.Armchair && HomeBlocks.RotOf(s) == m.Rot; }
            bool l = !Same(-1), r = !Same(1);
            float x0 = l ? 0.5f : 0, x1 = r ? 15.5f : 16;
            m.Bar(d.Tile, x0, 1.6f, 1.5f, x1, 6, 15);
            m.Bar(d.Tile, x0, 6, 11.4f, x1, 16.5f, 15.4f); m.Bar(d.Tile, x0 + 0.4f, 16.5f, 11.8f, x1 - 0.4f, 17.3f, 15);
            if (l) { m.Bar(d.Tile, 0.5f, 6, 1.2f, 3.4f, 10.4f, 11.6f); m.Bar(d.Tile, 0.2f, 10.4f, 1, 3.7f, 11.4f, 11.8f); }
            if (r) { m.Bar(d.Tile, 12.6f, 6, 1.2f, 15.5f, 10.4f, 11.6f); m.Bar(d.Tile, 12.3f, 10.4f, 1, 15.8f, 11.4f, 11.8f); }
            float a = l ? 3.6f : 0.3f, b = r ? 12.4f : 15.7f;
            m.Tint = new Color(1.12f, 1.12f, 1.12f);
            m.Bar(d.Tile, a, 6, 1.4f, b, 8.3f, 11.4f); m.Bar(d.Tile, P(a, 8.4f, 9.6f), P(b, 14.6f, 11.8f), Quaternion.Euler(8, 0, 0));
            m.Tint = Color.white;
            foreach (float x in new[] { 1f, 13f }) foreach (float z in new[] { 2f, 13f }) m.Bar(d.Tile2, x, 0, z, x + 2, 1.6f, z + 2);
        }

        static void Cabinet(HomeMesh m, HomeDef d)
        {
            m.Box(d.Tile, 0.4f, 1.4f, 1.8f, 15.6f, 14.6f, 16); m.Bar(d.Tile2, 0, 14.6f, 0.6f, 16, 16, 16); m.Bar(d.Tile2, 0.2f, 0, 2.4f, 15.8f, 1.4f, 16);
            foreach (float x in new[] { 1f, 8.2f })
            {
                m.Bar(d.Tile2, x, 2.2f, 1, x + 6.8f, 3.6f, 1.9f); m.Bar(d.Tile2, x, 12.4f, 1, x + 6.8f, 13.8f, 1.9f); m.Bar(d.Tile2, x, 3.6f, 1, x + 1.3f, 12.4f, 1.9f); m.Bar(d.Tile2, x + 5.5f, 3.6f, 1, x + 6.8f, 12.4f, 1.9f);
                m.Bar(Brass, x < 5 ? 6.8f : 8.5f, 7.6f, 0.3f, x < 5 ? 7.5f : 9.2f, 8.8f, 1.1f);
            }
        }

        static void Bookshelf(HomeMesh m, HomeDef d)
        {
            int hide = Hidden(m), books = HomeArt.Quarter(HomeTile.Dials, 2 + ((m.X + m.Z + m.Y) & 1));
            m.Box(d.Tile, 0, 0, 0, 16, 16, 16, hide | 32);
            if (!m.Opaque(0, 0, -1))
            {
                m.Picture(books, 1.2f, 1.2f, 14.8f, 14.8f, 1.4f);
                // the inside of the frame: you look in past it
                m.Bar(d.Tile2, 0, 0, 0, 1.4f, 16, 1.4f); m.Bar(d.Tile2, 14.6f, 0, 0, 16, 16, 1.4f); m.Bar(d.Tile2, 1.4f, 0, 0, 14.6f, 1.4f, 1.4f); m.Bar(d.Tile2, 1.4f, 14.6f, 0, 14.6f, 16, 1.4f); m.Bar(d.Tile2, 1.4f, 7.5f, 0.2f, 14.6f, 8.5f, 1.4f);
            }
        }

        public const int ShelfLooks = 7;
        static void Shelf(HomeMesh m, HomeDef d, int flag)
        {
            bool Same(int dx) { var n = m.Near(dx, 0, 0, out var s); return n != null && n.Shape == HomeShape.Shelf && HomeBlocks.RotOf(s) == m.Rot; }
            m.Bar(d.Tile, 0, 7, 8.6f, 16, 8.2f, 16);
            foreach (float x in new[] { 2f, 12.6f }) { if (x < 5 && Same(-1) || x > 5 && Same(1)) if ((m.X + m.Z) % 2 == 0) continue; m.Bar(d.Tile2, x, 3, 14.6f, x + 1.4f, 7, 16); m.Rod(d.Tile2, P(x + 0.7f, 3.6f, 15), P(x + 0.7f, 6.8f, 10.4f), 1.1f); }
            const float y = 8.2f;
            if (!m.InWorld) flag = 1;
            switch (flag % ShelfLooks)
            {
                case 1: // books, one fallen over
                    int[] spine = { 7, 8, 10, 4, 28, 16, 6, 9 }; float at = 1.6f;
                    for (int i = 0; i < 6; i++) { float w = 1.1f + (i * 7 % 3) * 0.35f, h = 4.4f + (i * 5 % 4) * 0.6f; m.Dab(spine[(i + m.X + 1) & 7], at, y, 11, at + w, y + h, 15.2f); m.Dab(37, at + 0.1f, y + h * 0.7f, 10.95f, at + w - 0.1f, y + h * 0.7f + 0.4f, 11.1f); at += w + 0.1f; }
                    m.Dab(spine[(m.Z + 3) & 7], P(at + 1.9f, y + 2.2f, 13), P(1.3f, 5.4f, 4), Roll(28)); m.Dab(17, 12.8f, y, 11.6f, 14.8f, y + 2, 13.8f);
                    break;
                case 2: // potion bottles
                    int[] mix = { 39, 11, 8, 28, 12 };
                    for (int i = 0; i < 4; i++) { float x = 2.6f + i * 3.5f, z = 12.4f + (i & 1); m.Dab(mix[(i + m.X) % 5], x - 1.1f, y, z - 1.1f, x + 1.1f, y + 2.4f + (i & 1), z + 1.1f); m.Dab(55, x - 0.5f, y + 2.4f + (i & 1), z - 0.5f, x + 0.5f, y + 3.8f + (i & 1), z + 0.5f); m.Dab(17, x - 0.6f, y + 3.8f + (i & 1), z - 0.6f, x + 0.6f, y + 4.5f + (i & 1), z + 0.6f); }
                    break;
                case 3: // a plant in a pot and two jars
                    PotAt(m, 4.4f, y, 12.4f, 0.55f); m.Dab(23, P(4.4f, y + 5.6f, 12.4f), P(4, 3, 4), Quaternion.Euler(0, 30, 0)); m.Dab(44, P(4.8f, y + 7, 12), P(2.6f, 2, 2.6f), Quaternion.Euler(0, 60, 0)); m.Dab(23, P(1.9f, y + 3.4f, 11.6f), P(1, 3.4f, 1), Roll(-24)); 
                    foreach (float x in new[] { 9.6f, 13f }) { m.Dab(x < 10 ? 34 : 6, x - 1.2f, y, 11.6f, x + 1.2f, y + 3, 14); m.Dab(16, x - 1.3f, y + 3, 11.5f, x + 1.3f, y + 3.7f, 14.1f); }
                    break;
                case 4: // plates and mugs
                    for (int i = 0; i < 2; i++) { float x = 3.4f + i * 4.4f; m.Dab(20, P(x, y + 2.1f, 14.6f), P(3.6f, 3.6f, 0.5f), Quaternion.Euler(-10, 0, 0)); m.Dab(9, P(x, y + 2.1f, 14.25f), P(2.2f, 2.2f, 0.4f), Quaternion.Euler(-10, 0, 0)); }
                    foreach (float x in new[] { 11.2f, 13.9f }) { m.Dab(x < 12 ? 6 : 10, x - 0.9f, y, 11.6f, x + 0.9f, y + 2.2f, 13.4f); m.Dab(x < 12 ? 6 : 10, x - 1.5f, y + 0.6f, 12.2f, x - 0.9f, y + 1.7f, 12.8f); }
                    break;
                case 5: // cheese, bread and a candle
                    m.Dab(12, 1.8f, y, 11, 5.6f, y + 2, 14.4f); m.Dab(37, 2.6f, y + 0.8f, 10.9f, 3.4f, y + 1.4f, 11.1f); m.Dab(14, 7, y, 11.4f, 11, y + 1.9f, 14); m.Dab(17, 7.4f, y + 1.9f, 11.8f, 10.6f, y + 2.3f, 13.6f); Candle(m, 13.4f, y, 12.6f, 3.4f, 1.6f, true);
                    break;
                case 6: // goblin treasure: a skull, coins and a gem
                    m.Dab(3, 2.2f, y + 0.8f, 11.4f, 5.6f, y + 3.8f, 14.6f); m.Dab(3, 2.7f, y, 11.6f, 5.1f, y + 0.9f, 13.6f); m.Dab(21, 2.7f, y + 1.7f, 11.2f, 3.6f, y + 2.7f, 11.6f); m.Dab(21, 4.2f, y + 1.7f, 11.2f, 5.1f, y + 2.7f, 11.6f);
                    for (int i = 0; i < 4; i++) m.Dab(i % 2 == 0 ? 12 : 4, 7.4f + (i % 2) * 0.3f, y + i * 0.55f, 11.8f, 9.6f + (i % 2) * 0.3f, y + 0.5f + i * 0.55f, 14); m.Dab(12, 10.2f, y, 11, 12, y + 0.5f, 12.8f); m.Dab(6, P(13, y + 1.1f, 13), P(1.6f, 1.6f, 1.6f), Quaternion.Euler(45, 20, 45));
                    break;
            }
        }

        static void Bed(HomeMesh m, HomeDef d, int flag)
        {
            // one piece per cell: the foot (towards you) and the head (towards the wall)
            void Half(bool head, float o)
            {
                float a = o, b = o + 16;
                m.Bar(d.Tile, 0.4f, 3, a, 1.8f, 6, b); m.Bar(d.Tile, 14.2f, 3, a, 15.6f, 6, b);
                m.Bar(HomeArt.Sheet(HomeTile.ClothCream), 1.4f, 4, a + (head ? 0 : 1), 14.6f, 7.6f, b - (head ? 1 : 0), 48 & (head ? 32 : 16));
                if (head)
                {
                    m.Bar(d.Tile, 0.2f, 0, b - 2, 2.4f, 17, b); m.Bar(d.Tile, 13.6f, 0, b - 2, 15.8f, 17, b); m.Bar(d.Tile, 2.4f, 6, b - 1.6f, 13.6f, 14, b - 0.4f); m.Bar(d.Tile, 1.4f, 14, b - 1.8f, 14.6f, 16, b - 0.2f); m.Dab(4, 0.5f, 17, b - 1.8f, 2.1f, 18.4f, b - 0.2f); m.Dab(4, 13.9f, 17, b - 1.8f, 15.5f, 18.4f, b - 0.2f);
                    m.Bar(HomeArt.Sheet(HomeTile.ClothCream), P(2.6f, 7.4f, b - 7.4f), P(13.4f, 9.8f, b - 2.2f), Quaternion.Euler(-6, 0, 0));
                    m.Bar(d.Tile2, 1, 7.5f, a, 15, 8.4f, a + 5.6f, 32); m.Bar(HomeArt.Sheet(HomeTile.ClothCream), 0.9f, 8.3f, a + 4.2f, 15.1f, 8.9f, a + 7);
                }
                else
                {
                    m.Bar(d.Tile, 0.2f, 0, a, 2.4f, 10.4f, a + 2); m.Bar(d.Tile, 13.6f, 0, a, 15.8f, 10.4f, a + 2); m.Bar(d.Tile, 2.4f, 3.4f, a + 0.4f, 13.6f, 9.4f, a + 1.6f);
                    m.Bar(d.Tile2, 1, 7.4f, a + 1.7f, 15, 8.4f, b, 16 | 1); m.Quad(d.Tile3, P(1, 8.4f, a + 1.7f), P(1, 8.4f, b), P(15, 8.4f, b), P(15, 8.4f, a + 1.7f), new Vector2(0, 0.1f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0.1f), Vector3.up);
                }
                m.Bar(d.Tile2, 0.7f, 4.6f, a + (head ? 0 : 2), 1.4f, 8.2f, head ? a + 5.6f : b); m.Bar(d.Tile2, 14.6f, 4.6f, a + (head ? 0 : 2), 15.3f, 8.2f, head ? a + 5.6f : b);
            }
            if (m.InWorld) Half((flag & 1) != 0, 0); else { Half(false, -8); Half(true, 8); }
        }

        static void Curtain(HomeMesh m, HomeDef d, int flag)
        {
            bool Same(int dx, int dy) { var n = m.Near(dx, dy, 0, out var s); return n != null && n.Shape == HomeShape.Curtain && HomeBlocks.RotOf(s) == m.Rot; }
            bool open = (flag & 1) != 0, rod = !Same(0, 1), l = !Same(-1, 0), r = !Same(1, 0);
            float top = rod ? 14.6f : 16;
            if (rod) { m.Bar(d.Tile2, l ? -1 : 0, 14.6f, 13.2f, r ? 17 : 16, 15.6f, 14.2f); if (l) m.Bar(d.Tile2, -2, 14.2f, 12.8f, -0.8f, 16, 14.6f); if (r) m.Bar(d.Tile2, 16.8f, 14.2f, 12.8f, 18, 16, 14.6f); }
            for (int i = 0; i < 8; i++)
            {
                if (open && i > 1 && i < 6) continue;
                float x = i * 2, z = (i & 1) == 0 ? 13.1f : 14.1f;
                m.Tint = (i & 1) == 0 ? Color.white : new Color(0.84f, 0.84f, 0.84f);
                m.Bar(d.Tile, x, 0, z, x + 2, top, z + 0.9f, (Same(0, 1) ? 1 : 0) | (Same(0, -1) ? 2 : 0));
            }
            m.Tint = Color.white;
            if (open) { m.Bar(d.Tile2, l ? -0.2f : 0, 5.4f, 12.7f, 4.2f, 6.4f, 15.2f); m.Bar(d.Tile2, 11.8f, 5.4f, 12.7f, r ? 16.2f : 16, 6.4f, 15.2f); }
        }

        static void BearRug(HomeMesh m, int fur)
        {
            m.Bar(fur, 2.4f, 0, 0, 13.6f, 0.9f, 17); m.Bar(fur, 4, 0.9f, 1.4f, 12, 1.3f, 15.4f);
            foreach (int s in new[] { -1, 1 })
            {
                m.Bar(fur, P(8 + s * 7.6f - 3.6f, 0, -1.4f), P(8 + s * 7.6f + 3.6f, 0.8f, 2.8f), Quaternion.Euler(0, s * -24, 0)); m.Bar(fur, P(8 + s * 7.4f - 3.6f, 0, 13), P(8 + s * 7.4f + 3.6f, 0.8f, 17.2f), Quaternion.Euler(0, s * 28, 0));
                for (int i = 0; i < 3; i++) { m.Dab(3, P(8 + s * 11.4f, 0.4f, -2.6f + i * 1.2f - 0.4f), P(1, 0.5f, 0.6f), Quaternion.identity); m.Dab(3, P(8 + s * 11.2f, 0.4f, 16.4f + i * 1.2f - 1.4f), P(1, 0.5f, 0.6f), Quaternion.identity); }
                m.Bar(fur, 8 + s * 2.6f - 0.9f, 4.4f, -3.4f, 8 + s * 2.6f + 0.9f, 6, -2.4f);
                m.Dab(21, 8 + s * 1.7f - 0.4f, 3.4f, -7.05f, 8 + s * 1.7f + 0.4f, 4.2f, -6.6f);
            }
            m.Bar(fur, 4.8f, 0.3f, -6.8f, 11.2f, 4.9f, -1.4f); m.Dab(17, 6.1f, 1, -9, 9.9f, 3.1f, -6.6f); m.Dab(21, 7.1f, 2.3f, -9.3f, 8.9f, 3.3f, -8.7f); m.Dab(7, 6.4f, 0.4f, -8.8f, 9.6f, 1, -6.8f);
            m.Dab(3, 6.5f, 0.7f, -9.05f, 7, 1.6f, -8.7f); m.Dab(3, 9, 0.7f, -9.05f, 9.5f, 1.6f, -8.7f); m.Bar(fur, 7, 0, 17, 9, 1.3f, 18.4f);
        }

        static void Candle(HomeMesh m, float x, float y, float z, float h, float w, bool lit)
        {
            w *= 0.5f;
            m.Dab(20, x - w, y, z - w, x + w, y + h, z + w); m.Dab(3, x - w * 1.15f, y + h * 0.55f, z - w * 0.4f, x - w * 0.6f, y + h, z + w * 0.5f); m.Dab(21, x - 0.2f, y + h, z - 0.2f, x + 0.2f, y + h + 0.7f, z + 0.2f);
            if (!lit) return;
            m.Glow = true; m.Dab(36, P(x, y + h + 1.6f, z), P(1, 1.8f, 1), Quaternion.Euler(0, 45, 0)); m.Dab(38, P(x, y + h + 1.5f, z), P(0.55f, 2.4f, 0.55f), Quaternion.identity); m.Glow = false;
        }

        static void Chandelier(HomeMesh m, bool lit)
        {
            m.Rot = 0;
            m.Bar(Iron, 6, 15.2f, 6, 10, 16, 10); m.Bar(Iron, 7.5f, 6, 7.5f, 8.5f, 15.2f, 8.5f); for (int i = 0; i < 3; i++) m.Bar(Iron, i % 2 == 0 ? 6.9f : 7.5f, 9 + i * 2, i % 2 == 0 ? 7.5f : 6.9f, i % 2 == 0 ? 9.1f : 8.5f, 9.8f + i * 2, i % 2 == 0 ? 8.5f : 9.1f);
            m.Bar(Brass, 6.6f, 3.4f, 6.6f, 9.4f, 6, 9.4f); m.Bar(Brass, 7.3f, 2, 7.3f, 8.7f, 3.4f, 8.7f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90 * Mathf.Deg2Rad, x = Mathf.Cos(a), z = Mathf.Sin(a);
                m.Rod(Iron, P(8 + x, 4.4f, 8 + z), P(8 + x * 6, 3.6f, 8 + z * 6), 0.9f);
                m.Rod(Iron, P(8 + x * 1.2f, 9.6f, 8 + z * 1.2f), P(8 + x * 6, 4, 8 + z * 6), 0.4f);
                m.Bar(Brass, 8 + x * 6 - 1.3f, 3.8f, 8 + z * 6 - 1.3f, 8 + x * 6 + 1.3f, 4.6f, 8 + z * 6 + 1.3f);
                Candle(m, 8 + x * 6, 4.6f, 8 + z * 6, 3.2f, 1.3f, lit);
            }
        }

        static void Lantern(HomeMesh m, int flag)
        {
            float cz = flag == 1 ? 8 : 9.4f, top = flag == 1 ? 11 : 11.4f;   // 1 = from the ceiling
            if (flag == 1) { m.Bar(Iron, 6.5f, 15.4f, 6.5f, 9.5f, 16, 9.5f); m.Bar(Iron, 7.6f, top, 7.6f, 8.4f, 15.4f, 8.4f); }
            else { m.Bar(Iron, 6.8f, 7, 15, 9.2f, 15.6f, 16); m.Bar(Iron, 7.5f, 13.4f, 8.6f, 8.5f, 14.4f, 15.2f); m.Rod(Iron, P(8, 9, 15.2f), P(8, 13.6f, 11), 0.8f); m.Bar(Iron, 7.6f, top, cz - 0.4f, 8.4f, 13.6f, cz + 0.4f); }
            m.Bar(Brass, 6.6f, top - 0.9f, cz - 1.4f, 9.4f, top, cz + 1.4f); m.Bar(Iron, 5.2f, top - 2.1f, cz - 2.8f, 10.8f, top - 0.9f, cz + 2.8f); m.Bar(Iron, 5.4f, 3, cz - 2.6f, 10.6f, 4, cz + 2.6f);
            foreach (float x in new[] { 5.5f, 9.8f }) foreach (float z in new[] { -2.5f, 1.8f }) m.Bar(Iron, x, 4, cz + z, x + 0.7f, top - 2.1f, cz + z + 0.7f);
            m.Glow = true; m.Tint = new Color(1f, 0.86f, 0.6f); m.Dab(37, 6.1f, 4, cz - 1.9f, 9.9f, top - 2.1f, cz + 1.9f); m.Tint = Color.white; m.Dab(38, 7, 4.6f, cz - 2, 9, 7.4f, cz + 2); m.Dab(38, 6, 4.6f, cz - 1, 10, 7.4f, cz + 1); m.Glow = false;
        }

        // ---- plants ---------------------------------------------------------------------------------------------------------

        static void PotAt(HomeMesh m, float x, float y, float z, float k)
        {
            int t = HomeArt.Sheet(HomeTile.PotClay);
            void B(float r, float a, float b) => m.Bar(t, x - r * k, y + a * k, z - r * k, x + r * k, y + b * k, z + r * k);
            B(2.8f, 0, 2); B(3.4f, 2, 4.8f); B(4, 4.8f, 6.4f);
            m.Dab(57, x - 3.2f * k, y + 6.4f * k, z - 3.2f * k, x + 3.2f * k, y + 6.5f * k, z + 3.2f * k);
        }

        public const int PotPlants = 7;
        /// <summary>What goes in a flower pot: 0 empty, 1 flower, 2 wildflowers, 3 oak, 4 pine, 5 rubber sapling, 6 cactus, 7 tall grass.</summary>
        public static readonly BlockType[] PotBlocks = { BlockType.Air, BlockType.Flower, BlockType.Wildflowers, BlockType.SaplingOak, BlockType.SaplingPine, BlockType.SaplingRubber, BlockType.Cactus, BlockType.TallGrass };

        static void Bloom(HomeMesh m, float x, float y, float z, float h, int petals, int heart, float lean)
        {
            var tip = P(x + lean, y + h, z + lean * 0.6f);
            m.Rod(HomeArt.Swatch(24), P(x, y, z), tip, 0.55f);
            m.Dab(22, P(x + lean * 0.4f + 0.8f, y + h * 0.45f, z), P(1.8f, 0.35f, 0.9f), Roll(28));
            m.Dab(petals, tip, P(2.9f, 0.8f, 1.2f), Quaternion.Euler(12, 0, 0)); m.Dab(petals, tip, P(1.2f, 0.8f, 2.9f), Quaternion.Euler(12, 0, 0)); m.Dab(heart, tip + Vector3.up * 0.35f, P(1, 0.7f, 1), Quaternion.identity);
        }

        static void Pot(HomeMesh m, HomeDef d, int flag)
        {
            m.Rot = 0;
            PotAt(m, 8, 0, 8, 1);
            const float y = 6.4f;
            if (!m.InWorld) flag = 1;
            switch (flag)
            {
                case 1: Bloom(m, 7.4f, y, 7.6f, 7, 6, 12, -0.6f); Bloom(m, 9, y, 8.6f, 5.4f, 26, 12, 1); break;
                case 2: Bloom(m, 6.6f, y, 7, 5, 20, 12, -1); Bloom(m, 9.4f, y, 7.2f, 6.4f, 20, 12, 0.8f); Bloom(m, 7.8f, y, 9.6f, 7.6f, 9, 20, 0); Bloom(m, 8.4f, y, 6.4f, 4, 28, 12, 0.4f); break;
                case 3: case 5:
                    m.Dab(15, 7.5f, y, 7.5f, 8.5f, y + 4, 8.5f); int g = flag == 3 ? 23 : 44; m.Dab(g, 5, y + 3.4f, 5, 11, y + 7.4f, 11); m.Dab(flag == 3 ? 44 : 45, 6, y + 7.4f, 6, 10, y + 9, 10); break;
                case 4: m.Dab(15, 7.5f, y, 7.5f, 8.5f, y + 2, 8.5f); for (int i = 0; i < 4; i++) { float r = 3.6f - i * 0.85f; m.Dab(i % 2 == 0 ? 46 : 24, P(8, y + 2.6f + i * 2.1f, 8), P(r * 2, 2, r * 2), Quaternion.Euler(0, i * 22, 0)); } break;
                case 6: m.Dab(24, 6.2f, y, 6.2f, 9.8f, y + 6.6f, 9.8f); m.Dab(24, 9.8f, y + 2.4f, 7.2f, 11.4f, y + 4, 8.8f); m.Dab(24, 10, y + 4, 7.2f, 11.4f, y + 6, 8.8f); for (int i = 0; i < 6; i++) m.Dab(47, 5.9f + (i % 3) * 1.6f, y + 1 + i, 5.9f, 6.3f + (i % 3) * 1.6f, y + 1.4f + i, 6.3f); m.Dab(52, 7.2f, y + 6.6f, 7.2f, 8.8f, y + 7.4f, 8.8f); break;
                case 7: for (int i = 0; i < 9; i++) { float a = i * 0.7f, r = 0.6f + i * 0.2f; m.Rod(HomeArt.Swatch(i % 2 == 0 ? 23 : 44), P(8 + Mathf.Cos(a) * r, y, 8 + Mathf.Sin(a) * r), P(8 + Mathf.Cos(a) * r * 2.6f, y + 6.5f - i * 0.3f, 8 + Mathf.Sin(a) * r * 2.6f), 0.6f); } break;
            }
        }

        static void Planter(HomeMesh m, HomeDef d, int flag)
        {
            m.Bar(d.Tile, 0.3f, 0, 9, 15.7f, 5.4f, 10); m.Bar(d.Tile, 0.3f, 0, 15, 15.7f, 5.4f, 16); m.Bar(d.Tile, 0.3f, 0, 10, 1.3f, 5.4f, 15); m.Bar(d.Tile, 14.7f, 0, 10, 15.7f, 5.4f, 15); m.Dab(57, 1.3f, 0.2f, 10, 14.7f, 4.7f, 15);
            for (int i = 0; i < 7; i++) { m.Dab(i % 2 == 0 ? 23 : 44, P(2.3f + i * 1.9f, 5.3f + (i % 3) * 0.4f, 11.6f + (i % 2) * 1.8f), P(2.4f, 1.8f, 2.4f), Quaternion.Euler(i * 9, i * 40, 0)); if (i % 2 == 0) m.Dab(22, P(2.2f + i * 1.9f, 3.6f, 8.7f), P(1.3f, 3, 0.8f), Roll(i * 7 - 20)); }
            int[][] kinds = { new[] { 6, 26, 54 }, new[] { 54, 12, 20 }, new[] { 28, 9, 26 }, new[] { 12, 13, 6 } };
            var k = kinds[flag & 3];
            for (int i = 0; i < 6; i++) Bloom(m, 2.6f + i * 2.15f, 5, 11 + (i * 5 % 3) * 1.3f, 3.2f + (i * 7 % 4) * 0.7f, k[i % 3], k[i % 3] == 12 ? 14 : 12, (i % 2 == 0 ? -1 : 1) * 0.4f);
        }

        // Leaves in patches of uneven depth, so the wall shows through and the edge is ragged.
        static void Ivy(HomeMesh m, int t)
        {
            uint h = Noise.Mix((uint)(m.X * 73856093) ^ (uint)(m.Y * 19349663) ^ (uint)(m.Z * 83492791));
            bool below = m.Near(0, -1, 0, out _)?.Shape == HomeShape.Ivy;
            for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++)
            {
                uint r = Noise.Mix(h + (uint)(i * 31 + j * 977));
                if ((r & 15) < (j == 0 && !below ? 9u : j == 1 && !below ? 5u : 2u)) continue;
                float q = 0.5f + ((r >> 4) & 7) * 0.22f, dx = ((r >> 8) & 3) * 0.4f - 0.6f, dy = ((r >> 10) & 3) * 0.4f - 0.6f, s = 2.1f + ((r >> 12) & 3) * 0.25f;
                m.Tint = Color.white * (0.82f + ((r >> 16) & 7) * 0.035f);
                m.Bar(t, P(i * 4 + 2 + dx - s, j * 4 + 2 + dy - s, 16 - q), P(i * 4 + 2 + dx + s, j * 4 + 2 + dy + s, 15.95f), Roll((r >> 20 & 31) - 16), 16, -1, i + j * 4);
            }
            m.Tint = Color.white;
        }

        // ---- the fun things ---------------------------------------------------------------------------------------------------

        static void Plaque(HomeMesh m, int t, float x0, float y0, float x1, float y1) { m.Bar(t, x0 + 1, y0, 14.4f, x1 - 1, y1, 16); m.Bar(t, x0, y0 + 1, 14.6f, x1, y1 - 1, 16); }

        static void Dartboard(HomeMesh m, int t, int flag)
        {
            m.Dab(15, 1.4f, 1.4f, 14.6f, 14.6f, 14.6f, 16); m.Dab(21, 0.6f, 3.4f, 14.7f, 15.4f, 12.6f, 16); m.Dab(21, 3.4f, 0.6f, 14.7f, 12.6f, 15.4f, 16);
            m.Picture(t, 1.4f, 1.4f, 14.6f, 14.6f, 14.5f);
            if (flag == 0) return;
            var p = DartAt(flag);
            var tip = P(8 + p.x * 6.6f, 8 + p.y * 6.6f, 14.6f); var back = tip + P(0.4f, 0.9f, -4.6f);
            m.Rod(HomeArt.Swatch(2), tip, Vector3.Lerp(tip, back, 0.4f), 0.35f); m.Rod(HomeArt.Swatch(4), Vector3.Lerp(tip, back, 0.35f), Vector3.Lerp(tip, back, 0.75f), 0.7f);
            m.Dab(6, Vector3.Lerp(tip, back, 0.9f), P(2, 0.25f, 1.8f), Quaternion.Euler(12, 0, 0)); m.Dab(6, Vector3.Lerp(tip, back, 0.9f), P(0.25f, 2, 1.8f), Quaternion.Euler(12, 0, 0));
        }

        /// <summary>Where the dart of this setting (1..15) sticks, -1..1 across the board.</summary>
        public static Vector2 DartAt(int flag)
        {
            if (flag == 7) return Vector2.zero;   // bull's eye
            uint h = Noise.Mix((uint)flag * 2654435761u);
            float a = (h & 1023) / 1023f * Mathf.PI * 2f, r = flag == 13 ? 0.79f : flag == 4 ? 0.48f : 0.2f + ((h >> 10) & 255) / 255f * 0.62f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        static readonly int[] DartOrder = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };
        public static string DartScore(int flag)
        {
            var p = DartAt(flag); float r = p.magnitude * 6.6f / 6.6f * 32f;   // the board picture is 32 px from middle to edge
            if (r < 2.1f) return "Bull's eye! 50";
            if (r < 4.3f) return "25";
            float a = Mathf.Atan2(p.x, p.y) / (Mathf.PI * 2f) * 20f + 0.5f;
            int n = DartOrder[((Mathf.FloorToInt(a) % 20) + 20) % 20];
            return Mathf.Abs(r - 15f) < 1.7f ? "Triple " + n + "!" : Mathf.Abs(r - 25f) < 1.7f ? "Double " + n + "!" : n.ToString();
        }

        public const int StatuePoses = 4;
        static void Statue(HomeMesh m, int flag)
        {
            const int skin = 23, hat = 6, coat = 8;
            m.Bar(HomeArt.Sheet(HomeTile.Polished), 3, 0, 3, 13, 1.6f, 13);
            m.Dab(57, 5, 1.6f, 4.6f, 7.6f, 3, 9); m.Dab(57, 8.4f, 1.6f, 4.6f, 11, 3, 9);
            m.Dab(coat, 4.8f, 3, 5.4f, 11.2f, 8.6f, 10.6f); m.Dab(16, 4.6f, 4.6f, 5.2f, 11.4f, 5.6f, 10.8f); m.Dab(4, 7.3f, 4.5f, 4.9f, 8.7f, 5.7f, 5.4f);
            m.Dab(skin, 4.8f, 8.6f, 5, 11.2f, 13, 11); m.Dab(24, 7.1f, 10, 3.6f, 8.9f, 11.4f, 5.2f); m.Dab(25, 5.6f, 11.2f, 4.7f, 6.9f, 12.2f, 5.2f); m.Dab(25, 9.1f, 11.2f, 4.7f, 10.4f, 12.2f, 5.2f); m.Dab(21, 6.1f, 11.4f, 4.6f, 6.6f, 12, 5.1f); m.Dab(21, 9.4f, 11.4f, 4.6f, 9.9f, 12, 5.1f);
            m.Dab(3, 5.6f, 7.6f, 4.4f, 10.4f, 9.6f, 5.4f); m.Dab(3, 6.4f, 6.4f, 4.5f, 9.6f, 7.6f, 5.3f);   // a beard, of sorts
            m.Dab(skin, P(3.2f, 11, 8.4f), P(4, 1.8f, 0.8f), Roll(-16)); m.Dab(skin, P(12.8f, 11, 8.4f), P(4, 1.8f, 0.8f), Roll(16));
            m.Dab(hat, 4.4f, 13, 4.6f, 11.6f, 14.2f, 11.4f); m.Dab(hat, 5.4f, 14.2f, 5.6f, 10.6f, 16.4f, 10.4f); m.Dab(hat, 6.4f, 16.4f, 6.6f, 9.6f, 18.4f, 9.6f); m.Dab(hat, P(8.3f, 19.2f, 8.4f), P(1.8f, 2.4f, 1.8f), Roll(-14));
            m.Dab(coat, 3, 4.4f, 6.4f, 4.8f, 8.2f, 9.4f);
            switch (flag % StatuePoses)
            {
                case 0: m.Dab(coat, P(12.6f, 9, 7.8f), P(1.8f, 4.6f, 2.4f), Roll(-30)); m.Dab(skin, 13.2f, 10.8f, 6.8f, 15, 12.6f, 8.8f); break;   // waving
                case 1: m.Dab(coat, 11.2f, 4.6f, 4.4f, 13, 6.4f, 9.4f); m.Rod(HomeArt.Swatch(17), P(12, 5, 4), P(12, 14, -5), 0.6f); m.Rod(HomeArt.Swatch(3), P(12, 14, -5), P(12, 2.5f, -5), 0.18f); m.Dab(31, 11.6f, 0.9f, -5.6f, 12.4f, 2.5f, -4.4f); break;   // fishing
                case 2: m.Dab(coat, 11.2f, 4.6f, 4.4f, 13, 6.4f, 9.4f); m.Bar(Iron, 11, 6.4f, 1.8f, 13, 6.9f, 5); m.Glow = true; m.Dab(37, 11.2f, 4, 1.8f, 12.8f, 6.4f, 3.4f); m.Glow = false; m.Bar(Iron, 11, 3.4f, 1.6f, 13, 4, 3.6f); break;   // with a lantern
                default: m.Dab(coat, 11.2f, 4.6f, 4.4f, 13, 6.4f, 9.4f); Bloom(m, 12, 5.6f, 3.8f, 5, 54, 12, 0); break;   // with a daisy
            }
        }

        // ---- boxes for bumping into (solid) and aiming at -----------------------------------------------------------------------

        static readonly HomeMesh probe = new HomeMesh { InWorld = true };

        /// <summary>The boxes of a piece in world space.</summary>
        public static void Boxes(ushort state, int x, int y, int z, List<Bounds> into, bool solid)
        {
            var d = HomeBlocks.Def(state);
            if (d == null) { into.Add(new Bounds(P(x + 0.5f, y + 0.5f, z + 0.5f), Vector3.one)); return; }
            var m = probe;
            m.InWorld = VoxelWorld.Instance != null;
            m.At(x, y, z, HomeBlocks.RotOf(state));
            int flag = HomeBlocks.FlagOf(state);
            void B(float x0, float y0, float z0, float x1, float y1, float z1)
            {
                Vector3 a = P(x0 - 8, y0, z0 - 8) / 16f, b = P(x1 - 8, y1, z1 - 8) / 16f;
                for (int i = 0; i < m.Rot; i++) { a = P(a.z, a.y, -a.x); b = P(b.z, b.y, -b.x); }
                var o = P(x + 0.5f, y, z + 0.5f);
                var box = new Bounds(); box.SetMinMax(o + Vector3.Min(a, b), o + Vector3.Max(a, b)); into.Add(box);
            }
            switch (d.Shape)
            {
                case HomeShape.Slab: if (flag == 2) goto default; B(0, flag == 1 ? 8 : 0, 0, 16, flag == 1 ? 16 : 8, 16); return;
                case HomeShape.Stairs:
                {
                    bool down = (flag & 1) != 0; float h = down ? 0 : 8;
                    B(0, 8 - h, 0, 16, 16 - h, 16);
                    int q = StairQuarters(m, flag);
                    for (int i = 0; i < 4; i++) if ((q & (1 << i)) != 0) B((i & 1) * 8, h, (i >> 1) * 8, (i & 1) * 8 + 8, h + 8, (i >> 1) * 8 + 8);
                    return;
                }
                case HomeShape.Roof:
                {
                    RoofHeights(m, out float a, out float b, out float c, out float e);
                    float Under(float top) => d.Kind == 0 ? 0 : Mathf.Max(0, top - 9);   // straw and hides are thin: you can stand below them
                    if (d.Kind == 2 && (flag & 2) != 0)
                    {
                        bool left = a == 0 && c == 0, right = a == 0 && e == 0;
                        for (int i = 0; i < 16; i++)
                        {
                            float x0 = i % 4 * 4, z0 = i / 4 * 4, top = GoblinShapes.SteepHeight(x0 + 2, z0 + 2, (flag & 1) != 0, left, right) + 4;
                            if (top > 0 && top - 10 < 16) B(x0, Mathf.Max(0, top - 10), z0, x0 + 4, Mathf.Min(16, top), z0 + 4);
                        }
                        return;
                    }
                    for (int i = 0; i < 4; i++)   // four steps up the slope
                        for (int j = 0; j < 4; j++)
                        {
                            float u = (j + 0.5f) / 4f, v = (i + 0.5f) / 4f, h;
                            if (a == b && c == e) { if (j > 0) break; h = 16 * (i + 1) / 4f; B(0, Under(h), i * 4, 16, h, i * 4 + 4); break; }
                            bool main = c == 0 && e == 16 || b == 16 && a == 0;
                            h = main ? (v > u ? a + (c - a) * (v - u) + (e - a) * u : a + (b - a) * (u - v) + (e - a) * v) : (u + v > 1 ? e + (c - e) * (1 - u) + (b - e) * (1 - v) : a + (b - a) * u + (c - a) * v);
                            h = Mathf.Clamp(h + 2, 1, 16);
                            B(j * 4, Under(h), i * 4, j * 4 + 4, h, i * 4 + 4);
                        }
                    return;
                }
                case HomeShape.Ridge: B(0, 0, 0, 16, 4, 16); B(0, 4, 4, 16, 8, 12); return;
                case HomeShape.Post: m.Rot = 0; if (flag == 0) B(5, 0, 5, 11, 16, 11); else if (flag == 1) B(0, 5, 5, 16, 11, 11); else B(5, 5, 0, 11, 11, 16); return;
                case HomeShape.Fence: case HomeShape.Wall:
                {
                    m.Rot = 0; float w = d.Shape == HomeShape.Wall ? 4 : 6, h = 16;
                    B(w, 0, w, 16 - w, h, 16 - w);
                    if (Joins(m, 1, 0)) B(16 - w, 0, 6, 16, h, 10); if (Joins(m, -1, 0)) B(0, 0, 6, w, h, 10); if (Joins(m, 0, 1)) B(6, 0, 16 - w, 10, h, 16); if (Joins(m, 0, -1)) B(6, 0, 0, 10, h, w);
                    return;
                }
                case HomeShape.Gate: if ((flag & 1) != 0) { B(0, 0, 6, 2, 16, 14); B(14, 0, 6, 16, 16, 14); } else B(0, 0, 6, 16, 16, 10); return;
                case HomeShape.Door: if ((flag & 2) == 0) B(0, 0, 6.5f, 16, 16, 9.5f); else if ((flag & 4) != 0) B(12.5f, 0, 0, 16, 16, 16); else B(0, 0, 0, 3.5f, 16, 16); return;
                case HomeShape.Window: case HomeShape.Screen: B(0, 0, 5.6f, 16, 16, 10.4f); return;
                case HomeShape.Arch:
                {
                    bool l = m.Opaque(-1, 0, 0), r = m.Opaque(1, 0, 0);
                    B(0, 14, 0, 16, 16, 16);
                    if (l && r) { B(0, 0, 0, 1.5f, 14, 16); B(14.5f, 0, 0, 16, 14, 16); B(0, 8, 0, 3, 14, 16); B(13, 8, 0, 16, 14, 16); }
                    else if (l) { B(0, 0, 0, 2.5f, 14, 16); B(0, 9, 0, 6, 14, 16); } else { B(13.5f, 0, 0, 16, 14, 16); B(10, 9, 0, 16, 14, 16); }
                    return;
                }
                case HomeShape.Pillar: B(3, 0, 3, 13, 16, 13); return;
                case HomeShape.Chimney: if (d.Kind == 2) B(4, 0, 4, 12, 14, 12); else B(1, 0, 1, 15, 16, 15); return;
                case HomeShape.Hearth: if (d.Kind != 1) goto default; B(1, 0, 1, 15, 3.4f, 15); if (!solid) B(4, 3.4f, 4, 12, 10, 12); return;
                case HomeShape.Tuft: B(1, 0, 1, 15, 9, 15); return;
                case HomeShape.CrookedPost: B(4.5f, 0, 4.5f, 11.5f, 16, 11.5f); return;
                case HomeShape.Bones: B(2, 0, 2, 14, 6, 14); return;
                case HomeShape.Junk: B(2, 2, 4, 14, 16, 12); return;
                case HomeShape.SkullPole: B(5, 0, 5, 11, 16, 11); return;
                case HomeShape.ZipAnchor: B(0, 0, 4, 16, 16, 12); return;
                case HomeShape.GlassTank: B(1, 0, 1, 15, 16, 15); return;
                case HomeShape.Table: B(0, 13.8f, 0, 16, 16, 16); if (!solid) B(1, 0, 1, 15, 13.8f, 15); else B(3, 0, 3, 13, 13.8f, 13); return;
                case HomeShape.Chair: B(2.5f, 0, 2.5f, 13.5f, 8.8f, 13.5f); B(2.5f, 8.8f, 11.7f, 13.5f, 16, 13.5f); return;
                case HomeShape.Armchair: B(0, 0, 1.4f, 16, 8, 15.5f); B(0, 8, 11.4f, 16, 16, 15.5f); return;
                case HomeShape.Bed: B(0, 0, 0, 16, 8.4f, 16); return;
                case HomeShape.Barrel: B(1.5f, 0, 1.5f, 14.5f, 16, 14.5f); return;
                case HomeShape.GoblinStatue: B(3, 0, 3, 13, 16, 13); return;
                case HomeShape.Skep: B(2, 0, 2, 14, 15, 14); return;
                case HomeShape.Planter: B(0, 0, 9, 16, solid ? 5.4f : 10, 16); return;
                // the rest you walk through: only for aiming
                case HomeShape.Brace: B(6, 0, 10, 10, 8, 16); B(6, 6, 5, 10, 12, 12); B(6, 10, 0, 10, 16, 8); return;
                case HomeShape.Shutter: if ((flag & 1) != 0) { B(-7.5f, 0, 14, 0.4f, 16, 16); B(15.6f, 0, 14, 23.5f, 16, 16); } else B(0, 0, 14, 16, 16, 16); return;
                case HomeShape.Ladder: B(1, 0, 13, 15, 16, 16); return;
                case HomeShape.Shelf: B(0, 3, 8.6f, 16, flag == 0 ? 8.2f : 14, 16); return;
                case HomeShape.Curtain: B(0, 0, 13, 16, 16, 15.2f); return;
                case HomeShape.Rug: case HomeShape.Mat: B(0.5f, 0, 0.5f, 15.5f, 1, 15.5f); return;
                case HomeShape.BearRug: B(1, 0, 0, 15, 1.4f, 16); B(4.6f, 0, -7, 11.4f, 5, 0); return;
                case HomeShape.Painting: B(0.6f, 0.6f, 14.4f, 15.4f, 15.4f, 16); return;
                case HomeShape.Chandelier: B(1, 2, 1, 15, 10, 15); B(6.5f, 10, 6.5f, 9.5f, 16, 9.5f); return;
                case HomeShape.Candles: B(3, 0, 3, 13, 10, 13); return;
                case HomeShape.WallLantern: if (flag == 1) B(5, 3, 5, 11, 16, 11); else B(5, 3, 6, 11, 15.6f, 16); return;
                case HomeShape.Pot: B(4, 0, 4, 12, flag == 0 ? 6.5f : 13, 12); return;
                case HomeShape.Ivy: B(0, 0, 14.4f, 16, 16, 16); return;
                case HomeShape.Weathervane: B(5.5f, 0, 5.5f, 10.5f, 16, 10.5f); return;
                case HomeShape.Fish: B(1, 4, 12, 15, 12, 16); return;
                case HomeShape.GoblinHead: B(2.5f, 1.5f, 8, 13.5f, 14.5f, 16); return;
                case HomeShape.Duck: B(4.4f, 0, 2, 11.6f, 9.4f, 13.8f); return;
                case HomeShape.Dartboard: B(0.6f, 0.6f, 14, 15.4f, 15.4f, 16); return;
                case HomeShape.Clock: B(3, 0, 12, 13, 16, 16); return;
                default: B(0, 0, 0, 16, 16, 16); return;
            }
        }
    }
}
