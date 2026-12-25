using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The jungle under the hard stone (Oliver, 25 Dec 2026): a cavern full of black trees, ferns and hanging vines at the bottom of the
    /// world, with the ruin of something older in its middle, and the only uranium there is. One lies in every square of
    /// DeepSettings.JungleGrid blocks. Tunnels lead in from far out, and moss grows in the crawlways round it: follow the moss.
    ///
    /// Worked out block by block from numbers, so any chunk builds its own part, on any thread, and the chunks agree. Part of the
    /// ground itself (WorldGenerator.Fill). A world from before this came keeps its hard stone where somebody had dug in it by then.
    /// What lives there: JungleLife.cs.
    /// </summary>
    public sealed class Jungles
    {
        const int S = Chunk.S, World = WorldSettings.SizeBlocks;
        const int MossReach = 110, RuinHalf = 7;
        public static int Grid => DeepSettings.JungleGrid;
        public static int PerSide => (World + Grid - 1) / Grid;

        readonly WorldGenerator gen;
        readonly uint seed;
        readonly HashSet<int> off = new HashSet<int>();
        readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();

        /// <summary>The value of a new world: jungles everywhere.</summary>
        public const string Current = "1";
        const string Without = "1-:";

        public Jungles(WorldGenerator generator, SaveData save)
        {
            gen = generator;
            seed = Noise.SubSeed(generator.Seed, 9301);
            if (save == null || save.jungleLayout == Current) return;
            if (string.IsNullOrEmpty(save.jungleLayout)) save.jungleLayout = Without + string.Join(",", Disturbed(save));
            if (!save.jungleLayout.StartsWith(Without, StringComparison.Ordinal)) { for (int i = 0; i < PerSide * PerSide; i++) off.Add(i); return; }   // unreadable: nothing changes
            foreach (var part in save.jungleLayout.Substring(Without.Length).Split(',')) if (int.TryParse(part, out int k)) off.Add(k);
        }

        // Squares whose jungle would lie where somebody has already changed something in the hard stone, or stands.
        List<int> Disturbed(SaveData save)
        {
            var hit = new SortedSet<int>();
            void Look(int x, int y, int z)
            {
                if (y > WorldGenerator.HardStoneTop + 25) return;
                int gx = x / Grid, gz = z / Grid, id = gx * PerSide + gz;
                if (hit.Contains(id)) return;
                var p = At(gx, gz);
                if (p == null) return;
                float dx = x - p.X, dz = z - p.Z, far = p.R * 1.35f + 6f;
                if (dx * dx + dz * dz < far * far) hit.Add(id);
            }
            if (save.edits != null)
                foreach (long edit in save.edits)
                {
                    if (edit < 0) continue;
                    long cell = edit / 256, key = cell / (S * S * Chunk.H);
                    int i = (int)(cell % (S * S * Chunk.H));
                    if (key < (long)WorldSettings.ChunksPerSide * WorldSettings.ChunksPerSide)
                        Look((int)(key / WorldSettings.ChunksPerSide) * S + i % S, i / (S * S), (int)(key % WorldSettings.ChunksPerSide) * S + i / S % S);
                }
            if (save.hasPlayer) Look((int)save.x, (int)save.y, (int)save.z);
            if (save.players != null) foreach (var p in save.players) Look((int)p.x, (int)p.y, (int)p.z);
            plans.Clear();
            return new List<int>(hit);
        }

        public struct Tree { public int X, Z, Crown, Top; public float Wide; public bool Through; }
        public struct Tunnel { public float Angle, Bend, Phase, Length, Drop; }

        public sealed class Plan
        {
            public int X, Z, Y, High;
            public float R;
            internal float P1, P2, P3;
            internal uint Shape;
            public Tunnel[] Tunnels;
            public Tree[] Trees;
            public Vector3[] Veins;
            public Vector3Int[] Crates;

            /// <summary>0 in the middle, 1 at the wall.</summary>
            public float Q(int x, int z)
            {
                float dx = x + .5f - X, dz = z + .5f - Z, r = Mathf.Sqrt(dx * dx + dz * dz);
                return r > R * 1.4f ? 9f : r / Wall(Mathf.Atan2(dz, dx));
            }

            /// <summary>How far the wall is from the middle, this way.</summary>
            public float Wall(float a) => R * (1f + .15f * Mathf.Sin(3f * a + P1) + .08f * Mathf.Sin(5f * a + P2) + .05f * Mathf.Sin(9f * a + P3));

            /// <summary>The top solid block of the floor, before plants.</summary>
            public int Floor(int x, int z, float q)
            {
                float edge = Mathf.Clamp01((q - .70f) / .30f), middle = Mathf.Clamp01((q - .14f) / .16f);   // level under the ruin
                return Mathf.Max(5, Y + Mathf.RoundToInt(5.5f * Noise.Fbm(x / 26f, z / 26f, Shape, 2) * middle + 8f * edge * edge));
            }

            /// <summary>The highest air block.</summary>
            public int Roof(int x, int z, float q) =>
                Y + Mathf.RoundToInt(High * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)) + 7f * Noise.Fbm(x / 15f, z / 15f, Shape + 7u, 2) * Mathf.Clamp01((1f - q) * 4f));

            /// <summary>The place to stand on the jungle's floor at this column, or null outside it.</summary>
            public Vector3Int? Stand(int x, int z)
            {
                float q = Q(x, z);
                if (q > .88f || Mathf.Max(Mathf.Abs(x - X), Mathf.Abs(z - Z)) <= RuinHalf + 2) return null;
                return new Vector3Int(x, Floor(x, z, q) + 1, z);
            }
        }

        static uint Hash(uint s, int x, int y, int z) => Noise.Mix(s ^ Noise.Mix((uint)x * 0x8da6b343u ^ (uint)z * 0xd8163841u ^ (uint)y * 0xcb1ab31fu));
        static float Roll(uint s, int x, int y, int z) => (Hash(s, x, y, z) & 0xFFFFFF) / 16777216f;

        /// <summary>The jungle of a square, or null.</summary>
        public Plan At(int gx, int gz)
        {
            if (gx < 0 || gz < 0 || gx >= PerSide || gz >= PerSide) return null;
            int id = gx * PerSide + gz;
            if (off.Contains(id)) return null;
            if (!plans.TryGetValue(id, out var p)) plans[id] = p = Make(gx, gz);
            return p;
        }

        /// <summary>The nearest jungle to a block.</summary>
        public Plan Nearest(int x, int z)
        {
            Plan best = null; float near = float.MaxValue;
            for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++)
            {
                var p = At(x / Grid + a, z / Grid + b);
                if (p == null) continue;
                float d = (float)(p.X - x) * (p.X - x) + (float)(p.Z - z) * (p.Z - z);
                if (d < near) { near = d; best = p; }
            }
            return best;
        }

        Plan Make(int gx, int gz)
        {
            var rng = new System.Random((int)(Noise.Mix(seed ^ Noise.Mix((uint)(gx * 7919 + gz * 104729))) & 0x7FFFFFFF));
            float R() => (float)rng.NextDouble();
            float radius = DeepSettings.JungleRadius * (.88f + .24f * R());
            int far = Mathf.CeilToInt(radius * 1.35f) + 6;   // the cavern keeps to its own square; tunnels and moss may leave it
            int room = Grid - 2 * far;
            if (room < 1) return null;
            var p = new Plan { X = gx * Grid + far + rng.Next(room), Z = gz * Grid + far + rng.Next(room), R = radius, High = DeepSettings.JungleHigh + rng.Next(5), Shape = (uint)rng.Next() };
            p.P1 = R() * 6.28f; p.P2 = R() * 6.28f; p.P3 = R() * 6.28f;
            if (p.X < 170 || p.Z < 170 || p.X > World - 170 || p.Z > World - 170 || Moon.Contains(new Vector3(p.X, 60f, p.Z)) || Moon.Contains(new Vector3(p.X + far, 60f, p.Z + far))) return null;
            int top = int.MaxValue;
            for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++)
            {
                gen.StoneLayers(p.X + a * far / 2, p.Z + b * far / 2, out int hard, out _);
                top = Mathf.Min(top, hard);
            }
            int highest = top - p.High - 14;
            if (highest < 24) return null;
            p.Y = 22 + rng.Next(Mathf.Max(1, Mathf.Min(highest, 74) - 22));

            p.Tunnels = new Tunnel[6];
            for (int i = 0; i < p.Tunnels.Length; i++)
                p.Tunnels[i] = new Tunnel { Angle = (i + .7f * R()) * 6.2832f / p.Tunnels.Length, Bend = .10f + .16f * R(), Phase = R() * 6.28f, Length = 60f + 55f * R(), Drop = Mathf.Clamp(-16f + 50f * R(), 10f - p.Y, top - 14 - p.Y) };

            var trees = new List<Tree>();
            for (int t = 0; t < 400 && trees.Count < 26; t++)
            {
                float a = R() * 6.2832f, r = Mathf.Sqrt(R()) * radius;
                int x = p.X + Mathf.RoundToInt(Mathf.Cos(a) * r), z = p.Z + Mathf.RoundToInt(Mathf.Sin(a) * r);
                float q = p.Q(x, z);
                if (q > .86f || Mathf.Max(Mathf.Abs(x - p.X), Mathf.Abs(z - p.Z)) < RuinHalf + 5) continue;
                bool close = false;
                foreach (var o in trees) close |= (o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z) < 81;
                if (close) continue;
                int floor = p.Floor(x, z, q), roof = p.Roof(x, z, q), tall = roof - floor;
                if (tall < 8) continue;
                bool through = R() < .4f || tall < 13;
                int crown = through ? roof - 2 - rng.Next(3) : floor + 9 + rng.Next(Mathf.Max(1, tall - 12));
                trees.Add(new Tree { X = x, Z = z, Crown = Mathf.Min(crown, roof - 1), Top = through ? roof + 1 : Mathf.Min(crown + 1, roof), Wide = 3.6f + 2.4f * R(), Through = through });
            }
            p.Trees = trees.ToArray();

            var veins = new List<Vector3>();
            for (int t = 0; t < 900 && veins.Count < DeepSettings.JungleVeins; t++)
            {
                // Two in three at the foot of the wall, the rest in the open floor.
                float a = R() * 6.2832f, want = veins.Count % 3 == 2 ? .30f + .5f * R() : .86f + .10f * R();
                for (float r = 4f; r < radius * 1.35f; r += 1f)
                {
                    int x = p.X + Mathf.RoundToInt(Mathf.Cos(a) * r), z = p.Z + Mathf.RoundToInt(Mathf.Sin(a) * r);
                    float q = p.Q(x, z);
                    if (q < want) continue;
                    int floor = p.Floor(x, z, q);
                    if (q < 1f && p.Roof(x, z, q) - floor >= 2 && Mathf.Max(Mathf.Abs(x - p.X), Mathf.Abs(z - p.Z)) > RuinHalf + 3)
                    {
                        var v = new Vector3(x, floor + (want > .8f ? .8f : -.3f), z);
                        bool close = false;
                        foreach (var o in veins) close |= (o - v).sqrMagnitude < 49f;
                        if (!close) veins.Add(v);
                    }
                    break;
                }
            }
            p.Veins = veins.ToArray();
            p.Crates = new[] { new Vector3Int(p.X - 3, p.Y + 2, p.Z), new Vector3Int(p.X + 3, p.Y + 2, p.Z), new Vector3Int(p.X, p.Y + 2, p.Z + 3) };
            return p;
        }

        // ---- into the chunk -----------------------------------------------------------------------------------------------------------

        static bool Rock(BlockType b) => b == BlockType.HardStone || b == BlockType.HardStoneHalf || BlockInfo.IsOre(b);

        /// <summary>Writes this chunk's part of the jungles near it.</summary>
        public void Stamp(Chunk c)
        {
            int x0 = c.X * S, z0 = c.Z * S;
            int reach = Mathf.CeilToInt(DeepSettings.JungleRadius * 1.12f * 1.28f) + 120;
            for (int gx = Mathf.Max(0, x0 - reach) / Grid; gx <= (x0 + S + reach) / Grid; gx++)
                for (int gz = Mathf.Max(0, z0 - reach) / Grid; gz <= (z0 + S + reach) / Grid; gz++)
                {
                    var p = At(gx, gz);
                    if (p == null) continue;
                    float dx = Mathf.Max(0, Mathf.Max(x0 - p.X, p.X - x0 - S)), dz = Mathf.Max(0, Mathf.Max(z0 - p.Z, p.Z - z0 - S));
                    if (dx * dx + dz * dz < (p.R * 1.28f + 118f) * (p.R * 1.28f + 118f)) Stamp(c, p, x0, z0);
                }
        }

        void Stamp(Chunk c, Plan p, int x0, int z0)
        {
            var b = c.Blocks;
            bool near = false;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int wx = x0 + x, wz = z0 + z, hard = c.HardTop[x + z * S];
                    float dx = wx + .5f - p.X, dz = wz + .5f - p.Z, r = Mathf.Sqrt(dx * dx + dz * dz);
                    // The tunnels in.
                    float angle = Mathf.Atan2(dz, dx), wall = p.Wall(angle);
                    foreach (var t in p.Tunnels)
                    {
                        if (r < wall * .84f || r > wall + t.Length) continue;
                        float grow = Mathf.Clamp01((r - p.R * .8f) / 30f), centre = t.Angle + t.Bend * grow * Mathf.Sin(r / 21f + t.Phase);
                        float off = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, centre * Mathf.Rad2Deg) * Mathf.Deg2Rad * r;
                        float wide = 1.7f + .8f * Noise.Fbm(wx / 9f, wz / 9f, p.Shape + 3u, 1);
                        if (Mathf.Abs(off) > wide) continue;
                        // It leaves over the rim of the jungle's floor, and goes up or down from there.
                        int floor = 1 + Mathf.RoundToInt(Mathf.Lerp(p.Floor(wx, wz, Mathf.Min(1f, r / wall)), p.Y + t.Drop, Mathf.SmoothStep(0f, 1f, (r - wall) / t.Length)));
                        int tall = 2 + (Mathf.Abs(off) < wide * .6f ? 1 : 0);
                        for (int y = Mathf.Max(5, floor); y < floor + tall && y < hard - 4; y++) b[Chunk.Index(x, y, z)] = (byte)BlockType.Air;
                    }
                    // Moss creeps out through every crawlway.
                    if (r < p.R + MossReach && r > p.R * .8f)
                    {
                        float much = .62f * (1f - Mathf.Max(0f, r - p.R) / MossReach);
                        for (int y = 5; y < hard - 2; y++)
                        {
                            int i = Chunk.Index(x, y, z);
                            if (b[i] != (byte)BlockType.HardStone || b[i + S * S] != (byte)BlockType.Air) continue;
                            if (Roll(p.Shape + 11u, wx, y, wz) < much * (.55f + .9f * Noise.Gradient(wx / 5f, wz / 5f, p.Shape + 12u))) b[i] = (byte)BlockType.JungleMoss;
                        }
                    }
                    float q = p.Q(wx, wz);
                    if (q < 1.25f) near = true;
                    if (q >= 1f) continue;
                    int low = p.Floor(wx, wz, q), high = Mathf.Min(p.Roof(wx, wz, q), hard - 6);
                    if (high - low < 2) continue;
                    for (int y = low + 1; y <= high; y++) b[Chunk.Index(x, y, z)] = (byte)BlockType.Air;
                    int under = Chunk.Index(x, low, z);
                    b[under] = (byte)(Roll(p.Shape + 13u, wx, 0, wz) < .93f ? BlockType.JungleMoss : BlockType.HardStone);
                    if (!BlockInfo.IsSolid((BlockType)b[under - S * S])) b[under - S * S] = (byte)BlockType.HardStone;   // no crawlway opens in the floor
                    if (!BlockInfo.IsSolid((BlockType)b[under - 2 * S * S])) b[under - 2 * S * S] = (byte)BlockType.HardStone;
                    if (Roll(p.Shape + 14u, wx, 1, wz) < .5f && Rock((BlockType)b[Chunk.Index(x, high + 1, z)])) b[Chunk.Index(x, high + 1, z)] = (byte)BlockType.JungleMoss;
                }
            if (!near) return;
            Trees(c, p, x0, z0);
            Veins(c, p, x0, z0);
            Ruin(c, p, x0, z0);
            Plants(c, p, x0, z0);
        }

        static void Trees(Chunk c, Plan p, int x0, int z0)
        {
            foreach (var t in p.Trees)
            {
                int far = Mathf.CeilToInt(t.Wide) + 2;
                if (t.X + far < x0 || t.X - far >= x0 + S || t.Z + far < z0 || t.Z - far >= z0 + S) continue;
                for (int z = Mathf.Max(z0, t.Z - far); z <= Mathf.Min(z0 + S - 1, t.Z + far); z++)
                    for (int x = Mathf.Max(x0, t.X - far); x <= Mathf.Min(x0 + S - 1, t.X + far); x++)
                    {
                        float q = p.Q(x, z);
                        if (q >= 1f) continue;
                        int floor = p.Floor(x, z, q), lx = x - x0, lz = z - z0;
                        // Two by two, thicker at the foot.
                        int dx = x - t.X, dz = z - t.Z;
                        bool trunk = dx >= 0 && dx <= 1 && dz >= 0 && dz <= 1;
                        if (trunk) for (int y = floor - 1; y <= t.Top; y++) c.Blocks[Chunk.Index(lx, y, lz)] = (byte)BlockType.JungleLog;
                        else if (dx >= -1 && dx <= 2 && dz >= -1 && dz <= 2)
                        {
                            int root = (int)(Hash(p.Shape + 17u, x, 0, z) % 4u) - (dx >= 0 && dx <= 1 || dz >= 0 && dz <= 1 ? 0 : 2);
                            for (int y = floor; y <= floor + root; y++) c.Blocks[Chunk.Index(lx, y, lz)] = (byte)BlockType.JungleLog;
                        }
                        float ex = (dx - .5f) / t.Wide, ez = (dz - .5f) / t.Wide, flat = ex * ex + ez * ez;
                        for (int y = t.Crown - 3; y <= t.Crown + 2; y++)
                        {
                            float ey = (y - t.Crown) / 2.6f;
                            int i = Chunk.Index(lx, y, lz);
                            if (flat + ey * ey > 1f + .35f * (Roll(p.Shape + 18u, x, y, z) - .6f) || y <= floor + 3) continue;
                            if (c.Blocks[i] == (byte)BlockType.Air) c.Blocks[i] = (byte)BlockType.JungleLeaves;
                        }
                    }
            }
        }

        static void Veins(Chunk c, Plan p, int x0, int z0)
        {
            foreach (var v in p.Veins)
            {
                if (v.x + 3 < x0 || v.x - 3 >= x0 + S || v.z + 3 < z0 || v.z - 3 >= z0 + S) continue;
                for (int z = Mathf.Max(z0, (int)v.z - 2); z <= Mathf.Min(z0 + S - 1, (int)v.z + 2); z++)
                    for (int x = Mathf.Max(x0, (int)v.x - 2); x <= Mathf.Min(x0 + S - 1, (int)v.x + 2); x++)
                        for (int y = Mathf.Max(3, (int)v.y - 2); y <= (int)v.y + 3; y++)
                        {
                            if ((new Vector3(x, y, z) - v).sqrMagnitude > 3.9f - 1.6f * Roll(p.Shape + 19u, x, y, z)) continue;
                            int i = Chunk.Index(x - x0, y, z - z0);
                            var was = (BlockType)c.Blocks[i];
                            if (Rock(was) || was == BlockType.JungleMoss) c.Blocks[i] = (byte)BlockType.UraniumOre;
                        }
            }
        }

        // A broken little temple: steps, four pillars, and a room with three crates.
        static void Ruin(Chunk c, Plan p, int x0, int z0)
        {
            int far = RuinHalf + 1;
            if (p.X + far < x0 || p.X - far >= x0 + S || p.Z + far < z0 || p.Z - far >= z0 + S) return;
            int y0 = p.Y + 1;   // the top of its floor; one stands on y0 + 1
            for (int z = Mathf.Max(z0, p.Z - far); z <= Mathf.Min(z0 + S - 1, p.Z + far); z++)
                for (int x = Mathf.Max(x0, p.X - far); x <= Mathf.Min(x0 + S - 1, p.X + far); x++)
                {
                    int dx = x - p.X, dz = z - p.Z, ax = Mathf.Abs(dx), az = Mathf.Abs(dz), ring = Mathf.Max(ax, az), lx = x - x0, lz = z - z0;
                    void Put(int y, BlockType t) => c.Blocks[Chunk.Index(lx, y, lz)] = (byte)t;
                    float R(int y) => Roll(p.Shape + 23u, x, y, z);
                    if (ring == far) { for (int y = y0 - 4; y < y0; y++) Put(y, BlockType.RuinBrick); if (R(1) < .3f) Put(y0 - 1, BlockType.JungleMoss); continue; }
                    for (int y = y0 - 4; y <= y0; y++) Put(y, BlockType.RuinBrick);
                    if (R(2) < .22f) Put(y0, BlockType.JungleMoss);
                    for (int y = y0 + 1; y <= y0 + 7; y++) Put(y, BlockType.Air);
                    if (ax == 6 && az == 6) { int high = 2 + (int)(R(3) * 5f); for (int y = y0 + 1; y <= y0 + high; y++) Put(y, BlockType.RuinBrick); }
                    if (ring == 4)
                    {
                        bool door = ax <= 1 && dz < 0 || az <= 0 && dx > 0;
                        for (int y = y0 + 1; y <= y0 + 5; y++)
                            if (!(door && y <= y0 + 3) && R(10 + y - y0) > .07f * (y - y0)) Put(y, BlockType.RuinBrick);
                    }
                    else if (ring < 4 && R(20) > .34f) Put(y0 + 5, BlockType.RuinBrick);
                    foreach (var k in p.Crates) if (k.x == x && k.z == z) Put(k.y, BlockType.Crate);
                }
        }

        static void Plants(Chunk c, Plan p, int x0, int z0)
        {
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int wx = x0 + x, wz = z0 + z;
                    float q = p.Q(wx, wz);
                    if (q >= 1f) continue;
                    int low = p.Floor(wx, wz, q), high = Mathf.Min(p.Roof(wx, wz, q) + 1, c.HardTop[x + z * S] - 5);
                    bool ruin = Mathf.Max(Mathf.Abs(wx - p.X), Mathf.Abs(wz - p.Z)) <= RuinHalf + 1;
                    int i = Chunk.Index(x, low, z);
                    if (!ruin && c.Blocks[i] == (byte)BlockType.JungleMoss && c.Blocks[i + S * S] == (byte)BlockType.Air)
                    {
                        float roll = Roll(p.Shape + 29u, wx, 0, wz), thick = .16f + .30f * Noise.Gradient(wx / 7f, wz / 7f, p.Shape + 30u);
                        if (roll < thick) c.Blocks[i + S * S] = (byte)BlockType.JungleFern;
                        else if (roll > .985f) c.Blocks[i + S * S] = (byte)BlockType.CaveMushroom;
                    }
                    // Vines from the roof and from under the crowns.
                    for (int y = high; y > low + 4; y--)
                    {
                        if (c.Blocks[Chunk.Index(x, y, z)] != (byte)BlockType.Air) continue;
                        var over = (BlockType)c.Blocks[Chunk.Index(x, y + 1, z)];
                        if (over != BlockType.JungleLeaves && over != BlockType.JungleMoss && over != BlockType.HardStone) continue;
                        float roll = Roll(p.Shape + 31u, wx, y, wz);
                        if (roll > .15f) continue;
                        int length = 2 + (int)(roll * 70f);
                        for (int k = 0; k < length && y - k > low + 2 && c.Blocks[Chunk.Index(x, y - k, z)] == (byte)BlockType.Air; k++) c.Blocks[Chunk.Index(x, y - k, z)] = (byte)BlockType.JungleVine;
                        y -= length;
                    }
                }
        }

        // ---- the crates of the ruin -----------------------------------------------------------------------------------------------------

        /// <summary>The ruin's crates that stand in this chunk (Structures/DungeonSites.cs). Null if there are none.</summary>
        internal PlacedDungeon Site(int cx, int cz)
        {
            PlacedDungeon site = null;
            var p = At(cx * S / Grid, cz * S / Grid);
            if (p != null)
                foreach (var k in p.Crates)
                {
                    if (k.x / S != cx || k.z / S != cz) continue;
                    site ??= new PlacedDungeon { Kind = StructureKind.JungleRuin, Variant = "jungle ruin", Origin = new Vector3Int(p.X, p.Y, p.Z), Entrance = new Vector3Int(p.X, p.Y + 2, p.Z - 5) };
                    site.Crates.Add((k, Loot(k)));
                }
            return site;
        }

        static readonly DungeonLoot.Entry[] Treasure =
        {
            new DungeonLoot.Entry(ItemId.SilverCircuit, 1, 3, 5), new DungeonLoot.Entry(ItemId.SilverIngot, 4, 10, 6), new DungeonLoot.Entry(ItemId.TungstenIngot, 1, 3, 3),
            new DungeonLoot.Entry(ItemId.TitaniumIngot, 3, 8, 6), new DungeonLoot.Entry(ItemId.Diamond, 1, 3, 3), new DungeonLoot.Entry(ItemId.LithiumCell, 1, 3, 4),
            new DungeonLoot.Entry(ItemId.DataCartridge, 1, 3, 4), new DungeonLoot.Entry(ItemId.AdvancedCartridge, 1, 1, 1), new DungeonLoot.Entry(ItemId.UraniumOreChunk, 3, 7, 5),
        };

        static ItemStack[] Loot(Vector3Int at)
        {
            var rng = new System.Random((int)(Hash(77u, at.x, at.y, at.z) & 0x7FFFFFFF));
            var left = new List<DungeonLoot.Entry>(Treasure);
            var loot = new List<ItemStack>();
            for (int n = 4 + rng.Next(3); n > 0 && left.Count > 0; n--)
            {
                int all = 0; foreach (var e in left) all += e.Weight;
                int pick = rng.Next(all), k = 0;
                while (pick >= left[k].Weight) pick -= left[k++].Weight;
                loot.Add(new ItemStack { id = left[k].Item, count = left[k].Min + rng.Next(left[k].Max - left[k].Min + 1) });
                left.RemoveAt(k);
            }
            return loot.ToArray();
        }
    }
}
