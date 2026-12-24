using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The 3D look of the farm: ridges on tilled soil, and a small model for each crop in each growth stage, built from
    /// bent leaves, thin stalks and little boxes in the materials of the crop's sheet (Farming/FarmArt.cs). Two rows of plants
    /// stand in a block, on the two ridges of the soil below. Every spot turns and sizes its plants a little differently, from
    /// the block position only. A ripe crop is 250 to 400 vertices, a sprout under 130.
    /// </summary>
    public static partial class ChunkMesher
    {
        // The ridges run along z, centred at these x. Crops stand on them.
        const float RowA = 0.25f, RowB = 0.75f, RidgeHigh = 0.075f;

        // The plant being drawn (the mesher runs on one thread).
        [System.ThreadStatic] static int cropTile;
        [System.ThreadStatic] static float cropTileW, cropPad;
        [System.ThreadStatic] static Vector3 cropCell;
        [System.ThreadStatic] static uint cropHash;

        /// <summary>The next random number 0..1 of this plant.</summary>
        static float Roll() { cropHash = Noise.Mix(cropHash + 0x9E3779B9u); return ((cropHash >> 6) & 0xFFFF) / 65535f; }
        static float Roll(float lo, float hi) => lo + (hi - lo) * Roll();

        static byte Lit(float shade) => (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);

        static void CropVertex(Vector3 p, FarmArt.Swatch part, float u, float v, float shade)
        {
            var a = FarmArt.Area(part);
            const float edge = 0.04f;   // stay inside the swatch
            u = a.x + a.width * Mathf.Lerp(edge, 1f - edge, u);
            v = a.y + a.height * Mathf.Lerp(edge, 1f - edge, v);
            Verts.Add(cropCell + p);
            Uvs.Add(new Vector2((cropTile + Mathf.Clamp(u, cropPad, 1f - cropPad)) * cropTileW, Mathf.Clamp(v, cropPad, 1f - cropPad)));
            byte s = Lit(shade);
            Colors.Add(new Color32(s, s, s, 255));
        }

        static void CropQuad(int start)
        {
            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
            Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
        }

        /// <summary>One stretch of a leaf, seen from both sides: from a (width wa) to b (width wb).</summary>
        static void Blade(Vector3 a, Vector3 b, Vector3 across, float wa, float wb, float va, float vb, float sa, float sb, FarmArt.Swatch part)
        {
            Vector3 a0 = a - across * wa * 0.5f, a1 = a + across * wa * 0.5f, b0 = b - across * wb * 0.5f, b1 = b + across * wb * 0.5f;
            int n = Verts.Count;
            CropVertex(a0, part, 0f, va, sa); CropVertex(b0, part, 0f, vb, sb); CropVertex(b1, part, 1f, vb, sb); CropVertex(a1, part, 1f, va, sa);
            CropQuad(n);
            n += 4;
            const float under = 0.74f;
            CropVertex(a1, part, 1f, va, sa * under); CropVertex(b1, part, 1f, vb, sb * under); CropVertex(b0, part, 0f, vb, sb * under); CropVertex(a0, part, 0f, va, sa * under);
            CropQuad(n);
        }

        /// <summary>A leaf that rises from its root to a bend and then bows over to its tip (16 vertices).</summary>
        static void Leaf(Vector3 root, float yaw, float reach, float rise, float droop, float width, FarmArt.Swatch part, float bend = 0.55f)
        {
            Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)), across = new Vector3(-dir.z, 0f, dir.x);
            Vector3 mid = root + dir * (reach * bend) + Vector3.up * rise, tip = root + dir * reach + Vector3.up * (rise - droop);
            Blade(root, mid, across, width * 0.3f, width, 0f, 0.6f, 0.62f, 0.95f, part);
            Blade(mid, tip, across, width, width * 0.28f, 0.6f, 1f, 0.95f, 1f, part);
        }

        /// <summary>A straight pointed blade, like young grass (8 vertices).</summary>
        static void Spike(Vector3 root, float yaw, float lean, float tall, float width, FarmArt.Swatch part)
        {
            Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)), across = new Vector3(-dir.z, 0f, dir.x);
            Blade(root, root + dir * lean + Vector3.up * tall, across, width, width * 0.2f, 0f, 1f, 0.66f, 1f, part);
        }

        /// <summary>A square post from a to b, w wide at a and wb at b; with a cap it also closes the top.</summary>
        static void Post(Vector3 a, Vector3 b, float w, float wb, FarmArt.Swatch part, bool cap, float low = 0.7f)
        {
            float ha = w * 0.5f, hb = wb * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                // corners of this side, going round
                float x0 = side == 0 || side == 3 ? 1f : -1f, z0 = side < 2 ? 1f : -1f;
                float x1 = side == 0 || side == 1 ? -1f : 1f, z1 = side == 0 || side == 3 ? 1f : -1f;
                float s = side == 0 ? 0.86f : side == 1 ? 0.78f : side == 2 ? 0.82f : 0.92f;
                int n = Verts.Count;
                CropVertex(a + new Vector3(x0 * ha, 0f, z0 * ha), part, 0f, 0f, s * low);
                CropVertex(b + new Vector3(x0 * hb, 0f, z0 * hb), part, 0f, 1f, s);
                CropVertex(b + new Vector3(x1 * hb, 0f, z1 * hb), part, 1f, 1f, s);
                CropVertex(a + new Vector3(x1 * ha, 0f, z1 * ha), part, 1f, 0f, s * low);
                CropQuad(n);
            }
            if (!cap) return;
            int t = Verts.Count;
            CropVertex(b + new Vector3(-hb, 0f, -hb), part, 0.2f, 0.7f, 1f); CropVertex(b + new Vector3(-hb, 0f, hb), part, 0.2f, 1f, 1f);
            CropVertex(b + new Vector3(hb, 0f, hb), part, 0.8f, 1f, 1f); CropVertex(b + new Vector3(hb, 0f, -hb), part, 0.8f, 0.7f, 1f);
            CropQuad(t);
        }

        // ---- the crops --------------------------------------------------------------------------------------

        static void AddCrop(BlockType type, int x, int y, int z, float tileW, float pad)
        {
            cropTile = BlockInfo.Tile(type, 0);
            cropTileW = tileW; cropPad = pad;
            cropCell = new Vector3(x, y, z);
            cropHash = Noise.Mix(unchecked((uint)x * 73856093u ^ (uint)y * 19349663u ^ (uint)z * 83492791u ^ 0x3C6EF372u));
            int stage = Crops.Stage(type);
            switch (Crops.Kind(type))
            {
                case CropKind.Beetroot: Four(Beetroot, stage); break;
                case CropKind.Onion: Four(Onion, stage); break;
                case CropKind.Kale: Two(Kale, stage); break;
                case CropKind.Beans: Two(Beans, stage); break;
                default: Wheat(stage); break;
            }
        }

        // Four small plants, two on each ridge.
        static void Four(System.Action<Vector3, int> plant, int stage)
        {
            for (int i = 0; i < 4; i++)
                plant(new Vector3((i & 1) == 0 ? RowA : RowB, 0f, ((i & 2) == 0 ? 0.25f : 0.75f)) + new Vector3(Roll(-0.03f, 0.03f), 0f, Roll(-0.07f, 0.07f)), stage);
        }

        // Two big plants, one on each ridge, across from each other.
        static void Two(System.Action<Vector3, int> plant, int stage)
        {
            bool turned = Roll() < 0.5f;
            plant(new Vector3(RowA, 0f, turned ? 0.72f : 0.28f) + new Vector3(Roll(-0.02f, 0.02f), 0f, Roll(-0.05f, 0.05f)), stage);
            plant(new Vector3(RowB, 0f, turned ? 0.28f : 0.72f) + new Vector3(Roll(-0.02f, 0.02f), 0f, Roll(-0.05f, 0.05f)), stage);
        }

        const float Turn = Mathf.PI * 2f;

        static void Beetroot(Vector3 at, int stage)
        {
            float yaw = Roll() * Turn;
            float low = stage == 3 ? 0.17f : RidgeHigh - 0.01f;
            if (stage == 3)
            {
                // The top of the beet sits proud of the soil.
                float w = Roll(0.19f, 0.23f);
                Post(at, at + Vector3.up * 0.13f, w, w, FarmArt.Swatch.Fruit, true);
                Post(at + Vector3.up * 0.13f, at + Vector3.up * 0.185f, w * 0.62f, w * 0.42f, FarmArt.Swatch.Accent, true, 0.9f);
            }
            int leaves = stage == 1 ? 2 : 3;
            for (int i = 0; i < leaves; i++)
            {
                float a = yaw + Turn * i / leaves + Roll(-0.3f, 0.3f);
                if (stage == 1) Leaf(at + Vector3.up * low, a, 0.11f, 0.09f, 0.01f, 0.075f, FarmArt.Swatch.Young);
                else if (stage == 2) Leaf(at + Vector3.up * low, a, Roll(0.17f, 0.21f), Roll(0.18f, 0.24f), 0.04f, 0.13f, FarmArt.Swatch.Young);
                else Leaf(at + Vector3.up * low, a, Roll(0.22f, 0.27f), Roll(0.25f, 0.34f), Roll(0.05f, 0.10f), 0.17f, FarmArt.Swatch.Leaf);
            }
        }

        static void Onion(Vector3 at, int stage)
        {
            float yaw = Roll() * Turn;
            float low = RidgeHigh - 0.02f;
            if (stage >= 2)
            {
                float w = stage == 3 ? Roll(0.17f, 0.20f) : 0.10f, top = stage == 3 ? 0.17f : 0.115f;
                Post(at, at + Vector3.up * top, w, w, stage == 3 ? FarmArt.Swatch.Fruit : FarmArt.Swatch.Accent, true);
                Post(at + Vector3.up * top, at + Vector3.up * (top + 0.06f), w * 0.6f, w * 0.3f, FarmArt.Swatch.Accent, false, 0.95f);
                low = top + 0.03f;
            }
            // Hollow green tubes, straight at first; when the onion is ripe their ends fall over.
            int tubes = stage == 1 ? 2 : 3;
            for (int i = 0; i < tubes; i++)
            {
                float a = yaw + Turn * i / tubes + Roll(-0.4f, 0.4f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 root = at + Vector3.up * low + dir * 0.012f;
                if (stage == 1) Spike(root, a, 0.03f, Roll(0.13f, 0.19f), 0.035f, FarmArt.Swatch.Young);
                else if (stage == 2) Post(root, root + dir * 0.05f + Vector3.up * Roll(0.24f, 0.32f), 0.038f, 0.012f, FarmArt.Swatch.Young, false);
                else Leaf(root, a, Roll(0.17f, 0.24f), Roll(0.30f, 0.40f), Roll(0.06f, 0.14f), 0.055f, FarmArt.Swatch.Leaf, 0.35f);
            }
        }

        static void Kale(Vector3 at, int stage)
        {
            float yaw = Roll() * Turn;
            if (stage == 1)
            {
                for (int i = 0; i < 4; i++) Leaf(at + Vector3.up * 0.06f, yaw + Turn * i / 4f, 0.13f, 0.075f, 0.015f, 0.095f, FarmArt.Swatch.Young);
                return;
            }
            // A thick pale stem with a ring of wide, curly leaves hanging out, and younger ones standing up in the middle.
            float tall = stage == 2 ? 0.16f : 0.30f;
            Post(at, at + Vector3.up * tall, 0.065f, 0.045f, FarmArt.Swatch.Stem, false);
            int ring = stage == 2 ? 4 : 5;
            for (int i = 0; i < ring; i++)
            {
                float a = yaw + Turn * i / ring + Roll(-0.2f, 0.2f);
                float from = tall * (stage == 2 ? 0.55f : i % 2 == 0 ? 0.45f : 0.72f);
                if (stage == 2) Leaf(at + Vector3.up * from, a, Roll(0.19f, 0.23f), Roll(0.13f, 0.17f), 0.05f, 0.18f, FarmArt.Swatch.Young);
                else Leaf(at + Vector3.up * from, a, Roll(0.27f, 0.32f), Roll(0.17f, 0.23f), Roll(0.08f, 0.13f), 0.25f, FarmArt.Swatch.Leaf);
            }
            int heart = stage == 2 ? 2 : 3;
            for (int i = 0; i < heart; i++)
                Leaf(at + Vector3.up * (tall - 0.03f), yaw + 0.6f + Turn * i / heart, stage == 2 ? 0.08f : 0.14f, stage == 2 ? 0.14f : 0.24f, 0.02f,
                     stage == 2 ? 0.11f : 0.17f, FarmArt.Swatch.Young);
        }

        static void Beans(Vector3 at, int stage)
        {
            float yaw = Roll() * Turn;
            if (stage == 1)
            {
                // Two round seed leaves on a hooked stem.
                Post(at, at + Vector3.up * 0.15f, 0.03f, 0.022f, FarmArt.Swatch.Stem, false);
                for (int i = 0; i < 2; i++) Leaf(at + Vector3.up * 0.145f, yaw + Turn * i / 2f, 0.12f, 0.03f, 0.02f, 0.10f, FarmArt.Swatch.Young);
                return;
            }
            float tall = stage == 2 ? 0.34f : 0.56f;
            Vector3 top = at + new Vector3(Roll(-0.04f, 0.04f), tall, Roll(-0.04f, 0.04f));
            Post(at, top, 0.036f, 0.022f, FarmArt.Swatch.Stem, false);
            int leaves = stage == 2 ? 5 : 7;
            for (int i = 0; i < leaves; i++)
            {
                // leaves climb round the stem, smaller toward the top
                float up = (i + 1f) / leaves, a = yaw + i * 2.4f;
                Vector3 root = Vector3.Lerp(at, top, 0.25f + 0.75f * up);
                float size = Mathf.Lerp(1f, 0.7f, up) * (stage == 2 ? 0.85f : 1f);
                Leaf(root, a, 0.21f * size, 0.06f * size + 0.03f * up, 0.05f * size, 0.17f * size, stage == 2 ? FarmArt.Swatch.Young : FarmArt.Swatch.Leaf);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = yaw + 1.2f + i * 2.1f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 root = Vector3.Lerp(at, top, 0.5f + 0.18f * i) + dir * (stage == 2 ? 0.07f : 0.09f);
                if (stage == 2) { if (i < 2) Post(root, root + Vector3.up * 0.045f, 0.05f, 0.035f, i == 0 ? FarmArt.Swatch.Accent : FarmArt.Swatch.Accent2, true, 0.95f); }   // flowers
                else Post(root + dir * 0.015f - Vector3.up * Roll(0.19f, 0.24f), root, 0.032f, 0.046f, FarmArt.Swatch.Fruit, true, 0.9f);   // hanging pods
            }
        }

        static void Wheat(int stage)
        {
            // Stalks in two loose rows. Green blades, then green stalks, then golden ears that nod a little.
            int stalks = stage == 1 ? 8 : 9;
            float nod = Roll() * Turn;
            for (int i = 0; i < stalks; i++)
            {
                Vector3 at = new Vector3(((i & 1) == 0 ? RowA : RowB) + Roll(-0.08f, 0.08f), 0f, (i + 0.5f) / stalks + Roll(-0.05f, 0.05f));
                float yaw = Roll() * Turn;
                if (stage == 1) { Spike(at, yaw, Roll(0.02f, 0.06f), Roll(0.20f, 0.32f), 0.045f, FarmArt.Swatch.Young); continue; }
                float a = nod + Roll(-0.7f, 0.7f), lean = stage == 2 ? 0.03f : 0.055f;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float tall = stage == 2 ? Roll(0.42f, 0.56f) : Roll(0.56f, 0.70f);
                Vector3 top = at + way * lean + Vector3.up * tall;
                Post(at, top, 0.03f, 0.022f, stage == 2 ? FarmArt.Swatch.Accent : FarmArt.Swatch.Stem, false);
                Spike(at + Vector3.up * tall * 0.3f, yaw, 0.13f, tall * 0.42f, 0.04f, stage == 2 ? FarmArt.Swatch.Young : FarmArt.Swatch.Leaf);
                if (stage == 2) Post(top, top + way * 0.02f + Vector3.up * 0.10f, 0.036f, 0.02f, FarmArt.Swatch.Young, true, 0.95f);   // the ear, still in its sheath
                else Post(top, top + way * 0.045f + Vector3.up * Roll(0.17f, 0.22f), 0.072f, 0.045f, FarmArt.Swatch.Fruit, true, 0.92f);
            }
        }

        // ---- tilled soil --------------------------------------------------------------------------------------

        /// <summary>Two rounded ridges on top of a block of tilled soil (the block itself is drawn as a normal cube).</summary>
        static void AddFurrows(Chunk c, Around world, int x, int y, int z, float tileW, float pad)
        {
            if (y + 1 >= Chunk.H || BlockInfo.IsOpaque(Neighbour(c, world, x, y + 1, z))) return;
            int depth = DepthAt(c, x, y + 1, z);
            Color32 lit = FaceColour(c, BlockType.TilledSoil, 0, x, y, z, y + 1, depth);
            Color32 slopeA = Darker(lit, 0.90f), slopeB = Darker(lit, 0.74f), end = Darker(lit, 0.68f);
            int tile = BlockInfo.Tile(BlockType.TilledSoil, 0);
            const float foot = 0.20f, crown = 0.115f;
            bool south = Neighbour(c, world, x, y, z - 1) != BlockType.TilledSoil, north = Neighbour(c, world, x, y, z + 1) != BlockType.TilledSoil;
            float z0 = south ? 0.05f : 0f, z1 = north ? 0.95f : 1f;
            for (int r = 0; r < 2; r++)
            {
                float m = r == 0 ? RowA : RowB;
                Vector3 V(float px, float py, float pz) => new Vector3(x + px, y + 1f + py, z + pz);
                void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color32 col)
                {
                    int n = Verts.Count;
                    Corner(p0); Corner(p1); Corner(p2); Corner(p3);
                    CropQuad(n);
                    void Corner(Vector3 p)
                    {
                        Verts.Add(p);
                        // the ridge wears the soil picture where it stands
                        float u = Mathf.Clamp(p.x - x, pad, 1f - pad), v = Mathf.Clamp(p.z - z, pad, 1f - pad);
                        Uvs.Add(new Vector2((tile + u) * tileW, v));
                        Colors.Add(col);
                    }
                }
                Face(V(m - crown, RidgeHigh, z0), V(m - crown, RidgeHigh, z1), V(m + crown, RidgeHigh, z1), V(m + crown, RidgeHigh, z0), lit);
                Face(V(m - foot, 0f, z1), V(m - crown, RidgeHigh, z1), V(m - crown, RidgeHigh, z0), V(m - foot, 0f, z0), slopeB);
                Face(V(m + foot, 0f, z0), V(m + crown, RidgeHigh, z0), V(m + crown, RidgeHigh, z1), V(m + foot, 0f, z1), slopeA);
                if (south) Face(V(m - foot, 0f, z0), V(m - crown, RidgeHigh, z0), V(m + crown, RidgeHigh, z0), V(m + foot, 0f, z0), end);
                if (north) Face(V(m + foot, 0f, z1), V(m + crown, RidgeHigh, z1), V(m - crown, RidgeHigh, z1), V(m - foot, 0f, z1), end);
            }
        }

        static Color32 Darker(Color32 c, float f) => new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);
    }
}
