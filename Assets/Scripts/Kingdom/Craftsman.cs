using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The last dwarf of the fallen kingdom (Oliver, 25 Dec 2026): a craftsman with a braided red beard, a green coat with gold and fur, and
    /// goggles on his cap. He stands behind his counter in the only workshop where there is still light, and sells runes for gold coins
    /// (right click; TradePanel.cs). Nothing hurts him and he never leaves. Every game draws its own copy: where he stands comes from the
    /// seed, and the host checks every trade.
    /// </summary>
    public sealed class Craftsman : MonoBehaviour
    {
        public const string CalledName = "Dorin, the last dwarf";
        internal BigSites.Plan Home;
        Transform head, armL, armR, body;
        float clock, look, greeted = -100f, home;
        static Mesh bodyMesh, headMesh, armMesh, hammerArm, legMesh, glassMesh;

        /// <summary>Where he stands in this kingdom, and which way he looks.</summary>
        internal static bool Spot(BigSites.Plan plan, out Vector3 feet, out Vector3 way)
        {
            feet = way = default;
            if (plan == null) return false;
            foreach (var m in plan.V.Markers)
                if (m.Kind == MarkerKind.Craftsman)
                {
                    feet = plan.At(m.Pos) + new Vector3(0.5f, 0f, 0.5f);
                    float a = m.Leash * Mathf.Deg2Rad;
                    way = plan.Way(Mathf.Sin(a), Mathf.Cos(a));
                    return true;
                }
            return false;
        }

        /// <summary>Is there a dwarf to trade with near this place? The host asks for every trade.</summary>
        public static bool Near(Vector3 at, float slack = 0f) =>
            Spot(VoxelWorld.Instance?.Sites?.Dungeons.Big.Known(BigKind.Kingdom, at), out var feet, out _) && (feet - at).magnitude <= KingdomSettings.TradeReach + slack;

        internal static Craftsman Create(BigSites.Plan plan)
        {
            if (!Spot(plan, out var feet, out var way)) return null;
            var c = new GameObject(CalledName).AddComponent<Craftsman>();
            c.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(way));
            c.Home = plan;
            c.home = c.look = c.transform.eulerAngles.y;
            c.Build();
            return c;
        }

        /// <summary>Distance along a ray to him, below 0 for none.</summary>
        public float RayHit(Vector3 from, Vector3 dir)
        {
            var box = new Bounds(transform.position + Vector3.up * 0.75f, new Vector3(0.9f, 1.5f, 0.9f));
            return box.IntersectRay(new Ray(from, dir), out float t) ? Mathf.Max(0f, t) : -1f;
        }

        void Update()
        {
            float dt = Time.deltaTime; clock += dt;
            Vector3? at = null; float near = 9f;
            var gm = GameManager.Instance;
            if (gm != null && gm.Player != null) Try(gm.Player.transform.position);
            foreach (var who in WorldPlayers.All()) Try(who.Feet);
            void Try(Vector3 p) { float d = (p - transform.position).magnitude; if (d < near) { near = d; at = p; } }
            if (at.HasValue)
            {
                var d = at.Value - transform.position;
                look = Mathf.MoveTowardsAngle(look, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 160f * dt);
                if (Time.time - greeted > 90f && near < 6f) { greeted = Time.time; Voice.Greet(transform.position + Vector3.up); }
                else if (Time.time - greeted > 60f) greeted = Time.time - 60f;
            }
            else look = Mathf.MoveTowardsAngle(look, home, 80f * dt);
            Pose(dt, at.HasValue);
        }

        internal void Pose(float dt, bool company)
        {
            float off = Mathf.DeltaAngle(home, look), turn = Mathf.Clamp(off, -70f, 70f);
            body.localRotation = Quaternion.Euler(0f, off - turn * 0.6f, 0f);
            head.localRotation = Quaternion.Euler(Mathf.Sin(clock * 0.9f) * 2f + (company ? -6f : 10f), turn * 0.6f, company ? Mathf.Sin(clock * 0.6f) * 3f : 0f);
            float breath = Mathf.Sin(clock * 1.7f);
            body.localPosition = new Vector3(0f, breath * 0.008f, 0f);
            // Alone he taps away at something small. With you there he rests the hammer on his shoulder.
            float beat = Mathf.Repeat(clock, 1.15f) / 1.15f, tap = company ? 0f : beat < 0.55f ? beat / 0.55f : 1f - (beat - 0.55f) / 0.08f;
            armR.localRotation = Quaternion.Euler(company ? -128f + breath * 2f : -48f - Mathf.Clamp01(tap) * 46f, 0f, company ? 10f : 0f);
            armL.localRotation = Quaternion.Euler(company ? -8f - breath * 2f : -50f, 0f, company ? -10f : 14f);
        }

        // ---- the picture ------------------------------------------------------------------------------------------------------

        static readonly Color Skin = new Color(0.80f, 0.58f, 0.44f), Nose = new Color(0.86f, 0.52f, 0.42f), Hair = new Color(0.66f, 0.27f, 0.10f), HairLight = new Color(0.80f, 0.38f, 0.15f),
            Coat = new Color(0.13f, 0.34f, 0.24f), CoatDark = new Color(0.09f, 0.24f, 0.18f), Trim = new Color(0.86f, 0.66f, 0.25f), Fur = new Color(0.72f, 0.62f, 0.48f), FurDark = new Color(0.52f, 0.42f, 0.31f),
            Tunic = new Color(0.44f, 0.30f, 0.17f), Leather = new Color(0.36f, 0.22f, 0.12f), LeatherDark = new Color(0.22f, 0.13f, 0.08f), Copper = new Color(0.76f, 0.44f, 0.24f), Iron = new Color(0.52f, 0.54f, 0.58f), Cap = new Color(0.20f, 0.35f, 0.50f), Boot = new Color(0.17f, 0.11f, 0.08f);

        void Build()
        {
            if (bodyMesh == null) Meshes();
            Transform Part(string n, Transform parent, Vector3 pos, Mesh mesh, Material m = null)
            {
                var t = new GameObject(n).transform; t.SetParent(parent, false); t.localPosition = pos;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m != null ? m : Goblin.SharedMaterial;
                return t;
            }
            foreach (float s in new[] { -0.14f, 0.14f }) Part("Leg", transform, new Vector3(s, 0.32f, 0f), legMesh);
            body = Part("Body", transform, Vector3.zero, bodyMesh);
            head = Part("Head", body, new Vector3(0f, 0.93f, 0.02f), headMesh);
            Part("Glasses", head, Vector3.zero, glassMesh, Spark.Glow(new Color(0.55f, 0.95f, 1f)));
            armL = Part("ArmL", body, new Vector3(-0.35f, 0.86f, 0f), armMesh);
            armR = Part("ArmR", body, new Vector3(0.35f, 0.86f, 0f), hammerArm);
            Pose(0f, true);
        }

        static void Meshes()
        {
            int[] sides = { -1, 1 };
            var m = new PixelMesh(301);
            m.Box(0f, 0.70f, 0f, 0.58f, 0.42f, 0.42f, Coat); m.Box(0f, 0.40f, 0f, 0.62f, 0.26f, 0.46f, Coat);                      // a barrel of a chest, a coat to the knees
            m.Box(0f, 0.27f, 0f, 0.66f, 0.05f, 0.50f, Trim); m.Box(0f, 0.32f, 0f, 0.65f, 0.05f, 0.49f, CoatDark);
            m.Box(0f, 0.66f, 0.20f, 0.24f, 0.46f, 0.07f, Tunic); m.Box(0f, 0.40f, 0.225f, 0.22f, 0.28f, 0.05f, Tunic);              // the tunic where the coat is open
            foreach (int s in sides)
            {
                m.Box(s * 0.135f, 0.62f, 0.222f, 0.035f, 0.62f, 0.04f, Trim);
                m.Box(s * 0.31f, 0.90f, 0f, 0.17f, 0.10f, 0.34f, Leather); m.Box(s * 0.33f, 0.955f, 0f, 0.12f, 0.03f, 0.26f, Copper);  // leather on the shoulders
                m.Box(s * 0.22f, 0.44f, 0.245f, 0.13f, 0.13f, 0.07f, Leather); m.Flat(s * 0.22f, 0.455f, 0.285f, 0.035f, 0.035f, 0.02f, Copper);  // pouches
            }
            m.Box(0f, 0.515f, 0f, 0.62f, 0.085f, 0.46f, LeatherDark); m.Box(0f, 0.515f, 0.24f, 0.13f, 0.11f, 0.04f, Trim); m.Flat(0f, 0.515f, 0.262f, 0.06f, 0.05f, 0.01f, LeatherDark);
            m.Box(-0.30f, 0.40f, 0.12f, 0.03f, 0.22f, 0.05f, Iron); m.Box(-0.30f, 0.49f, 0.12f, 0.05f, 0.07f, 0.09f, Copper);         // a wrench on the belt
            m.Box(0f, 0.945f, -0.02f, 0.56f, 0.10f, 0.44f, Fur, FurDark); m.Box(0f, 0.90f, -0.205f, 0.50f, 0.16f, 0.09f, Fur, FurDark);
            bodyMesh = m.ToMesh("Dwarf");

            m = new PixelMesh(303);                                                                                               // y = 0 is the neck
            m.Box(0f, 0.17f, 0f, 0.38f, 0.32f, 0.34f, Skin); m.Box(0f, 0.155f, 0.205f, 0.11f, 0.12f, 0.10f, Nose); m.Box(0f, 0.115f, 0.235f, 0.14f, 0.06f, 0.09f, Nose);
            foreach (int s in sides)
            {
                m.Flat(s * 0.09f, 0.205f, 0.172f, 0.075f, 0.05f, 0.012f, new Color(0.93f, 0.92f, 0.88f)); m.Flat(s * 0.082f, 0.205f, 0.18f, 0.035f, 0.045f, 0.012f, new Color(0.20f, 0.36f, 0.30f));
                m.Turn(s * 0.095f, 0.262f, 0.18f, 0f, 0f, -s * 9f); m.Box(0f, 0f, 0f, 0.14f, 0.05f, 0.06f, Hair); m.Frame = Matrix4x4.identity;
                m.Box(s * 0.205f, 0.16f, -0.01f, 0.05f, 0.11f, 0.08f, Skin);
                m.Box(s * 0.20f, 0.02f, 0.08f, 0.07f, 0.26f, 0.16f, Hair, HairLight);
                m.Turn(s * 0.10f, 0.075f, 0.23f, 0f, 0f, s * 16f); m.Box(0f, 0f, 0f, 0.17f, 0.06f, 0.07f, HairLight); m.Box(s * 0.10f, -0.03f, 0f, 0.05f, 0.08f, 0.06f, Hair); m.Frame = Matrix4x4.identity;
                // two plaits down the chest, each with a ring of gold
                for (int k = 0; k < 4; k++) m.Box(s * 0.115f, -0.14f - k * 0.075f, 0.235f - k * 0.004f, 0.10f - k * 0.008f, 0.07f, 0.09f, k % 2 == 0 ? Hair : HairLight);
                m.Box(s * 0.115f, -0.435f, 0.225f, 0.085f, 0.04f, 0.085f, Trim); m.Box(s * 0.115f, -0.485f, 0.225f, 0.06f, 0.07f, 0.06f, HairLight);
            }
            m.Box(0f, 0.00f, 0.15f, 0.36f, 0.16f, 0.17f, Hair, HairLight); m.Box(0f, -0.12f, 0.19f, 0.24f, 0.18f, 0.12f, Hair, HairLight);
            m.Box(0f, -0.26f, 0.205f, 0.10f, 0.16f, 0.09f, HairLight, Hair); m.Box(0f, -0.35f, 0.205f, 0.08f, 0.04f, 0.08f, Trim);
            m.Flat(0f, 0.052f, 0.238f, 0.10f, 0.02f, 0.01f, new Color(0.35f, 0.12f, 0.10f));
            m.Box(0f, 0.06f, -0.17f, 0.38f, 0.30f, 0.09f, Hair, HairLight); m.Box(0f, -0.15f, -0.20f, 0.12f, 0.22f, 0.09f, HairLight, Hair);
            m.Box(0f, 0.345f, -0.01f, 0.42f, 0.10f, 0.39f, Cap); m.Box(0f, 0.41f, -0.02f, 0.32f, 0.06f, 0.30f, Cap); m.Box(0f, 0.30f, -0.01f, 0.43f, 0.035f, 0.40f, Leather);
            m.Box(0f, 0.44f, -0.02f, 0.05f, 0.03f, 0.26f, Copper);
            foreach (int s in sides) { m.Box(s * 0.09f, 0.35f, 0.20f, 0.13f, 0.11f, 0.06f, Copper); m.Flat(s * 0.09f, 0.35f, 0.232f, 0.10f, 0.08f, 0.01f, LeatherDark); }  // goggles, pushed up
            headMesh = m.ToMesh("Dwarf head");
            m = new PixelMesh(305);
            foreach (int s in sides) m.Flat(s * 0.09f, 0.35f, 0.238f, 0.075f, 0.06f, 0.012f, Color.white * 0.8f);
            glassMesh = m.ToMesh("Glasses");

            PixelMesh Arm(int seed)
            {
                var a = new PixelMesh(seed);
                a.Box(0f, -0.11f, 0f, 0.19f, 0.28f, 0.21f, Coat); a.Box(0f, -0.255f, 0f, 0.21f, 0.07f, 0.23f, Fur, FurDark);
                a.Box(0f, -0.36f, 0f, 0.17f, 0.16f, 0.18f, Leather); a.Box(0f, -0.315f, 0f, 0.185f, 0.025f, 0.195f, Copper); a.Box(0f, -0.47f, 0.01f, 0.16f, 0.10f, 0.17f, LeatherDark);
                return a;
            }
            armMesh = Arm(307).ToMesh("Dwarf arm");
            var right = Arm(309);
            right.Box(0f, -0.48f, 0.15f, 0.045f, 0.045f, 0.52f, Tunic); right.Box(0f, -0.48f, 0.40f, 0.12f, 0.24f, 0.12f, Iron); right.Box(0f, -0.48f, 0.40f, 0.135f, 0.08f, 0.135f, Trim);
            hammerArm = right.ToMesh("Dwarf arm with hammer");
            m = new PixelMesh(311);
            m.Box(0f, -0.10f, 0f, 0.20f, 0.22f, 0.24f, Tunic); m.Box(0f, -0.24f, 0.04f, 0.23f, 0.16f, 0.34f, Boot); m.Box(0f, -0.15f, 0f, 0.235f, 0.04f, 0.27f, Copper);
            legMesh = m.ToMesh("Dwarf leg");
        }

        // ---- his label ----------------------------------------------------------------------------------------------------------

        static GUIStyle label;
        void OnGUI()
        {
            var gm = GameManager.Instance; var cam = Camera.main;
            if (gm == null || cam == null || !gm.InGame || gm.InventoryOpen || gm.Paused || gm.Dead || Event.current.type != EventType.Repaint) return;
            var from = cam.transform.position;
            if ((from - transform.position).magnitude > KingdomSettings.TradeReach + 1.5f || RayHit(from, cam.transform.forward) < 0f) return;
            var at = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.75f);
            if (at.z <= 0f) return;
            float s = Screen.height / 720f;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
            label.fontSize = Mathf.RoundToInt(15 * s);
            var r = new Rect(at.x - 150 * s, Screen.height - at.y - 24 * s, 300 * s, 46 * s);
            Glass.Box(new Rect(r.x + 40 * s, r.y, r.width - 80 * s, r.height), new Color(0f, 0.04f, 0.08f, 0.55f), 8 * s);
            GUI.Label(r, CalledName + "\n<color=#ffd24a>Right click to trade</color>", label);
        }

        /// <summary>He grunts, made in code.</summary>
        static class Voice
        {
            static AudioClip hm;
            public static void Greet(Vector3 at)
            {
                if (SoundManager.Instance == null) return;
                if (hm == null)
                {
                    const int rate = 22050; var d = new float[(int)(rate * 0.75f)]; var rng = new System.Random(5); float ph = 0f, a1 = 0f, a2 = 0f;
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = i / (float)rate, one = Mathf.Clamp01(1f - Mathf.Abs(t - 0.13f) / 0.12f), two = Mathf.Clamp01(1f - Mathf.Abs(t - 0.48f) / 0.22f);
                        ph = Mathf.Repeat(ph + (t < 0.28f ? 118f : Mathf.Lerp(132f, 96f, (t - 0.28f) / 0.45f)) / rate, 1f);
                        float buzz = (1f - 2f * ph) * 0.8f + ((float)rng.NextDouble() - 0.5f) * 0.3f, w = 2f * Mathf.PI * (t < 0.28f ? 330f : 480f) / rate;
                        float y = buzz * 0.06f + 2f * 0.97f * Mathf.Cos(w) * a1 - 0.97f * 0.97f * a2; a2 = a1; a1 = y;
                        d[i] = Mathf.Clamp(y * 1.1f * (Mathf.Sqrt(one) * 0.8f + Mathf.Sqrt(two)), -1f, 1f);
                    }
                    hm = AudioClip.Create("Dwarf hm", d.Length, 1, rate, false); hm.SetData(d, 0);
                }
                SoundManager.Instance.PlayClipAt(hm, at, 0.7f, Random.Range(0.95f, 1.05f), SoundGroup.Creatures);
            }
        }
    }

    /// <summary>What lives in the dwarf kingdom: the craftsman (every game shows him) and lone hunting spiders (the host runs them, one to a
    /// dark corner, no nest). A spider that was killed stays away for a long time (KingdomSettings.SpiderBack).</summary>
    public sealed class KingdomLife : MonoBehaviour
    {
        public static KingdomLife Instance { get; private set; }
        public Craftsman Dwarf { get; private set; }
        readonly Dictionary<Vector3Int, SpiderNest> spiders = new Dictionary<Vector3Int, SpiderNest>();
        readonly Dictionary<Vector3Int, float> back = new Dictionary<Vector3Int, float>();
        readonly List<Vector3Int> done = new List<Vector3Int>();
        WorldInfo active; float next, look;
        public int SpiderCount => spiders.Count;

        void Awake() => Instance = this;

        void Clear()
        {
            foreach (var n in spiders.Values) Gone(n);
            spiders.Clear(); back.Clear();
            if (Dwarf != null) Destroy(Dwarf.gameObject);
            Dwarf = null;
        }

        static void Gone(SpiderNest n) { while (n.Members.Count > 0) { var a = n.Members[0]; n.Remove(a); if (a != null) { a.gameObject.SetActive(false); Destroy(a.gameObject); } } }

        void Update()
        {
            var gm = GameManager.Instance;
            var now = gm != null && gm.InGame ? gm.CurrentWorld : null;
            if (now != active) { Clear(); active = now; }
            if (now == null || gm.World?.Sites == null || Time.deltaTime <= 0f) return;
            var world = gm.World; var big = world.Sites.Dungeons.Big;
            if (Time.time >= look)
            {
                look = Time.time + 0.5f;
                var plan = big.Known(BigKind.Kingdom, gm.Player.transform.position);
                if (Dwarf != null && Dwarf.Home != plan) { Destroy(Dwarf.gameObject); Dwarf = null; }
                if (Dwarf == null && Craftsman.Spot(plan, out var feet, out _) && world.IsStreamed((int)feet.x / Chunk.S, (int)feet.z / Chunk.S)) Dwarf = Craftsman.Create(plan);
            }
            if (!Net.IsAuthority) return;
            if (Time.time >= next)
            {
                next = Time.time + 0.16f;
                var players = WorldPlayers.All();
                done.Clear();
                foreach (var kv in spiders)
                {
                    var n = kv.Value;
                    if (n.Members.Count == 0) { back[kv.Key] = Time.time + KingdomSettings.SpiderBack; done.Add(kv.Key); continue; }
                    var p = n.Members[0].transform.position;
                    if (WorldPlayers.Nearest(players, p) > KingdomSettings.SpiderFar + 26f || !world.IsStreamed((int)p.x / Chunk.S, (int)p.z / Chunk.S)) { Gone(n); done.Add(kv.Key); continue; }
                    n.Think(world, players, Time.time);
                }
                foreach (var k in done) spiders.Remove(k);
                foreach (var who in players)
                {
                    var plan = big.Known(BigKind.Kingdom, who.Feet);
                    if (plan == null) continue;
                    foreach (var m in plan.V.Markers)
                    {
                        if (m.Kind != MarkerKind.Spider) continue;
                        var cell = plan.At(m.Pos); var mid = cell + Vector3.one * 0.5f;
                        float d = WorldPlayers.Nearest(players, mid);
                        if (spiders.ContainsKey(cell) || d > KingdomSettings.SpiderFar || d < KingdomSettings.SpiderNear || back.TryGetValue(cell, out float t) && Time.time < t) continue;
                        if (!world.IsStreamed(cell.x / Chunk.S, cell.z / Chunk.S) || !SpiderGrid.Stands(world, cell, SpiderGrid.Floor)) continue;
                        bool seen = false;
                        foreach (var p in players) seen |= !p.Ignored && Goblin.Sees(world, mid, p.Eye);
                        if (seen) continue;
                        spiders[cell] = SpiderNest.Lonely(world, new SurfaceNode(cell, SpiderGrid.Floor));
                    }
                }
            }
            foreach (var n in spiders.Values) for (int i = n.Members.Count - 1; i >= 0; i--) n.Members[i].Tick(world, Time.deltaTime);
        }
    }
}
