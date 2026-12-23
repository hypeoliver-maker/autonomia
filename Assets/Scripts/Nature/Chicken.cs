using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A basic chicken: built from a few boxes at runtime (no art assets needed) and it wanders
    /// around its starting spot, stopping now and then to peck. Add it to an empty GameObject, or call
    /// Chicken.Spawn(position). Standalone: it does not depend on the voxel world. It snaps to the
    /// ground if there is a collider below it; otherwise it keeps its starting height.
    /// </summary>
    public class Chicken : MonoBehaviour, IFarmAnimal
    {
        public float wanderRadius = 6f;
        public float walkSpeed = 1.1f;
        public float runSpeed = 3.2f;
        public float scareRange = 2.2f;   // it only runs when you are really close; berries in your hand make it follow you instead
        public float turnSpeed = 240f;
        public Vector2 idleTime = new Vector2(1.5f, 5f);
        public Vector2 walkTime = new Vector2(1.5f, 4f);
        public int seed;

        Transform head, legL, legR, body;
        Vector3 home;
        Vector3 target;
        bool walking;
        float timer;
        float walkPhase;
        bool pecking;
        float peckTimer;
        System.Random rng;
        float groundY;
        readonly AnimalMind mind = new AnimalMind();   // Assets/Scripts/Animals/
        public AnimalMood Mood => mind.Mood;
        AnimalMood lastMood;
        float detourTime, detourAngle;

        /// <summary>Every live chicken (the player's attack checks these).</summary>
        public static readonly System.Collections.Generic.List<Chicken> All = new System.Collections.Generic.List<Chicken>();
        int hits = 2;

        /// <summary>Yours or wild, baby or grown (Assets/Scripts/Animals/AnimalFarm.cs).</summary>
        public FarmLife Farm { get; } = new FarmLife();
        public int FarmKind => AnimalFarm.ChickenKind;
        public int FarmHealth { get => hits; set => hits = Mathf.Min(value, 2); }
        public Transform Body => transform;

        /// <summary>Distance along the ray to it (a ball around its body), or -1.</summary>
        public float RayHit(Vector3 origin, Vector3 dir)
        {
            Vector3 centre = transform.position + Vector3.up * 0.35f;
            float t = Vector3.Dot(centre - origin, dir);
            return t >= 0f && (origin + dir * t - centre).sqrMagnitude <= 0.45f * 0.45f ? t : -1f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Hit by a player (on the host for a friend's hit). Returns true when this hit killed it (then it is gone).</summary>
        public bool Hit()
        {
            if (Remote) return false;
            hits--;
            Sfx.ChickenHurt(transform.position + Vector3.up * 0.3f);
            NetServer.Instance?.MobEvent(hits > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (hits > 0) { mind.Panic(); return false; } // it runs off
            Destroy(gameObject);
            return true;
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------------
        // The host runs every chicken; a joined game has mirrors drawn where the host says (Interp), walking when it walks.

        /// <summary>The host's number for this chicken (0 until it is first sent to a friend).</summary>
        public int NetId { get; set; }
        /// <summary>A joined game's copy of a chicken the host runs.</summary>
        public bool Remote { get; private set; }
        public bool Walking => walking;
        Interp path;

        public static Chicken SpawnRemote(int netId, Vector3 position)
        {
            var c = Spawn(position, netId);
            c.Remote = true;
            c.NetId = netId;
            c.path = new Interp();
            return c;
        }

        /// <summary>A joined game: the host's state of this chicken at host time t.</summary>
        public void ApplyRemote(double t, Vector3 pos, float yaw, bool isWalking, bool baby)
        {
            transform.localScale = Vector3.one * (baby ? 0.55f : 1f);
            path.Add(t, pos, yaw);
            if (isWalking != walking) { walking = isWalking; pecking = false; }
        }

        /// <summary>A joined game: the host says it was hit.</summary>
        public void RemoteHurt() => Sfx.ChickenHurt(transform.position + Vector3.up * 0.3f);

        void UpdateRemote()
        {
            path.Sample(NetClient.RenderTime, out var p, out float yaw);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            if (walking) walkPhase += Time.deltaTime * walkSpeed * 9f;
            Animate();
        }

        public static Chicken Spawn(Vector3 position, int seed = 0)
        {
            var go = new GameObject("Chicken");
            go.transform.position = position;
            var c = go.AddComponent<Chicken>();
            c.seed = seed;
            return c;
        }

        void Start()
        {
            rng = new System.Random(seed != 0 ? seed : GetHashCode()); // GetInstanceID() is an error in Unity 6.7
            home = transform.position;
            groundY = home.y;
            Build();
            transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            StartIdle();
        }

        // Chicken is about 0.7 blocks tall. Local +Z is forward.
        void Build()
        {
            var white = BlockMesh.MakeMaterial(new Color(0.95f, 0.94f, 0.90f));
            var shade = BlockMesh.MakeMaterial(new Color(0.84f, 0.82f, 0.76f));
            var red = BlockMesh.MakeMaterial(new Color(0.80f, 0.12f, 0.10f));
            var yellow = BlockMesh.MakeMaterial(new Color(0.95f, 0.72f, 0.15f));
            var black = BlockMesh.MakeMaterial(Color.black);

            // Body and head are unscaled pivots with a box inside: parts hung on a scaled box would shrink into it.
            body = Pivot("Body", transform, new Vector3(0f, 0.38f, 0f));
            Part("Torso", body, Vector3.zero, new Vector3(0.34f, 0.30f, 0.46f), white);
            Part("Tail", body, new Vector3(0f, 0.12f, -0.30f), new Vector3(0.12f, 0.22f, 0.10f), shade);
            Part("WingL", body, new Vector3(-0.19f, 0f, -0.02f), new Vector3(0.05f, 0.20f, 0.30f), shade);
            Part("WingR", body, new Vector3(0.19f, 0f, -0.02f), new Vector3(0.05f, 0.20f, 0.30f), shade);

            head = Pivot("Head", body, new Vector3(0f, 0.22f, 0.25f));
            Part("Skull", head, Vector3.zero, new Vector3(0.17f, 0.20f, 0.17f), white);
            Part("Beak", head, new Vector3(0f, -0.02f, 0.12f), new Vector3(0.07f, 0.05f, 0.08f), yellow);
            Part("Comb", head, new Vector3(0f, 0.12f, 0.01f), new Vector3(0.04f, 0.07f, 0.11f), red);
            Part("Wattle", head, new Vector3(0f, -0.10f, 0.07f), new Vector3(0.04f, 0.07f, 0.04f), red);
            Part("EyeL", head, new Vector3(-0.09f, 0.03f, 0.05f), new Vector3(0.02f, 0.04f, 0.04f), black);
            Part("EyeR", head, new Vector3(0.09f, 0.03f, 0.05f), new Vector3(0.02f, 0.04f, 0.04f), black);

            // Legs pivot at the hip so they can swing.
            legL = Pivot("LegL", transform, new Vector3(-0.08f, 0.24f, 0.02f));
            legR = Pivot("LegR", transform, new Vector3(0.08f, 0.24f, 0.02f));
            Part("Leg", legL, new Vector3(0f, -0.11f, 0f), new Vector3(0.04f, 0.22f, 0.04f), yellow);
            Part("Foot", legL, new Vector3(0f, -0.22f, 0.04f), new Vector3(0.09f, 0.03f, 0.12f), yellow);
            Part("Leg", legR, new Vector3(0f, -0.11f, 0f), new Vector3(0.04f, 0.22f, 0.04f), yellow);
            Part("Foot", legR, new Vector3(0f, -0.22f, 0.04f), new Vector3(0.09f, 0.03f, 0.12f), yellow);
        }

        static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static Transform Part(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col); // chickens do not need to block the player yet
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        void StartIdle()
        {
            walking = false;
            timer = Mathf.Lerp(idleTime.x, idleTime.y, (float)rng.NextDouble());
        }

        void StartWalk()
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = (float)rng.NextDouble() * wanderRadius;
            target = home + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;
            walking = true;
            pecking = false;
            timer = Mathf.Lerp(walkTime.x, walkTime.y, (float)rng.NextDouble());
        }

        void Update()
        {
            if (rng == null) return;
            if (Remote) { UpdateRemote(); return; }
            mind.Think(transform.position, scareRange, true, this);
            if (mind.Mood == AnimalMood.Follow) Farm.Followed(Time.deltaTime);
            if (transform.localScale.x != Farm.Scale) transform.localScale = Vector3.one * Farm.Scale;
            if (mind.Mood != AnimalMood.Calm) { React(); Animate(); lastMood = mind.Mood; return; }
            if (lastMood != AnimalMood.Calm) { home = transform.position; lastMood = AnimalMood.Calm; StartIdle(); }   // it lives here now
            timer -= Time.deltaTime;

            if (walking)
            {
                Vector3 to = target - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude < 0.04f || timer <= 0f) StartIdle();
                else
                {
                    var want = Quaternion.LookRotation(to);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
                    // only move once roughly facing the target, so it does not slide sideways
                    if (Quaternion.Angle(transform.rotation, want) < 40f)
                    {
                        Vector3 next = transform.position + transform.forward * walkSpeed * Time.deltaTime;
                        if (CanStep(next)) transform.position = next;
                        else StartIdle(); // a tree, a cliff or water is in the way: stop and pick another direction later
                    }
                    SnapToGround();
                }
                walkPhase += Time.deltaTime * walkSpeed * 9f;
            }
            else
            {
                if (Mathf.Abs(transform.position.y - groundY) > 0.01f) SnapToGround();   // it stopped halfway up a step
                if (timer <= 0f) StartWalk();
            }

            Animate();
        }

        // Running from a player, or walking to one with berries or to the other fed chicken.
        void React()
        {
            bool flee = mind.Mood == AnimalMood.Flee;
            Vector3 to = mind.Player - transform.position;
            to.y = 0f;
            walking = flee || to.magnitude > AnimalMind.FollowStop;
            pecking = false;
            if (flee) to = -to;
            if (to.sqrMagnitude < 0.0001f) to = transform.forward;
            detourTime -= Time.deltaTime;
            if (walking && detourTime > 0f) to = Quaternion.Euler(0f, detourAngle, 0f) * to;
            var want = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * 2f * Time.deltaTime);
            float speed = flee ? runSpeed : walkSpeed * 1.8f;
            if (walking && Quaternion.Angle(transform.rotation, want) < 40f)
            {
                Vector3 next = transform.position + transform.forward * speed * Time.deltaTime;
                if (CanStep(next)) transform.position = next;
                else if (detourTime <= 0f)
                {
                    detourTime = 0.4f + (float)rng.NextDouble() * 0.4f;
                    detourAngle = (rng.Next(2) == 0 ? -1f : 1f) * (60f + (float)rng.NextDouble() * 60f);
                }
            }
            SnapToGround();
            if (walking) walkPhase += Time.deltaTime * speed * 9f;
        }

        // Can the chicken stand at 'next'? In the voxel world: there must be dry ground that is at most
        // one block up or about one and a half down. Without a world (a preview scene) anything goes.
        bool CanStep(Vector3 next)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return true;
            float gy;
            if (!NatureGround.TryGround(world, next.x, next.z, groundY + 2f, 5, out gy)) return false;
            if (NatureGround.IsFence(world, Mathf.FloorToInt(next.x), Mathf.CeilToInt(gy) - 1, Mathf.FloorToInt(next.z))) return false;
            return gy - groundY <= 1.1f && groundY - gy <= 1.6f;
        }

        void SnapToGround()
        {
            var world = VoxelWorld.Instance;
            if (world != null)
            {
                float gy;
                var pos = transform.position;
                if (NatureGround.TryGround(world, pos.x, pos.z, groundY + 2f, 5, out gy)) groundY = gy;
            }
            else
            {
                // No voxel world: use colliders if there are any.
                RaycastHit hit;
                if (Physics.Raycast(transform.position + Vector3.up * 5f, Vector3.down, out hit, 30f)) groundY = hit.point.y;
            }
            var p = transform.position;
            p.y = Mathf.Lerp(p.y, groundY, 12f * Time.deltaTime);
            transform.position = p;
        }

        void Animate()
        {
            float swing = walking ? Mathf.Sin(walkPhase) * 38f : 0f;
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float bob = walking ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.02f : 0f;
            body.localPosition = new Vector3(0f, 0.38f + bob, 0f);

            // Head: bobs forward and back while walking, pecks the ground now and then while idle.
            float headZ = 0.25f, headTilt = 0f;
            if (walking) headZ += Mathf.Sin(walkPhase * 2f) * 0.03f;
            else
            {
                if (!pecking && rng.NextDouble() < 0.6 * Time.deltaTime) { pecking = true; peckTimer = 0f; }
                if (pecking)
                {
                    peckTimer += Time.deltaTime * 5f;
                    headTilt = Mathf.Sin(peckTimer * Mathf.PI) * 55f;
                    if (peckTimer >= 2f) pecking = false; // two pecks
                }
            }
            head.localPosition = new Vector3(0f, 0.22f, headZ);
            head.localRotation = Quaternion.Euler(Mathf.Max(0f, headTilt), 0f, 0f);
        }
    }
}
