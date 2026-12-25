using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Point lights for the unlit voxel shaders. Every frame it picks the closest torches and lanterns
    /// (plus the lantern helmet on your head) and hands them to the shaders as global arrays
    /// (_PtPos, _PtCol, _PtCount, see Resources/VoxelLights.cginc). Nothing is re-meshed when a light
    /// appears, burns out or flickers.
    ///
    /// Torches burn for 15 minutes, lanterns for 2 hours; the time left is kept in the block entity
    /// (Machines), so it is saved with the world. In its last minute a torch gets dim and flickers.
    /// The lantern helmet works while it is anywhere in your inventory: H switches its lamp on and off.
    /// </summary>
    public sealed class LightSystem : MonoBehaviour
    {
        public const float TorchSeconds = 900f;
        public const float LanternSeconds = 7200f;
        const int MaxLights = 16;

        static readonly Color TorchColour = new Color(1.00f, 0.58f, 0.24f);
        static readonly Color LanternColour = new Color(1.00f, 0.74f, 0.40f);
        static readonly Color HelmetColour = new Color(1.00f, 0.80f, 0.55f);
        const float TorchRadius = 10f, LanternRadius = 14f, HelmetRadius = 13f;

        public static LightSystem Instance { get; private set; }

        /// <summary>The helmet lamp is on (only matters while a lantern helmet is in the inventory).</summary>
        public bool HelmetOn = true;

        readonly Vector4[] pos = new Vector4[MaxLights];
        readonly Vector4[] col = new Vector4[MaxLights];
        readonly float[] dist = new float[MaxLights];
        readonly System.Collections.Generic.List<(Vector3 at, float strength, float d)> glows = new System.Collections.Generic.List<(Vector3, float, float)>();

        public static float BurnSeconds(BlockType t) => t == BlockType.Lantern ? LanternSeconds : TorchSeconds;

        void Awake()
        {
            Instance = this;
            Shader.SetGlobalFloat("_PtCount", 0f);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat("_PtCount", 0f);
            if (Instance == this) Instance = null;
        }

        DayNightCycle dayNight;
        float nextFind;

        /// <summary>Tells the shaders where the sun is (same maths as DayNightCycle's sky pivot).</summary>
        void UpdateSun()
        {
            if (dayNight == null && Time.unscaledTime >= nextFind)
            {
                dayNight = FindFirstObjectByType<DayNightCycle>();
                nextFind = Time.unscaledTime + 2f;
            }
            Vector3 dir = new Vector3(0.3f, 0.8f, 0.5f);
            if (dayNight != null)
            {
                float a = (dayNight.timeOfDay - 0.25f) * Mathf.PI * 2f;
                float h = Mathf.Sin(a), z = Mathf.Cos(a);
                dir = Quaternion.Euler(0f, dayNight.pathTilt, 0f) * new Vector3(0f, h, z);
            }
            Shader.SetGlobalVector("_SunDir", new Vector4(dir.x, dir.y, dir.z, 0f));
        }

        void Update()
        {
            UpdateSun();
            UpdateDark();
            var gm = GameManager.Instance;
            if (gm != null && !gm.InGame && MenuScenes.Running && Camera.main != null) { MenuLights(Camera.main.transform.position); return; }
            if (gm == null || gm.Player == null || gm.Player.CameraPivot == null || !gm.InGame)
            {
                Shader.SetGlobalFloat("_PtCount", 0f);
                return;
            }

            Vector3 eye = gm.Player.CameraPivot.position;
            int n = 0;
            // Faint fixed sconces only in loaded sites. A removed or replaced torch loses the site glow.
            var sites = gm.World.Sites;
            if (sites != null)
            foreach (var group in sites.Lamps.Values)
            foreach (var p in group)
            {
                var point = (Vector3)p + new Vector3(0.5f, 0.65f, 0.5f);
                float d = (point - eye).sqrMagnitude;
                if (d > 60f * 60f) continue;
                var lit = gm.World.GetBlock(p.x, p.y, p.z);
                if (lit == BlockType.DwarfLamp) Add(ref n, point - Vector3.up * 0.15f, 9.5f, new Color(1f, 0.74f, 0.36f) * 1.45f, d);   // never goes out
                else if (d < 36f * 36f && lit == BlockType.Torch && !gm.World.HasEdit(p))
                    Add(ref n, point, 5.5f, TorchColour * (1.25f + 0.07f * Mathf.Sin(Time.time * 8 + p.x)), d);
            }

            bool hasHelmet = gm.Inventory != null && gm.Inventory.CountOf((ushort)ItemId.LanternHelmet) > 0 ||
                gm.Local != null && gm.Local.Equip[(int)EquipSlot.Head].id == (ushort)ItemId.LanternHelmet;   // worn on the head works too
            if (hasHelmet && !gm.Paused && !gm.InventoryOpen && Input.GetKeyDown(Keys.Of(KeyCode.H)))
                HelmetOn = !HelmetOn;

            if (hasHelmet && HelmetOn)
            {
                // The lamp sits just above and in front of the eyes, with a tiny flicker.
                float f = 1f + 0.03f * Mathf.Sin(Time.time * 17f);
                Add(ref n, eye + Vector3.up * 0.25f + gm.Player.CameraPivot.forward * 0.3f, HelmetRadius, HelmetColour * (1.15f * f), 0f);
            }

            // The Miner's own trait: a cool even light round the eyes that only they see (Classes/PlayerClass.cs). Full in caves, less under the open sky.
            if (Classes.NightEyes)
                Add(ref n, eye, ClassSettings.SightRadius, ClassSettings.SightColour * Mathf.Lerp(1f, 0.55f, Look.Outdoors), 0f);

            // Night vision of the power armor (DeepDark/DeepHud.cs): a wide green light only its wearer sees. Like every lamp it does nothing in the hard stone.
            if (DeepHud.NightSight > 0.01f)
                Add(ref n, eye, DeepSettings.NightReach, new Color(0.62f, 1f, 0.70f) * (2.6f * DeepHud.NightSight * Mathf.Lerp(1f, 0.6f, Look.Outdoors)), 0f);

            // The glowbacks: the only light that works down there.
            foreach (var m in DeepMob.All)
                if (m is Glowback g && (g.transform.position - eye).sqrMagnitude < 70f * 70f)
                    Add(ref n, g.LightAt, g.Radius, g.Light, (g.LightAt - eye).sqrMagnitude, true);

            // Tier 3: a faint pale light around uncovered Voltite (Tier3/VoltiteGlow.cs, numbers in Tier3/Tier3Settings.cs).
            foreach (var v in VoltiteGlow.Near(gm.World, eye))
                Add(ref n, v, Tier3Settings.GlowRadius, VoltiteGlow.Colour, (v - eye).sqrMagnitude);

            // Chandeliers, candles, hanging lanterns and hearths (Home/Home.cs): they never burn out.
            foreach (var p in Home.Lit)
            {
                if ((p - eye).sqrMagnitude > 52f * 52f) continue;
                var (radius, colour, at) = Home.LightOf(Home.Get(p));
                float ph = p.x * 12.9898f + p.z * 78.233f + p.y * 37.719f;
                Add(ref n, p + at, radius, colour * (1f + 0.045f * Mathf.Sin(Time.time * 7f + ph) + 0.03f * Mathf.Sin(Time.time * 17f + ph * 1.7f)), (p + at - eye).sqrMagnitude);
            }

            // Goblins sit round these (Combat/Campfire.cs).
            foreach (var f in Campfire.All)
            {
                var flame = f.transform.position + Vector3.up * 0.5f;
                float d = (flame - eye).sqrMagnitude;
                if (d < 50f * 50f) Add(ref n, flame, Campfire.LightRadius, Campfire.LightColour * f.Glow, d);
            }

            if (Machines.Instance != null)
            {
                foreach (var e in Machines.Instance.With(Machines.Job.Shines))
                {
                    if (BlockInfo.IsBeacon(e.Type))
                    {
                        // Tier 2 beacon: a very faint, steady red glow (Items/Tier2Settings.cs).
                        var glow = new Vector3(e.Pos.x + 0.5f, e.Pos.y + 0.3f, e.Pos.z + 0.5f);
                        float gd = (glow - eye).sqrMagnitude;
                        if (gd < 40f * 40f) Add(ref n, glow, Tier2Settings.BeaconLightRadius, new Color(1f, 0.12f, 0.10f) * Tier2Settings.BeaconLightStrength, gd);
                        continue;
                    }
                    if (!BlockInfo.IsLight(e.Type)) continue;
                    var centre = new Vector3(e.Pos.x + 0.5f, e.Pos.y + (e.Type == BlockType.Lantern ? 0.45f : 0.7f), e.Pos.z + 0.5f);
                    float d = (centre - eye).sqrMagnitude;
                    float radius = e.Type == BlockType.Lantern ? LanternRadius : TorchRadius;
                    float reach = radius + 40f;                  // lights further away than this cannot be seen lighting anything near you
                    if (d > reach * reach) continue;

                    // Flicker: two out-of-phase waves per light (the position makes every torch different).
                    float ph = e.Pos.x * 12.9898f + e.Pos.z * 78.233f + e.Pos.y * 37.719f;
                    float flicker = e.Type == BlockType.Lantern
                        ? 1f + 0.025f * Mathf.Sin(Time.time * 6f + ph)
                        : 1f + 0.10f * Mathf.Sin(Time.time * 11f + ph) + 0.06f * Mathf.Sin(Time.time * 23f + ph * 1.7f);
                    // Running out: the last 60 seconds get dim and unsteady.
                    float left = e.Fuel;
                    float fade = Mathf.Clamp01(left / 60f);
                    if (fade < 1f) flicker *= Mathf.Lerp(0.35f, 1f, fade) * (1f - (1f - fade) * 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 31f + ph)));
                    Add(ref n, centre, radius * Mathf.Lerp(0.6f, 1f, fade), (e.Type == BlockType.Lantern ? LanternColour : TorchColour) * (1.5f * flicker), d);
                }
            }

            // The glow of fires and ovens at work. Only with room to spare and four at most: a wall of furnaces must never put out a torch.
            glows.Clear();
            MachineMotion.Lights(eye, glows);
            glows.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < glows.Count && i < 4 && n < MaxLights; i++)
                Add(ref n, glows[i].at, 4.5f, new Color(1f, 0.50f, 0.20f) * (0.85f * glows[i].strength), glows[i].d);

            for (int i = n; i < MaxLights; i++) { pos[i] = Vector4.zero; col[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray("_PtPos", pos);
            Shader.SetGlobalVectorArray("_PtCol", col);
            Shader.SetGlobalFloat("_PtCount", n);
        }

        float darkTop, darkEye, nextDark;
        /// <summary>Tells the shaders where the hard stone begins (DeepDark/DeepSettings.cs): below it no lamp works.</summary>
        void UpdateDark()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null || gm.Player.CameraPivot == null || gm.World.Generator == null || Moon.Contains(gm.Player.transform.position))
            {
                Shader.SetGlobalVector("_Deep", Vector4.zero); Shader.SetGlobalFloat("_DeepEye", 0f); darkTop = 0f;
                return;
            }
            var eye = gm.Player.CameraPivot.position;
            gm.World.Generator.StoneLayers(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.z), out int top, out _);
            darkTop = darkTop == 0f || Mathf.Abs(darkTop - top) > 12f ? top : Mathf.MoveTowards(darkTop, top, Time.deltaTime * 5f);
            Shader.SetGlobalVector("_Deep", new Vector4(darkTop, DeepSettings.DarkFade, DeepSettings.DarkSight, DeepSettings.DarkReach));
            if (Time.time >= nextDark)
            {
                nextDark = Time.time + .2f;
                darkEye = eye.y > top ? 0f : Mathf.Clamp01((top - eye.y) / DeepSettings.DarkFade) * CaveFog.Shelter(gm.World, eye);
            }
            Dark = Mathf.MoveTowards(Dark, darkEye, Time.deltaTime);
            Shader.SetGlobalFloat("_DeepEye", Dark);
        }
        /// <summary>How deep in the dark of the hard stone this player's eyes are, 0 to 1.</summary>
        public static float Dark { get; private set; }

        /// <summary>Behind the title menu: the lamps of the scene and its campfires.</summary>
        void MenuLights(Vector3 eye)
        {
            int n = 0;
            foreach (var l in MenuScenes.Lamps) Add(ref n, l.at, l.radius, l.colour, (l.at - eye).sqrMagnitude);
            foreach (var f in Campfire.All) Add(ref n, f.transform.position + Vector3.up * 0.5f, Campfire.LightRadius, Campfire.LightColour * f.Glow, 1f);
            Shader.SetGlobalVectorArray("_PtPos", pos);
            Shader.SetGlobalVectorArray("_PtCol", col);
            Shader.SetGlobalFloat("_PtCount", n);
        }

        /// <summary>Adds a light, or (when the list is full) replaces the farthest one if this is closer.</summary>
        void Add(ref int n, Vector3 where, float radius, Color colour, float sqrDist, bool deep = false)
        {
            int slot = n;
            if (n >= MaxLights)
            {
                int far = 0;
                for (int i = 1; i < MaxLights; i++) if (dist[i] > dist[far]) far = i;
                if (sqrDist >= dist[far]) return;
                slot = far;
            }
            else n++;
            pos[slot] = new Vector4(where.x, where.y, where.z, radius);
            col[slot] = new Vector4(colour.r, colour.g, colour.b, deep ? 1f : 0f);
            dist[slot] = sqrDist;
        }
    }
}
