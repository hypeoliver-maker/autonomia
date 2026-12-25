using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The glowback (Oliver, 25 Dec 2026): a slow, gentle animal of the jungle in the hard stone. The crystals on its back drink the
    /// radiation of the uranium and give it back as light: the only light there is down there. Near uranium it grows, and the bigger
    /// it is the further it shines. The Stalker keeps away from it, and its light sinks when that one is near: a warning.
    /// It harms nobody; hurt, it runs. Its numbers are in DeepSettings, where they live in Jungles (JungleLife.cs).
    /// </summary>
    public sealed class Glowback : DeepMob
    {
        /// <summary>0 = small, 1 = full grown.</summary>
        public float Grown { get; private set; }
        float bright = 1f, bornBright = 1f, rest, scared, nextLook;
        bool fed;
        Vector3 way, away;

        public override byte Kind => NetGlowback;
        public override bool Gentle => true;
        public override byte State => (byte)((scared > 0f ? 1 : 0) | (dimmed ? 2 : 0));
        public override byte Extra => (byte)Mathf.RoundToInt(Mathf.Clamp01(Grown) * 250f);
        float Size => Mathf.Lerp(1f, DeepSettings.GrownSize, Grown);
        protected override float HalfWidth => Mathf.Min(.48f, .3f * Size);
        protected override float Tall => .62f * Size;
        bool dimmed;

        /// <summary>How far it shines now, and with what colour.</summary>
        public float Radius => Mathf.Lerp(DeepSettings.GlowSmall, DeepSettings.GlowBig, Grown) * Mathf.Lerp(.55f, 1f, bright);
        public Color Light => Colour * (DeepSettings.GlowPower * Mathf.Lerp(.25f, 1f, bright) * (1f + .05f * Mathf.Sin(clock * 1.7f + bornBright * 9f)));
        public Vector3 LightAt => transform.position + Vector3.up * (.8f * Size);
        static readonly Color Colour = new Color(.42f, 1f, .60f);

        public static Glowback Spawn(Vector3 feet, float grown)
        {
            var g = new GameObject("Glowback").AddComponent<Glowback>();
            g.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            g.Home = g.last = feet;
            g.Health = DeepSettings.GlowbackHealth;
            g.Grown = Mathf.Clamp01(grown);
            g.way = g.transform.forward;
            g.clock = Random.value * 20f;
            g.bornBright = Random.value;
            g.Build();
            return g;
        }

        protected override void Hear(byte state, byte extra)
        {
            scared = (state & 1) != 0 ? 1f : 0f;
            dimmed = (state & 2) != 0;
            Grown = extra / 250f;
        }

        protected override void Think(VoxelWorld world, float dt)
        {
            scared -= dt;
            if (Time.time > nextLook)
            {
                nextLook = Time.time + Random.Range(1.2f, 2f);
                fed = NearUranium(world);
                dimmed = false;
                foreach (var m in All) if (m is Stalker && (m.transform.position - transform.position).magnitude < DeepSettings.StalkerFearsLight * 2.2f) dimmed = true;
            }
            if (fed) Grown = Mathf.Min(1f, Grown + dt / Mathf.Max(1f, DeepSettings.GrowSeconds));
            Vector3 go = Vector3.zero; float speed = 0f;
            if (scared > 0f)
            {
                go = away; speed = 4.6f;
                for (int i = 0; i < 6 && Blocked(world, go); i++) go = Quaternion.Euler(0f, 60f * (i % 2 == 0 ? i + 1 : -i), 0f) * away;
                if (Blocked(world, go)) speed = 0f;
            }
            else
            {
                rest -= dt;
                if (rest < -4f || rest < 0f && Blocked(world, way))
                {
                    rest = Random.Range(2.5f, 8f);
                    var home = Home - transform.position; home.y = 0f;
                    way = home.magnitude > 11f ? home.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                    for (int i = 0; i < 8 && Blocked(world, way); i++) way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                }
                if (rest < 0f && !Blocked(world, way)) { go = way; speed = .8f; }
            }
            Walk(world, go, speed, scared > 0f ? 400f : 110f, dt);
        }

        // A few dozen looks round it: there is a lot of it in a jungle's walls and floor.
        bool NearUranium(VoxelWorld world)
        {
            var c = Vector3Int.FloorToInt(transform.position);
            int r = Mathf.RoundToInt(DeepSettings.UraniumReach);
            for (int y = -4; y <= 5; y++) for (int z = -r; z <= r; z++) for (int x = -r; x <= r; x++)
                if ((x + y * 3 + z * 5 & 1) == 0 && world.TryGetBlock(c.x + x, c.y + y, c.z + z, out var b) && BlockInfo.BaseOre(b) == BlockType.UraniumOre) return true;
            return false;
        }

        public override void Hurt(int amount, Vector3 from)
        {
            away = transform.position - from; away.y = 0f;
            away = away.sqrMagnitude < .01f ? transform.forward : away.normalized;
            scared = 6f;
            base.Hurt(amount, from);
        }

        protected override void Drop(Vector3 at)
        {
            DroppedItems.Spawn(ItemStack.Of(ItemId.RawMeat, Grown > .5f ? 3 : 1), at);
            DroppedItems.Spawn(ItemStack.Of(ItemId.UraniumOreChunk, 1 + Mathf.RoundToInt(Grown * 2f)), at);
        }

        static readonly Color Spark = new Color(.45f, 1f, .62f);
        public override void Ouch() { flash = 1f; DeepSound.Moan(transform.position, 1.25f); HitSplat.Show(LightAt, Spark, false); }
        public override void Gone() { DeepSound.Moan(transform.position, .8f); HitSplat.Show(LightAt, Spark, true); }

        // ---- the look ---------------------------------------------------------------------------------------------------------------

        static Mesh bodyMesh, headMesh, legMesh, tailMesh, glowMesh, dotMesh;
        Material glow;
        Transform rig, head, tail;
        readonly Transform[] legs = new Transform[4];

        void Build()
        {
            if (bodyMesh == null) Meshes();
            glow = new Material(Shine);
            rig = new GameObject("Body").transform; rig.SetParent(transform, false);
            Part(rig, bodyMesh, Vector3.zero);
            Part(rig, glowMesh, Vector3.zero, glow);
            head = Part(rig, headMesh, new Vector3(0f, .30f, .36f));
            Part(head, dotMesh, Vector3.zero, glow);
            tail = Part(rig, tailMesh, new Vector3(0f, .27f, -.40f));
            for (int i = 0; i < 4; i++) legs[i] = Part(rig, legMesh, new Vector3(i % 2 == 0 ? -.19f : .19f, .16f, i < 2 ? .22f : -.24f));
            Pose(0f);
        }

        static void Meshes()
        {
            Color hide = C(0x35524A), hide2 = C(0x2A4139), belly = C(0x6B8876), nose = C(0x1D2C27), claw = C(0xA9B9A0);
            var m = new PixelMesh(71);
            m.Box(0f, .29f, 0f, .46f, .28f, .78f, hide);
            m.Box(0f, .43f, -.02f, .36f, .07f, .60f, hide2);
            m.Box(0f, .17f, 0f, .38f, .06f, .66f, belly);
            m.Box(0f, .29f, .40f, .30f, .20f, .10f, hide2);
            bodyMesh = m.ToMesh("Glowback body");
            m = new PixelMesh(72);
            m.Box(0f, .02f, .11f, .27f, .21f, .24f, hide);
            m.Box(0f, -.03f, .26f, .22f, .13f, .12f, belly);
            m.Flat(0f, .015f, .325f, .10f, .045f, .02f, nose);
            foreach (int s in new[] { -1, 1 }) { m.Box(s * .13f, .13f, .02f, .07f, .09f, .05f, hide2); m.Flat(s * .137f, .045f, .15f, .012f, .055f, .055f, nose); }
            headMesh = m.ToMesh("Glowback head");
            m = new PixelMesh(73);
            m.Box(0f, 0f, -.10f, .11f, .10f, .22f, hide2); m.Box(0f, .01f, -.24f, .07f, .06f, .12f, hide);
            tailMesh = m.ToMesh("Glowback tail");
            m = new PixelMesh(74);
            m.Box(0f, -.06f, 0f, .13f, .20f, .15f, hide2); m.Box(0f, -.145f, .02f, .15f, .035f, .18f, claw);
            legMesh = m.ToMesh("Glowback leg");
            // The crystals on its back: a ridge of them, the tallest in the middle, and small ones along the sides.
            Color bright = new Color(.80f, 1f, .86f), deep = new Color(.34f, .95f, .55f), pale = new Color(.58f, 1f, .72f);
            m = new PixelMesh(75);
            var rng = new System.Random(12);
            for (int i = 0; i < 15; i++)
            {
                float z = -.28f + (i % 5) * .135f, x = i < 5 ? 0f : (i < 10 ? -.13f : .13f), high = (i < 5 ? .30f : .17f) * (1f - Mathf.Abs(z) * 1.3f);
                var was = m.Frame;
                m.Turn(x + ((float)rng.NextDouble() - .5f) * .04f, .45f, z, ((float)rng.NextDouble() - .5f) * 26f, (float)rng.NextDouble() * 90f, -x * 190f);
                m.Flat(0f, high * .36f, 0f, .075f, high * .78f, .075f, deep);
                m.Flat(0f, high * .82f, 0f, .05f, high * .36f, .05f, i % 3 == 0 ? bright : pale);
                m.Frame = was;
            }
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) m.Flat(s * .232f, .30f + (i & 1) * .07f, -.27f + i * .17f, .012f, .045f, .045f, pale);
            glowMesh = m.ToMesh("Glowback crystals");
            m = new PixelMesh(76);
            foreach (int s in new[] { -1, 1 }) m.Flat(s * .146f, .06f, .165f, .008f, .022f, .022f, bright);
            m.Flat(0f, .135f, .08f, .04f, .02f, .10f, deep);
            dotMesh = m.ToMesh("Glowback eyes");
        }

        protected override void Pose(float dt)
        {
            bright = Mathf.MoveTowards(bright, dimmed ? 0f : 1f, dt * (dimmed ? .7f : .35f));
            float pulse = Mathf.Lerp(.22f, 1f, bright) * (.92f + .08f * Mathf.Sin(clock * 1.7f + bornBright * 9f));
            if (dimmed) pulse *= .75f + .25f * Mathf.PerlinNoise(clock * 9f, bornBright * 50f);   // it flickers: something is near
            glow.color = new Color(pulse, pulse, pulse, 1f);
            float size = Size, beat = stride * 5.5f / size, swing = Mathf.Clamp01(pace / .5f) * (pace > 2f ? 42f : 24f);
            rig.localScale = Vector3.one * size;
            rig.localPosition = new Vector3(0f, lift + Mathf.Abs(Mathf.Sin(beat)) * .02f * size, 0f);
            rig.localRotation = Quaternion.Euler(Mathf.Sin(beat) * 1.5f + flash * 10f, 0f, Mathf.Cos(beat) * 1.5f);
            for (int i = 0; i < 4; i++) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(beat + (i == 0 || i == 3 ? 0f : Mathf.PI)) * swing, 0f, 0f);
            float graze = pace < .15f ? Mathf.Clamp01(Mathf.Sin(clock * .45f + bornBright * 6f) * 2f - .6f) : 0f;   // now and then its nose goes down to the moss
            head.localRotation = Quaternion.Euler(graze * 38f, Mathf.Sin(clock * .7f) * 14f * (1f - graze), 0f);
            tail.localRotation = Quaternion.Euler(8f, Mathf.Sin(clock * 2.1f) * 16f, 0f);
            if (dt > 0f && Random.value < dt * .03f) DeepSound.Moan(transform.position, 1.1f - .3f * Grown);
        }

        void OnDestroy() { if (glow != null) Destroy(glow); }
    }
}
