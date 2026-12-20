using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    public static class MiningReport
    {
        const int S = Chunk.S, Plane = S * S;
        static readonly int[] Steps = { 1, -1, S, -S, Plane, -Plane };
        static readonly int[] Seeds = { 12345, -5, 777, 2024 };

        sealed class Sample
        {
            public int Faces, Digs, Visible, Found, Tunnels, Hits;
            public readonly int[] Cave = new int[256], Wall = new int[256], Total = new int[256];
        }

        static int Band(Chunk c, int t, int x, int y, int z)
        {
            OreGenerator.LayerBounds(c, (StoneLayer)t, x, z, out int bottom, out int top);
            return 2*t + (2*y > bottom+top ? 1 : 0);
        }

        [MenuItem("Autonomia/Wall and cave mining")]
        public static void Run() => Survey(false);

        [MenuItem("Autonomia/Previous ore layout and save compatibility")]
        public static void Legacy() => Survey(true);

        static void SaveChecks()
        {
            const int side = WorldSettings.ChunksPerSide;
            var map = new byte[WorldSettings.SizeBlocks / 8 * (WorldSettings.SizeBlocks / 8)];
            map[2 + 2 * (WorldSettings.SizeBlocks / 8)] = 1; // [16,23] crosses both chunk boundaries
            long edit = ((long)(7*side+5)*Plane*Chunk.H + 100*Plane) * 256 + (byte)BlockType.IronOre;
            var data = new SaveData { mapSeen = MapSystem.Pack(map), edits = new[]{ edit } };
            var mixed = new OreLayout(data);
            if (!mixed.IsLegacy(0,0) || !mixed.IsLegacy(1,1) || !mixed.IsLegacy(7,5) ||
                mixed.IsLegacy(5,7) || mixed.IsLegacy(2,2))
                throw new System.Exception("Explored or edited chunk selection failed");
            // A client receives the frozen selection without the host's map. Future
            // edits in new terrain must never change that selection on reload.
            data.mapSeen = null;
            data.edits = new[]{ edit, (long)(2*side+2)*Plane*Chunk.H*256 };
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            var reload = new OreLayout(copy);
            if (!reload.IsLegacy(1,1) || !reload.IsLegacy(7,5) || reload.IsLegacy(2,2) || copy.edits[0] != edit)
                throw new System.Exception("Ore selection or saved edit changed on reload");
            var shared = new SaveData { mapSeen = MapSystem.Pack(map), players = new System.Collections.Generic.List<PlayerSave> { new PlayerSave() } };
            if (!new OreLayout(shared).IsLegacy(200,201) ||
                !new OreLayout(new SaveData { mapSeen = "broken" }).IsLegacy(200,201) ||
                !new OreLayout(new SaveData()).IsLegacy(200,201) ||
                new OreLayout(new SaveData { oreLayout = OreLayout.Current }).IsLegacy(1,1))
                throw new System.Exception("Incorrect layout for new or incomplete worlds");
            Debug.Log("MINING PASS mapped and edited chunks, snapshot reload, incomplete history and new worlds");
        }

        static void Survey(bool legacy)
        {
            SaveChecks();
            var cfg = OreSettings.Current;
            int reach = Mathf.Clamp(cfg.WallReach, 1, 4);
            var layer = new int[256];
            System.Array.Fill(layer, -1);
            layer[(byte)BlockType.SoftStone] = 0;
            layer[(byte)BlockType.Stone] = 1;
            foreach (var e in cfg.Ores)
                layer[(byte)e.Ore] = layer[(byte)BlockInfo.RichOf(e.Ore)] = (int)e.Layer;
            var stats = new OreGenerator.Stats();
            var previous = OreGenerator.Counter;
            int cobalt = 0;
            var sums = new[] { new Sample(), new Sample() };
            foreach (int seed in Seeds)
            {
                var gen = new WorldGenerator(seed, legacy ? new SaveData() : new SaveData { oreLayout = OreLayout.Current });
                var bands = new[] { new Sample(), new Sample(), new Sample(), new Sample() };
                for (int n = 0; n < 150; n++)
                {
                    // Disperse samples across the map, independent of both ore and cave rolls.
                    var c = new Chunk(30 + n*73 % 440, 30 + n*157 % 440);
                    OreGenerator.Counter = stats;
                    try { gen.Fill(c); }
                    finally { OreGenerator.Counter = previous; }
                    var b = c.Blocks;
                    // Sample the chunk interior so all six neighbours are known. A corner
                    // contributes multiple faces to area but only one collectible ore block.
                    for (int y = 2; y < Chunk.H-2; y++)
                    for (int z = 1; z < S-1; z++)
                    for (int x = 1; x < S-1; x++)
                    {
                        int i = Chunk.Index(x,y,z);
                        int t = layer[b[i]];
                        if (t < 0 || t > 1 || y >= c.GroundAt(x,z)-4) continue;
                        int faces = 0;
                        foreach (int d in Steps) if (b[i+d] == 0) faces++;
                        var ore = BlockInfo.BaseOre((BlockType)b[i]);
                        bool mineral = BlockInfo.IsOre(ore);
                        if (!mineral && faces == 0) continue;
                        int band = Band(c,t,x,y,z);
                        var s = bands[band];
                        s.Faces += faces;
                        if (!mineral) continue;
                        s.Total[(byte)ore]++;
                        if (faces > 0) { s.Visible++; s.Cave[(byte)ore]++; }
                        if (ore != BlockType.CobaltineOre) continue;
                        cobalt++;
                        OreGenerator.LayerBounds(c, StoneLayer.Soft, x,z, out int bottom, out _);
                        if (band != 0 || y < bottom || faces != 0) throw new System.Exception("Cobaltine depth or exposure");
                        foreach (int d in Steps)
                            if (BlockInfo.IsLiquid((BlockType)b[i+d])) throw new System.Exception("Wet cobaltine");
                    }

                    // One direction per chunk. Non-overlapping cuts count struck ore and
                    // fresh side, floor and ceiling discoveries, never an entire unseen vein.
                    bool alongX = n % 2 == 0;
                    int side = alongX ? S : 1;
                    int Index(int x, int y, int z) => alongX ? Chunk.Index(x,y,z) : Chunk.Index(z,y,x);
                    for (int y = reach+1+n%5; y < Chunk.H-reach-2; y += 5)
                    for (int z = reach+n/5%3; z < S-reach; z += 3)
                    {
                        int t = layer[b[Index(reach,y,z)]];
                        if (t < 0 || t > 1) continue;
                        bool solid = true;
                        for (int h = y-reach; solid && h <= y+1+reach; h++)
                        for (int a = z-reach; solid && a <= z+reach; a++)
                        for (int x = 0; x < S; x++)
                            if (layer[b[Index(x,h,a)]] != t) { solid = false; break; }
                        if (!solid) continue;
                        var s = bands[Band(c,t,alongX ? S/2 : z,y,alongX ? z : S/2)];
                        int before = s.Found;
                        s.Tunnels++;
                        for (int x = reach; x < S-reach; x++)
                        for (int dy = 0; dy < 2; dy++)
                        {
                            int i = Index(x,y+dy,z);
                            s.Digs++;
                            Find(i);
                            Find(i-side);
                            Find(i+side);
                            Find(dy == 0 ? i-Plane : i+Plane);
                        }
                        if (s.Found != before) s.Hits++;
                        void Find(int i)
                        {
                            var ore = BlockInfo.BaseOre((BlockType)b[i]);
                            if (!BlockInfo.IsOre(ore)) return;
                            s.Wall[(byte)ore]++;
                            s.Found++;
                        }
                    }
                }
                for (int k = 0; k < bands.Length; k++)
                {
                    var s = bands[k];
                    var all = sums[k/2];
                    all.Faces += s.Faces; all.Visible += s.Visible;
                    all.Digs += s.Digs; all.Found += s.Found;
                    all.Hits += s.Hits; all.Tunnels += s.Tunnels;
                    Debug.Log($"SURVEY {seed} {k} {s.Faces} {s.Visible} {s.Digs} {s.Found} {s.Hits} {s.Tunnels}");
                    foreach (var e in cfg.Ores)
                    {
                        if ((int)e.Layer != k/2) continue;
                        int j = (byte)e.Ore;
                        Debug.Log($"MINERAL {seed} {k} {e.Ore} {s.Total[j]} {s.Cave[j]} {s.Wall[j]}");
                    }
                }
            }
            Debug.Log($"MINING cobaltine {cobalt}, zero exposed or outside lower half");
            if (cobalt == 0) throw new System.Exception("Missing cobaltine");
            foreach (var e in cfg.Ores)
            {
                if (!stats.Sizes.TryGetValue(e.Ore, out var sizes) || sizes.Min < e.MinSize || sizes.Max > e.MaxSize)
                    throw new System.Exception("Missing or invalid vein size for " + e.Ore);
                if (e.Lava != LavaRule.None && (!stats.LavaVeins.TryGetValue(e.Ore, out int touched) || touched != sizes.Count))
                    throw new System.Exception(e.Ore + " away from lava");
            }
            for (int t = 0; t < 2; t++)
            {
                var s = sums[t];
                double wall = 100.0*s.Found/s.Digs, cave = 100.0*s.Visible/s.Faces;
                Debug.Log($"MINING T{t+1} {s.Digs} digs {s.Faces} faces wall {wall:F6} cave {cave:F6} hits {s.Hits}/{s.Tunnels}");
                // Raw counts from 602d2f8 with these same four seeds and cuts.
                double oldCave = t == 0 ? 9179.0/405930 : 11390.0/1787669;
                double oldWall = t == 0 ? 60217.0/3265024 : 52072.0/1949056;
                if (legacy)
                {
                    if (s.Digs != (t == 0 ? 3265024 : 1949056) || s.Faces != (t == 0 ? 405930 : 1787669) ||
                        s.Visible != (t == 0 ? 9179 : 11390) || s.Found != (t == 0 ? 60217 : 52072))
                        throw new System.Exception("Legacy ore layout differs from 602d2f8");
                    continue;
                }
                double reduction = 1 - cave / (100 * oldCave);
                double yieldRatio = wall / (100 * oldWall);
                Debug.Log($"MINING T{t+1} exposed reduction {reduction:P2}, strip yield {yieldRatio:F3}x");
                if (s.Faces == 0 || s.Digs == 0 || reduction < 0.33 || reduction > 0.40 ||
                    yieldRatio < 2.85 || yieldRatio > 3.15)
                    throw new System.Exception("Mining balance outside the target range for tier " + (t+1));
            }
        }
    }
}
