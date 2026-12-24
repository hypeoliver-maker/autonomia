using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Block atlas tiles of the windmill, the three charging tables and the advanced quarry: plain 32 px panels. A charging
    /// table shows its tier by the colour of its coils (copper, steel blue, gold) and by one, two or three marks on its sides.
    /// </summary>
    public static class WindChargeArt
    {
        const int N = BlockAtlas.Size;

        static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static void PaintInto(Color32[] pixels)
        {
            var art = new Color32[N, N];   // from the upper left
            int width = N * BlockInfo.TileCount;

            void Rect(int x, int y, int w, int h, int rgb)
            {
                for (int j = y; j < y + h; j++)
                    for (int i = x; i < x + w; i++) art[i, j] = Hex(rgb);
            }
            void Panel(int body, int light, int dark)
            {
                Rect(0, 0, N, N, dark);
                Rect(1, 1, 30, 30, light);
                Rect(2, 2, 29, 29, body);
                for (int x = 3; x <= 27; x += 24)
                    for (int y = 3; y <= 27; y += 24) { Rect(x, y, 2, 2, dark); Rect(x, y, 1, 1, light); }
            }
            void Ring(float outer, float inner, int rgb)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = x - 15.5f, dy = y - 15.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d <= outer && d >= inner) art[x, y] = Hex(rgb);
                    }
            }
            void Done(int tile)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        Color c = art[x, y];
                        float grain = 0.95f + 0.09f * BlockAtlas.Hash(x, y, 977 + tile);
                        c.r *= grain; c.g *= grain; c.b *= grain; c.a = 1f;
                        pixels[(N - y - 1) * width + tile * N + x] = c;
                    }
            }

            // ---- windmill: refined iron with bronze ----
            const int Iron = 0x687ea0, IronLight = 0x99b0d1, IronDark = 0x26344d, Bronze = 0xc38838, BronzeLight = 0xe1ac56, BronzeDark = 0x63401b;
            int w = BlockInfo.WindmillTileStart;
            Panel(Iron, IronLight, IronDark);                               // lid: the mast's foot plate
            Ring(10f, 7f, Bronze); Ring(7f, 0f, IronDark); Ring(3.5f, 0f, IronLight);
            Done(w);
            Panel(Iron, IronLight, IronDark);                               // side: vents
            for (int y = 8; y <= 20; y += 4) { Rect(7, y, 18, 2, IronDark); Rect(7, y + 2, 18, 1, IronLight); }
            Rect(2, 24, 29, 3, Bronze); Rect(2, 24, 29, 1, BronzeLight);
            Done(w + 1);
            Panel(Iron, IronLight, IronDark);                               // front: the bearing the turbine sits on
            Ring(12f, 9f, Bronze); Ring(12f, 11f, BronzeDark); Ring(9f, 6f, IronDark); Ring(6f, 0f, BronzeLight); Ring(2.5f, 0f, BronzeDark);
            Done(w + 2);

            // ---- charging tables ----
            int[] coil = { 0xd66a38, 0x8fb4c8, 0xffc539, 0xb9c4da }, coilDark = { 0x793020, 0x41607a, 0x955015, 0x5e52b0 }, body = { 0x5d5048, 0x4a5662, 0x55492f, 0x464a68 };
            for (int tier = 0; tier < 4; tier++)   // the fourth is titanium (Tier3/Titanium.cs)
            {
                int t = tier == 3 ? BlockInfo.TitaniumChargerTile : BlockInfo.ChargerTileStart + tier * 2;
                Panel(body[tier], coil[tier], 0x161b20);                     // lid: the coil you stand on
                Ring(13f, 11.5f, coil[tier]); Ring(11.5f, 10f, coilDark[tier]);
                Ring(9f, 7.5f, coil[tier]); Ring(7.5f, 6f, coilDark[tier]);
                Ring(4.5f, 0f, 0x161b20);
                Rect(16, 11, 3, 4, 0xfff6d7); Rect(14, 14, 5, 3, 0xfff6d7); Rect(14, 17, 3, 4, 0xfff6d7);   // the bolt
                Done(t);
                Panel(body[tier], coil[tier], 0x161b20);                     // side: cells, and the tier in marks
                for (int i = 0; i < 3; i++)
                {
                    int x = 6 + i * 7;
                    Rect(x, 9, 6, 14, 0x161b20); Rect(x + 1, 11, 4, 11, 0x3f8f5a); Rect(x + 1, 11, 1, 11, 0x7cc68a); Rect(x + 2, 8, 2, 1, coil[tier]);
                }
                for (int i = 0; i <= tier; i++) Rect(14 - tier * 3 + i * 6, 25, 4, 3, coil[tier]);
                Done(t + 1);
            }

            // ---- advanced quarry: carbon-dark steel with gold ----
            const int Steel = 0x3a4147, SteelLight = 0x7b868c, Gold = 0xdc9020, GoldLight = 0xffdb6b;
            int q = BlockInfo.AdvancedQuarryTileStart;
            Panel(Steel, SteelLight, 0x12161a);
            Ring(11f, 8f, Gold); Ring(8f, 0f, 0x12161a); Ring(4f, 0f, 0x4f8fe0);
            Done(q);
            Panel(Steel, SteelLight, 0x12161a);
            Rect(2, 7, 29, 4, Gold); Rect(2, 7, 29, 1, GoldLight);
            for (int x = 6; x <= 22; x += 8) Rect(x, 15, 4, 11, 0x12161a);
            Done(q + 1);
            Panel(Steel, SteelLight, 0x12161a);                              // front: screen and hazard stripes
            Rect(6, 5, 20, 12, 0x12161a); Rect(7, 6, 18, 10, 0x1c3f66);
            for (int i = 0; i < 8; i++) Rect(8 + i * 2, 14 - (i * 5 % 7), 1, 1 + i * 5 % 7, 0x7fc4ff);
            for (int x = 2; x < 30; x++)
                for (int y = 21; y < 27; y++) art[x, y] = Hex((x + y) % 8 < 4 ? Gold : 0x12161a);
            Done(q + 2);
        }
    }
}
