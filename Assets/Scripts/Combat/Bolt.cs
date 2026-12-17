using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A crossbow bolt from a goblin crossbowman: flies fast with a little drop, so you can see it and
    /// step aside. Hits the player for 1.5 hearts, or sticks in a block for a few seconds.
    /// </summary>
    public sealed class Bolt : MonoBehaviour
    {
        const int Damage = 3;
        Vector3 velocity;
        float life = 5f;
        bool stuck;

        static Mesh mesh;
        static Material material;

        public static void Fire(Vector3 from, Vector3 velocity)
        {
            if (mesh == null)
            {
                var b = new BoxMesh();
                b.Add(new Vector3(-0.025f, -0.025f, -0.3f), new Vector3(0.025f, 0.025f, 0.22f), new Color(0.5f, 0.34f, 0.18f));
                b.Add(new Vector3(-0.04f, -0.04f, 0.22f), new Vector3(0.04f, 0.04f, 0.3f), new Color(0.62f, 0.63f, 0.66f));
                b.Add(new Vector3(-0.06f, -0.005f, -0.3f), new Vector3(0.06f, 0.005f, -0.2f), new Color(0.85f, 0.85f, 0.8f));
                mesh = b.ToMesh("Bolt");
                material = BoxMesh.WhiteMaterial();
            }
            var go = new GameObject("Bolt");
            go.transform.position = from;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var bolt = go.AddComponent<Bolt>();
            bolt.velocity = velocity;
            go.transform.rotation = Quaternion.LookRotation(velocity);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || !gm.InGame) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (stuck) return;

            velocity.y -= 4f * dt;
            Vector3 p = transform.position, step = velocity * dt;
            int n = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.25f));
            var player = gm.Player;
            for (int i = 1; i <= n; i++)
            {
                Vector3 q = p + step * (i / (float)n);
                if (BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z))))
                {
                    transform.position = q;
                    stuck = true;
                    life = Mathf.Min(life, 3f);
                    return;
                }
                Vector3 pp = player.transform.position;
                if (q.x > pp.x - 0.35f && q.x < pp.x + 0.35f && q.z > pp.z - 0.35f && q.z < pp.z + 0.35f && q.y > pp.y && q.y < pp.y + 1.85f)
                {
                    player.Health.Hit(Damage, q - velocity.normalized, 3f);
                    Destroy(gameObject);
                    return;
                }
            }
            transform.position = p + step;
            transform.rotation = Quaternion.LookRotation(velocity);
        }
    }

    /// <summary>The bomber's explosion: a quick orange ball that swells and fades, and a few sparks. Breaks no blocks.</summary>
    public sealed class Blast : MonoBehaviour
    {
        float t;
        static Mesh mesh;
        static Material material;

        public static void Show(Vector3 at)
        {
            if (mesh == null)
            {
                var b = new BoxMesh();
                b.Add(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Color(1f, 0.62f, 0.2f), false);
                mesh = b.ToMesh("Blast");
                material = BoxMesh.WhiteMaterial();
            }
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("Blast");
                go.transform.position = at + Random.insideUnitSphere * 0.8f;
                go.transform.rotation = Random.rotation;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<Blast>().t = -i * 0.03f;
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 3.6f, k) * (1f - k * 0.6f);
            transform.Rotate(Vector3.one * 90f * Time.deltaTime);
            if (t >= 0.45f) Destroy(gameObject);
        }
    }
}
