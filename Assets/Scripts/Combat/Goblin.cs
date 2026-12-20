using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum GoblinKind { Warrior, Crossbowman, Bomber }

    /// <summary>
    /// A goblin: green, about the player's size, blocky like everything else. Three kinds:
    /// - Warrior: sword and iron helmet. Walks up to you and swings (2 hearts a hit). 10 hearts.
    /// - Crossbowman: keeps 8-12 blocks away and shoots bolts you can see and dodge (1.5 hearts). 7 hearts.
    /// - Bomber: walks straight at you; close up it hisses and flashes for 1.5 s, then blows itself up:
    ///   up to 8 hearts right next to it, less further away. Breaks no blocks. Back off during the
    ///   flash and it gives up and chases you again. 5 hearts.
    /// Goblins ignore you in dev mode. Killing one drops a little loot on the ground.
    /// </summary>
    public sealed class Goblin : MonoBehaviour
    {
        public static readonly List<Goblin> All = new List<Goblin>();

        public GoblinKind Kind { get; private set; }
        public int Health { get; private set; }
        public int GuardId = -1;
        public bool SiteGuard => GuardId >= 0 && GuardId < 0x20000000;   // camp ids start here
        public Vector3 Post;
        /// <summary>A guard wanders this far from its Post while it hasn't seen you (2 = stands guard, 10 = roams).</summary>
        public float Leash = 2f;
        public System.Action OnDefeat;
        public int MaxHealth { get; private set; }

        public const float HalfWidth = 0.3f, Height = 1.75f;
        const float Eps = 0.001f;

        Vector3 velocity, push;
        const float NoticeRange = 8f, PursuitRange = 15f;
        bool grounded, hunting;
        float nextTaunt;
        float attackCooldown, hurtFlash, fuse = -1f, reload, walkPhase, wanderTimer, lastSeenHurt = -10f;
        Vector3 wanderDir;
        Transform model, armL, armR, legL, legR;
        readonly List<Renderer> renderers = new List<Renderer>();
        MaterialPropertyBlock mpb;

        // Tints work by swapping the 1-pixel texture the voxel shader multiplies the vertex colours by.
        static Material sharedMaterial;
        static Texture2D texWhite, texHurt, texFlash;
        static Material SharedMaterial => sharedMaterial != null ? sharedMaterial : (sharedMaterial = BoxMesh.WhiteMaterial());

        static Texture2D Pixel(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static readonly Color GoblinGreen = new Color(0.36f, 0.58f, 0.22f);
        static readonly Color DarkGreen = new Color(0.20f, 0.36f, 0.14f);
        static readonly Color Leather = new Color(0.42f, 0.28f, 0.15f);
        static readonly Color Iron = new Color(0.62f, 0.63f, 0.66f);
        static readonly Color Wood = new Color(0.50f, 0.34f, 0.18f);

        public static Goblin Spawn(GoblinKind kind, Vector3 feet)
        {
            var go = new GameObject("Goblin " + kind);
            go.transform.position = feet;
            var g = go.AddComponent<Goblin>();
            g.Kind = kind;
            g.MaxHealth = g.Health = kind == GoblinKind.Warrior ? 20 : kind == GoblinKind.Crossbowman ? 14 : 10;
            g.reload = Random.Range(0.5f, 2f);
            g.Build();
            return g;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        // ---- looks ------------------------------------------------------------------------------

        Transform Part(string name, Transform parent, Vector3 pos, BoxMesh mesh)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(name);
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = SharedMaterial;
            renderers.Add(r);
            return t;
        }

        void Build()
        {
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);

            var legs = new BoxMesh();
            legs.Add(new Vector3(-0.1f, -0.7f, -0.1f), new Vector3(0.1f, 0f, 0.1f), DarkGreen);
            legL = Part("LegL", model, new Vector3(-0.12f, 0.7f, 0f), legs);
            legR = Part("LegR", model, new Vector3(0.12f, 0.7f, 0f), legs);

            var body = new BoxMesh();
            body.Add(new Vector3(-0.24f, 0.7f, -0.14f), new Vector3(0.24f, 1.2f, 0.14f), Leather);
            body.Add(new Vector3(-0.25f, 0.68f, -0.15f), new Vector3(0.25f, 0.74f, 0.15f), DarkGreen);   // belt
            // head with big ears and a pointy nose
            body.Add(new Vector3(-0.19f, 1.2f, -0.19f), new Vector3(0.19f, 1.56f, 0.19f), GoblinGreen);
            body.Add(new Vector3(-0.34f, 1.36f, -0.04f), new Vector3(-0.19f, 1.46f, 0.04f), GoblinGreen);
            body.Add(new Vector3(0.19f, 1.36f, -0.04f), new Vector3(0.34f, 1.46f, 0.04f), GoblinGreen);
            body.Add(new Vector3(-0.04f, 1.3f, 0.19f), new Vector3(0.04f, 1.38f, 0.27f), DarkGreen);
            body.Add(new Vector3(-0.13f, 1.4f, 0.191f), new Vector3(-0.06f, 1.46f, 0.2f), new Color(0.95f, 0.85f, 0.2f)); // yellow eyes
            body.Add(new Vector3(0.06f, 1.4f, 0.191f), new Vector3(0.13f, 1.46f, 0.2f), new Color(0.95f, 0.85f, 0.2f));
            switch (Kind)
            {
                case GoblinKind.Warrior: // iron helmet with a nose guard
                    body.Add(new Vector3(-0.21f, 1.48f, -0.21f), new Vector3(0.21f, 1.62f, 0.21f), Iron);
                    body.Add(new Vector3(-0.02f, 1.36f, 0.2f), new Vector3(0.02f, 1.5f, 0.23f), Iron);
                    break;
                case GoblinKind.Crossbowman: // leather hood and a quiver
                    body.Add(new Vector3(-0.21f, 1.46f, -0.22f), new Vector3(0.21f, 1.6f, 0.15f), Leather);
                    body.Add(new Vector3(0.05f, 0.85f, -0.24f), new Vector3(0.17f, 1.35f, -0.14f), Wood);
                    break;
                default: // red bandana and a bomb on the back
                    body.Add(new Vector3(-0.2f, 1.5f, -0.2f), new Vector3(0.2f, 1.58f, 0.2f), new Color(0.75f, 0.12f, 0.1f));
                    body.Add(new Vector3(-0.16f, 0.8f, -0.36f), new Vector3(0.16f, 1.12f, -0.14f), new Color(0.08f, 0.08f, 0.09f));
                    body.Add(new Vector3(-0.02f, 1.12f, -0.27f), new Vector3(0.02f, 1.22f, -0.23f), new Color(0.9f, 0.6f, 0.2f));
                    break;
            }
            Part("Body", model, Vector3.zero, body);

            var arm = new BoxMesh();
            arm.Add(new Vector3(-0.07f, -0.5f, -0.07f), new Vector3(0.07f, 0f, 0.07f), GoblinGreen);
            armL = Part("ArmL", model, new Vector3(-0.31f, 1.18f, 0f), arm);
            var armRight = new BoxMesh();
            armRight.Add(new Vector3(-0.07f, -0.5f, -0.07f), new Vector3(0.07f, 0f, 0.07f), GoblinGreen);
            if (Kind == GoblinKind.Warrior)
            {
                armRight.Add(new Vector3(-0.03f, -0.55f, -0.03f), new Vector3(0.03f, -0.45f, 0.18f), Wood);      // grip
                armRight.Add(new Vector3(-0.08f, -0.53f, 0.15f), new Vector3(0.08f, -0.47f, 0.19f), Iron);      // guard
                armRight.Add(new Vector3(-0.025f, -0.53f, 0.19f), new Vector3(0.025f, -0.47f, 0.75f), Iron);    // blade
            }
            else if (Kind == GoblinKind.Crossbowman)
            {
                armRight.Add(new Vector3(-0.03f, -0.55f, -0.05f), new Vector3(0.03f, -0.47f, 0.45f), Wood);     // stock
                armRight.Add(new Vector3(-0.28f, -0.52f, 0.38f), new Vector3(0.28f, -0.48f, 0.42f), Iron);      // bow
            }
            armR = Part("ArmR", model, new Vector3(0.31f, 1.18f, 0f), armRight);
            mpb = new MaterialPropertyBlock();
            if (texWhite == null) { texWhite = Pixel(Color.white); texHurt = Pixel(new Color(1f, 0.3f, 0.3f)); texFlash = Pixel(new Color(1f, 0.55f, 0.2f)); }
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------------
        // The host runs every goblin. A joined game has mirrors (Remote): they are drawn where the host says, between its
        // updates (Interp), with the host's walk, swing, fuse and health; hits on them are sent to the host.

        /// <summary>The host's number for this goblin (0 until it is first sent to a friend).</summary>
        public int NetId;
        /// <summary>A joined game's copy of a goblin the host runs.</summary>
        public bool Remote { get; private set; }
        Interp path;
        bool remoteWalking, remoteSwing;

        /// <summary>For the host's updates: walking, swinging its sword, hunting someone; the fuse (-1 when none).</summary>
        public bool Walking { get; private set; }
        public bool Swinging => Kind == GoblinKind.Warrior && attackCooldown > 0.7f;
        public bool Hunting => hunting;
        public float Fuse => fuse;

        public static Goblin SpawnRemote(GoblinKind kind, int netId, Vector3 feet)
        {
            var g = Spawn(kind, feet);
            g.Remote = true;
            g.NetId = netId;
            g.path = new Interp();
            return g;
        }

        /// <summary>A joined game: the host's state of this goblin at host time t.</summary>
        public void ApplyRemote(double t, Vector3 feet, float yaw, bool walking, bool swinging, bool hunt, int health, float fuseLeft)
        {
            path.Add(t, feet, yaw);
            remoteWalking = walking;
            if (swinging && !remoteSwing) attackCooldown = 1f;   // the swing starts here too
            remoteSwing = swinging;
            if (hunt && !hunting && Time.time >= nextTaunt) { nextTaunt = Time.time + 32f; SoundManager.Instance?.Spotted(this); }
            hunting = hunt;
            if (health < Health) { hurtFlash = 0.25f; lastSeenHurt = Time.time; }
            Health = health;
            fuse = fuseLeft;
        }

        /// <summary>A joined game: the host says this goblin was hit (sound and red flash; dying is RemoteDie).</summary>
        public void RemoteHurt() { hurtFlash = 0.25f; lastSeenHurt = Time.time; Sfx.GoblinHurt(transform.position + Vector3.up); }

        void UpdateRemote()
        {
            float dt = Time.deltaTime;
            attackCooldown -= dt; hurtFlash -= dt;
            path.Sample(NetClient.RenderTime, out var p, out float yaw);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            Animate(dt, remoteWalking);
        }

        // ---- being hit --------------------------------------------------------------------------

        /// <summary>Hit by a player (on the host for a friend's hit, see BlockInteraction.RunRemote). Returns true if it died.</summary>
        public bool Hurt(int amount, Vector3 knock)
        {
            if (Health <= 0 || Remote) return false;
            Health -= amount;
            if (Health > 0) Sfx.GoblinHurt(transform.position + Vector3.up); else Sfx.GoblinDie(transform.position + Vector3.up);
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            hurtFlash = 0.25f;
            lastSeenHurt = Time.time;
            push = new Vector3(knock.x, 0f, knock.z);
            velocity.y = Mathf.Max(velocity.y, knock.y);
            if (Kind == GoblinKind.Bomber && fuse >= 0f) fuse = -1f;   // knocked out of its fuse
            if (Health > 0) return false;
            OnDefeat?.Invoke();
            DropLoot();
            Destroy(gameObject);
            return true;
        }

        void DropLoot()
        {
            var loot = new List<ItemStack>();
            float r = Random.value;
            switch (Kind)
            {
                case GoblinKind.Warrior:
                    if (r < 0.30f) loot.Add(ItemStack.Of(ItemId.IronIngot, 1));
                    if (Random.value < 0.5f) loot.Add(ItemStack.Of(ItemId.RawChicken, 1));
                    break;
                case GoblinKind.Crossbowman:
                    loot.Add(ItemStack.Of(ItemId.Stick, Random.Range(1, 3)));
                    if (r < 0.15f) loot.Add(ItemStack.Of(ItemId.CopperIngot, 1));
                    break;
                default:
                    loot.Add(ItemStack.Of(ItemId.Coal, Random.Range(1, 3)));
                    break;
            }
            Vector3 at = transform.position + Vector3.up * 0.5f;
            foreach (var st in loot) DroppedItems.Spawn(st, at);
        }

        // ---- thinking and moving ------------------------------------------------------------------

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || !gm.InGame) return;
            if (Remote) { UpdateRemote(); return; }
            if (gm.Paused && !Net.Online) return;   // a host's pause menu does not stop the friends' world
            // Sleeping distant guards keep their identity without simulating or loading terrain.
            var players = WorldPlayers.All();
            if (SiteGuard && WorldPlayers.Nearest(players, transform.position) > 64f) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            attackCooldown -= dt; reload -= dt; hurtFlash -= dt;

            // The nearest player it can see: the host's own or a joined friend (Net/WorldPlayers.cs).
            Vector3 me = transform.position;
            // A longer pursuit range lets crossbowmen back away without losing their target.
            bool spotted = !hunting;
            float range = hunting ? PursuitRange : NoticeRange;
            var prey = default(WorldPlayer);
            float best = range * range;
            hunting = false;
            foreach (var who in players)
            {
                if (who.Ignored) continue;
                float sq = (who.Feet - me).sqrMagnitude;
                if (sq > best || !CanSee(world, me + Vector3.up * 1.45f, who.Eye)) continue;
                prey = who; best = sq; hunting = true;
            }
            Vector3 target = hunting ? prey.Feet : me;
            Vector3 to = target - me; to.y = 0f;
            float dist = to.magnitude;
            if (spotted && hunting && Time.time >= nextTaunt)
            {
                nextTaunt = Time.time + 32f;
                SoundManager.Instance?.Spotted(this);
            }

            Vector3 wish = Vector3.zero;
            float speed = Kind == GoblinKind.Bomber ? 3.4f : Kind == GoblinKind.Warrior ? 3.1f : 2.7f;

            if (!hunting)
            {
                fuse = -1f;
                wanderTimer -= dt;
                if (wanderTimer <= 0f)
                {
                    wanderTimer = Random.Range(2f, 5f);
                    wanderDir = Random.value < 0.4f ? Vector3.zero : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                }
                wish = wanderDir;
                if (GuardId >= 0)
                {
                    Vector3 home = Post - me;
                    home.y = 0f;
                    if (home.sqrMagnitude > Leash * Leash) wish = home.normalized;
                }
                speed *= 0.4f;
            }
            else
            {
                Vector3 dir = dist > 0.01f ? to / dist : transform.forward;
                switch (Kind)
                {
                    case GoblinKind.Warrior:
                        if (dist > 1.3f) wish = dir;
                        if (dist < 1.8f && Mathf.Abs(target.y - me.y) < 1.6f && attackCooldown <= 0f)
                        {
                            attackCooldown = 1.0f;
                            WorldPlayers.Hit(prey, 4, me, 6f);
                        }
                        break;

                    case GoblinKind.Crossbowman:
                        if (dist < 7f) wish = -dir;
                        else if (dist > 12f) wish = dir;
                        else wish = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 0.7f + GetInstanceHash()) > 0f ? 0.6f : -0.6f);
                        if (reload <= 0f && dist < 22f)
                        {
                            reload = 2.4f;
                            Vector3 from = me + Vector3.up * 1.3f + dir * 0.4f;
                            Vector3 aim = prey.Feet + Vector3.up * 1.2f - from;
                            aim += Vector3.up * aim.magnitude * 0.04f;            // a little lob against gravity
                            Bolt.Fire(from, aim.normalized * 24f);
                        }
                        break;

                    default: // Bomber
                        if (fuse < 0f)
                        {
                            wish = dir;
                            if (dist < 2.4f) fuse = 1.5f;
                        }
                        else
                        {
                            fuse -= dt;
                            if (dist > 4.5f) fuse = -1f;                          // you got away: chase again
                            else if (fuse <= 0f) { Explode(); return; }
                        }
                        break;
                }
                if (dist > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * dt);
            }
            if (!hunting && wish.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wish), 4f * dt);

            // Physics, the same rules as the player: gravity, block collision, swim in water.
            bool inLiquid = BlockInfo.IsLiquid(world.GetBlock(Mathf.FloorToInt(me.x), Mathf.FloorToInt(me.y + 0.3f), Mathf.FloorToInt(me.z)));
            velocity.x = wish.x * speed * (inLiquid ? 0.5f : 1f) + push.x;
            velocity.z = wish.z * speed * (inLiquid ? 0.5f : 1f) + push.z;
            push = Vector3.MoveTowards(push, Vector3.zero, 18f * dt);
            if (inLiquid) velocity.y = Mathf.Max(velocity.y - 9f * dt, -2f) + (wish.sqrMagnitude > 0f ? 12f * dt : 0f);
            else velocity.y = Mathf.Max(velocity.y - 28f * dt, -50f);

            // Hop up single blocks in the way.
            if (grounded && wish.sqrMagnitude > 0.01f)
            {
                Vector3 ahead = me + wish.normalized * (HalfWidth + 0.35f);
                int ax = Mathf.FloorToInt(ahead.x), az = Mathf.FloorToInt(ahead.z), ay = Mathf.FloorToInt(me.y + 0.1f);
                if (BlockInfo.IsSolid(world.GetBlock(ax, ay, az)) && !BlockInfo.IsSolid(world.GetBlock(ax, ay + 1, az)) &&
                    !BlockInfo.IsSolid(world.GetBlock(ax, ay + 2, az)))
                    velocity.y = 8.6f;
            }
            Move(world, velocity * dt);
            if (world.GetBlock(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y + 0.2f), Mathf.FloorToInt(transform.position.z)) == BlockType.Lava)
                Hurt(1, Vector3.zero);

            Walking = wish.sqrMagnitude > 0.01f;
            Animate(dt, Walking);
        }

        int GetInstanceHash() => GetHashCode() & 7;

        static bool CanSee(VoxelWorld world, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            int steps = Mathf.CeilToInt(len / 0.4f);
            for (int i = 1; i < steps; i++)
            {
                Vector3 p = a + d * (i / (float)steps);
                if (BlockInfo.IsOpaque(world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z)))) return false;
            }
            return true;
        }

        /// <summary>Blows up: hurts every player within 5 blocks (the host's and the joined friends), less further away.</summary>
        void Explode()
        {
            Vector3 centre = transform.position + Vector3.up * 0.8f;
            foreach (var who in WorldPlayers.All())
            {
                float d = Vector3.Distance(centre, who.Feet + Vector3.up * 0.9f);
                if (d < 5f) WorldPlayers.Hit(who, Mathf.Max(1, Mathf.RoundToInt(16f * (1f - d / 5f))), centre, 11f);
            }
            OnDefeat?.Invoke();
            Blast.Show(centre);
            NetServer.Instance?.MobEvent(MobEv.Blast, NetId, centre, Vector3.zero);
            Destroy(gameObject);
        }

        void Animate(float dt, bool walking)
        {
            if (walking) walkPhase += dt * 9f;
            float swing = walking ? Mathf.Sin(walkPhase) * 35f : 0f;
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            float right = swing;
            if (Kind == GoblinKind.Warrior && attackCooldown > 0.7f) right = -Mathf.Sin((1f - (attackCooldown - 0.7f) / 0.3f) * Mathf.PI) * 110f;
            if (Kind == GoblinKind.Crossbowman) right = -80f;                          // crossbow held up
            armR.localRotation = Quaternion.Euler(right, 0f, 0f);

            // Red when hit; the bomber flashes white faster and faster while its fuse burns.
            Texture2D tint = texWhite;
            if (hurtFlash > 0f) tint = texHurt;
            else if (fuse >= 0f && Mathf.Repeat(fuse * (6f + (1.5f - fuse) * 8f), 1f) < 0.5f) tint = texFlash;
            mpb.SetTexture("_MainTex", tint);
            foreach (var r in renderers) r.SetPropertyBlock(mpb);
            if (fuse >= 0f) model.localScale = Vector3.one * (1f + (1.5f - fuse) * 0.08f);
        }

        // ---- collision with the block grid (same idea as PlayerController) ----------------------------

        void Move(VoxelWorld world, Vector3 delta)
        {
            grounded = false;
            float biggest = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            int steps = Mathf.Max(1, Mathf.CeilToInt(biggest / 0.4f));
            Vector3 sub = delta / steps;
            for (int i = 0; i < steps; i++) { MoveAxis(world, 0, sub.x); MoveAxis(world, 2, sub.z); MoveAxis(world, 1, sub.y); }
        }

        void MoveAxis(VoxelWorld world, int axis, float d)
        {
            if (d == 0f) return;
            Vector3 p = transform.position;
            p[axis] += d;
            if (Collides(world, p))
            {
                if (axis == 1)
                {
                    if (d > 0f) p.y = Mathf.Floor(p.y + Height) - Height - Eps;
                    else { p.y = Mathf.Floor(p.y) + 1f + Eps; grounded = true; }
                    velocity.y = 0f;
                }
                else
                {
                    p[axis] = d > 0f ? Mathf.Floor(p[axis] + HalfWidth) - HalfWidth - Eps : Mathf.Floor(p[axis] - HalfWidth) + 1f + HalfWidth + Eps;
                }
            }
            transform.position = p;
        }

        static bool Collides(VoxelWorld world, Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x - HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            int y0 = Mathf.FloorToInt(p.y), y1 = Mathf.FloorToInt(p.y + Height);
            int z0 = Mathf.FloorToInt(p.z - HalfWidth), z1 = Mathf.FloorToInt(p.z + HalfWidth);
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (BlockInfo.IsSolid(world.GetBlock(x, y, z))) return true;
            return false;
        }

        // ---- health bar -----------------------------------------------------------------------------

        void OnGUI()
        {
            var gm = GameManager.Instance;
            var cam = Camera.main;
            if (gm == null || cam == null || !gm.InGame || gm.InventoryOpen || Health >= MaxHealth && Time.time - lastSeenHurt > 3f) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.05f);
            if (sp.z <= 0f || sp.z > 24f) return;
            float w = 60f, h = 7f;
            var r = new Rect(sp.x - w / 2f, Screen.height - sp.y, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.15f, 0.12f);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, (w - 2) * Mathf.Clamp01(Health / (float)MaxHealth), h - 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
