using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Now and then an asteroid shows up as a tiny dot far away in the sky, then gets bigger and bigger
    /// as it flies towards you, passes close overhead and disappears. It never hits anything: it is just
    /// a show. It is one blocky rock (same style as the rest of the game) that tumbles while it flies.
    /// Created by DayNightCycle, or call AsteroidField.Create(parent, minDelay, maxDelay, seed).
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        public float minDelay = 90f;   // seconds between asteroids
        public float maxDelay = 240f;
        public float flightSeconds = 45f;
        public int seed = 7;

        System.Random rng;
        float timer;
        Material mat;

        Transform rock;
        Vector3 from, to, spin;
        float t;

        public static AsteroidField Create(Transform parent, float minDelay, float maxDelay, int seed)
        {
            var go = new GameObject("Asteroids");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<AsteroidField>();
            f.minDelay = minDelay; f.maxDelay = maxDelay; f.seed = seed;
            return f;
        }

        void Start()
        {
            rng = new System.Random(seed * 31 + 5);
            mat = BlockMesh.MakeSkyMaterial(new Color(0.55f, 0.52f, 0.50f));
            timer = NextDelay();
        }

        float NextDelay() { return Mathf.Lerp(minDelay, maxDelay, (float)rng.NextDouble()); }
        float R() { return (float)rng.NextDouble(); }

        /// <summary>Starts one asteroid right now (handy for testing: right-click the component, Spawn Now).</summary>
        [ContextMenu("Spawn Now")]
        public void SpawnNow()
        {
            if (rng == null) Start();
            if (rock != null) Destroy(rock.gameObject);

            float radius = 6f + R() * 6f;
            var cells = MakeBlob(radius);
            var set = new HashSet<Vector3Int>(cells);
            var mesh = BlockMesh.Build(cells, set, 1f, new Vector3(-radius, -radius, -radius));
            // The sky shader is unlit, so bake the block-style face shading into vertex colours.
            var normals = mesh.normals;
            var colors = new Color[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                var n = normals[i];
                float s = n.y > 0.5f ? 1f : n.y < -0.5f ? 0.5f : Mathf.Abs(n.x) > Mathf.Abs(n.z) ? 0.8f : 0.65f;
                colors[i] = new Color(s, s, s, 1f);
            }
            mesh.colors = colors;

            var go = new GameObject("Asteroid");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rock = go.transform;

            // Starts far away, low-ish in the sky; ends up passing beside and above the camera, then keeps going.
            float az = R() * 360f;
            Vector3 dir = Quaternion.Euler(-(20f + R() * 25f), az, 0f) * Vector3.forward;
            from = dir * 420f;
            Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * (35f + R() * 30f) * (R() < 0.5f ? -1f : 1f);
            to = side + Vector3.up * (45f + R() * 30f) - dir * 150f; // passes the camera and carries on behind it
            spin = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 20f;
            t = 0f;
            rock.localPosition = from;
        }

        // A noisy sphere of cells so every rock is different.
        List<Vector3Int> MakeBlob(float radius)
        {
            int n = Mathf.CeilToInt(radius);
            float sx = 0.7f + R() * 0.5f, sy = 0.7f + R() * 0.5f, sz = 0.7f + R() * 0.5f;
            uint ns = (uint)rng.Next();
            var list = new List<Vector3Int>();
            for (int x = 0; x < 2 * n; x++)
                for (int y = 0; y < 2 * n; y++)
                    for (int z = 0; z < 2 * n; z++)
                    {
                        float dx = (x + 0.5f - n) / (radius * sx), dy = (y + 0.5f - n) / (radius * sy), dz = (z + 0.5f - n) / (radius * sz);
                        float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                        float bump = Noise.Gradient(x * 0.35f + 100f, y * 0.35f + z * 0.27f, ns) * 0.35f;
                        if (d + bump < 1f) list.Add(new Vector3Int(x, y, z));
                    }
            if (list.Count == 0) list.Add(new Vector3Int(n, n, n));
            return list;
        }

        void Update()
        {
            if (rng == null) return;

            if (rock == null)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f) SpawnNow();
                return;
            }

            t += Time.deltaTime / flightSeconds;
            // Ease-in: slow and tiny at first, then it rushes closer.
            float e = t * t;
            rock.localPosition = Vector3.LerpUnclamped(from, to, e);
            rock.Rotate(spin * Time.deltaTime, Space.Self);

            if (t >= 1f)
            {
                Destroy(rock.gameObject);
                rock = null;
                timer = NextDelay();
            }
        }
    }
}
