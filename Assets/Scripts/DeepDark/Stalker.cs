using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum StalkMood : byte { Watch, Behind, Scare, Hunt, Windup, Recover, Lurk, Flee }

    /// <summary>
    /// The Stalker (Oliver, 25 Dec 2026): tall, thin and black, with two pale eyes, in the dark of the hard stone. First it only shows itself:
    /// at the edge of your view, and gone when you look; sometimes right behind you. Only after that it hunts. It hits hard, but it can be
    /// beaten: hurt enough it runs, and comes back another time. It keeps away from the light of the glowbacks.
    /// When and where it comes: Stalkers below. Its numbers: DeepSettings.
    /// </summary>
    public sealed class Stalker : DeepMob
    {
        public const float HuntPace = 5.7f, FleePace = 8f, Reach = 2.9f, WindupTime = .6f, RecoverTime = 1f, Push = 9f;

        public StalkMood Mood { get; private set; }
        /// <summary>Seconds in this mood.</summary>
        public float Since { get; private set; }
        /// <summary>Whose it is: a joined friend, or null for this game's own player.</summary>
        public PlayerState For;
        /// <summary>It went, for whatever reason but death: true if it had hunted.</summary>
        public System.Action<bool> Left;

        float stared, life, stuck, stoop, twitch;
        bool struck, hunted;

        public override byte Kind => NetStalker;
        public override byte State => (byte)Mood;
        protected override float HalfWidth => .3f;
        protected override float Tall => 1.85f;      // it bends down where the roof is low
        const float High = 2.75f;

        public static Stalker Spawn(Vector3 feet)
        {
            var s = new GameObject("Stalker").AddComponent<Stalker>();
            s.transform.position = s.Home = s.last = feet;
            s.Health = DeepSettings.StalkerHealth;
            s.life = Random.Range(7f, 13f);
            s.Build();
            return s;
        }

        public void Begin(StalkMood mood) => Turn(mood);

        void Turn(StalkMood mood)
        {
            if (mood == Mood && Since > 0f) return;
            Mood = mood; Since = 0f;
            Show(mood);
        }

        // Sound and picture of a new mood: every game does that for itself.
        void Show(StalkMood mood)
        {
            Vector3 mouth = transform.position + Vector3.up * 2.3f;
            if (mood == StalkMood.Behind) DeepSound.Breath(mouth, 1f);
            if (mood == StalkMood.Hunt && !hunted) { hunted = true; DeepSound.Screech(mouth, .85f); }
            if (mood == StalkMood.Windup) DeepSound.Hiss(mouth);
            if (mood == StalkMood.Flee) DeepSound.Screech(mouth, 1.25f);
            if (mood == StalkMood.Scare)
            {
                DeepSound.Screech(mouth, 1.05f);
                var me = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (me != null && (me.transform.position - transform.position).magnitude < 8f) DeepHud.Scare();
            }
        }

        protected override void Hear(byte state, byte extra)
        {
            var now = (StalkMood)Mathf.Min(state, (int)StalkMood.Flee);
            if (now == Mood) return;
            Mood = now; Since = 0f;
            Show(now);
        }

        bool Who(out WorldPlayer who)
        {
            foreach (var p in WorldPlayers.All()) if (p.Remote == For) { who = p; return !p.Ignored; }
            who = default;
            return false;
        }

        static Vector3 LookOf(WorldPlayer who) => who.Remote != null ? who.Remote.Look : GameManager.Instance.Player.CameraPivot.forward;

        /// <summary>It is gone, as if it had never been there.</summary>
        void Vanish()
        {
            if (Health <= 0) return;
            Health = 0;
            DeepSound.Out(DeepNoise.Gone, transform.position + Vector3.up * 1.6f);
            Left?.Invoke(hunted);
            Destroy(gameObject);
        }

        protected override void Think(VoxelWorld world, float dt)
        {
            Since += dt;
            if (!Who(out var who)) { Vanish(); return; }
            Vector3 chest = transform.position + Vector3.up * 1.9f, to = who.Feet - transform.position, seen = chest - who.Eye;
            float far = to.magnitude;
            float angle = Vector3.Angle(LookOf(who), seen);
            bool sees = far < 40f && GolemSpot.Sees(world, who.Eye, chest);
            bool lit = DeepPlace.Glow(transform.position) > .25f;
            if (far > 48f || DeepPlace.Below(world, who.Feet) < -6f) { Vanish(); return; }   // you got out
            switch (Mood)
            {
                case StalkMood.Watch:
                    Face(to, 240f, dt);
                    Walk(world, Vector3.zero, 0f, 0f, dt);
                    stared = sees && angle < 10f ? stared + dt : Mathf.Max(0f, stared - dt);
                    if (stared > .5f || far < 8f || Since > life || lit) Vanish();
                    break;
                case StalkMood.Behind:
                    Face(to, 900f, dt);
                    Walk(world, Vector3.zero, 0f, 0f, dt);
                    if (sees && angle < 48f && far < 7f) Turn(StalkMood.Scare);
                    else if (Since > 7f || far > 9f || lit) Vanish();
                    break;
                case StalkMood.Scare:
                    if (far > 1.7f) Walk(world, to, 13f, 1400f, dt, 200f); else Walk(world, Vector3.zero, 0f, 0f, dt);
                    if (Since > .55f) Vanish();
                    break;
                case StalkMood.Hunt:
                    bool shielded = DeepPlace.Glow(who.Feet) > .3f;
                    if (shielded && far < DeepSettings.StalkerFearsLight * 1.6f || lit) { Turn(StalkMood.Lurk); break; }
                    Walk(world, WayTo(world, who.Feet), HuntPace, 720f, dt, 45f);
                    stuck = Stuck && Flat(velocity) < 1f ? stuck + dt : Mathf.Max(0f, stuck - dt);
                    if (far < Reach - .45f && Mathf.Abs(to.y) < 2.2f && sees) Turn(StalkMood.Windup);
                    else if (stuck > 5f || Since > 40f) Turn(StalkMood.Flee);
                    break;
                case StalkMood.Windup:
                    Face(to, 420f, dt);
                    Walk(world, to, far > 1.6f ? 2.6f : 0f, 420f, dt);
                    if (Since < WindupTime) break;
                    if (far < Reach && sees && Vector3.Angle(transform.forward, new Vector3(to.x, 0f, to.z)) < 70f)
                        WorldPlayers.Hit(who, DeepSettings.StalkerDamage, transform.position, Push, 0f, Since, DeepSettings.StalkerPierce);
                    Turn(StalkMood.Recover);
                    break;
                case StalkMood.Recover:
                    Walk(world, Vector3.zero, 0f, 0f, dt);
                    if (Since > RecoverTime) Turn(StalkMood.Hunt);
                    break;
                case StalkMood.Lurk:
                    // The light keeps it out: it walks round the edge of it and stares.
                    var glow = DeepPlace.Nearest(transform.position, 30f);
                    Vector3 off = glow != null ? transform.position - glow.transform.position : -to; off.y = 0f;
                    bool near = glow != null && off.magnitude < DeepSettings.StalkerFearsLight * 1.3f;
                    Vector3 step = near ? off : Vector3.zero;
                    if (step != Vector3.zero && Blocked(world, step.normalized)) step = Quaternion.Euler(0f, 70f, 0f) * step;
                    if (near) Walk(world, step, 4.4f, 400f, dt); else { Face(to, 300f, dt); Walk(world, Vector3.zero, 0f, 0f, dt); }
                    if (Since > 9f) Vanish();
                    else if (Since > 2f && !lit && DeepPlace.Glow(who.Feet) <= .05f) Turn(StalkMood.Hunt);
                    break;
                case StalkMood.Flee:
                    Vector3 away = -to; away.y = 0f;
                    away = away.sqrMagnitude < .01f ? -transform.forward : away.normalized;
                    for (int i = 0; i < 6 && Blocked(world, away); i++) away = Quaternion.Euler(0f, 50f * (i % 2 == 0 ? i + 1 : -i), 0f) * away;
                    Walk(world, away, FleePace, 900f, dt, 60f);
                    if (Since > 1.2f && (!sees || far > 24f) || Since > 6f) Vanish();
                    break;
            }
        }

        void Face(Vector3 to, float turn, float dt)
        {
            to.y = 0f;
            if (to.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turn * dt);
        }

        public override float RayHit(Vector3 origin, Vector3 dir)
        {
            var p = transform.position;
            return Combat.RayBox(origin, dir, new Vector3(p.x - .45f, p.y, p.z - .45f), new Vector3(p.x + .45f, p.y + Mathf.Lerp(High, 1.8f, stoop), p.z + .45f));
        }

        public override void Hurt(int amount, Vector3 from)
        {
            bool spook = Mood == StalkMood.Watch || Mood == StalkMood.Behind || Mood == StalkMood.Lurk;
            base.Hurt(amount, from);
            if (Remote || Health <= 0) return;
            if (Health < DeepSettings.StalkerHealth * DeepSettings.StalkerFleeShare) Turn(StalkMood.Flee);
            else if (spook) Turn(StalkMood.Hunt);
        }

        protected override void Drop(Vector3 at)
        {
            if (Random.value < DeepSettings.StalkerDrop) DroppedItems.Spawn(ItemStack.Of(ItemId.StalkerEye), at);
            DroppedItems.Spawn(ItemStack.Of(ItemId.HeavyCompressedCarbon, Random.Range(2, 5)), at);
        }

        static readonly Color Ink = new Color(.10f, .10f, .13f);
        public override void Ouch() { flash = 1f; DeepSound.Screech(transform.position + Vector3.up * 2f, 1.5f, .5f); HitSplat.Show(transform.position + Vector3.up * 1.6f, Ink, false); }
        public override void Gone() { DeepSound.Screech(transform.position + Vector3.up * 2f, .6f); HitSplat.Show(transform.position + Vector3.up * 1.4f, Ink, true); }

        // ---- the look -----------------------------------------------------------------------------------------------------------------

        static Mesh hipMesh, chestMesh, headMesh, eyeMesh, thighMesh, shinMesh, armMesh, foreMesh;
        Transform hips, chest, head;
        readonly Transform[] thighs = new Transform[2], shins = new Transform[2], arms = new Transform[2], fores = new Transform[2];

        void Build()
        {
            if (hipMesh == null) Meshes();
            hips = Part(transform, hipMesh, new Vector3(0f, 1.32f, 0f));
            chest = Part(hips, chestMesh, new Vector3(0f, .06f, 0f));
            head = Part(chest, headMesh, new Vector3(0f, .88f, .03f));
            Part(head, eyeMesh, Vector3.zero, Shine);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                thighs[i] = Part(hips, thighMesh, new Vector3(s * .11f, 0f, 0f));
                shins[i] = Part(thighs[i], shinMesh, new Vector3(0f, -.66f, 0f));
                arms[i] = Part(chest, armMesh, new Vector3(s * .24f, .70f, 0f));
                fores[i] = Part(arms[i], foreMesh, new Vector3(0f, -.62f, 0f));
            }
            Pose(0f);
        }

        static void Meshes()
        {
            Color black = C(0x0C0C10), dark = C(0x15151B), bone = C(0x24242C), claw = C(0x4A4A50);
            var m = new PixelMesh(81);
            m.Box(0f, 0f, 0f, .26f, .16f, .16f, black);
            hipMesh = m.ToMesh("Stalker hips");
            m = new PixelMesh(82);
            m.Box(0f, .18f, 0f, .17f, .34f, .13f, black);
            m.Box(0f, .54f, .01f, .34f, .42f, .20f, dark);
            for (int i = 0; i < 4; i++) m.Box(0f, .40f + i * .085f, .112f, .26f - i * .02f, .025f, .02f, bone);   // ribs
            m.Box(0f, .74f, 0f, .50f, .10f, .15f, black);
            m.Box(0f, .84f, .02f, .09f, .14f, .09f, black);
            chestMesh = m.ToMesh("Stalker chest");
            m = new PixelMesh(83);
            m.Box(0f, .17f, .01f, .20f, .30f, .22f, dark);
            m.Box(0f, .05f, .07f, .15f, .10f, .14f, black);
            m.Flat(0f, .055f, .146f, .11f, .016f, .01f, C(0x3A0E12));   // a mouth much too wide
            foreach (int s in new[] { -1, 1 }) m.Flat(s * .055f, .185f, .122f, .066f, .05f, .012f, C(0x050507));
            headMesh = m.ToMesh("Stalker head");
            m = new PixelMesh(84);
            foreach (int s in new[] { -1, 1 }) m.Flat(s * .055f, .185f, .130f, .036f, .030f, .012f, new Color(.93f, .97f, .86f));
            eyeMesh = m.ToMesh("Stalker eyes");
            m = new PixelMesh(85);
            m.Box(0f, -.32f, 0f, .10f, .68f, .11f, black); m.Box(0f, -.66f, .02f, .11f, .08f, .12f, dark);
            thighMesh = m.ToMesh("Stalker thigh");
            m = new PixelMesh(86);
            m.Box(0f, -.32f, 0f, .08f, .64f, .09f, black); m.Box(0f, -.635f, .07f, .10f, .04f, .26f, dark);
            shinMesh = m.ToMesh("Stalker shin");
            m = new PixelMesh(87);
            m.Box(0f, -.31f, 0f, .08f, .64f, .09f, black);
            armMesh = m.ToMesh("Stalker arm");
            m = new PixelMesh(88);
            m.Box(0f, -.30f, 0f, .065f, .60f, .075f, black); m.Box(0f, -.63f, 0f, .10f, .10f, .08f, dark);
            for (int i = -1; i <= 1; i++) m.Box(i * .036f, -.78f, .02f, .016f, .24f, .018f, claw);
            foreMesh = m.ToMesh("Stalker fore arm");
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        protected override void Pose(float dt)
        {
            if (Remote) Since += dt;
            var world = VoxelWorld.Instance;
            var head2 = Vector3Int.FloorToInt(transform.position + Vector3.up * 2.4f);
            bool low = world != null && world.TryGetBlock(head2.x, head2.y, head2.z, out var over) && BlockInfo.IsSolid(over);
            stoop = Mathf.MoveTowards(stoop, low ? 1f : 0f, dt * 4f);
            bool still = Mood == StalkMood.Watch || Mood == StalkMood.Behind || Mood == StalkMood.Lurk && pace < .3f;
            float beat = stride * 1.9f, run = Mathf.Clamp01(pace / 3f), hunch = Mathf.Max(run * .55f, stoop);
            if (Random.value < dt * .25f) twitch = 1f;
            twitch = Mathf.MoveTowards(twitch, 0f, dt * 9f);

            float bend = 30f * stoop;                                       // legs folded under a low roof
            for (int i = 0; i < 2; i++)
            {
                float a = Mathf.Sin(beat + i * Mathf.PI);
                thighs[i].localRotation = Quaternion.Euler(-a * 46f * run - bend * 1.9f, 0f, 0f);
                shins[i].localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Cos(beat + i * Mathf.PI)) * 62f * run + bend * 3.3f, 0f, 0f);
            }
            hips.localPosition = new Vector3(0f, 1.32f - .42f * stoop - .06f * run + Mathf.Abs(Mathf.Sin(beat)) * .06f * run + lift, 0f);
            hips.localRotation = Quaternion.Euler(12f * hunch, 0f, 0f);
            float sway = still ? Mathf.Sin(clock * .8f) * 1.3f : 0f;
            chest.localRotation = Quaternion.Euler(34f * hunch + flash * -14f, 0f, sway);
            head.localRotation = Quaternion.Euler(-40f * hunch, twitch * 16f, (still ? 13f : 0f) + twitch * -24f);

            float up = Mood == StalkMood.Windup ? Ease(Since / (WindupTime * .8f)) : 0f;
            float cut = Mood == StalkMood.Recover ? 1f - Ease((Since - .1f) / .5f) : 0f;
            bool scare = Mood == StalkMood.Scare;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, a = Mathf.Sin(beat + (i + 1) * Mathf.PI);
                float reach = scare ? -120f : -24f * run - 8f * hunch;
                float lead = i == 1 ? 1f : .45f;                                // the right arm does it, the left follows
                arms[i].localRotation = Quaternion.Euler(reach + a * 30f * run - 165f * up * lead - 55f * cut * lead, 0f, s * (scare ? 26f : 5f + 10f * up) - s * 40f * cut * lead);
                fores[i].localRotation = Quaternion.Euler(scare ? -28f : -12f - 26f * run - 30f * up * lead, 0f, 0f);
            }
        }
    }

    /// <summary>
    /// When the Stalker comes (host): after a few minutes in the dark of the hard stone it shows itself, a few times, or you only hear it.
    /// Then it hunts. Every player has their own.
    /// </summary>
    public sealed class Stalkers : MonoBehaviour
    {
        class Fear { public float Dark, Next = -1f, Rest; public int Seen; public Stalker Now; public float Heard; }

        static readonly object Me = new object();
        readonly Dictionary<object, Fear> fears = new Dictionary<object, Fear>();
        WorldInfo active;
        float next;

        /// <summary>Tests: no waiting.</summary>
        internal static float Hurry = 1f;
        internal int SeenBy(PlayerState p) => fears.TryGetValue(p ?? Me, out var f) ? f.Seen : 0;
        internal static Stalkers Instance { get; private set; }
        void Awake() => Instance = this;

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current)
            {
                foreach (var f in fears.Values) if (f.Now != null) Destroy(f.Now.gameObject);
                fears.Clear(); active = current;
            }
            if (current == null || Time.deltaTime <= 0f || Time.time < next) return;
            const float Step = .5f;
            next = Time.time + Step;
            var world = gm.World;
            foreach (var who in WorldPlayers.All().ToArray())
            {
                object key = who.Remote ?? Me;
                if (!fears.TryGetValue(key, out var f)) fears[key] = f = new Fear();
                if (who.Ignored || f.Now != null) continue;
                float below = DeepPlace.Below(world, who.Feet);
                bool dark = below > 5f && Roofed(world, who.Eye) && DeepPlace.Glow(who.Eye) < .1f;
                f.Rest -= Step * Hurry;
                if (!dark) { f.Dark = Mathf.Max(0f, f.Dark - Step * (below < 0f ? 1.5f : .5f)); if (f.Dark <= 0f && below < 0f) f.Seen = 0; continue; }
                f.Dark += Step * Hurry;
                if (f.Rest > 0f || f.Dark < DeepSettings.StalkerFirstMinutes * 60f || Time.time < f.Next) continue;
                Come(world, who, f);
            }
        }

        void Come(VoxelWorld world, WorldPlayer who, Fear f)
        {
            float again = DeepSettings.StalkerSightSeconds * Random.Range(.65f, 1.6f) / Hurry;
            if (f.Seen >= DeepSettings.StalkerSightings)
            {
                // Now it means it.
                if (!Spot(world, who, StalkMood.Hunt, out var from)) { f.Next = Time.time + 4f; return; }
                Appear(who, f, from, StalkMood.Hunt);
                return;
            }
            float roll = Random.value;
            if (roll > .72f && Time.time - f.Heard > 20f / Hurry)
            {
                // Only a sound, a little behind you: steps that stop, a breath, a claw along the wall.
                f.Heard = Time.time; f.Next = Time.time + again * .6f;
                var back = -Flat(who); var at = who.Eye + Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * back * Random.Range(4f, 8f);
                DeepSound.Out((DeepNoise)Random.Range((int)DeepNoise.Steps, (int)DeepNoise.Scratch + 1), at);
                return;
            }
            var mood = f.Seen > 0 && roll < DeepSettings.StalkerJumpScare ? StalkMood.Behind : StalkMood.Watch;
            if (!Spot(world, who, mood, out var spot)) { f.Next = Time.time + 3f; return; }
            f.Seen++;
            f.Next = Time.time + again;
            Appear(who, f, spot, mood);
        }

        static Vector3 Flat(WorldPlayer who)
        {
            var v = who.Remote != null ? who.Remote.Look : GameManager.Instance.Player.CameraPivot.forward;
            v.y = 0f;
            return v.sqrMagnitude < .001f ? Vector3.forward : v.normalized;
        }

        void Appear(WorldPlayer who, Fear f, Vector3 at, StalkMood mood)
        {
            var s = Stalker.Spawn(at);
            s.transform.rotation = Quaternion.LookRotation(new Vector3(who.Feet.x - at.x, 0f, who.Feet.z - at.z) + Vector3.forward * .001f);
            s.For = who.Remote;
            s.Left = hunted => { f.Now = null; if (hunted) Calm(f, DeepSettings.StalkerAgainMinutes); };
            s.Died = () => { f.Now = null; Calm(f, DeepSettings.StalkerAgainMinutes * 3f); };
            f.Now = s;
            s.Begin(mood);
            if (mood == StalkMood.Watch && Random.value < .6f) DeepSound.Out(DeepNoise.Whisper, at + Vector3.up * 2f);
        }

        // It comes back, and does not start all over: one time less it only looks.
        static void Calm(Fear f, float minutes) { f.Rest = minutes * 60f; f.Seen = 1; }

        /// <summary>Tests: this one, here and now. Null if there is no place for it.</summary>
        internal Stalker Force(StalkMood mood)
        {
            var who = WorldPlayers.All()[0];
            if (!fears.TryGetValue(who.Remote ?? Me, out var f)) fears[who.Remote ?? Me] = f = new Fear();
            if (f.Now != null) Destroy(f.Now.gameObject);
            if (!Spot(GameManager.Instance.World, who, mood, out var at)) return null;
            Appear(who, f, at, mood);
            return f.Now;
        }

        static bool Roofed(VoxelWorld w, Vector3 eye)
        {
            int x = Mathf.FloorToInt(eye.x), y = Mathf.FloorToInt(eye.y), z = Mathf.FloorToInt(eye.z);
            for (int up = 1; up <= 40; up++) if (w.TryGetBlock(x, y + up, z, out var b) && BlockInfo.IsSolid(b)) return true;
            return false;
        }

        /// <summary>
        /// A place to stand: to be seen, at the edge of the view 12 to 22 blocks off (or down the tunnel); behind you, close; to hunt from, out of sight.
        /// </summary>
        static bool Spot(VoxelWorld world, WorldPlayer who, StalkMood mood, out Vector3 at)
        {
            Vector3 look = Flat(who);
            for (int i = 0; i < 60; i++)
            {
                float side = Random.value < .5f ? -1f : 1f, turn, far;
                if (mood == StalkMood.Behind) { turn = 180f + side * Random.Range(0f, 35f); far = Random.Range(2.4f, 4.5f); }
                else if (mood == StalkMood.Hunt) { turn = side * Random.Range(60f, 180f); far = Random.Range(12f, 20f); }
                else { turn = side * (i < 40 ? Random.Range(24f, 46f) : Random.Range(0f, 16f)); far = Random.Range(i < 40 ? 11f : 14f, 22f); }
                var p = who.Feet + Quaternion.Euler(0f, turn, 0f) * look * far + Vector3.up * (mood == StalkMood.Behind ? 0f : 2f);
                if (!GoblinPath.Ground(world, p, mood == StalkMood.Behind ? 1 : 7, out var cell)) continue;
                at = GoblinPath.Feet(cell);
                if (DeepPlace.Below(world, at) < 2f || DeepPlace.Glow(at) > .05f) continue;
                bool sees = GolemSpot.Sees(world, who.Eye, at + Vector3.up * 1.9f);
                if (mood == StalkMood.Hunt ? sees && i < 45 : !sees) continue;
                return true;
            }
            at = default;
            return false;
        }
    }
}
