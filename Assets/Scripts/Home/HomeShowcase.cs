using UnityEngine;
using static Autonomia.HomeBlocks;

namespace Autonomia
{
    /// <summary>A timber house with a garden and a row of samples, for pictures and checks (-lookshot FOLDER -lookpart home). Nothing in the game builds it.</summary>
    public static class HomeShowcase
    {
        public static void Build(VoxelWorld w, Vector3Int o)
        {
            void B(int x, int y, int z, BlockType t) => w.SetBlock(o.x + x, o.y + y, o.z + z, t);
            void H(int id, int x, int y, int z, int rot = 0, int flag = 0) { B(x, y, z, BlockType.Air); w.SetHome(o.x + x, o.y + y, o.z + z, State(id, rot, flag)); }
            w.BeginBatch();
            try
            {
                for (int x = -8; x < 32; x++) for (int z = -10; z < 14; z++) { for (int y = 0; y < 14; y++) B(x, y, z, BlockType.Air); B(x, -1, z, BlockType.Grass); B(x, -2, z, BlockType.Dirt); }

                // ---- the house: x 0-10, z 0-8, walls 4 high, the ridge along x
                int white = TimberStart;
                for (int x = 0; x <= 10; x++) for (int z = 0; z <= 8; z++)
                {
                    H(Wood(0, Floor), x, -1, z);
                    if (x > 0 && x < 10 && z > 0 && z < 8) continue;
                    bool corner = (x == 0 || x == 10) && (z == 0 || z == 8);
                    H(corner ? Wood(3, Beam) : StoneOf(0, 0), x, 0, z);
                    for (int y = 1; y < 4; y++) if (corner) H(Wood(3, Beam), x, y, z); else H(white, x, y, z, 0, y == 3 ? 0 : (x + z) % 4 == 0 ? 1 : 0);
                }
                for (int s = 0; s <= 10; s += 10) for (int z = 1; z < 8; z++) for (int y = 4; y < 4 + Mathf.Min(z, 8 - z); y++) H(white, s, y, z, 0, y == 4 ? 7 : 0);
                for (int x = -1; x <= 11; x++)
                {
                    for (int k = -1; k <= 3; k++) { H(RoofOf(2, 0), x, 4 + k, k, 0); H(RoofOf(2, 0), x, 4 + k, 8 - k, 2); }
                    H(RoofOf(2, 1), x, 8, 4, 1);
                }
                foreach (int x in new[] { 2, 5, 8 }) for (int z = 1; z < 8; z++) H(Wood(3, Beam), x, 4, z, 0, 2);
                foreach (int x in new[] { 2, 8 }) { H(Wood(3, Brace), x, 3, 1, 2); H(Wood(3, Brace), x, 3, 7, 0); }
                H(Wood(3, Door), 5, 0, 0); H(Wood(3, Door), 5, 1, 0, 0, 1);
                foreach (int x in new[] { 2, 3, 7, 8 }) foreach (int y in new[] { 1, 2 }) H(Wood(3, Lattice), x, y, 0);
                foreach (int z in new[] { 3, 4, 5 }) foreach (int y in new[] { 1, 2 }) H(Wood(3, Panes), 0, y, z, 1);
                foreach (var (x, m) in new[] { (1, 0), (4, 0), (6, 0), (9, 0) }) foreach (int y in new[] { 1, 2 }) H(Wood(2, Shutter), x, y, -1, 0, 0);
                foreach (int x in new[] { 2, 3, 7, 8 }) H(Planter, x, 0, -1, 0, x % 4);
                H(WallLantern, 5, 2, -1); H(StoneOf(0, 2), 5, -1, -1); H(Mat, 5, 0, -1);
                for (int y = 1; y < 4; y++) { H(Ivy, 11, y, 3, 3); if (y < 3) H(Ivy, 11, y, 2, 3); H(Ivy, 11, y, 6, 3); }

                // chimney
                for (int y = 1; y < 6; y++) H(StoneOf(8, 0), 8, y, 7);
                for (int y = 6; y < 9; y++) H(Chimney, 8, y, 7);
                H(Hearth, 8, 0, 7, 0, 1);

                // ---- inside
                H(BedStart, 1, 0, 6); H(BedStart, 1, 0, 7, 0, 1); H(Wood(0, Cabinet), 2, 0, 7); H(Candles, 2, 1, 7);
                H(BearRug, 8, 0, 5); H(ArmchairStart + 2, 6, 0, 5, 3); H(ArmchairStart + 1, 9, 0, 5, 1);
                H(RugStart, 4, 0, 3); H(RugStart, 5, 0, 3); H(RugStart, 4, 0, 4); H(RugStart, 5, 0, 4);
                H(Wood(0, Table), 3, 0, 4); H(Wood(0, Table), 3, 0, 3); H(Wood(0, Chair), 3, 0, 2, 2); H(Wood(0, Chair), 4, 0, 4, 1); H(Duck, 3, 1, 4, 1); H(Pot, 3, 1, 3, 0, 1);
                H(Chandelier, 5, 3, 4);
                for (int x = 3; x < 7; x++) if (x != 5) H(Wood(0, Shelf), x, 2, 7, 0, x - 2);
                H(Wood(0, Bookshelf), 4, 0, 7); H(Wood(0, Bookshelf), 5, 0, 7); H(Wood(0, Bookshelf), 3, 0, 7); H(Pot, 4, 1, 7, 0, 3); H(Fish, 5, 2, 7);
                H(GoblinHead, 8, 2, 6); H(Clock, 7, 2, 7); H(Painting, 9, 2, 6, 1, 2); H(Painting, 9, 2, 4, 1, 4); H(Dartboard, 9, 1, 2, 1, 5); H(Barrel, 9, 0, 1); H(Barrel, 9, 0, 3);
                for (int y = 0; y < 4; y++) H(Wood(0, Ladder), 1, y, 1, 3);
                foreach (int z in new[] { 2, 6 }) H(CurtainStart, 1, 2, z, 3);

                // ---- garden
                for (int z = -9; z < -1; z++) { H(Paving, 5, -1, z); if (z % 3 == 0) H(Paving, 4, -1, z); }
                for (int x = -7; x < 14; x++) if (x == 5) H(Wood(0, Gate), x, 0, -9); else H(Wood(0, Fence), x, 0, -9);
                for (int z = -8; z < 3; z++) { H(StoneOf(1, 3), -7, 0, z); H(Wood(0, Fence), 13, 0, z); }
                H(Skep, -4, 0, -4); H(Skep, -5, 0, -2, 1); H(Hay, -5, 0, 4); H(Hay, -5, 0, 5); H(Hay, -5, 1, 4); H(GoblinStatue, 8, 0, -4, 2); H(GoblinStatue, 2, 0, -6, 0, 2);
                H(Weathervane, 2, 9, 4); H(Pot, 7, 0, -2, 0, 2); H(Pot, 3, 0, -2, 0, 6);
                foreach (var (x, z) in new[] { (-3, -7), (0, -5), (10, -6), (11, -3), (1, -3), (9, -7) }) B(x, 0, z, BlockType.Wildflowers);

                // ---- samples: every stone, wood and roof in the forms it comes in
                for (int s = 0; s < StoneNames.Length; s++)
                {
                    int x = 16 + s;
                    for (int y = 0; y < 2; y++) { if (s < 10) H(StoneOf(s, 0), x, y, 8); else B(x, y, 8, s == 10 ? BlockType.MarbleBricks : s == 11 ? BlockType.SandstoneBricks : BlockType.BasaltBricks); }
                    H(StoneOf(s, 1), x, 0, 7); H(StoneOf(s, 2), x, 0, 5); H(StoneOf(s, 3), x, 0, 3); H(StoneOf(s, 5), x, 2, 8); H(StoneOf(s, 5), x, 3, 8);
                }
                for (int s = 0; s < 4; s++)
                {
                    int x = 16 + s * 3;
                    H(Wood(s, Panel), x, 0, 0); H(Wood(s, Lattice), x + 1, 0, 0); H(Wood(s, HomeBlocks.Screen), x + 2, 0, 0); if (s > 0) H(Wood(s, Planks), x, 1, 0); else B(x, 1, 0, BlockType.Planks);
                    H(Wood(s, Panes), x + 1, 1, 0); H(Wood(s, HomeBlocks.Screen), x + 2, 1, 0); H(Wood(s, Beam), x, 2, 0, 0, 1); H(Wood(s, Beam), x + 1, 2, 0, 0, 1); H(Wood(s, Slab), x + 2, 2, 0);
                    H(PlasterStart + Mathf.Min(s, 2), x, 0, -5); H(TimberStart + s, x + 1, 0, -5, 0, s + 1); H(TimberStart + 4 - s % 2, x + 2, 0, -5, 0, s + 5);
                }
                for (int r = 0; r < RoofNames.Length; r++) { H(RoofOf(r, 0), 16 + r * 2, 1, -5); H(RoofOf(r, 0), 17 + r * 2, 1, -5); H(RoofOf(r, 1), 16 + r * 2, 2, -4, 1); H(RoofOf(r, 1), 17 + r * 2, 2, -4, 1); }
                H(StoneOf(2, 4), 29, 2, 3, 1); H(StoneOf(2, 4), 29, 2, 4, 1); foreach (int z in new[] { 2, 5 }) for (int y = 0; y < 3; y++) H(StoneOf(2, y == 2 ? 0 : 5), 29, y, z);
            }
            finally { w.EndBatch(); }
        }
    }
}
