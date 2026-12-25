using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Everything about the furniture that moves or makes a noise: the singing fish, the goblin trophy that watches you, the duck,
    /// clocks that run on time, weathervanes, bees, sparks and chimney smoke. It only looks at the pieces near you, and it reacts to
    /// Home.Changed, so in multiplayer everybody sees and hears the same without extra messages. It also runs Sleep.
    /// </summary>
    public sealed class HomeLive : MonoBehaviour
    {
        const float Near = 34f;

        sealed class Entry
        {
            public Vector3Int At;
            public HomeDef Def;
            public ushort State;
            public Transform Root;
            public readonly List<Transform> Parts = new List<Transform>();
            public int Light = -1;
            public float Act = -100f, Next, Turn;
        }
        readonly Dictionary<Vector3Int, Entry> shown = new Dictionary<Vector3Int, Entry>();
        readonly List<Vector3Int> away = new List<Vector3Int>();
        readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        float nextLook;

        struct Puff { public Transform T; public Vector3 V; public float Born, Life, Size; }
        readonly List<Puff> puffs = new List<Puff>();
        readonly Stack<Transform> spare = new Stack<Transform>(), spareSparks = new Stack<Transform>();
        Mesh smoke, spark;

        void OnEnable() => Home.Changed += OnChanged;
        void OnDisable() => Home.Changed -= OnChanged;
        void OnDestroy() { foreach (var m in meshes.Values) Destroy(m); if (smoke != null) Destroy(smoke); if (spark != null) Destroy(spark); }

        static Vector3 Middle(Vector3Int p) => p + Vector3.one * 0.5f;

        // ---- somebody used a piece -----------------------------------------------------------------------------------------

        void OnChanged(Vector3Int p, ushort before, ushort after)
        {
            nextLook = 0f;
            var d = HomeBlocks.Def(after);
            if (before == 0 || after == 0 || d == null || d != HomeBlocks.Def(before)) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null || (gm.Player.transform.position - p).sqrMagnitude > 32f * 32f) return;
            var at = Middle(p);
            bool half = (HomeBlocks.FlagOf(after) & 1) != 0;
            shown.TryGetValue(p, out var e);
            if (e != null) { e.Act = Time.time; e.State = after; }
            switch (d.Shape)
            {
                case HomeShape.Fish: HomeSounds.Play(HomeSounds.Song(), at, 0.75f, 1f); break;
                case HomeShape.Duck: HomeSounds.Play(HomeSounds.Squeak(), at, 0.6f, Random.Range(0.9f, 1.15f)); break;
                case HomeShape.GoblinHead: Sfx.GoblinMutter(at); Sfx.GoblinGrowl(at); break;
                case HomeShape.BearRug: Sfx.GoblinGrowl(at); break;
                case HomeShape.Door: if (!half) Sfx.Place(BlockType.Planks, at); break;
                case HomeShape.Curtain: case HomeShape.Pot: case HomeShape.Planter: Sfx.Place(BlockType.Leaves, at); break;
                case HomeShape.Hearth: if (half) HomeSounds.Play(HomeSounds.Crackle(), at, 0.8f); break;
                case HomeShape.Chandelier: case HomeShape.Candles: Sfx.Place(BlockType.Lantern, at); break;
                case HomeShape.GoblinStatue: Sfx.GoblinMutter(at); break;
                case HomeShape.Cube: case HomeShape.Stairs: case HomeShape.Wall: case HomeShape.Pillar: case HomeShape.Arch: Sfx.Place(BlockType.SoftStone, at); break;
                default: Sfx.Place(BlockType.Planks, at); break;
            }
        }

        // ---- each frame ----------------------------------------------------------------------------------------------------

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (!gm.InGame || gm.Player == null || VoxelWorld.Instance == null) { if (shown.Count > 0) { foreach (var e in shown.Values) Hide(e); shown.Clear(); } return; }
            Sleep.Tick(gm);
            var me = gm.Player.transform.position;
            if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; Look(me); }
            foreach (var e in shown.Values) Animate(e, me);
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var f = puffs[i];
                float u = (Time.time - f.Born) / f.Life;
                if (u >= 1f || f.T == null) { if (f.T != null) { f.T.gameObject.SetActive(false); (f.Size < 0.1f ? spareSparks : spare).Push(f.T); } puffs.RemoveAt(i); continue; }
                f.T.position += (f.V + Wind.Direction * (f.Size < 0.1f ? 0f : 0.35f * u)) * Time.deltaTime;
                f.T.localScale = Vector3.one * f.Size * (f.Size < 0.1f ? 1f - u : (0.6f + 1.2f * u) * Mathf.Clamp01((1f - u) * 4f));
            }
        }

        void Look(Vector3 me)
        {
            away.Clear();
            foreach (var kv in shown)
                if (Home.Get(kv.Key) == 0 || Home.DefAt(kv.Key) != kv.Value.Def || (Middle(kv.Key) - me).sqrMagnitude > (Near + 4f) * (Near + 4f)) away.Add(kv.Key);
            foreach (var p in away) { Hide(shown[p]); shown.Remove(p); }
            foreach (var p in Home.Live)
            {
                if ((Middle(p) - me).sqrMagnitude > Near * Near) continue;
                ushort s = Home.Get(p);
                if (!shown.TryGetValue(p, out var e))
                {
                    e = new Entry { At = p, Def = HomeBlocks.Def(s), Next = Time.time + Random.value * 2f };
                    shown[p] = e;
                    var go = new GameObject("Home " + e.Def.Name);
                    go.transform.SetParent(transform, false);
                    e.Root = go.transform;
                }
                e.State = s;
                e.Root.SetPositionAndRotation(new Vector3(p.x + 0.5f, p.y, p.z + 0.5f), Quaternion.Euler(0f, HomeBlocks.RotOf(s) * 90f, 0f));
                int light = LightLevel(p);
                if (light != e.Light) { e.Light = light; Dress(e); }
            }
        }

        static int LightLevel(Vector3Int p)
        {
            var c = VoxelWorld.Instance.GetChunk(p.x / Chunk.S, p.z / Chunk.S);
            if (c == null) return 0;
            return Mathf.Clamp(Mathf.CeilToInt((c.GroundAt(p.x - c.X * Chunk.S, p.z - c.Z * Chunk.S) - p.y) / 2f), 0, 3);
        }

        void Dress(Entry e)
        {
            for (int part = 1; HomeShapes.Pivot(e.Def, part) is Vector3 pivot; part++)
            {
                int key = (e.Def.Id * 8 + part) * 4 + e.Light;
                if (!meshes.TryGetValue(key, out var mesh))
                {
                    float under = e.Light / 3f;
                    var m = new HomeMesh { Light = Color.Lerp(Color.white, new Color(0.22f, 0.22f, 0.27f), under), Sky = 1f - under };
                    HomeShapes.DrawPart(m, e.Def, part);
                    for (int i = 0; i < m.V.Count; i++) m.V[i] -= pivot / 16f;
                    meshes[key] = mesh = m.ToMesh("Home part");
                }
                if (e.Parts.Count < part)
                {
                    var go = new GameObject("Part " + part);
                    go.transform.SetParent(e.Root, false);
                    go.transform.localPosition = pivot / 16f - new Vector3(0.5f, 0f, 0.5f);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterial = HomeArt.ItemMaterial;
                    e.Parts.Add(go.transform);
                }
                e.Parts[part - 1].GetComponent<MeshFilter>().sharedMesh = mesh;
            }
        }

        static void Hide(Entry e) { if (e.Root != null) Destroy(e.Root.gameObject); }

        void Animate(Entry e, Vector3 me)
        {
            float since = Time.time - e.Act, t = Time.time;
            var p = e.Parts;
            switch (e.Def.Shape)
            {
                case HomeShape.Fish:
                {
                    bool singing = since < HomeSounds.SongSeconds;
                    float beat = Mathf.Sin(since * Mathf.PI * 2f / 0.8f);
                    // it turns its head out to the room, beats its tail on the board and holds the last note
                    e.Turn = Mathf.MoveTowards(e.Turn, singing ? 1f : 0f, Time.deltaTime * 5f);
                    p[0].localRotation = Quaternion.Euler(0f, e.Turn * (32f + 14f * beat), e.Turn * 4f * beat);
                    p[1].localRotation = Quaternion.Euler(0f, -e.Turn * (18f + 22f * Mathf.Sin(since * Mathf.PI * 5f)), 0f);
                    break;
                }
                case HomeShape.GoblinHead:
                {
                    bool talking = since < 1.8f;
                    float want = 0f;
                    var to = me + Vector3.up * 1.4f - Middle(e.At);
                    if (to.sqrMagnitude < 64f)
                    {
                        var local = Quaternion.Inverse(e.Root.rotation) * to;   // you stand at -z
                        want = Mathf.Clamp(Mathf.Atan2(-local.x, -local.z) * Mathf.Rad2Deg, -34f, 34f);
                    }
                    e.Turn = Mathf.MoveTowards(e.Turn, want, Time.deltaTime * (talking ? 160f : 9f));   // slowly: you are not quite sure it moved
                    var head = Quaternion.Euler(0f, e.Turn, talking ? 7f * Mathf.Sin(t * 14f) : 0f);
                    p[0].localRotation = head;
                    p[1].localRotation = head * Quaternion.Euler(talking ? -14f + 14f * Mathf.Sin(t * 22f) : 0f, 0f, 0f);
                    if (t > e.Next) { e.Next = t + Random.Range(50f, 140f); if (Random.value < 0.4f && to.sqrMagnitude < 64f && t > 5f) { e.Act = t; Sfx.GoblinMutter(Middle(e.At)); } }
                    break;
                }
                case HomeShape.Duck:
                {
                    float k = since < 0.45f ? Mathf.Sin(since / 0.45f * Mathf.PI * 2f) * (1f - since / 0.45f) : 0f;
                    p[0].localScale = new Vector3(1f + 0.22f * k, 1f - 0.38f * k, 1f + 0.22f * k);
                    break;
                }
                case HomeShape.Clock:
                {
                    float hours = Sleep.TimeOfDay * 24f;
                    p[0].localRotation = Quaternion.Euler(0f, 0f, -hours * 30f);
                    p[1].localRotation = Quaternion.Euler(0f, 0f, -(hours % 1f) * 360f);
                    p[2].localRotation = Quaternion.Euler(0f, 0f, 11f * Mathf.Sin(t * Mathf.PI));
                    break;
                }
                case HomeShape.Weathervane:
                {
                    var into = -Wind.Direction; into.y = 0f;
                    if (into.sqrMagnitude > 0.001f)
                    {
                        float aim = Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg + 9f * Mathf.Sin(t * 0.7f + e.At.x) + 5f * Mathf.Sin(t * 1.9f);
                        e.Turn = Mathf.MoveTowardsAngle(e.Turn, aim, Time.deltaTime * 50f);
                        p[0].rotation = Quaternion.Euler(0f, e.Turn, 0f);
                    }
                    break;
                }
                case HomeShape.Skep:
                {
                    bool out_ = !Sleep.Night;
                    for (int i = 0; i < p.Count; i++)
                    {
                        if (p[i].gameObject.activeSelf != out_) p[i].gameObject.SetActive(out_);
                        float s = t * (0.9f + i * 0.35f) + i * 2f;
                        p[i].localRotation = Quaternion.Euler(0f, -s * 57f * (i == 1 ? -1f : 1f), 0f);
                        p[i].localPosition = new Vector3(0.25f * Mathf.Sin(s * 0.7f), 0.56f + 0.16f * Mathf.Sin(s * 2.3f), 0.25f * Mathf.Cos(s * 0.9f));
                    }
                    break;
                }
                case HomeShape.Hearth:
                    if ((HomeBlocks.FlagOf(e.State) & 1) == 0) break;
                    if (e.Turn < t) { e.Turn = t + HomeSounds.CrackleSeconds * 0.93f; if ((Middle(e.At) - me).sqrMagnitude < 144f) HomeSounds.Play(HomeSounds.Crackle(), Middle(e.At), 0.45f, Random.Range(0.92f, 1.08f)); }
                    if (t > e.Next)
                    {
                        e.Next = t + Random.Range(0.12f, 0.5f);
                        Emit(true, e.Root.TransformPoint(new Vector3(Random.Range(-0.22f, 0.22f), 0.25f, Random.Range(-0.15f, 0.1f))), new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.4f, 0.8f), 0f), 0.6f, 0.035f);
                    }
                    break;
                case HomeShape.Chimney:
                    if (t < e.Next) break;
                    e.Next = t + 2f;
                    if (Home.DefAt(e.At + Vector3Int.up) != null || e.Def.Kind != 1 && !Smoking(e.At)) break;   // a factory chimney always smokes
                    e.Next = t + Random.Range(0.35f, 0.6f);
                    Emit(false, new Vector3(e.At.x + 0.5f, e.At.y + 1.05f, e.At.z + 0.5f), new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0.6f, 0.9f), Random.Range(-0.08f, 0.08f)), Random.Range(3f, 4.6f), Random.Range(0.24f, 0.36f));
                    break;
            }
        }

        /// <summary>A lit hearth under this chimney: straight down, through more chimney and whatever stands between.</summary>
        static bool Smoking(Vector3Int p)
        {
            for (int y = p.y - 1; y >= 0 && y > p.y - 24; y--)
            {
                ushort s = Home.Get(p.x, y, p.z);
                if (s != 0 && HomeBlocks.Def(s)?.Shape == HomeShape.Hearth) return (HomeBlocks.FlagOf(s) & 1) != 0;
            }
            return false;
        }

        void Emit(bool hot, Vector3 at, Vector3 speed, float life, float size)
        {
            if (puffs.Count > 90) return;
            var pool = hot ? spareSparks : spare;
            Transform tr = null;
            while (pool.Count > 0 && tr == null) tr = pool.Pop();
            if (tr == null)
            {
                if (smoke == null) { smoke = PuffMesh(new Color(0.62f, 0.62f, 0.64f), false); spark = PuffMesh(new Color(1f, 0.62f, 0.18f), true); }
                var go = new GameObject(hot ? "Spark" : "Smoke");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = hot ? spark : smoke;
                go.AddComponent<MeshRenderer>().sharedMaterial = HomeArt.ItemMaterial;
                tr = go.transform;
            }
            tr.gameObject.SetActive(true);
            tr.position = at; tr.localScale = Vector3.zero; tr.rotation = hot ? Quaternion.identity : Quaternion.Euler(0f, Random.value * 90f, 0f);
            puffs.Add(new Puff { T = tr, V = speed, Born = Time.time, Life = life, Size = size });
        }

        static Mesh PuffMesh(Color c, bool glow)
        {
            var m = new HomeMesh { Tint = c, Glow = glow };
            m.Dab(3, 0, 0, 0, 16, 16, 16);
            for (int i = 0; i < m.V.Count; i++) m.V[i] -= Vector3.one * 0.5f;
            return m.ToMesh("Puff");
        }

        // ---- the dark while you sleep --------------------------------------------------------------------------------------

        GUIStyle words;
        void OnGUI()
        {
            if (!Sleep.Lying || Event.current.type != EventType.Repaint) return;
            float dark = Mathf.Clamp01((Time.time - Sleep.Since) / 3f);
            GUI.depth = -50;
            GUI.color = new Color(0.01f, 0.01f, 0.04f, dark * 0.96f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            words ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            words.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
            words.normal.textColor = new Color(1f, 0.94f, 0.82f, 0.9f);
            string s = Sleep.Everyone > 1 && Sleep.Asleep < Sleep.Everyone ? $"{Sleep.Asleep} of {Sleep.Everyone} players asleep. Waiting for the others" : "Sleeping";
            GUI.Label(new Rect(0, Screen.height * 0.44f, Screen.width, 50f), s, words);
            words.fontSize = Mathf.RoundToInt(Screen.height * 0.018f);
            GUI.Label(new Rect(0, Screen.height * 0.50f, Screen.width, 40f), "Walk to get up", words);
        }
    }
}
