using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What lives in the jungles (host): the glowbacks, each at its own spot, and packs of rotjaws. They are there while somebody is near.
    /// A glowback that was killed comes back after a while, and as long as the game runs each one keeps the size it had grown to.
    /// </summary>
    public sealed class JungleLife : MonoBehaviour
    {
        sealed class Spot { public Vector3 At; public float Back = -1f, Grown; public DeepMob Now; }
        sealed class Pack { public Vector3 At; public int Size; public float Back = -1f; public readonly List<Rotjaw> Now = new List<Rotjaw>(); }
        sealed class Life { public Jungles.Plan Plan; public readonly List<Spot> Glow = new List<Spot>(); public readonly List<Pack> Packs = new List<Pack>(); }

        const float Near = 62f, Far = 100f, Unseen = 15f;
        readonly Dictionary<Jungles.Plan, Life> lives = new Dictionary<Jungles.Plan, Life>();
        WorldInfo active;
        float next, chirp;

        internal static JungleLife Instance { get; private set; }
        void Awake() => Instance = this;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.World.Generator == null)
            {
                if (active != null) { Clear(); active = null; }   // left the world
                return;
            }
            if (Time.time > chirp && gm.Player != null)
            {
                // Insects somewhere in the leaves: every game for itself.
                chirp = Time.time + Random.Range(1.2f, 4.5f);
                var me = gm.Player.transform.position; var home = gm.World.Generator.Jungles.Nearest((int)me.x, (int)me.z);
                if (home != null && home.Q((int)me.x, (int)me.z) < 1.1f && me.y > home.Y - 6 && me.y < home.Y + home.High + 6) DeepSound.Chirp(me + Random.onUnitSphere * Random.Range(7f, 16f));
            }
            var current = Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current) { Clear(); active = current; }
            if (current == null || Time.deltaTime <= 0f || Time.time < next) return;
            next = Time.time + .7f;
            var players = WorldPlayers.All();
            foreach (var who in players)
            {
                if (who.Feet.y > WorldGenerator.HardStoneTop + 40) continue;
                var plan = gm.World.Generator.Jungles.Nearest(Mathf.FloorToInt(who.Feet.x), Mathf.FloorToInt(who.Feet.z));
                if (plan == null || Flat(who.Feet, plan) > plan.R + Near) continue;
                if (!lives.TryGetValue(plan, out var life)) lives[plan] = life = Settle(plan, gm.World.Generator.Seed);
            }
            foreach (var life in lives.Values) Tend(gm.World, players, life);
        }

        void Clear()
        {
            foreach (var m in DeepMob.All.ToArray()) if (m != null && !m.Remote && !(m is Stalker)) Destroy(m.gameObject);
            lives.Clear();
        }

        static float Flat(Vector3 at, Jungles.Plan p) => new Vector2(at.x - p.X, at.z - p.Z).magnitude;

        static Life Settle(Jungles.Plan plan, int seed)
        {
            var life = new Life { Plan = plan };
            var rng = new System.Random((int)(Noise.Mix((uint)(seed ^ plan.X * 31 ^ plan.Z * 1709)) & 0x7FFFFFFF));
            Vector3? Place(float from, float to)
            {
                for (int t = 0; t < 60; t++)
                {
                    float a = (float)rng.NextDouble() * 6.2832f, r = plan.R * Mathf.Lerp(from, to, (float)rng.NextDouble());
                    var at = plan.Stand(plan.X + Mathf.RoundToInt(Mathf.Cos(a) * r), plan.Z + Mathf.RoundToInt(Mathf.Sin(a) * r));
                    if (at == null) continue;
                    var feet = new Vector3(at.Value.x + .5f, at.Value.y + .01f, at.Value.z + .5f);
                    bool close = false;
                    foreach (var g in life.Glow) close |= (g.At - feet).magnitude < (from > .3f ? 14f : 9f);
                    foreach (var g in life.Packs) close |= (g.At - feet).magnitude < 16f;
                    if (!close) return feet;
                }
                return null;
            }
            for (int i = 0; i < DeepSettings.GlowbacksPerJungle; i++)
                if (Place(i == 0 ? .25f : .3f, i == 0 ? .35f : .9f) is Vector3 at) life.Glow.Add(new Spot { At = at, Grown = i == 0 ? .8f : .1f + .7f * (float)rng.NextDouble() });
            for (int i = 0; i < DeepSettings.RotjawPacks; i++)
                if (Place(.4f, .9f) is Vector3 at) life.Packs.Add(new Pack { At = at, Size = 2 + rng.Next(2) });
            return life;
        }

        static bool May(VoxelWorld world, List<WorldPlayer> players, Vector3 at, out Vector3 feet)
        {
            feet = at;
            float near = WorldPlayers.Nearest(players, at);
            if (near > Near || near < Unseen || !world.IsLoaded(Mathf.FloorToInt(at.x) / Chunk.S, Mathf.FloorToInt(at.z) / Chunk.S)) return false;
            if (!GoblinPath.Ground(world, at + Vector3.up, 4, out var cell)) return false;   // built over
            feet = GoblinPath.Feet(cell);
            return true;
        }

        static void Tend(VoxelWorld world, List<WorldPlayer> players, Life life)
        {
            foreach (var g in life.Glow)
            {
                if (g.Now is Glowback here && here != null)
                {
                    g.Grown = here.Grown;
                    if (WorldPlayers.Nearest(players, here.transform.position) > Far) Destroy(here.gameObject);
                    continue;
                }
                if (Time.time < g.Back || !May(world, players, g.At, out var feet)) continue;
                var made = Glowback.Spawn(feet, g.Grown);
                made.Died = () => { g.Back = Time.time + DeepSettings.JungleAgainSeconds; g.Grown = 0f; };
                g.Now = made;
            }
            foreach (var p in life.Packs)
            {
                p.Now.RemoveAll(r => r == null || r.Health <= 0);
                if (p.Now.Count > 0)
                {
                    foreach (var r in p.Now) if (WorldPlayers.Nearest(players, r.transform.position) > Far) Destroy(r.gameObject);
                    continue;
                }
                if (Time.time < p.Back || !May(world, players, p.At, out var feet)) continue;
                var pack = new List<Rotjaw>();
                for (int i = 0; i < p.Size; i++)
                {
                    var off = Quaternion.Euler(0f, i * 125f, 0f) * Vector3.forward * (i == 0 ? 0f : 1.8f);
                    if (!GoblinPath.Ground(world, feet + off + Vector3.up, 3, out var cell)) continue;
                    var r = Rotjaw.Spawn(GoblinPath.Feet(cell));
                    r.Pack = pack; pack.Add(r); p.Now.Add(r);
                    r.Died = () => { foreach (var o in pack) if (o != null && o != r && o.Health > 0) return; p.Back = Time.time + DeepSettings.JungleAgainSeconds; };
                }
            }
        }
    }
}
