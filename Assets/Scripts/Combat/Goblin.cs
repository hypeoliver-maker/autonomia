using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Saved in structure blueprints and sent to joined games as a number: only ever add at the end.</summary>
    public enum GoblinKind { Warrior, Crossbowman, Bomber, Elite, Wizard, Bowman, Brute, BeastMaster }

    /// <summary>
    /// A goblin: green, about the player's size, blocky like everything else. Six kinds; how each one looks is in GoblinLook.cs,
    /// how it fights in GoblinBrains.cs and GoblinWizard.cs (its numbers are in the brain's Settings).
    /// How hard and how fast each one hits is in CombatSettings.cs. Every blow has a wind-up you can see, and lands only if
    /// you are still in reach when it ends.
    /// - Warrior (spearman): a spear and no shirt. Chases you and thrusts, quickly. Below a third of
    ///   its health it backs off to 6-10 blocks and throws rocks after a visible wind-up.
    /// - Crossbowman (bowman): keeps 8-12 blocks away, strafes, backs off when you come close, lifts its bow, aims, and shoots a
    ///   bolt you can see and dodge.
    /// - Bowman: fights exactly like the crossbowman, but with a plain bow that hurts less, and there are three times as many of them.
    /// - Bomber (TNT goblin): stops when it sees you, crouches and flashes, then charges; next to you it hisses and
    ///   flashes for 1.5 s and blows itself up: up to 8 hearts right next to it, less further away. Breaks no blocks.
    ///   Get away during the fuse (or hit it) and it calms down, then gets ready and comes again.
    /// - Elite: chain armour and a scar over one eye. Closes in, circles you, then comes in from a new side, lifts its
    ///   sword over its head and brings it down hard. Your hits hardly push it.
    ///   The rarest kind: about one goblin in twenty (GoblinSpawner.Any). It leads its band.
    /// - Wizard: keeps away, puts a shield on the goblin nearest to you (it swallows one attack) and casts a slow ball that
    ///   slows you for a second (1 heart). 7 hearts.
    /// - Brute and beast master: big slow ones that only live in dungeons (GoblinBrute.cs, BeastMaster.cs).
    /// How they live and hunt together is in GoblinBand.cs.
    /// Goblins ignore you in dev mode. Killing one drops a little loot on the ground.
    /// </summary>
    public sealed class Goblin : MonoBehaviour
    {
        public static readonly List<Goblin> All = new List<Goblin>();

        public GoblinKind Kind { get; private set; }
        public int Health { get; private set; }
        public int GuardId = -1;
        /// <summary>Belongs to a structure: huts and dungeons below 0x20000000, tier 2 mines from 0x30000000. Camp ids are in between.</summary>
        public bool SiteGuard => GuardId >= 0 && (GuardId < 0x20000000 || GuardId >= 0x30000000);
        public Vector3 Post;
        /// <summary>A guard wanders this far from its Post while it hasn't seen you (2 = stands guard, 10 = roams).</summary>
        public float Leash = 2f;
        public System.Action OnDefeat;
        /// <summary>A guard of a mine or maze deep underground.</summary>
        public bool Buried;
        public int MaxHealth { get; private set; }
        /// <summary>A goblin of the regular stone (tier 2): an iron helmet and shoulder plates, tougher, and it hits harder (CombatSettings.Hardened...).
        /// Above ground and in the soft stone they are the plain ones of tier 1.</summary>
        public bool Hardened { get; private set; }
        /// <summary>For tests: every goblin made while this is set is a hardened one (or not one).</summary>
        internal static bool? TestHardened;

        static bool InTierTwo(Vector3 feet)
        {
            if (TestHardened.HasValue) return TestHardened.Value;
            var gen = VoxelWorld.Instance != null ? VoxelWorld.Instance.Generator : null;
            if (gen == null || Moon.Contains(feet)) return false;
            int x = Mathf.FloorToInt(feet.x), y = Mathf.FloorToInt(feet.y), z = Mathf.FloorToInt(feet.z);
            return x >= 0 && z >= 0 && x < WorldSettings.SizeBlocks && z < WorldSettings.SizeBlocks && y < gen.Height(x, z) - 6 && gen.StoneAt(x, y, z) != BlockType.SoftStone;
        }

        /// <summary>How much harder than a plain goblin everything it does hurts.</summary>
        float Might => Alien ? CombatSettings.AlienDamage : Hardened ? CombatSettings.HardenedDamage : 1f;
        int Hard(int damage) => Mathf.RoundToInt(damage * Might);

        void SetHardened(bool on)
        {
            Hardened = on;
            MaxHealth = Mathf.Min(255, Mathf.RoundToInt(HealthOf(Kind) * (Alien ? CombatSettings.AlienHealth : on ? CombatSettings.HardenedHealth : 1f)));   // a byte on its way to friends
            if (on && helm == null && GoblinLook.WearsHelm(Kind) && torso != null) helm = Part("Helm", torso, Vector3.zero, GoblinLook.Helm);
            if (helm != null) helm.gameObject.SetActive(on);
        }

        /// <summary>Shoots: a bow or a crossbow.</summary>
        public bool Archer => Kind == GoblinKind.Crossbowman || Kind == GoblinKind.Bowman;
        static int HealthOf(GoblinKind k) => k == GoblinKind.Elite ? CombatSettings.EliteHealth : k == GoblinKind.Bomber ? CombatSettings.BomberHealth : k == GoblinKind.Crossbowman || k == GoblinKind.Bowman ? CombatSettings.BowHealth : k == GoblinKind.Wizard ? CombatSettings.WizardHealth : k == GoblinKind.Brute ? CombatSettings.BruteHealth : k == GoblinKind.BeastMaster ? CombatSettings.BeastMasterHealth : CombatSettings.SpearHealth;

        public const float HalfWidth = 0.3f, Height = 1.75f;
        const float Eps = 0.001f;

        Vector3 velocity, push;
        bool grounded, hunting;
        float nextTaunt;
        float attackCooldown, hurtFlash, fuse = -1f, reload, walkPhase, wanderTimer, lastSeenHurt = -10f;
        Vector3 wanderDir;

        // How it fights (GoblinBrains.cs), and what it remembers of its target.
        GoblinBrain brain;
        GoblinBody body;
        float clock, lastSeenAt;
        // The attack it is in the middle of: seconds since it began (-1: none), and who it is meant for.
        float strikeTime = -1f;
        EnemyStrike blow;
        bool landed, blowSeen;
        WorldPlayer victim;
        bool hasQuarry, exploded;
        WorldPlayer quarry;
        Vector3 lastSeen;
        // Getting unstuck: progress over the last half second, and the sidestep it is taking.
        Vector3 progressFrom, detourDir;
        float progressTime, wantTime, detour, detourMax, detourSide = 1f, lastDetourAt = -10f;
        int detourTries;

        // Living together (GoblinBand.cs).
        /// <summary>What a goblin remembers about its friends and its own plans.</summary>
        public struct SocialState
        {
            public float Until, ShiftUntil, NextSeek, SeekSince, GiveUpUntil, ScaredUntil, CheckAt;
            public bool Sits, Waiting, Scared, WasScared;
            public Vector3 Spot, Look, From;
            public Goblin Friend;
        }
        public GoblinBand Band;
        public SocialState Social;
        /// <summary>Doesn't like to be alone: runs when its last friend falls, and looks for others. Never an elite.</summary>
        public bool Shy { get; set; }
        public bool HasQuarry => hasQuarry;
        public WorldPlayer Quarry => quarry;
        /// <summary>Where it last saw, or was told, you are.</summary>
        public Vector3 LastKnown => lastSeen;
        /// <summary>Its own clock, in seconds.</summary>
        public float Now => clock;
        /// <summary>Poses, shown in every game: sitting by the fire, shouting, waving a hand while it talks, running scared.</summary>
        public bool Sitting { get; private set; }
        public bool Shouting => shout > ShoutTime - 0.55f;
        public bool Gesturing => gesture > 0f;
        /// <summary>Beast master: the spell it is casting calls its wolf (staff up), it is not a shot (staff at you).</summary>
        public bool Summoning { get; set; }
        public bool Scared => Remote ? remoteScared : Social.Scared;
        public byte Pose => (byte)((Sitting ? 8 : 0) | (shout > 0f ? 16 : 0) | (gesture > 0f || Summoning ? 32 : 0) | (Scared ? 64 : 0) | (Shield || backhand && Striking ? 128 : 0));
        const float ShoutTime = 0.9f;
        float shout, gesture, sit, heardAt = -1f, nextWay, nextRoute;
        bool remoteScared;
        WorldPlayer heard;
        Vector3 heardSpot, aim, routeFor;
        readonly List<Vector3Int> route = new List<Vector3Int>();
        int routeAt;

        public GoblinBrain Brain => brain;
        /// <summary>Counters for tests: attacks started, blows that hit, bolts shot, rocks thrown, times it got stuck and sidestepped.</summary>
        public int Swings { get; private set; }
        public int Blows { get; private set; }
        public int Shots { get; private set; }
        public int Rocks { get; private set; }
        public int Unstucks { get; private set; }
        /// <summary>Spearman: seconds until its rock leaves (arm raised), below 0 when not throwing.</summary>
        public float Windup { get; set; } = -1f;
        /// <summary>TNT goblin: crouching and flashing before its charge.</summary>
        public bool Tell { get; set; }
        /// <summary>Wizard: seconds until its spell leaves (staff up), below 0 when not casting.</summary>
        public float Casting { get; set; } = -1f;
        /// <summary>Counter for tests: balls of magic cast.</summary>
        public int Balls { get; private set; }
        /// <summary>A wizard's shield: the next attack does nothing, however hard it is, and breaks it.</summary>
        public bool Shield { get; private set; }
        ShieldBubble bubble;
        Transform model, armL, armR, legL, legR;
        Transform torso, helm;             // the iron of a hardened goblin hangs on its body
        Transform arrow;                   // on the bow while it is drawn
        Transform ball;                    // the brute's: hangs on its chain from the end of the shaft
        Vector3 ballWay = Vector3.down, ballSpin;
        Transform spear, staff, crystal;   // held in the right hand, but parts of their own: they stay level or upright while the arm moves
        float level;                       // the spear: 0 = carried upright, 1 = pointed at you
        float size = 1f;
        /// <summary>How tall it really is (the TNT goblin is small). It walks and fits like the others (Height).</summary>
        public float BodyHeight => Height * size;
        readonly List<Renderer> renderers = new List<Renderer>();
        MaterialPropertyBlock mpb;

        // Tints work by swapping the 1-pixel texture the voxel shader multiplies the vertex colours by.
        static Material sharedMaterial;
        static Texture2D texWhite, texHurt, texFlash;
        internal static Material SharedMaterial => sharedMaterial != null ? sharedMaterial : (sharedMaterial = BoxMesh.WhiteMaterial());

        static Texture2D Pixel(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>One of the blue people of the moon: a goblin's wits in another body, with a laser or an energy sword.</summary>
        public bool Alien { get; private set; }
        static Material glowMaterial;
        static readonly Color Energy = new Color(0.45f, 1f, 0.95f);

        static readonly Color AlienSkin = new Color(0.27f, 0.47f, 0.86f), AlienDark = new Color(0.13f, 0.22f, 0.50f), AlienSuit = new Color(0.70f, 0.72f, 0.80f);

        public static Goblin Spawn(GoblinKind kind, Vector3 feet)
        {
            var go = new GameObject("Goblin " + kind);
            go.transform.position = feet;
            var g = go.AddComponent<Goblin>();
            g.Kind = kind;
            g.Alien = Moon.Contains(feet);   // the same on every game: no message needed
            g.body = GoblinBrain.Body(kind);
            g.brain = GoblinBrain.For(kind);
            g.reload = Random.Range(0.5f, 2f);
            g.progressFrom = feet;
            g.detourSide = Random.value < 0.5f ? 1f : -1f;
            g.Shy = kind != GoblinKind.Elite && kind < GoblinKind.Brute && Random.value < 0.8f;
            g.Build();
            g.SetHardened(!g.Alien && InTierTwo(feet));
            g.Health = g.MaxHealth;
            return g;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); Band?.Remove(this); }

        // ---- looks ------------------------------------------------------------------------------

        Transform Part(string name, Transform parent, Vector3 pos, BoxMesh mesh) => Part(name, parent, pos, mesh.ToMesh(name));

        Transform Part(string name, Transform parent, Vector3 pos, Mesh mesh)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = SharedMaterial;
            renderers.Add(r);
            return t;
        }

        void Build()
        {
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);

            if (Alien) { BuildAlien(); return; }
            size = GoblinLook.Size(Kind);
            var look = GoblinLook.Of(Kind);
            bool wide = Kind == GoblinKind.Brute;
            float hip = wide ? 0.17f : 0.12f, shoulder = wide ? 0.45f : 0.31f, high = wide ? 1.22f : 1.18f;
            legL = Part("LegL", model, new Vector3(-hip, 0.7f, 0f), look.LegL);
            legR = Part("LegR", model, new Vector3(hip, 0.7f, 0f), look.LegR);
            torso = Part("Body", model, Vector3.zero, look.Body);
            armL = Part("ArmL", model, new Vector3(-shoulder, high, 0f), look.ArmL);
            armR = Part("ArmR", model, new Vector3(shoulder, high, 0f), look.ArmR);
            if (wide) ball = Part("Ball", armR, GoblinLook.ChainAt, look.Held);
            if (Kind == GoblinKind.BeastMaster)
            {
                var eyes = new GameObject("Eyes").transform;
                eyes.SetParent(torso, false);
                eyes.gameObject.AddComponent<MeshFilter>().sharedMesh = look.Eyes;
                eyes.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Spark.Glow(GoblinLook.Wild);
            }
            if (Kind == GoblinKind.Warrior) spear = Part("Spear", model, new Vector3(0.31f, 0.68f, 0f), look.Held);
            if (Kind == GoblinKind.Bowman) { arrow = Part("Arrow", armL, Vector3.zero, look.Held); arrow.gameObject.SetActive(false); }
            if (Kind == GoblinKind.Wizard || Kind == GoblinKind.BeastMaster)
            {
                staff = Part("Staff", model, new Vector3(0.31f, 0.83f, 0.35f), look.Held);
                crystal = new GameObject("Crystal").transform;
                crystal.SetParent(staff, false);
                crystal.localPosition = GoblinLook.CrystalAt;
                crystal.gameObject.AddComponent<MeshFilter>().sharedMesh = look.Glow;
                crystal.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Spark.Glow(Hue);
            }
            Paint();
        }

        // Big blue head with black eyes and two feelers, a silver suit, and a weapon that shines in the dark.
        void BuildAlien()
        {
            var legs = new BoxMesh();
            legs.Add(new Vector3(-0.1f, -0.7f, -0.1f), new Vector3(0.1f, 0f, 0.1f), AlienDark);
            legL = Part("LegL", model, new Vector3(-0.12f, 0.7f, 0f), legs);
            legR = Part("LegR", model, new Vector3(0.12f, 0.7f, 0f), legs);
            Color skin = AlienSkin, deep = AlienDark, suit = AlienSuit, black = new Color(0.03f, 0.03f, 0.07f);
            var body = new BoxMesh();
            body.Add(new Vector3(-0.20f, 0.68f, -0.12f), new Vector3(0.20f, 1.16f, 0.12f), suit);
            body.Add(new Vector3(-0.21f, 0.90f, -0.13f), new Vector3(0.21f, 0.96f, 0.13f), deep);
            body.Add(new Vector3(-0.07f, 1.12f, -0.07f), new Vector3(0.07f, 1.24f, 0.07f), skin);
            body.Add(new Vector3(-0.17f, 1.22f, -0.17f), new Vector3(0.17f, 1.40f, 0.18f), skin);
            body.Add(new Vector3(-0.26f, 1.38f, -0.25f), new Vector3(0.26f, 1.78f, 0.22f), skin);
            body.Add(new Vector3(-0.21f, 1.78f, -0.20f), new Vector3(0.21f, 1.85f, 0.16f), skin);
            foreach (int s in new[] { -1, 1 })
            {
                body.Add(new Vector3(s * 0.135f - 0.085f, 1.44f, 0.20f), new Vector3(s * 0.135f + 0.085f, 1.62f, 0.232f), black);
                body.Add(new Vector3(s * 0.12f - 0.03f, 1.56f, 0.232f), new Vector3(s * 0.12f + 0.03f, 1.60f, 0.24f), new Color(0.85f, 0.95f, 1f));
                body.Add(new Vector3(s * 0.13f - 0.015f, 1.84f, -0.03f), new Vector3(s * 0.13f + 0.015f, 2.02f, 0f), deep);
            }
            body.Add(new Vector3(-0.05f, 1.28f, 0.18f), new Vector3(0.05f, 1.30f, 0.19f), deep);
            var torso = Part("Body", model, Vector3.zero, body);
            var bulbs = new BoxMesh();
            foreach (int s in new[] { -1, 1 }) bulbs.Add(new Vector3(s * 0.13f - 0.04f, 2.00f, -0.055f), new Vector3(s * 0.13f + 0.04f, 2.08f, 0.025f), Color.white, false);
            Glow("Bulbs", torso, bulbs);

            var arm = new BoxMesh();
            arm.Add(new Vector3(-0.055f, -0.5f, -0.055f), new Vector3(0.055f, 0f, 0.055f), skin);
            armL = Part("ArmL", model, new Vector3(-0.26f, 1.12f, 0f), arm);
            var right = new BoxMesh();
            var beam = new BoxMesh();
            right.Add(new Vector3(-0.055f, -0.5f, -0.055f), new Vector3(0.055f, 0f, 0.055f), skin);
            if (Archer)   // laser gun
            {
                right.Add(new Vector3(-0.045f, -0.56f, -0.06f), new Vector3(0.045f, -0.44f, 0.34f), new Color(0.78f, 0.80f, 0.86f));
                right.Add(new Vector3(-0.03f, -0.66f, -0.02f), new Vector3(0.03f, -0.54f, 0.06f), deep);
                beam.Add(new Vector3(-0.055f, -0.57f, 0.10f), new Vector3(0.055f, -0.43f, 0.16f), Color.white, false);
                beam.Add(new Vector3(-0.03f, -0.53f, 0.34f), new Vector3(0.03f, -0.47f, 0.40f), Color.white, false);
            }
            else   // energy sword
            {
                right.Add(new Vector3(-0.035f, -0.55f, -0.05f), new Vector3(0.035f, -0.45f, 0.17f), deep);
                right.Add(new Vector3(-0.09f, -0.53f, 0.14f), new Vector3(0.09f, -0.47f, 0.19f), new Color(0.78f, 0.80f, 0.86f));
                beam.Add(new Vector3(-0.03f, -0.53f, 0.19f), new Vector3(0.03f, -0.47f, Kind == GoblinKind.Elite ? 1.05f : 0.86f), Color.white, false);
            }
            armR = Part("ArmR", model, new Vector3(0.26f, 1.12f, 0f), right);
            Glow("Energy", armR, beam);
            Paint();
        }

        static void Glow(string name, Transform parent, BoxMesh mesh)
        {
            if (glowMaterial == null) glowMaterial = new Material(Resources.Load<Shader>("Glow")) { color = Energy };
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(name);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = glowMaterial;
        }

        void Paint()
        {
            mpb = new MaterialPropertyBlock();
            if (texWhite == null) { texWhite = Pixel(Color.white); texHurt = Pixel(new Color(1f, 0.3f, 0.3f)); texFlash = Pixel(new Color(1f, 0.55f, 0.2f)); }
        }

        /// <summary>For pictures: switches its wits off and holds a pose. casting: seconds until its spell leaves, below 0 for none.</summary>
        internal void HoldPose(bool walking = false, bool hunt = false, bool striking = false, float casting = -1f, float lift = 1f, bool second = false)
        {
            enabled = false;
            hunting = hunt;
            if (striking) { blow = CombatSettings.Of(Kind); strikeTime = blow.Windup * lift; }   // the moment the blow lands
            if (second) { Animate(1f / 60f, false); Backhand(); strikeTime = blow.Windup * lift; }
            for (int i = 0; i < 40; i++) { Casting = casting; Animate(1f / 60f, walking); }
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------------
        // The host runs every goblin. A joined game has mirrors (Remote): they are drawn where the host says, between its
        // updates (Interp), with the host's walk, attacks, fuse and health; hits on them are sent to the host.

        /// <summary>The host's number for this goblin (0 until it is first sent to a friend).</summary>
        public int NetId;
        /// <summary>A joined game's copy of a goblin the host runs.</summary>
        public bool Remote { get; private set; }
        Interp path;
        bool remoteWalking, remoteSwing, remoteCall;
        bool remoteBackhand;
        double remoteBackhandAt = -1;
        double remoteStrikeAt = -1;   // the host time an attack began that is not shown yet

        /// <summary>For the host's updates: walking, in the middle of an attack, hunting someone; the fuse (-1 when none).</summary>
        public bool Walking { get; private set; }
        public bool Swinging => Remote ? remoteSwing : Striking || Casting >= 0f;
        /// <summary>From the start of the wind-up until it has recovered.</summary>
        public bool Striking => strikeTime >= 0f;
        public bool WindingUp => Striking && strikeTime < blow.Windup;
        /// <summary>The brute: in the second of two swings.</summary>
        public bool SecondSwing => backhand && Striking;
        /// <summary>The last moment before the brute's first blow lands: it strides into it (CombatSettings.BruteStep).</summary>
        public bool Striding => Kind == GoblinKind.Brute && !backhand && WindingUp && strikeTime >= blow.Windup - CombatSettings.BruteStepTime;
        /// <summary>Seconds until its blow lands, or -1 (tests).</summary>
        internal float ContactIn => WindingUp ? blow.Windup - strikeTime : -1f;
        /// <summary>Seconds after the blow in which it does nothing else.</summary>
        float RecoverTime => Kind == GoblinKind.Brute ? 0.8f : Kind == GoblinKind.Elite ? 0.45f : 0.22f;
        public bool Hunting => hunting;
        /// <summary>It is after somebody, or looking for them. Until then it notices people this far away.</summary>
        public bool Aware => hunting || hasQuarry;
        public float NoticeRange => body.Notice;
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
        public void ApplyRemote(double t, Vector3 feet, float yaw, bool walking, bool swinging, bool hunt, int health, float fuseLeft, byte pose = 0, bool? hardened = null)
        {
            if (hardened.HasValue && hardened.Value != Hardened) SetHardened(hardened.Value);
            path.Add(t, feet, yaw);
            Sitting = (pose & 8) != 0;
            if ((pose & 16) != 0 && shout <= 0f) Shout();
            if (Kind == GoblinKind.BeastMaster) remoteCall = (pose & 32) != 0;
            else if ((pose & 32) != 0 && gesture <= 0f) Gesture(false);
            remoteScared = (pose & 64) != 0;
            if (Kind != GoblinKind.Brute) SetShield((pose & 128) != 0, null);
            else { bool second = (pose & 128) != 0; if (second && !remoteBackhand) remoteBackhandAt = t; remoteBackhand = second; }
            remoteWalking = walking;
            if (swinging && !remoteSwing) remoteStrikeAt = t;   // shown when this game gets to that moment, as the hit is
            remoteSwing = swinging;
            if (hunt && !hunting && Time.time >= nextTaunt) { nextTaunt = Time.time + 32f; SoundManager.Instance?.Spotted(this); }
            hunting = hunt;
            if (health < Health) { hurtFlash = 0.25f; lastSeenHurt = Time.time; }
            Health = health;
            fuse = fuseLeft;
        }

        /// <summary>A joined game: the host says this goblin was hit (sound and red flash; dying is RemoteDie).</summary>
        public void RemoteHurt() { hurtFlash = 0.25f; lastSeenHurt = Time.time; Sfx.GoblinHurt(transform.position + Vector3.up); Splat(false); }

        /// <summary>Bits fly off it: red, or an alien's own colour.</summary>
        public void Splat(bool dead) => HitSplat.Show(transform.position + Vector3.up * BodyHeight * 0.6f, Alien ? AlienSkin : HitSplat.Red, dead);

        void UpdateRemote()
        {
            float dt = Time.deltaTime;
            hurtFlash -= dt; shout -= dt; gesture -= dt; clock += dt;
            if (strikeTime >= 0f && (strikeTime += dt) > blow.Windup + RecoverTime) strikeTime = -1f;
            if (remoteStrikeAt >= 0 && NetClient.RenderTime >= remoteStrikeAt)
            {
                remoteStrikeAt = -1;
                if (Kind == GoblinKind.Wizard) { Casting = WizardBrain.Defaults.Windup; MagicSound.Cast(transform.position + Vector3.up * 1.4f); }
                else if (Kind == GoblinKind.BeastMaster) { Summoning = remoteCall; Casting = Summoning ? BeastMasterBrain.Defaults.CallWindup : BeastMasterBrain.Defaults.ShotWindup; MagicSound.Cast(transform.position + Vector3.up * 1.4f); }
                else { blow = CombatSettings.Of(Kind); strikeTime = 0f; landed = moaned = backhand = false; if (!Alien && !Archer) Sfx.GoblinWindup(transform.position + Vector3.up, Kind); }
            }
            if (remoteBackhandAt >= 0 && NetClient.RenderTime >= remoteBackhandAt) { remoteBackhandAt = -1; Backhand(); }
            Effort();
            if (!Archer && strikeTime >= blow?.Windup - 0.1f && !landed) { landed = true; Sfx.Swish(transform.position + Vector3.up); }
            if (Casting >= 0f && (Casting -= dt) < 0f) Summoning = false;
            path.Sample(NetClient.RenderTime, out var p, out float yaw);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            Animate(dt, remoteWalking);
        }

        bool moaned;
        /// <summary>The brute moans as it heaves the ball over, and the ball hits the floor.</summary>
        void Effort()
        {
            if (Kind != GoblinKind.Brute || strikeTime < 0f) return;
            if (!moaned && strikeTime >= blow.Windup - 0.38f) { moaned = true; thumped = false; BruteSound.Moan(transform.position + Vector3.up * 2f); }
            if (!thumped && !backhand && strikeTime >= blow.Windup)
            {
                thumped = true;
                Vector3 at = transform.position + transform.forward * 1.7f;
                BruteSound.Thud(at);
                for (int i = 0; i < 10; i++) Spark.At(at + Vector3.up * 0.1f, Quaternion.Euler(0f, i * 36f, 0f) * new Vector3(0f, 1.2f, 2.2f), new Color(0.45f, 0.42f, 0.38f), Random.Range(0.07f, 0.15f), 0.4f);
            }
        }
        bool thumped = true;

        // ---- being hit --------------------------------------------------------------------------

        /// <summary>Hit by a player (on the host for a friend's hit, see BlockInteraction.RunRemote). Returns true if it died.</summary>
        public bool Hurt(int amount, Vector3 knock)
        {
            if (Health <= 0 || Remote) return false;
            if (Shield && amount > 0)
            {
                // The shield takes all of it: no damage, no push, a burning fuse keeps burning.
                SetShield(false, null);
                lastSeenHurt = Time.time;
                NoticeHit();
                return false;
            }
            Health -= amount;
            if (Health > 0) Sfx.GoblinHurt(transform.position + Vector3.up); else Sfx.GoblinDie(transform.position + Vector3.up);
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (amount > 1) Splat(Health <= 0);   // not for the slow burn of lava
            hurtFlash = 0.25f;
            lastSeenHurt = Time.time;
            // A goblin in the middle of its blow is not thrown back much, and an elite never is.
            float give = Kind == GoblinKind.Brute ? CombatSettings.BruteFooting : Kind == GoblinKind.Elite ? (WindingUp ? 0.1f : CombatSettings.EliteFooting) : WindingUp && Kind == GoblinKind.Warrior ? CombatSettings.SpearFooting : CombatSettings.GoblinFooting;
            push = new Vector3(knock.x, 0f, knock.z) * give;
            velocity.y = Mathf.Max(velocity.y, knock.y * give);
            if (Kind == GoblinKind.Bomber && fuse >= 0f) fuse = -1f;   // knocked out of its fuse
            brain?.OnHurt(this);
            if (Health > 0) { NoticeHit(); return false; }
            OnDefeat?.Invoke();
            DropLoot();
            Destroy(gameObject);
            return true;
        }

        /// <summary>Hit by someone it had not noticed: it knows now, and so do its friends.</summary>
        void NoticeHit()
        {
            if (hasQuarry || Band == null) return;
            WorldPlayer near = default; float best = 30f * 30f; bool any = false;
            foreach (var who in WorldPlayers.All())
            {
                float d = (who.Feet - transform.position).sqrMagnitude;
                if (!who.Ignored && d < best) { best = d; near = who; any = true; }
            }
            if (any) Hear(near, near.Feet, 0f);
        }

        /// <summary>A wizard's shield closes round it. It stays until an attack breaks it.</summary>
        public void GiveShield(Goblin wizard) { if (!Remote && Health > 0) SetShield(true, wizard); }

        void SetShield(bool on, Goblin wizard)
        {
            if (on == Shield) return;
            Shield = on;
            if (!on) { if (bubble != null) bubble.Break(); bubble = null; return; }
            bubble = ShieldBubble.On(this);
            Vector3 middle = transform.position + Vector3.up * BodyHeight * 0.55f;
            MagicSound.Shield(middle);
            if (wizard == null)
            {
                // A joined game is not told who cast it: the nearest wizard, if there is one in sight.
                float best = 20f * 20f;
                foreach (var g in All)
                    if (g != this && g.Kind == GoblinKind.Wizard && (g.transform.position - transform.position).sqrMagnitude < best) { best = (g.transform.position - transform.position).sqrMagnitude; wizard = g; }
            }
            if (wizard != null && wizard.crystal != null) Spark.Stream(wizard.crystal.position, middle);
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
                case GoblinKind.Crossbowman: case GoblinKind.Bowman:
                    loot.Add(ItemStack.Of(ItemId.Stick, Random.Range(1, 3)));
                    if (r < 0.15f) loot.Add(ItemStack.Of(ItemId.CopperIngot, 1));
                    break;
                case GoblinKind.Elite:
                    loot.Add(ItemStack.Of(ItemId.IronIngot, Random.Range(1, 3)));
                    if (r < 0.10f) loot.Add(ItemStack.Of(ItemId.Ruby, 1));
                    break;
                case GoblinKind.Brute:
                    loot.Add(ItemStack.Of(ItemId.IronIngot, Random.Range(2, 5)));
                    loot.Add(ItemStack.Of(ItemId.GoldCoin, Random.Range(1, 4)));
                    if (r < 0.2f) loot.Add(ItemStack.Of(ItemId.Ruby, 1));
                    break;
                case GoblinKind.BeastMaster:
                    loot.Add(ItemStack.Of(ItemId.GoldCoin, Random.Range(1, 3)));
                    loot.Add(ItemStack.Of(ItemId.RawMeat, Random.Range(1, 3)));
                    break;
                case GoblinKind.Wizard:
                    loot.Add(ItemStack.Of(ItemId.Stick, Random.Range(1, 3)));
                    if (r < 0.25f) loot.Add(ItemStack.Of(ItemId.CopperIngot, 1));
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
            if (Remote && MenuScenes.Running) { UpdateRemote(); return; }   // on stage behind the title menu
            if (gm == null || world == null || !gm.InGame) return;
            if (Remote) { UpdateRemote(); return; }
            if (gm.Paused && !Net.Online) return;   // a host's pause menu does not stop the friends' world
            // Sleeping distant guards keep their identity without simulating or loading terrain.
            var players = WorldPlayers.All();
            if (SiteGuard)
            {
                float near = WorldPlayers.Nearest(players, transform.position);
                if (Buried && model.gameObject.activeSelf != near <= 64f) model.gameObject.SetActive(near <= 64f);   // not drawn through the rock either
                if (near > 64f) return;
            }
            Step(world, players, Mathf.Min(Time.deltaTime, 0.05f));
        }

        /// <summary>
        /// One update of a goblin this game runs (single player or host): look for a target, let the brain decide, walk.
        /// Update calls it with every player; tests call it straight with made-up players and a fixed time step.
        /// </summary>
        public void Step(VoxelWorld world, List<WorldPlayer> players, float dt)
        {
            if (exploded) return;
            attackCooldown -= dt; reload -= dt; hurtFlash -= dt; clock += dt; shout -= dt; gesture -= dt;
            Sitting = false;

            // The nearest player it can see: the host's own or a joined friend (Net/WorldPlayers.cs).
            Vector3 me = transform.position;
            // Once it has a target it keeps seeing further, so a bowman can back away without losing you.
            bool spotted = !hunting;
            bool aware = Aware;
            float range = aware ? body.Pursuit : body.Notice;
            var prey = default(WorldPlayer);
            float best = range * range;
            hunting = false;
            foreach (var who in players)
            {
                if (who.Ignored) continue;
                float sq = (who.Feet - me).sqrMagnitude;
                if (!aware && sq > range * range * who.SeenFrom * who.SeenFrom) continue;   // sneaking up on it
                if (sq > best || !CanSee(world, me + Vector3.up * 1.45f, who.Eye)) continue;
                prey = who; best = sq; hunting = true;
            }
            if (hunting) { quarry = prey; lastSeen = prey.Feet; lastSeenAt = clock; hasQuarry = true; }
            else if (hasQuarry && !Social.Scared && clock - lastSeenAt > body.Memory) { hasQuarry = false; brain.Reset(this); route.Clear(); }
            // A friend's shout has sunk in.
            if (heardAt >= 0f && clock >= heardAt)
            {
                heardAt = -1f;
                if (!hasQuarry) { quarry = heard; lastSeen = heardSpot; lastSeenAt = clock + Mathf.Min(Vector3.Distance(heardSpot, me) / 2.2f, 14f); hasQuarry = true; }
            }
            if (spotted && hunting && Time.time >= nextTaunt)
            {
                nextTaunt = Time.time + 32f;
                SoundManager.Instance?.Spotted(this);
                if (Band == null) GoblinBand.Call(world, this, GoblinBand.GuardEarshot, true);   // a structure's guards wake each other
            }

            Vector3 wish = Vector3.zero;
            bool careful = true;
            float speed = body.Speed;
            Vector3 face = default;

            if (!hasQuarry && Band != null)
            {
                wish = Band.Calm(world, this, me, out float pace, out face);
                if (wish != Vector3.zero) face = default;
                speed = pace;
            }
            else if (!hasQuarry)
            {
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
                // Hunting it, or going to where it last saw you.
                Vector3 to = lastSeen - me; to.y = 0f;
                float dist = to.magnitude;
                Vector3 forward = transform.forward; forward.y = 0f;
                Vector3 dir = dist > 0.01f ? to / dist : forward.normalized;
                var sense = new GoblinSense
                {
                    Sees = hunting, Prey = quarry, Target = lastSeen, Dir = dir, Dist = dist, Rise = lastSeen.y - me.y,
                    Health = Health / (float)MaxHealth, Now = clock,
                };
                var intent = new GoblinIntent();
                brain.Think(this, sense, ref intent, dt);
                if (exploded) return;
                wish = intent.Wish;
                careful = intent.Careful;
                if (Band != null) wish = Band.Fight(world, this, sense, wish, ref careful);
                if (Social.Scared && wish.sqrMagnitude > 0.01f) dir = wish.normalized;   // turns its back and runs
                // In the last moment before a blow it no longer turns after you: a step aside can save you.
                bool committed = Striking && strikeTime > blow.Windup * 0.65f && strikeTime < blow.Windup + 0.1f && !Archer;
                if (dist > 0.01f && !committed) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * dt);
            }
            StrikeStep(world, players, dt);
            wish = Steer(world, me, wish, careful, dt);
            if (!hasQuarry && wish.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wish), 4f * dt);
            else if (!hasQuarry && face != default)
            {
                face.y = 0f;
                if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 4f * dt);
            }

            // Physics, the same rules as the player: gravity, block collision, swim in water.
            bool inLiquid = BlockInfo.IsLiquid(world.GetBlock(Mathf.FloorToInt(me.x), Mathf.FloorToInt(me.y + 0.3f), Mathf.FloorToInt(me.z)));
            velocity.x = wish.x * speed * (inLiquid ? 0.5f : 1f) + push.x;
            velocity.z = wish.z * speed * (inLiquid ? 0.5f : 1f) + push.z;
            push = Vector3.MoveTowards(push, Vector3.zero, 18f * dt);
            if (inLiquid) velocity.y = Mathf.Max(velocity.y - 9f * dt, -2f) + (wish.sqrMagnitude > 0f ? 12f * dt : 0f);
            else velocity.y = Mathf.Max(velocity.y - Moon.GravityAt(me) * dt, -50f);

            // Hop up single blocks in the way.
            if (grounded && wish.sqrMagnitude > 0.01f)
            {
                float rise = RiseAhead(world, me, me + wish.normalized * (HalfWidth + 0.35f));
                if (rise > HalfBlocks.Height + 0.1f && rise < HopHeight)   // half a block it just walks up (MoveAxis)
                    velocity.y = Alien ? 4.2f : 8.6f;
            }
            Move(world, velocity * dt);
            if (world.GetBlock(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y + 0.2f), Mathf.FloorToInt(transform.position.z)) == BlockType.Lava)
                Hurt(1, Vector3.zero);

            Walking = wish.sqrMagnitude > 0.01f;
            Animate(dt, Walking);
        }

        /// <summary>
        /// Keeps the walk sensible: if it has been pushing against something for half a second without getting anywhere
        /// (a wall too high to hop, a corner) it sidesteps for a moment; it never walks into lava or fire; and careful moves
        /// (backing off, strafing, circling, wandering) don't step off a drop of 3 blocks or more.
        /// </summary>
        Vector3 Steer(VoxelWorld world, Vector3 me, Vector3 wish, bool careful, float dt)
        {
            float want = wish.magnitude;
            progressTime += dt;
            if (want > 0.3f) wantTime += dt;
            if (progressTime >= 0.5f)
            {
                Vector3 moved = me - progressFrom; moved.y = 0f;
                if (wantTime >= 0.4f && moved.magnitude < 0.2f && detourMax <= 0f && push.sqrMagnitude < 1f)
                {
                    // Along a long wall it keeps going the same way; after a few tries the same way (a dead end), or once
                    // it has been free for a while, it picks the other side.
                    if (clock - lastDetourAt > 2.5f || detourTries >= 3) { detourSide = -detourSide; detourTries = 0; }
                    detourTries++;
                    lastDetourAt = clock;
                    detourDir = new Vector3(wish.z, 0f, -wish.x).normalized * detourSide;
                    detour = 0.8f;
                    detourMax = 3f;
                    Unstucks++;
                    brain?.OnStuck(this);
                }
                progressFrom = me; progressTime = 0f; wantTime = 0f;
            }
            // The sidestep lasts at least 0.8 s, and goes on (up to 3 s) while the way it wants to go is still walled
            // off: otherwise it slides straight back along the wall to where it got stuck.
            if (detourMax > 0f && want > 0.01f)
            {
                detour -= dt; detourMax -= dt;
                if (detour <= 0f && !Walled(world, me, wish)) detourMax = 0f;
                else wish = (detourDir + wish / want * 0.25f).normalized * Mathf.Max(want, 0.8f);
            }
            else detourMax = 0f;
            if (wish.sqrMagnitude < 0.0001f || SafeStep(world, me, wish, careful)) return wish;
            for (int k = 0; k < 4; k++)
            {
                var turned = Quaternion.Euler(0f, (k < 2 ? 60f : 110f) * (k % 2 == 0 ? detourSide : -detourSide), 0f) * wish;
                if (SafeStep(world, me, turned, careful)) return turned;
            }
            return Vector3.zero;
        }

        /// <summary>A block it can't hop just ahead in this direction (head height, or a step with no room above).</summary>
        static bool Walled(VoxelWorld world, Vector3 me, Vector3 wish)
        {
            return RiseAhead(world, me, me + wish.normalized * (HalfWidth + 0.45f)) >= HopHeight;
        }

        const float HopHeight = 1.1f;

        /// <summary>How much higher than its feet the first place is where its body fits over there: 0 on level ground, 0.5 at a half block, 99 behind a wall.</summary>
        static float RiseAhead(VoxelWorld world, Vector3 me, Vector3 ahead)
        {
            int ax = Mathf.FloorToInt(ahead.x), az = Mathf.FloorToInt(ahead.z);
            float feet = me.y;
            for (int tries = 0; tries < 4; tries++)
            {
                float top = feet;
                for (int y = Mathf.FloorToInt(feet + 0.05f); y <= Mathf.FloorToInt(feet + Height) && top == feet; y++)
                {
                    var b = world.GetBlock(ax, y, az);
                    if (HalfBlocks.Blocks(b, y, feet + 0.05f)) top = y + HalfBlocks.Fill(b);
                }
                if (top == feet) return feet - me.y;
                feet = top;
            }
            return 99f;
        }

        static bool Hazard(BlockType b) => b == BlockType.Lava || b == BlockType.Fire;

        static bool SafeStep(VoxelWorld world, Vector3 me, Vector3 wish, bool careful)
        {
            Vector3 ahead = me + wish.normalized * (HalfWidth + 0.4f);
            int ax = Mathf.FloorToInt(ahead.x), az = Mathf.FloorToInt(ahead.z), ay = Mathf.FloorToInt(me.y + 0.1f);
            if (Hazard(world.GetBlock(ax, ay, az)) || Hazard(world.GetBlock(ax, ay - 1, az)) || Hazard(world.GetBlock(ax, ay + 1, az))) return false;
            if (!careful) return true;
            for (int y = ay; y >= ay - 3; y--)
            {
                var b = world.GetBlock(ax, y, az);
                if (BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b)) return !Hazard(b);
            }
            return false;   // 3 blocks or more straight down
        }

        // ---- what a brain can do (GoblinBrains.cs) -------------------------------------------------

        /// <summary>
        /// Begins an attack if the target is close enough and the last one has cooled down (True). It lands after the wind-up,
        /// if the target is still in reach and in front of it (StrikeStep).
        /// </summary>
        public bool Strike(in GoblinSense s, EnemyStrike with)
        {
            if (Striking || !s.Sees || s.Dist >= with.Start || Mathf.Abs(s.Rise) >= 1.6f || attackCooldown > 0f) return false;
            if (Band != null && !Band.MayStrike()) return false;
            attackCooldown = with.Every;
            Begin(s, with);
            again = Kind == GoblinKind.Brute && Random.value < CombatSettings.BruteAgain;
            if (!Alien) Sfx.GoblinWindup(transform.position + Vector3.up, Kind);
            Swings++;
            return true;
        }

        /// <summary>Lifts the bow and aims if it is loaded; the bolt leaves when the wind-up ends, if it still sees you.</summary>
        public bool Shoot(in GoblinSense s, EnemyStrike with)
        {
            if (Striking || reload > 0f || !s.Sees) return false;
            reload = with.Every;
            Begin(s, with);
            return true;
        }

        void Begin(in GoblinSense s, EnemyStrike with) { blow = with; victim = s.Prey; strikeTime = 0f; landed = false; blowSeen = false; moaned = false; backhand = false; }

        /// <summary>The brute's second swing, from the side, right after the first (CombatSettings.BruteAgain).</summary>
        bool backhand, again;
        Quaternion swungTo;
        /// <summary>Second swings begun (tests).</summary>
        public int Backhands { get; private set; }
        void Backhand()
        {
            blow = CombatSettings.BruteBackhand;
            strikeTime = 0f;
            landed = blowSeen = moaned = false;
            backhand = true;
            swungTo = armR.localRotation;
            Backhands++;
        }

        /// <summary>The attack in progress: swish, land, recover.</summary>
        void StrikeStep(VoxelWorld world, List<WorldPlayer> players, float dt)
        {
            if (strikeTime < 0f) return;
            strikeTime += dt;
            Effort();
            if (!Archer && !blowSeen && strikeTime >= blow.Windup - 0.12f)
            {
                blowSeen = true;
                Sfx.Swish(transform.position + Vector3.up);
                if (spear != null) push += transform.forward * 3.5f;   // the spearman steps into its thrust
            }
            if (!landed && strikeTime >= blow.Windup)
            {
                landed = true;
                foreach (var who in players)
                    if (Kind == GoblinKind.Brute) { if (!who.Ignored) Land(world, who); }   // whoever stands there
                    else if (who.Remote == victim.Remote) { if (!who.Ignored) Land(world, who); break; }
            }
            if (Kind == GoblinKind.Brute && landed && again && !backhand && strikeTime > blow.Windup + CombatSettings.BruteAgainAfter)
            {
                again = false;
                foreach (var who in players)
                {
                    if (who.Remote != victim.Remote || who.Ignored) continue;
                    if ((who.Feet - transform.position).magnitude < CombatSettings.BruteBackhand.Start) { Backhand(); attackCooldown = blow.Every; }
                    break;
                }
            }
            if (strikeTime > blow.Windup + RecoverTime) strikeTime = -1f;
        }

        void Land(VoxelWorld world, WorldPlayer who)
        {
            Vector3 me = transform.position, to = who.Feet - me;
            if (!CanSee(world, me + Vector3.up * 1.45f, who.Eye)) return;
            if (Archer) { FireBolt(who); return; }
            float rise = to.y; to.y = 0f;
            if (to.magnitude > blow.Reach || Mathf.Abs(rise) >= 1.8f) return;
            if (to.sqrMagnitude > 0.3f && Vector3.Dot(to.normalized, transform.forward) < 0.7f) return;
            if (WorldPlayers.Hit(who, Hard(blow.Damage), me, blow.Push, 0f, blow.Windup, blow.Pierce)) Blows++;
        }

        void FireBolt(WorldPlayer who)
        {
            Vector3 flat = who.Feet - transform.position; flat.y = 0f;
            Vector3 from = transform.position + Vector3.up * 1.3f + flat.normalized * 0.4f;
            Vector3 way = who.Feet + Vector3.up * 1.2f - from;
            if (Alien) { Bolt.Fire(from, way.normalized * 30f, Hard(blow.Damage)); Sfx.Laser(from); }   // straight and fast, and you see it coming
            else Bolt.Fire(from, (way + Vector3.up * way.magnitude * 0.04f).normalized * 24f, Hard(blow.Damage));   // a little lob against gravity
            Shots++;
        }

        /// <summary>Throws a rock in an arc at where the target stands now (no leading: step aside and it misses).</summary>
        public void ThrowRock(in GoblinSense s, float flatSpeed, int damage)
        {
            Vector3 from = transform.position + Vector3.up * 1.5f + s.Dir * 0.35f;
            Vector3 to = s.Prey.Feet + Vector3.up * 1f;
            Vector3 flat = to - from; flat.y = 0f;
            float t = Mathf.Max(0.2f, flat.magnitude / flatSpeed);
            Vector3 v = flat / t;
            v.y = (to.y - from.y) / t + 0.5f * Bolt.RockGravity * t;
            Bolt.Throw(from, v, Hard(damage));
            Rocks++;
        }

        /// <summary>The wizard's ball: slow and straight at where the target is now. It hurts a little and slows for 'slow' seconds.</summary>
        public void CastBall(in GoblinSense s, float speed, int damage, float slow)
        {
            Vector3 from = transform.position + Vector3.up * 1.4f + s.Dir * 0.5f;
            Bolt.Cast(from, (s.Prey.Feet + Vector3.up * 1.1f - from).normalized * speed, Hard(damage), slow, Kind == GoblinKind.BeastMaster ? BoltKind.Hex : BoltKind.Magic);
            Balls++;
        }

        /// <summary>The colour of its magic.</summary>
        Color Hue => Kind == GoblinKind.BeastMaster ? GoblinLook.Wild : GoblinLook.Magic;

        public void LightFuse(float seconds) => fuse = seconds;
        public void PutOutFuse() => fuse = -1f;
        /// <summary>Burns the fuse down; true when it has run out.</summary>
        public bool BurnFuse(float dt) { if (fuse < 0f) return false; fuse -= dt; return fuse <= 0f; }

        int GetInstanceHash() => GetHashCode() & 7;

        // ---- what a band can do (GoblinBand.cs) ----------------------------------------------------

        /// <summary>A friend saw someone there. Known at once if it is already hunting, otherwise after a moment.</summary>
        public void Hear(WorldPlayer who, Vector3 spot, float after)
        {
            if (Remote || hunting) return;
            // Long enough to walk there before it forgets.
            float walk = Mathf.Min(Vector3.Distance(spot, transform.position) / 2.2f, 14f);
            if (hasQuarry) { quarry = who; lastSeen = spot; lastSeenAt = clock + walk; return; }
            heard = who; heardSpot = spot;
            if (heardAt < 0f) heardAt = clock + after;
        }

        /// <summary>Arms up, calling the others.</summary>
        public void Shout() { shout = ShoutTime; Sfx.GoblinGrowl(transform.position + Vector3.up); }
        /// <summary>A yelp as it turns to run.</summary>
        public void Yelp() => Sfx.GoblinHurt(transform.position + Vector3.up);
        /// <summary>Waves a hand while it talks by the fire.</summary>
        public void Gesture(bool aloud) { gesture = 1.3f; if (aloud) Sfx.GoblinMutter(transform.position + Vector3.up); }
        public void Sit() => Sitting = true;

        /// <summary>
        /// The way to walk to get there: straight if nothing is in between, otherwise along a route round it (GoblinPath).
        /// Zero once it is within 'within' blocks, or as near as it can get.
        /// </summary>
        public Vector3 Go(VoxelWorld world, Vector3 to, float within)
        {
            Vector3 me = transform.position;
            Vector3 flat = to - me; flat.y = 0f;
            if (flat.magnitude < within && Mathf.Abs(to.y - me.y) < 2f) return Vector3.zero;
            if (clock >= nextWay)
            {
                nextWay = clock + 0.15f;
                if (flat.magnitude < 20f && GoblinPath.Straight(world, me, to)) { route.Clear(); aim = to; }
                else
                {
                    if ((route.Count == 0 || (routeFor - to).sqrMagnitude > 4f || clock > nextRoute + 4f) && clock >= nextRoute && GoblinPath.MaySearch())
                    {
                        nextRoute = clock + Random.Range(0.8f, 1.2f);
                        routeFor = to;
                        routeAt = 0;
                        GoblinPath.Find(world, me, to, 1800, route);
                    }
                    if (route.Count == 0) aim = to;
                    else
                    {
                        for (int k = Mathf.Min(routeAt + 7, route.Count - 1); k > routeAt; k--)
                            if (GoblinPath.Straight(world, me, GoblinPath.Feet(route[k]))) { routeAt = k; break; }
                        aim = GoblinPath.Feet(route[routeAt]);
                    }
                }
            }
            if (route.Count > 0)
            {
                aim = GoblinPath.Feet(route[routeAt]);
                Vector3 step = aim - me; step.y = 0f;
                if (step.magnitude < 0.3f)
                {
                    if (routeAt < route.Count - 1) aim = GoblinPath.Feet(route[++routeAt]);
                    else return Vector3.zero;             // the end of the route is as near as it gets
                }
            }
            Vector3 way = aim - me; way.y = 0f;
            return way.sqrMagnitude > 0.0025f ? way.normalized : Vector3.zero;
        }

        /// <summary>A clear line between two points.</summary>
        public static bool Sees(VoxelWorld world, Vector3 a, Vector3 b) => CanSee(world, a, b);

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
        public void Explode()
        {
            if (exploded) return;
            exploded = true;
            Vector3 centre = transform.position + Vector3.up * 0.8f;
            foreach (var who in WorldPlayers.All())
            {
                float d = Vector3.Distance(centre, who.Feet + Vector3.up * 0.9f);
                if (d < 5f) WorldPlayers.Hit(who, Mathf.Max(1, Mathf.RoundToInt(CombatSettings.TntDamage * Might * (1f - d / 5f))), centre, 11f);
            }
            OnDefeat?.Invoke();
            Blast.Show(centre);
            NetServer.Instance?.MobEvent(MobEv.Blast, NetId, centre, Vector3.zero);
            Destroy(gameObject);
        }

        void Animate(float dt, bool walking)
        {
            if (walking) walkPhase += dt * (Kind == GoblinKind.Brute ? 5.2f : 9f);
            float stride = walking ? Mathf.Sin(walkPhase) * (Kind == GoblinKind.Wizard || Kind == GoblinKind.BeastMaster ? 17f : Kind == GoblinKind.Brute ? 26f : 35f) : 0f;   // the old one shuffles
            legL.localRotation = Quaternion.Euler(stride, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            // The wounded spearman's throw: left arm right up and back while it aims (Windup), the rock leaves at 0.
            armL.localRotation = Quaternion.Euler(Windup >= 0f ? -160f : -stride, 0f, 0f);
            float right = stride, lean = 0f, reach = 0f, cast = 0f;
            // The attack: up = how far the weapon is drawn back, out = how far the blow is out.
            float up = 0f, outward = 0f;
            if (Striking)
            {
                float w = blow.Windup, snap = Mathf.Min(0.12f, w * 0.35f);
                up = Mathf.SmoothStep(0f, 1f, strikeTime / (w * 0.55f)) * (1f - Mathf.SmoothStep(0f, 1f, (strikeTime - w + snap) / snap));
                outward = Mathf.SmoothStep(0f, 1f, (strikeTime - w + snap) / snap) * (1f - Mathf.SmoothStep(0f, 1f, (strikeTime - w - 0.06f) / RecoverTime));
            }
            if (arrow != null)
            {
                // The bow in its left hand, lifted at you; the right hand pulls the string back to its cheek and lets go.
                float hold = Mathf.Max(up, outward);
                armL.localRotation = Quaternion.Euler(Mathf.Lerp(hunting ? -40f : -stride * 0.6f - 12f, -89f, hold), 10f * hold, 0f);
                right = Mathf.Lerp(hunting ? -30f : stride, -96f + 22f * up, hold);
                arrow.gameObject.SetActive(Striking && strikeTime < blow.Windup);
                arrow.localPosition = new Vector3(0f, 0.16f * up, 0f);
            }
            else if (Archer)
            {
                // Carried low, lifted to aim, a kick when it goes off.
                right = Mathf.Lerp(-42f, -88f, Mathf.Max(up, outward)) - 12f * outward;
                if (hunting) armL.localRotation = Quaternion.Euler(right * 0.95f, 24f, 0f);
            }
            else if (spear != null)
            {
                // Elbow back, then the whole arm and shoulder forward. The spear points where it looks.
                level = Mathf.MoveTowards(level, hunting || Striking ? 1f : 0f, dt * 5f);
                float carry = Mathf.Lerp(-20f + stride * 0.25f, -28f, level);
                right = Mathf.Lerp(Mathf.Lerp(carry, 74f, up), -88f, outward);
                if (level > 0.5f && Windup < 0f) armL.localRotation = Quaternion.Euler(Mathf.Lerp(-48f + 30f * up, -80f, outward), 32f, 0f);
                lean = -15f * up + 20f * outward;
                reach = -0.24f * up + 0.38f * outward;
            }
            else if (up > 0f || outward > 0f)
            {
                // Over the head, held there, and down.
                right = Mathf.Lerp(Mathf.Lerp(stride, -200f, up), -38f, outward);
                if (Kind == GoblinKind.Elite || Kind == GoblinKind.Brute) armL.localRotation = Quaternion.Euler(Mathf.Lerp(Mathf.Lerp(-stride, -185f, up), -38f, outward), 14f, 0f);
                lean = -18f * up + 24f * outward;
                reach = -0.14f * up + 0.24f * outward;
            }
            if (staff != null)
            {
                // It leans on its staff as it walks, and lifts it to cast.
                float whole = Kind == GoblinKind.Wizard ? WizardBrain.Defaults.Windup : Summoning ? BeastMasterBrain.Defaults.CallWindup : BeastMasterBrain.Defaults.ShotWindup;
                if (Casting >= 0f) cast = Mathf.Clamp01(Mathf.Min(whole - Casting, Casting + 0.1f) * 6f);
                right = Mathf.Lerp(-45f + stride * 0.7f, Kind == GoblinKind.Wizard ? -125f : Summoning ? -172f : -92f, cast);
                if (cast > 0f) armL.localRotation = Quaternion.Euler(Mathf.Lerp(-stride, -95f, cast), -20f * cast, 0f);
            }
            armR.localRotation = Quaternion.Euler(right, arrow != null && Striking ? -34f * Mathf.Max(up, outward) : 0f, 0f);
            float twist = 0f;
            if (backhand && Striking)
            {
                // Far out to its right, and across in front of it. The shaft stands square to the arm: it lies flat when the arm hangs.
                var arm = Quaternion.Slerp(swungTo, Quaternion.Euler(stride, 0f, 0f), (strikeTime - blow.Windup) / 0.3f);
                armR.localRotation = Quaternion.Slerp(Quaternion.Slerp(arm, Quaternion.Euler(-24f, 100f, 0f), up), Quaternion.Euler(-14f, -55f, 0f), outward);
                armL.localRotation = Quaternion.Euler(-35f * up - 20f * outward, 0f, -30f * outward);
                twist = 42f * up - 38f * outward;
                lean = 6f * up + 10f * outward;
            }

            // Sitting by the fire, talking, shouting, running scared.
            sit = Mathf.MoveTowards(sit, Sitting ? 1f : 0f, dt * 3.5f);
            if (sit > 0f)
            {
                float leg = -82f * sit;
                legL.localRotation = Quaternion.Euler(leg, -9f * sit, 0f) * Quaternion.Slerp(legL.localRotation, Quaternion.identity, sit);
                legR.localRotation = Quaternion.Euler(leg, 9f * sit, 0f) * Quaternion.Slerp(legR.localRotation, Quaternion.identity, sit);
                armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-38f, 12f, 0f), sit);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(Kind == GoblinKind.Warrior || Kind == GoblinKind.Elite ? 20f : -38f, Archer ? -40f : 0f, 0f), sit);
            }
            if (gesture > 0f) armL.localRotation = Quaternion.Euler(-105f + Mathf.Sin(clock * 11f) * 22f, 15f, 0f);
            if (Scared) { armL.localRotation = Quaternion.Euler(-165f + Mathf.Sin(clock * 21f) * 25f, 0f, -12f); armR.localRotation = Quaternion.Euler(-165f - Mathf.Sin(clock * 21f) * 25f, 0f, 12f); }
            else if (shout > 0f)
            {
                float lift = Mathf.Clamp01(Mathf.Min(shout, ShoutTime - shout) * 7f);
                armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-160f, 0f, -20f), lift);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-160f, 0f, 20f), lift);
            }
            if (spear != null)
            {
                spear.localPosition = armR.localPosition + armR.localRotation * new Vector3(0f, -0.5f, 0f);
                spear.localRotation = Quaternion.Euler(Mathf.Lerp(-82f, -4f + 6f * up, Scared || sit > 0f ? 0f : level), Mathf.Lerp(0f, -4f, level), 0f);
            }
            model.localRotation = Quaternion.Euler(lean, twist, 0f);
            if (staff != null)
            {
                staff.localPosition = armR.localPosition + armR.localRotation * new Vector3(0f, -0.5f, 0f);
                // The wizard and a call: upright. A shot of the beast master: the staff points at you.
                staff.localRotation = Quaternion.Euler(cast * (Kind == GoblinKind.BeastMaster ? Summoning ? -6f : 84f : 14f) - stride * 0.5f * (1f - cast), 0f, 0f);
                crystal.localRotation = Quaternion.Euler(0f, clock * 60f, 0f);
                crystal.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(clock * 3f) + 0.7f * cast);
                if (cast > 0.5f && Random.value < dt * 25f) Spark.At(crystal.position + Random.insideUnitSphere * 0.25f, Vector3.up * 0.4f, Hue, 0.06f, 0.35f);
            }
            if (ball != null) Swing(dt, Mathf.Max(up, outward * 1.4f));

            // Red when hit; the bomber flashes white faster and faster while its fuse burns, and slowly (crouched,
            // shaking) while it gets ready to charge.
            Texture2D tint = texWhite;
            if (hurtFlash > 0f) tint = texHurt;
            else if (fuse >= 0f && Mathf.Repeat(fuse * (6f + (1.5f - fuse) * 8f), 1f) < 0.5f) tint = texFlash;
            else if (Tell && Mathf.Repeat(clock * 3f, 1f) < 0.5f) tint = texFlash;
            mpb.SetTexture("_MainTex", tint);
            foreach (var r in renderers) r.SetPropertyBlock(mpb);
            model.localScale = Vector3.one * size * (fuse >= 0f ? 1f + Mathf.Max(0f, 1.5f - fuse) * 0.08f : 1f);
            stepLag = Mathf.MoveTowards(stepLag, 0f, 4.5f * Time.deltaTime);
            model.localPosition = (Tell ? new Vector3(Mathf.Sin(clock * 40f) * 0.03f, -0.12f, 0f) : new Vector3(0f, -0.6f * sit * size, reach)) + Vector3.down * stepLag;
        }

        // The ball lags behind the arm: it hangs, and flies out along the shaft when it is swung.
        void Swing(float dt, float force)
        {
            Vector3 shaft = armR.TransformDirection(new Vector3(0f, -0.1f, 1f)).normalized;
            Vector3 want = Vector3.Slerp(Vector3.down, shaft, Mathf.Clamp01(force * 0.85f));
            ballSpin += ((want - ballWay) * 60f - ballSpin * 7f) * dt;
            ballWay = (ballWay + ballSpin * dt).normalized;
            if (ballWay.sqrMagnitude < 0.5f) { ballWay = Vector3.down; ballSpin = Vector3.zero; }
            ball.rotation = Quaternion.FromToRotation(Vector3.down, ballWay);
        }

        // ---- collision with the block grid (same idea as PlayerController) ----------------------------

        void Move(VoxelWorld world, Vector3 delta)
        {
            onFloor = grounded && velocity.y <= 0f;
            grounded = false;
            float biggest = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            int steps = Mathf.Max(1, Mathf.CeilToInt(biggest / 0.4f));
            Vector3 sub = delta / steps;
            for (int i = 0; i < steps; i++) { MoveAxis(world, 0, sub.x); MoveAxis(world, 2, sub.z); MoveAxis(world, 1, sub.y); }
        }

        bool onFloor;      // stood on something when this move began
        float stepLag;     // the body drawn this much lower than it is, fading: walking up half a block looks like a step

        bool StepUp(VoxelWorld world, ref Vector3 p)
        {
            if (!onFloor) return false;
            var up = p;
            up.y = Mathf.Floor((p.y + 2f * Eps) * 2f) / 2f + HalfBlocks.Height + Eps;
            if (Collides(world, up)) return false;
            stepLag = Mathf.Min(1f, stepLag + up.y - p.y);
            p = up;
            return true;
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
                    else
                    {
                        p.y = Mathf.Floor(p.y * 2f) / 2f + HalfBlocks.Height + Eps;   // the top of a half block, or of a whole one
                        if (Collides(world, p)) p.y = Mathf.Floor(p.y) + 1f + Eps;
                        grounded = true;
                    }
                    velocity.y = 0f;
                }
                else if (StepUp(world, ref p)) { }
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
                        if (HalfBlocks.Blocks(world.GetBlock(x, y, z), y, p.y)) return true;
            return false;
        }

        // ---- health bar -----------------------------------------------------------------------------

        void OnGUI()
        {
            var gm = GameManager.Instance;
            var cam = Camera.main;
            if (gm == null || cam == null || !gm.InGame || gm.InventoryOpen || Health >= MaxHealth && Time.time - lastSeenHurt > 3f) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * (BodyHeight + (Kind == GoblinKind.Wizard ? 0.5f : Kind == GoblinKind.Brute ? 0.6f : 0.3f)));
            if (sp.z <= 0f || sp.z > 24f) return;
            float w = Kind == GoblinKind.Brute ? 96f : 60f, h = 7f;
            var r = new Rect(sp.x - w / 2f, Screen.height - sp.y, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.15f, 0.12f);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, (w - 2) * Mathf.Clamp01(Health / (float)MaxHealth), h - 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
