using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What a spider nest looks like: webs across the corners of the cave, silk hanging from the roof and pale egg sacs.
    /// It is worked out from the blocks around the nest and the home cell alone, so the host and every joined game see
    /// the same one; only the home cell travels over the network. It is scenery: nothing bumps into it.
    /// </summary>
    public sealed class SpiderNestView : MonoBehaviour
    {
        public static readonly List<SpiderNestView> All = new List<SpiderNestView>();
        public int NetId;
        public SurfaceNode Home { get; private set; }
        public bool Built { get; private set; }
        float retry;

        public static SpiderNestView Create(SurfaceNode home, int id = 0)
        {
            var v = new GameObject("Spider nest").AddComponent<SpiderNestView>();
            v.NetId = id;
            v.Home = home;
            v.transform.position = home.Point;
            return v;
        }

        /// <summary>On a joined game: the host sends the middle of the home face; which face it is, the blocks tell.</summary>
        public static SpiderNestView CreateRemote(int id, Vector3 point)
        {
            // Nests are always founded on a floor (SpiderCaves), so the home cell sits on top of this point.
            return Create(new SurfaceNode(SpiderGrid.CellOf(point + Vector3.up * .5f), SpiderGrid.Floor), id);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (Built || Time.time < retry) return;
            retry = Time.time + .5f;
            var world = VoxelWorld.Instance;
            // Wait until the cave round it is there.
            for (int x = -8; x <= 8; x += 8)
                for (int z = -8; z <= 8; z += 8)
                    if (world == null || !world.TryGetBlock(Home.Cell.x + x, Home.Cell.y, Home.Cell.z + z, out _)) return;
            Build(world);
        }

        const int Silk = 0xccd4d1, Dim = 0x99a3a6, Egg = 0xdbd1b3, EggDark = 0x9e8f73;

        void Build(VoxelWorld world)
        {
            Built = true;
            var near = new List<SurfaceNode>();
            var far = new List<int>();
            SpiderGrid.Flood(world, Home, 8, 900, near, far);
            var rng = new System.Random(Home.Cell.x * 73856093 ^ Home.Cell.y * 19349663 ^ Home.Cell.z * 83492791);
            var b = new SpiderMesh();
            var verts = new List<Vector3>();
            int webs = 0, eggs = 0, threads = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var n = near[i];
                double dice = rng.NextDouble();
                if (webs < 20 && dice < .30)
                {
                    // An inner corner: this face and another one on the same cell.
                    for (int t = 0; t < 6; t++)
                        if (t >> 1 != n.Face >> 1 && SpiderGrid.Solid(world, n.Cell - SpiderGrid.Dir[t]))
                        { Web(b, n, t, .55f + (float)rng.NextDouble() * .4f, rng); webs++; break; }
                }
                else if (eggs < 9 && n.Face != SpiderGrid.Ceiling && far[i] > 0 && far[i] < 6 && dice > .88) { Eggs(b, n, rng); eggs++; }
                else if (threads < 12 && n.Face == SpiderGrid.Ceiling && dice > .7) { Thread(b, world, n, rng); threads++; }
            }
            if (webs + eggs + threads == 0) return;
            var mesh = b.ToMesh("Spider nest", 92);
            // Big world numbers blur mesh corners: the mesh is built around the home point.
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = SpiderMesh.Material;
        }

        void OnDestroy()
        {
            var f = GetComponent<MeshFilter>();
            if (f != null) Destroy(f.sharedMesh);
        }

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
