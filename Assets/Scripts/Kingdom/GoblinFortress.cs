using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The goblin fortress (Oliver, 25 Dec 2026): a wall with four towers and a gate like a goblin's face, a yard with a camp, and in it a
    /// great keep of three floors, seven by seven cells each: crooked passages that look alike, dead ends, and rooms. In the middle of
    /// the top floor is the chief's hall with the goblin totem, right at the bottom the treasury. Every wall and floor is unbreakable.
    ///
    /// Only the blocks and who stands where: BigSites.cs finds the place. The same seed always gives the same fortress.
    /// </summary>
    public sealed class GoblinFortress
    {
        /// <summary>The land it takes, with a rim where the ground slopes back to what it was.</summary>
        public const int Rim = 10, Wall = 84, Size = Wall + 2 * Rim;
        const int N = 7, P = 8, Storey = 6, Floors = 3, Tall = 54;
        const int Ground = 8;                      // local height of the yard and the ground floor
        const int KX = Rim + 14, KZ = Rim + 20;    // the keep's corner; it is N * P + 1 blocks wide
        const int Keep = N * P + 1;
        const BlockType Stone = BlockType.FortStone, Plate = BlockType.FortPlate, Banner = BlockType.FortBanner, Air = BlockType.Air, Torch = BlockType.Torch;

        enum Room { Gatehall, Throne, Treasury, Barracks, Sleeping, Mess, Kitchen, Armoury, Prison, Pit, Kennel, Shaman, WarRoom, Store, Smithy }

        sealed class Place { public Room Kind; public int F, X, Z, W, D, Doors; }

        readonly SiteVolume v = new SiteVolume(Size, Tall, Size, Ground);
        readonly System.Random rng;
        readonly int[] owner = new int[Floors * N * N];      // -1 a passage, -2 nothing may go here (stairs), else the room
        readonly List<Place> rooms = new List<Place>();
        readonly List<(int foot, int body, int top, Vector3Int way)> stairs = new List<(int, int, int, Vector3Int)>();
        readonly Dictionary<int, List<int>> links = new Dictionary<int, List<int>>();
        readonly bool[] dug = new bool[Floors * N * N];
        /// <summary>For tests and reports.</summary>
        public int RoomCount => rooms.Count;
        public int DeadEnds { get; private set; }

        GoblinFortress(int seed) { rng = new System.Random(seed); for (int i = 0; i < owner.Length; i++) owner[i] = -1; }

        public static SiteVolume Build(int seed) => Build(seed, out _);

        public static SiteVolume Build(int seed, out GoblinFortress made)
        {
            for (int attempt = 0; ; attempt++)
            {
                made = new GoblinFortress(unchecked(seed + attempt * 7919));
                if (!made.Plan()) { if (attempt < 200) continue; throw new System.InvalidOperationException("no fortress for seed " + seed); }
                made.Outside();
                made.Inside();
                made.v.Done();
                return made.v;
            }
        }

        static int C(int f, int x, int z) => (f * N + z) * N + x;
        static int Fl(int c) => c / (N * N);
        static int Cx(int c) => c % N;
        static int Cz(int c) => c / N % N;
        static readonly Vector3Int[] Ways = { Vector3Int.right, Vector3Int.left, Vector3Int.forward, Vector3Int.back };
        static int Next(int c, Vector3Int d) { int x = Cx(c) + d.x, z = Cz(c) + d.z; return x < 0 || z < 0 || x >= N || z >= N ? -1 : C(Fl(c), x, z); }
        /// <summary>The floor's height (its blocks), and the middle of a cell on it.</summary>
        static int Y(int f) => Ground + (f - 1) * Storey;
        static Vector3Int Middle(int c) => new Vector3Int(KX + Cx(c) * P + 4, Y(Fl(c)), KZ + Cz(c) * P + 4);

        // ---- the plan ----------------------------------------------------------------------------------------------------------

        bool Fits(int f, int x, int z, int w, int d)
        {
            if (x < 0 || z < 0 || x + w > N || z + d > N) return false;
            for (int a = 0; a < w; a++) for (int b = 0; b < d; b++) if (owner[C(f, x + a, z + b)] != -1) return false;
            return true;
        }

        bool Put(Room kind, int f, int x, int z, int w, int d)
        {
            if (!Fits(f, x, z, w, d)) return false;
            for (int a = 0; a < w; a++) for (int b = 0; b < d; b++) owner[C(f, x + a, z + b)] = rooms.Count;
            rooms.Add(new Place { Kind = kind, F = f, X = x, Z = z, W = w, D = d });
            return true;
        }

        bool Somewhere(Room kind, int f, int w, int d)
        {
            for (int t = 0; t < 40; t++)
            {
                bool turn = rng.Next(2) == 0;
                int a = turn ? d : w, b = turn ? w : d;
                if (Put(kind, f, rng.Next(N - a + 1), rng.Next(N - b + 1), a, b)) return true;
            }
            return false;
        }

        bool Stairs(int low)
        {
            for (int t = 0; t < 60; t++)
            {
                var way = Ways[rng.Next(4)];
                int foot = C(low, rng.Next(N), rng.Next(N)), body = Next(foot, way), top = body < 0 ? -1 : Next(body, way);
                if (top < 0) continue;
                int up = N * N, stop = top + up;
                if (owner[foot] != -1 || owner[body] != -1 || owner[body + up] != -1 || owner[stop] != -1) continue;
                if (stairs.Exists(s => s.foot == foot || s.top == stop || s.top == foot || s.foot == stop)) continue;
                owner[body] = owner[body + up] = -2;
                stairs.Add((foot, body, stop, way));
                return true;
            }
            return false;
        }

        bool Plan()
        {
            Put(Room.Gatehall, 1, 2, 0, 3, 2);
            Put(Room.Throne, 2, 2, 2, 3, 3);
            if (!Stairs(1) || !Stairs(1) || !Stairs(0) || !Stairs(0)) return false;
            var wanted = new (Room kind, int f, int w, int d)[]
            {
                (Room.Treasury, 0, 2, 2), (Room.Prison, 0, 3, 2), (Room.Pit, 0, 3, 3), (Room.Store, 0, 2, 1), (Room.Smithy, 0, 2, 2),
                (Room.Barracks, 1, 2, 2), (Room.Mess, 1, 3, 2), (Room.Kitchen, 1, 2, 1), (Room.Kennel, 1, 2, 2), (Room.Barracks, 1, 2, 2), (Room.Store, 1, 1, 1),
                (Room.Sleeping, 2, 2, 2), (Room.Shaman, 2, 2, 2), (Room.WarRoom, 2, 2, 2), (Room.Armoury, 2, 2, 1), (Room.Barracks, 2, 2, 2),
            };
            foreach (var r in wanted)
                if (!Somewhere(r.kind, r.f, r.w, r.d) && r.kind != Room.Store && r.kind != Room.Barracks) return false;

            // Every passage and room hangs together: a random tree over the cells, the rooms counted as one place each.
            var up = new int[owner.Length + rooms.Count];
            for (int i = 0; i < up.Length; i++) up[i] = i;
            int Node(int c) => owner[c] >= 0 ? owner.Length + owner[c] : c;
            int Find(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
            foreach (var s in stairs) { Link(s.foot, s.top); up[Find(Node(s.foot))] = Find(Node(s.top)); }
            var edges = new List<(int a, int b)>();
            for (int c = 0; c < owner.Length; c++)
                foreach (var way in new[] { Vector3Int.right, Vector3Int.forward })
                {
                    int o = Next(c, way);
                    if (o < 0 || owner[c] == -2 || owner[o] == -2 || Node(c) == Node(o)) continue;
                    // You come to the foot and the top of a stairway from the front or the sides, never through its steps.
                    edges.Add((c, o));
                }
            for (int i = edges.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (edges[i], edges[k]) = (edges[k], edges[i]); }
            Place Of(int c) => owner[c] >= 0 ? rooms[owner[c]] : null;
            bool Full(int c, int most) { var r = Of(c); return r != null && r.Doors >= (r.Kind == Room.Treasury ? 1 : most); }
            var left = new List<(int, int)>();
            foreach (var (a, b) in edges)
            {
                int x = Find(Node(a)), y = Find(Node(b));
                if (x == y || Full(a, 3) || Full(b, 3) || Of(a) != null && Of(b) != null) { left.Add((a, b)); continue; }
                up[x] = y; Link(a, b);
            }
            // Ways round, so that you never quite know where you are.
            int loops = 0;
            foreach (var (a, b) in left)
            {
                bool apart = Find(Node(a)) != Find(Node(b));
                if (!apart && (loops >= 14 || Full(a, 2) || Full(b, 2) || Of(a) != null && Of(b) != null) || apart && (Of(a)?.Kind == Room.Treasury || Of(b)?.Kind == Room.Treasury)) continue;
                up[Find(Node(a))] = Find(Node(b)); Link(a, b); loops++;
            }
            int gate = Find(Node(C(1, 3, 0)));
            for (int r = 0; r < rooms.Count; r++) if (Find(owner.Length + r) != gate || rooms[r].Doors == 0) return false;
            foreach (var s in stairs) if (links[s.foot].Count < 2 || links[s.top].Count < 2 || Find(s.foot) != gate) return false;

            // Too many dead ends are only tiresome: fill some of them up again, but keep a good number.
            for (int turn = 0; turn < 3; turn++)
                for (int c = 0; c < owner.Length; c++)
                    if (owner[c] == -1 && links.TryGetValue(c, out var l) && l.Count == 1 && !stairs.Exists(s => s.foot == c || s.top == c) && rng.NextDouble() < 0.12)
                    {
                        int o = l[0];
                        if (Of(o) != null) { if (Of(o).Doors <= 1) continue; Of(o).Doors--; }
                        links[o].Remove(c); links.Remove(c);
                    }
            foreach (var kv in links) { dug[kv.Key] = true; if (owner[kv.Key] == -1 && kv.Value.Count == 1) DeadEnds++; }
            return true;
        }

        void Link(int a, int b)
        {
            if (!links.TryGetValue(a, out var l)) links[a] = l = new List<int>(4); l.Add(b);
            if (!links.TryGetValue(b, out l)) links[b] = l = new List<int>(4); l.Add(a);
            if (owner[a] >= 0) rooms[owner[a]].Doors++;
            if (owner[b] >= 0) rooms[owner[b]].Doors++;
        }

        // ---- the outside --------------------------------------------------------------------------------------------------------

        void Outside()
        {
            // The land: level inside the wall, and sloping back round it.
            for (int z = 0; z < Size; z++)
                for (int x = 0; x < Size; x++)
                {
                    int off = Mathf.Max(Mathf.Max(Rim - x, x - (Rim + Wall - 1)), Mathf.Max(Rim - z, z - (Rim + Wall - 1)));
                    v.Low[x + z * Size] = (short)(Ground - Mathf.Max(0, off)); v.High[x + z * Size] = (short)(Ground + Mathf.Max(0, off));
                }
            int a = Rim, b = Rim + Wall - 1, mid = Rim + Wall / 2;
            v.Box(a, Ground + 1, a, b, Tall - 1, b, Air);
            for (int z = a; z <= b; z++)
                for (int x = a; x <= b; x++)
                {
                    double r = rng.NextDouble();
                    v.Set(x, Ground, z, r < 0.35 ? BlockType.Dirt : r < 0.5 ? Stone : r < 0.6 ? BlockType.SoftStone : BlockType.Dirt);
                    for (int y = Ground - 3; y < Ground; y++) v.Set(x, y, z, Stone);   // nobody digs in under the wall
                }
            // The wall, with a walk on top behind battlements, and brown spikes.
            for (int i = a; i <= b; i++)
                foreach (bool side in new[] { false, true })
                    foreach (bool far in new[] { false, true })
                        for (int t = 0; t < 3; t++)
                        {
                            int q = far ? b - t : a + t, x = side ? q : i, z = side ? i : q;
                            v.Box(x, 1, z, x, Ground + 9, z, Stone);
                            if (t == 0)
                            {
                                v.Set(x, Ground + 10, z, Plate);
                                if ((i - a) % 4 < 2) v.Set(x, Ground + 11, z, Plate);
                                if ((i - a) % 12 == 6) v.Box(x, Ground + 1, z, x, Ground + 13, z, Plate);
                            }
                            if (t == 0 && (i - a) % 12 == 0 && i > a + 12 && i < b - 12 && Mathf.Abs(i - mid) > 12) v.Box(x, Ground + 6, z, x, Ground + 8, z, Banner);
                        }
            foreach (int x in new[] { a - 2, b - 10 }) foreach (int z in new[] { a - 2, b - 10 }) Tower(x, z, 13, 19 + rng.Next(3), x < mid, z < mid);
            Steps(a + 3, a + 24);
            Gate(mid);
            Yard(a, b, mid);
            v.Entrance = new Vector3Int(mid, Ground + 1, 3);
        }

        // A square tower: a room at its foot with a door to the yard, a bow goblin on top, and a stair between them round the inside.
        void Tower(int x0, int z0, int w, int h, bool west, bool south)
        {
            int x1 = x0 + w - 1, z1 = z0 + w - 1, g = Ground, top = g + h, mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { v.Low[x + z * Size] = v.High[x + z * Size] = Ground; }
            v.Box(x0, 1, z0, x1, top, z1, Stone);
            foreach (int x in new[] { x0, x1 }) foreach (int z in new[] { z0, z1 }) { v.Box(x, g + 1, z, x, top + 4, z, Plate); }
            for (int i = 0; i < w; i++)
                foreach (var (x, z) in new[] { (x0 + i, z0), (x0 + i, z1), (x0, z0 + i), (x1, z0 + i) })
                {
                    if (!v.Solid(x, top + 1, z)) v.Set(x, top + 1, z, Plate);
                    if (i % 3 == 0) { v.Set(x, top + 2, z, Plate); if (i % 6 == 0) v.Set(x, top + 3, z, Plate); }
                }
            foreach (int s in new[] { -1, 1 })
            {
                int bx = west ? x0 : x1, bz = south ? z0 : z1;
                v.Box(bx, top - 7, mz + s * 3, bx, top - 3, mz + s * 3, Banner); v.Box(mx + s * 3, top - 7, bz, mx + s * 3, top - 3, bz, Banner);
            }
            // the room, 5 high, and its door toward the yard
            v.Box(x0 + 3, g + 1, z0 + 3, x1 - 3, g + 5, z1 - 3, Air);
            int dz = south ? z1 : z0;
            for (int k = 0; k < 3; k++) v.Box(mx - 1, g + 1, dz + (south ? -k : k), mx + 1, g + 3, dz + (south ? -k : k), Air);
            Post(new Vector3Int(west ? x0 + 3 : x1 - 3, g, south ? z0 + 3 : z1 - 3));
            v.Crate(new Vector3Int(west ? x1 - 3 : x0 + 3, g + 1, south ? z0 + 3 : z1 - 3), "the tower's crate", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 3));
            v.Guard(new Vector3Int(mx, g + 1, mz), GoblinKind.Warrior, 4f, "tower watch");
            // fire bowls and the archer on top
            foreach (int s in new[] { -1, 1 }) { v.Set(mx + s * 5, top + 1, mz, Stone); v.Set(mx + s * 5, top + 2, mz, Torch); }
            v.Guard(new Vector3Int(mx, top + 1, mz), GoblinKind.Bowman, 3f, "lookout");
            // Over that room, level with the walk on the walls: a shaft with a door to the walk on both sides and a stair round it to the roof.
            int walk = g + 9, ox = west ? x0 + 3 : x1 - 3, oz = south ? z0 + 3 : z1 - 3, dx = west ? 1 : -1, dd = south ? 1 : -1;
            v.Box(x0 + 3, walk + 1, z0 + 3, x1 - 3, top - 1, z1 - 3, Air);
            v.Box(ox, walk + 1, oz + dd * 6, ox + dx, walk + 3, oz + dd * 9, Air);
            v.Box(ox + dx * 6, walk + 1, oz, ox + dx * 9, walk + 3, oz + dd, Air);
            var ring = new List<(int x, int z)>();
            for (int k = 1; k <= 6; k++) ring.Add((k, 6));
            for (int k = 5; k >= 0; k--) ring.Add((6, k));
            for (int k = 5; k >= 0; k--) ring.Add((k, 0));
            for (int k = 1; k <= 6; k++) ring.Add((0, k));
            for (int i = 0; i < (top - walk) * 2 && i < ring.Count; i++)
            {
                int x = ox + dx * ring[i].x, z = oz + dd * ring[i].z, y = walk + 1 + i / 2;
                v.Set(x, y, z, i % 2 == 0 ? BlockType.FortHalf : Stone);
                for (int k = 1; k <= 3; k++) if (y + k <= top) v.Set(x, y + k, z, Air);
            }
            v.Set(mx, walk + 1, mz, Stone); v.Set(mx, walk + 2, mz, Torch);
        }

        // The steps from the yard up to the walk on the wall.
        void Steps(int x, int z)
        {
            for (int i = 0; i < 18; i++)
                for (int k = 0; k < 2; k++)
                {
                    int y = Ground + 1 + i / 2;
                    v.Box(x + k, Ground + 1, z + i, x + k, y - 1, z + i, Stone);
                    v.Set(x + k, y, z + i, i % 2 == 0 ? BlockType.FortHalf : Stone);
                }
        }

        // The gate: a goblin's face. The mouth is the way in, with teeth; fire burns behind the eyes.
        void Gate(int mid)
        {
            int z0 = Rim - 3, z1 = Rim + 6, g = Ground;
            for (int z = z0; z <= z1; z++) for (int x = mid - 13; x <= mid + 12; x++) v.Low[x + z * Size] = v.High[x + z * Size] = Ground;
            v.Box(mid - 11, 1, z0, mid + 10, g + 17, z1, Stone);
            v.Box(mid - 13, 1, z0 + 1, mid - 12, g + 12, z1, Plate); v.Box(mid + 11, 1, z0 + 1, mid + 12, g + 12, z1, Plate);
            // ears of plate, brows, horns
            foreach (int s in new[] { -1, 1 })
            {
                int X(int d) => s < 0 ? mid - 1 - d : mid + d;
                for (int i = 0; i < 6; i++) v.Box(X(12 + i), g + 10 + i / 2, z0 + 3, X(12 + i), g + 14 - i / 2 + (i > 3 ? 1 : 0), z0 + 4, Plate);
                for (int i = 0; i < 9; i++) v.Box(X(6 + i / 3), g + 18 + i, z0 + 3, X(7 + i / 3), g + 18 + i, z0 + 4 + (i < 4 ? 1 : 0), Plate);
                v.Box(X(2), g + 14, z0 - 1, X(8), g + 14, z0 - 1, Plate); v.Box(X(7), g + 15, z0 - 1, X(9), g + 15, z0 - 1, Plate);
                // the eye: a hollow with a torch in it
                v.Box(X(3), g + 11, z0, X(6), g + 13, z0 + 2, Air); v.Set(X(3), g + 13, z0, Stone);
                v.Set(X(5), g + 11, z0 + 2, Plate); v.Set(X(5), g + 12, z0 + 2, Torch); v.Set(X(4), g + 11, z0 + 1, Torch);
                v.Box(X(9), g + 2, z0 - 1, X(9), g + 8, z0 - 1, Banner);
            }
            v.Box(mid - 1, g + 9, z0 - 1, mid, g + 12, z0 - 1, Stone);   // the nose
            v.Box(mid - 2, g + 9, z0 - 2, mid + 1, g + 10, z0 - 1, Stone);
            // the mouth: six wide, pointed, all the way through
            for (int z = z0 - 1; z <= z1; z++)
            {
                v.Box(mid - 3, g + 1, z, mid + 2, g + 5, z, Air);
                v.Box(mid - 2, g + 6, z, mid + 1, g + 6, z, Air);
                v.Box(mid - 3, g, z, mid + 2, g, z, Stone);
            }
            foreach (int z in new[] { z0, z1 })
            {
                foreach (int x in new[] { mid - 2, mid + 1 }) v.Set(x, g + 6, z, Plate);
                foreach (int x in new[] { mid - 3, mid + 2 }) v.Box(x, g + 4, z, x, g + 5, z, Plate);
            }
            for (int x = mid - 11; x <= mid + 10; x++) if ((x - mid + 11) % 3 != 2) v.Set(x, g + 18, z0, Plate);
            foreach (int s in new[] { -1, 1 })
            {
                int x = s < 0 ? mid - 5 : mid + 4;
                v.Set(x, g + 1, z0 - 2, Plate); v.Set(x, g + 2, z0 - 2, Plate); v.Set(x, g + 3, z0 - 2, Torch);
            }
            v.Guard(new Vector3Int(mid - 2, g + 1, z1 + 2), GoblinKind.Warrior, 2f, "gate");
            v.Guard(new Vector3Int(mid + 1, g + 1, z1 + 2), GoblinKind.Warrior, 2f, "gate");
        }

        void Yard(int a, int b, int mid)
        {
            int g = Ground;
            // a paved way from the gate to the keep, and spikes on both sides
            for (int z = Rim + 7; z < KZ; z++) v.Box(mid - 3, g, z, mid + 2, g, z, Stone);
            for (int k = 0; k < 7; k++)
                foreach (int s in new[] { -1, 1 })
                {
                    int x = s < 0 ? mid - 6 - k * 3 : mid + 5 + k * 3, z = Rim + 10 + rng.Next(2);
                    v.Box(x, g + 1, z, x, g + 2 + rng.Next(2), z, Plate);
                }
            // tents of plate with a bedroll in each, round two fires
            foreach (int s in new[] { -1, 1 })
            {
                int cx = s < 0 ? mid - 24 : mid + 23, cz = Rim + 15;
                v.Box(cx - 1, g, cz - 1, cx + 1, g, cz + 1, Stone);
                v.Set(cx, g + 1, cz, BlockType.FortHalf); v.Set(cx, g + 2, cz, Air);
                foreach (var d in Ways) { v.Set(cx + d.x, g + 1, cz + d.z, Torch); v.Set(cx + d.x * 3, g + 1, cz + d.z * 3, BlockType.Log); }
                v.Guard(new Vector3Int(cx + 2, g + 1, cz + 2), GoblinKind.Warrior, 5f, "by the fire");
                v.Guard(new Vector3Int(cx - 2, g + 1, cz - 2), s < 0 ? GoblinKind.Bowman : GoblinKind.Brute, 5f, "by the fire");
            }
            foreach (int x in new[] { a + 5, b - 9 })
                for (int z = KZ + 8; z < KZ + Keep - 8; z += 12) Tent(x, z);
            // a catapult on each side of the way
            foreach (int x in new[] { mid - 14, mid + 11 })
            {
                v.Box(x, g + 1, Rim + 13, x + 2, g + 1, Rim + 17, BlockType.Log);
                v.Box(x + 1, g + 2, Rim + 14, x + 1, g + 3, Rim + 14, BlockType.Log); v.Set(x + 1, g + 4, Rim + 13, BlockType.Planks); v.Set(x + 1, g + 5, Rim + 12, Stone);
            }
            v.Guard(new Vector3Int(a + 4, g + 1, b - 14), GoblinKind.Bowman, 8f, "round the back");
            v.Guard(new Vector3Int(mid, g + 1, b - 4), GoblinKind.Warrior, 9f, "round the back");
            v.Guard(new Vector3Int(b - 4, g + 1, KZ + 24), GoblinKind.Warrior, 8f, "round the side");
            // the walk on the wall
            v.Guard(new Vector3Int(mid - 20, g + 10, a + 1), GoblinKind.Bowman, 6f, "on the wall");
            v.Guard(new Vector3Int(mid + 20, g + 10, a + 1), GoblinKind.Crossbowman, 6f, "on the wall");
        }

        void Tent(int x, int z)
        {
            int g = Ground;
            for (int k = 0; k < 6; k++)
            {
                v.Set(x, g + 1, z + k, Plate); v.Set(x + 4, g + 1, z + k, Plate); v.Set(x, g + 2, z + k, Plate); v.Set(x + 4, g + 2, z + k, Plate);
                v.Set(x + 1, g + 3, z + k, Plate); v.Set(x + 3, g + 3, z + k, Plate); v.Set(x + 2, g + 4, z + k, k % 2 == 0 ? Plate : Banner);
            }
            v.Box(x + 1, g + 1, z + 5, x + 3, g + 2, z + 5, Plate); v.Set(x + 2, g + 3, z + 5, Plate);
            Bed(new Vector3Int(x + 1, g + 1, z + 3), Vector3Int.forward);
            v.Set(x + 3, g + 1, z + 4, Torch);
        }

        // ---- the keep -------------------------------------------------------------------------------------------------------------

        /// <summary>A place to put a torch: a stub of plate with the fire on top.</summary>
        void Post(Vector3Int floor) { v.Set(floor + Vector3Int.up, Plate); v.Set(floor + Vector3Int.up * 2, Torch); }

        /// <summary>A bed two blocks long: a wooden box with a fur, and the head end higher.</summary>
        void Bed(Vector3Int at, Vector3Int way) { v.Set(at, BlockType.Planks); v.Set(at + way, BlockType.Log); }

        void Inside()
        {
            int x1 = KX + Keep - 1, z1 = KZ + Keep - 1, roof = Y(2) + Storey, bottom = Y(0) - 1;
            v.Box(KX - 1, bottom, KZ - 1, x1 + 1, roof, z1 + 1, Stone);
            v.Box(KX - 1, bottom - 1, KZ - 1, x1 + 1, bottom - 1, z1 + 1, Stone);
            Face(roof, x1, z1);

            // the rooms, then the passages: they break through the walls where a door belongs
            foreach (var r in rooms)
                v.Box(KX + r.X * P + 1, Y(r.F) + 1, KZ + r.Z * P + 1, KX + (r.X + r.W) * P - 1, Y(r.F) + Storey - 1, KZ + (r.Z + r.D) * P - 1, Air);
            foreach (var kv in links)
            {
                int c = kv.Key;
                if (owner[c] == -1) { var m = Middle(c); v.Box(m.x - 1, m.y + 1, m.z - 1, m.x + 1, m.y + 4, m.z + 1, Air); }
                foreach (int o in kv.Value)
                {
                    if (Fl(o) != Fl(c)) continue;
                    var way = new Vector3Int(Cx(o) - Cx(c), 0, Cz(o) - Cz(c));
                    var side = new Vector3Int(way.z, 0, way.x);
                    var m = Middle(c);
                    for (int i = 1; i <= 4; i++)
                        for (int s = -1; s <= 1; s++)
                            for (int y = 1; y <= 4; y++)
                            {
                                // a beam across every doorway, low enough to look like one, high enough for the brute
                                bool beam = i == 4 && y == 4;
                                v.Set(m + way * i + side * s + Vector3Int.up * y, beam ? Plate : Air);
                            }
                }
            }
            foreach (var s in stairs) Stairway(s.foot, s.way);
            Lights();
            foreach (var r in rooms) Furnish(r);
            // the way in from the yard
            int door = KX + 3 * P + 4;
            v.Box(door - 2, Ground + 1, KZ - 2, door + 2, Ground + 5, KZ, Air);
            v.Box(door - 2, Ground, KZ - 2, door + 2, Ground, KZ, Stone);
            DeadEndFinds();
            Throne();
        }

        // Buttresses, banners, barred windows, spikes on the roof.
        void Face(int roof, int x1, int z1)
        {
            for (int i = -1; i <= Keep; i++)
                foreach (bool side in new[] { false, true })
                    foreach (bool far in new[] { false, true })
                    {
                        int x = side ? (far ? x1 + 1 : KX - 1) : KX + i, z = side ? KZ + i : (far ? z1 + 1 : KZ - 1);
                        int ox = side ? (far ? 1 : -1) : 0, oz = side ? 0 : far ? 1 : -1;
                        v.Set(x, roof + 1, z, Plate);
                        if (i % 3 != 2) v.Set(x, roof + 2, z, Plate);
                        if (i % P == 0)
                        {
                            for (int y = Ground + 1; y <= roof + 4 + i / P % 2; y++) v.Set(x + ox, y, z + oz, y > roof - 2 ? Plate : Stone);
                            continue;
                        }
                        bool door = !side && !far && Mathf.Abs(KX + i - (KX + 3 * P + 4)) <= 4;
                        if (i % P == 4 && i / P % 2 == 1 && !door) v.Box(x, Ground + 6, z, x, Ground + 11, z, Banner);
                        if ((i % P == 3 || i % P == 5) && i / P % 2 == 0 && !door)
                        {
                            v.Box(x, Ground + 8, z, x, Ground + 9, z, Air);   // a slit with a light behind it
                            v.Set(x, Ground + 8, z, Torch);
                        }
                    }
        }

        // Twelve half steps, three wide, up through the floor. The cell between foot and top is all stairs.
        void Stairway(int foot, Vector3Int way)
        {
            var m = Middle(foot);
            var side = new Vector3Int(way.z, 0, way.x);
            for (int i = 0; i < 16 - 3; i++)
            {
                int step = Mathf.Clamp(i, 0, 12);
                int y = (step + 1) / 2;   // steps stand on: 0, half, 1, one and a half...
                for (int s = -1; s <= 1; s++)
                {
                    var at = m + way * (i + 2) + side * s;
                    for (int k = 1; k <= Storey; k++) v.Set(at + Vector3Int.up * k, k < y || k == y && step % 2 == 0 ? Stone : k == y ? BlockType.FortHalf : Air);
                    for (int k = Storey + 1; k <= Storey + 4; k++) v.Set(at + Vector3Int.up * k, Air);
                }
            }
        }

        // Fires in the walls. They stand in holes, so a passage stays free, and not everywhere: some corners are black.
        void Lights()
        {
            foreach (var kv in links)
            {
                int c = kv.Key;
                if (owner[c] != -1 || rng.NextDouble() < 0.3) continue;
                var m = Middle(c);
                int from = rng.Next(4);
                for (int k = 0; k < 4; k++)
                {
                    var d = Ways[(from + k) % 4];
                    var hole = m + d * 2 + Vector3Int.up * 2;
                    if (!v.Is(hole.x, hole.y, hole.z, Stone) || !v.Is(hole.x, hole.y - 1, hole.z, Stone)) continue;
                    v.Set(hole, Torch); v.Set(hole + Vector3Int.up, Air); v.Set(hole + Vector3Int.down, Plate);
                    break;
                }
            }
            // rags of banners in the passages that go straight on
            foreach (var kv in links)
            {
                int c = kv.Key;
                if (owner[c] != -1 || rng.NextDouble() < 0.6) continue;
                var m = Middle(c); var d = Ways[rng.Next(4)];
                var at = m + d * 2 + Vector3Int.up * 3;
                if (v.Is(at.x, at.y, at.z, Stone) && v.Is(at.x, at.y - 1, at.z, Stone)) v.Set(at, Banner);
            }
        }

        void DeadEndFinds()
        {
            int n = 0;
            foreach (var kv in links)
            {
                int c = kv.Key;
                if (owner[c] != -1) continue;
                var m = Middle(c) + Vector3Int.up;
                bool stair = stairs.Exists(s => s.foot == c || s.top == c);
                if (kv.Value.Count == 1 && !stair)
                {
                    n++;
                    if (n % 3 == 0) v.Crate(m, "hidden in a corner", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 3));
                    else if (n % 3 == 1) v.Guard(m, GoblinKind.Bomber, 2f, "in the dark");
                }
                else if (!stair && rng.NextDouble() < 0.2) v.Guard(m, rng.NextDouble() < 0.6 ? GoblinKind.Warrior : GoblinKind.Bowman, 10f, "on patrol");
            }
        }

        void Furnish(Place r)
        {
            int x0 = KX + r.X * P + 1, z0 = KZ + r.Z * P + 1, x1 = KX + (r.X + r.W) * P - 1, z1 = KZ + (r.Z + r.D) * P - 1, y = Y(r.F), mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
            Vector3Int At(int x, int z) => new Vector3Int(x, y + 1, z);
            // Something only goes where you do not have to pass: never in front of a door (the doors are in the middle of the cells).
            bool Clear(int x, int z)
            {
                if (!v.Air(x, y + 1, z)) return false;
                foreach (var d in Ways)
                    for (int k = 1; k <= 2; k++)
                    {
                        int nx = x + d.x * k, nz = z + d.z * k;
                        if (nx < x0 || nz < z0 || nx > x1 || nz > z1) { if (v.Air(nx, y + 1, nz) || v.Air(nx, y + 2, nz)) return false; break; }
                    }
                return true;
            }
            void Put(int x, int z, BlockType b, int high = 1) { if (Clear(x, z)) for (int k = 1; k <= high; k++) v.Set(x, y + k, z, b); }
            void Chest(int x, int z, string tag, ItemStack[] loot)
            {
                for (int k = 0; k < 6; k++) { int a = Mathf.Clamp(x + (k + 1) / 2 * (k % 2 == 0 ? 1 : -1), x0, x1); if (Clear(a, z)) { v.Crate(At(a, z), tag, loot); return; } }
                v.Crate(At(mx, mz), tag, loot);
            }
            void Corners() { foreach (int x in new[] { x0, x1 }) foreach (int z in new[] { z0, z1 }) Post(new Vector3Int(x, y, z)); }
            void Hang(int step) { for (int x = x0 + 1; x < x1; x += step) foreach (int z in new[] { z0 - 1, z1 + 1 }) if (v.Is(x, y + 3, z, Stone) && v.Is(x, y + 2, z, Stone)) v.Box(x, y + 2, z, x, y + 4, z, Banner); }

            switch (r.Kind)
            {
                case Room.Gatehall:
                    Corners(); Hang(4);
                    foreach (int x in new[] { mx - 6, mx + 6 }) for (int k = 1; k < Storey; k++) v.Set(x, y + k, mz, k == 3 ? Banner : Plate);
                    v.Guard(At(mx - 3, mz + 2), GoblinKind.Brute, 3f, "keeper of the gate");
                    v.Guard(At(mx + 4, mz + 1), GoblinKind.Warrior, 4f, "gate hall"); v.Guard(At(mx + 7, mz - 2), GoblinKind.Crossbowman, 3f, "gate hall");
                    break;
                case Room.Barracks:
                    Corners(); Hang(6);
                    for (int x = x0 + 2; x < x1 - 1; x += 3)
                        foreach (bool far in new[] { false, true })
                            if (Clear(x, far ? z1 : z0) && Clear(x, far ? z1 - 1 : z0 + 1)) Bed(At(x, far ? z1 - 1 : z0 + 1), far ? Vector3Int.forward : Vector3Int.back);
                    Chest(mx, mz, "the watch's things", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 3));
                    v.Guard(At(mx - 3, mz), GoblinKind.Warrior, 4f, "off duty"); v.Guard(At(mx + 3, mz), GoblinKind.Bowman, 4f, "off duty"); v.Guard(At(mx, mz + 3), GoblinKind.Warrior, 4f, "off duty");
                    break;
                case Room.Sleeping:   // the chief's own: one great bed, furs, his crate
                    Corners(); Hang(3);
                    for (int a = -1; a <= 1; a++) { v.Set(mx + a, y + 1, mz, BlockType.Planks); v.Set(mx + a, y + 1, mz + 1, BlockType.Planks); v.Set(mx + a, y + 1, mz + 2, BlockType.Log); }
                    foreach (int a in new[] { -2, 2 }) for (int k = 1; k <= 3; k++) v.Set(mx + a, y + k, mz + 2, Plate);
                    v.Crate(At(mx + 2, mz - 1), "the chief's own crate", DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, 5, ItemStack.Of(ItemId.Ruby, rng.Next(1, 3))));
                    v.Guard(At(mx - 3, mz - 3), GoblinKind.Elite, 3f, "at the chief's bed");
                    break;
                case Room.Mess:
                    Corners(); Hang(5);
                    for (int row = -1; row <= 1; row += 2)
                    {
                        bool wide = x1 - x0 > z1 - z0;
                        for (int k = -4; k <= 4; k++)
                        {
                            int x = wide ? mx + k : mx + row * 3, z = wide ? mz + row * 3 : mz + k;
                            if (Clear(x, z)) v.Set(x, y + 1, z, BlockType.Planks);
                            if (k % 4 == 2 || k == -2) if (v.Is(x, y + 1, z, BlockType.Planks)) v.Set(x, y + 2, z, Torch);
                        }
                    }
                    Chest(x0 + 2, z0, "supper", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 3, ItemStack.Of(ItemId.CookedMeat, rng.Next(3, 7)), ItemStack.Of(ItemId.Bread, rng.Next(2, 5))));
                    v.Guard(At(mx, mz), GoblinKind.Warrior, 4f, "eating"); v.Guard(At(mx - 5, mz), GoblinKind.Bowman, 4f, "eating"); v.Guard(At(mx + 5, mz), GoblinKind.Brute, 4f, "eating");
                    v.Guard(At(mx + 2, mz + 1), GoblinKind.Bomber, 4f, "eating");
                    break;
                case Room.Kitchen:
                    Corners();
                    Put(mx, z1, BlockType.ClayKiln); Put(mx + 1, z1, BlockType.ClayKiln); Put(mx - 1, z1, Stone, 2); Put(mx + 2, z1, Stone, 2);
                    Put(x0, mz + 1, BlockType.CraftingTable);
                    Chest(x1 - 1, z0, "the larder", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 2, ItemStack.Of(ItemId.CookedMeat, rng.Next(2, 5)), ItemStack.Of(ItemId.Coal, rng.Next(4, 9))));
                    v.Guard(At(mx, mz), GoblinKind.Warrior, 3f, "cook");
                    break;
                case Room.Armoury:
                    Corners();
                    for (int x = x0 + 2; x < x1; x += 2) { Put(x, z0, x % 4 == 0 ? Plate : BlockType.Log, 2); }
                    Put(mx, z1, BlockType.Anvil);
                    Chest(mx + 2, z1, "weapons", DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, 4, ItemStack.Of(ItemId.IronSword, 1)));
                    v.Guard(At(mx, mz), GoblinKind.Elite, 3f, "armourer"); v.Guard(At(mx + 2, mz), GoblinKind.Crossbowman, 3f, "armoury");
                    break;
                case Room.Prison:   // cages of plate along both long walls, with a gap to look in
                    foreach (bool far in new[] { false, true })
                        for (int x = x0 + 1; x + 4 <= x1; x += 5)
                        {
                            int z = far ? z1 - 3 : z0 + 3;
                            bool free = true;
                            for (int k = 0; k <= 4; k++) for (int q = far ? z : z0; q <= (far ? z1 : z); q++) free &= Clear(x + k, q);
                            if (!free) continue;
                            for (int k = 0; k <= 4; k++) if (k % 2 == 0) for (int h = 1; h < Storey; h++) v.Set(x + k, y + h, z, Plate);
                            foreach (int side in new[] { x, x + 4 }) for (int q = far ? z + 1 : z0; q <= (far ? z1 : z - 1); q++) for (int h = 1; h < Storey; h++) v.Set(side, y + h, q, Plate);
                        }
                    Post(new Vector3Int(mx, y, mz));
                    Chest(mx + 2, mz, "what the prisoners had", DungeonLoot.Roll(rng, DungeonLoot.OldMine, 4));
                    v.Guard(At(mx - 3, mz), GoblinKind.Brute, 4f, "jailer"); v.Guard(At(mx + 4, mz), GoblinKind.Warrior, 4f, "jailer");
                    break;
                case Room.Pit:   // where the brutes fight each other: a ring of posts with torches
                    Corners(); Hang(4);
                    for (int k = 0; k < 16; k++)
                    {
                        float t = k * Mathf.PI / 8f; int x = mx + Mathf.RoundToInt(Mathf.Sin(t) * 7f), z = mz + Mathf.RoundToInt(Mathf.Cos(t) * 7f);
                        if (k % 4 == 0) continue;
                        v.Set(x, y + 1, z, Plate); if (k % 2 == 0) v.Set(x, y + 2, z, Torch);
                    }
                    for (int x = -5; x <= 5; x++) for (int z = -5; z <= 5; z++) if (x * x + z * z <= 27) v.Set(mx + x, y, mz + z, rng.NextDouble() < 0.5 ? Plate : Stone);
                    v.Guard(At(mx - 3, mz), GoblinKind.Brute, 5f, "in the pit"); v.Guard(At(mx + 3, mz + 1), GoblinKind.Brute, 5f, "in the pit");
                    v.Guard(At(x0 + 2, z0 + 2), GoblinKind.Bowman, 3f, "watching"); v.Guard(At(x1 - 2, z1 - 2), GoblinKind.Warrior, 3f, "watching");
                    break;
                case Room.Kennel:   // the beast master's: straw, bones and cages
                    Corners();
                    for (int x = x0 + 1; x < x1; x++) for (int z = z0 + 1; z < z1; z++) if (rng.NextDouble() < 0.3) v.Set(x, y, z, Plate);
                    foreach (int x in new[] { x0 + 3, x1 - 3 }) { Put(x, z0, Plate, 4); Put(x, z0 + 1, Plate, 4); Put(x, z1, Plate, 4); Put(x, z1 - 1, Plate, 4); }
                    Chest(mx - 1, z0, "feed", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 3, ItemStack.Of(ItemId.RawMeat, rng.Next(2, 6))));
                    v.Guard(At(mx, mz + 2), GoblinKind.BeastMaster, 4f, "with his beasts");
                    break;
                case Room.Shaman:
                    Corners(); Hang(3);
                    foreach (int k in new[] { -2, 2 }) foreach (int q in new[] { -2, 2 }) { v.Set(mx + k, y + 1, mz + q, Plate); v.Set(mx + k, y + 2, mz + q, Torch); }
                    v.Set(mx, y + 1, mz, Banner); v.Set(mx, y, mz, Plate);
                    Chest(x1 - 2, z1, "bones and stones", DungeonLoot.Roll(rng, DungeonLoot.DeepTreasure, 3));
                    v.Guard(At(mx, mz + 3), GoblinKind.Wizard, 3f, "shaman"); v.Guard(At(mx - 3, mz - 3), GoblinKind.BeastMaster, 4f, "guest of the shaman");
                    break;
                case Room.WarRoom:
                    Corners(); Hang(2);
                    for (int a = -2; a <= 2; a++) for (int q = -1; q <= 1; q++) v.Set(mx + a, y + 1, mz + q, BlockType.Planks);
                    v.Set(mx - 1, y + 2, mz, Torch); v.Set(mx + 1, y + 2, mz, BlockType.FortHalf); v.Set(mx + 2, y + 2, mz + 1, BlockType.StonePebble);
                    Chest(x0 + 2, z1, "plans and pay", DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, 4));
                    v.Guard(At(mx, mz + 3), GoblinKind.Elite, 3f, "captain"); v.Guard(At(mx + 4, mz - 2), GoblinKind.Crossbowman, 3f, "captain's man");
                    break;
                case Room.Smithy:
                    Corners();
                    Put(mx, z1, BlockType.ClayKiln); Put(mx - 2, mz, BlockType.Anvil); Put(mx + 2, mz, BlockType.Anvil); Put(x0, mz + 1, BlockType.CraftingTable);
                    Chest(mx + 2, z1, "ore and iron", DungeonLoot.Roll(rng, DungeonLoot.Mine, 5));
                    v.Guard(At(mx, mz), GoblinKind.Brute, 4f, "smith"); v.Guard(At(mx + 3, mz + 3), GoblinKind.Bomber, 4f, "powder boy");
                    break;
                case Room.Treasury:
                    Corners();
                    foreach (int a in new[] { -3, 3 }) foreach (int q in new[] { -3, 3 }) for (int k = 1; k < Storey; k++) v.Set(mx + a, y + k, mz + q, Plate);
                    v.Box(mx - 1, y, mz - 1, mx + 1, y, mz + 1, Plate);
                    v.Crate(At(mx, mz), "the hoard", DungeonLoot.Roll(rng, DungeonLoot.DeepTreasure, 7, ItemStack.Of(ItemId.Ruby, rng.Next(2, 5))));
                    v.Crate(At(mx - 1, mz), "the hoard", DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, 7, ItemStack.Of(ItemId.GoldIngot, rng.Next(3, 8))));
                    v.Crate(At(mx + 1, mz), "the hoard", DungeonLoot.Roll(rng, DungeonLoot.DeepTreasure, 5, ItemStack.Of(ItemId.RelicOfWar, 1)));
                    v.Guard(At(mx - 4, mz), GoblinKind.Brute, 3f, "guard of the hoard"); v.Guard(At(mx + 4, mz), GoblinKind.Elite, 3f, "guard of the hoard");
                    v.Guard(At(mx, mz + 4), GoblinKind.Wizard, 3f, "guard of the hoard");
                    break;
                case Room.Store:
                    Post(new Vector3Int(x0, y, z0)); Post(new Vector3Int(x1, y, z1));
                    Put(x1, z0, BlockType.Planks, 2); Put(x1 - 1, z0, BlockType.Planks); Put(x0, z1, BlockType.Log, 2); Put(x0 + 1, z1, BlockType.Log);
                    Chest(x1, z0 + 1, "stores", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 4)); Chest(x0, z1 - 1, "stores", DungeonLoot.Roll(rng, DungeonLoot.Mine, 4));
                    v.Guard(At(mx, mz), GoblinKind.Bomber, 2f, "storekeeper");
                    break;
            }
        }

        // The chief's hall, twice as high as the rest, under the great tower. At its far end the totem.
        void Throne()
        {
            var r = rooms.Find(o => o.Kind == Room.Throne);
            int x0 = KX + r.X * P + 1, z0 = KZ + r.Z * P + 1, x1 = x0 + 3 * P - 2, z1 = z0 + 3 * P - 2, y = Y(2), mx = (x0 + x1) / 2, mz = (z0 + z1) / 2, top = y + 15;
            v.Box(x0 - 2, y + Storey, z0 - 2, x1 + 2, top, z1 + 2, Stone);
            v.Box(x0, y + Storey - 1, z0, x1, top - 2, z1, Air);
            // the tower's crown
            for (int i = -2; i <= x1 - x0 + 2; i++)
                foreach (var (x, z) in new[] { (x0 + i, z0 - 2), (x0 + i, z1 + 2), (x0 - 2, z0 + i), (x1 + 2, z0 + i) })
                {
                    v.Set(x, top + 1, z, Plate); if ((i + 2) % 3 != 2) v.Set(x, top + 2, z, Plate);
                    if ((i + 2) % 9 == 0) v.Box(x, top + 1, z, x, top + 6, z, Plate);
                    if ((i + 2) % 9 == 4) v.Box(x, top - 7, z, x, top - 2, z, Banner);
                }
            foreach (int a in new[] { x0, x1 }) foreach (int b in new[] { z0, z1 }) { v.Set(a, top + 1, b, Stone); v.Set(a, top + 2, b, Torch); }
            // The great tower over the hall, seen from far away: a skull of iron looks out over the gate, fire in its eyes.
            {
                int a0 = mx - 6, a1 = mx + 6, b0 = z1 - 11, b1 = z1 + 1, foot = top + 1, crown = top + 15;
                v.Box(a0, foot, b0, a1, crown, b1, Stone);
                foreach (int a in new[] { a0, a1 }) foreach (int b in new[] { b0, b1 }) v.Box(a, foot, b, a, crown + 6, b, Plate);
                for (int i = 0; i <= 12; i++)
                    foreach (var (x, z) in new[] { (a0 + i, b0 - 1), (a0 + i, b1 + 1), (a0 - 1, b0 + i), (a1 + 1, b0 + i) })
                    {
                        v.Set(x, crown - 1, z, Plate); v.Set(x, crown, z, Plate); if (i % 3 != 2) v.Set(x, crown + 1, z, Plate); if (i % 4 == 0) v.Set(x, crown + 2, z, Plate);
                    }
                string[] skull = { ".PPPPPPP.", "PPPPPPPPP", "PP..P..PP", "PP..P..PP", "PPPP.PPPP", ".PPPPPPP.", "..P.P.P..", "..P.P.P.." };
                for (int k = 0; k < skull.Length; k++)
                    for (int i = 0; i < 9; i++) if (skull[k][i] == 'P') v.Set(mx - 4 + i, crown - 4 - k, b0 - 1, Plate);
                foreach (int x in new[] { mx - 2, mx + 1 }) { v.Box(x, crown - 7, b0, x + 1, crown - 6, b0, Air); v.Set(x, crown - 7, b0, Torch); v.Set(x + 1, crown - 7, b0, Torch); }
                foreach (int x in new[] { a0 - 1, a1 + 1 }) foreach (int z in new[] { b0 + 4, b0 + 8 }) v.Box(x, crown - 9, z, x, crown - 3, z, Banner);
            }
            // pillars with fires, a red way to the seat
            foreach (int a in new[] { mx - 6, mx + 6 })
                for (int z = z0 + 3; z <= z1 - 3; z += 5)
                {
                    for (int k = 1; k < 14; k++) v.Set(a, y + k, z, k % 5 == 3 ? Banner : Plate);
                    int inner = a < mx ? a + 1 : a - 1;
                    v.Set(inner, y + 1, z, Plate); v.Set(inner, y + 2, z, Torch);
                }
            for (int z = z0; z <= z1 - 5; z++) v.Box(mx - 1, y, z, mx + 1, y, z, Plate);
            // the dais: two half steps up, the seat, and behind it the totem
            v.Box(mx - 4, y + 1, z1 - 5, mx + 4, y + 1, z1, Stone); for (int x = mx - 4; x <= mx + 4; x++) v.Set(x, y + 1, z1 - 6, BlockType.FortHalf);
            v.Set(mx - 3, y + 2, z1 - 2, Plate); v.Set(mx - 3, y + 3, z1 - 2, Torch); v.Set(mx + 3, y + 2, z1 - 2, Plate); v.Set(mx + 3, y + 3, z1 - 2, Torch);
            v.Box(mx - 2, y + 2, z1 - 3, mx - 2, y + 4, z1 - 3, Plate); v.Set(mx - 2, y + 2, z1 - 4, BlockType.FortHalf); v.Set(mx - 3, y + 2, z1 - 4, Plate); v.Set(mx - 1, y + 2, z1 - 4, Plate);
            v.Box(mx + 1, y + 2, z1 - 1, mx + 1, y + 2, z1 - 1, Plate);
            v.Set(mx + 1, y + 3, z1 - 1, BlockType.GoblinTotem);
            for (int k = -4; k <= 4; k += 2) v.Box(mx + k, y + 5, z1 + 1, mx + k, y + 9, z1 + 1, Banner);
            v.Crate(new Vector3Int(mx + 4, y + 2, z1), "the chief's hoard", DungeonLoot.Roll(rng, DungeonLoot.DeepTreasure, 6, ItemStack.Of(ItemId.GoldIngot, rng.Next(4, 9))));
            v.Guard(new Vector3Int(mx, y + 2, z1 - 4), GoblinKind.Elite, 4f, "the chief");
            v.Guard(new Vector3Int(mx - 4, y + 1, mz), GoblinKind.Brute, 4f, "the chief's guard"); v.Guard(new Vector3Int(mx + 4, y + 1, mz), GoblinKind.Brute, 4f, "the chief's guard");
            v.Guard(new Vector3Int(mx + 2, y + 1, mz + 3), GoblinKind.BeastMaster, 4f, "the chief's hunter"); v.Guard(new Vector3Int(mx - 2, y + 1, z0 + 3), GoblinKind.Crossbowman, 3f, "the chief's guard");
        }
    }
}
