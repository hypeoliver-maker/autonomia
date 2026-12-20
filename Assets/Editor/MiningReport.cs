using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    public static class MiningReport
    {
        const int S = Chunk.S, Plane = S * S;
        static readonly int[] Steps = { 1, -1, S, -S, Plane, -Plane };

        [MenuItem("Autonomia/Wall and cave mining")]
        public static void Run()
        {
            var cfg = OreSettings.Current;
            int reach = Mathf.Clamp(cfg.WallReach, 1, 4);
            var gen = new WorldGenerator(12345);
            var wall = new int[256];
            var cave = new int[256];
            var wallDigs = new int[2];
            var caveDigs = new int[2];
            var layer = new int[256];
            System.Array.Fill(layer, -1);
            layer[(byte)BlockType.SoftStone] = 0;
            layer[(byte)BlockType.Stone] = 1;
            foreach (var e in cfg.Ores)
                layer[(byte)e.Ore] = layer[(byte)BlockInfo.RichOf(e.Ore)] = (int)e.Layer;
            var seen = new bool[Plane * Chunk.H];
            int cobalt = 0, exposed = 0, wrongDepth = 0;
            var stats = new OreGenerator.Stats();
            var previous = OreGenerator.Counter;
            for (int n = 0; n < 600; n++)
            {
                var c = new Chunk(300 + n % 20, 300 + n / 20);
                OreGenerator.Counter = stats;
                try { gen.Fill(c); }
                finally { OreGenerator.Counter = previous; }
                var b = c.Blocks;
                System.Array.Clear(seen, 0, seen.Length);
                // Peel the first two layers of cave wall. Count intersecting cuts once.
                for (int y = 2; y < Chunk.H - 2; y++)
                for (int z = 1; z < S - 1; z++)
                for (int x = 1; x < S - 1; x++)
                {
                    int i = Chunk.Index(x, y, z);
                    int t = layer[b[i]];
                    if (t < 0 || t > 1 || y >= c.GroundAt(x,z) - 4) continue;
                    if (BlockInfo.BaseOre((BlockType)b[i]) == BlockType.CobaltineOre)
                    {
                        cobalt++;
                        OreGenerator.LayerBounds(c, StoneLayer.Soft, x, z, out int bottom, out int top);
                        if (y < bottom || 2 * y > top + bottom) wrongDepth++;
                        foreach (int d in Steps)
                            if (b[i+d] == 0 || BlockInfo.IsLiquid((BlockType)b[i+d])) exposed++;
                    }
                    foreach (int d in Steps)
                    {
                        if (b[i + d] != 0) continue;
                        Cut(i);
                        Cut(i - d);
                    }
                    void Cut(int k)
                    {
                        if (seen[k] || layer[b[k]] != t) return;
                        seen[k] = true;
                        caveDigs[t]++;
                        cave[(byte)BlockInfo.BaseOre((BlockType)b[k])]++;
                    }
                }
                // Independent straight two-high cuts. Leave room for the entire clearance box.
                for (int y = reach + 1 + n % 5; y < Chunk.H - reach - 2; y += 5)
                for (int z = reach + n / 5 % 3; z < S - reach; z += 3)
                {
                    int t = layer[b[Chunk.Index(reach,y,z)]];
                    if (t < 0 || t > 1) continue;
                    bool solid = true;
                    for (int h = y - reach; solid && h <= y + 1 + reach; h++)
                    for (int a = z - reach; solid && a <= z + reach; a++)
                    for (int x = 0; x < S; x++)
                        if (layer[b[Chunk.Index(x,h,a)]] != t) { solid = false; break; }
                    if (!solid) continue;
                    for (int x = reach; x < S - reach; x++)
                    for (int dy = 0; dy < 2; dy++)
                    {
                        int i = Chunk.Index(x,y+dy,z);
                        wallDigs[t]++;
                        Find(i);
                        Find(i-S);
                        Find(i+S);
                        Find(dy == 0 ? i-Plane : i+Plane);
                    }
                }
                void Find(int i) => wall[(byte)BlockInfo.BaseOre((BlockType)b[i])]++;
            }
            Debug.Log($"MINING cobaltine {cobalt}, exposed faces {exposed}, outside lower half {wrongDepth}");
            if (cobalt == 0 || exposed != 0 || wrongDepth != 0)
                throw new System.Exception("Cobaltine placement failed");
            foreach (var ore in new[] { BlockType.SapphireOre, BlockType.BauxiteOre })
                if (!stats.Sizes.TryGetValue(ore, out var sizes) ||
                    !stats.LavaVeins.TryGetValue(ore, out int touched) || touched != sizes.Count)
                    throw new System.Exception(ore + " missing or away from lava");
            bool passed = true;
            for (int t = 0; t < 2; t++)
            {
                double w = 0, v = 0;
                foreach (var e in cfg.Ores)
                {
                    if ((int)e.Layer != t) continue;
                    double a = 100.0 * wall[(byte)e.Ore] / wallDigs[t];
                    double b = 100.0 * cave[(byte)e.Ore] / caveDigs[t];
                    w += a;
                    v += b;
                    Debug.Log($"MINING {e.Ore} {a:F5} {b:F5}");
                }
                Debug.Log($"MINING T{t+1} {wallDigs[t]} {caveDigs[t]} {w:F5} {v:F5} {w/v:P2}");
                // Reference rates on the same grid at 630b068, before the wall pass.
                double baseline = t == 0 ? 2.61361 : 0.90999;
                passed &= wallDigs[t] > 0 && caveDigs[t] > 0 && v >= baseline - 0.00001
                          && System.Math.Abs(w/v - cfg.WallTarget) <= 0.05;
            }
            if (!passed) throw new System.Exception("Cave yield dropped or wall yield outside target ±5 percentage points");
        }
    }
}
