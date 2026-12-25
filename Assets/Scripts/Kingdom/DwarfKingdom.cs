using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The kingdom of the fallen dwarfs (Oliver, 25 Dec 2026): a great gate of green stone cut into a mountain, two giant dwarfs beside it (one
    /// has lost his head), and behind it a chasm hall: bridges on two heights, galleries, pillars as thick as towers, a pool far below,
    /// and rooms on both sides: library, forge, sleeping hall, crypt, throne. Everything is cracked, half the lamps are out, and lone
    /// hunting spiders have moved in. In one workshop there is still light: there lives the last dwarf (Craftsman.cs).
    ///
    /// Everything you can walk through has a shell of dwarf stone two blocks thick, and nothing breaks that: the gate is the only way in.
    /// Only the blocks and who is where: BigSites.cs finds the mountain. The same seed always gives the same kingdom.
    /// </summary>
    public sealed class DwarfKingdom
    {
        public const int Width = 76, Depth = 122, GateZ = 26, GateHeight = 38;
        const int F = 30, L1 = F - 12, L2 = F - 24, Tall = F + 52, Mid = Width / 2;      // the gate's floor, the lower gallery, the bottom
        const int HX0 = 22, HX1 = 53, HZ0 = 44, HZ1 = 99;                               // the chasm
        const int LX0 = 4, LX1 = 19, RX0 = 56, RX1 = 71;                                // the rooms left and right of it
        const BlockType Stone = BlockType.DwarfStone, Rune = BlockType.DwarfRune, Cracked = BlockType.DwarfCracked, Lamp = BlockType.DwarfLamp, Half = BlockType.DwarfHalf, Air = BlockType.Air;

        readonly SiteVolume v = new SiteVolume(Width, Tall, Depth, F);
        readonly System.Random rng;
        readonly uint grain;
        DwarfKingdom(int seed) { rng = new System.Random(seed); grain = (uint)rng.Next(); }

        /// <summary>How high above the gate's floor the rock has to reach at this column, so that no hall breaks through the hillside.</summary>
        public static int RoofAt(int x, int z) => z < HZ0 ? Mathf.Abs(x - Mid) < 12 ? 13 : 0 : z > HZ1 + 1 ? Mathf.Abs(x - Mid) < 16 ? 15 : 0 : x >= HX0 - 2 && x <= HX1 + 2 ? 18 : 9;

        public static SiteVolume Build(int seed)
        {
            var k = new DwarfKingdom(seed);
            k.Hollow();
            k.Shell();
            k.Hall();
            k.Rooms();
            k.Throne();
            k.Forecourt();
            k.Gate();
            foreach (int s in new[] { -1, 1 }) k.Statue(s < 0 ? Mid - 17 : Mid + 16, 18, s > 0);
            k.Age();
            k.MoreSpiders();
            k.v.Entrance = new Vector3Int(Mid, F + 1, 12);
            k.v.RockFrom = GateZ; k.v.Done();
            return k.v;
        }

        bool Chance(double p) => rng.NextDouble() < p;
        void Carve(int x0, int y0, int z0, int x1, int y1, int z1) => v.Box(x0, y0, z0, x1, y1, z1, Air);
        /// <summary>A pointed arch cut through a wall, 'high' in the middle.</summary>
        void Arch(int x0, int x1, int y, int high, int z0, int z1)
        {
            float mid = (x0 + x1) / 2f, half = (x1 - x0) / 2f + 0.5f;
            for (int x = x0; x <= x1; x++)
            {
                float off = Mathf.Abs(x - mid) / half;
                int top = Mathf.Max(3, Mathf.RoundToInt(high - high * 0.45f * off * off * 1.3f));
                Carve(x, y + 1, z0, x, y + top, z1);
            }
        }

        // ---- the hollow, and the shell round it ------------------------------------------------------------------------------------

        static int Vault(int x) => F + 16 - Mathf.RoundToInt(Mathf.Max(0f, Mathf.Abs(x - 37.5f) - 4f) * 0.6f);
        readonly struct Cell { public readonly string Name; public readonly int Side, Z, L; public Cell(string n, int side, int z, int l) { Name = n; Side = side; Z = z; L = l; } }
        static readonly Cell[] Halls =
        {
            new Cell("library", 0, 46, F), new Cell("sleeping hall", 0, 64, F), new Cell("mess", 0, 82, F), new Cell("armoury", 1, 46, F), new Cell("forge", 1, 64, F),
            new Cell("store", 0, 46, L1), new Cell("crypt", 0, 64, L1), new Cell("workshop", 1, 64, L1), new Cell("counting room", 1, 82, L1),
            new Cell("brewery", 0, 64, L2), new Cell("vault", 1, 46, L2),
        };

        void Hollow()
        {
            for (int x = HX0; x <= HX1; x++) Carve(x, L2 + 1, HZ0, x, Vault(x), HZ1);
            // gate, vestibule, and the arch to the hall
            Carve(Mid - 7, F + 1, 35, Mid + 6, F + 9, 42); Carve(Mid - 5, F + 10, 35, Mid + 4, F + 10, 42);
            Arch(Mid - 4, Mid + 3, F, 8, 43, 43);
            foreach (var r in Halls)
            {
                int x0 = r.Side == 0 ? LX0 : RX0, x1 = r.Side == 0 ? LX1 : RX1;
                Carve(x0, r.L + 1, r.Z, x1, r.L + 6, r.Z + 15);
                int dz = r.Z + 7;
                Carve(r.Side == 0 ? LX1 + 1 : HX1 + 1, r.L + 1, dz, r.Side == 0 ? HX0 - 1 : RX0 - 1, r.L + 4, dz + 2);
                v.Set(r.Side == 0 ? LX1 + 1 : HX1 + 1, r.L + 4, dz, Stone); v.Set(r.Side == 0 ? LX1 + 1 : HX1 + 1, r.L + 4, dz + 2, Stone);
            }
            Carve(Mid - 13, F + 1, 103, Mid + 12, F + 12, 118);
            Arch(Mid - 4, Mid + 3, F, 9, 100, 102);
        }

        // Every wall that touches the hollow becomes dwarf stone, two blocks deep.
        void Shell()
        {
            int w = v.W, h = v.H, d = v.D;
            var near = new bool[w * h * d];
            for (int y = 0; y < h; y++) for (int z = 0; z < d; z++) for (int x = 0; x < w; x++) near[(y * d + z) * w + x] = v.Cells[(y * d + z) * w + x] == (byte)Air;
            foreach (int step in new[] { 1, w, w * d })
                for (int pass = 0; pass < 2; pass++)
                {
                    var from = (bool[])near.Clone();
                    for (int i = step; i < from.Length - step; i++) near[i] |= from[i - step] | from[i + step];
                }
            for (int i = 0; i < near.Length; i++) if (near[i] && v.Cells[i] == SiteVolume.Keep) v.Cells[i] = (byte)Stone;
        }

        // ---- the chasm hall ---------------------------------------------------------------------------------------------------------

        // One step of a parapet: mostly there, sometimes broken down to half, sometimes gone.
        void Rail(int x, int y, int z) { double r = rng.NextDouble(); if (!v.Air(x, y + 1, z)) return; if (r < 0.72) v.Set(x, y + 1, z, Stone); else if (r < 0.86) v.Set(x, y + 1, z, Half); }

        void Hall()
        {
            // galleries along all four walls on both upper levels, with a parapet where no bridge or stair leaves them
            foreach (int l in new[] { F, L1 })
            {
                v.Box(HX0, l, HZ0, HX0 + 2, l, HZ1, Stone); v.Box(HX1 - 2, l, HZ0, HX1, l, HZ1, Stone);
                v.Box(HX0, l, HZ0, HX1, l, HZ0 + 2, Stone); v.Box(HX0, l, HZ1 - 2, HX1, l, HZ1, Stone);
                for (int z = HZ0 + 3; z <= HZ1 - 3; z++)
                {
                    if (z % 6 == 0) { v.Set(HX0, l - 1, z, Stone); v.Set(HX0 + 1, l - 1, z, Stone); v.Set(HX0, l - 2, z, Stone); v.Set(HX1, l - 1, z, Stone); v.Set(HX1 - 1, l - 1, z, Stone); v.Set(HX1, l - 2, z, Stone); }
                }
            }
            // four pillars like towers
            foreach (int x in new[] { 29, 42 }) foreach (int z in new[] { 63, 77 })
            {
                for (int y = L2; y <= Vault(x) + 2; y++)
                {
                    bool wide = y < L2 + 3 || y > Vault(x) - 3;
                    v.Box(x, y, z, x + 4, y, z + 4, Stone);
                    if (wide) for (int k = -1; k <= 5; k++) foreach (var (a, b) in new[] { (x + k, z - 1), (x + k, z + 5), (x - 1, z + k), (x + 5, z + k) }) if (k >= 0 && k <= 4 && a > HX0 + 5 && a < HX1 - 5) v.Set(a, y, b, Stone);
                    if (!wide && y % 8 == 0) { v.Box(x, y, z, x + 4, y, z + 4, Rune); }
                    if (!wide && y % 12 == 5) foreach (var (a, b) in new[] { (x + 2, z - 1), (x + 2, z + 5) }) { v.Set(a, y, b, Chance(0.65) ? Lamp : Stone); }
                }
            }
            // the great bridge, straight across, on three piers
            foreach (int z in new[] { 52, 72, 92 }) v.Box(36, L2, z - 1, 39, F, z + 1, Stone);
            for (int z = HZ0 + 3; z <= HZ1 - 3; z++)
            {
                float u = Mathf.Repeat((z - 52) / 20f, 1f);
                int thick = 1 + Mathf.RoundToInt(6f * Mathf.Pow(Mathf.Abs(u * 2f - 1f), 2.2f));
                v.Box(36, F - thick, z, 39, F, z, Stone);
                v.Box(35, F, z, 40, F, z, Stone);
                if (z % 10 == 2) foreach (int x in new[] { 35, 40 }) { v.Box(x, F + 1, z, x, F + 2, z, Stone); v.Set(x, F + 3, z, Chance(0.6) ? Lamp : Air); }
                else if (z < 70 || z > 73) { Rail(35, F, z); Rail(40, F, z); }
            }
            // a cross bridge on top: its right half fell down long ago
            v.Box(HX0 + 3, F, 70, 34, F, 73, Stone); v.Box(41, F, 70, 44, F, 73, Stone); v.Box(47, F, 70, HX1 - 3, F, 73, Stone);
            foreach (var (x, z) in new[] { (45, 70), (45, 72), (45, 73), (46, 72), (46, 70), (46, 71) }) if (Chance(0.5)) v.Set(x, F, z, Stone);
            for (int x = HX0 + 5; x <= HX1 - 3; x++) foreach (int z in new[] { 70, 73 }) if (v.Solid(x, F, z) && (x < 34 || x > 41)) Rail(x, F, z);
            // two bridges on the lower level
            foreach (int z in new[] { 57, 85 })
            {
                for (int x = HX0 + 3; x <= HX1 - 3; x++)
                {
                    int thick = 1 + Mathf.RoundToInt(4f * Mathf.Pow(Mathf.Abs((x - 37.5f) / 13f), 2.4f));
                    for (int y = L1 - thick + 1; y <= L1; y++) if (x > 28 && x < 47 || y == L1) v.Box(x, y, z, x, y, z + 3, Stone);
                    if (x > 28 && x < 47) { Rail(x, L1, z); Rail(x, L1, z + 3); }
                }
                foreach (int x in new[] { 32, 43 }) foreach (int q in new[] { z, z + 3 }) { v.Box(x, L1 + 1, q, x, L1 + 2, q, Stone); v.Set(x, L1 + 3, q, Chance(0.55) ? Lamp : Air); }
            }
            // stairs: down the left wall to the lower gallery, down the right wall to the bottom
            v.Box(25, F, 59, 27, F, 61, Stone);
            for (int i = 0; i < 24; i++) Flight(25, 27, 62 + i, F, i);
            for (int i = 0; i < 24; i++) Flight(48, 50, 84 - i, L1, i);
            // parapets of the galleries, not where you step off them
            for (int z = HZ0 + 3; z <= HZ1 - 3; z++)
            {
                if ((z < 59 || z > 61) && (z < 70 || z > 73)) Rail(HX0 + 2, F, z);
                if (z < 70 || z > 73) Rail(HX1 - 2, F, z);
                if (z < 57 || z > 60 && z < 85 || z > 88) { Rail(HX0 + 2, L1, z); Rail(HX1 - 2, L1, z); }
            }
            for (int x = HX0 + 3; x <= HX1 - 3; x++) { if (x < 35 || x > 40) { Rail(x, F, HZ0 + 2); Rail(x, F, HZ1 - 2); } Rail(x, L1, HZ0 + 2); Rail(x, L1, HZ1 - 2); }
            // the pool, with steps out of it
            v.Box(33, L2 - 5, 60, 42, L2, 84, Stone);
            for (int z = 61; z <= 83; z++) for (int x = 34; x <= 41; x++)
            {
                if (x >= 36 && x <= 39 && z >= 71 && z <= 73) continue;
                int deep = Mathf.Min(3, (z - 60) / 2 + 1);
                v.Box(x, L2 - 4, z, x, L2, z, Stone);
                v.Box(x, L2 - deep + 1, z, x, L2, z, BlockType.Water);
                v.Set(x, L2, z, z < 63 ? Half : BlockType.Water);
                if (z < 63) v.Set(x, L2 - 1, z, Stone);
            }
            // a pillar that fell over, and heaps of rubble
            for (int x = 24; x <= 31; x++) for (int y = 0; y < 3; y++) for (int z = 0; z < 3; z++) if (!(y == 2 && z != 1) && !(x > 29 && Chance(0.5))) v.Set(x, L2 + 1 + y, 91 + z, y == 1 && x % 4 == 0 ? Rune : Stone);
            for (int k = 0; k < 16; k++) Rubble(rng.Next(HX0 + 2, HX1 - 1), L2, rng.Next(HZ0 + 2, HZ1 - 1), 1 + rng.Next(2));
            for (int k = 0; k < 5; k++) Rubble(HX0 + (k % 2 == 0 ? 0 : HX1 - HX0), k < 3 ? F : L1, rng.Next(HZ0 + 3, HZ1 - 3), 1);
            // lamps in the walls, and great ones that hang from the vault
            for (int z = HZ0 + 5; z < HZ1; z += 9)
                foreach (int l in new[] { F, L1, L2 })
                    foreach (int x in new[] { HX0 - 1, HX1 + 1 })
                        if (v.Is(x, l + 3, z, Stone)) { v.Set(x, l + 3, z, Chance(0.5) ? Lamp : Rune); v.Set(x, l + 2, z, Rune); }
            foreach (int x in new[] { 28, 47 })
                foreach (int z in new[] { 55, 73, 91 })
                {
                    int low = F + 6 - rng.Next(4);
                    v.Box(x, low + 1, z, x, Vault(x), z, Stone);
                    if (Chance(0.75)) { v.Set(x, low, z, Lamp); foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) v.Set(x + a, low + 1, z + b, Rune); }
                }
            // ribs of runes over the vault
            for (int z = HZ0 + 6; z < HZ1; z += 12) for (int x = HX0; x <= HX1; x++) if (v.Air(x, Vault(x), z)) v.Set(x, Vault(x), z, x % 5 == 0 ? Rune : Stone);
            foreach (var p in new[] { new Vector3Int(30, L2 + 1, 50), new Vector3Int(46, L2 + 1, 94), new Vector3Int(38, L1 + 1, 98), new Vector3Int(23, F + 1, 92), new Vector3Int(52, F + 1, 84), new Vector3Int(23, L1 + 1, 52) }) Spider(p);
            // the vestibule: four pillars, a guard's crate
            foreach (int x in new[] { Mid - 5, Mid + 4 }) foreach (int z in new[] { 36, 41 }) { v.Box(x, F + 1, z, x, F + 9, z, Stone); v.Set(x, F + 4, z, Chance(0.7) ? Lamp : Rune); }
            v.Box(Mid - 1, F, 35, Mid, F, 43, Rune);
            Rubble(Mid - 7, F, 39, 1);
            v.Crate(new Vector3Int(Mid + 6, F + 1, 39), "a gate guard's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 3));
        }

        // Half a block down for each block forward. The block under your feet, and air over it.
        void Flight(int x0, int x1, int z, int from, int i)
        {
            int down = (i + 1) / 2;               // step i stands half, one, one and a half ... blocks lower than 'from'
            bool half = i % 2 == 0;
            for (int x = x0; x <= x1; x++)
            {
                v.Set(x, from - down, z, Stone);
                if (half) { v.Set(x, from - down, z, Half); v.Set(x, from - down - 1, z, Stone); }
                for (int y = from - down + 1; y <= from - down + 4; y++) if (v.Is(x, y, z, Stone) && y < from) v.Set(x, y, z, Air);
                if (i % 6 == 5) for (int y = from - down - 1; y > L2 && y > from - down - 4; y--) if (v.Air(x, y, z)) v.Set(x, y, z, Stone);
            }
        }

        void Rubble(int x, int y, int z, int size)
        {
            for (int a = -size; a <= size; a++) for (int b = -size; b <= size; b++)
            {
                int far = Mathf.Abs(a) + Mathf.Abs(b);
                if (far > size + 1 || Chance(0.25) || !v.Air(x + a, y + 1, z + b) || !v.Solid(x + a, y, z + b)) continue;
                if (far == 0 && size > 1) { v.Set(x, y + 1, z, Cracked); v.Set(x, y + 2, z, Half); }
                else v.Set(x + a, y + 1, z + b, far < size ? Cracked : Half);
            }
        }

        void Spider(Vector3Int feet) { if (v.Air(feet.x, feet.y, feet.z) && v.Solid(feet.x, feet.y - 1, feet.z)) v.Mark(MarkerKind.Spider, feet); else Nudge(feet); }
        void Nudge(Vector3Int feet)
        {
            for (int r = 1; r < 5; r++) for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
                if (v.Air(feet.x + a, feet.y, feet.z + b) && v.Air(feet.x + a, feet.y + 1, feet.z + b) && v.Solid(feet.x + a, feet.y - 1, feet.z + b)) { v.Mark(MarkerKind.Spider, feet + new Vector3Int(a, 0, b)); return; }
        }

        // More of them in the ruined rooms, on the bridges and galleries and at the bottom: never two together, none by the gate or in the last dwarf's room.
        void MoreSpiders()
        {
            var home = System.Array.Find(Halls, r => r.Name == "workshop");
            var at = new List<Vector3Int>();
            foreach (var m in v.Markers) if (m.Kind == MarkerKind.Spider) at.Add(m.Pos);
            for (int t = 0; t < 6000 && at.Count < KingdomSettings.Spiders; t++)
            {
                int level = t % 3 == 0 ? F : t % 3 == 1 ? L1 : L2, x, z;
                if (rng.Next(2) == 0) { x = rng.Next(HX0 + 1, HX1); z = rng.Next(HZ0 + 6, HZ1 + 16); }
                else { var r = Halls[rng.Next(Halls.Length)]; if (r.Name == home.Name) continue; level = r.L; x = (r.Side == 0 ? LX0 : RX0) + rng.Next(2, 14); z = r.Z + rng.Next(2, 14); }
                var p = new Vector3Int(x, level + 1, z);
                if (level == home.L && x > RX0 - 8 && z > home.Z - 4 && z < home.Z + 20) continue;
                bool free = true;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) free &= v.Air(x + a, p.y, z + b) && v.Air(x + a, p.y + 1, z + b) && v.Is(x + a, level, z + b, Stone);
                foreach (var o in at) free &= (o - p).magnitude >= KingdomSettings.SpiderApart;
                if (!free) continue;
                at.Add(p); v.Mark(MarkerKind.Spider, p);
            }
        }

        // ---- the rooms -----------------------------------------------------------------------------------------------------------------

        void Rooms()
        {
            foreach (var r in Halls)
            {
                int x0 = r.Side == 0 ? LX0 : RX0, x1 = x0 + 15, z0 = r.Z, z1 = z0 + 15, y = r.L, mx = x0 + 7, mz = z0 + 8;
                int far = r.Side == 0 ? x0 : x1, way = r.Side == 0 ? 1 : -1;                // the wall across from the door, and the way back from it
                bool home = r.Name == "workshop";
                Vector3Int P(int a, int up, int b) => new Vector3Int(far + way * a, y + up, z0 + b);     // a: blocks from the far wall, b: along it
                void B(int a, int up, int b, BlockType t) => v.Set(P(a, up, b), t);
                // four pillars in the corners, lamps in the walls
                foreach (int x in new[] { x0, x1 }) foreach (int z in new[] { z0, z1 }) for (int k = 1; k <= 6; k++) v.Set(x, y + k, z, k == 3 ? Rune : Stone);
                foreach (int z in new[] { z0 - 1, z1 + 1 }) foreach (int x in new[] { x0 + 4, x0 + 11 }) if (v.Is(x, y + 3, z, Stone)) v.Set(x, y + 3, z, home || Chance(0.45) ? Lamp : Rune);
                if (!home) { Rubble(mx + rng.Next(-4, 5), y, z0 + 2 + rng.Next(12), 1); if (Chance(0.6)) Rubble(mx + rng.Next(-5, 6), y, z0 + 2 + rng.Next(12), 1); }
                switch (r.Name)
                {
                    case "library":   // tall shelves of wood in rows, half of them fallen
                        for (int row = 0; row < 3; row++)
                            for (int b = 2; b <= 13; b++) { if (b == 7 || b == 8 || b == 9) continue; int high = Chance(0.2) ? 1 : 3; for (int k = 1; k <= high; k++) B(2 + row * 4, k, b, k == 2 ? BlockType.Planks : BlockType.PineLog); }
                        for (int a = 5; a <= 6; a++) B(a, 1, 8, BlockType.Planks);
                        v.Crate(P(0, 1, 8), "a chest of books", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 4));
                        Spider(P(8, 1, 2));
                        break;
                    case "sleeping hall":   // stone beds with a wooden head
                        foreach (int b in new[] { 1, 4, 11, 14 }) foreach (int a in new[] { 1, 6, 11 }) { if (Chance(0.2)) continue; B(a, 1, b, Half); B(a + 1, 1, b, Half); B(a, 2, b, Air); B(a, 1, b, BlockType.PineLog); }
                        v.Crate(P(0, 1, 7), "a soldier's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 3));
                        Spider(P(8, 1, 8));
                        break;
                    case "mess":
                        for (int b = 3; b <= 12; b++) { if (Chance(0.12)) continue; B(5, 1, b, BlockType.Planks); B(6, 1, b, BlockType.Planks); if (b % 2 == 0) { B(3, 1, b, Half); B(8, 1, b, Half); } }
                        B(0, 1, 7, BlockType.ClayKiln); B(0, 1, 9, BlockType.ClayKiln);
                        v.Crate(P(0, 1, 3), "the kitchen's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 3));
                        break;
                    case "armoury":
                        for (int b = 2; b <= 13; b += 2) { B(0, 1, b, Stone); B(0, 2, b, b % 4 == 0 ? Rune : Stone); if (b != 8) B(6, 1, b, Half); }
                        B(10, 1, 3, BlockType.Anvil);
                        v.Crate(P(1, 1, 8), "the armoury's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 5));
                        Spider(P(4, 1, 12));
                        break;
                    case "forge":   // a great cold hearth under a hood, anvils before it
                        for (int b = 4; b <= 11; b++) for (int a = 0; a <= 2; a++) { B(a, 1, b, a == 2 ? Half : Stone); B(a, 5, b, Stone); B(a, 6, b, Stone); }
                        for (int b = 6; b <= 9; b++) for (int a = 0; a <= 1; a++) B(a, 1, b, b == 7 && a == 0 ? Lamp : BlockType.CoalOre);
                        foreach (int b in new[] { 4, 11 }) for (int k = 1; k <= 5; k++) B(2, k, b, k == 3 ? Rune : Stone);
                        B(6, 1, 5, BlockType.Anvil); B(6, 1, 10, BlockType.Anvil); B(9, 1, 2, BlockType.CraftingTable);
                        v.Crate(P(9, 1, 14), "the smith's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 5));
                        break;
                    case "store":
                        foreach (var (a, b) in new[] { (1, 2), (1, 3), (2, 2), (4, 1), (1, 12), (2, 13), (5, 13), (8, 1), (9, 1) }) { B(a, 1, b, BlockType.PineLog); if (Chance(0.4)) B(a, 2, b, BlockType.PineLog); }
                        v.Crate(P(1, 1, 8), "stores", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 4));
                        Spider(P(6, 1, 6));
                        break;
                    case "crypt":   // the old kings, in stone coffins with a rune at the head
                        foreach (int b in new[] { 2, 5, 11, 14 }) for (int a = 2; a <= 10; a += 4) { bool open = Chance(0.3); B(a, 1, b, Rune); B(a + 1, 1, b, open ? Half : Stone); B(a + 2, 1, b, open ? Half : Stone); }
                        B(0, 1, 8, Stone); B(0, 2, 8, Rune); B(0, 3, 8, Lamp);
                        v.Crate(P(1, 1, 8), "gifts for the dead", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 5));
                        Spider(P(7, 1, 8));
                        break;
                    case "workshop":   // the last dwarf's: warm, tidy, lived in
                        foreach (int b in new[] { 4, 5, 6, 10, 11, 12 }) B(9, 1, b, BlockType.Planks);          // his counter, open in the middle
                        B(9, 1, 3, Stone); B(9, 2, 3, Lamp); B(9, 1, 13, Stone); B(9, 2, 13, Lamp);
                        B(0, 1, 5, BlockType.Anvil); B(0, 1, 10, BlockType.CraftingTable); B(0, 1, 11, BlockType.CraftingTable); B(0, 1, 7, Stone); B(0, 1, 8, BlockType.ClayKiln); B(0, 1, 9, Stone); B(0, 2, 7, Stone); B(0, 2, 9, Stone); B(0, 2, 8, Rune); B(0, 3, 8, Lamp);
                        for (int k = 1; k <= 3; k++) foreach (int a in new[] { 3, 4, 5 }) B(a, k, 0, k == 2 ? BlockType.Planks : BlockType.PineLog);
                        B(3, 1, 15, BlockType.Planks); B(4, 1, 15, BlockType.PineLog);                                // his bed
                        for (int a = 5; a <= 12; a++) B(a, 0, 8, Rune);
                        v.Mark(MarkerKind.Craftsman, P(6, 1, 8), "the last dwarf", way > 0 ? 90f : 270f);
                        break;
                    case "counting room":
                        for (int b = 4; b <= 11; b++) if (b != 7 && b != 8) B(4, 1, b, BlockType.Planks);
                        for (int k = 0; k < 7; k++) B(1 + rng.Next(3), 1, 2 + rng.Next(12), Half);
                        v.Crate(P(0, 1, 8), "an empty coin chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 4));
                        Spider(P(9, 1, 11));
                        break;
                    case "brewery":   // barrels on their stands
                        foreach (int b in new[] { 2, 6, 10, 13 }) foreach (int a in new[] { 1, 2 }) { B(a, 1, b, BlockType.PineLog); B(a, 2, b, BlockType.PineLog); B(a, 1, b + 1, BlockType.PineLog); B(a, 2, b + 1, BlockType.PineLog); }
                        v.Crate(P(7, 1, 1), "the brewer's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 3));
                        Spider(P(7, 1, 12));
                        break;
                    default:   // the vault, deep down
                        foreach (int b in new[] { 4, 11 }) foreach (int a in new[] { 4, 9 }) for (int k = 1; k <= 6; k++) B(a, k, b, k % 3 == 0 ? Rune : Stone);
                        for (int b = 6; b <= 9; b++) for (int a = 1; a <= 3; a++) B(a, 0, b, Rune);
                        v.Crate(P(1, 1, 7), "the kings' vault", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 7, ItemStack.Of(ItemId.Ruby, rng.Next(2, 5))));
                        v.Crate(P(1, 1, 9), "the kings' vault", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 6, ItemStack.Of(ItemId.GoldIngot, rng.Next(4, 10))));
                        Spider(P(6, 1, 3)); Spider(P(6, 1, 12));
                        break;
                }
            }
        }

        // Across the great bridge: pillars, a way of runes, steps up to an empty throne under a great lamp.
        void Throne()
        {
            int x0 = Mid - 13, x1 = Mid + 12;
            for (int z = 105; z <= 115; z += 5)
                foreach (int x in new[] { Mid - 9, Mid + 7 })
                {
                    v.Box(x, F + 1, z, x + 1, F + 12, z + 1, Stone); v.Box(x, F + 4, z, x + 1, F + 4, z + 1, Rune);
                    v.Set(x < Mid ? x + 2 : x - 1, F + 5, z, Chance(0.6) ? Lamp : Stone);
                }
            v.Box(Mid - 1, F, 100, Mid, F, 111, Rune);
            v.Box(Mid - 5, F + 1, 113, Mid + 4, F + 1, 118, Stone); for (int x = Mid - 5; x <= Mid + 4; x++) v.Set(x, F + 1, 112, Half);
            v.Box(Mid - 3, F + 2, 115, Mid + 2, F + 2, 118, Stone); for (int x = Mid - 3; x <= Mid + 2; x++) v.Set(x, F + 2, 114, Half);
            v.Box(Mid - 2, F + 3, 118, Mid + 1, F + 8, 118, Stone); v.Box(Mid - 1, F + 5, 118, Mid, F + 7, 118, Rune); v.Set(Mid - 1, F + 9, 118, Stone); v.Set(Mid, F + 9, 118, Stone);
            v.Set(Mid - 1, F + 3, 117, Half); v.Set(Mid, F + 3, 117, Half); foreach (int x in new[] { Mid - 2, Mid + 1 }) { v.Set(x, F + 3, 117, Stone); v.Set(x, F + 3, 116, Half); v.Set(x, F + 4, 118, Lamp); }
            Rubble(Mid - 11, F, 110, 2); Rubble(Mid + 9, F, 107, 1);
            v.Crate(new Vector3Int(Mid + 4, F + 2, 117), "the last king's chest", DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 6, ItemStack.Of(ItemId.Ruby, rng.Next(1, 4))));
            Spider(new Vector3Int(x0 + 2, F + 1, 116)); Spider(new Vector3Int(x1 - 2, F + 1, 104));
        }

        // ---- outside ---------------------------------------------------------------------------------------------------------------------

        void Forecourt()
        {
            // Where the mountain is a little too low the rock is filled up over the halls, and slopes away beside them.
            for (int z = GateZ + 9; z < Depth; z++)
                for (int x = 0; x < Width; x++)
                {
                    int low = 0;
                    for (int a = -8; a <= 8; a += 2) for (int b = -8; b <= 8; b += 2)
                        if (x + a >= 0 && x + a < Width && z + b >= GateZ + 9 && z + b < Depth) low = Mathf.Max(low, RoofAt(x + a, z + b) + 3 - Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)));
                    v.Low[x + z * Width] = (short)(F + Mathf.Min(low, 3 + 2 * Mathf.Min(Mathf.Min(x, Width - 1 - x), Depth - 1 - z)));
                }
            for (int z = 0; z < 35; z++)
                for (int x = 0; x < Width; x++)
                {
                    int side = Mathf.Max(0, Mathf.Abs(2 * x + 1 - 2 * Mid) / 2 - (z >= GateZ ? 25 : 24)), front = Mathf.Max(0, 8 - z), i = x + z * Width;
                    if (z >= GateZ && side > 0) continue;
                    int up = side * 2 + front, down = Mathf.Max(side, front);
                    if (side > 11) continue;
                    v.Low[i] = (short)(F - down); v.High[i] = (short)(F + up);
                }
            for (int z = 6; z < GateZ; z++)
                for (int x = Mid - 24; x <= Mid + 23; x++)
                {
                    bool way = x >= Mid - 4 && x <= Mid + 3;
                    if (way ? Chance(0.9) : z >= 14 && Chance(0.55)) { v.Set(x, F, z, way && (x == Mid - 4 || x == Mid + 3) ? Rune : Stone); if (z >= 8) v.Set(x, F - 1, z, Stone); }
                }
            for (int z = 8; z <= 20; z += 6) foreach (int x in new[] { Mid - 7, Mid + 6 }) { int high = Chance(0.3) ? 1 : 4; v.Box(x, F - 1, z, x, F + high, z, Stone); if (high > 1) v.Set(x, F + high + 1, z, Chance(0.7) ? Lamp : Stone); }
            for (int k = 0; k < 7; k++) Rubble(Mid - 20 + rng.Next(40), F, 10 + rng.Next(8), 1);
        }

        // Stepped towers with pointed tops, tall niches, and the arch.
        void Gate()
        {
            for (int x = Mid - 25; x <= Mid + 24; x++)
            {
                int d = x < Mid ? Mid - 1 - x : x - Mid;                      // 0 at the middle, 24 at the ends
                int high = d <= 3 ? GateHeight + 8 - d * 2 : d <= 6 ? GateHeight - 1 : d <= 10 ? GateHeight - 7 : d <= 15 ? GateHeight - 3 - Mathf.Abs(d - 13) * 2 : d <= 19 ? GateHeight - 13 : GateHeight - 18 - Mathf.Abs(d - 22) * 2;
                int front = d <= 6 ? GateZ : d <= 10 ? GateZ + 2 : d <= 15 ? GateZ : d <= 19 ? GateZ + 2 : GateZ + 1;
                v.Box(x, F - 10, front, x, F + high, 34, Stone);
                for (int z = front; z <= 34; z++) if (z < front + 1 || z > 33) v.Set(x, F + high + (z == front ? 1 : 0), z, Stone);
                // bands of runes, and ribs that stand out
                foreach (int y in new[] { 11, 22 }) if (y < high - 2) v.Set(x, F + y, front, Rune);
                if (d == 6 || d == 11 || d == 15 || d == 20 || d == 24) v.Box(x, F - 4, front - 1, x, F + high - 3, front - 1, Stone);
                // tall blind windows, some with a light still burning
                if (d == 8 || d == 9 || d == 13 || d == 17 || d == 18 || d == 22) for (int y = 13; y < Mathf.Min(high - 4, 21); y++) { v.Set(x, F + y, front, Air); v.Set(x, F + y, front + 1, y == 14 && Chance(0.6) ? Lamp : Stone); }
            }
            // a row of small doors along the foot: only the great one still opens
            foreach (int s in new[] { -1, 1 })
                foreach (int d in new[] { 8, 13, 17, 22 })
                {
                    int x = s < 0 ? Mid - 1 - d : Mid + d, front = d == 8 || d == 17 ? GateZ + 2 : d == 13 ? GateZ : GateZ + 1;
                    for (int y = 1; y <= 5; y++) for (int a = -1; a <= 1; a++) if (y < 5 || a == 0) { v.Set(x + a, F + y, front, Air); v.Set(x + a, F + y, front + 1, y == 4 && a == 0 ? Lamp : a == 0 ? Rune : Stone); }
                }
            // the great arch in three steps back into the wall, and the way in, its doors long gone
            Arch(Mid - 6, Mid + 5, F, 19, GateZ - 1, GateZ + 1); Arch(Mid - 5, Mid + 4, F, 16, GateZ + 2, GateZ + 3);
            for (int x = Mid - 6; x <= Mid + 5; x++) for (int y = 1; y <= 19; y++) if (v.Air(x, F + y, GateZ + 1) && !v.Air(x, F + y, GateZ + 2) && (y > 9 || x < Mid - 4 || x > Mid + 3)) v.Set(x, F + y, GateZ + 2, (x + y) % 3 == 0 ? Rune : Stone);
            Arch(Mid - 3, Mid + 2, F, 8, GateZ + 4, 34);
            for (int z = GateZ - 1; z <= 34; z++) for (int x = Mid - 6; x <= Mid + 5; x++) v.Set(x, F, z, x == Mid - 1 || x == Mid ? Rune : Stone);
            foreach (int x in new[] { Mid - 4, Mid + 3 }) { v.Set(x, F + 5, GateZ + 3, Lamp); v.Set(x, F + 1, GateZ + 3, Rune); }
            v.Set(Mid - 1, F + 12, GateZ + 4, Lamp); v.Set(Mid, F + 12, GateZ + 4, Lamp); v.Set(Mid - 1, F + 13, GateZ + 4, Lamp); v.Set(Mid, F + 13, GateZ + 4, Lamp);
            // half a door leaf still stands in the way
            v.Box(Mid + 2, F + 1, GateZ + 5, Mid + 2, F + 4, GateZ + 5, Rune);
        }

        // A dwarf of stone, twenty-four blocks high, hands on his axe. The broken one ends at the chest; his head lies before him.
        void Statue(int cx, int z, bool broken)
        {
            int b = F;
            void S(int x0, int y0, int z0, int x1, int y1, int z1, BlockType t = Stone) => v.Box(cx + x0, b + y0, z + z0, cx + x1, b + y1, z + z1, t);
            S(-5, -4, -1, 5, 3, 7); S(-4, 4, 0, 4, 4, 6); S(-5, 2, -1, 5, 2, -1, Rune);
            foreach (int s in new[] { -1, 1 }) S(s * 2 - 1, 5, 1, s * 2 + 1, 7, 5);                          // boots
            S(-4, 8, 2, 4, 12, 6); S(-3, 7, 2, 3, 7, 5);                                                     // the coat
            S(-4, 13, 2, 4, 13, 6, Rune);                                                                    // the belt
            S(-4, 14, 2, 4, 17, 6);
            // the axe: its head on the ground between his feet
            S(0, 5, 0, 0, 15, 0); S(-3, 5, 0, 3, 8, 0); S(-3, 6, 0, -3, 7, 0, Rune); S(3, 6, 0, 3, 7, 0, Rune);
            if (broken)
            {
                S(-4, 18, 3, 1, 18, 6); S(-4, 19, 4, -2, 19, 5); S(-5, 11, 1, -5, 17, 4);
                Head(cx - 3, b + 1, z - 6, true);
                Rubble(cx + 3, F, z - 3, 2); Rubble(cx + 5, F, z - 5, 1);
                return;
            }
            foreach (int s in new[] { -1, 1 }) { S(s * 5, 12, 2, s * 6, 18, 5); S(s * 5, 12, 0, s * 5, 13, 1); S(Mathf.Min(s, s * 4), 13, 0, Mathf.Max(s, s * 4), 14, 1); }   // arms come together on the shaft
            S(-6, 18, 2, 6, 19, 6); S(-6, 19, 2, -5, 19, 6, Rune); S(5, 19, 2, 6, 19, 6, Rune);
            Head(cx, b + 20, z + 1, false);
        }

        // Five wide: brow, eyes in shadow, a nose, a beard in three steps, a helmet with a crest.
        void Head(int x, int y, int z, bool fallen)
        {
            v.Box(x - 2, y, z + 1, x + 2, y + 5, z + 5, Stone);
            v.Box(x - 2, y + 3, z + 1, x - 1, y + 3, z + 1, Air); v.Box(x + 1, y + 3, z + 1, x + 2, y + 3, z + 1, Air);     // the eyes
            v.Set(x - 1, y + 3, z + 2, Rune); v.Set(x + 1, y + 3, z + 2, Rune);
            v.Box(x, y + 2, z, x, y + 3, z, Stone); v.Box(x - 3, y + 4, z, x + 3, y + 4, z + 5, Stone);
            v.Box(x - 3, y + 5, z + 1, x + 3, y + 5, z + 5, Rune); v.Box(x - 2, y + 6, z + 1, x + 2, y + 6, z + 5, Stone); v.Box(x, y + 7, z + 1, x, y + 7, z + 5, Rune);
            if (fallen) { v.Box(x - 3, y, z, x + 3, y + 1, z, Stone); return; }
            v.Box(x - 3, y - 1, z, x + 3, y + 1, z + 1, Stone); v.Box(x - 2, y - 4, z, x + 2, y - 2, z, Stone); v.Box(x - 1, y - 6, z, x + 1, y - 5, z, Stone); v.Set(x, y - 3, z, Rune);
        }

        // ---- a very long time -------------------------------------------------------------------------------------------------------------

        float Cloud(float x, float y, float z)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float S(float t) => t * t * (3f - 2f * t);
            float fx = S(x - xi), fy = S(y - yi), fz = S(z - zi), sum = 0f;
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = k >> 1 & 1, c = k >> 2;
                uint h = Noise.Mix(grain ^ Noise.Mix((uint)((xi + a) * 73856093) ^ (uint)((yi + b) * 19349663) ^ (uint)((zi + c) * 83492791)));
                sum += (h & 0xFFFF) / 65535f * (a == 1 ? fx : 1f - fx) * (b == 1 ? fy : 1f - fy) * (c == 1 ? fz : 1f - fz);
            }
            return sum;
        }

        // Cracks and moss in patches, more of it low down and outside. The last dwarf keeps his own room in order.
        void Age()
        {
            var home = System.Array.Find(Halls, r => r.Name == "workshop");
            for (int y = 0; y < v.H; y++)
                for (int z = 0; z < v.D; z++)
                    for (int x = 0; x < v.W; x++)
                    {
                        if (!v.Is(x, y, z, Stone)) continue;
                        if (x >= RX0 - 1 && z >= home.Z - 1 && z <= home.Z + 16 && y >= home.L && y <= home.L + 7) continue;
                        float worn = Cloud(x / 5.5f, y / 4.5f, z / 5.5f) * 0.75f + Cloud(x / 2f + 40f, y / 2f, z / 2f) * 0.25f + (z < 36 ? 0.05f : 0f) + (y < L1 ? 0.05f : 0f);
                        if (worn > 0.60f) v.Set(x, y, z, Cracked);
                    }
        }
    }
}
