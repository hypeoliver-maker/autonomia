using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What a spider nest looks like: webs across the corners of the cave, silk hanging from the roof and pale egg sacs,
    /// mostly up on the walls and the roof. It is worked out from the blocks around the nest and the home face alone, so
    /// the host and every joined game see the same one. Nothing bumps into it, but every web, egg cluster and thread is a
    /// piece of its own that a player can break (left click); the block it hangs from going away breaks it too. What is
    /// broken is remembered by the home cell for as long as the world is open, and the host tells every joined game.
    /// </summary>
    public sealed class SpiderNestView : MonoBehaviour
    {
        public enum Part : byte { Web, Eggs, Thread }

        sealed class Piece
        {
            public int Key;                // which block face it hangs on, relative to home
            public Part Kind;
            public SurfaceNode Node;
            public int Wall = -1;          // webs: the other face of the corner
            public GameObject Go;
            public Bounds Box;             // world, what a click can hit
        }

        public static readonly List<SpiderNestView> All = new List<SpiderNestView>();
        static readonly Dictionary<Vector3Int, HashSet<int>> broken = new Dictionary<Vector3Int, HashSet<int>>();

        public int NetId;
        public SurfaceNode Home { get; private set; }
        public bool Built { get; private set; }
        public int Pieces => pieces.Count;
        readonly List<Piece> pieces = new List<Piece>();
        float retry, check;

        public static SpiderNestView Create(SurfaceNode home, int id = 0)
        {
            var v = new GameObject("Spider nest").AddComponent<SpiderNestView>();
            v.NetId = id;
            v.Home = home;
            v.transform.position = home.Point;
            return v;
        }

        /// <summary>On a joined game: the host sends the middle of the home face and which face it is.</summary>
        public static SpiderNestView CreateRemote(int id, Vector3 point, int face)
        {
            face = Mathf.Clamp(face, 0, 5);
            return Create(new SurfaceNode(SpiderGrid.CellOf(point + (Vector3)SpiderGrid.Dir[face] * .5f), face), id);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            var world = VoxelWorld.Instance;
            if (!Built)
            {
                if (Time.time < retry) return;
                retry = Time.time + .5f;
                // Wait until the cave round it is there.
                for (int x = -8; x <= 8; x += 8)
                    for (int z = -8; z <= 8; z += 8)
                        if (world == null || !world.TryGetBlock(Home.Cell.x + x, Home.Cell.y, Home.Cell.z + z, out _)) return;
                Build(world);
                return;
            }
            if (world == null || Time.time < check) return;
            check = Time.time + .25f;
            broken.TryGetValue(Home.Cell, out var gone);
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (gone != null && gone.Contains(p.Key)) Remove(i);
                else if (!Holds(world, p)) { Mark(Home.Cell, p.Key); Remove(i); }
            }
        }

        // ---- breaking --------------------------------------------------------------------------------------------------

        /// <summary>The piece the ray meets first, within 'most' blocks.</summary>
        public static SpiderNestView Aim(Vector3 origin, Vector3 dir, float most, out int key)
        {
            SpiderNestView best = null;
            key = 0;
            var ray = new Ray(origin, dir.normalized);
            foreach (var v in All)
            {
                if ((v.Home.Point - origin).sqrMagnitude > 900f) continue;
                foreach (var p in v.pieces)
                {
                    if (!p.Box.IntersectRay(ray, out float t) || t > most) continue;
                    best = v; most = t; key = p.Key;
                }
            }
            return best;
        }

        /// <summary>Breaks one piece here (the game that owns the world also tells the others).</summary>
        public void Break(int key)
        {
            int i = pieces.FindIndex(p => p.Key == key);
            if (i < 0) return;
            Mark(Home.Cell, key);
            Remove(i);
        }

        /// <summary>Where a piece is (the host checks that a friend can reach it).</summary>
        public bool TryPiece(int key, out Vector3 centre)
        {
            var p = pieces.Find(x => x.Key == key);
            centre = p != null ? p.Box.center : default;
            return p != null;
        }

        public static void Mark(Vector3Int home, int key)
        {
            if (!broken.TryGetValue(home, out var set)) broken[home] = set = new HashSet<int>();
            set.Add(key);
        }

        public static bool BrokenAt(Vector3Int home, out HashSet<int> keys) => broken.TryGetValue(home, out keys);
        /// <summary>A new family moved in: the webs are whole again.</summary>
        public static void Renew(Vector3Int home) => broken.Remove(home);
        public static void Forget() => broken.Clear();

        void Remove(int i)
        {
            var p = pieces[i];
            pieces.RemoveAt(i);
            if (p.Go == null) return;
            Sfx.Break(BlockType.Leaves, p.Box.center);
            Destroy(p.Go.GetComponent<MeshFilter>().sharedMesh);
            Destroy(p.Go);
        }

        // The face it hangs on (and a web's other wall) is still there, and nothing was built where it is.
        static bool Holds(VoxelWorld world, Piece p)
        {
            var c = p.Node.Cell;
            if (!world.TryGetBlock(c.x, c.y, c.z, out _)) return true;      // unloaded: no news is good news
            if (!SpiderGrid.Stands(world, c, p.Node.Face) || !SpiderGrid.Bare(world, c, p.Node.Face)) return false;
            return p.Wall < 0 || SpiderGrid.Solid(world, c - SpiderGrid.Dir[p.Wall]) && SpiderGrid.Bare(world, c, p.Wall);
        }

        // ---- building ----------------------------------------------------------------------------------------------------

        const int Silk = 0xccd4d1, Dim = 0x99a3a6, Egg = 0xdbd1b3, EggDark = 0x9e8f73;

        int KeyOf(SurfaceNode n)
        {
            var d = n.Cell - Home.Cell + new Vector3Int(16, 16, 16);
            return d.x | d.y << 5 | d.z << 10 | n.Face << 15;
        }

        void Build(VoxelWorld world)
        {
            Built = true;
            var near = new List<SurfaceNode>();
            var far = new List<int>();
            SpiderGrid.Flood(world, Home, 8, 900, near, far);
            var rng = new System.Random(Home.Cell.x * 73856093 ^ Home.Cell.y * 19349663 ^ Home.Cell.z * 83492791);
            broken.TryGetValue(Home.Cell, out var gone);
            int webs = 0, eggs = 0, threads = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var n = near[i];
                bool floor = n.Face == SpiderGrid.Floor;
                double dice = rng.NextDouble();
                // Its own dice: the same nest looks the same whatever has been broken in it.
                var own = new System.Random(rng.Next());
                if (!SpiderGrid.Bare(world, n.Cell, n.Face)) continue;   // a roof spike hangs there, or a half block leaves a gap
                var b = new SpiderMesh();
                int wall = -1;
                Part kind;
                // Eggs at the heart of the nest; down on the floor only where there was nowhere better for the nest itself.
                if (eggs < 9 && (!floor || Home.Face == SpiderGrid.Floor) && far[i] < 5 && (i == 0 || dice > (far[i] <= 2 ? .6 : .85))) { Eggs(b, n, own); kind = Part.Eggs; eggs++; }
                else if (webs < 20 && dice < (floor ? .07 : .36))
                {
                    // An inner corner: this face and another one on the same cell.
                    for (int t = 0; t < 6 && wall < 0; t++)
                        if (t >> 1 != n.Face >> 1 && SpiderGrid.Solid(world, n.Cell - SpiderGrid.Dir[t]) && SpiderGrid.Bare(world, n.Cell, t)) wall = t;
                    if (wall < 0) continue;
                    Web(b, n, wall, .55f + (float)own.NextDouble() * .4f, own);
                    kind = Part.Web; webs++;
                }
                else if (threads < 12 && n.Face == SpiderGrid.Ceiling && dice > .65) { Thread(b, world, n, own); kind = Part.Thread; threads++; }
                else continue;
                int key = KeyOf(n);
                if (gone != null && gone.Contains(key)) continue;
                Add(b, n, key, kind, wall);
            }
        }

        void Add(SpiderMesh b, SurfaceNode n, int key, Part kind, int wall)
        {
            var go = new GameObject(kind.ToString());
            go.transform.SetParent(transform, false);
            // Big world numbers blur mesh corners: every mesh is built around the home point.
            var mesh = b.ToMesh("Spider " + kind, 92);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = SpiderMesh.Material;
            var box = mesh.bounds;
            box.center += Home.Point;
            // A strand is very thin: give the click a little room.
            box.extents = Vector3.Max(box.extents, Vector3.one * .14f);
            pieces.Add(new Piece { Key = key, Kind = kind, Node = n, Wall = wall, Go = go, Box = box });
        }

        void OnDestroy()
        {
            foreach (var p in pieces)
                if (p.Go != null) Destroy(p.Go.GetComponent<MeshFilter>().sharedMesh);
        }

        // ---- tests ----------------------------------------------------------------------------------------------------

        internal int Count(Part kind) => pieces.FindAll(p => p.Kind == kind).Count;
        internal int CountOnFloor => pieces.FindAll(p => p.Node.Face == SpiderGrid.Floor).Count;
        internal (int key, SurfaceNode node, Vector3 centre)[] List() => pieces.ConvertAll(p => (p.Key, p.Node, p.Box.center)).ToArray();

        Vector3 Local(Vector3 world) => world - Home.Point;

        // A line of small blocks: every strand of silk is made of these.
        void Strand(SpiderMesh b, Vector3 from, Vector3 to, float thick, int c)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / .11f));
            var step = (to - from) / n;
            var half = new Vector3(Mathf.Abs(step.x), Mathf.Abs(step.y), Mathf.Abs(step.z)) * .5f + Vector3.one * thick;
            for (int i = 0; i < n; i++)
            {
                var m = Local(from + step * (i + .5f));
                b.Add(m - half, m + half, c, false);
            }
        }

        // A web across the corner between two faces: spokes from the corner, and rungs between them.
        void Web(SpiderMesh b, SurfaceNode n, int wall, float size, System.Random rng)
        {
            Vector3 up = n.Normal, side = SpiderGrid.Dir[wall], along = Vector3.Cross(up, side);
            var corner = n.Point - side * .5f + up * .02f + side * .02f + along * ((float)rng.NextDouble() - .5f) * .5f;
            const int Spokes = 5;
            var ends = new Vector3[Spokes];
            for (int i = 0; i < Spokes; i++)
            {
                float a = i / (Spokes - 1f) * Mathf.PI * .5f;
                ends[i] = (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * size * (i == 0 || i == Spokes - 1 ? 1f : .86f) + along * Mathf.Sin(a * 2f) * size * .25f;
                Strand(b, corner, corner + ends[i], .008f, Silk);
            }
            for (int ring = 1; ring <= 3; ring++)
                for (int i = 0; i < Spokes - 1; i++)
                {
                    float k = ring / 3.3f;
                    Vector3 p = corner + ends[i] * k, q = corner + ends[i + 1] * k, m = (p + q) * .5f - (ends[i] + ends[i + 1]) * .03f;
                    Strand(b, p, m, .006f, Dim);
                    Strand(b, m, q, .006f, Dim);
                }
        }

        void Eggs(SpiderMesh b, SurfaceNode n, System.Random rng)
        {
            Vector3 up = n.Normal, x = SpiderGrid.Dir[(n.Face + 2) % 6], z = Vector3.Cross(up, x);
            int count = 2 + rng.Next(3);
            for (int i = 0; i < count; i++)
            {
                float r = .11f + (float)rng.NextDouble() * .09f;
                var at = Local(n.Point + x * ((float)rng.NextDouble() - .5f) * .6f + z * ((float)rng.NextDouble() - .5f) * .6f + up * r * 1.1f);
                // Round enough from three crossed boxes.
                Vector3 a = Abs(up) * r * 1.35f + Abs(x) * r * .72f + Abs(z) * r * .72f;
                Vector3 c = Abs(up) * r * .95f + Abs(x) * r * 1.02f + Abs(z) * r * .74f;
                Vector3 d = Abs(up) * r * .95f + Abs(x) * r * .74f + Abs(z) * r * 1.02f;
                b.Add(at - a, at + a, Egg);
                b.Add(at - c, at + c, Egg);
                b.Add(at - d, at + d, Egg);
                b.Add(at - a * .35f + up * r * 1.12f, at + a * .35f + up * r * 1.12f, EggDark);
                Strand(b, Home.Point + at, n.Point + (x * ((float)rng.NextDouble() - .5f) + z * ((float)rng.NextDouble() - .5f)) * 1.1f + up * .01f, .009f, Silk);
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        void Thread(SpiderMesh b, VoxelWorld world, SurfaceNode n, System.Random rng)
        {
            float room = 0f;
            while (room < 5f && SpiderGrid.Open(world, n.Cell + Vector3Int.down * ((int)room + 1))) room++;
            float len = Mathf.Min(room, .5f + (float)rng.NextDouble() * 1.7f);
            var top = n.Point + new Vector3((float)rng.NextDouble() - .5f, 0f, (float)rng.NextDouble() - .5f) * .7f;
            Strand(b, top, top + Vector3.down * len, .007f, Dim);
            if (rng.NextDouble() < .4)
            {
                var end = Local(top + Vector3.down * len);
                b.Add(end - new Vector3(.07f, .13f, .07f), end + new Vector3(.07f, .1f, .07f), Silk);
            }
        }
    }
}
