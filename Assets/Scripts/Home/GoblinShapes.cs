using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The goblin building pieces (Alive update, 25 Dec 2026): shaggy straw, stitched hides, mud walls, badly nailed boards, crooked
    /// posts, bones and other junk. The huts on the surface are built from them (Structures/GoblinHuts.cs), and since a hut can be
    /// taken apart, players can build with them too. Same rules as HomeShapes: sixteenths of a block, and the mesh workers draw
    /// them, so no Unity objects and nothing shared. What looks random comes from the place itself, so it never changes.
    /// </summary>
    static class GoblinShapes
    {
        const int Bark = 20, White = 3, Rope = 18, Black = 21, Red = 6, DarkRed = 7;
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static int DarkBeam => HomeArt.Sheet(HomeTile.DarkBeam);

        /// <summary>A number from 0 to 1 that belongs to this place.</summary>
        static float H(HomeMesh m, int k) => Hash(m.X, m.Y, m.Z, k);
        static float Hash(int x, int y, int z, int k)
        {
            unchecked { return (Noise.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(k * 7919 + 101)) & 1023) / 1023f; }
        }

        /// <summary>A strip that starts at a point and runs along a direction: a lock of straw, a rag, a feather.</summary>
        static void Strand(HomeMesh m, int tile, Vector3 from, Vector3 dir, float len, float wide, float thick, Vector3 up)
        {
            var mid = from + dir.normalized * (len * 0.5f); var h = P(wide * 0.5f, thick * 0.5f, len * 0.5f);
            m.Bar(tile, mid - h, mid + h, Quaternion.LookRotation(dir, up), 0, -1, (int)(from.x * 3 + from.z * 5));
        }

        // ---- roofs --------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The rest of a straw slope, whose top is already drawn: the underside follows the slope too, so from inside you look up into a
        /// hat and not at stairs. It hangs over in locks.
        /// </summary>
        public static void Slope(HomeMesh m, HomeDef d, float h00, float h10, float h01, float h11)
        {
            const float th = 5f;
            int t = d.Tile;
            Vector3 A = P(0, h00 - th, 0), B = P(16, h10 - th, 0), C = P(0, h01 - th, 16), D = P(16, h11 - th, 16);
            void Under(Vector3 p, Vector3 q, Vector3 r)
            {
                var n = Vector3.Cross(q - p, r - p); if (n.y > 0) n = -n;
                bool sideways = Mathf.Abs(n.x) > Mathf.Abs(n.z);
                Vector2 G(Vector3 v) => new Vector2((sideways ? v.z : v.x) / 16f, Mathf.Clamp01((v.y + th) / 16f));
                m.Quad(t, p, q, r, r, G(p), G(q), G(r), G(r), n, m.X + m.Z, m.Y, false, 0.5f);
            }
            bool straight = h00 == 0 && h10 == 0 && h01 == 16 && h11 == 16, left = h01 == 0, right = h11 == 0;
            if (left || h10 == 16 && h00 == 0) { Under(A, C, D); Under(A, D, B); } else { Under(B, D, C); Under(B, C, A); }
            void Rim(Vector3 p, Vector3 q, Vector3 look)
            {
                var up = P(0, th, 0);
                m.Quad(t, p, p + up, q + up, q, new Vector2(0, 0), new Vector2(0, th / 16f), new Vector2(1, th / 16f), new Vector2(1, 0), look, m.X + m.Z, m.Y);
            }
            Rim(A, B, Vector3.back); Rim(C, D, Vector3.forward); Rim(A, C, Vector3.left); Rim(B, D, Vector3.right);

            // the edges that lie low: s runs along the edge, 'look' points out of the roof
            bool Below(int dx, int dz) { var n = m.Near(dx, -1, dz, out _); return n != null && n.Shape == HomeShape.Roof; }
            bool front = h00 == 0 && h10 == 0;
            void Fringe(int k, Vector3 from, Vector3 along, Vector3 look, bool lies)
            {
                for (int i = 0; i < 7; i++)
                {
                    float a = H(m, k + i), b = H(m, k + i + 20), s = (i + 0.1f + a * 0.8f) * 16f / 7f;
                    var dir = (lies ? look + P(0, -1f + b * 0.16f, 0) : look * 0.35f + P(0, -1, 0)) + along * ((b - 0.5f) * 0.35f);
                    Strand(m, t, from + along * s - look * (lies ? 1.6f : 0.4f) + P(0, lies ? 2.1f : 0.5f, 0), dir, 3.5f + a * (lies ? 5f : 4.5f), 2.1f + b * 1.5f, 0.9f, look);
                }
            }
            if (front) Fringe(100, P(0, 0, 0), Vector3.right, Vector3.back, Below(0, -1));
            if (front && left) Fringe(140, P(0, 0, 0), Vector3.forward, Vector3.left, Below(-1, 0));
            if (front && right) Fringe(180, P(16, 0, 0), Vector3.forward, Vector3.right, Below(1, 0));
            for (int i = 0; i < 2; i++)   // locks that stand up
            {
                float u = 2 + H(m, 200 + i) * 12, v = 2 + H(m, 210 + i) * 12, y = straight ? v : left ? Mathf.Min(u, v) : right ? Mathf.Min(16 - u, v) : 99;
                if (y < 16) Strand(m, t, P(u, y - 0.6f, v), P((H(m, 220 + i) - 0.5f) * 0.9f, 1, -0.9f), 2.6f + H(m, 230 + i) * 2.2f, 1.7f, 0.7f, Vector3.up);
            }
            foreach (int x in new[] { -1, 1 })   // a thick roll along the edge of a gable
            {
                var n = m.Near(x, 0, 0, out _);
                if (!straight || n != null && (n.Shape == HomeShape.Roof || n.Shape == HomeShape.Ridge) || m.Opaque(x, 0, 0)) continue;
                float at = x < 0 ? 0.6f : 15.4f;
                m.Rod(t, P(at, -1.6f, 0), P(at, 14.4f, 16), 4.4f);
                for (int i = 0; i < 3; i++) Strand(m, t, P(at, i * 5 + 1, i * 5 + 1), P(x * 0.8f, -1, (H(m, 240 + i) - 0.5f) * 0.8f), 4 + H(m, 250 + i) * 2.5f, 2, 0.8f, Vector3.forward);
            }
        }

        /// <summary>The messy top of a straw ridge, with a stick across it now and then.</summary>
        public static void RidgeLocks(HomeMesh m, int t)
        {
            for (int i = 0; i < 6; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    float a = H(m, 400 + i * 2 + s), b = H(m, 420 + i * 2 + s);
                    Strand(m, t, P((i + 0.2f + a * 0.6f) * 16f / 6f, 9.2f, 8 + s * 0.8f), P((b - 0.5f) * 0.6f, -0.85f, s), 7.5f + a * 5, 2.4f + b, 0.9f, P(0, 1, s));
                }
            for (int i = 0; i < 2; i++) Strand(m, t, P(3 + i * 7 + H(m, 440 + i) * 4, 8, 8), P(H(m, 442 + i) - 0.5f, 1, H(m, 444 + i) - 0.5f), 4.2f, 1.8f, 0.8f, Vector3.forward);
            if (H(m, 446) < 0.45f) { m.Rod(DarkBeam, P(7, 3.4f, 2.2f), P(8.6f, 14.4f, 12), 1.2f); m.Rod(DarkBeam, P(9, 3.4f, 13.8f), P(7.6f, 14, 4.4f), 1.2f); }
        }

        /// <summary>The topknot of a straw roof: a skirt of straw and a bundle tied with rope.</summary>
        public static void Tuft(HomeMesh m, HomeDef d)
        {
            m.Rot = 0;
            int t = d.Tile;
            Vector2 U(float x, float y) => new Vector2(x, y);
            Vector3[] c = { P(-1, -1, -1), P(17, -1, -1), P(17, -1, 17), P(-1, -1, 17) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = c[i], b = c[(i + 1) % 4], up = P(8, 11, 8), look = (a + b) * 0.5f - P(8, -1, 8);
                m.Quad(t, a, up, b, b, U(0, 0), U(0.5f, 0.7f), U(1, 0), U(1, 0), look + P(0, 6, 0), i, 0, false, 0.93f);
                var along = (b - a).normalized;
                for (int k = 0; k < 6; k++) { float q = H(m, i * 10 + k); Strand(m, t, a + along * (k * 3 + 1.2f) - look.normalized * 1.2f + P(0, 1.6f, 0), look.normalized + P(0, -1, 0), 4 + q * 3, 2.4f, 0.9f, look); }
            }
            float lean = (H(m, 50) - 0.5f) * 22f, way = (H(m, 51) - 0.5f) * 22f;
            var turn = Quaternion.Euler(way, 0, lean);
            Vector3 On(float y) => P(8, 6, 8) + turn * P(0, y, 0);
            m.Rod(t, On(-2), On(8), 6.4f); m.Bar(t, On(3) - P(2.6f, 5, 2.6f), On(3) + P(2.6f, 5, 2.6f), turn * Quaternion.Euler(0, 45, 0));
            m.Bar(HomeArt.Swatch(Rope), On(5.4f) - P(3.7f, 0.8f, 3.7f), On(5.4f) + P(3.7f, 0.8f, 3.7f), turn);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f * Mathf.Deg2Rad, q = H(m, 60 + i);
                Strand(m, t, On(7) + turn * P(Mathf.Cos(a) * 1.6f, 0, Mathf.Sin(a) * 1.6f), turn * P(Mathf.Cos(a) * 0.7f, 1f, Mathf.Sin(a) * 0.7f), 4.5f + q * 3.5f, 2.2f, 1.1f, P(Mathf.Cos(a), 0, Mathf.Sin(a)));
            }
            m.Rod(DarkBeam, On(2), On(15) + P(1.5f, 0, -1), 1.1f);
        }

        /// <summary>The poles that stick out of the top of a tent, tied to each other. The smoke of a fire below comes out between them.</summary>
        public static void TentPoles(HomeMesh m)
        {
            m.Rot = 0;
            int end = HomeArt.Quarter(HomeTile.BeamEnds, 3);
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 || i == 3 ? 1 : 12, z = i < 2 ? 1 : 12, top = 15 + Mathf.Floor(H(m, i) * 5) * 2;
                m.Bar(DarkBeam, x, 0, z, x + 3, top, z + 3, 0, end);
            }
            foreach (float a in new[] { 1.5f, 12.5f }) { m.Bar(DarkBeam, -1, 8, a, 17, 10, a + 2); m.Bar(DarkBeam, a, 10, -1, a + 2, 12, 17); }
            foreach (float x in new[] { 0.5f, 11.5f }) foreach (float z in new[] { 0.5f, 11.5f }) m.Dab(Rope, x, 9, z, x + 4, 11, z + 4);
            Skull(m, P(8, 3, 0.4f), 0.9f, Quaternion.identity, false);
        }

        // ---- walls and posts -------------------------------------------------------------------------------------------------------

        /// <summary>Mud (kind 0) with twigs and hand prints, boards (kind 1) with another board nailed across the gap, or hides (kind 2) with patches and painted signs.</summary>
        public static void Rough(HomeMesh m, HomeDef d, int hide, int flag)
        {
            m.Rot = 0;
            m.Box(d.Tile, 0, 0, 0, 16, 16, 16, hide);
            for (int f = 2; f < 6; f++)
            {
                if ((hide & (1 << f)) != 0) continue;
                // the face as you look at it from outside: u to the right, v up, q out towards you
                Vector3 L(float u, float v, float q) => f == 2 ? P(16 + q, v, u) : f == 3 ? P(-q, v, 16 - u) : f == 4 ? P(16 - u, v, 16 + q) : P(u, v, -q);
                void Plate(int tile, float u, float v, float w, float h, float q, float angle)
                {
                    var mid = L(u, v, q * 0.5f); var half = f < 4 ? P(q * 0.5f, h * 0.5f, w * 0.5f) : P(w * 0.5f, h * 0.5f, q * 0.5f);
                    m.Bar(tile, mid - half, mid + half, Quaternion.AngleAxis(angle, L(0, 0, 1) - L(0, 0, 0)), 0, -1, f);
                }
                float r = H(m, f * 10), s = H(m, f * 10 + 1);
                if (d.Kind == 0)
                {
                    if (s < 0.55f) Plate(d.Tile, 4 + s * 14, 4 + r * 8, 5 + r * 3, 3.4f + s * 3, 0.7f, r * 40);
                    if (r < 0.32f) { float u = 3 + s * 10, v = 4 + r * 28; m.Rod(DarkBeam, L(u, v, -1), L(u + (s - 0.5f) * 4, v + 1.4f, 2.4f + s * 2.4f), 1.2f); }
                    else if (r < 0.44f && m.InWorld)   // a hand print
                    {
                        int ink = HomeArt.Swatch(DarkRed); float u = 5 + s * 6;
                        Plate(ink, u, 7, 2.8f, 2.6f, 0.16f, 0);
                        for (int i = 0; i < 3; i++) Plate(ink, u - 1.05f + i * 1.05f, 9.6f + (i == 1 ? 0.6f : 0), 0.7f, 2.8f, 0.16f, 0);
                        Plate(ink, u + 2.2f, 7.2f, 1.8f, 0.8f, 0.16f, 0);
                    }
                }
                else if (d.Kind == 2)   // nothing slanted: it is a block and shows it
                {
                    int ink = HomeArt.Swatch(DarkRed);
                    if (flag == 1) for (int i = 0; i < 8; i++) { int n = (i + (f == 2 || f == 5 ? 0 : 1)) % 4; Plate(ink, i * 2 + 1, 6 + (n == 3 ? 1 : n) * 2, 2, 2, 0.24f, 0); }   // a zigzag that runs on into the next block
                    else if (flag == 2) { Plate(ink, 8, 12, 8, 2, 0.24f, 0); Plate(ink, 8, 4, 8, 2, 0.24f, 0); Plate(ink, 3, 8, 2, 6, 0.24f, 0); Plate(ink, 13, 8, 2, 6, 0.24f, 0); Plate(HomeArt.Swatch(Red), 8, 8, 2, 4, 0.24f, 0); }   // an eye
                    else if (flag == 3) for (int i = 0; i < 3; i++) Plate(ink, 4 + i * 4, 8 - i % 2, 2, 10, 0.24f, 0);   // claws
                    else if (r < 0.24f && m.InWorld)   // a patch
                    {
                        float u = 5 + Mathf.Floor(s * 6), v = 5 + Mathf.Floor(r * 24), w = 6 + Mathf.Floor(s * 3) * 2;
                        Plate(d.Tile, u, v, w, 6, 0.8f, 0);
                        foreach (float x in new[] { -w / 2 + 1.5f, 0, w / 2 - 1.5f }) foreach (int e in new[] { -1, 1 }) Plate(HomeArt.Swatch(Rope), u + x, v + e * 3, 0.8f, 1.6f, 1.1f, 0);
                    }
                }
                else if (r < 0.36f)
                {
                    float a = (s < 0.5f ? -1 : 1) * (9 + s * 20);
                    Plate(d.Tile2, 8, 8, 15.4f, 3.2f, 1.1f, a);
                    var up = Quaternion.AngleAxis(a, L(0, 0, 1) - L(0, 0, 0));
                    foreach (float u in new[] { -6.2f, 6.2f }) { var at = L(8, 8, 1.2f) + up * (L(u, 0, 0) - L(0, 0, 0)); m.Dab(0, at - Vector3.one * 0.5f, at + Vector3.one * 0.5f); }
                }
            }
        }
        static void Dab(this HomeMesh m, int swatch, Vector3 lo, Vector3 hi) => m.Bar(HomeArt.Swatch(swatch), lo, hi, Quaternion.identity);

        /// <summary>A trunk that did not grow straight. Its ends meet the post above and below.</summary>
        public static void Post(HomeMesh m)
        {
            m.Rot = 0;
            Vector3 End(int up) => P(8 + (Hash(m.X, m.Y + up, m.Z, 1) - 0.5f) * 3.4f, up * 16, 8 + (Hash(m.X, m.Y + up, m.Z, 2) - 0.5f) * 3.4f);
            Vector3 a = End(0), b = End(1), dir = b - a, mid = (a + b) * 0.5f;
            int end = HomeArt.Quarter(HomeTile.BeamEnds, 0);
            m.Rod(Bark, a, b, 5.4f, 0, end);
            var h = P(2.5f, 2.5f, dir.magnitude * 0.5f + 0.02f);
            m.Bar(Bark, mid - h, mid + h, Quaternion.LookRotation(dir, Vector3.forward) * Quaternion.Euler(0, 0, 45), 0, end, 3);
            if (H(m, 3) < 0.45f) { float w = H(m, 4) * 6.28f; var out_ = P(Mathf.Cos(w), 0.7f, Mathf.Sin(w)); m.Rod(Bark, mid, mid + out_ * 5.4f, 1.9f, 0, end); }
        }

        // ---- fire and junk -----------------------------------------------------------------------------------------------------------

        /// <summary>A ring of stones with a fire in it. Setting: 1 = lit, 2 = with something roasting over it.</summary>
        public static void FirePit(HomeMesh m, int flag)
        {
            int cobble = HomeArt.Sheet(HomeTile.Cobble);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f, r = a * Mathf.Deg2Rad, q = H(m, i); var at = P(8 + Mathf.Cos(r) * 5.9f, 1.2f, 8 + Mathf.Sin(r) * 5.9f); var h = P(1.5f + q * 0.4f, 1.3f + q * 0.8f, 1.9f);
                m.Bar(cobble, at - h, at + h, Quaternion.Euler(q * 14 - 7, -a, q * 20 - 10), 0, -1, i);
            }
            m.Dab(40, P(8, 0.3f, 8), P(9.6f, 0.6f, 9.6f), Quaternion.identity); m.Dab(40, P(8, 0.35f, 8), P(9.6f, 0.6f, 9.6f), Quaternion.Euler(0, 45, 0));
            for (int i = 0; i < 5; i++) { float r = (i * 72 + 20) * Mathf.Deg2Rad; m.Rod(Bark, P(8 + Mathf.Cos(r) * 4.6f, 0.9f, 8 + Mathf.Sin(r) * 4.6f), P(8 - Mathf.Cos(r) * 0.9f, 7.4f, 8 - Mathf.Sin(r) * 0.9f), 1.8f, 0, HomeArt.Quarter(HomeTile.BeamEnds, 0)); }
            if ((flag & 1) != 0 || !m.InWorld)
            {
                m.Glow = true;
                m.Dab(39, P(8, 1, 8), P(6.4f, 1.1f, 6.4f), Quaternion.Euler(0, 20, 0));
                m.Dab(39, P(8, 4.6f, 8), P(5, 6, 4.4f), Quaternion.Euler(0, 15, 3)); m.Dab(36, P(7.7f, 6.4f, 7.8f), P(3.4f, 7.6f, 3.2f), Quaternion.Euler(0, 48, -4));
                m.Dab(37, P(8.2f, 6.6f, 8.2f), P(2.1f, 6.8f, 2), Quaternion.Euler(0, 10, 5)); m.Dab(38, P(8, 5, 8), P(1.1f, 5, 1.1f), Quaternion.Euler(0, 30, 0));
                for (int i = 0; i < 3; i++) { float r = (i * 120 + 50) * Mathf.Deg2Rad; m.Dab(i == 0 ? 39 : 36, P(8 + Mathf.Cos(r) * 2.7f, 4 + i * 0.5f, 8 + Mathf.Sin(r) * 2.7f), P(1.4f, 4, 1.4f), Quaternion.Euler(0, i * 30, 8)); }
                m.Glow = false;
            }
            if ((flag & 2) == 0) return;
            foreach (float x in new[] { 0.6f, 15.4f }) { m.Rod(DarkBeam, P(x, 0, 7.4f), P(x, 13, 8), 1.2f); m.Rod(DarkBeam, P(x, 10.6f, 8), P(x, 13.4f, 6.2f), 0.9f); }
            m.Rod(DarkBeam, P(-1.4f, 12.4f, 8), P(17.4f, 12.4f, 7.9f), 0.9f);
            m.Dab(14, P(8, 12.4f, 8), P(6.4f, 3.6f, 3.6f), Quaternion.Euler(12, 0, 0)); m.Dab(34, P(7.6f, 12.7f, 8), P(5, 3.9f, 2.6f), Quaternion.Euler(12, 0, 0)); m.Dab(White, 4, 11.8f, 7.4f, 5.4f, 13, 8.6f); m.Dab(White, 11, 11.8f, 7.4f, 12.4f, 13, 8.6f);
        }

        /// <summary>'at' is the middle of its chin; it looks towards -z.</summary>
        static void Skull(HomeMesh m, Vector3 at, float k, Quaternion turn, bool horns)
        {
            void B(int c, float x, float y, float z, float w, float h, float l, float roll = 0) { var mid = at + turn * (P(x, y, z) * k); var half = P(w, h, l) * (k * 0.5f); m.Bar(HomeArt.Swatch(c), mid - half, mid + half, turn * Quaternion.Euler(0, 0, roll)); }
            B(White, 0, 3.8f, 0.3f, 5, 4, 5.2f); B(43, 0, 1.2f, -0.6f, 3.4f, 2, 3.2f); B(White, 0, 2.6f, -2.3f, 3.6f, 1.2f, 0.7f);
            B(Black, -1.25f, 3.6f, -2.35f, 1.4f, 1.5f, 0.3f); B(Black, 1.25f, 3.6f, -2.35f, 1.4f, 1.5f, 0.3f); B(Black, 0, 2.5f, -2.65f, 0.7f, 0.8f, 0.2f);
            for (int i = -1; i < 2; i++) B(Black, i * 0.95f, 1.1f, -2.25f, 0.25f, 1.2f, 0.12f);
            if (!horns) return;
            B(41, -3.3f, 5.4f, 0.2f, 2.8f, 1.5f, 1.5f, -25); B(42, -4.9f, 7, 0.2f, 2.9f, 1.1f, 1.1f, -60); B(41, 3.3f, 5.4f, 0.2f, 2.8f, 1.5f, 1.5f, 25); B(42, 4.9f, 7, 0.2f, 2.9f, 1.1f, 1.1f, 60);
        }

        static void Bone(HomeMesh m, Vector3 a, Vector3 b, float k = 1)
        {
            m.Rod(HomeArt.Swatch(White), a, b, 1.1f * k);
            var d = (b - a).normalized; var turn = Quaternion.LookRotation(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up); var side = turn * Vector3.right * (0.65f * k);
            foreach (var p in new[] { a + side, a - side, b + side, b - side }) m.Bar(HomeArt.Swatch(White), p - Vector3.one * (0.75f * k), p + Vector3.one * (0.75f * k), turn);
        }

        public static void Bones(HomeMesh m, int look)
        {
            switch (look & 3)
            {
                case 0: Skull(m, P(8, 0.2f, 8), 1.1f, Quaternion.Euler(0, 14, 6), false); Bone(m, P(1.6f, 0.8f, 4.6f), P(13.4f, 0.8f, 11.4f)); Bone(m, P(2.6f, 1.2f, 12.6f), P(14, 1, 4.2f)); break;
                case 1:   // a rib cage
                    m.Rod(HomeArt.Swatch(43), P(8, 6.2f, 1.6f), P(8, 5, 14.6f), 1.3f);
                    for (int i = 0; i < 4; i++)
                        foreach (int s in new[] { -1, 1 })
                        {
                            float z = 3.4f + i * 2.8f, r = 4.6f - i * 0.5f; Vector3 a = P(8, 6, z), b = P(8 + s * r, 4.4f, z + 0.3f), c = P(8 + s * (r - 0.6f), 0.2f, z + 0.6f);
                            m.Rod(HomeArt.Swatch(White), a, b, 0.9f); m.Rod(HomeArt.Swatch(White), b, c, 0.8f);
                        }
                    Bone(m, P(1.4f, 0.7f, 13), P(5, 0.7f, 15.2f), 0.8f);
                    break;
                case 2:   // what was left of dinner
                    for (int i = 0; i < 6; i++) { float a = i * 1.1f + H(m, i), y = 0.8f + i * 0.55f; var c = P(8 + (H(m, i + 9) - 0.5f) * 4, y, 8 + (H(m, i + 19) - 0.5f) * 4); var o = P(Mathf.Cos(a) * 4.6f, (H(m, i + 29) - 0.5f) * 1.6f, Mathf.Sin(a) * 4.6f); Bone(m, c - o, c + o, 0.85f); }
                    break;
                default: m.Bar(HomeArt.Sheet(HomeTile.Cobble), 3, 0, 3.4f, 13, 2.2f, 12.6f); Skull(m, P(8, 2.2f, 8), 1.35f, Quaternion.Euler(0, -10, 0), true); break;
            }
        }

        /// <summary>Things on strings, for under a floor or a roof.</summary>
        public static void Junk(HomeMesh m, int look)
        {
            void String(float x, float z, float y) => m.Rod(HomeArt.Swatch(Rope), P(x, 16, z), P(x + 0.3f, y, z), 0.45f);
            int clay = HomeArt.Sheet(HomeTile.PotClay), hide = HomeArt.Sheet(HomeTile.Hide);
            switch (look & 3)
            {
                case 0:   // a pot and a ladle
                    String(5, 8, 10); m.Bar(clay, 2.6f, 5, 5.6f, 7.4f, 9, 10.4f); m.Bar(clay, 3.4f, 4.2f, 6.4f, 6.6f, 5, 9.6f); m.Bar(clay, 3.2f, 9, 6.2f, 6.8f, 10, 9.8f); m.Dab(Black, 3.8f, 9.9f, 6.8f, 6.2f, 10.1f, 9.2f);
                    String(12, 8, 12); m.Rod(DarkBeam, P(12.2f, 12.6f, 8), P(12.5f, 4.4f, 8), 0.9f); m.Bar(DarkBeam, 11, 2.6f, 6.6f, 14, 4.6f, 9.4f);
                    break;
                case 1:   // two dried fish and a bone
                    foreach (float x in new[] { 3.6f, 7.4f }) { float y = x < 5 ? 11.4f : 9.6f; String(x, 8, y); m.Dab(31, x - 0.6f, y - 5.6f, 6.9f, x + 0.9f, y - 0.6f, 9.1f); m.Dab(30, x - 0.4f, y - 7.6f, 6.5f, x + 0.7f, y - 5.6f, 9.5f); m.Dab(20, x - 0.7f, y - 4.8f, 7.2f, x + 1, y - 1.4f, 7.7f); }
                    String(12.4f, 8, 12.4f); Bone(m, P(12.6f, 12, 8), P(12.4f, 5, 8.6f), 0.9f);
                    break;
                case 2:   // a skull with feathers
                    String(8, 8, 9.6f); Skull(m, P(8, 4, 8), 0.95f, Quaternion.Euler(0, H(m, 1) * 360, 0), false);
                    for (int i = 0; i < 3; i++) Strand(m, HomeArt.Swatch(i == 0 ? Red : i == 1 ? 9 : 23), P(5.6f + i * 2.4f, 4.6f, 9.6f), P((i - 1) * 0.25f, -1, 0.1f), 4.4f, 1.1f, 0.3f, Vector3.forward);
                    break;
                default:   // herbs upside down, and a rag
                    String(5, 8, 11.4f); for (int i = 0; i < 5; i++) Strand(m, HomeArt.Swatch(i % 2 == 0 ? 44 : 22), P(5, 12, 8), P(Mathf.Cos(i * 1.26f) * 0.35f, -1, Mathf.Sin(i * 1.26f) * 0.35f), 6.5f + i % 3, 1.5f, 0.8f, Vector3.right); m.Dab(Rope, 4.1f, 10.6f, 7.1f, 5.9f, 11.4f, 8.9f);
                    String(11.6f, 8, 13); Strand(m, hide, P(11.8f, 13.4f, 8), P(0.1f, -1, 0.05f), 8, 4.6f, 0.5f, Vector3.forward);
                    break;
            }
        }

        /// <summary>A warning to visitors.</summary>
        public static void SkullPole(HomeMesh m, int look)
        {
            m.Rod(DarkBeam, P(8.6f, 0, 8), P(7.6f, 15.4f, 8), 2f);
            m.Dab(Rope, P(7.9f, 11, 8), P(2.8f, 1.6f, 2.8f), Quaternion.Euler(4, 0, 5));
            Skull(m, P(7.7f, 14.4f, 7.8f), 1.05f, Quaternion.Euler(4, (H(m, 1) - 0.5f) * 24, 5), (look & 1) != 0);
            for (int i = 0; i < 4; i++) { int s = i < 2 ? -1 : 1; Strand(m, HomeArt.Swatch(new[] { Red, 13, 23, 9 }[(i + look) & 3]), P(7.9f + s * 1.2f, 11.2f, 8), P(s * (0.4f + i % 2 * 0.35f), -1, i % 2 * 0.3f - 0.1f), 5, 1.2f, 0.3f, Vector3.forward); }
            if ((look & 2) != 0) { m.Rod(DarkBeam, P(2.4f, 8.6f, 8), P(13, 9.4f, 8), 1.2f); foreach (float x in new[] { 3.2f, 12.2f }) { m.Rod(HomeArt.Swatch(Rope), P(x, 9, 8), P(x, 6, 8), 0.4f); Bone(m, P(x, 6, 8), P(x, 1.8f, 8), 0.7f); } }
        }
    }
}
