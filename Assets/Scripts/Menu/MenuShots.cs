using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One scene behind the title menu (Menu/MenuScenes.cs): where it is, the sky, the camera and who is in it.</summary>
    public abstract class MenuScene
    {
        public static MenuScene[] All() => new MenuScene[] { new RocketScene(), new BearScene(), new ScoutScene(), new CampScene(), new MountainScene(), new SpiderScene() };

        /// <summary>Where it plays: x and z of its middle, and in y the way the camera looks (degrees).</summary>
        public Vector3 Hint;
        public float Length = 20f, Fov = 50f;
        /// <summary>The time of day it starts at, how much of a day goes by in a second, and where on the horizon the sun and moon come up.</summary>
        public float Time = 0.5f, TimeSpeed, Tilt = 25f, MoonGrow;
        public float CloudsFrom, CloudSpeed = 1f, Cover = 0.3f;
        /// <summary>How dark the night is on the land: 1 as in the game, less for a moonlit one.</summary>
        public float Dim = 1f;
        public Vector3 Eye;
        public Quaternion View = Quaternion.identity;
        public float T;
        public bool Broken;
        public Camera Lens;
        /// <summary>How good the place is (only for picking the noted ones).</summary>
        public float Score;

        /// <summary>Is this a place for the scene? Sets Eye and everything else it needs. Loads the land it looks at.</summary>
        public abstract bool Try(VoxelWorld w, Vector3 spot);
        /// <summary>A cheap look at the map first, so that Try is only asked where it may work.</summary>
        public virtual bool Quick(VoxelWorld w, Vector3 spot) => true;
        /// <summary>The actors come on (a moment before it is seen).</summary>
        public virtual void Enter(VoxelWorld w) { }
        public abstract void Tick(VoxelWorld w, float t, float dt);
        public virtual void Leave() { foreach (var g in cast) if (g != null) { g.SetActive(false); Object.Destroy(g); } cast.Clear(); MenuScenes.Lamps.Clear(); }

        /// <summary>Everything the scene has made.</summary>
        protected readonly List<GameObject> cast = new List<GameObject>();
        protected T Cast<T>(T actor) where T : Component { cast.Add(actor.gameObject); return actor; }

        /// <summary>Places round a spot, nearest first, each with several ways to look.</summary>
        public virtual IEnumerable<Vector3> Around(Vector3 from, float step, int most)
        {
            for (int i = 0; i < most; i++)
            {
                float a = i * 2.39996f, r = step * Mathf.Sqrt(i);
                float x = from.x + Mathf.Cos(a) * r, z = from.z + Mathf.Sin(a) * r;
                if (x < 260 || z < 260 || x > WorldSettings.SizeBlocks - 1500 || z > WorldSettings.SizeBlocks - 1500) continue;
                for (int k = 0; k < 8; k++) yield return new Vector3(Mathf.Floor(x) + 0.5f, k * 45f + i * 7 % 45, Mathf.Floor(z) + 0.5f);
            }
        }

        // ---- tools ----

        protected static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        protected static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
        protected static float Hum(float t, float speed, float salt) => (Mathf.PerlinNoise(t * speed, salt) - 0.5f) * 2f;

        /// <summary>The angle from the middle of the picture to something at this share of its width (0 left, 1 right).</summary>
        protected float Across(float share)
        {
            float aspect = Lens != null ? Mathf.Clamp(Lens.aspect, 1.2f, 2.4f) : 16f / 9f;
            return Mathf.Atan((share - 0.5f) * 2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;
        }

        protected static WorldGenerator.Column Map(VoxelWorld w, float x, float z) => w.Generator.Sample(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
        /// <summary>Dry ground to stand on, not under a tree trunk. y: where feet go.</summary>
        protected static bool Floor(VoxelWorld w, float x, float z, out float y)
        {
            bool ok = NatureGround.TopSurface(w, Mathf.FloorToInt(x), Mathf.FloorToInt(z), out _, out int top);
            y = top;
            return ok;
        }
        protected static BlockType At(VoxelWorld w, Vector3 p) => w.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
        protected static bool Trunk(BlockType b) => b == BlockType.Log || b == BlockType.RubberLog || b == BlockType.DeadTrunk;
        protected static bool Free(VoxelWorld w, Vector3 p) { var b = At(w, p); return !BlockInfo.IsSolid(b) && !BlockInfo.IsLiquid(b); }
        /// <summary>Nothing solid within r of the point: the camera can be here.</summary>
        protected static bool Roomy(VoxelWorld w, Vector3 p, int r = 1)
        {
            for (int x = -r; x <= r; x++) for (int y = -1; y <= r; y++) for (int z = -r; z <= r; z++) if (!Free(w, p + new Vector3(x, y, z))) return false;
            return true;
        }
        protected static bool Clear(VoxelWorld w, Vector3 a, Vector3 b, bool leaves = true)
        {
            int n = Mathf.CeilToInt((b - a).magnitude / 0.4f);
            for (int i = 0; i <= n; i++)
            {
                var t = At(w, Vector3.Lerp(a, b, i / (float)n));
                if (BlockInfo.IsSolid(t) && (leaves || !NatureGround.IsFoliage(t))) return false;
            }
            return true;
        }
        /// <summary>How many trunks stand in a fan in front of the point.</summary>
        protected static int Trees(VoxelWorld w, Vector3 eye, float yaw, float half, float from, float to)
        {
            int n = 0;
            for (float a = -half; a <= half; a += 3f)
                for (float d = from; d < to; d += 1f)
                {
                    var p = eye + Way(yaw + a) * d;
                    var b = At(w, p);
                    if (Trunk(b)) { n++; break; }
                    if (BlockInfo.IsSolid(b) && !NatureGround.IsFoliage(b)) break;
                }
            return n;
        }
    }

    /// <summary>Night. A rocket stands across a lake, lights up and flies to the moon. (Oliver: a must.)</summary>
    public sealed class RocketScene : MenuScene
    {
        Vector3 pad, moon;
        GameObject ship;
        ParticleSystem smoke;
        float puff, height, bow;
        const float Fire = 3.2f, Lift = 5.0f;

        const float Big = 1.7f;   // the rocket is a little larger than life here: it is far away
        public RocketScene() { Hint = new Vector3(550.5f, 99f, 3797.5f); Length = 27f; Time = 0.814f; TimeSpeed = 0.00015f; MoonGrow = 0.42f; CloudsFrom = 900f; Cover = 0.05f; Dim = 0.84f; Fov = 48f; }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            var c = Map(w, s.x, s.z);
            if (c.Water > c.Ground || c.Ground > WorldGenerator.WaterLevel + 12) return false;
            var way = Way(s.y);
            int wet = 0;
            for (int k = 12; k <= 48; k += 6) { var m = Map(w, s.x + way.x * k, s.z + way.z * k); if (m.Water > m.Ground) wet++; }
            return wet >= 5;
        }

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            var way = Way(s.y);
            var c = Map(w, s.x, s.z);
            Eye = new Vector3(s.x, c.Ground + 3.1f, s.z);
            // The far shore: dry, flat and low.
            bool found = false;
            for (float k = 56f; k < 92f && !found; k += 2f)
            {
                float px = s.x + way.x * k, pz = s.z + way.z * k;
                int lo = 9999, hi = 0;
                for (int x = -4; x <= 4; x += 2) for (int z = -4; z <= 4; z += 2) { var m = Map(w, px + x, pz + z); if (m.Water > m.Ground) hi = 9999; lo = Mathf.Min(lo, m.Ground); hi = Mathf.Max(hi, m.Ground); }
                if (hi - lo > 2 || hi > c.Ground + 6) continue;
                pad = new Vector3(Mathf.Floor(px) + 0.5f, lo + 1f, Mathf.Floor(pz) + 0.5f);
                found = true;
            }
            if (!found) return false;
            // A low horizon all round, so there is a lot of sky.
            Score = 0f;
            float turn = s.y - Across(0.765f);
            for (float a = -38f; a <= 38f; a += 6f)
                for (float k = 14f; k < 150f; k += 12f)
                {
                    var m = Map(w, s.x + Way(turn + a).x * k, s.z + Way(turn + a).z * k);
                    float up = Mathf.Atan2(Mathf.Max(m.Ground, m.Water) - Eye.y, k) * Mathf.Rad2Deg;
                    if (up > 9f) return false;
                    if (m.Water > m.Ground) Score += 1f;
                    Score -= Mathf.Max(0f, up - 3f);
                }
            if (Lens != null && !Roomy(w, Eye, 2)) return false;
            for (float a = -36f; a <= 36f; a += 4f) if (!Clear(w, Eye, Eye + (Way(turn + a) + Vector3.up * 0.12f) * 22f)) return false;
            View = Quaternion.Euler(-11.5f, turn, 0f);
            Tilt = turn + Across(0.855f);
            return true;
        }

        public override void Enter(VoxelWorld w)
        {
            // The pad: a clearing with a platform and four lamps.
            int px = Mathf.FloorToInt(pad.x), py = Mathf.FloorToInt(pad.y), pz = Mathf.FloorToInt(pad.z);
            w.BeginBatch();
            for (int x = -7; x <= 7; x++) for (int z = -7; z <= 7; z++)
            {
                for (int y = 0; y < 24; y++) if (w.GetBlock(px + x, py + y, pz + z) != BlockType.Air) w.SetBlock(px + x, py + y, pz + z, BlockType.Air);
                if (Mathf.Abs(x) <= 3 && Mathf.Abs(z) <= 3) for (int y = -1; y > -4; y--) w.SetBlock(px + x, py + y, pz + z, y == -1 && Mathf.Abs(x) < 2 && Mathf.Abs(z) < 2 ? BlockType.RocketPad : BlockType.MarbleBricks);
            }
            foreach (int x in new[] { -3, 3 }) foreach (int z in new[] { -3, 3 }) { w.SetBlock(px + x, py, pz + z, BlockType.MarbleBricks); w.SetBlock(px + x, py + 1, pz + z, BlockType.Lantern); }
            w.EndBatch();
            ship = RocketView.Build("Menu rocket");
            cast.Add(ship);
            ship.transform.position = pad;
            smoke = MakeSmoke();
            height = 0f; bow = 0f; puff = 0f;
        }

        ParticleSystem MakeSmoke()
        {
            var go = new GameObject("Menu smoke");
            cast.Add(go);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main;
            main.startSpeed = 0f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 1600; main.useUnscaledTime = true;
            var em = p.emission; em.enabled = false;
            var size = p.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 2.4f));
            var slow = p.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 0.25f; slow.dampen = 0.045f;
            var col = p.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.80f, 0.48f), 0f), new GradientColorKey(new Color(0.95f, 0.52f, 0.26f), 0.04f), new GradientColorKey(new Color(0.42f, 0.40f, 0.48f), 0.15f), new GradientColorKey(new Color(0.24f, 0.27f, 0.38f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.42f, 0.12f), new GradientAlphaKey(0.26f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = Soft() };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.Play();
            return p;
        }

        static Texture2D soft;
        static Texture2D Soft()
        {
            if (soft != null) return soft;
            const int n = 32;
            soft = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n * 2f - 1f, v = (y + .5f) / n * 2f - 1f, k = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                soft.SetPixel(x, y, new Color(1f, 1f, 1f, k * k * (3f - 2f * k)));
            }
            soft.Apply(true, true);
            return soft;
        }

        /// <summary>Where the moon is at this time of day.</summary>
        Vector3 MoonWay(float time)
        {
            float a = (time - 0.25f) * Mathf.PI * 2f;
            return Quaternion.Euler(0f, Tilt, 0f) * new Vector3(0f, -Mathf.Sin(a), -Mathf.Cos(a));
        }

        Vector3 Path(float t)
        {
            float s = Mathf.Max(0f, t - Lift);
            float up = 24f * (1f - Mathf.Exp(-s * s * 0.030f));                 // straight up first
            float far = Mathf.Pow(Mathf.Max(0f, s - 1.2f), 2.35f) * 1.15f;       // then off to the moon, faster and faster
            return pad + Vector3.up * up + moon * far;
        }

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            moon = MoonWay(Time + TimeSpeed * t);
            float turn = View.eulerAngles.y;
            Eye += (Way(turn) * 0.045f + Vector3.up * 0.030f) * dt;
            if (ship == null) return;

            float power = t < Fire ? 0f : Mathf.Clamp01((t - Fire) / 1.4f);
            Vector3 p = Path(t), ahead = Path(t + 0.15f) - p;
            var up = ahead.sqrMagnitude > 0.0004f ? Vector3.Slerp(Vector3.up, ahead.normalized, Mathf.Clamp01((t - Lift) * 0.5f)) : Vector3.up;
            // Far away it is drawn nearer and smaller: the same picture, but inside the view distance and in front of the haze.
            Vector3 to = p - Eye;
            float d = to.magnitude, near = Mathf.Min(1f, 84f / d);
            Vector3 at = Eye + to * near;
            if (t > Fire && t < Lift + 2.5f) at += Random.insideUnitSphere * 0.035f * power;
            ship.transform.position = at;
            ship.transform.localScale = Vector3.one * near * Mathf.Clamp01((1350f - d) / 400f) * Big;   // it shrinks away into the moon
            ship.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);
            RocketView.Burn(ship, power * 1.5f);

            var lamps = MenuScenes.Lamps;
            lamps.Clear();
            foreach (int x in new[] { -3, 3 }) foreach (int z in new[] { -3, 3 }) lamps.Add((pad + new Vector3(x, 1.6f, z), 9f, new Color(1f, 0.72f, 0.40f) * 1.1f));
            float low = Mathf.Clamp01(1f - (p - pad).magnitude / 90f);
            if (power > 0f && low > 0f) lamps.Add((pad + Vector3.up * Mathf.Clamp(p.y - pad.y + 1f, 2f, 16f), 46f, new Color(1f, 0.56f, 0.22f) * (3.4f * power * low * Random.Range(0.88f, 1.08f))));

            if (power <= 0f) return;
            Vector3 tail = at - up * 0.8f * near * Big;
            float thin = Mathf.Clamp01((near - 0.12f) * 2.2f);     // in front of the moon only a thread of smoke, soon gone: no dark spot stays on it
            for (puff += (t < Lift + 2f ? 85f : 55f * thin) * dt; puff >= 1f; puff -= 1f)
            {
                bool ground = p.y - pad.y < 9f;
                Vector2 side = Random.insideUnitCircle.normalized * Random.Range(0.5f, 1f);
                var e = new ParticleSystem.EmitParams();
                if (ground && Random.value < 0.8f)
                {
                    // It hits the pad and rolls out over the ground.
                    e.position = pad + new Vector3(side.x, 0.25f, side.y);
                    e.velocity = new Vector3(side.x * Random.Range(5f, 13f), Random.Range(0.2f, 2.4f), side.y * Random.Range(5f, 13f)) * power;
                    e.startSize = Random.Range(1.8f, 4.0f);
                    e.startLifetime = Random.Range(5f, 9f);
                }
                else
                {
                    e.position = tail + (Random.insideUnitSphere * 0.4f - up * Random.value * 1.6f) * near * Big;
                    e.velocity = (-up * 4f + Random.insideUnitSphere * 0.9f) * near * Big;
                    e.startSize = Random.Range(1.0f, 1.9f) * near * Big;
                    e.startLifetime = Random.Range(7f, 12f) * Mathf.Lerp(0.15f, 1f, thin);
                }
                e.startColor = Color.white;
                smoke.Emit(e, 1);
            }
        }
    }

    /// <summary>A bear rests in a clearing while the sun goes down between the trees.</summary>
    public sealed class BearScene : MenuScene
    {
        Vector3 bear;
        float turn;
        WildAnimal actor;
        readonly List<Vector3> hops = new List<Vector3>();

        public BearScene() { Hint = new Vector3(8107.5f, 319f, 2857.5f); Length = 20f; Time = 0.7455f; TimeSpeed = 0.00016f; CloudsFrom = 300f; CloudSpeed = 2f; Fov = 42f; }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            var c = Map(w, s.x, s.z);
            if (c.Biome != Biome.OakForest && c.Biome != Biome.SpruceForest || c.Water > c.Ground) return false;
            var e = s - Way(s.y + Across(0.235f)) * 7.2f;
            if (Mathf.Abs(Map(w, e.x, e.z).Ground - c.Ground) > 1) return false;
            // At the edge of the forest: nothing high on the side of the sun, trees on the bear's side.
            int open = 0, asked = 0, wood = 0;
            foreach (float share in new[] { 0.80f, 0.66f, 0.95f })
                for (float d = 12f; d <= 150f; d += 14f)
                {
                    var way = Way(s.y + Across(share));
                    var m = Map(w, e.x + way.x * d, e.z + way.z * d);
                    if (Mathf.Max(m.Ground, m.Water) > c.Ground + 1.5f + d * 0.03f) return false;
                    asked++;
                    if (!Forest(m.Biome)) open++; else if (share == 0.80f && d < 100f && d > 24f) return false;
                }
            if (open < asked * 0.8f) return false;
            foreach (float share in new[] { 0.05f, 0.2f, 0.38f })
                for (float d = 12f; d <= 44f; d += 8f)
                {
                    var way = Way(s.y + Across(share));
                    if (Forest(Map(w, e.x + way.x * d, e.z + way.z * d).Biome)) wood++;
                }
            return wood >= 11;
        }

        static bool Forest(Biome b) => b == Biome.OakForest || b == Biome.SpruceForest;

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            if (!Floor(w, s.x, s.z, out float y)) return false;
            bear = new Vector3(s.x, y, s.z);
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++)
                if (!Floor(w, s.x + x, s.z + z, out float o) || o != y || !Free(w, new Vector3(s.x + x, y + 1.5f, s.z + z))) return false;
            turn = s.y;
            Vector3 e = bear - Way(turn + Across(0.235f)) * 7.2f;
            if (!Floor(w, e.x, e.z, out float ey) || Mathf.Abs(ey - y) > 1f) return false;
            Eye = new Vector3(e.x, ey + 1.15f, e.z);
            var right = Way(turn + 90f);
            for (float k = -0.5f; k <= 1.8f; k += 0.6f) if (!Roomy(w, Eye + right * k)) return false;
            if (!Clear(w, Eye, bear + Vector3.up * 0.6f)) return false;
            // The sun: at the right, low, with a gap between the trunks to shine through.
            Tilt = turn + Across(0.80f) - 180f;
            var sun = Way(turn + Across(0.80f)) + Vector3.up * 0.115f;
            for (float d = 2f; d < 150f; d += d < 60f ? 0.8f : 2f) if (BlockInfo.IsSolid(At(w, Eye + sun * d))) return false;
            int hidden = 0;
            foreach (float share in new[] { 0.62f, 0.70f, 0.75f, 0.85f, 0.92f }) foreach (float up in new[] { 0.06f, 0.13f, 0.24f })
                if (!Clear(w, Eye, Eye + (Way(turn + Across(share)) + Vector3.up * up) * 60f)) hidden++;
            if (hidden > 4) return false;
            int trees = Trees(w, Eye + Vector3.up, turn - 18f, 20f, 8f, 42f);
            Score = 12f - Mathf.Abs(trees - 8) - hidden * 1.5f;
            return trees >= 4;
        }

        public override void Enter(VoxelWorld w)
        {
            actor = Cast(WildAnimal.SpawnRemote(0, true, bear));
            Tell();
            for (int i = 0; i < 90; i++) actor.Settle(1f / 30f);   // already lying there
        }

        void Tell() => actor.ApplyRemote(NetClient.HostNow, bear, turn + 118f, 4, 60, 0);

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            if (actor != null) Tell();
            float k = t / Length;
            var from = bear - Way(turn + Across(0.235f)) * 7.2f;
            Eye = new Vector3(from.x, Eye.y, from.z) + Way(turn + 90f) * Mathf.Lerp(-0.35f, 0.4f, k) + Way(turn) * Mathf.Lerp(0f, 0.6f, k);
            View = Quaternion.Euler(-5.5f + Hum(t, 0.10f, 3f) * 0.25f, turn + Hum(t, 0.08f, 9f) * 0.3f, 0f);
        }
    }

    /// <summary>A goblin scouting party on its way through the land in the morning. The camera walks along.</summary>
    public sealed class ScoutScene : MenuScene
    {
        const float Speed = 2.35f, Side = 6.6f, Track = 50f;
        static readonly GoblinKind[] Who = { GoblinKind.Elite, GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Wizard, GoblinKind.Warrior };
        readonly List<Goblin> team = new List<Goblin>();
        readonly List<float> ground = new List<float>(), ledge = new List<float>();
        Vector3 start;
        float heading, camY;

        public ScoutScene() { Hint = new Vector3(7879.5f, 205f, 8033.5f); Length = 18f; Time = 0.2610f; TimeSpeed = 0.0002f; CloudsFrom = 1500f; CloudSpeed = 2f; Cover = 0.34f; Fov = 44f; }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            var way = Way(s.y);
            var side = Way(s.y + 90f);
            int before = Map(w, s.x, s.z).Ground;
            for (float k = -8f; k <= Track + 4f; k += 3f)
            {
                var c = Map(w, s.x + way.x * k, s.z + way.z * k);
                if (c.Water > c.Ground || Mathf.Abs(c.Ground - before) > 1 || c.Biome == Biome.Desert || c.Biome == Biome.OakForest || c.Biome == Biome.SpruceForest) return false;
                before = c.Ground;
                var e = Map(w, s.x + way.x * k + side.x * Side, s.z + way.z * k + side.z * Side);
                if (e.Water > e.Ground || e.Ground > c.Ground || e.Ground < c.Ground - 2) return false;
            }
            // Behind them the land lies low where the sun comes up, and there is something to see.
            int wood = 0;
            for (float k = 0f; k <= Track; k += 12f) for (float d = 12f; d <= 132f; d += 15f)
            {
                var m = Map(w, s.x + way.x * k - side.x * d, s.z + way.z * k - side.z * d);
                if (Mathf.Max(m.Ground, m.Water) > before + 3f + d * 0.04f) return false;
                if (m.Biome == Biome.OakForest || m.Biome == Biome.SpruceForest) wood++;
            }
            return wood >= 4 && wood <= 24;
        }

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            start = new Vector3(s.x, 0f, s.z);
            heading = s.y;
            Vector3 way = Way(heading), side = Way(heading + 90f);
            ground.Clear(); ledge.Clear();
            float before = 0f, climbs = 0f;
            for (int k = 0; k <= Track + 14; k++)
            {
                var p = start + way * (k - 10f);
                if (!Floor(w, p.x, p.z, out float y)) return false;
                if (k > 0 && Mathf.Abs(y - before) > 1.01f) return false;
                if (k > 0) climbs += Mathf.Abs(y - before);
                before = y;
                ground.Add(y);
                foreach (float o in new[] { -1f, 1f }) if (!Floor(w, p.x + side.x * o, p.z + side.z * o, out float oy) || Mathf.Abs(oy - y) > 1f) return false;
                // The camera's own way, and what lies between it and them.
                float top = y;
                for (float o = 1.5f; o <= Side + 1f; o += 0.5f)
                {
                    var q = p + side * o;
                    if (!Floor(w, q.x, q.z, out float qy) || qy > y + 1f) return false;
                    for (float h = 1.2f; h < 3.5f; h += 1f) if (!Free(w, new Vector3(q.x, y + h, q.z))) return false;
                    top = Mathf.Max(top, qy);
                    if (qy > y) climbs += 0.12f;
                }
                ledge.Add(top);
            }
            if (climbs > 12f) return false;
            // Something to look at behind them: a few trees, no wall.
            int trees = 0;
            for (float k = 0f; k <= Track; k += 10f)
            {
                var e = start + way * k + side * Side;
                e.y = Ground(k) + 1.8f;
                trees += Trees(w, e + Vector3.up, heading - 90f, 30f, 11f, 50f);
                var far = Map(w, e.x - side.x * 40f, e.z - side.z * 40f);
                if (far.Ground > e.y + 9f) return false;
            }
            Score = Mathf.Min(trees, 34) - Mathf.Abs(climbs - 5f);
            Tilt = heading - 104f + Across(0.86f);     // the sun comes up behind them, at the right of the picture: long shadows and bright edges
            return trees >= 6;
        }

        /// <summary>The height of the path, k blocks along, without the steps.</summary>
        float Ground(float k) => Even(ground, k, 0.5f);
        /// <summary>How high the camera goes there: over a ledge between it and them.</summary>
        float Height(float k) => Mathf.Max(Ground(k), Even(ledge, k, 2f) - 0.15f) + 1.35f;

        static float Even(List<float> list, float k, float step)
        {
            float sum = 0f;
            for (int i = -2; i <= 2; i++) sum += list[Mathf.Clamp(Mathf.RoundToInt(k + 10f + i * step), 0, list.Count - 1)];
            return sum / 5f;
        }

        public override void Enter(VoxelWorld w)
        {
            team.Clear();
            for (int i = 0; i < Who.Length; i++) team.Add(Cast(Goblin.SpawnRemote(Who[i], 0, start)));
            March(0f);
            camY = Height(2f);
        }

        void March(float t)
        {
            Vector3 way = Way(heading), side = Way(heading + 90f);
            for (int i = 0; i < team.Count; i++)
            {
                if (team[i] == null) continue;
                float k = t * Speed - i * 1.75f - (i % 2) * 0.35f + 1f + Mathf.Sin(t * 0.5f + i * 2f) * 0.18f, off = (i % 2 == 0 ? -0.45f : 0.5f) + Mathf.Sin(t * 0.35f + i) * 0.15f;
                var p = start + way * k + side * off;
                p.y = Ground(k);
                byte pose = (byte)(i == 0 && (int)(t / 6f + 0.45f) % 2 == 1 && t % 6f < 4.2f ? 32 : 0);
                team[i].ApplyRemote(NetClient.HostNow, p, heading + Mathf.Sin(t * 0.7f + i * 1.7f) * 7f, true, false, false, 20, -1f, pose);
            }
        }

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            March(t);
            // Beside them, a little ahead, slowly falling back.
            float k = t * Speed + Mathf.Lerp(1.7f, 1.0f, t / Length);   // the leader right of the menu words, the others left of them
            camY = Mathf.Lerp(camY, Height(k + 1f), 1f - Mathf.Exp(-1.6f * dt));
            var p = start + Way(heading) * k + Way(heading + 90f) * Side;
            Eye = new Vector3(p.x, camY + Hum(t, 0.35f, 5f) * 0.04f, p.z);
            View = Quaternion.Euler(-3.5f + Hum(t, 0.2f, 2f) * 0.3f, heading - 90f - 14f + Hum(t, 0.15f, 7f) * 0.4f, 0f);
        }
    }

    /// <summary>The stars turn over a small goblin camp.</summary>
    public sealed class CampScene : MenuScene
    {
        Vector3 fire;
        float turn;
        readonly List<Goblin> band = new List<Goblin>();
        static readonly GoblinKind[] Who = { GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Bomber };

        public CampScene() { Hint = new Vector3(6035.5f, 279f, 8253.5f); Length = 20f; Time = 0.957f; TimeSpeed = 0.0009f; CloudsFrom = 900f; Cover = 0f; Dim = 0.84f; Fov = 58f; }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            var c = Map(w, s.x, s.z);
            if (c.Water > c.Ground || c.Biome == Biome.OakForest || c.Biome == Biome.SpruceForest || c.Biome == Biome.Desert) return false;
            for (int x = -3; x <= 3; x += 3) for (int z = -3; z <= 3; z += 3) if (Map(w, s.x + x, s.z + z).Ground != c.Ground) return false;
            int wood = 0;
            for (float a = -44f; a <= 44f; a += 11f) for (float d = 15f; d < 150f; d += 15f)
            {
                var m = Map(w, s.x + Way(s.y + a).x * d, s.z + Way(s.y + a).z * d);
                if (Mathf.Max(m.Ground, m.Water) > c.Ground + 2 + d * 0.05f) return false;
                if (d > 25f && d < 100f && (m.Biome == Biome.OakForest || m.Biome == Biome.SpruceForest)) wood++;
            }
            return wood >= 6;
        }

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            if (!Floor(w, s.x, s.z, out float y)) return false;
            fire = new Vector3(s.x, y, s.z);
            turn = s.y;
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++)
                if (!Floor(w, s.x + x, s.z + z, out float o) || Mathf.Abs(o - y) > (Mathf.Abs(x) < 3 && Mathf.Abs(z) < 3 ? 0f : 1f) || !Free(w, new Vector3(s.x + x, y + 0.5f, s.z + z))) return false;
            var e = fire - Way(turn + Across(0.20f)) * 8.5f;
            if (!Floor(w, e.x, e.z, out float ey) || Mathf.Abs(ey - y) > 1f) return false;
            Eye = new Vector3(e.x, Mathf.Max(ey, y) + 0.95f, e.z);
            if (!Roomy(w, Eye) || !Clear(w, Eye, fire + Vector3.up * 0.7f)) return false;
            // Open sky over most of the picture, a few trees at the edge of it.
            for (float a = -44f; a <= 44f; a += 8f) if (!Clear(w, Eye, Eye + (Way(turn + a) + Vector3.up * 0.45f) * 40f)) return false;
            int trees = Trees(w, Eye + Vector3.up * 1.2f, turn, 44f, 14f, 70f), water = 0;
            for (float d = 14f; d < 90f; d += 6f) { var m = Map(w, Eye.x + Way(turn + 10f).x * d, Eye.z + Way(turn + 10f).z * d); if (m.Water > m.Ground) water++; }
            Score = Mathf.Min(trees, 12) + water * 0.8f;
            Tilt = turn + Across(0.60f) - 135f;    // the milky way stands over the camp, the moon is behind the camera
            return trees >= 2;
        }

        public override void Enter(VoxelWorld w)
        {
            band.Clear();
            Cast(Campfire.Create(fire));
            for (int i = 0; i < Who.Length; i++) band.Add(Cast(Goblin.SpawnRemote(Who[i], 0, fire + Vector3.up * 0.01f)));
            Sit(0f);
        }

        void Sit(float t)
        {
            for (int i = 0; i < band.Count; i++)
            {
                if (band[i] == null) continue;
                float a = turn + new[] { 78f, -62f, 8f }[i];
                var p = fire + Way(a) * 1.45f;
                bool talks = (int)(t / 3.5f) % 3 == i && t % 3.5f > 0.6f && t % 3.5f < 2.4f;
                band[i].ApplyRemote(NetClient.HostNow, p, a + 180f + Mathf.Sin(t * 0.4f + i * 2f) * 14f, false, false, false, 20, -1f, (byte)(8 | (talks ? 32 : 0)));
            }
        }

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            Sit(t);
            float k = Ease(t / Length);
            View = Quaternion.Euler(Mathf.Lerp(-13f, -19f, k), turn + Mathf.Lerp(-1.5f, 1.5f, k), 0f);
        }
    }

    /// <summary>The sun comes up beside a mountain.</summary>
    public sealed class MountainScene : MenuScene
    {
        float turn, lift;
        Vector3 from;

        public MountainScene() { Hint = new Vector3(6803.5f, 117f, 4794.5f); Length = 21f; Time = 0.2445f; TimeSpeed = 0.00125f; CloudsFrom = 1250f; CloudSpeed = 14f; Fov = 50f; }

        static float Rise(VoxelWorld w, Vector3 eye, float yaw, float from, float to)
        {
            float best = -90f;
            var way = Way(yaw);
            for (float d = from; d <= to; d += 6f)
            {
                var m = Map(w, eye.x + way.x * d, eye.z + way.z * d);
                best = Mathf.Max(best, Mathf.Atan2(Mathf.Max(m.Ground, m.Water) - eye.y, d) * Mathf.Rad2Deg);
            }
            return best;
        }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            var c = Map(w, s.x, s.z);
            if (c.Water > c.Ground) return false;
            var eye = new Vector3(s.x, c.Ground + 7f, s.z);
            float peak = Rise(w, eye, s.y + Across(0.22f), 84f, 146f);
            if (peak < 15f || peak > 30f) return false;                                       // a peak, some way off
            if (Rise(w, eye, s.y + Across(0.76f), 10f, 150f) > 3.5f || Rise(w, eye, s.y + Across(0.64f), 10f, 150f) > 6f) return false;
            return Rise(w, eye, s.y + Across(0.22f), 8f, 60f) < 6f && Rise(w, eye, s.y + Across(0.04f), 8f, 60f) < 9f && Rise(w, eye, s.y, 10f, 60f) < 4f;
        }

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            if (!Quick(w, s)) return false;
            turn = s.y;
            Eye = new Vector3(s.x, Map(w, s.x, s.z).Ground + 7f, s.z);
            for (float k = -1f; k <= 5f; k += 1f) if (!Roomy(w, Eye + Way(turn + 90f) * k)) return false;
            for (float a = -40f; a <= 40f; a += 5f) if (!Clear(w, Eye, Eye + Way(turn + a) * 16f)) return false;
            from = Eye;
            int water = 0;
            for (float a = -30f; a <= 30f; a += 10f) for (float d = 10f; d < 80f; d += 6f) { var m = Map(w, Eye.x + Way(turn + a).x * d, Eye.z + Way(turn + a).z * d); if (m.Water > m.Ground) water++; }
            float peak = Rise(w, Eye, turn + Across(0.22f), 84f, 146f);
            Score = 20f - Mathf.Abs(peak - 23f) + Mathf.Min(water, 25) * 0.5f + Mathf.Max(0f, 4f - Rise(w, Eye, turn + Across(0.76f), 10f, 150f));
            Tilt = turn + Across(0.735f);
            return true;
        }

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            float k = t / Length;
            Eye = from + Way(turn + 90f) * Mathf.Lerp(0f, 3.4f, k) + Vector3.up * Mathf.Lerp(0f, 1.2f, k);
            View = Quaternion.Euler(-6.5f, turn, 0f);
        }
    }

    /// <summary>Deep in a cave: a spider family at its nest.</summary>
    public sealed class SpiderScene : MenuScene
    {
        SurfaceNode home;
        Vector3 aim, from;
        float turn;
        readonly List<Walker> family = new List<Walker>();
        readonly List<SurfaceNode> near = new List<SurfaceNode>();
        readonly List<int> far = new List<int>();

        sealed class Walker
        {
            public WildAnimal Body;
            public readonly SpiderMover Legs = new SpiderMover();
            public readonly List<SurfaceNode> Route = new List<SurfaceNode>();
            public int Step;
            public float Wait, Speed, Still;

            /// <summary>The way to go now, along the route: as in the game (Wildlife/SpiderBrain.cs), into the wall or over the edge where the route changes to another face.</summary>
            public Vector3 Go(float dt)
            {
                var here = Legs.Node;
                int before = Step;
                for (int k = Mathf.Min(Step + 6, Route.Count) - 1; k >= Step; k--) if (Route[k].Same(here)) { Step = k + 1; break; }
                while (Step < Route.Count - 1 && Route[Step].Face == Legs.Face && (Route[Step].Point - Legs.Point).sqrMagnitude < 0.16f) Step++;
                Still = Step == before ? Still + dt : 0f;
                if (Still > 1.6f) { Step = Route.Count; Still = 0f; }      // something is in the way: somewhere else then
                if (Step >= Route.Count) return Vector3.zero;
                var next = Route[Step];
                var way = Vector3.ProjectOnPlane(next.Point - Legs.Point, Legs.Up);
                if (next.Face != Legs.Face)
                {
                    var on = next.Normal;
                    if (Mathf.Abs(Vector3.Dot(on, Legs.Up)) < 0.5f)
                    {
                        if (Vector3.Dot(next.Point - Legs.Point, Legs.Up) > 0f) on = -on;
                        way = on * 0.7f + Vector3.ProjectOnPlane(way, on);
                    }
                }
                else if (way.sqrMagnitude < 0.0025f) { Step++; return Vector3.zero; }
                return way.normalized * Speed;
            }
        }

        public SpiderScene() { Hint = new Vector3(3669.5f, 359f, 2865.5f); Length = 19f; Time = 0.5f; Fov = 52f; }

        public override IEnumerable<Vector3> Around(Vector3 from, float step, int most) { foreach (var s in base.Around(from, 14f, most)) if (s.y < 45f) yield return s; }

        public override bool Quick(VoxelWorld w, Vector3 s)
        {
            int x = Mathf.FloorToInt(s.x), z = Mathf.FloorToInt(s.z);
            w.Generator.StoneLayers(x, z, out int hard, out int soft);
            for (int y = soft - 6; y > hard + 6; y -= 5) if (w.Generator.Caves.RegularCaveExact(x, y, z, hard, soft)) return true;
            return false;
        }

        public override bool Try(VoxelWorld w, Vector3 s)
        {
            int bx = Mathf.FloorToInt(s.x), bz = Mathf.FloorToInt(s.z);
            w.Generator.StoneLayers(bx, bz, out int hard, out int soft);   // nests are in the caves of the regular stone
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) w.GetBlock(bx + x * 10, 10, bz + z * 10);   // loads it
            Score = 0f;
            for (int ox = -8; ox <= 8; ox += 4) for (int oz = -8; oz <= 8; oz += 4)
                for (int y = soft; y > hard; y--)
                {
                    int x = bx + ox, z = bz + oz;
                    if (!SpiderCaves.ValidFloor(w, x, y, z)) continue;
                    var node = new SurfaceNode(new Vector3Int(x, y, z), SpiderGrid.Floor);
                    // Walls close by on some sides, a roof not too high, and somewhere to look at it from.
                    int walls = 0, roof = 0;
                    for (int d = 0; d < 4; d++) { var way = d == 0 ? Vector3Int.right : d == 1 ? Vector3Int.left : d == 2 ? new Vector3Int(0, 0, 1) : new Vector3Int(0, 0, -1); for (int k = 2; k <= 5; k++) if (SpiderGrid.Solid(w, node.Cell + Vector3Int.up + way * k)) { walls++; break; } }
                    for (int k = 3; k <= 9; k++) if (SpiderGrid.Solid(w, node.Cell + Vector3Int.up * k)) { roof = k; break; }
                    if (walls < 1 || walls > 3 || roof < 4) continue;
                    for (int a = 0; a < 360; a += 20)
                        foreach (float d in new[] { 7.5f, 6f, 5f })
                        {
                            var e = node.Point + Way(a) * d;
                            for (float h = 1.1f; h < 3.2f; h += 0.7f)
                            {
                                var eye = new Vector3(e.x, node.Point.y + h, e.z);
                                if (!Roomy(w, eye) || !Clear(w, eye, node.Point + Vector3.up * 0.6f) || !Clear(w, eye, node.Point + Vector3.up * 2.2f)) continue;
                                float room = 0f;
                                for (float b = -36f; b <= 36f; b += 9f) for (float k = 1f; k < 13f; k += 1f) { if (!Free(w, eye + Way(a + 180f + b) * k)) break; room += 1f; }
                                float score = room * 0.12f + walls * 2.5f + (roof <= 7 ? 2f : 0f) + h * 0.5f;
                                if (score <= Score) continue;
                                Score = score; home = node; from = eye; turn = a + 180f;
                            }
                        }
                }
            if (Score < 9f) return false;
            aim = home.Point + Vector3.up * 1.0f;
            Eye = from;
            return true;
        }

        public override void Enter(VoxelWorld w)
        {
            family.Clear();
            Cast(SpiderNestView.Create(home));
            SpiderGrid.Flood(w, home, 9, 1400, near, far);
            near.RemoveAll(n => (n.Point - from).magnitude < 4.2f);   // not into the camera
            var rng = new System.Random(5);
            for (int i = 0; i < 7 && near.Count > 0; i++)
            {
                var at = near[rng.Next(near.Count)];
                for (int k = 0; k < 30 && family.Exists(o => (o.Legs.Point - at.Point).magnitude < 2.4f); k++) at = near[rng.Next(near.Count)];
                var s = new Walker { Speed = 1.1f + (float)rng.NextDouble() * 1.3f, Wait = (float)rng.NextDouble() * 1.5f };
                s.Body = Cast(WildAnimal.SpawnRemote(0, false, at.Point, i < 5 ? SpiderKind.Hunter : SpiderKind.Weaver));
                s.Legs.Place(at, SpiderGrid.Dir[(at.Face + 2) % 6]);
                family.Add(s);
            }
        }

        public override void Tick(VoxelWorld w, float t, float dt)
        {
            foreach (var s in family)
            {
                if (s.Body == null) continue;
                var wish = Vector3.zero;
                if (s.Wait > 0f) s.Wait -= dt;
                else if (s.Step >= s.Route.Count)
                {
                    // Somewhere else round the nest, with a short rest now and then.
                    s.Route.Clear(); s.Step = 0;
                    var goal = near[Random.Range(0, near.Count)];
                    SpiderGrid.Find(w, s.Legs.Node, goal.Point, false, SpiderTaste.Even(Random.Range(0, 99)), 900, s.Route);
                    if (Random.value < 0.35f) s.Wait = Random.Range(0.4f, 1.8f);
                }
                else
                {
                    wish = s.Go(dt);
                    // Not through each other: the one behind turns round.
                    if (family.Exists(o => o != s && Vector3.Dot(o.Legs.Point - s.Legs.Point, wish) > 0f && (o.Legs.Point - s.Legs.Point).magnitude < 1.7f)) { wish = Vector3.zero; s.Step = s.Route.Count; s.Wait = Random.Range(0.1f, 0.5f); }
                }
                s.Legs.Tick(w, wish, Vector3.zero, dt);
                s.Body.ApplyRemoteSpider(NetClient.HostNow, s.Legs.DrawnPoint, s.Legs.DrawnTurn, 0, 16, 0);
            }
            float k = Ease(t / Length);
            var side = Way(turn + 90f);
            Eye = from + side * Mathf.Lerp(-0.35f, 0.45f, k) + Way(turn) * Mathf.Lerp(-0.2f, 0.7f, k);
            var to2 = Quaternion.LookRotation(aim - Eye).eulerAngles;
            View = Quaternion.Euler(to2.x - 3f, to2.y + 9f, 0f);

            // Cold light from a crack behind the nest, and a warm torch out of sight on the left.
            var lamps = MenuScenes.Lamps;
            lamps.Clear();
            float flicker = 1f + 0.07f * Mathf.Sin(t * 9f) + 0.05f * Mathf.Sin(t * 23f);
            lamps.Add((home.Point + Vector3.up * 3.2f + Way(turn) * 1.6f + side * 1.5f, 13f, new Color(0.42f, 0.66f, 1f) * 1.7f));
            lamps.Add((Eye - side * 2.6f + Vector3.up * 0.8f + Way(turn) * 1.5f, 11f, new Color(1f, 0.60f, 0.28f) * (1.15f * flicker)));
        }
    }
}
