using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum StructureKind { GoblinHut, GoblinHouse, GoblinPrison, GoblinBunker }

    /// <summary>Which rock layer a structure belongs to (README tiers). Nothing places structures yet.</summary>
    public enum StructureLayer { Surface, SoftStone, RegularStone, HardStone }

    public enum MarkerKind
    {
        GoblinSpawn,  // a goblin starts here (feet position, the block is open air)
        LootCrate,    // sits on a Crate block: Loot says what is inside
        Entrance,     // where a way in from the surface has to connect (buried structures only)
    }

    public sealed class StructureMarker
    {
        public MarkerKind Kind;
        public Vector3Int Pos;
        public string Tag;
        public ItemStack[] Loot;   // only for LootCrate
    }

    public struct StructureBlock
    {
        public Vector3Int Pos;
        public BlockType Block;   // Air here means "clear this block", it is not the same as leaving it out
    }

    /// <summary>
    /// The shape of one structure as a list of blocks plus markers (goblins, loot crates, entrance).
    /// It is only a blueprint: nothing here touches the world, and nothing spawns structures yet.
    /// The same kind + seed always gives the same structure (own System.Random).
    ///
    /// Coordinates: x/z start at 0 in the south-west corner, y starts at 0 on the structure's lowest
    /// layer. For a surface structure y = 0 is the ground level (its floor replaces the top block). A
    /// block that is not listed is left alone: whatever the world has there stays. A listed Air block
    /// is carved out. Block ids come from BlockType only, nothing new was added.
    /// </summary>
    public sealed class StructureBlueprint
    {
        public StructureKind Kind { get; internal set; }
        public StructureLayer Layer { get; internal set; }
        public string Name { get; internal set; }
        public int Seed { get; internal set; }

        /// <summary>How to put it in the world, for whoever writes the placer later.</summary>
        public string PlacementNote { get; internal set; }

        /// <summary>
        /// How rare it should be: about one of these per this many chunks (a chunk is 20 x 20 blocks,
        /// so the 10000 x 10000 world has 250000 of them). Rare, but not extremely rare. Not used
        /// yet: nothing places structures, this is the number for the placer to start from.
        /// </summary>
        public int ChunksPerStructure { get; internal set; }

        public Vector3Int Size { get; private set; }
        public IReadOnlyList<StructureBlock> Blocks => blocks;
        public IReadOnlyList<StructureMarker> Markers => markers;

        List<StructureBlock> blocks = new List<StructureBlock>();
        List<StructureMarker> markers = new List<StructureMarker>();
        Dictionary<Vector3Int, BlockType> map = new Dictionary<Vector3Int, BlockType>();

        public bool TryGet(Vector3Int p, out BlockType b) => map.TryGetValue(p, out b);

        public int CountOf(BlockType b)
        {
            int n = 0;
            foreach (var kv in map) if (kv.Value == b) n++;
            return n;
        }

        // ---- building helpers (used by the generators) ----

        internal void Set(int x, int y, int z, BlockType b) => map[new Vector3Int(x, y, z)] = b;

        /// <summary>Fills a box, both corners included.</summary>
        internal void Box(int x0, int y0, int z0, int x1, int y1, int z1, BlockType b)
        {
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        Set(x, y, z, b);
        }

        internal void AddMarker(MarkerKind kind, int x, int y, int z, string tag, ItemStack[] loot = null)
        {
            markers.Add(new StructureMarker { Kind = kind, Pos = new Vector3Int(x, y, z), Tag = tag, Loot = loot });
        }

        /// <summary>Call once when the generator is done: fixes the size and the block list.</summary>
        internal StructureBlueprint Finish()
        {
            Rebuild(map, markers);
            return this;
        }

        void Rebuild(Dictionary<Vector3Int, BlockType> source, List<StructureMarker> marks)
        {
            map = source;
            markers = marks;
            blocks = new List<StructureBlock>(map.Count);
            int mx = 0, my = 0, mz = 0;
            foreach (var kv in map)
            {
                blocks.Add(new StructureBlock { Pos = kv.Key, Block = kv.Value });
                if (kv.Key.x > mx) mx = kv.Key.x;
                if (kv.Key.y > my) my = kv.Key.y;
                if (kv.Key.z > mz) mz = kv.Key.z;
            }
            foreach (var m in markers)
            {
                if (m.Pos.x > mx) mx = m.Pos.x;
                if (m.Pos.y > my) my = m.Pos.y;
                if (m.Pos.z > mz) mz = m.Pos.z;
            }
            blocks.Sort((a, b) =>
            {
                int c = a.Pos.y.CompareTo(b.Pos.y);
                if (c != 0) return c;
                c = a.Pos.z.CompareTo(b.Pos.z);
                return c != 0 ? c : a.Pos.x.CompareTo(b.Pos.x);
            });
            Size = new Vector3Int(mx + 1, my + 1, mz + 1);
        }

        /// <summary>
        /// Returns a copy turned by 0..3 quarter turns around the vertical axis, so placed structures
        /// can face different ways. The size's x and z swap for odd turns.
        /// </summary>
        public StructureBlueprint Rotated(int quarterTurns)
        {
            quarterTurns = ((quarterTurns % 4) + 4) % 4;
            var r = new StructureBlueprint
            {
                Kind = Kind, Layer = Layer, Name = Name, Seed = Seed, PlacementNote = PlacementNote,
                ChunksPerStructure = ChunksPerStructure,
            };
            var newMap = new Dictionary<Vector3Int, BlockType>(map.Count);
            var newMarks = new List<StructureMarker>(markers.Count);
            int w = Size.x, d = Size.z;
            foreach (var kv in map) newMap[Turn(kv.Key, quarterTurns, w, d)] = kv.Value;
            foreach (var m in markers)
                newMarks.Add(new StructureMarker { Kind = m.Kind, Tag = m.Tag, Loot = m.Loot, Pos = Turn(m.Pos, quarterTurns, w, d) });
            r.Rebuild(newMap, newMarks);
            return r;
        }

        static Vector3Int Turn(Vector3Int p, int turns, int w, int d)
        {
            for (int i = 0; i < turns; i++)
            {
                p = new Vector3Int(p.z, p.y, w - 1 - p.x); // one quarter turn: (x, z) -> (z, w - 1 - x)
                int t = w; w = d; d = t;
            }
            return p;
        }
    }
}
