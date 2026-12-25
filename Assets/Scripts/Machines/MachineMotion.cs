using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Autonomia
{
    /// <summary>
    /// The moving parts of machines at work (Oliver, 23 Dec 2026): glowing bars and fans in the electric furnaces, the ram of the
    /// ingot smasher, fire in the generator and the clay kiln, and a little smoke. Since 25 Dec 2026 also the
    /// toothed rollers of the macerators, the wheels of the extractors, the pumps' impellers and piston rods, the cutter of the
    /// automatic farms, bubbles in the refineries, the engine's rocker covers, the boiler's gauge, and how full a battery box is.
    /// The bodies are in the chunk's mesh (World/MachineShapes.cs).
    ///
    /// Made to cost next to nothing: only machines near the player have moving parts at all, one component runs them all, the
    /// meshes are shared by every machine of a kind, fire and heat are ready-made meshes shown in turn (nothing is
    /// rebuilt per frame), a part nobody sees is not touched, and all smoke and sparks are two particle systems.
    /// </summary>
    public sealed class MachineMotion : MonoBehaviour
    {
        // Parts appear GameSettings.MachineRange blocks from the player (30 unless changed), and go a little further away.
        const int Most = 40;                // never more machines than this at once (the nearest)
        const int FireFrames = 8, HeatSteps = 8;

        static MachineMotion instance;
        static Material material;

        /// <summary>Machines that have moving parts.</summary>
        public static bool Moves(BlockType t) => t == BlockType.ClayKiln || t == BlockType.Generator || t == BlockType.GasolineGenerator ||
            t == BlockType.ElectricFurnace || t == BlockType.IndustrialElectricFurnace || t == BlockType.IngotSmasher ||
            t == BlockType.TitaniumFurnace || t == BlockType.TitaniumGenerator || t == BlockType.TitaniumSmasher ||
            Rolls(t) || Machines.IsRefinery(t) || Machines.IsExtractor(t) || Machines.IsAutoFarm(t) || Pumps(t) || Gauged(t);

        static bool Rolls(BlockType t) => t == BlockType.Macerator || t == BlockType.IndustrialMacerator || t == BlockType.TitaniumMacerator;
        static bool Pumps(BlockType t) => t == BlockType.ItemPump || t == BlockType.FluidPump || t == BlockType.GroundPump;
        static bool Burns(BlockType t) => t == BlockType.Generator || t == BlockType.ClayKiln;
        /// <summary>Battery boxes with lights that show the charge. Nothing on them moves.</summary>
        public static bool Gauged(BlockType t) => t == BlockType.BatteryBox || t == BlockType.IndustrialBatteryBox || t == BlockType.AdvancedIndustrialBatteryBox;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (instance == null) instance = new GameObject("Machine motion").AddComponent<MachineMotion>(); }

        // ---- meshes ---------------------------------------------------------------------------------------------

        /// <summary>
        /// Boxes in the measure of MachineShapes: pixels, x right, y down from the top left corner of the face, d out of it.
        /// The object they hang on stands in the face's lower left corner and looks into the machine.
        /// </summary>
        sealed class Parts
        {
            readonly List<Vector3> v = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();

            void Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 colour)
            {
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(d); v.Add(e);
                for (int i = 0; i < 4; i++) { c.Add(colour); uv.Add(new Vector2(0.5f, 0.5f)); }
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }

            static Color32 Mix(Color colour, float k, Color32 light) =>
                new Color32((byte)Mathf.Clamp(colour.r * k * light.r, 0, 255), (byte)Mathf.Clamp(colour.g * k * light.g, 0, 255), (byte)Mathf.Clamp(colour.b * k * light.b, 0, 255), light.a);
            static readonly Color32 Shine = new Color32(255, 255, 255, 0);

            /// <summary>glow: it lights itself, day and night (vertex alpha 0, as in the world mesh). The back is never drawn.</summary>
            public Parts Box(float x0, float y0, float x1, float y1, float d0, float d1, Color colour, Color32 light, bool glow = false)
            {
                Vector3 P(float x, float y, float d) => new Vector3(x / 32f, -y / 32f, -d / 32f);
                if (glow) light = Shine;
                float up = glow ? 1f : 1f, front = glow ? 1f : 0.74f, side = glow ? 0.94f : 0.8f, down = glow ? 0.9f : 0.5f;
                Face(P(x0, y1, d1), P(x0, y0, d1), P(x1, y0, d1), P(x1, y1, d1), Mix(colour, front, light));
                Face(P(x0, y1, d0), P(x0, y0, d0), P(x0, y0, d1), P(x0, y1, d1), Mix(colour, side, light));
                Face(P(x1, y1, d1), P(x1, y0, d1), P(x1, y0, d0), P(x1, y1, d0), Mix(colour, side, light));
                Face(P(x0, y0, d1), P(x0, y0, d0), P(x1, y0, d0), P(x1, y0, d1), Mix(colour, up, light));
                Face(P(x0, y1, d0), P(x0, y1, d1), P(x1, y1, d1), P(x1, y1, d0), Mix(colour, down, light));
                return this;
            }

            /// <summary>Only what faces out.</summary>
            public Parts Sheet(float x0, float y0, float x1, float y1, float d, Color colour)
            {
                Vector3 P(float x, float y) => new Vector3(x / 32f, -y / 32f, -d / 32f);
                Face(P(x0, y1), P(x0, y0), P(x1, y0), P(x1, y1), Mix(colour, 1f, Shine));
                return this;
            }

            /// <summary>One blade of a fan round the middle (0, 0), a turned quad.</summary>
            public Parts Blade(float angle, float r, float w, float d, Color colour, Color32 light)
            {
                Vector3 P(float along, float across, float depth)
                {
                    float s = Mathf.Sin(angle), k = Mathf.Cos(angle);
                    return new Vector3((s * along + k * across) / 32f, (k * along - s * across) / 32f, -(d + depth) / 32f);
                }
                Face(P(0.8f, -w * 0.45f, 0f), P(r, -w, 0f), P(r, w, 0.9f), P(0.8f, w * 0.45f, 0.5f), Mix(colour, 0.85f, light));
                return this;
            }

            /// <summary>A roller lying along x, round (0, 0): eight sides, and rings of teeth, each ring turned a little on from the last.</summary>
            public Parts Roller(float x0, float x1, float r, float teeth, int rings, Color metal, Color tooth, Color32 light)
            {
                // At angle a (0 up, a quarter turn is out of the face), so far from the axle and so far along the way round.
                Vector3 P(float x, float a, float far, float on) =>
                    new Vector3(x / 32f, (Mathf.Cos(a) * far - Mathf.Sin(a) * on) / 32f, -(Mathf.Sin(a) * far + Mathf.Cos(a) * on) / 32f);
                const float eighth = Mathf.PI / 4f;
                for (int i = 0; i < 8; i++)
                    Face(P(x0, (i + 1) * eighth, r, 0), P(x0, i * eighth, r, 0), P(x1, i * eighth, r, 0), P(x1, (i + 1) * eighth, r, 0), Mix(metal, i % 2 == 0 ? 0.62f : 0.74f, light));
                float step = (x1 - x0) / rings;
                for (int k = 0; k < rings; k++)
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + k * 0.55f, l = x0 + step * (k + 0.2f), h = x0 + step * (k + 0.8f), w = 0.75f, low = r * 0.85f;
                        Face(P(l, a, teeth, w), P(l, a, teeth, -w), P(h, a, teeth, -w), P(h, a, teeth, w), Mix(tooth, 1f, light));
                        Face(P(l, a, low, w * 1.5f), P(l, a, teeth, w), P(h, a, teeth, w), P(h, a, low, w * 1.5f), Mix(tooth, 0.62f, light));
                        Face(P(l, a, teeth, -w), P(l, a, low, -w * 1.5f), P(h, a, low, -w * 1.5f), P(h, a, teeth, -w), Mix(tooth, 0.88f, light));
                        Face(P(l, a, low, w * 1.5f), P(l, a, low, -w * 1.5f), P(l, a, teeth, -w), P(l, a, teeth, w), Mix(tooth, 0.75f, light));
                        Face(P(h, a, teeth, w), P(h, a, teeth, -w), P(h, a, low, -w * 1.5f), P(h, a, low, w * 1.5f), Mix(tooth, 0.75f, light));
                    }
                return this;
            }

            /// <summary>A wheel that looks out of the face, round (0, 0), with four dark spokes so that you see it turn.</summary>
            public Parts Wheel(float r, float d0, float d1, Color metal, Color32 light)
            {
                const int n = 12;
                Vector3 P(int i, float far, float d) { float a = i * Mathf.PI * 2f / n; return new Vector3(Mathf.Sin(a) * far / 32f, Mathf.Cos(a) * far / 32f, -d / 32f); }
                for (int i = 0; i < n; i++) Face(P(i, r, d1), P(i, r, d0), P(i + 1, r, d0), P(i + 1, r, d1), Mix(metal, 0.66f, light));
                for (int i = 0; i < n; i += 2) Face(P(0, 0f, d1), P(i, r, d1), P(i + 1, r, d1), P(i + 2, r, d1), Mix(metal, 0.86f, light));
                for (int i = 0; i < 4; i++) Face(P(i * 3, r * 0.3f, d1 + 0.1f), P(i * 3, r * 0.86f, d1 + 0.1f), P(i * 3 + 1, r * 0.86f, d1 + 0.1f), P(i * 3 + 1, r * 0.3f, d1 + 0.1f), Mix(Dark, 0.8f, light));
                return Box(-r * 0.22f, -r * 0.22f, r * 0.22f, r * 0.22f, d1, d1 + 0.8f, Copper, light);
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        // Every mesh once for each light it stands in (a few: daylight, and the darkness of a few depths of cave).
        static readonly Dictionary<(string, int, int), Mesh> meshes = new Dictionary<(string, int, int), Mesh>();
        static int Key(Color32 l) => l.r >> 2 | l.g >> 2 << 6 | l.b >> 2 << 12 | l.a >> 2 << 18;

        static Mesh Get(string name, int step, Color32 light, System.Action<Parts> make)
        {
            var key = (name, step, Key(light));
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var p = new Parts();
            make(p);
            return meshes[key] = p.Done(name);
        }

        static readonly Color Steel = new Color(0.62f, 0.65f, 0.63f), Dark = new Color(0.30f, 0.34f, 0.37f), Copper = new Color(0.74f, 0.42f, 0.25f);
        static readonly Color32 NoLight = new Color32(0, 0, 0, 0);   // for things that only glow: one mesh everywhere

        /// <summary>Glowing metal: 0 just red, 1 nearly white.</summary>
        static Color HeatColour(float h) => h < 0.5f ? Color.Lerp(new Color(0.34f, 0.07f, 0.04f), new Color(0.98f, 0.36f, 0.10f), h * 2f) : Color.Lerp(new Color(0.98f, 0.36f, 0.10f), new Color(1f, 0.86f, 0.46f), h * 2f - 1f);

        static Mesh[] Heat(string name, System.Action<Parts, float> make)
        {
            var all = new Mesh[HeatSteps];
            for (int i = 0; i < HeatSteps; i++) { float h = i / (HeatSteps - 1f); all[i] = Get(name, i, NoLight, p => make(p, h)); }
            return all;
        }

        /// <summary>Flames as columns two pixels wide, in frames that run round without a jump. Yellow at the foot, red at the tip.</summary>
        static Mesh[] Fire(string name, float x0, float x1, float foot, float tall, float back, float front)
        {
            var all = new Mesh[FireFrames];
            for (int i = 0; i < FireFrames; i++)
            {
                float turn = i * Mathf.PI * 2f / FireFrames;
                all[i] = Get(name, i, NoLight, p =>
                {
                    for (int layer = 0; layer < 2; layer++)
                    {
                        float d = layer == 0 ? back : front, big = layer == 0 ? 1f : 0.62f;
                        int k = 0;
                        for (float x = x0 + layer; x + 1.9f <= x1; x += 2f, k++)
                        {
                            float middle = 1f - 0.55f * Mathf.Abs((x + 1f - x0) / (x1 - x0) * 2f - 1f);
                            float phase = BlockAtlas.Hash(k, layer, 1401) * 6.28f, jump = 0.5f + 0.5f * BlockAtlas.Hash(k, layer, 1402);
                            float h = tall * big * middle * (0.66f + 0.24f * jump * Mathf.Sin(turn + phase) + 0.12f * Mathf.Sin(2f * turn + phase * 1.7f));
                            p.Sheet(x, foot - h, x + 2f, foot - h * 0.72f, d, new Color(0.86f, 0.24f, 0.09f));
                            p.Sheet(x, foot - h * 0.72f, x + 2f, foot - h * 0.34f, d, new Color(0.97f, 0.50f, 0.14f));
                            p.Sheet(x, foot - h * 0.34f, x + 2f, foot, d, new Color(1f, 0.84f, 0.40f));
                        }
                    }
                });
            }
            return all;
        }

        /// <summary>The titanium turbine: eleven narrow blades round a violet nose.</summary>
        static Mesh Turbine(Color32 light) => Get("Turbine", 0, light, p =>
        {
            for (int i = 0; i < 11; i++) p.Blade(i * Mathf.PI * 2f / 11f, 9.6f, 1.7f, 0f, i % 2 == 0 ? new Color(0.74f, 0.79f, 0.90f) : new Color(0.60f, 0.65f, 0.80f), light);
            p.Box(-2.4f, -2.4f, 2.4f, 2.4f, 0f, 1.6f, new Color(0.49f, 0.43f, 0.84f), light);
            p.Box(-1.2f, -1.2f, 1.2f, 1.2f, 1.6f, 2.6f, new Color(0.74f, 0.79f, 0.90f), light);
        });

        /// <summary>Hotter than the other furnaces: from dark violet over blue to white.</summary>
        static Color PlasmaColour(float h) => h < 0.5f ? Color.Lerp(new Color(0.16f, 0.10f, 0.34f), new Color(0.52f, 0.42f, 1f), h * 2f) : Color.Lerp(new Color(0.52f, 0.42f, 1f), new Color(0.86f, 0.97f, 1f), h * 2f - 1f);

        static Mesh Fan(float r, Color32 light, Color metal, int blades = 4) => Get("Fan " + r + metal, blades, light, p =>
        {
            for (int i = 0; i < blades; i++) p.Blade(i * Mathf.PI * 2f / blades, r, r * 1.44f / blades, 0f, i % 2 == 0 ? metal : metal * 0.86f, light);
            float hub = Mathf.Max(1.1f, r * 0.2f);
            p.Box(-hub, -hub, hub, hub, 0f, 1.5f, Dark, light);
        });

        static readonly Color Violet = new Color(0.49f, 0.43f, 0.84f), PaleMetal = new Color(0.74f, 0.79f, 0.90f), Diamond = new Color(0.62f, 0.93f, 1f),
            Brass = new Color(0.70f, 0.48f, 0.26f), Gold = new Color(0.85f, 0.68f, 0.26f), Teal = new Color(0.44f, 0.71f, 0.77f);

        // ---- one machine ------------------------------------------------------------------------------------------

        sealed class Rig
        {
            public BlockEntity E;
            public GameObject Root;
            public Vector3Int Facing;
            public Color32 Light;
            public float Warm;                    // 0 cold .. 1 working for a while
            public float Clock, NextPuff;
            public int Shown = -1;
            public bool Struck;
            public bool Covered;                  // something stands on its lid: the ram's rod must not poke through
            public float Down;                    // where the ram is, 0 up .. 1 down
            public float Turn;                    // seconds at work: runs down with the machine, so that nothing stops with a jerk
            public readonly List<Renderer> All = new List<Renderer>();
            public readonly List<(Transform part, Vector3 axis, float speed)> Spins = new List<(Transform, Vector3, float)>();   // degrees a second
            public readonly List<(Transform part, Vector3 at, Vector3 way, System.Func<float, float> path)> Slides = new List<(Transform, Vector3, Vector3, System.Func<float, float>)>();
            public readonly List<Transform> Bubbles = new List<Transform>(), Needles = new List<Transform>();
            public readonly List<Renderer> Lamps = new List<Renderer>();
            public readonly List<Transform> Rams = new List<Transform>(), Rods = new List<Transform>(), Ingots = new List<Transform>();
            public readonly List<MeshFilter> Hot = new List<MeshFilter>();
            public readonly List<Renderer> HotLook = new List<Renderer>();
            public Mesh[] Steps;                  // fire frames or heat steps
            public Renderer Seen;                 // any part, to ask whether it is on the screen
            public readonly List<Vector3> Mouths = new List<Vector3>();   // the middle of each front, for its light
            public Vector3 Out;
        }

        readonly Dictionary<BlockEntity, Rig> rigs = new Dictionary<BlockEntity, Rig>();
        readonly List<(float d, BlockEntity e)> near = new List<(float, BlockEntity)>();
        readonly List<BlockEntity> gone = new List<BlockEntity>();
        float look;

        static Transform Part(Rig rig, Transform parent, string name, Mesh mesh, float x, float y, float d)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x / 32f, -y / 32f, -d / 32f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (rig.Seen == null) rig.Seen = r;
            rig.All.Add(r);
            return go.transform;
        }

        static void Glow(Rig rig, Transform parent, Mesh first)
        {
            var t = Part(rig, parent, "Glow", first, 0, 0, 0);
            var r = t.GetComponent<MeshRenderer>();
            r.enabled = false;
            rig.Hot.Add(t.GetComponent<MeshFilter>()); rig.HotLook.Add(r);
        }

        static void Spin(Rig rig, Transform part, Vector3 axis, float speed) => rig.Spins.Add((part, axis, speed));

        // Two toothed rollers that pull the ore down between them. down: they lie one under the other.
        static void Rollers(Rig rig, Transform parent, Mesh mesh, float x, float y, float apart, float d)
        {
            Spin(rig, Part(rig, parent, "Roller", mesh, x, y, d), Vector3.right, -170f);
            Spin(rig, Part(rig, parent, "Roller", mesh, x, y + apart, d), Vector3.right, 170f);
        }

        static void Lamp(Rig rig, Transform face)
        {
            var at = MachineShapes.LampOf(rig.E.Type);
            var r = Part(rig, face, "Lamp", Get("Lamp", 0, NoLight, p => p.Sheet(0.5f, 0.5f, 2f, 2f, 1.15f, new Color(0.45f, 1f, 0.55f))), at.x, at.y, 0).GetComponent<Renderer>();
            r.enabled = false;
            rig.Lamps.Add(r);
        }

        // Bubbles that rise behind a sight glass, from y1 up to y0.
        static void Bubbles(Rig rig, Transform face, float x0, float x1, float y0, float y1, float d)
        {
            var mesh = Get("Bubble", 0, rig.Light, p => p.Box(-0.7f, -0.7f, 0.7f, 0.7f, 0f, 0.5f, new Color(1f, 0.86f, 0.55f), rig.Light));
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Lerp(x0, x1, (i * 5 % 4 + 0.5f) / 4f), begin = i * 0.27f, speed = 0.34f + 0.07f * (i % 3);
                var part = Part(rig, face, "Bubble", mesh, x, y1, d);
                rig.Slides.Add((part, part.localPosition, new Vector3(0, (y1 - y0) / 32f, 0), t => Mathf.Repeat(t * speed + begin, 1f)));
                rig.Bubbles.Add(part);
            }
        }

        static Rig Make(BlockEntity e, Color32 light)
        {
            var rig = new Rig { E = e, Facing = e.Facing, Light = light, Clock = BlockAtlas.Hash(e.Pos.x, e.Pos.z, 1403) * 5f };
            rig.Root = new GameObject("Moving parts of " + e.Type);
            rig.Root.transform.SetParent(instance.transform, false);
            rig.Root.transform.position = e.Pos;
            int front = Machines.FaceOf(e.Facing);
            // A machine from an old world has no front of its own: it shows one on both z sides, so its parts are there twice.
            foreach (int f in front >= 0 ? new[] { front } : new[] { 5, 4 })
            {
                ChunkMesher.FaceFrame(f, -1, out var corner, out _, out var up, out var outward);
                var face = new GameObject("Front").transform;
                face.SetParent(rig.Root.transform, false);
                face.localPosition = corner + up;                     // the top left corner
                face.localRotation = Quaternion.LookRotation(-outward, Vector3.up);
                rig.Mouths.Add(e.Pos + Vector3.one * 0.5f + outward * 0.75f - up * 0.15f);
                rig.Out = outward;
                switch (e.Type)
                {
                    case BlockType.ElectricFurnace:
                        rig.Steps = Heat("Bars", (p, h) =>
                        {
                            var c = HeatColour(h);
                            for (int i = 0; i < 5; i++) p.Box(6.7f + i * 4.1f, 15.1f, 8.9f + i * 4.1f, 26.9f, -6.3f, -4.4f, c, NoLight, true);
                            p.Sheet(5, 15, 27, 27, -7.9f, new Color(0.62f * h + 0.05f, 0.17f * h + 0.02f, 0.05f * h + 0.01f));     // the back wall in their light
                            p.Sheet(25.1f, 5.9f, 26.5f, 7.3f, 1.95f, Color.Lerp(new Color(0.2f, 0.5f, 0.45f), new Color(0.55f, 1f, 0.90f), h));  // the lamp
                            for (int i = 0; i < 4; i++) p.Sheet(18.7f + i * 1.15f, 8.3f - (0.4f + i * 5 % 3) * h, 19.5f + i * 1.15f, 8.6f, 1.36f, new Color(1f, 0.70f, 0.25f));
                        });
                        Glow(rig, face, rig.Steps[0]);
                        Spin(rig, Part(rig, face, "Fan", Fan(3.4f, light, Steel), 8.5f, 8.7f, -2.4f), Vector3.back, 540f);
                        break;
                    case BlockType.IndustrialElectricFurnace:
                        rig.Steps = Heat("Rods", (p, h) =>
                        {
                            var c = HeatColour(Mathf.Min(1f, h * 1.12f));
                            for (int i = 0; i < 3; i++) p.Box(6.5f, 14.6f + i * 4.2f, 25.5f, 17.1f + i * 4.2f, -7.1f, -4.6f, c, NoLight, true);
                            p.Sheet(4.5f, 13, 27.5f, 27, -8.9f, new Color(0.72f * h + 0.05f, 0.22f * h + 0.02f, 0.06f * h + 0.01f));
                            for (int i = 0; i < 3; i++) p.Sheet(15f, 5.2f + i * 1.9f, 17f, 6.4f + i * 1.9f, 1.26f, h * 3f > i ? new Color(0.55f, 1f, 0.90f) : new Color(0.1f, 0.25f, 0.24f));
                        });
                        Glow(rig, face, rig.Steps[0]);
                        foreach (float x in new[] { 8.5f, 23.5f }) Spin(rig, Part(rig, face, "Fan", Fan(2.9f, light, Copper), x, 7.5f, -2.4f), Vector3.back, 860f);
                        break;
                    case BlockType.TitaniumFurnace:
                        rig.Steps = Heat("Plasma", (p, h) =>
                        {
                            for (int i = 0; i < 4; i++) p.Box(6.9f + i * 4.9f, 12.1f, 9.5f + i * 4.9f, 26.9f, -7.1f, -4.6f, PlasmaColour(h), NoLight, true);
                            p.Sheet(5, 12, 27, 27, -8.9f, new Color(0.34f * h + 0.03f, 0.26f * h + 0.02f, 0.78f * h + 0.05f));
                            for (int i = 0; i < 5; i++) p.Sheet(7f + i * 1.75f, 7.6f - (1.2f + i * 7 % 3) * 0.85f * h, 8.2f + i * 1.75f, 7.8f, 1.5f, new Color(0.62f, 0.93f, 1f));
                        });
                        Glow(rig, face, rig.Steps[0]);
                        break;
                    case BlockType.TitaniumGenerator:
                        Spin(rig, Part(rig, face, "Turbine", Turbine(light), 16f, 15f, -3.4f), Vector3.back, 860f);
                        break;
                    case BlockType.GasolineGenerator:
                        Spin(rig, Part(rig, face, "Fan", Fan(6.6f, light, Copper, 6), 11.5f, 16f, -3.2f), Vector3.back, 860f);
                        break;
                    case BlockType.Generator:
                        rig.Steps = Fire("Boiler fire", 5.6f, 26.4f, 26.2f, 10.5f, -6.2f, -1.7f);
                        Glow(rig, face, rig.Steps[0]);
                        rig.Needles.Add(Part(rig, face, "Needle", Get("Needle", 0, light, p => p.Box(-0.35f, -2.5f, 0.35f, 0.7f, 0f, 0.3f, new Color(0.72f, 0.18f, 0.12f), light)), 8.6f, 8.6f, 1.62f));
                        break;
                    case BlockType.Macerator:
                    case BlockType.IndustrialMacerator:
                    case BlockType.TitaniumMacerator:
                    {
                        bool best = e.Type == BlockType.TitaniumMacerator;
                        Color metal = best ? Violet : Steel, tooth = best ? Diamond : e.Type == BlockType.IndustrialMacerator ? Gold : PaleMetal;
                        Rollers(rig, face, Get("Rollers " + e.Type, 0, light, p => p.Roller(-9.5f, 9.5f, 2.9f, 3.7f, 6, metal, tooth, light)), 16f, 9.6f, 7.8f, -4.3f);
                        if (!best) Lamp(rig, face);
                        break;
                    }
                    case BlockType.RubberExtractor:
                    case BlockType.TitaniumExtractor:
                    {
                        var wheel = Get("Wheel " + e.Type, 0, light, p => p.Wheel(4.7f, -2.6f, 0f, e.Type == BlockType.TitaniumExtractor ? PaleMetal : Steel, light));
                        Spin(rig, Part(rig, face, "Wheel", wheel, 10.7f, 22.5f, -1f), Vector3.back, 150f);
                        Spin(rig, Part(rig, face, "Wheel", wheel, 21.3f, 22.5f, -1f), Vector3.back, -150f);
                        break;
                    }
                    case BlockType.ItemPump:
                    case BlockType.FluidPump:
                        Spin(rig, Part(rig, face, "Impeller", Fan(8f, light, e.Type == BlockType.FluidPump ? Teal : Copper, 6), 16f, 15.8f, -3f), Vector3.back, 420f);
                        Lamp(rig, face);
                        break;
                    case BlockType.GroundPump:
                        for (int i = 0; i < 2; i++)
                        {
                            float begin = i * Mathf.PI;
                            var rod = Part(rig, face, "Piston", Get("Piston", 0, light, p => p.Box(-1.1f, 1.6f, 1.1f, 11f, -1f, 1f, PaleMetal, light).Box(-2.6f, 0f, 2.6f, 1.8f, -1.4f, 1.4f, Dark, light)), 11f + i * 10f, 6f, -2.9f);
                            rig.Slides.Add((rod, rod.localPosition, new Vector3(0, -6f / 32f, 0), t => 0.5f + 0.5f * Mathf.Sin(t * 4.2f + begin)));
                        }
                        break;
                    case BlockType.Refinery: Bubbles(rig, face, 6.2f, 12.8f, 9f, 24f, -2.6f); break;
                    case BlockType.TitaniumRefinery: foreach (float x in new[] { 5f, 18f }) Bubbles(rig, face, x + 1.2f, x + 7.8f, 8f, 21f, -2.2f); break;
                    case BlockType.AutoFarm:
                    case BlockType.IndustrialAutoFarm:
                    case BlockType.AdvancedAutoFarm:
                    {
                        var arm = Part(rig, face, "Cutter", Get("Cutter", 0, light, p => p.Box(-1.8f, -1.2f, 1.8f, 1.4f, 0f, 1.4f, Copper, light).Box(-0.5f, 1.4f, 0.5f, 7.6f, 0.2f, 1f, Steel, light).Box(-2.4f, 7.6f, 2.4f, 8.6f, 0f, 1.2f, PaleMetal, light)), 7f, 8f, -1.8f);
                        rig.Slides.Add((arm, arm.localPosition, new Vector3(18f / 32f, 0, 0), t => Mathf.SmoothStep(0f, 1f, Mathf.PingPong(t * 0.45f, 1f))));
                        Lamp(rig, face);
                        break;
                    }
                    case BlockType.BatteryBox:
                    case BlockType.IndustrialBatteryBox:
                    case BlockType.AdvancedIndustrialBatteryBox:
                        rig.Steps = new Mesh[Machines.ChargeLights];
                        for (int n = 0; n < rig.Steps.Length; n++)
                        {
                            int lit = n + 1;
                            rig.Steps[n] = Get("Charge", lit, NoLight, p =>
                            {
                                var c = lit <= 1 ? new Color(1f, 0.32f, 0.20f) : lit <= 3 ? new Color(1f, 0.74f, 0.28f) : new Color(0.42f, 0.95f, 0.52f);
                                for (int i = 0; i < lit; i++) p.Sheet(6.6f + i * 2.4f, 23.8f, 8.4f + i * 2.4f, 26f, 1.2f, c);
                            });
                        }
                        Glow(rig, face, rig.Steps[0]);
                        break;
                    case BlockType.ClayKiln:
                        rig.Steps = Fire("Kiln fire", 8.6f, 23.4f, 22.2f, 10.5f, -6.5f, -1.4f);
                        Glow(rig, face, rig.Steps[0]);
                        break;
                    case BlockType.TitaniumSmasher:
                    case BlockType.IngotSmasher:
                        rig.Rams.Add(Part(rig, face, "Ram", Get("Ram", 0, light, p =>
                        {
                            p.Box(6.4f, 0.5f, 25.6f, 2.4f, -8.6f, -3.4f, Dark, light);                      // its yoke round the columns
                            p.Box(9, 2.4f, 23, 7f, -9.4f, -2.6f, Steel, light);                             // the hammer
                            p.Box(9.6f, 7f, 22.4f, 7.9f, -9f, -3f, Copper, light);
                        }), 0, 0, 0));
                        rig.Rods.Add(Part(rig, rig.Rams[rig.Rams.Count - 1], "Rod", Get("Ram rod", 0, light, p => p.Box(14, -RodLength, 18, 0f, -7.6f, -4.4f, Steel * 1.1f, light)), 0, 0.5f, 0));   // up through the lid
                        var ingot = Part(rig, face, "Ingot", Get("Hot ingot", 0, NoLight, p =>
                        {
                            p.Box(-4f, -2.6f, 4f, 0f, -1.9f, 1.9f, new Color(1f, 0.50f, 0.14f), NoLight, true);
                            p.Box(-3f, -2.9f, 3f, -2.6f, -1.3f, 1.3f, new Color(1f, 0.82f, 0.42f), NoLight, true);
                        }), 16, 21.8f, -6.1f);
                        ingot.GetComponent<Renderer>().enabled = false;
                        rig.Ingots.Add(ingot);
                        break;
                }
            }
            Top(rig, e, front, light);
            Pose(rig, 0f);
            return rig;
        }

        // What moves on the lid: the rollers down in a macerator's hopper, and the rocker covers of the engine.
        static void Top(Rig rig, BlockEntity e, int front, Color32 light)
        {
            if (!Rolls(e.Type) && e.Type != BlockType.GasolineGenerator) return;
            ChunkMesher.FaceFrame(0, front, out var corner, out _, out var up, out var outward);
            var lid = new GameObject("Lid").transform;
            lid.SetParent(rig.Root.transform, false);
            lid.localPosition = corner + up;
            lid.localRotation = Quaternion.LookRotation(-outward, up);
            if (Rolls(e.Type))
            {
                bool best = e.Type == BlockType.TitaniumMacerator;
                Color metal = best ? Violet : Steel, tooth = best ? Diamond : e.Type == BlockType.IndustrialMacerator ? Gold : PaleMetal;
                Rollers(rig, lid, Get("Hopper rollers " + e.Type, 0, light, p => p.Roller(-6.9f, 6.9f, 2.5f, 3.2f, 5, metal, tooth, light)), 16f, 12.6f, 6.8f, -4f);
                return;
            }
            var cover = Get("Rocker cover", 0, light, p => p.Box(-3.2f, -2.2f, 3.2f, 2.2f, -1f, 1.4f, Brass, light).Box(-0.8f, -0.8f, 0.8f, 0.8f, 1.4f, 2.2f, Dark, light));
            for (int i = 0; i < 4; i++)
            {
                float begin = i * Mathf.PI / 2f;
                var part = Part(rig, lid, "Rocker cover", cover, i % 2 == 0 ? 12.2f : 19.8f, i < 2 ? 15.5f : 23.1f, 3.4f);
                rig.Slides.Add((part, part.localPosition, new Vector3(0, 0, -1.1f / 32f), t => Mathf.Max(0f, Mathf.Sin(t * 19f + begin))));
            }
        }

        const float Stroke = 1.3f;   // seconds from blow to blow
        const float Fall = 11f;      // pixels the ram falls: from 2.4 under the lid down to the metal

        /// <summary>Where the ram is in its stroke: 0 up, 1 on the metal. Slowly up, a moment's wait, and down with a bang.</summary>
        static float RamAt(float t)
        {
            if (t < 0.12f) return 1f;
            if (t < 0.62f) return 1f - Mathf.SmoothStep(0f, 1f, (t - 0.12f) / 0.5f);
            if (t < 0.86f) return 0f;
            float k = (t - 0.86f) / 0.14f;
            return k * k;
        }

        const float RodLength = 14.5f;

        static void Pose(Rig rig, float down)
        {
            rig.Down = down;
            // Under a pipe or a block the rod ends at the lid.
            foreach (var rod in rig.Rods) rod.localScale = new Vector3(1f, rig.Covered ? (0.5f + down * Fall + 0.5f) / RodLength : 1f, 1f);
            foreach (var ram in rig.Rams) ram.localPosition = new Vector3(0f, -(0.5f + down * Fall) / 32f, 0f);
        }

        void Run(Rig rig, float dt)
        {
            var type = rig.E.Type;
            if (Gauged(type)) { Show(rig, Machines.ChargeOf(rig.E) - 1); return; }
            bool works = Pretend || Machines.Works(rig.E);
            bool fire = Burns(type);
            float was = rig.Warm;
            rig.Warm = Mathf.MoveTowards(rig.Warm, works ? 1f : 0f, dt / (fire ? 0.5f : works ? 1.6f : 2.4f));
            if (rig.Warm <= 0f && was <= 0f && !works) return;        // idle: nothing to do
            rig.Clock += dt;
            rig.Turn += dt * rig.Warm;
            if (works && (rig.NextPuff -= dt) <= 0f) Puff(rig);
            // Out of sight it rests, but the last step to cold is always taken: a fire that went out behind your back must not burn on.
            if (rig.Seen == null || rig.Warm > 0f && !rig.Seen.isVisible && !AnyVisible(rig)) return;

            foreach (var (part, axis, speed) in rig.Spins) part.Rotate(axis, dt * rig.Warm * speed, Space.Self);
            foreach (var (part, at, way, path) in rig.Slides) part.localPosition = at + way * path(rig.Turn);
            foreach (var bubble in rig.Bubbles) bubble.localScale = Vector3.one * rig.Warm;
            foreach (var needle in rig.Needles) needle.localRotation = Quaternion.Euler(0f, 0f, 120f - rig.Warm * (175f + 7f * Mathf.Sin(rig.Clock * 5.3f) + 4f * Mathf.Sin(rig.Clock * 13.7f)));
            foreach (var lamp in rig.Lamps) lamp.enabled = works;
            if (type == BlockType.IngotSmasher || type == BlockType.TitaniumSmasher)
            {
                float t = Mathf.Repeat(rig.Clock / (type == BlockType.TitaniumSmasher ? Stroke * 0.5f : Stroke), 1f), at = RamAt(t) * rig.Warm;
                Pose(rig, at);
                bool hit = t < 0.12f && works && rig.Warm > 0.95f;
                for (int i = 0; i < rig.Ingots.Count; i++)
                {
                    rig.Ingots[i].GetComponent<Renderer>().enabled = works;
                    // Pressed flat while the ram is on it; the next one lies there when the ram is up again.
                    bool flat = t < 0.40f;
                    rig.Ingots[i].localScale = flat ? new Vector3(1.32f, 0.34f, 1.25f) : Vector3.one;
                    if (hit && !rig.Struck) Sparks(rig.Ingots[i].position, rig.Ingots[i].forward * -1f);
                }
                rig.Struck = hit;
                return;
            }
            if (rig.Steps == null) return;
            int step;
            if (fire) step = rig.Warm < 0.3f ? -1 : (int)(rig.Clock * 11f) % FireFrames;
            else step = rig.Warm < 0.06f ? -1 : Mathf.Clamp(Mathf.RoundToInt((rig.Warm - 0.10f * rig.Warm * (0.5f + 0.5f * Mathf.Sin(rig.Clock * 3.1f))) * (HeatSteps - 1)), 0, HeatSteps - 1);
            Show(rig, step);
        }

        /// <summary>One of the ready-made pictures of its fire, heat or charge; -1 for none.</summary>
        static void Show(Rig rig, int step)
        {
            if (step == rig.Shown) return;
            rig.Shown = step;
            for (int i = 0; i < rig.Hot.Count; i++)
            {
                rig.HotLook[i].enabled = step >= 0;
                if (step >= 0) rig.Hot[i].sharedMesh = rig.Steps[step];
            }
        }

        static bool AnyVisible(Rig rig)
        {
            foreach (var r in rig.HotLook) if (!r.enabled) return true;
            foreach (var r in rig.All) if (r.isVisible) return true;
            return false;
        }

        // ---- smoke and sparks ----------------------------------------------------------------------------------------

        ParticleSystem smoke, sparks;

        ParticleSystem System(string name, int most, float gravity, AnimationCurve size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.maxParticles = most; main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var over = ps.sizeOverLifetime; over.enabled = true; over.size = new ParticleSystem.MinMaxCurve(1f, size);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        void Puff(Rig rig)
        {
            var type = rig.E.Type;
            rig.NextPuff = Random.Range(0.35f, 0.6f);
            if (type != BlockType.Generator && type != BlockType.GasolineGenerator && type != BlockType.TitaniumGenerator && type != BlockType.ClayKiln || Random.value > GameSettings.Particles) return;
            var p = rig.E.Pos;
            var world = VoxelWorld.Instance;
            if (world == null || BlockInfo.IsOpaque(world.GetBlock(p.x, p.y + 1, p.z))) return;   // built over: the smoke has nowhere to go
            if (smoke == null) smoke = System("Machine smoke", 160, -0.02f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.5f)));
            // The chimneys of MachineShapes.Lid, on a lid whose lower edge is at the front.
            bool middle = type == BlockType.ClayKiln;
            float x = middle ? 16f : type == BlockType.Generator ? 24.5f : type == BlockType.TitaniumGenerator ? 24.9f : Random.value < 0.5f ? 7.25f : 24.75f, y = middle ? 16f : 5.6f;
            float high = type == BlockType.ClayKiln ? 0.10f : type == BlockType.Generator ? 0.31f : type == BlockType.GasolineGenerator ? 0.28f : 0.22f;
            ChunkMesher.FaceFrame(0, Machines.FaceOf(rig.E.Facing), out var corner, out var right, out var up, out _);
            var at = p + corner + right * (x / 32f) + up * (1f - y / 32f) + Vector3.up * high;
            float night = Mathf.Lerp(1f, 0.32f, Shader.GetGlobalFloat("_NightDim")), sky = rig.Light.a / 255f, dim = Mathf.Lerp(Mathf.Max(0.22f, rig.Light.g / 255f), night, sky);
            float grey = (type == BlockType.GasolineGenerator || type == BlockType.TitaniumGenerator ? 0.34f : 0.50f) * dim;
            smoke.Emit(new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * 0.03f, velocity = new Vector3(Random.Range(-0.07f, 0.07f), Random.Range(0.35f, 0.6f), Random.Range(-0.07f, 0.07f)),
                startColor = new Color(grey, grey, grey * 1.03f, 0.55f), startLifetime = Random.Range(1.2f, 2f), startSize = Random.Range(0.10f, 0.17f), rotation = Random.Range(0, 4) * 90f,
            }, 1);
        }

        void Sparks(Vector3 at, Vector3 outward)
        {
            if (sparks == null) sparks = System("Machine sparks", 120, 1.2f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            for (int i = 0; i < 7; i++)
            {
                if (Random.value > GameSettings.Particles) continue;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + outward * 0.08f, velocity = outward * Random.Range(0.5f, 1.5f) + Random.insideUnitSphere * 0.9f + Vector3.up * 0.5f,
                    startColor = Color.Lerp(new Color(1f, 0.42f, 0.08f), new Color(1f, 0.92f, 0.5f), Random.value), startLifetime = Random.Range(0.18f, 0.42f), startSize = Random.Range(0.018f, 0.036f),
                }, 1);
            }
        }

        // ---- all of them ----------------------------------------------------------------------------------------------

        static void Drop(Rig rig) { if (rig.Root != null) { rig.Root.SetActive(false); Destroy(rig.Root); } }

        /// <summary>The machine is gone (or the world is).</summary>
        internal static void Forget(BlockEntity e)
        {
            if (instance == null || e == null || !instance.rigs.TryGetValue(e, out var rig)) return;
            Drop(rig);
            instance.rigs.Remove(e);
        }

        internal static void ForgetAll()
        {
            if (instance == null) return;
            foreach (var rig in instance.rigs.Values) Drop(rig);
            instance.rigs.Clear();
        }

        /// <summary>Which machines get moving parts: the nearest ones in range. Four times a second is plenty.</summary>
        void Choose(Vector3 eye)
        {
            near.Clear();
            var world = VoxelWorld.Instance;
            float range = GameSettings.MachineRange;
            foreach (var e in Machines.Instance.With(Machines.Job.Moves))
            {
                float d = (e.Pos + Vector3.one * 0.5f - eye).sqrMagnitude, reach = rigs.ContainsKey(e) ? range + 3f : range;
                if (d < reach * reach && world.IsLoaded(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S)) near.Add((d, e));
            }
            if (near.Count > Most) { near.Sort((a, b) => a.d.CompareTo(b.d)); near.RemoveRange(Most, near.Count - Most); }

            gone.Clear();
            foreach (var e in rigs.Keys) if (!near.Exists(n => n.e == e)) gone.Add(e);
            foreach (var e in gone) Forget(e);
            foreach (var (_, e) in near)
            {
                int f = Machines.FaceOf(e.Facing);
                var light = ChunkMesher.LightAt(world.GetChunk(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S), e.Pos.x % Chunk.S, e.Pos.y, e.Pos.z % Chunk.S, f >= 0 ? f : 5);
                bool covered = world.GetBlock(e.Pos.x, e.Pos.y + 1, e.Pos.z) != BlockType.Air;
                if (rigs.TryGetValue(e, out var rig) && (rig.Facing != e.Facing || Key(rig.Light) != Key(light))) { Forget(e); rig = null; }
                if (rig == null) rigs[e] = rig = Make(e, light);
                if (rig.Covered != covered) { rig.Covered = covered; Pose(rig, rig.Down); }
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null || Machines.Instance == null || VoxelWorld.Instance == null) { if (rigs.Count > 0) ForgetAll(); return; }
            if (gm.Paused && !Net.Online) return;
            if (material == null) material = BoxMesh.WhiteMaterial();
            if ((look -= Time.deltaTime) <= 0f) { look = 0.25f; Choose(gm.Player.transform.position + Vector3.up * 1.6f); }
            foreach (var rig in rigs.Values) Run(rig, Time.deltaTime);
        }

        /// <summary>A soft light in front of the fires and ovens at work, for the light system: where, how bright (0..1) and how far from the eye (squared).</summary>
        internal static void Lights(Vector3 eye, List<(Vector3 at, float strength, float d)> into)
        {
            if (instance == null) return;
            foreach (var rig in instance.rigs.Values)
            {
                if (rig.Warm < 0.1f || rig.Steps == null) continue;
                bool fire = Burns(rig.E.Type);
                float flicker = fire ? 1f + 0.09f * Mathf.Sin(rig.Clock * 11f) + 0.06f * Mathf.Sin(rig.Clock * 23f) : 0.8f;
                foreach (var m in rig.Mouths) into.Add((m, rig.Warm * flicker, (m - eye).sqrMagnitude));
            }
        }

        void OnDestroy()
        {
            foreach (var m in meshes.Values) if (m != null) Destroy(m);
            meshes.Clear();
            if (material != null) { Destroy(material.mainTexture); Destroy(material); material = null; }
            if (smoke != null) Destroy(smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if (sparks != null) Destroy(sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if (instance == this) instance = null;
        }

        // ---- for tests and pictures --------------------------------------------------------------------------------

        /// <summary>Pictures: every machine moves as if it were at work.</summary>
        internal static bool Pretend;

        /// <summary>How many machines have moving parts right now, and how warm the one at this block is (-1: it has none).</summary>
        public static int Count => instance == null ? 0 : instance.rigs.Count;
        public static float WarmthAt(Vector3Int p)
        {
            if (instance != null) foreach (var rig in instance.rigs.Values) if (rig.E.Pos == p) return rig.Warm;
            return -1f;
        }
        /// <summary>Does it show any fire, glowing bars or hot metal?</summary>
        public static bool GlowsAt(Vector3Int p)
        {
            if (instance != null) foreach (var rig in instance.rigs.Values) if (rig.E.Pos == p)
            {
                foreach (var r in rig.HotLook) if (r.enabled) return true;
                foreach (var i in rig.Ingots) if (i.GetComponent<Renderer>().enabled) return true;
            }
            return false;
        }
    }
}
