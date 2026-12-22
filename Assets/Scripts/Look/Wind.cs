using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The wind. It is worked out from the shared world clock and the host's weather only, so every player in a world
    /// has the same wind at the same moment without anything being sent. Calm spells and strong spells take turns over a few minutes;
    /// rain and storms add to it. The grass, leaves, clouds, water and the wind sound all read it from here.
    /// </summary>
    public static class Wind
    {
        /// <summary>0 = dead calm, 1 = a storm. Follows the weather smoothly.</summary>
        public static float Strength { get; private set; }
        /// <summary>Where it blows to (flat).</summary>
        public static Vector3 Direction { get; private set; } = Vector3.right;
        static float weather;

        /// <summary>The calm and strong spells alone (0..0.75), the same in every game at the same world second.</summary>
        public static float Spell(double seconds)
        {
            float a = Wave(seconds, 410), b = Wave(seconds + 77, 173), c = Wave(seconds + 31, 61);
            float v = a * 0.55f + b * 0.33f + c * 0.12f;             // 0..1, mostly in the middle
            return 0.75f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.86f, v));
        }

        static float Wave(double seconds, double period) => 0.5f + 0.5f * (float)System.Math.Sin(seconds / period * System.Math.PI * 2);
        static float Phase(double seconds, double speed) { double p = seconds * speed / (System.Math.PI * 2); return (float)((p - System.Math.Floor(p)) * System.Math.PI * 2); }

        public static float WeatherPart(WeatherSystem.Kind k) => k == WeatherSystem.Kind.Storm ? 0.6f : k == WeatherSystem.Kind.Rain ? 0.28f : k == WeatherSystem.Kind.Fog ? -0.5f : 0f;

        public static void Tick(double seconds, WeatherSystem.Kind kind, float dt)
        {
            weather = Mathf.MoveTowards(weather, WeatherPart(kind), dt * 0.08f);
            Strength = Mathf.Clamp01(Spell(seconds) + weather);
            float turn = Wave(seconds, 1900) * 200f + Wave(seconds, 640) * 50f;
            Direction = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
            Shader.SetGlobalVector("_Wind", new Vector4(Direction.x, Direction.z, Strength, 0f));
            // Wave phases wrapped in double precision: smooth even after many hours.
            Shader.SetGlobalVector("_WindPhase", new Vector4(Phase(seconds, 1.15), Phase(seconds, 1.9), Phase(seconds, 3.7), Phase(seconds, 0.45)));
        }

        /// <summary>The gust passing over a place, 0..1 (the same formula as WindGust in Look.cginc; the wind sound uses it).</summary>
        public static float Gust(Vector3 p, double seconds)
        {
            float a = Mathf.Sin(p.x * 0.085f + p.z * 0.050f - Phase(seconds, 1.15));
            float b = Mathf.Sin(p.x * -0.047f + p.z * 0.120f - Phase(seconds, 1.9) + 1.3f);
            return Mathf.Clamp01(0.5f + 0.32f * a + 0.22f * b);
        }
    }
}
