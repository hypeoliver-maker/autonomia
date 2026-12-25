using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The three goblin huts on the surface (Oliver, 25 Dec 2026: "make it look more like a hut", a mix of all three): a mud hut under a
    /// big messy straw hat, a stepped tent of stitched hide blocks around a fire (Oliver: no slanted tipi, it has to look like blocks), and a crooked cabin on stilts with a ladder and junk hanging under it.
    /// Two goblins live in each. Everything can be broken and taken along.
    ///
    /// They stand where the old plank hut would have stood, but only in places nobody has seen: a hut you know keeps its look
    /// (SaveData.newHuts lists the new ones). They are made of home pieces (Home/GoblinShapes.cs), so next to the blocks there is a state
    /// per position, put into Home the first time the hut comes into the world and saved with it from then on.
    ///
    /// Layout: 9 x 9, x and z 0..8, the door towards z = 0, y = 0 is the ground. 'Yard' things stand on whatever ground is there, outside too.
    /// </summary>
    public sealed class GoblinHuts
    {
        public const int Side = 9, Height = 10, Kinds = 3;
        public enum Look { Mud, Tent, Stilts }

        public struct Cell { public BlockType Block; public ushort Home; }
        public struct YardThing { public int X, Z, Up; public Cell What; }

        public Look Kind;
        /// <summary>What stands where (Air = keep this open).</summary>
        public Dictionary<Vector3Int, Cell> Cells = new Dictionary<Vector3Int, Cell>();
        public List<YardThing> Yard = new List<YardThing>();
        /// <summary>First the warrior, then the one with the bow. Feet positions.</summary>
        public List<Vector3Int> Guards = new List<Vector3Int>();
        public Vector3Int Crate;
        System.Random dice;

        public static GoblinHuts Make(int seed, Look kind, int turns)
        {
            var h = new GoblinHuts { Kind = kind, dice = new System.Random(seed) };
            if (kind == Look.Mud) h.Mud(); else if (kind == Look.Tent) h.Tent(); else h.Stilts();
            h.Outside();
            for (int i = 0; i < (turns & 3); i++) h.Turn();
            return h;
        }

        /// <summary>Which of the three a hut with this seed wants to be.</summary>
        public static Look Wanted(uint seed) => (Look)(Noise.Mix(seed ^ 0x51f3a7c5u) % Kinds);

        // ---- turning --------------------------------------------------------------------------------------------------------------

        static Vector3Int Turned(Vector3Int p) => new Vector3Int(p.z, p.y, Side - 1 - p.x);
        static Cell Turned(Cell c)
        {
            if (c.Home == 0) return c;
            var d = HomeBlocks.Def(c.Home);
            int rot = HomeBlocks.RotOf(c.Home) + 1, flag = HomeBlocks.FlagOf(c.Home);
            if ((d.Shape == HomeShape.Post || d.Shape == HomeShape.Beam) && flag > 0) flag = 3 - flag;   // lying along x or along z
            return new Cell { Block = c.Block, Home = HomeBlocks.State(d.Id, rot, flag) };
        }
        void Turn()
        {
            var old = Cells; Cells = new Dictionary<Vector3Int, Cell>(old.Count);
            foreach (var kv in old) Cells[Turned(kv.Key)] = Turned(kv.Value);
            for (int i = 0; i < Yard.Count; i++) { var y = Yard[i]; var p = Turned(new Vector3Int(y.X, 0, y.Z)); y.X = p.x; y.Z = p.z; y.What = Turned(y.What); Yard[i] = y; }
            for (int i = 0; i < Guards.Count; i++) Guards[i] = Turned(Guards[i]);
            Crate = Turned(Crate);
        }

        // ---- putting pieces down -----------------------------------------------------------------------------------------------------

        void Put(int x, int y, int z, int piece, int rot = 0, int flag = 0) { ushort s = HomeBlocks.State(piece, rot, flag); Cells[new Vector3Int(x, y, z)] = new Cell { Block = HomeBlocks.TypeOf(s), Home = s }; }
        void Put(int x, int y, int z, BlockType b) => Cells[new Vector3Int(x, y, z)] = new Cell { Block = b };
        void Open(int x0, int y0, int z0, int x1, int y1, int z1) { for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) Put(x, y, z, BlockType.Air); }
        void Fill(int x0, int y0, int z0, int x1, int y1, int z1, int piece) { for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) Put(x, y, z, piece); }
        void Near(int x, int z, int piece, int rot = 0, int flag = 0, int up = 0) { ushort s = HomeBlocks.State(piece, rot, flag); Yard.Add(new YardThing { X = x, Z = z, Up = up, What = new Cell { Block = HomeBlocks.TypeOf(s), Home = s } }); }
        void Near(int x, int z, BlockType b, int up = 0) => Yard.Add(new YardThing { X = x, Z = z, Up = up, What = new Cell { Block = b } });
        bool Chance(double p) => dice.NextDouble() < p;

        /// <summary>One square ring of a pointed roof: every piece rises towards the middle, the corners fold by themselves.</summary>
        void Ring(int y, int lo, int hi, int piece, int flag = 0)
        {
            for (int x = lo; x <= hi; x++) { Put(x, y, lo, piece, 0, flag); Put(x, y, hi, piece, 2, flag); }
            for (int z = lo + 1; z < hi; z++) { Put(lo, y, z, piece, 1, flag); Put(hi, y, z, piece, 3, flag); }
        }

        const int Post = HomeBlocks.CrookedPost;
        static readonly int Pole = HomeBlocks.Wood(3, HomeBlocks.Post), Rail = HomeBlocks.Wood(3, HomeBlocks.Fence), Rungs = HomeBlocks.Wood(3, HomeBlocks.Ladder);

        // Round walls of mud, and a straw hat far too big for them.
        void Mud()
        {
            for (int x = 1; x <= 7; x++) for (int z = 1; z <= 7; z++) Put(x, 0, z, BlockType.Dirt);
            Fill(1, 1, 1, 7, 3, 7, HomeBlocks.MudWall);
            Open(2, 1, 2, 6, 5, 6);
            foreach (int x in new[] { 1, 7 }) foreach (int z in new[] { 1, 7 }) for (int y = 1; y <= 3; y++) Put(x, y, z, Post);
            Ring(3, 0, 8, HomeBlocks.ShaggyRoof); Ring(4, 1, 7, HomeBlocks.ShaggyRoof); Ring(5, 2, 6, HomeBlocks.ShaggyRoof); Ring(6, 3, 5, HomeBlocks.ShaggyRoof);
            Put(4, 6, 4, HomeBlocks.ShaggyStraw); Put(4, 7, 4, HomeBlocks.StrawTop);
            Open(4, 1, 1, 4, 2, 1); Open(1, 2, 4, 1, 2, 4); Open(7, 2, 4, 7, 2, 4);   // the door and two holes to look out of
            Put(4, 2, 1, HomeBlocks.HideFlap, 2, 1); Put(4, 1, 1, HomeBlocks.HideFlap, 2, 1);

            Put(4, 5, 4, HomeBlocks.HangingJunk, 0, dice.Next(4));
            Put(2, 1, 6, HomeBlocks.Barrel); Put(2, 2, 6, HomeBlocks.Candles);
            Put(6, 1, 6, HomeBlocks.Hay); Put(5, 1, 6, HomeBlocks.Hay); Put(5, 2, 6, BlockType.Air);
            Put(4, 1, 3, HomeBlocks.BearRug, dice.Next(4));
            Put(2, 2, 3, HomeBlocks.Wood(3, HomeBlocks.Shelf), 3, 6);
            if (Chance(0.5)) Put(2, 1, 2, HomeBlocks.Bones, 0, 2);
            Guards.Add(new Vector3Int(3, 1, 4)); Guards.Add(new Vector3Int(5, 1, 4)); Crate = new Vector3Int(6, 1, 2);

            Near(2, 0, HomeBlocks.SkullPole, 0, 1); Near(6, 0, HomeBlocks.SkullPole, 0, Chance(0.5) ? 2 : 0);
            Near(5, -3, HomeBlocks.FirePit, 0, 3); Near(7, -3, BlockType.Log); if (Chance(0.6)) Near(5, -5, BlockType.Log);
        }

        // Three rings of stitched hide blocks, each two high and one further in, with a red zigzag round the lowest, the tips of the
        // poles sticking out at every corner, and a hole for the smoke.
        void Tent()
        {
            for (int x = 1; x <= 7; x++) for (int z = 1; z <= 7; z++) Put(x, 0, z, BlockType.Dirt);
            for (int i = 0; i < 3; i++)
            {
                int lo = 1 + i, hi = 7 - i, y = 1 + i * 2;
                Open(lo + 1, y, lo + 1, hi - 1, y + 1, hi - 1);
                Ring(y, lo, hi, HomeBlocks.HideBlock); Ring(y + 1, lo, hi, HomeBlocks.HideBlock, i == 0 ? 1 : 0);
                foreach (int x in new[] { lo, hi }) foreach (int z in new[] { lo, hi }) Put(x, y + 2, z, Pole);
            }
            Put(4, 7, 4, HomeBlocks.TentPoles);
            // the way in: a hide across the top, an eye above it, and a flap
            for (int x = 3; x <= 5; x++) Put(x, 3, 1, HomeBlocks.HideBlock, 0, x == 4 ? 2 : 0);
            Open(4, 1, 1, 4, 2, 1);
            Put(4, 2, 1, HomeBlocks.HideFlap, 2, 1); Put(4, 1, 1, HomeBlocks.HideFlap, 2, 1);
            Put(4, 4, 6, HomeBlocks.HideBlock, 0, 3); Put(2, 4, 4, HomeBlocks.HideBlock, 0, 2); Put(6, 4, 4, HomeBlocks.HideBlock, 0, 2);

            Put(4, 1, 4, HomeBlocks.FirePit, 0, Chance(0.6) ? 3 : 1);
            Put(2, 1, 4, HomeBlocks.BearRug, 1); Put(6, 1, 4, HomeBlocks.BearRug, 3);
            Put(2, 1, 6, HomeBlocks.Barrel); Put(3, 1, 6, HomeBlocks.Pot); Put(6, 1, 2, HomeBlocks.Hay); Put(6, 1, 6, HomeBlocks.Bones, 0, 2);
            Guards.Add(new Vector3Int(4, 1, 6)); Guards.Add(new Vector3Int(3, 1, 2)); Crate = new Vector3Int(5, 1, 6);

            Near(2, -1, HomeBlocks.SkullPole, 0, 3); Near(6, -1, HomeBlocks.SkullPole, 0, 0);
            // a hide hung up to dry
            for (int up = 0; up < 2; up++) { Near(6, -4, Post, 0, 0, up); Near(9, -4, Post, 0, 0, up); Near(7, -4, HomeBlocks.HideFlap, 0, 0, up); Near(8, -4, HomeBlocks.HideFlap, 0, 0, up); }
        }

        // A crooked cabin on legs. The one with the bow has the better view.
        void Stilts()
        {
            Open(1, 1, 0, 7, 7, 8);
            foreach (int x in new[] { 2, 6 }) foreach (int z in new[] { 1, 4, 7 }) for (int y = 1; y <= 2; y++) Put(x, y, z, Post);
            Fill(2, 3, 1, 6, 3, 7, HomeBlocks.CrookedBoards);
            Fill(2, 4, 3, 6, 5, 7, HomeBlocks.CrookedBoards); Fill(3, 6, 3, 5, 6, 7, HomeBlocks.CrookedBoards); Fill(4, 7, 3, 4, 7, 7, HomeBlocks.CrookedBoards);
            Open(3, 4, 4, 5, 6, 6); Open(4, 7, 4, 4, 7, 6);
            foreach (int x in new[] { 2, 6 }) foreach (int z in new[] { 3, 7 }) for (int y = 4; y <= 5; y++) Put(x, y, z, Post);
            Open(4, 4, 3, 4, 5, 3); Open(2, 5, 5, 2, 5, 5); Open(6, 5, 5, 6, 5, 5); Open(4, 5, 7, 4, 5, 7);
            for (int z = 2; z <= 8; z++)
            {
                for (int i = 0; i < 3; i++) { Put(1 + i, 5 + i, z, HomeBlocks.ShaggyRoof, 1); Put(7 - i, 5 + i, z, HomeBlocks.ShaggyRoof, 3); }
                Put(4, 8, z, HomeBlocks.ShaggyRidge, 1);
            }
            foreach (int x in new[] { 2, 6 }) for (int z = 1; z <= 2; z++) Put(x, 4, z, Rail);
            Put(3, 4, 1, Rail); Put(5, 4, 1, Rail);
            for (int y = 1; y <= 3; y++) Put(4, y, 0, Rungs, 0);

            Put(3, 2, 3, HomeBlocks.HangingJunk, 0, 1); Put(5, 2, 5, HomeBlocks.HangingJunk, 1, 0); Put(3, 2, 6, HomeBlocks.HangingJunk, 0, 2); if (Chance(0.6)) Put(5, 2, 2, HomeBlocks.HangingJunk, 0, 3);
            Put(4, 2, 4, HomeBlocks.WallLantern, 0, 1);
            Put(3, 4, 6, HomeBlocks.Hay); Put(5, 4, 4, HomeBlocks.Barrel); Put(5, 5, 4, HomeBlocks.Candles); Put(4, 4, 6, HomeBlocks.BearRug, 0);
            Put(5, 1, 6, HomeBlocks.Barrel); Put(5, 1, 7, HomeBlocks.Barrel); Put(3, 1, 7, HomeBlocks.Bones, 0, 2);
            Guards.Add(new Vector3Int(4, 1, 3)); Guards.Add(new Vector3Int(4, 4, 2)); Crate = new Vector3Int(5, 4, 6);

            Near(1, 0, HomeBlocks.SkullPole, 0, 1);
            Near(6, -3, HomeBlocks.FirePit, 0, 3); Near(8, -3, BlockType.Log); Near(6, -5, BlockType.Log); Near(4, -4, HomeBlocks.Barrel);
        }

        // A little mess round every hut.
        void Outside()
        {
            Near(-2, 3, HomeBlocks.Bones, dice.Next(4), dice.Next(3));
            Near(10, 6, HomeBlocks.Bones, dice.Next(4), Chance(0.4) ? 3 : 2);
            if (Chance(0.5)) Near(1, -4, HomeBlocks.SkullPole, 0, dice.Next(4));
            if (Chance(0.5)) Near(10, 2, HomeBlocks.Barrel);
            if (Chance(0.4)) { Near(-2, 7, HomeBlocks.Hay); Near(-2, 6, HomeBlocks.Hay); }
        }
    }
}
