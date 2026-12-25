using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What you see of the zip lines: the steel cables, the trolley with your gloved hands on it while you ride, and before you put
    /// down the second anchor a green (there is room) or red (there is not) line showing where the cable would go.
    /// </summary>
    public sealed class ZipView : MonoBehaviour
    {
        const float Piece = 2.5f;   // a cable is drawn in lengths this long, each lit for its own depth
        const float Mine = 0.6f;    // your own trolley, this close to your eyes, is drawn smaller

        GameManager gm;
        readonly List<Mesh> cables = new List<Mesh>();
        readonly List<GameObject> drawn = new List<GameObject>();
        int version = -1;
        float relight, nextCheck;

        GameObject trolley, ghost;
        readonly Transform[] sleeves = new Transform[2];
        static readonly Mesh[] sleeve = new Mesh[4];
        Mesh ghostMesh;
        Vector3Int ghostFrom, ghostTo;
        string ghostSays;
        bool ghostShown, ghostFits;

        void Awake() => gm = GetComponent<GameManager>();

        void OnDestroy()
        {
            foreach (var m in cables) Destroy(m);
            if (ghostMesh != null) Destroy(ghostMesh);
        }

        void LateUpdate()
        {
            var world = VoxelWorld.Instance;
            if (gm == null || !gm.InGame || world == null || gm.Player == null)
            {
                if (drawn.Count > 0) Sweep();
                version = -1;
                if (trolley != null) trolley.SetActive(false);
                foreach (var s in sleeves) if (s != null) s.gameObject.SetActive(false);
                if (ghost != null) ghost.SetActive(false);
                ghostShown = false;
                return;
            }
            if (version != ZipLines.Version || Time.time >= relight) Cables(world);
            Ride();
            Ghost(world);
        }

        // ---- cables ----

        void Sweep()
        {
            foreach (var g in drawn) Destroy(g);
            foreach (var m in cables) Destroy(m);
            drawn.Clear(); cables.Clear();
        }

        void Cables(VoxelWorld world)
        {
            Sweep();
            version = ZipLines.Version;
            relight = Time.time + 2.5f;
            foreach (var l in ZipLines.All)
            {
                Vector3 a = ZipLines.Point(l.A), b = ZipLines.Point(l.B);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / Piece));
                var m = new HomeMesh();
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n), q = Vector3.Lerp(a, b, (i + 1) / (float)n);
                    Light(m, Under((p + q) * 0.5f));
                    m.Rod(HomeArt.Swatch(2), (p - a) * 16f, (q - a) * 16f, 0.9f, i > 0 && i < n - 1 ? 3 << 4 : 0);
                }
                var mesh = m.ToMesh("Zip cable");
                cables.Add(mesh);
                var go = Model("Zip cable", mesh, transform);
                go.transform.position = a;
                drawn.Add(go);
            }
        }

        /// <summary>How far under the ground a point is, in four steps (as for moving furniture, Home/HomeLive.cs).</summary>
        public static int Under(Vector3 p)
        {
            var world = VoxelWorld.Instance;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            var c = world == null ? null : world.GetChunk(x / Chunk.S, z / Chunk.S);
            return c == null ? 0 : Mathf.Clamp(Mathf.CeilToInt((c.GroundAt(x - c.X * Chunk.S, z - c.Z * Chunk.S) - p.y) / 2f), 0, 3);
        }

        static void Light(HomeMesh m, int level)
        {
            m.Light = Color.Lerp(Color.white, new Color(0.22f, 0.22f, 0.27f), level / 3f);
            m.Sky = 1f - level / 3f;
        }

        static GameObject Model(string name, Mesh mesh, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = HomeArt.ItemMaterial;
            return go;
        }

        // ---- the trolley ----

        static readonly Mesh[] trolleys = new Mesh[8];

        /// <summary>
        /// Two wheels on the cable and a bar to hang from, its middle on the cable, the cable along +z. With arms: a friend's, reaching
        /// up to it.
        /// </summary>
        public static Mesh TrolleyMesh(bool arms, int level)
        {
            var mesh = trolleys[(arms ? 4 : 0) + level];
            if (mesh == null)
            {
                var m = new HomeMesh();
                Light(m, level);
                int steel = HomeArt.Sheet(HomeTile.SteelPlating), dark = HomeArt.Swatch(0), grey = HomeArt.Swatch(1), red = HomeArt.Swatch(6);
                foreach (float z in new[] { -2.2f, 2.2f })
                {
                    m.Bar(grey, -0.7f, 0.4f, z - 1.4f, 0.7f, 3.2f, z + 1.4f);       // a wheel
                    m.Bar(grey, -0.7f, 1.1f, z - 1.9f, 0.7f, 2.5f, z + 1.9f);
                }
                foreach (float x in new[] { -1.5f, 0.8f }) m.Bar(steel, x, -0.8f, -4.4f, x + 0.7f, 2.4f, 4.4f);   // the cheeks
                m.Bar(red, -1.6f, 0.4f, -1f, 1.6f, 1.6f, 1f);
                m.Bar(steel, -0.5f, -3.4f, -0.5f, 0.5f, -0.6f, 0.5f);                // the hanger
                m.Bar(steel, -5f, -4f, -0.6f, 5f, -3f, 0.6f);                        // the handle bar
                foreach (float x in new[] { -5.2f, 3.2f })
                {
                    m.Bar(dark, x, -4.3f, -0.9f, x + 2f, -2.7f, 0.9f);              // grips, and the gloves round them
                    m.Bar(HomeArt.Swatch(16), x + 0.2f, -4.6f, -1.2f, x + 1.8f, -2.4f, 1.2f);
                }
                if (arms)
                    foreach (float x in new[] { -4.2f, 4.2f })
                        m.Rod(HomeArt.Swatch(17), new Vector3(x, -4.4f, 0), new Vector3(x * 1.15f, -10.5f, 0), 1.9f);
                trolleys[(arms ? 4 : 0) + level] = mesh = m.ToMesh("Zip trolley");
            }
            return mesh;
        }

        public static GameObject Trolley(bool arms) => Model("Zip trolley", TrolleyMesh(arms, 0), null);

        static Mesh Sleeve(int level)
        {
            if (sleeve[level] != null) return sleeve[level];
            var m = new HomeMesh();
            Light(m, level);
            m.Rod(HomeArt.Swatch(17), Vector3.zero, new Vector3(0, 0, 16), 1.15f);   // a sleeve one block long, stretched to fit
            return sleeve[level] = m.ToMesh("Zip sleeve");
        }

        void Ride()
        {
            bool on = ZipRide.Riding && !gm.Paused;
            if (on && trolley == null)
            {
                trolley = Trolley(false);
                trolley.transform.SetParent(transform, false);
                trolley.transform.localScale = Vector3.one * Mine;
                for (int i = 0; i < 2; i++) sleeves[i] = Model("Zip sleeve", Sleeve(0), transform).transform;
            }
            if (trolley != null) trolley.SetActive(ZipRide.Riding);
            foreach (var s in sleeves) if (s != null) s.gameObject.SetActive(ZipRide.Riding);
            if (!ZipRide.Riding || trolley == null) return;
            var way = ZipRide.Along;
            trolley.transform.SetPositionAndRotation(ZipRide.Cable + way * 0.85f, Quaternion.LookRotation(way));
            var cam = gm.Player.CameraPivot;
            int level = Under(cam.position);
            trolley.GetComponent<MeshFilter>().sharedMesh = TrolleyMesh(false, level);
            foreach (var s in sleeves) s.GetComponent<MeshFilter>().sharedMesh = Sleeve(level);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var hand = trolley.transform.TransformPoint(new Vector3(side * 0.26f, -0.24f, 0f));
                var shoulder = cam.position + cam.right * (side * 0.34f) - Vector3.up * 0.48f + cam.forward * 0.12f;
                var d = hand - shoulder;
                sleeves[i].SetPositionAndRotation(shoulder, Quaternion.LookRotation(d));
                sleeves[i].localScale = new Vector3(1f, 1f, d.magnitude);
            }
        }

        // ---- the cable you are about to string ----

        void Ghost(VoxelWorld world)
        {
            var player = gm.Player;
            bool want = !gm.InventoryOpen && !gm.Paused && !gm.Dead && !ZipRide.Riding && ZipLines.IsAnchorItem(gm.Inventory.SelectedId) && ZipLines.Pending != null;
            Vector3Int to = default;
            if (want)
            {
                var from = ZipLines.Pending.Value;
                if (BlockInteraction.Raycast(world, player.CameraPivot.position, player.CameraPivot.forward, BlockInteraction.Reach, out var cell, out var before))
                    to = ZipLines.IsAnchor(cell) || BlockInfo.IsPebble(world.GetBlock(cell.x, cell.y, cell.z)) ? cell : before;
                else want = false;
                want &= to != from;
                if (want && (to != ghostTo || from != ghostFrom || Time.time >= nextCheck))
                {
                    ghostFrom = from; ghostTo = to;
                    nextCheck = Time.time + 0.4f;
                    var no = ZipLines.Check(world, from, to);
                    ghostFits = no == null;
                    ghostSays = no ?? "Cable: " + Mathf.RoundToInt(Vector3.Distance(from, to)) + " blocks. Right click to string it";
                    var m = new HomeMesh { Glow = true, Tint = ghostFits ? new Color(0.45f, 1f, 0.45f) : new Color(1f, 0.35f, 0.3f) };
                    Vector3 a = ZipLines.Point(from), b = ZipLines.Point(to);
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b)));
                    for (int i = 0; i < n; i++)   // dashes
                        m.Rod(HomeArt.Swatch(3), (Vector3.Lerp(a, b, i / (float)n) - a) * 16f, (Vector3.Lerp(a, b, (i + 0.6f) / n) - a) * 16f, 0.8f);
                    if (ghostMesh != null) Destroy(ghostMesh);
                    ghostMesh = m.ToMesh("Zip ghost");
                    if (ghost == null) ghost = Model("Zip ghost", ghostMesh, transform);
                    else ghost.GetComponent<MeshFilter>().sharedMesh = ghostMesh;
                    ghost.transform.position = a;
                }
            }
            ghostShown = want;
            if (ghost != null) ghost.SetActive(want);
        }

        void OnGUI()
        {
            if (!ghostShown || gm.InventoryOpen || gm.Paused) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold };
            var r = new Rect(0f, Screen.height * 0.5f + 26f, Screen.width, 24f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), ghostSays, style);
            style.normal.textColor = ghostFits ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.6f, 0.55f);
            GUI.Label(r, ghostSays, style);
        }
    }
}
