using UnityEngine;

namespace Autonomia
{
    // What the goblin wizard's magic looks and sounds like: the shield round a goblin, sparks, and the edge of your screen
    // while you are slowed. Only looks: who has a shield is Goblin.Shield, and joined games get it with the goblin's pose.

    /// <summary>The bubble round a shielded goblin. It grows in when given; breaking it throws splinters.</summary>
    public sealed class ShieldBubble : MonoBehaviour
    {
        static Mesh ball;
        static Material material;
        Vector3 size;
        float age;

        public static ShieldBubble On(Goblin g)
        {
            if (material == null) material = new Material(Resources.Load<Shader>("GoblinShield"));
            if (ball == null) ball = Ball(20, 12);
            var go = new GameObject("Shield");
            go.transform.SetParent(g.transform, false);
            float tall = g.BodyHeight;
            go.transform.localPosition = Vector3.up * tall * 0.53f;
            go.AddComponent<MeshFilter>().sharedMesh = ball;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var b = go.AddComponent<ShieldBubble>();
            b.size = new Vector3(tall * 0.36f + 0.15f, tall * 0.59f + 0.07f, tall * 0.36f + 0.15f);
            go.transform.localScale = b.size * 0.2f;
            return b;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / 0.25f);
            transform.localScale = size * (0.2f + 0.8f * k + 0.12f * Mathf.Sin(k * Mathf.PI) + 0.012f * Mathf.Sin(age * 3f));
        }

        public void Break()
        {
            for (int i = 0; i < 18; i++)
            {
                Vector3 way = Random.onUnitSphere;
                Spark.At(transform.position + Vector3.Scale(way, size), way * Random.Range(1.5f, 3.5f), Spark.Ward, Random.Range(0.06f, 0.13f), Random.Range(0.3f, 0.6f));
            }
            MagicSound.Break(transform.position);
            Destroy(gameObject);
        }

        static Mesh Ball(int around, int up)
        {
            var v = new Vector3[(around + 1) * (up + 1)];
            var t = new int[around * up * 6];
            for (int y = 0, n = 0; y <= up; y++)
                for (int x = 0; x <= around; x++, n++)
                {
                    float a = x * Mathf.PI * 2f / around, b = y * Mathf.PI / up;
                    v[n] = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                }
            for (int y = 0, n = 0; y < up; y++)
                for (int x = 0; x < around; x++)
                {
                    int i = y * (around + 1) + x, j = i + around + 1;
                    t[n++] = i; t[n++] = i + 1; t[n++] = j; t[n++] = i + 1; t[n++] = j + 1; t[n++] = j;
                }
            var m = new Mesh { name = "Shield", vertices = v, triangles = t };
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>A small glowing cube that flies off and shrinks away.</summary>
    public sealed class Spark : MonoBehaviour
    {
        public static readonly Color Ward = new Color(0.55f, 0.85f, 1f);
        static Mesh cube;
        static readonly System.Collections.Generic.Dictionary<Color, Material> materials = new System.Collections.Generic.Dictionary<Color, Material>();
        Vector3 velocity;
        float life, left, size;

        /// <summary>A material that shines in this colour, also at night and in caves.</summary>
        public static Material Glow(Color c)
        {
            if (!materials.TryGetValue(c, out var m) || m == null) materials[c] = m = new Material(Resources.Load<Shader>("Glow")) { color = c };
            return m;
        }

        public static void At(Vector3 at, Vector3 velocity, Color c, float size, float life)
        {
            if (cube == null) { var b = new BoxMesh(); b.Add(-Vector3.one * 0.5f, Vector3.one * 0.5f, Color.white, false); cube = b.ToMesh("Spark"); }
            var go = new GameObject("Spark");
            go.transform.SetPositionAndRotation(at, Random.rotation);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Glow(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var s = go.AddComponent<Spark>();
            s.velocity = velocity; s.life = s.left = life; s.size = size;
        }

        public static void Burst(Vector3 at, Color c, int n, float speed)
        {
            for (int i = 0; i < n; i++) At(at, Random.insideUnitSphere * speed, c, Random.Range(0.05f, 0.12f), Random.Range(0.25f, 0.5f));
        }

        /// <summary>A stream of sparks from the wizard's staff to the goblin it protects.</summary>
        public static void Stream(Vector3 from, Vector3 to)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) * 3f), 4, 40);
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n;
                At(Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.5f + Random.insideUnitSphere * 0.08f, Vector3.up * 0.3f, Ward, 0.10f, 0.25f + 0.35f * k);
            }
        }

        void Update()
        {
            left -= Time.deltaTime;
            if (left <= 0f) { Destroy(gameObject); return; }
            transform.position += velocity * Time.deltaTime;
            velocity *= Mathf.Exp(-3f * Time.deltaTime);
            transform.localScale = Vector3.one * size * (left / life);
        }
    }

    /// <summary>Purple edges round your view while a goblin wizard's magic slows you.</summary>
    public sealed class SlowView : MonoBehaviour
    {
        PlayerController player;
        static Texture2D edge;

        public static void On(PlayerController p) { if (p.GetComponent<SlowView>() == null) p.gameObject.AddComponent<SlowView>().player = p; }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !player.Slowed) return;
            if (edge == null)
            {
                const int N = 32;
                edge = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        edge.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((dx * dx + dy * dy - 0.55f) * 0.75f)));
                    }
                edge.Apply();
            }
            var was = GUI.color;
            GUI.color = new Color(0.55f, 0.20f, 0.85f, 0.75f * Mathf.Clamp01(player.SlowLeft * 4f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), edge);
            GUI.color = was;
        }
    }

    /// <summary>The wizard's sounds, made in code like the others (Audio/NatureSounds.cs).</summary>
    public static class MagicSound
    {
        const int Rate = 44100;
        static AudioClip cast, ward, crack;

        static void Play(AudioClip clip, Vector3 at, float volume) => SoundManager.Instance.PlayClipAt(clip, at, volume, Random.Range(0.94f, 1.06f));

        /// <summary>Staff up: a soft tone climbing.</summary>
        public static void Cast(Vector3 at)
        {
            if (SoundManager.Instance == null) return;
            if (cast == null) cast = Tones("Magic cast", 0.75f, t => 230f + 420f * t * t, 1.5f, 0.32f, 3f, 0.12f);
            Play(cast, at, 0.6f);
        }

        /// <summary>A shield closes round a goblin.</summary>
        public static void Shield(Vector3 at)
        {
            if (SoundManager.Instance == null) return;
            if (ward == null) ward = Tones("Magic shield", 0.7f, t => t < 0.09f ? 523f : 784f, 2.01f, 0.35f, 6f, 0.005f);
            Play(ward, at, 0.6f);
        }

        /// <summary>A shield breaks: glass, high and short.</summary>
        public static void Break(Vector3 at)
        {
            if (SoundManager.Instance == null) return;
            if (crack == null)
            {
                int n = (int)(Rate * 0.55f);
                var d = new float[n];
                var rng = new System.Random(1722);
                for (int k = 0; k < 14; k++)
                {
                    float f = 1500f + 4200f * (float)rng.NextDouble(), loud = 0.10f + 0.12f * (float)rng.NextDouble(), fall = 14f + 20f * (float)rng.NextDouble();
                    int s = k < 5 ? 0 : (int)(Rate * 0.18f * rng.NextDouble());
                    for (int i = 0; s + i < n; i++) { float t = i / (float)Rate; d[s + i] += Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * fall) * loud; }
                }
                for (int i = 0; i < n; i++) d[i] += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-i / (float)Rate * 60f) * 0.5f;
                crack = Clip("Shield break", d);
            }
            Play(crack, at, 0.8f);
        }

        static AudioClip Tones(string name, float seconds, System.Func<float, float> pitch, float second, float amount, float fall, float attack)
        {
            int n = (int)(Rate * seconds);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                phase += pitch(t) / Rate;
                float s = Mathf.Sin(phase * 2f * Mathf.PI) + amount * Mathf.Sin(phase * second * 2f * Mathf.PI) + 0.15f * Mathf.Sin(phase * 3.98f * Mathf.PI + 3f * Mathf.Sin(t * 40f));
                d[i] = s * Mathf.Clamp01(t / attack) * Mathf.Exp(-t * fall) * Mathf.Clamp01((n - i) / 2000f);
            }
            return Clip(name, d);
        }

        static AudioClip Clip(string name, float[] d)
        {
            float top = 0.001f;
            foreach (float v in d) top = Mathf.Max(top, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= 0.6f / top;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
