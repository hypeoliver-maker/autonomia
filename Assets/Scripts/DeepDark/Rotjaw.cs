using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The rotjaw: a low, fast lizard of the jungle in the hard stone, black-green with glowing spots, always two or three together.
    /// They lie about in the ferns; when one sees you they all come. They run round you and take turns jumping. Its glowing throat
    /// opens before the jump: step aside then. Where they live: JungleLife.cs. Numbers: DeepSettings.
    /// </summary>
    public sealed class Rotjaw : DeepMob
    {
        public enum Doing : byte { Rest, Chase, Circle, Crouch, Leap, Land }
        public const float Sight = 17f, Pace = 6.2f, Smell = 7f, LeapFrom = 4.4f, CrouchTime = .5f, LandTime = .8f, Bite = 1.55f;

        public Doing Now { get; private set; }
        /// <summary>The ones it hunts with.</summary>
        public List<Rotjaw> Pack = new List<Rotjaw>();
        public float Since { get; private set; }
        float turnAt, wait, around, noticed, forget, gape;
        Vector3 way;
        bool bitten;
        PlayerState who; bool has;

        public override byte Kind => NetRotjaw;
        public override byte State => (byte)Now;
        protected override float HalfWidth => .42f;
        protected override float Tall => .62f;

        public static Rotjaw Spawn(Vector3 feet)
        {
            var r = new GameObject("Rotjaw").AddComponent<Rotjaw>();
            r.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            r.Home = r.last = feet;
            r.Health = DeepSettings.RotjawHealth;
            r.way = r.transform.forward;
            r.around = Random.value < .5f ? -1f : 1f;
            r.clock = Random.value * 10f;
            r.Build();
            return r;
        }

        void Turn(Doing now)
        {
            if (Now == now) return;
            Now = now; Since = 0f; bitten = false;
            Show(now);
        }

        void Show(Doing now)
        {
            if (now == Doing.Crouch) DeepSound.Growl(transform.position, 1.2f);
            if (now == Doing.Chase && Random.value < .5f) DeepSound.Growl(transform.position, .9f);
            if (now == Doing.Leap) DeepSound.Hiss(transform.position + Vector3.up * .4f);
        }

        protected override void Hear(byte state, byte extra)
        {
            var now = (Doing)Mathf.Min(state, (int)Doing.Land);
            if (now == Now) return;
            Now = now; Since = 0f; Show(now);
        }

        bool Target(out WorldPlayer target)
        {
            if (has) foreach (var p in WorldPlayers.All()) if (p.Remote == who && !p.Ignored) { target = p; return true; }
            target = default;
            return has = false;
        }

        /// <summary>One of them found somebody: now all of them know.</summary>
        void Notice(PlayerState found)
        {
            foreach (var r in Pack)
            {
                if (r == null || r.Health <= 0 || r.has) continue;
                r.who = found; r.has = true; r.forget = 0f; r.wait = Random.Range(.3f, 1.4f);
                if (r.Now == Doing.Rest) r.Turn(Doing.Chase);
            }
        }

        protected override void Think(VoxelWorld world, float dt)
        {
            Since += dt; wait -= dt;
            Vector3 me = transform.position;
            if (!Target(out var t))
            {
                Turn(Doing.Rest);
                if (Time.time > noticed)
                {
                    noticed = Time.time + .3f;
                    foreach (var p in WorldPlayers.All())
                    {
                        if (p.Ignored) continue;
                        float d = (p.Feet - me).magnitude;
                        if (d < Smell || d < Sight * (1f - p.Hidden) && Vector3.Angle(transform.forward, p.Feet - me) < 80f && GolemSpot.Sees(world, me + Vector3.up * .5f, p.Eye)) { Notice(p.Remote); break; }
                    }
                }
                if (Time.time > turnAt)
                {
                    turnAt = Time.time + Random.Range(2f, 7f);
                    var home = Home - me; home.y = 0f;
                    way = Random.value < .45f ? Vector3.zero : home.magnitude > 9f ? home.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                }
                Walk(world, way != Vector3.zero && !Blocked(world, way) ? way : Vector3.zero, 1.5f, 200f, dt);
                return;
            }
            Vector3 to = t.Feet - me; float far = to.magnitude, flat = Flat(to);
            if (far > 34f || (me - Home).magnitude > 70f) forget += dt * 3f; else if (Stuck) forget += dt; else forget = Mathf.Max(0f, forget - dt);
            if (forget > 7f) { has = false; return; }
            switch (Now)
            {
                case Doing.Rest: Turn(Doing.Chase); break;
                case Doing.Chase:
                    Walk(world, WayTo(world, t.Feet), Pace, 560f, dt, 40f);
                    if (flat < 6f && Mathf.Abs(to.y) < 3f) Turn(Doing.Circle);
                    break;
                case Doing.Circle:
                {
                    // Round the prey, a little closer all the time; the next one jumps when nobody else is at it.
                    var side = Quaternion.Euler(0f, 90f * around, 0f) * new Vector3(to.x, 0f, to.z).normalized;
                    var go = side + new Vector3(to.x, 0f, to.z).normalized * Mathf.Clamp(flat - 3.6f, -1f, 1f);
                    if (Blocked(world, go.normalized)) { around = -around; go = to; }
                    Walk(world, go, Pace * .75f, 640f, dt, 40f);
                    if (flat > 9f) Turn(Doing.Chase);
                    else if (wait <= 0f && flat < LeapFrom && Mathf.Abs(to.y) < 1.8f && !Busy() && GolemSpot.Sees(world, me + Vector3.up * .5f, t.Eye)) Turn(Doing.Crouch);
                    break;
                }
                case Doing.Crouch:
                    way = new Vector3(to.x, 0f, to.z);
                    if (way.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 460f * dt);
                    Walk(world, Vector3.zero, 0f, 0f, dt);
                    if (Since > CrouchTime)
                    {
                        Turn(Doing.Leap);
                        way = transform.forward;
                        velocity = way * Mathf.Clamp(flat * 2.1f, 6f, 10.5f) + Vector3.up * 5.2f;
                        grounded = false;
                    }
                    break;
                case Doing.Leap:
                    velocity.y = Mathf.Max(velocity.y - 20f * dt, -30f);
                    Move(world, velocity * dt);
                    if (!bitten && far < Bite + .3f && flat < Bite) { bitten = true; DeepSound.Bite(me); WorldPlayers.Hit(t, DeepSettings.RotjawDamage, me, 4.5f, 0f, 0f); }
                    if (grounded && Since > .15f || Since > 1.6f) Turn(Doing.Land);
                    break;
                case Doing.Land:
                    Walk(world, Vector3.zero, 0f, 0f, dt, 14f);
                    if (Since > LandTime) { wait = Random.Range(1f, 2.4f); around = -around; Turn(Doing.Circle); }
                    break;
            }
        }

        bool Busy()
        {
            foreach (var r in Pack) if (r != null && r != this && r.Health > 0 && (r.Now == Doing.Crouch || r.Now == Doing.Leap)) return true;
            return false;
        }

        public override void Hurt(int amount, Vector3 from)
        {
            base.Hurt(amount, from);
            if (Remote || Health <= 0 || has) return;
            var near = WorldPlayers.All(); float best = 30f; bool any = false; PlayerState by = null;
            foreach (var p in near) { float d = (p.Feet - transform.position).magnitude; if (!p.Ignored && d < best) { best = d; by = p.Remote; any = true; } }
            if (any) Notice(by);
        }

        protected override void Drop(Vector3 at)
        {
            DroppedItems.Spawn(ItemStack.Of(ItemId.RawMeat, 1), at);
            if (Random.value < .4f) DroppedItems.Spawn(ItemStack.Of(ItemId.UraniumOreChunk, 1), at);
        }

        static readonly Color Slime = new Color(.62f, .85f, .20f);
        public override void Ouch() { flash = 1f; DeepSound.Growl(transform.position, 1.6f); HitSplat.Show(transform.position + Vector3.up * .5f, Slime, false); }
        public override void Gone() { DeepSound.Growl(transform.position, .7f); HitSplat.Show(transform.position + Vector3.up * .4f, Slime, true); }

        // ---- the look -------------------------------------------------------------------------------------------------------------------

        static Mesh bodyMesh, headMesh, jawMesh, throatMesh, legMesh, tailMesh, tipMesh, spotMesh;
        Transform rig, head, jaw, tail, tip;
        readonly Transform[] legs = new Transform[4];

        void Build()
        {
            if (bodyMesh == null) Meshes();
            rig = new GameObject("Body").transform; rig.SetParent(transform, false);
            Part(rig, bodyMesh, Vector3.zero);
            Part(rig, spotMesh, Vector3.zero, Shine);
            head = Part(rig, headMesh, new Vector3(0f, .36f, .52f));
            jaw = Part(head, jawMesh, new Vector3(0f, -.04f, .02f));
            Part(jaw, throatMesh, Vector3.zero, Shine);
            tail = Part(rig, tailMesh, new Vector3(0f, .34f, -.50f));
            tip = Part(tail, tipMesh, new Vector3(0f, 0f, -.42f));
            for (int i = 0; i < 4; i++) legs[i] = Part(rig, legMesh, new Vector3(i % 2 == 0 ? -.27f : .27f, .28f, i < 2 ? .34f : -.34f));
            Pose(0f);
        }

        static void Meshes()
        {
            Color hide = C(0x18241C), back = C(0x0F1712), belly = C(0x39402B), bone = C(0xC9C39A), glow = new Color(.80f, 1f, .22f), dim = new Color(.52f, .78f, .12f);
            var m = new PixelMesh(91);
            m.Box(0f, .33f, 0f, .50f, .24f, 1.02f, hide);
            m.Box(0f, .46f, -.02f, .34f, .06f, .92f, back);
            m.Box(0f, .21f, 0f, .40f, .05f, .90f, belly);
            for (int i = 0; i < 6; i++) m.Box(0f, .515f + (i % 2) * .015f, .36f - i * .15f, .035f, .08f, .07f, C(0x2B3A22));
            bodyMesh = m.ToMesh("Rotjaw body");
            m = new PixelMesh(92);
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) m.Flat(s * .252f, .36f + (i % 2) * .06f, .38f - i * .18f, .012f, .05f, .05f, i % 2 == 0 ? glow : dim);
            spotMesh = m.ToMesh("Rotjaw spots");
            m = new PixelMesh(93);
            m.Box(0f, .06f, .10f, .40f, .15f, .26f, hide); m.Box(0f, .035f, .34f, .29f, .10f, .28f, hide); m.Box(0f, .12f, .12f, .26f, .04f, .22f, back);
            for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) m.Flat(s * .12f, -.035f, .26f + i * .06f, .022f, .06f, .022f, bone);
            foreach (int s in new[] { -1, 1 }) m.Flat(s * .165f, .105f, .235f, .045f, .035f, .02f, glow);
            headMesh = m.ToMesh("Rotjaw head");
            m = new PixelMesh(94);
            m.Box(0f, -.03f, .22f, .27f, .05f, .48f, belly);
            for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) m.Flat(s * .105f, .012f, .23f + i * .06f, .02f, .05f, .02f, bone);
            jawMesh = m.ToMesh("Rotjaw jaw");
            m = new PixelMesh(95); m.Flat(0f, .002f, .14f, .16f, .016f, .20f, glow); throatMesh = m.ToMesh("Rotjaw throat");
            m = new PixelMesh(96); m.Box(0f, -.10f, .02f, .12f, .24f, .15f, hide); m.Box(0f, -.255f, .06f, .16f, .05f, .20f, back); legMesh = m.ToMesh("Rotjaw leg");
            m = new PixelMesh(97); m.Box(0f, 0f, -.20f, .24f, .16f, .44f, hide); tailMesh = m.ToMesh("Rotjaw tail");
            m = new PixelMesh(98); m.Box(0f, 0f, -.20f, .13f, .09f, .42f, back); m.Flat(0f, .05f, -.30f, .05f, .012f, .16f, dim); tipMesh = m.ToMesh("Rotjaw tail end");
        }

        protected override void Pose(float dt)
        {
            if (Remote) Since += dt;
            float want = Now == Doing.Crouch ? 1f : Now == Doing.Leap ? 1.1f : Now == Doing.Land ? .1f : .12f + .08f * Mathf.Sin(clock * 3f);
            gape = Mathf.MoveTowards(gape, want, dt * 7f);
            float beat = stride * 4.6f, swing = Mathf.Clamp01(pace / 2f) * 44f, low = Now == Doing.Crouch ? Mathf.Clamp01(Since / .2f) : 0f;
            bool air = Now == Doing.Leap;
            rig.localPosition = new Vector3(0f, lift - low * .11f, -low * .16f);
            rig.localRotation = Quaternion.Euler(air ? Mathf.Clamp(-velocity.y * 4f, -26f, 26f) : low * -6f + flash * 9f, Mathf.Sin(beat) * 7f * Mathf.Clamp01(pace / 2f), 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Sin(beat + (i == 0 || i == 3 ? 0f : Mathf.PI)) * swing;
                legs[i].localRotation = Quaternion.Euler(air ? (i < 2 ? -62f : 58f) : -a, 0f, (i % 2 == 0 ? -1f : 1f) * (16f + low * 24f));
            }
            head.localRotation = Quaternion.Euler(-gape * 22f, Mathf.Sin(clock * 1.3f) * (Now == Doing.Rest ? 18f : 4f), 0f);
            jaw.localRotation = Quaternion.Euler(gape * 40f, 0f, 0f);
            tail.localRotation = Quaternion.Euler(low * 14f, Mathf.Sin(beat + 1f) * 14f * Mathf.Clamp01(pace) + Mathf.Sin(clock * 1.9f) * 10f, 0f);
            tip.localRotation = Quaternion.Euler(low * 12f, Mathf.Sin(clock * 1.9f - .8f) * 22f, 0f);
        }
    }
}
