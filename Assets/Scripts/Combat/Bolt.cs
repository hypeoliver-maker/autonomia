using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A crossbow bolt from a goblin crossbowman: flies fast with a little drop, so you can see it and
    /// step aside. Hits the player for 1.5 hearts, or sticks in a block for a few seconds.
    ///
    /// Multiplayer: the host runs the real bolt (flight, collision, damage). Joined games get each bolt near them 20 times
    /// a second, unreliably (NetServer.SendBolts), and draw it between updates (Remote copies). When the host's bolt ends,
    /// its last spot and time are sent a few more times; the copy flies to that spot and vanishes there, so a hit is seen
    /// as a hit and a miss as a miss.
    /// </summary>
    public sealed class Bolt : MonoBehaviour
    {
        const int Damage = 3;
        Vector3 velocity;
        float life = 5f;
        bool stuck;

        static Mesh mesh;
        static Material material;

        /// <summary>Host (and single player): every bolt in flight or stuck.</summary>
        public static readonly List<Bolt> All = new List<Bolt>();
        /// <summary>Host: bolts that ended in the last moments, where and when (sent to friends a few more times).</summary>
        public static readonly List<(int id, Vector3 pos, double t)> Ended = new List<(int, Vector3, double)>();
        static int nextId = 1;

        public int NetId { get; private set; }
        public Vector3 Velocity => velocity;
        public bool Remote { get; private set; }
        Interp path;
        double endAt = -1;

        static Bolt Make(Vector3 from, Vector3 velocity)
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
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity.sqrMagnitude > 0f ? velocity : Vector3.forward));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var bolt = go.AddComponent<Bolt>();
            bolt.velocity = velocity;
            return bolt;
        }

        /// <summary>Shoots a real bolt (single player or host): it hurts whoever it hits.</summary>
        public static Bolt Fire(Vector3 from, Vector3 velocity)
        {
            var b = Make(from, velocity);
            b.NetId = nextId++;
            All.Add(b);
            return b;
        }

        /// <summary>A joined game: the copy of host bolt number id.</summary>
        public static Bolt SpawnRemote(int id, Vector3 at, Vector3 velocity)
        {
            var b = Make(at, velocity);
            b.Remote = true;
            b.NetId = id;
            b.path = new Interp();
            return b;
        }

        /// <summary>A joined game: where the host's bolt is at host time t.</summary>
        public void ApplyRemote(double t, Vector3 pos, Vector3 vel)
        {
            if (endAt >= 0) return;
            path.Add(t, pos);
            if (vel.sqrMagnitude > 0.01f) velocity = vel;
        }

        /// <summary>A joined game: the host's bolt ended at this spot at host time t (hit someone, or ran out of time).</summary>
        public void EndRemote(double t, Vector3 pos)
        {
            if (endAt >= 0) return;
            path.Add(t, pos);
            endAt = t;
        }

        /// <summary>A joined game: the host stopped mentioning it (an end that got lost): it ends at its last known spot.</summary>
        public void LostRemote() { if (endAt < 0) endAt = path.NewestTime; }

        void OnDestroy()
        {
            All.Remove(this);
            if (!Remote && NetId > 0 && NetServer.Instance != null) Ended.Add((NetId, transform.position, NetServer.Now));
        }

        void UpdateRemote()
        {
            double at = NetClient.RenderTime;
            path.Sample(at, out var p, out _);
            var move = p - transform.position;
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(move.sqrMagnitude > 1e-6f ? move : velocity));
            if (endAt >= 0 && at >= endAt) Destroy(gameObject);
            if (endAt < 0 && at - path.NewestTime > 0.6) endAt = path.NewestTime;   // the host went quiet about it (lost messages): it ends where it was last seen
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || !gm.InGame) { Destroy(gameObject); return; }
            if (Remote) { UpdateRemote(); return; }
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (stuck) return;

            velocity.y -= 4f * dt;
            Vector3 p = transform.position, step = velocity * dt;
            int n = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.25f));
            for (int i = 1; i <= n; i++)
            {
                Vector3 q = p + step * (i / (float)n);
                if (BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z))))
                {
                    transform.position = q;
                    stuck = true;
                    velocity = velocity.normalized * 0.001f;   // still points the way it flew
                    life = Mathf.Min(life, 3f);
                    return;
                }
                if (HitsPlayer(q)) { transform.position = q; Destroy(gameObject); return; }
            }
            transform.position = p + step;
            transform.rotation = Quaternion.LookRotation(velocity);
        }

        /// <summary>Did it reach a player (the host's own or a joined friend)? Then it hurts them.</summary>
        bool HitsPlayer(Vector3 q)
        {
            foreach (var who in WorldPlayers.All())
                if (Inside(q, who.Feet)) { WorldPlayers.Hit(who, Damage, q - velocity.normalized, 3f); return true; }
            return false;
        }

        static bool Inside(Vector3 q, Vector3 feet) =>
            q.x > feet.x - 0.35f && q.x < feet.x + 0.35f && q.z > feet.z - 0.35f && q.z < feet.z + 0.35f && q.y > feet.y && q.y < feet.y + 1.85f;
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
