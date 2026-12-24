using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// One oil cavern of tier 2: a lake of oil on the floor of a big domed cave in the regular stone, reached by a winding
    /// passage that leaves an ordinary cave. Everything is worked out from numbers here, block by block, so any chunk can
    /// build its own part of it and the chunks agree.
    ///
    /// Seen from above the lake is a ragged ellipse; q is the distance from the middle measured in "shore lines" (0 in the
    /// middle, 1 on the shore, more outside). Inside q &lt; 1 the oil is deepest in the middle. Outside the shore the floor
    /// climbs in a ring of ledges until it meets the dome of the roof at q = Qc.
    /// </summary>
    public sealed class OilLake
    {
        public int X, Z;            // centre column
        public int Top;             // y of the top layer of oil
        public int Depth;           // oil depth in the middle; shallower towards the shore
        public int CeilH;           // height of the dome over the oil, in the middle
        public int BankRise;        // how high the ledges climb above the oil between the shore and the cavern wall
        public float Qc;            // q where the cavern ends (the wall)
        public float A, B, Cos, Sin, P1, P2;
        public uint Shape;          // seed of the bumps in the floor and roof
        /// <summary>Oil blocks the lake holds.</summary>
        public int Volume;
        public int Reach;           // furthest anything of it (cavern, passage, the mouth in the cave) is from the centre

        // The passage: a line of overlapping blobs from the cave (first, three inside it) to the cavern (last).
        /// <summary>The lakes of 24 Dec 2026: caves that cross the cavern over the lake open into it. The older ones are walled off all round.</summary>
        public bool Open;
        public BlockType Liquid = BlockType.Oil, Rock = BlockType.Stone;   // tier 1 has water lakes of the same shape (WaterLakes.cs)

        public Vector3[] Path;
        public float[] PathR;
        public Vector3Int Mouth;    // the floor block (first air block) in the cave where the passage leaves it
        public Vector3Int Entry;    // the floor block where the passage opens into the cavern, on a ledge over the lake
        public float PathLength;    // blocks of passage from Mouth to Entry (about what you walk)

        /// <summary>Distance from the middle in shore lines: 1 on the shore, less inside. Includes the ragged shore.</summary>
        public float Q(int x, int z)
        {
            float dx = x + 0.5f - X, dz = z + 0.5f - Z;
            float u = (dx * Cos + dz * Sin) / A, v = (-dx * Sin + dz * Cos) / B;
            float r2 = u * u + v * v;
            if (r2 > 9f) return 3f;
            float phi = Mathf.Atan2(v, u);
            float k = 1f + 0.14f * Mathf.Sin(3f * phi + P1) + 0.07f * Mathf.Sin(5f * phi + P2);
            return Mathf.Sqrt(r2) / k;
        }

        /// <summary>How many oil blocks a column at q holds, counted down from Top (0 = outside the lake).</summary>
        public int OilDepth(float q) => q >= 1f ? 0 : Mathf.Max(1, Mathf.CeilToInt(Depth * Mathf.Sqrt(1f - q * q)));

        public int ColumnDepth(int x, int z) => OilDepth(Q(x, z));

        /// <summary>y of the top solid block of the floor: Top under the oil, then ledges climbing to BankRise above it.</summary>
        public int FloorTop(int x, int z, float q)
        {
            if (q < 1f) return Top;
            float t = Mathf.Clamp01((q - 1f) / (Qc - 1f));
            float rise = BankRise * Mathf.Pow(t, 1.4f) + 0.9f * Noise.Gradient(x / 4.5f, z / 4.5f, Shape);
            return Top + Mathf.Max(0, Mathf.RoundToInt(rise));
        }

        /// <summary>y of the top air block of the dome over this column (the dome is highest in the middle, bumpy).</summary>
        public int CeilTop(int x, int z, float q)
        {
            float e = q / Qc;
            e = e * e * e;
            float c = CeilH * Mathf.Sqrt(Mathf.Max(0f, 1f - e)) + 1.6f * Noise.Gradient(x / 6f, z / 6f, Shape ^ 0x9E3779B9u);
            return Top + 1 + Mathf.RoundToInt(c);
        }

        /// <summary>Is this block air of the cavern itself (the dome over the lake and the ledges, not the passage)?</summary>
        public bool CavernAir(int x, int y, int z)
        {
            float q = Q(x, z);
            if (q >= Qc) return false;
            int ft = FloorTop(x, z, q);
            return y > ft && y <= CeilTop(x, z, q) && CeilTop(x, z, q) - ft >= 3;
        }

        public bool IsOil(int x, int y, int z) => y <= Top && y > Top - ColumnDepth(x, z);

        /// <summary>
        /// The rock the cavern keeps for itself in this column: from 3 blocks under the oil or the floor to 3 blocks over the
        /// dome (a ring of the same thickness round the wall). It is solid rock but for the cavern air and the passage, so no
        /// other cave, lava or oil can sit next to the lake or the dome. False outside it.
        /// </summary>
        public bool Shell(int x, int z, float q, out int lo, out int hi)
        {
            lo = hi = 0;
            if (q >= Qc + 0.3f) return false;
            int ft = FloorTop(x, z, q);
            lo = q < 1f ? Top - OilDepth(q) - 2 : ft - 2;
            hi = (q < Qc ? Mathf.Max(CeilTop(x, z, q), ft) : ft) + 3;
            return true;
        }

        /// <summary>Below or at 1: this point (a block centre) is inside the passage. Squeezed vertically like the carve.</summary>
        public float TubeValue(float x, float y, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Path.Length; i++)
            {
                float dx = x - Path[i].x, dy = y - Path[i].y, dz = z - Path[i].z, r = PathR[i];
                float d = (dx * dx + dy * dy * 1.4f + dz * dz) / (r * r);
                if (d < best) best = d;
            }
            return best;
        }

        public bool InTube(int x, int y, int z) => TubeValue(x + 0.5f, y + 0.5f, z + 0.5f) <= 1f;
    }

    /// <summary>
    /// The rare oil lake of tier 2 (Oliver, 19 and 21 Dec 2026; numbers in Items/Tier2Settings.cs). A big domed cavern with a
    /// lake of oil on its floor, hidden off the side of an ordinary cave in the regular stone: from the cave you squeeze
    /// into a winding passage a few seconds long and come out on a ledge over the lake. The cavern is not a cave of its
    /// own: it only exists where a real cave of the world has a floor to hang the passage from, and its walls keep clear of
    /// every other cave, so the only way in is the passage.
    ///
    /// The world is cut into squares of OilLakeCell blocks and each holds a lake with OilLakeChance (a square whose
    /// caves offer no place for one just has none). The oil basin is rock all round, so nothing pours out when the world
    /// loads. Found with the beacon and drained with the pump (Machines/GroundPump.cs). Everything comes from the seed.
    /// </summary>
    public sealed class OilLakes
    {
        /// <summary>Nothing of a lake (cavern, passage, the cave it hangs from) is further from its centre than this.</summary>
        public const int MaxReach = 72;
        const int Attempts = 24;            // spots tried in a square
        const int Directions = 8;           // directions tried round each spot
        const float MaxCaveShare = 0.10f;   // how much of the cavern and its shell other caves may already take up
        const float EntryAt = 0.82f;        // the passage opens into the cavern this far out between the shore (1.0 / Qc) and the wall

        /// <summary>For the checks: squares that rolled a lake, and how many of them found no cave to hang it from.</summary>
        public int Planned, Failed;
        /// <summary>For the checks, why tries failed: [0] the cavern would touch other caves or the layer borders, [1] the cave floor was too far out, [2] no room at the entry, [3] no cave wall with a floor at the mouth, [4] the lake would sit outside the regular stone.</summary>
        public readonly int[] Why = new int[5];

        readonly WorldGenerator gen;
        readonly uint seed;
        readonly Dictionary<long, OilLake> cache = new Dictionary<long, OilLake>();
        readonly List<OilLake> near = new List<OilLake>();

        public OilLakes(WorldGenerator gen)
        {
            this.gen = gen;
            seed = Noise.SubSeed(gen.Seed, 43);
        }

        static int Cell => Mathf.Max(2 * MaxReach + 16, Tier2Settings.OilLakeCell);

        static long CellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>The lake of a square, or null.</summary>
        public OilLake LakeInCell(int cx, int cz)
        {
            long key = CellKey(cx, cz);
            if (cache.TryGetValue(key, out var p)) return p;
            if (cache.Count > 4096) cache.Clear();
            p = MakeLake(cx, cz);
            cache[key] = p;
            return p;
        }

        OilLake MakeLake(int cx, int cz)
        {
            int cell = Cell;
            if (cx < 0 || cz < 0 || cx * cell >= WorldSettings.SizeBlocks || cz * cell >= WorldSettings.SizeBlocks) return null;
            uint h = Noise.Mix(seed ^ Noise.Mix((uint)cx * 0x27d4eb2du ^ (uint)cz * 0x165667b1u));
            bool open = gen.Ground.New(cx * cell, cz * cell, (cx + 1) * cell, (cz + 1) * cell);   // nobody has been here: the big open kind
            if ((h & 0xFFFF) / 65536f >= (open ? Tier2Settings.OpenLakeChance : Tier2Settings.OilLakeChance)) return null;
            Planned++;
            var rng = new System.Random(unchecked((int)Noise.Mix(h ^ 0x2545F491u)));
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var p = TryPlan(cx, cz, rng, open);
                if (p != null) return p;
            }
            Failed++;
            return null;
        }

        /// <summary>
        /// One try: a spot for the lake, then a cave floor a passage's length away to hang the passage from (found first, in
        /// a real cave; the lake's depth follows from its height), then a check that the cavern fits in the rock there.
        /// </summary>
        OilLake TryPlan(int cx, int cz, System.Random rng, bool open)
        {
            int cell = Cell;
            var p = new OilLake
            {
                X = cx * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)),
                Z = cz * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)),
                Open = open,
                Depth = Mathf.Max(1, open ? Tier2Settings.OpenLakeDepth : Tier2Settings.OilLakeDepth),
                CeilH = Mathf.Max(6, open ? Tier2Settings.OpenLakeHeight : Tier2Settings.OilLakeCavernHeight),
                BankRise = 6,
            };
            if (p.X < 80 || p.Z < 80 || p.X >= WorldSettings.SizeBlocks - 80 || p.Z >= WorldSettings.SizeBlocks - 80) return null;

            // Where it can sit: in the regular stone, clear of the lava at the bottom and of the soft stone on top.
            gen.StoneLayers(p.X, p.Z, out int ht0, out int sb0);
            int lo = Mathf.Max(Caves.LavaLevel + 8 + p.Depth, ht0 + Caves.LayerMargin + 5 + p.Depth);
            int hi = sb0 - Caves.LayerMargin - 6 - p.CeilH - 3;
            if (hi < lo) return null;

            // The shore: a ragged ellipse, scaled until the lake holds about the wanted oil (within 5%).
            int target = Mathf.Max(60, open ? Tier2Settings.OpenLakeBlocks : Tier2Settings.OilLakeBlocks);
            float area = target / (p.Depth * 0.62f);
            float aspect = 1f + (float)rng.NextDouble() * 0.8f;
            p.A = Mathf.Sqrt(area / Mathf.PI * aspect);
            p.B = p.A / aspect;
            float ang0 = (float)(rng.NextDouble() * Mathf.PI);
            p.Cos = Mathf.Cos(ang0); p.Sin = Mathf.Sin(ang0);
            p.P1 = (float)(rng.NextDouble() * 6.283); p.P2 = (float)(rng.NextDouble() * 6.283);
            p.Qc = 1.7f + 0.2f * (float)rng.NextDouble();
            p.Shape = (uint)rng.Next() ^ 0x6a09e667u;
            for (int tries = 0; tries < 8; tries++)
            {
                int e = Mathf.CeilToInt(Mathf.Max(p.A, p.B) * 1.3f) + 1;
                p.Volume = 0;
                for (int z = p.Z - e; z <= p.Z + e; z++)
                    for (int x = p.X - e; x <= p.X + e; x++)
                        p.Volume += p.ColumnDepth(x, z);
                if (p.Volume > 0 && Mathf.Abs(p.Volume - target) <= target * 0.05f) break;
                float f = Mathf.Sqrt(target / (float)Mathf.Max(1, p.Volume));
                p.A *= f; p.B *= f;
            }
            if (p.Volume <= 0) return null;
            int span = Mathf.CeilToInt(Mathf.Max(p.A, p.B) * (p.Qc + 0.35f) * 1.22f) + 2;
            if (span + 8 > MaxReach) return null;

            // The passage's look: how far it bends and how long it is.
            float length = Mathf.Max(12, open ? Tier2Settings.OpenLakePassage : Tier2Settings.OilLakePassage);
            float amp = 2f + 1.2f * (float)rng.NextDouble(), bends = 1f + 0.8f * (float)rng.NextDouble();
            float phase = (float)(rng.NextDouble() * 6.283), phase2 = (float)(rng.NextDouble() * 6.283);
            float horiz = length / 1.15f;
            for (int i = 0; i < 4; i++) horiz *= length / Arc(horiz, amp, bends, phase);

            var floors = new List<int>();
            int k0 = rng.Next(Directions);
            for (int k = 0; k < Directions; k++)
            {
                float ang = (k0 + k) * (Mathf.PI * 2f / Directions) + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                float dx = Mathf.Cos(ang), dz = Mathf.Sin(ang);

                // The entry: on the ledges, EntryAt of the way out to the wall. (Heights are relative to the oil, Top = 0, for now.)
                p.Top = 0;
                float t = 80f;
                for (float tt = 2f; tt < 80f; tt += 0.5f)
                    if (p.Q(Mathf.FloorToInt(p.X + dx * tt), Mathf.FloorToInt(p.Z + dz * tt)) >= EntryAt * p.Qc) { t = tt; break; }
                int exi = Mathf.FloorToInt(p.X + dx * t), ezi = Mathf.FloorToInt(p.Z + dz * t);
                float eq = p.Q(exi, ezi);
                int rise = p.FloorTop(exi, ezi, eq);
                if (p.CeilTop(exi, ezi, eq) - rise < 5) { Why[2]++; continue; }

                // The mouth: where the passage leaves a cave, about a passage's length from the entry. It is a floor in the
                // cave's wall (the blocks toward the lake are rock, the cave is roomy beyond it). Takes the first one that fits.
                float ex = exi + 0.5f, ez = ezi + 0.5f;
                int dm0 = Mathf.RoundToInt(horiz);
                bool anyFloor = false, found = false;
                for (int dm = dm0 - 3; dm <= dm0 + 4 && !found; dm++)
                {
                    int mx = Mathf.FloorToInt(ex + dx * dm), mz = Mathf.FloorToInt(ez + dz * dm);
                    MouthFloors(mx, mz, ex, ez, dx, dz, dm, floors);
                    if (floors.Count == 0) continue;
                    anyFloor = true;

                    // Try a few of them, in a random order: the lake goes a few blocks above or below the cave floor.
                    for (int i = floors.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int tmp = floors[i]; floors[i] = floors[j]; floors[j] = tmp; }
                    for (int i = 0; i < floors.Count && i < 3 && !found; i++)
                    {
                        int yM = floors[i];
                        int yE = yM + rng.Next(-4, 5);
                        int top = yE - 1 - rise;
                        if (top < lo || top > hi) { Why[4]++; continue; }
                        p.Top = top;
                        if (!RockAllRound(p, span)) { Why[0]++; continue; }

                        BuildPath(p, ex, ez, mx + 0.5f, mz + 0.5f, yE, yM, dx, dz, amp, bends, phase, phase2, open ? 1.1f : 0f);
                        p.Entry = new Vector3Int(exi, yE, ezi);
                        p.Mouth = new Vector3Int(mx, yM, mz);
                        float reach = span;
                        for (int n = 0; n < p.Path.Length; n++)
                            reach = Mathf.Max(reach, Mathf.Sqrt((p.Path[n].x - p.X) * (p.Path[n].x - p.X) + (p.Path[n].z - p.Z) * (p.Path[n].z - p.Z)) + p.PathR[n] + 3f);
                        p.Reach = Mathf.CeilToInt(reach);
                        if (p.Reach > MaxReach) { Why[1]++; continue; }
                        found = true;
                    }
                }
                if (found) return p;
                if (!anyFloor) Why[3]++;
            }
            return null;
        }

        /// <summary>
        /// The cavern and its shell of rock (OilLake.Shell) must lie inside the regular stone and may only touch other caves
        /// a little (the share of open samples, with a skin of 2 blocks added to the caves). Stamp makes the rest solid, so
        /// where a cave does run into it, it just ends against the wall. (Sampled every 3 blocks; the caves are wider.)
        /// </summary>
        bool RockAllRound(OilLake p, int span)
        {
            var caves = gen.Caves;
            int total = 0, open = 0;
            for (int z = p.Z - span; z <= p.Z + span; z += 3)
                for (int x = p.X - span; x <= p.X + span; x += 3)
                {
                    if (!p.Shell(x, z, p.Q(x, z), out int lo, out int hi)) continue;
                    gen.StoneLayers(x, z, out int ht, out int sb);
                    if (lo < ht + Caves.LayerMargin + 2 || lo < Caves.LavaLevel + 3 || hi > sb - Caves.LayerMargin - 2) return false;
                    for (int y = lo; y <= hi; y += 3)
                    {
                        total++;
                        if (caves.RegularCaveAt(x, y, z, ht, sb, -0.7f)) open++;
                    }
                    if (total >= 60 && open > total * (p.Open ? 0.5f : 0.2f)) return false;   // no use going on
                }
            return open <= total * (p.Open ? 0.3f : MaxCaveShare);
        }

        /// <summary>The length a winding line of this look has when it runs 'horiz' blocks from end to end.</summary>
        static float Arc(float horiz, float amp, float bends, float phase)
        {
            const int N = 64;
            float len = 0f, px = 0f, pl = 0f;
            for (int i = 1; i <= N; i++)
            {
                float s = i / (float)N;
                float along = horiz * s, lat = amp * Mathf.Sin(6.2832f * bends * s + phase) * Mathf.Sin(Mathf.PI * s);
                len += Mathf.Sqrt((along - px) * (along - px) + (lat - pl) * (lat - pl));
                px = along; pl = lat;
            }
            return len;
        }

        /// <summary>
        /// Every y in the column (mx, mz) where the passage could leave a cave: the block is cave air with room over it and
        /// rock under it (worked out exactly as the carve does), the blocks 3 toward the lake at that height are rock (so
        /// this is the cave's wall, and the passage's floor meets the cave floor), and the cave is roomy 6 blocks further
        /// in (over half of a 13 x 13 block square open at head height: not a crack or a pocket). dm is how far the column is
        /// from the entry along (dx, dz).
        /// </summary>
        void MouthFloors(int mx, int mz, float ex, float ez, float dx, float dz, int dm, List<int> into)
        {
            into.Clear();
            var caves = gen.Caves;
            gen.StoneLayers(mx, mz, out int ht, out int sb);
            int wx = Mathf.FloorToInt(ex + dx * (dm - 3)), wz = Mathf.FloorToInt(ez + dz * (dm - 3));    // toward the lake
            int fx = Mathf.FloorToInt(ex + dx * (dm + 6)), fz = Mathf.FloorToInt(ez + dz * (dm + 6));    // deeper into the cave
            gen.StoneLayers(wx, wz, out int wht, out int wsb);
            for (int y = Mathf.Max(ht + Caves.LayerMargin + 3, Caves.LavaLevel + 6); y + 3 <= sb - Caves.LayerMargin; y++)
            {
                // the cheap test first, then the exact one
                if (!caves.RegularCaveAt(mx, y, mz, ht, sb, 0f) || !caves.RegularCaveAt(mx, y + 2, mz, ht, sb, 0f) || caves.RegularCaveAt(mx, y - 1, mz, ht, sb, 0f)) continue;
                if (!caves.RegularCaveExact(mx, y, mz, ht, sb) || !caves.RegularCaveExact(mx, y + 1, mz, ht, sb) || !caves.RegularCaveExact(mx, y + 2, mz, ht, sb)) continue;
                if (caves.RegularCaveExact(mx, y - 1, mz, ht, sb)) continue;
                if (caves.RegularCaveExact(wx, y, wz, wht, wsb) || caves.RegularCaveExact(wx, y + 1, wz, wht, wsb)) continue;
                int open = 0;
                for (int oz = -6; oz <= 6; oz += 3)
                    for (int ox = -6; ox <= 6; ox += 3)
                        if (caves.RegularCaveAt(fx + ox, y + 1, fz + oz, ht, sb, 0f)) open++;
                if (open >= 14) into.Add(y);
            }
        }

        /// <summary>The passage's centre line: from three blocks inside the cave out to the entry, bending to either side on the way.</summary>
        internal static void BuildPath(OilLake p, float ex, float ez, float ax, float az, int yE, int yA, float dx, float dz, float amp, float bends, float phase, float phase2, float wider)
        {
            const int Back = 3;   // blobs run on inside the cave, so the passage surely opens into it
            float horiz = Mathf.Sqrt((ex - ax) * (ex - ax) + (ez - az) * (ez - az));
            int n = Mathf.Max(4, Mathf.CeilToInt(horiz));
            var pts = new Vector3[n + 1 + Back];
            var rr = new float[pts.Length];
            float px = -dz, pz = dx;   // sideways
            float len = 0f;
            for (int i = -Back; i <= n; i++)
            {
                float s = i / (float)n, sc = Mathf.Clamp01(s);
                float lat = amp * Mathf.Sin(6.2832f * bends * sc + phase) * Mathf.Sin(Mathf.PI * sc);
                float x = ax + (ex - ax) * s + px * lat, z = az + (ez - az) * s + pz * lat;
                float r = 2.1f + wider + 0.3f * Mathf.Sin(sc * 9f + phase2);     // 1.8 to 2.4: wide enough to walk, tight enough to feel like a squeeze
                float floor = Mathf.Lerp(yA, yE, sc * sc * (3f - 2f * sc));
                var pt = new Vector3(x, floor + r / Mathf.Sqrt(1.4f), z);   // the blob sits on the floor
                pts[i + Back] = pt; rr[i + Back] = r;
                if (i > -Back && i - 1 >= 0) len += Vector3.Distance(pt, pts[i + Back - 1]);
            }
            p.Path = pts; p.PathR = rr; p.PathLength = len;
        }

        /// <summary>Lakes that may reach into the box [x0, x1] x [z0, z1].</summary>
        public void LakesNear(int x0, int z0, int x1, int z1, List<OilLake> into)
        {
            into.Clear();
            int cell = Cell;
            int c0x = Mathf.FloorToInt((x0 - MaxReach) / (float)cell), c1x = Mathf.FloorToInt((x1 + MaxReach) / (float)cell);
            int c0z = Mathf.FloorToInt((z0 - MaxReach) / (float)cell), c1z = Mathf.FloorToInt((z1 + MaxReach) / (float)cell);
            for (int cz = c0z; cz <= c1z; cz++)
                for (int cx = c0x; cx <= c1x; cx++)
                {
                    var p = LakeInCell(cx, cz);
                    if (p == null) continue;
                    if (p.X + p.Reach < x0 || p.X - p.Reach > x1 || p.Z + p.Reach < z0 || p.Z - p.Reach > z1) continue;
                    into.Add(p);
                }
        }

        static bool Open(BlockType b) => b == BlockType.Air || b == BlockType.Water || b == BlockType.Lava;

        /// <summary>Puts the lakes near this chunk into it. Call after the caves and the other oil.</summary>
        public void Stamp(Chunk c)
        {
            const int S = Chunk.S;
            int bx = c.X * S, bz = c.Z * S;
            LakesNear(bx, bz, bx + S - 1, bz + S - 1, near);
            foreach (var p in near) StampLake(c, p);
        }

        readonly float[] around = new float[Chunk.S * Chunk.S];

        internal void StampLake(Chunk c, OilLake p)
        {
            const int S = Chunk.S;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++) around[z * S + x] = p.Q(c.X * S + x, c.Z * S + z);
            StampLake(c, p, c.X * S, c.Z * S, around);
        }

        void StampLake(Chunk c, OilLake p, int bx, int bz, float[] q)
        {
            const int S = Chunk.S;
            byte oil = (byte)p.Liquid, air = (byte)BlockType.Air, stone = (byte)p.Rock;

            // 1. The shell: whatever else is in it (a cave, lava, the oil of an ordinary pool from World/OilPools.cs) turns
            //    to rock, so nothing can pour into the lake or out of it, and no other cave opens into the cavern. Where a
            //    cave runs into it, it ends against the wall. The same blocks in every chunk, so the chunk edges agree.
            //    (The cavern is inside the regular stone, so the rock is regular stone.)
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    if (!p.Shell(bx + x, bz + z, q[z * S + x], out int lo, out int hi)) continue;
                    int closed = p.Open ? Mathf.Max(p.Top + 1, p.FloorTop(bx + x, bz + z, q[z * S + x])) : hi;   // up to here everything is walled off
                    for (int y = Mathf.Max(1, lo); y <= hi && y < Chunk.H - 1; y++)
                    {
                        int i = Chunk.Index(x, y, z);
                        byte b = c.Blocks[i];
                        if (b == (byte)BlockType.Air ? y <= closed : b == (byte)BlockType.Oil || Open((BlockType)b)) c.Blocks[i] = stone;
                    }
                }
            StampTube(c, p, bx, bz, q, 2.5f, false);   // pool oil near the passage too

            // 2. The cavern: air from the floor (the ledges, or the oil) up to the dome.
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    float qq = q[z * S + x];
                    if (qq >= p.Qc) continue;
                    int wx = bx + x, wz = bz + z;
                    int ft = p.FloorTop(wx, wz, qq), ct = p.CeilTop(wx, wz, qq);
                    if (ct - ft < 3) continue;
                    for (int y = ft + 1; y <= ct && y < Chunk.H - 1; y++) c.Blocks[Chunk.Index(x, y, z)] = air;
                }

            // 3. The passage.
            StampTube(c, p, bx, bz, q, 0f, true);

            // 4. The oil.
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int d = p.OilDepth(q[z * S + x]);
                    for (int y = p.Top; y > p.Top - d; y--) c.Blocks[Chunk.Index(x, y, z)] = oil;
                }
        }

        /// <summary>
        /// The passage, as blobs along its centre line. carve = true: they become air (never where oil goes). Otherwise,
        /// extra is added to their radius and any oil in them turns to rock.
        /// </summary>
        void StampTube(Chunk c, OilLake p, int bx, int bz, float[] q, float extra, bool carve)
        {
            const int S = Chunk.S;
            byte oil = (byte)p.Liquid;
            for (int i = 0; i < p.Path.Length; i++)
            {
                var pt = p.Path[i];
                float r = p.PathR[i] + extra, r2 = r * r;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(pt.x - r) - bx), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(pt.x + r) - bx);
                int z0 = Mathf.Max(0, Mathf.FloorToInt(pt.z - r) - bz), z1 = Mathf.Min(S - 1, Mathf.CeilToInt(pt.z + r) - bz);
                if (x0 > x1 || z0 > z1) continue;
                int y0 = Mathf.Max(1, Mathf.FloorToInt(pt.y - r)), y1 = Mathf.Min(Chunk.H - 2, Mathf.CeilToInt(pt.y + r));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                        {
                            float ddx = bx + x + 0.5f - pt.x, ddy = y + 0.5f - pt.y, ddz = bz + z + 0.5f - pt.z;
                            if (ddx * ddx + ddy * ddy * 1.4f + ddz * ddz > r2) continue;
                            int idx = Chunk.Index(x, y, z);
                            if (carve)
                            {
                                if (c.Blocks[idx] == oil) continue;
                                if (y <= p.Top && q[z * S + x] < 1.3f) continue;   // never into the basin or the bank it sits in
                                c.Blocks[idx] = (byte)BlockType.Air;
                            }
                            else if (c.Blocks[idx] == oil) c.Blocks[idx] = (byte)gen.StoneAt(bx + x, y, bz + z);
                        }
            }
        }

        /// <summary>Lakes (count, average oil blocks) in a square of the world, for the checks.</summary>
        public void Count(int x0, int z0, int size, out int lakes, out long blocks, out float chunks)
        {
            lakes = 0; blocks = 0;
            int cell = Cell, cells = 0;
            for (int cz = Mathf.Max(0, z0 / cell); cz < (z0 + size) / cell; cz++)
                for (int cx = Mathf.Max(0, x0 / cell); cx < (x0 + size) / cell; cx++)
                {
                    cells++;
                    var p = LakeInCell(cx, cz);
                    if (p == null) continue;
                    lakes++;
                    blocks += p.Volume;
                }
            chunks = cells * (float)(cell * cell) / (Chunk.S * Chunk.S);
        }
    }
}
