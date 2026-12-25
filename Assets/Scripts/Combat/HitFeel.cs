using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What flies off an enemy when you hit it: little bright cubes, a handful for a hit and a big burst when it dies. Red for
    /// goblins, bears and wolves, green for spiders. Bits of toy, not blood: they bounce, shrink and are gone. Every game draws its own.
    /// </summary>
    public sealed class HitSplat : MonoBehaviour
    {
        public static readonly Color Red = new Color(0.93f, 0.17f, 0.20f), Green = new Color(0.42f, 0.88f, 0.18f), Orange = new Color(1f, 0.52f, 0.12f);

        struct Bit { public Vector3 At, V; public Quaternion Turn; public float Size, Life, Max; public Mesh Look; }
        const int Most = 260;
        static readonly List<Bit> bits = new List<Bit>();
        static readonly Dictionary<Color, Mesh[]> meshes = new Dictionary<Color, Mesh[]>();
        static HitSplat instance;
        static Material material;
        /// <summary>Tests: how many bits are in the air, and how many bursts there were.</summary>
        public static int Flying => bits.Count;
        public static int Shown { get; private set; }

        public static void Show(Vector3 at, Color colour, bool dead)
        {
            Shown++;
            if (instance == null) { instance = new GameObject("Hit bits").AddComponent<HitSplat>(); bits.Clear(); }
            if (material == null) material = BoxMesh.WhiteMaterial();
            if (!meshes.TryGetValue(colour, out var looks) || looks[0] == null)
            {
                looks = new Mesh[3];
                for (int i = 0; i < looks.Length; i++)
                {
                    var b = new BoxMesh();
                    b.Add(-Vector3.one * 0.5f, Vector3.one * 0.5f, i == 0 ? colour : i == 1 ? Color.Lerp(colour, Color.white, 0.3f) : Color.Lerp(colour, Color.black, 0.28f));
                    looks[i] = b.ToMesh("Hit bit");
                }
                meshes[colour] = looks;
            }
            // Most of them towards you, where you can see them.
            var cam = Camera.main;
            Vector3 to = cam != null ? cam.transform.position - at : Vector3.up;
            to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.up;
            int n = Mathf.RoundToInt((dead ? 30 : 13) * Mathf.Clamp01(GameSettings.Particles));
            for (int i = 0; i < n && bits.Count < Most; i++)
            {
                float life = Random.Range(0.45f, 0.95f);
                bits.Add(new Bit
                {
                    At = at + to * 0.2f + Random.insideUnitSphere * (dead ? 0.35f : 0.18f),
                    V = to * Random.Range(0.4f, 2.2f) + Random.insideUnitSphere * (dead ? 3.6f : 2.6f) + Vector3.up * Random.Range(1f, 3f),
                    Turn = Random.rotation, Size = Random.Range(0.05f, dead ? 0.15f : 0.11f), Life = life, Max = life, Look = looks[Random.Range(0, looks.Length)],
                });
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var world = VoxelWorld.Instance;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Life -= dt;
                if (b.Life <= 0f) { bits[i] = bits[bits.Count - 1]; bits.RemoveAt(bits.Count - 1); continue; }
                b.V.y -= 14f * dt;
                Vector3 next = b.At + b.V * dt;
                var cell = Vector3Int.FloorToInt(next);
                if (world != null && world.TryGetBlock(cell.x, cell.y, cell.z, out var t) && BlockInfo.IsSolid(t)) { b.V = new Vector3(b.V.x * 0.5f, -b.V.y * 0.35f, b.V.z * 0.5f); next = b.At; }
                b.At = next;
                b.Turn = Quaternion.Euler(b.V * (90f * dt)) * b.Turn;
                bits[i] = b;
                float k = Mathf.Clamp01(b.Life / (b.Max * 0.5f));
                Graphics.DrawMesh(b.Look, Matrix4x4.TRS(b.At, b.Turn, Vector3.one * (b.Size * k)), material, 0, null, 0, null, false, true);
            }
        }

        void OnDestroy() { if (instance == this) { instance = null; bits.Clear(); } }
    }

    /// <summary>The sound of your own blows, made in code: a sword swooshes, an axe is a heavy whoosh, a knife a flick, a fist a thump.</summary>
    public static class HitSound
    {
        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        /// <summary>Tests.</summary>
        public static int Swings { get; private set; }

        enum Tool { Blade, Heavy, Knife, Fist, Motor }
        static Tool Of(ushort held)
        {
            if (HeldModels.IsBlade(held) || PowerSuit.IsClaw(held)) return Tool.Blade;
            if (HeldModels.IsKnife(held)) return Tool.Knife;
            if (held == (ushort)ItemId.Chainsaw || DrillModes.IsDrill(held)) return Tool.Motor;   // their own motor is loud enough
            var tool = ItemInfo.Tool(held);
            return tool == ToolKind.Axe || tool == ToolKind.Pickaxe ? Tool.Heavy : Tool.Fist;
        }

        public static void Swing(ushort held, float volume)
        {
            Swings++;
            var m = SoundManager.Instance;
            var tool = Of(held);
            if (m == null || tool == Tool.Motor) return;
            var clip = tool == Tool.Blade ? Air("Sword", 0.26f, 900f, 4200f, 0.10f) : tool == Tool.Heavy ? Air("Axe", 0.30f, 300f, 1300f, 0f) :
                tool == Tool.Knife ? Air("Knife", 0.13f, 1500f, 5200f, 0.05f) : Air("Fist", 0.16f, 250f, 900f, 0f);
            m.PlayClipAt(clip, Ear, volume, Random.Range(0.92f, 1.1f), SoundGroup.Player);
        }

        /// <summary>A sword comes out: a thin, quiet ring.</summary>
        public static void Drawn()
        {
            var m = SoundManager.Instance;
            if (m != null) m.PlayClipAt(Air("Drawn", 0.34f, 2200f, 6400f, 0.30f), Ear, 0.16f, Random.Range(0.96f, 1.06f), SoundGroup.Player);
        }

        /// <summary>The blow arrives, at that spot.</summary>
        public static void Land(ushort held, Vector3 at)
        {
            var m = SoundManager.Instance;
            var tool = Of(held);
            if (m == null || tool == Tool.Motor) return;
            m.PlayClipAt(tool == Tool.Blade || tool == Tool.Knife ? Thump("Cut", 170f, 0.15f, 0.55f) : tool == Tool.Heavy ? Thump("Chop", 95f, 0.24f, 0.4f) : Thump("Punch", 120f, 0.16f, 0.22f),
                at, 0.85f, Random.Range(0.9f, 1.12f), SoundGroup.Player);
        }

        static Vector3 Ear => Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward * 0.6f : Vector3.zero;

        // Noise through a band that rushes up and falls again, with a thin ring of steel for a blade.
        static AudioClip Air(string name, float seconds, float low, float high, float ring)
        {
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            var rng = new System.Random(name.Length * 7919);
            var d = new float[(int)(Rate * seconds)];
            float a = 0f, b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length, swell = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Lerp(low, high, swell * swell) / Rate);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                a += f * b;                                  // a state variable filter: b is the band
                b += f * (noise - a - 0.7f * b);
                float s = i / (float)Rate;
                d[i] = b * swell * swell + ring * swell * (Mathf.Sin(2f * Mathf.PI * 3150f * s) + 0.6f * Mathf.Sin(2f * Mathf.PI * 4730f * s)) * Mathf.Exp(-s * 9f);
            }
            return Keep(name, d);
        }

        // A soft body: a low knock that drops, and a short crunch of noise.
        static AudioClip Thump(string name, float pitch, float seconds, float crunch)
        {
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            var rng = new System.Random(name.Length * 104729);
            var d = new float[(int)(Rate * seconds)];
            float phase = 0f, soft = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float s = i / (float)Rate;
                phase += pitch * (1f + 1.4f * Mathf.Exp(-s * 60f)) / Rate;
                soft += 0.35f * ((float)rng.NextDouble() * 2f - 1f - soft);
                d[i] = (Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-s * 24f) + crunch * soft * Mathf.Exp(-s * 45f)) * Mathf.Clamp01(s / 0.002f) * Mathf.Clamp01((d.Length - i) / 500f);
            }
            return Keep(name, d);
        }

        /// <summary>Lava on skin.</summary>
        public static AudioClip Sizzle()
        {
            if (clips.TryGetValue("Sizzle", out var c) && c != null) return c;
            var rng = new System.Random(5);
            var d = new float[(int)(Rate * 0.5f)];
            float last = 0f, crackle = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length, noise = (float)rng.NextDouble() * 2f - 1f;
                if (rng.NextDouble() < 0.0025) crackle = 1f;
                crackle *= 0.993f;
                d[i] = (noise - last) * (0.35f + crackle) * Mathf.Clamp01(t * 20f) * (1f - t) * (1f - t);
                last = noise;
            }
            return Keep("Sizzle", d);
        }

        static AudioClip Keep(string name, float[] d)
        {
            float top = 0.001f;
            foreach (float v in d) top = Mathf.Max(top, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= 0.7f / top;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            clips[name] = c;
            return c;
        }
    }
}
