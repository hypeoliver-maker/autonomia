using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>The rocket models: one over every standing rocket near you, one round every friend in flight, and the one you fly yourself.</summary>
    public sealed class RocketView : MonoBehaviour
    {
        static Mesh body, flame;
        static Material material, fire;
        readonly Dictionary<Vector3Int, GameObject> standing = new Dictionary<Vector3Int, GameObject>();
        readonly List<Vector3Int> gone = new List<Vector3Int>();
        float look;

        /// <summary>The model, its foot at the origin. The flame is a child called "Flame", switched off.</summary>
        public static GameObject Build(string name)
        {
            if (body == null) Make();
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = body;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var f = new GameObject("Flame");
            f.transform.SetParent(go.transform, false);
            f.AddComponent<MeshFilter>().sharedMesh = flame;
            f.AddComponent<MeshRenderer>().sharedMaterial = fire;
            f.SetActive(false);
            return go;
        }

        // White hull, dark bands, a red nose and fins, a round-ish window: all boxes, like everything here.
        static void Make()
        {
            material = BoxMesh.WhiteMaterial();
            fire = new Material(Resources.Load<Shader>("Glow")) { color = new Color(1f, 0.62f, 0.18f) };
            Color white = new Color(0.86f, 0.87f, 0.90f), grey = new Color(0.62f, 0.64f, 0.69f), dark = new Color(0.17f, 0.18f, 0.22f),
                  red = new Color(0.78f, 0.17f, 0.13f), deep = new Color(0.55f, 0.10f, 0.09f), glass = new Color(0.36f, 0.72f, 0.95f), brass = new Color(0.80f, 0.62f, 0.28f);
            var b = new BoxMesh();
            void Ring(float r, float y0, float y1, Color c)
            {
                // An eight-sided look out of two crossed boxes.
                float s = r * 0.72f;
                b.Add(new Vector3(-r, y0, -s), new Vector3(r, y1, s), c);
                b.Add(new Vector3(-s, y0, -r), new Vector3(s, y1, r), c);
            }
            // Engine and nozzle.
            Ring(0.34f, 0.12f, 0.36f, dark); Ring(0.46f, 0.36f, 0.56f, grey); Ring(0.40f, 0.05f, 0.14f, brass);
            // Hull, widest in the middle.
            Ring(0.62f, 0.56f, 1.10f, white); Ring(0.70f, 1.10f, 3.30f, white); Ring(0.715f, 1.10f, 1.24f, dark); Ring(0.715f, 2.96f, 3.10f, red);
            Ring(0.64f, 3.30f, 3.90f, white); Ring(0.655f, 3.42f, 3.50f, dark);
            // Nose.
            Ring(0.54f, 3.90f, 4.35f, red); Ring(0.40f, 4.35f, 4.75f, red); Ring(0.25f, 4.75f, 5.10f, red); Ring(0.11f, 5.10f, 5.40f, deep); Ring(0.03f, 5.40f, 5.85f, grey);
            // Door side (towards -z): hatch, window, handle.
            b.Add(new Vector3(-0.30f, 1.30f, -0.74f), new Vector3(0.30f, 2.45f, -0.69f), grey);
            b.Add(new Vector3(-0.25f, 1.35f, -0.755f), new Vector3(0.25f, 2.40f, -0.74f), white);
            b.Add(new Vector3(0.12f, 1.78f, -0.79f), new Vector3(0.18f, 1.98f, -0.755f), dark);
            foreach (int side in new[] { -1, 1 })
            {
                float z0 = side < 0 ? -0.75f : 0.69f, z1 = side < 0 ? -0.69f : 0.75f;
                b.Add(new Vector3(-0.24f, 2.52f, z0), new Vector3(0.24f, 2.94f, z1), brass);
                b.Add(new Vector3(-0.18f, 2.57f, side < 0 ? z0 - 0.015f : z0), new Vector3(0.18f, 2.89f, side < 0 ? z1 : z1 + 0.015f), glass, false);
            }
            // Three stepped fins, standing on the ground.
            for (int k = 0; k < 4; k++)
            {
                if (k == 3) { b.Add(new Vector3(-0.22f, 0.62f, -0.98f), new Vector3(0.22f, 0.70f, -0.60f), grey); b.Add(new Vector3(-0.18f, 0f, -1.02f), new Vector3(-0.12f, 0.70f, -0.94f), dark); b.Add(new Vector3(0.12f, 0f, -1.02f), new Vector3(0.18f, 0.70f, -0.94f), dark); b.Add(new Vector3(-0.18f, 0.28f, -1.0f), new Vector3(0.18f, 0.34f, -0.95f), grey); break; }   // under the door: a step on two legs
                Vector3 d = k == 0 ? Vector3.right : k == 1 ? Vector3.left : k == 2 ? Vector3.forward : Vector3.back, w = new Vector3(d.z, 0, d.x) * 0.07f;
                w = new Vector3(Mathf.Abs(w.x), 0, Mathf.Abs(w.z));
                void Fin(float a, float c, float y0, float y1, Color col)
                {
                    Vector3 p = d * a, q = d * c;
                    b.Add(Vector3.Min(p, q) - w + Vector3.up * y0, Vector3.Max(p, q) + w + Vector3.up * y1, col);
                }
                Fin(0.60f, 0.86f, 0.70f, 1.95f, red); Fin(0.86f, 1.10f, 0.35f, 1.50f, red); Fin(1.10f, 1.28f, 0.0f, 0.98f, deep);
            }
            body = b.ToMesh("Rocket");
            var f = new BoxMesh();
            f.Add(new Vector3(-0.30f, -0.9f, -0.30f), new Vector3(0.30f, 0.1f, 0.30f), Color.white, false);
            f.Add(new Vector3(-0.19f, -1.7f, -0.19f), new Vector3(0.19f, -0.9f, 0.19f), Color.white, false);
            f.Add(new Vector3(-0.09f, -2.4f, -0.09f), new Vector3(0.09f, -1.7f, 0.09f), Color.white, false);
            flame = f.ToMesh("Rocket flame");
        }

        /// <summary>The flame flickers with the thrust (0 = off).</summary>
        public static void Burn(GameObject rocket, float thrust)
        {
            var f = rocket.transform.Find("Flame");
            if (f == null) return;
            if (f.gameObject.activeSelf != thrust > 0.01f) f.gameObject.SetActive(thrust > 0.01f);
            f.localScale = new Vector3(0.9f + 0.2f * Random.value, thrust * (0.8f + 0.5f * Random.value), 0.9f + 0.2f * Random.value);
        }

        void LateUpdate()
        {
            var world = VoxelWorld.Instance;
            var gm = GameManager.Instance;
            if (world == null || gm == null || !gm.InGame) { Clear(); return; }
            if ((look -= Time.unscaledDeltaTime) <= 0f)
            {
                look = 0.25f;
                foreach (var c in world.Rockets)
                    if (!standing.ContainsKey(c) && world.TryGetBlock(c.x, c.y, c.z, out var b) && b == BlockType.Rocket)
                    {
                        var go = Build("Rocket");
                        go.transform.position = new Vector3(c.x + 0.5f, c.y, c.z + 0.5f);
                        standing[c] = go;
                    }
            }
            foreach (var kv in standing)
            {
                var c = kv.Key;
                if (!world.TryGetBlock(c.x, c.y, c.z, out var b) || b != BlockType.Rocket) { gone.Add(c); continue; }
                // Its rider is still on the way down to it: the flying model is the only one to be seen.
                bool show = !(RocketRide.Flying && Over(gm.Player.transform.position, c));
                foreach (var a in RemoteAvatar.All) if (a.Ride == 2 && Over(a.transform.position, c)) show = false;
                if (kv.Value.activeSelf != show) kv.Value.SetActive(show);
            }
            foreach (var c in gone) { Destroy(standing[c]); standing.Remove(c); }
            gone.Clear();
        }

        static bool Over(Vector3 p, Vector3Int c) => Mathf.Abs(p.x - c.x - 0.5f) < 1.5f && Mathf.Abs(p.z - c.z - 0.5f) < 1.5f;

        void Clear()
        {
            if (standing.Count == 0) return;
            foreach (var g in standing.Values) Destroy(g);
            standing.Clear();
        }
    }
}
