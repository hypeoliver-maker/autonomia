using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What the creatures of the deep dark have in common: the glowback, the Stalker and the rotjaw. Walking in the block grid (as the
    /// blindhorn does), finding a way, being hit, and the copies joined games show. The host runs them.
    /// </summary>
    public abstract class DeepMob : MonoBehaviour
    {
        public static readonly List<DeepMob> All = new List<DeepMob>();

        // Their numbers in the creature messages (Net/NetServer.cs SendMobs), far above the animals'.
        public const byte NetGlowback = 204, NetStalker = 205, NetRotjaw = 206;
        public static bool IsKind(byte kind) => kind >= NetGlowback && kind <= NetRotjaw;

        public int NetId;
        public int Health { get; protected set; }
        public System.Action Died;
        public Vector3 Home;
        public bool Remote => path != null;
        /// <summary>Does no harm: a power punch leaves it alone.</summary>
        public virtual bool Gentle => false;
        public abstract byte Kind { get; }
        /// <summary>One byte of what it is doing and one of its own, sent to joined games.</summary>
        public virtual byte State => 0;
        public virtual byte Extra => 0;

        protected abstract float HalfWidth { get; }
        protected abstract float Tall { get; }

        protected Interp path;
        protected Vector3 velocity, last;
        protected bool grounded;
        protected float lift, flash, stride, clock, pace;
        const float Eps = 0.001f;

        protected static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>Tests and pictures: nobody moves.</summary>
        internal static bool Still;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static DeepMob SpawnRemote(byte kind, int id, Vector3 at, float yaw, byte extra)
        {
            DeepMob m = kind == NetGlowback ? Glowback.Spawn(at, extra / 250f) : kind == NetStalker ? (DeepMob)Stalker.Spawn(at) : Rotjaw.Spawn(at);
            m.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            m.path = new Interp();
            m.NetId = id;
            return m;
        }

        public void ApplyRemote(double time, Vector3 at, float yaw, byte state, byte health, byte extra)
        {
            path.Add(time, at, yaw);
            Health = health;
            Hear(state, extra);
        }

        /// <summary>A joined game: what the host says it is doing.</summary>
        protected virtual void Hear(byte state, byte extra) { }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            var world = VoxelWorld.Instance;
            if (dt <= 0f || world == null) return;
            if (Remote)
            {
                if (path.Empty) return;
                path.Sample(NetClient.RenderTime, out var at, out float yaw);
                transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            }
            else
            {
                if (!world.IsLoaded(Mathf.FloorToInt(transform.position.x) / Chunk.S, Mathf.FloorToInt(transform.position.z) / Chunk.S)) return;
                if (!Still) Think(world, dt);
                if (this == null || Health <= 0) return;
            }
            clock += dt;
            var moved = transform.position - last; last = transform.position; moved.y = 0f;
            if (moved.magnitude < 2f) stride += moved.magnitude;
            pace = Mathf.Lerp(pace, moved.magnitude < 2f ? moved.magnitude / dt : 0f, 1f - Mathf.Exp(-12f * dt));
            flash = Mathf.MoveTowards(flash, 0f, dt * 5f);
            lift = Mathf.MoveTowards(lift, 0f, dt * 6f);
            Pose(dt);
        }

        protected abstract void Think(VoxelWorld world, float dt);
        protected abstract void Pose(float dt);

        // ---- walking ------------------------------------------------------------------------------------------------------------

        /// <summary>One step in this direction at this speed, with gravity.</summary>
        protected void Walk(VoxelWorld world, Vector3 way, float speed, float turn, float dt, float hold = 30f)
        {
            way.y = 0f;
            if (way.sqrMagnitude > .0001f)
            {
                way.Normalize();
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), turn * dt);
            }
            else { way = Vector3.zero; speed = 0f; }
            velocity.x = Mathf.MoveTowards(velocity.x, way.x * speed, hold * dt);
            velocity.z = Mathf.MoveTowards(velocity.z, way.z * speed, hold * dt);
            velocity.y = Mathf.Max(velocity.y - 24f * dt, -30f);
            Move(world, velocity * dt);
        }

        readonly List<Vector3Int> route = new List<Vector3Int>();
        int routeAt;
        float nextRoute;
        Vector3 routeFor;
        /// <summary>The last search found no way all the way there.</summary>
        protected bool Stuck { get; private set; }

        /// <summary>The way to go now to get there: straight on, or along a route round what is in between (GoblinPath).</summary>
        protected Vector3 WayTo(VoxelWorld world, Vector3 to)
        {
            Vector3 me = transform.position, flat = to - me; flat.y = 0f;
            if (flat.magnitude < 20f && GoblinPath.Straight(world, me, to)) { route.Clear(); Stuck = false; return flat; }
            if ((route.Count == 0 || routeAt >= route.Count || (routeFor - to).sqrMagnitude > 4f) && Time.time >= nextRoute && GoblinPath.MaySearch())
            {
                nextRoute = Time.time + .6f;
                routeFor = to; routeAt = 0;
                Stuck = !GoblinPath.Find(world, me, to, 1500, route);
            }
            while (routeAt < route.Count)
            {
                var next = GoblinPath.Feet(route[routeAt]) - me; next.y = 0f;
                if (next.magnitude > .45f) return next;
                routeAt++;
            }
            return route.Count > 0 ? Vector3.zero : flat;
        }

        protected void Move(VoxelWorld world, Vector3 delta)
        {
            bool floor = grounded; grounded = false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z)) / .4f));
            var sub = delta / steps;
            for (int i = 0; i < steps; i++) { Side(world, 0, sub.x, floor); Side(world, 2, sub.z, floor); Fall(world, sub.y); }
        }

        void Side(VoxelWorld world, int axis, float d, bool floor)
        {
            if (d == 0f) return;
            var p = transform.position; p[axis] += d;
            if (Collides(world, p))
            {
                if (!floor) return;
                var up = p; up.y = Mathf.Floor((p.y + 2f * Eps) * 2f) / 2f + HalfBlocks.Height + Eps;   // up a half block or a whole one, not more
                if (Collides(world, up)) { up.y += HalfBlocks.Height; if (Collides(world, up) || up.y - p.y > 1.05f) return; }
                lift -= up.y - p.y;
                p = up;
            }
            transform.position = p;
        }

        void Fall(VoxelWorld world, float d)
        {
            var p = transform.position; p.y += d;
            if (Collides(world, p))
            {
                if (d > 0f) { velocity.y = 0f; return; }
                p.y = Mathf.Floor(p.y * 2f) / 2f + HalfBlocks.Height + Eps;
                if (Collides(world, p)) p.y = Mathf.Floor(p.y) + 1f + Eps;
                if (Collides(world, p)) return;
                grounded = true; velocity.y = 0f;
            }
            transform.position = p;
        }

        protected bool Collides(VoxelWorld world, Vector3 p)
        {
            int y1 = Mathf.FloorToInt(p.y + Tall), z1 = Mathf.FloorToInt(p.z + HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            for (int y = Mathf.FloorToInt(p.y); y <= y1; y++)
                for (int z = Mathf.FloorToInt(p.z - HalfWidth); z <= z1; z++)
                    for (int x = Mathf.FloorToInt(p.x - HalfWidth); x <= x1; x++)
                        if (HalfBlocks.Blocks(world.GetBlock(x, y, z), y, p.y)) return true;
            return false;
        }

        /// <summary>At peace it does not walk into walls, off ledges or into liquids.</summary>
        protected bool Blocked(VoxelWorld world, Vector3 to)
        {
            var at = transform.position + to * (HalfWidth + .7f);
            if (Collides(world, at) && Collides(world, at + Vector3.up * 1.02f)) return true;
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y = Mathf.FloorToInt(at.y + .1f);
            for (int k = 1; k >= -2; k--)
            {
                var b = world.GetBlock(x, y + k, z);
                if (BlockInfo.IsLiquid(b) || b == BlockType.Fire) return true;
                if (BlockInfo.IsSolid(b)) return false;
            }
            return true;
        }

        // ---- being hit ----------------------------------------------------------------------------------------------------------

        /// <summary>How far along this ray it is, or -1.</summary>
        public virtual float RayHit(Vector3 origin, Vector3 dir)
        {
            float w = HalfWidth + .12f;
            var p = transform.position;
            return Combat.RayBox(origin, dir, new Vector3(p.x - w, p.y, p.z - w), new Vector3(p.x + w, p.y + Tall + .15f, p.z + w));
        }

        /// <summary>A power punch throws it back.</summary>
        public virtual void Shove(Vector3 push) { if (!Remote) velocity += push; }

        /// <summary>A blow of so many half-hearts from somebody who stands there.</summary>
        public virtual void Hurt(int amount, Vector3 from)
        {
            if (Health <= 0 || Remote) return;
            Health -= amount;
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (Health > 0) { Ouch(); return; }
            Gone();
            Drop(transform.position + Vector3.up * .6f);
            Died?.Invoke();
            Destroy(gameObject);
        }

        protected abstract void Drop(Vector3 at);
        /// <summary>It was hit, it died: every game shows that for itself.</summary>
        public abstract void Ouch();
        public abstract void Gone();

        // ---- building one ---------------------------------------------------------------------------------------------------------

        static Material skin, shine;
        protected static Material Skin => skin != null ? skin : skin = BoxMesh.WhiteMaterial();
        /// <summary>For the parts that shine by themselves, whatever the light.</summary>
        protected static Material Shine => shine != null ? shine : shine = new Material(Resources.Load<Shader>("Glow"));

        protected static Transform Part(Transform parent, Mesh mesh, Vector3 at, Material look = null)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look != null ? look : Skin;
            return go.transform;
        }

        protected static Color C(int rgb) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }

    /// <summary>Where the deep dark is: below the top of the hard stone. Asked by the Stalker, the lights and the player's own eyes.</summary>
    public static class DeepPlace
    {
        /// <summary>How many blocks below the top of the hard stone (negative: above it, or on the moon).</summary>
        public static float Below(VoxelWorld world, Vector3 at)
        {
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z);
            if (world == null || (uint)x >= WorldSettings.SizeBlocks || (uint)z >= WorldSettings.SizeBlocks || Moon.Contains(at)) return -999f;
            int cx = x / Chunk.S, cz = z / Chunk.S;
            if (!world.IsLoaded(cx, cz)) return -999f;
            return world.GetChunk(cx, cz).HardTop[x % Chunk.S + z % Chunk.S * Chunk.S] - at.y;
        }

        /// <summary>How bright it is here from the glowbacks, 0 (none) to about 1.</summary>
        public static float Glow(Vector3 at)
        {
            float most = 0f;
            foreach (var m in DeepMob.All)
                if (m is Glowback g) most = Mathf.Max(most, 1f - (g.transform.position - at).magnitude / Mathf.Max(1f, g.Radius));
            return most;
        }

        /// <summary>The nearest glowback, or null.</summary>
        public static Glowback Nearest(Vector3 at, float within)
        {
            Glowback best = null; float far = within;
            foreach (var m in DeepMob.All)
                if (m is Glowback g && (g.transform.position - at).magnitude < far) { far = (g.transform.position - at).magnitude; best = g; }
            return best;
        }
    }
}
