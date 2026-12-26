using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>A named marker on the map (block coordinates). Saved with the world.</summary>
    [Serializable]
    public struct MapWaypoint
    {
        public string name;
        public int x, y, z;
        public int color;   // index into MapSystem.WaypointColors
    }

    /// <summary>
    /// The minimap (top right corner), the full map (M), waypoints and the single home.
    /// The map is drawn from the world generator, so it never needs the terrain to be loaded. A square of the
    /// world only shows up on the full map after the player has been near it. What was explored, the waypoints
    /// and the home are saved in the world file (see SaveData.mapSeen and friends).
    /// </summary>
    public sealed class MapSystem : MonoBehaviour
    {
        public static MapSystem Instance { get; private set; }
        /// <summary>True while the waypoint name box has the keyboard (so M and E must not be taken as hotkeys).</summary>
        public static bool TextFocused { get; private set; }

        public static readonly Color[] WaypointColors =
        {
            new Color(1f, 0.35f, 0.3f), new Color(1f, 0.8f, 0.2f), new Color(0.4f, 0.9f, 0.4f),
            new Color(0.35f, 0.75f, 1f), new Color(0.8f, 0.5f, 1f), new Color(1f, 0.6f, 0.2f),
        };

        const int Cell = 8;                                           // blocks per pixel of the full map
        const int Side = WorldSettings.SizeBlocks / Cell;             // full map is Side x Side pixels
        const int DiscoverRadius = 14;                                // cells (112 blocks) around the player
        const int MiniPx = 72;                                        // minimap texture size in pixels
        const int MiniScale = 2;                                      // blocks per minimap pixel
        const int MiniShown = 64;                                     // pixels of the texture that are shown
        const int MaxWaypoints = 64;

        GameManager gm;
        WorldGenerator gen;

        // full map: state 0 = never seen, 1 = seen but not coloured yet, 2 = coloured
        byte[] state;
        Color32[] fullPix;
        Texture2D full;
        bool fullDirty;
        float nextApply;
        int scanIndex;
        Vector2 lastDiscover = new Vector2(-9999f, -9999f);

        // minimap
        Texture2D mini;
        Color32[] miniPix;
        int miniCx, miniCz;           // block at the centre of the shown texture
        bool miniValid;
        int buildCx, buildCz, buildRow = MiniPx;

        // data
        readonly List<MapWaypoint> waypoints = new List<MapWaypoint>();
        bool hasHome;
        Vector3 home;
        float homeYaw;
        public bool ShowMinimap = true;

        // full map view
        Vector2 viewCenter;
        float ppb = 0.8f;             // screen pixels per block
        bool viewInit;
        Vector2 dragStart; bool dragging, mouseDownOnMap; float dragMoved;
        bool hasPoint; Vector2Int point;
        int selectedWp = -1;
        string newName = "";
        Vector2 listScroll;
        Rect nameRect;
        Texture2D arrow;

        void Awake()
        {
            Instance = this;
            gm = GetComponent<GameManager>();
            ShowMinimap = PlayerPrefs.GetInt("Autonomia.Minimap", 1) != 0;
            arrow = MakeArrow();
        }

        // ---------------------------------------------------------------- world lifecycle

        /// <summary>Called when a world is opened: loads what was saved and starts with a clean map.</summary>
        public void Load(SaveData d)
        {
            gen = gm.World.Generator;
            state = new byte[Side * Side];
            fullPix = new Color32[Side * Side];
            if (full == null)
            {
                full = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                mini = new Texture2D(MiniPx, MiniPx, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                miniPix = new Color32[MiniPx * MiniPx];
            }
            full.SetPixels32(fullPix);
            full.Apply(false);
            fullDirty = false;
            scanIndex = 0;
            lastDiscover = new Vector2(-9999f, -9999f);
            miniValid = false;
            buildRow = MiniPx;
            viewInit = false;
            hasPoint = false; selectedWp = -1;
            homeWait = -1f;

            waypoints.Clear();
            if (d.waypoints != null) waypoints.AddRange(d.waypoints);
            hasHome = d.hasHome;
            home = new Vector3(d.homeX, d.homeY, d.homeZ);
            homeYaw = d.homeYaw;

            if (!string.IsNullOrEmpty(d.mapSeen))
            {
                try
                {
                    Unpack(d.mapSeen, state);   // coloured again, a bit at a time, in Update
                }
                catch (FormatException) { /* damaged map data: start unexplored */ }
            }
        }

        /// <summary>Called by the save: writes the explored squares, the waypoints and the home into the save data.</summary>
        public void Export(SaveData d)
        {
            if (state == null) return;
            d.mapSeen = Pack(state);
            d.waypoints = waypoints.ToArray();
            d.hasHome = hasHome;
            d.homeX = home.x; d.homeY = home.y; d.homeZ = home.z; d.homeYaw = homeYaw;
        }

        /// <summary>One bit per square (seen or not), as base64 text.</summary>
        public static string Pack(byte[] state)
        {
            byte[] bits = new byte[(state.Length + 7) / 8];
            for (int i = 0; i < state.Length; i++)
                if (state[i] != 0) bits[i >> 3] |= (byte)(1 << (i & 7));
            return Convert.ToBase64String(bits);
        }

        /// <summary>Marks the squares of a packed string as seen (state 1). Throws FormatException on damaged text.</summary>
        public static void Unpack(string text, byte[] state)
        {
            byte[] bits = Convert.FromBase64String(text);
            for (int i = 0; i < state.Length && (i >> 3) < bits.Length; i++)
                if ((bits[i >> 3] & (1 << (i & 7))) != 0) state[i] = 1;
        }

        // ---------------------------------------------------------------- terrain colours

        static readonly Color Shallow = new Color(0.30f, 0.58f, 0.88f), Deep = new Color(0.10f, 0.25f, 0.58f);
        static readonly Color Sand = new Color(0.86f, 0.80f, 0.52f), Low = new Color(0.42f, 0.70f, 0.30f), High = new Color(0.27f, 0.52f, 0.24f);
        static readonly Color Rock = new Color(0.52f, 0.51f, 0.48f), Snow = new Color(0.96f, 0.97f, 1f);

        public static Color32 Terrain(WorldGenerator gen, int x, int z, int step)
        {
            int S = WorldSettings.SizeBlocks - 1;
            x = Mathf.Clamp(x, 0, S); z = Mathf.Clamp(z, 0, S);
            var c = gen.Sample(x, z);
            var n = gen.Sample(Mathf.Clamp(x - step, 0, S), Mathf.Clamp(z + step, 0, S));   // the north-west neighbour lights the relief
            float relief = Mathf.Clamp((c.Ground - n.Ground) * 0.035f, -0.2f, 0.2f);
            Color col;
            if (Moon.Contains(x, z)) col = new Color(0.42f, 0.42f, 0.44f);
            else if (c.Water >= 0)
            {
                col = Color.Lerp(Shallow, Deep, Mathf.Clamp01((c.Water - c.Ground) / 7f));
                if (c.Biome == Biome.Snow) col = Color.Lerp(col, new Color(0.80f, 0.90f, 0.97f), 0.75f);   // frozen over
                relief *= 0.25f;
            }
            else
            {
                int h = c.Ground - WorldGenerator.WaterLevel;
                if (c.Lava > 0) col = new Color(0.90f, 0.36f, 0.08f);
                else if (c.Bare) col = Rock;
                else if (c.Shore || h <= 1) col = Sand;
                else if (c.Raised > 0) col = new Color(0.20f, 0.20f, 0.23f);                         // a volcano's basalt
                else if (c.Biome == Biome.Snow) col = Snow;
                else if (c.Biome == Biome.Desert) col = Sand;
                else if (c.Biome == Biome.Stonelands) col = Rock;
                else if (h >= 46) col = Snow;
                else if (h >= 30) col = Color.Lerp(Rock, Snow, Mathf.Clamp01((h - 30) / 16f) * 0.5f);
                else if (c.Biome == Biome.OakForest || c.Biome == Biome.SpruceForest)
                    col = Color.Lerp(High, new Color(0.10f, 0.30f, 0.14f), c.Biome == Biome.SpruceForest ? 0.75f : 0.45f);   // forests darker
                else col = Color.Lerp(Low, High, Mathf.Clamp01(h / 22f));
            }
            float k = 1f + relief;
            return new Color32((byte)Mathf.Clamp(col.r * k * 255f, 0, 255), (byte)Mathf.Clamp(col.g * k * 255f, 0, 255), (byte)Mathf.Clamp(col.b * k * 255f, 0, 255), 255);
        }

        void ColorCell(int cx, int cz)
        {
            int i = cz * Side + cx;
            fullPix[i] = Terrain(gen, cx * Cell + Cell / 2, cz * Cell + Cell / 2, Cell);
            state[i] = 2;
            fullDirty = true;
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            if (gm == null || !gm.InGame || gen == null || gm.World.Generator != gen) { homeWait = -1f; return; }
            WaitForHome();

            Vector3 p = gm.Player.transform.position;
            var flat = new Vector2(p.x, p.z);
            if ((flat - lastDiscover).sqrMagnitude >= 12f * 12f)
            {
                lastDiscover = flat;
                int pcx = Mathf.FloorToInt(p.x / Cell), pcz = Mathf.FloorToInt(p.z / Cell);
                for (int dz = -DiscoverRadius; dz <= DiscoverRadius; dz++)
                    for (int dx = -DiscoverRadius; dx <= DiscoverRadius; dx++)
                    {
                        if (dx * dx + dz * dz > DiscoverRadius * DiscoverRadius) continue;
                        int cx = pcx + dx, cz = pcz + dz;
                        if (cx < 0 || cz < 0 || cx >= Side || cz >= Side) continue;
                        if (state[cz * Side + cx] != 2) ColorCell(cx, cz);
                    }
            }

            // colour the squares that came from the save (or from "reveal all"), a few per frame
            int budget = 1500, scanned = 0;
            while (budget > 0 && scanned < 60000 && scanIndex < state.Length)
            {
                if (state[scanIndex] == 1) { ColorCell(scanIndex % Side, scanIndex / Side); budget--; }
                scanIndex++; scanned++;
            }

            if (fullDirty && Time.unscaledTime >= nextApply)
            {
                full.SetPixels32(fullPix);
                full.Apply(false);
                fullDirty = false;
                nextApply = Time.unscaledTime + 0.25f;
            }

            UpdateMini(p);
        }

        void UpdateMini(Vector3 p)
        {
            int px = Mathf.RoundToInt(p.x / 2f) * 2, pz = Mathf.RoundToInt(p.z / 2f) * 2;
            if (buildRow >= MiniPx)   // idle: start a rebuild when the shown picture is out of date
            {
                if (!miniValid || Mathf.Abs(px - miniCx) >= 8 || Mathf.Abs(pz - miniCz) >= 8)
                {
                    buildCx = px; buildCz = pz; buildRow = 0;
                }
            }
            if (buildRow < MiniPx)
            {
                int last = Mathf.Min(buildRow + 10, MiniPx);
                for (int j = buildRow; j < last; j++)
                    for (int i = 0; i < MiniPx; i++)
                    {
                        int x = buildCx + (i - MiniPx / 2) * MiniScale, z = buildCz + (j - MiniPx / 2) * MiniScale;
                        miniPix[j * MiniPx + i] = x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks
                            ? new Color32(8, 10, 14, 255) : Terrain(gen, x, z, MiniScale * 2);
                    }
                buildRow = last;
                if (buildRow >= MiniPx)
                {
                    mini.SetPixels32(miniPix);
                    mini.Apply(false);
                    miniCx = buildCx; miniCz = buildCz;
                    miniValid = true;
                }
            }
        }

        // ---------------------------------------------------------------- home and waypoints

        public bool HasHome => hasHome;

        public void SetHome()
        {
            if (RocketRide.Riding) { gm.ShowToast("Get out of the rocket first"); return; }
            Vector3 p = gm.Player.transform.position;
            bool moved = hasHome;
            home = p; homeYaw = gm.Player.Yaw; hasHome = true;
            gm.ShowToast(moved ? "Home moved here" : "Home set");
        }

        bool Solid(int x, int y, int z)
        {
            var b = gm.World.GetBlock(x, y, z);
            return b != BlockType.Air && b != BlockType.Water;
        }

        /// <summary>Seconds you stand still after pressing Go home (Oliver, 26 Dec 2026).</summary>
        public const float HomeSeconds = 3f;
        float homeWait = -1f;         // what is left of them, or below 0: not on the way
        Vector3 homeStood;

        /// <summary>Seconds left until you are taken home, or 0.</summary>
        public float GoingHome => homeWait < 0f ? 0f : Mathf.Max(0.001f, homeWait);

        bool MayGoHome()
        {
            if (!hasHome || gm.Dead) return false;
            if (RocketRide.Riding || Moon.Contains(gm.Player.transform.position) != Moon.Contains(home)) { gm.ShowToast(RocketRide.Riding ? "Get out of the rocket first" : "Too far: only the rocket goes between the moon and the Earth"); return false; }
            return true;
        }

        /// <summary>The button on the map: shuts the map and starts the count. Moving stops it.</summary>
        public void GoHome()
        {
            if (!MayGoHome()) return;
            gm.SetInventoryOpen(false);
            homeStood = gm.Player.transform.position;
            homeWait = HomeSeconds;
        }

        void WaitForHome()
        {
            if (homeWait < 0f) return;
            Vector3 moved = gm.Player.transform.position - homeStood;
            // A step or a jump. The little settling of somebody who stands does not count.
            if (gm.Dead || RocketRide.Riding || ZipRide.Riding || new Vector2(moved.x, moved.z).magnitude > 0.25f || Mathf.Abs(moved.y) > 0.5f)
            {
                homeWait = -1f;
                if (!gm.Dead) gm.ShowToast("You moved: not going home");
                return;
            }
            homeWait -= Time.deltaTime;
            if (homeWait <= 0f) { homeWait = -1f; Arrive(); }
        }

        /// <summary>The count in the middle of the screen.</summary>
        public void DrawHomeWait(float s)
        {
            if (homeWait < 0f) return;
            var box = new Rect(Screen.width / 2f - 130f * s, Screen.height * 0.26f, 260f * s, 92f * s);
            Glass.Box(box, Glass.A(Glass.Fill, 0.72f), 10f * s);
            Glass.Ring(box, Glass.Edge, Mathf.Max(1f, 1.6f * s), 10f * s);
            var number = new GUIStyle(UiKit.Center) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(40 * s) };
            number.normal.textColor = Glass.Text;
            GUI.Label(new Rect(box.x, box.y + 4f * s, box.width, 52f * s), Mathf.CeilToInt(homeWait).ToString(), number);
            var small = new GUIStyle(number) { fontStyle = FontStyle.Normal, fontSize = Mathf.RoundToInt(14 * s) };
            GUI.Label(new Rect(box.x, box.y + 56f * s, box.width, 20f * s), "Going home: stand still", small);
            UiKit.Fill(new Rect(box.x + 16f * s, box.yMax - 9f * s, (box.width - 32f * s) * (1f - homeWait / HomeSeconds), 3f * s), new Color(1f, 0.62f, 0.2f));
        }

        void Arrive()
        {
            if (!MayGoHome()) return;
            int x = Mathf.FloorToInt(home.x), z = Mathf.FloorToInt(home.z);
            int y = Mathf.Clamp(Mathf.FloorToInt(home.y), 1, WorldSettings.Height - 4);
            int top = WorldSettings.Height - 3;
            // if the ground changed since the home was set, stand on top of whatever is there now
            while (y < top && (Solid(x, y, z) || Solid(x, y + 1, z))) y++;
            gm.Player.Teleport(new Vector3(home.x, Mathf.Max(home.y, y + 0.01f), home.z));
            gm.Player.Yaw = homeYaw;
        }

        void AddWaypoint(int x, int y, int z)
        {
            if (waypoints.Count >= MaxWaypoints) { gm.ShowToast("Too many waypoints (max " + MaxWaypoints + ")"); return; }
            string name = newName.Trim();
            if (name.Length == 0) name = "Waypoint " + (waypoints.Count + 1);
            waypoints.Add(new MapWaypoint { name = name, x = x, y = y, z = z, color = waypoints.Count % WaypointColors.Length });
            selectedWp = waypoints.Count - 1;
            newName = "";
            GUI.FocusControl(null);
            gm.ShowToast("Waypoint added: " + name);
        }

        void RemoveWaypoint(int i)
        {
            if (i < 0 || i >= waypoints.Count) return;
            waypoints.RemoveAt(i);
            selectedWp = -1;
        }

        // ---------------------------------------------------------------- minimap drawing

        /// <summary>Draws the minimap in the top right corner. Called by the HUD every frame while playing.</summary>
        public void DrawMini(float s)
        {
            TextFocused = false;
            if (gm == null || !gm.InGame || !ShowMinimap || !miniValid) return;
            Vector3 p = gm.Player.transform.position;
            float size = 172f * s, pad = 14f * s;
            var r = new Rect(Screen.width - size - pad, pad, size, size);
            var frame = new Rect(r.x - 4f * s, r.y - 4f * s, r.width + 8f * s, r.height + 8f * s);
            Glass.Box(frame, Glass.A(Glass.Fill, 0.6f), 8f * s);
            Glass.Ring(frame, Glass.Edge, Mathf.Max(1f, 1.6f * s), 8f * s);

            // the shown window is MiniShown pixels, centred on the player (the texture is a little bigger)
            float offX = (p.x - miniCx) / MiniScale, offZ = (p.z - miniCz) / MiniScale;
            float half = MiniShown / 2f, mid = MiniPx / 2f;
            float u0 = Mathf.Clamp(mid + offX - half, 0f, MiniPx - MiniShown), v0 = Mathf.Clamp(mid + offZ - half, 0f, MiniPx - MiniShown);
            GUI.DrawTextureWithTexCoords(r, mini, new Rect(u0 / MiniPx, v0 / MiniPx, MiniShown / (float)MiniPx, MiniShown / (float)MiniPx));

            float pxPerBlock = size / (MiniShown * MiniScale);
            Vector2 centre = r.center;
            // block -> screen: the window's own centre is miniCx + (u0 + half - mid) * scale
            float cxBlock = miniCx + (u0 + half - mid) * MiniScale, czBlock = miniCz + (v0 + half - mid) * MiniScale;
            Func<float, float, Vector2> toScreen = (bx, bz) => new Vector2(centre.x + (bx - cxBlock) * pxPerBlock, centre.y - (bz - czBlock) * pxPerBlock);

            GUI.BeginGroup(r);
            var local = new Vector2(r.x, r.y);
            foreach (var w in waypoints)
            {
                Vector2 sp = toScreen(w.x + 0.5f, w.z + 0.5f);
                if (!r.Contains(sp)) continue;
                DrawMarker(sp - local, 5f * s, WaypointColors[w.color % WaypointColors.Length]);
            }
            if (hasHome)
            {
                Vector2 sp = toScreen(home.x, home.z);
                if (r.Contains(sp)) DrawHome(sp - local, 6f * s);
            }
            Vector2 me = toScreen(p.x, p.z) - local;
            float a = 8f * s;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(gm.Player.Yaw, me);
            GUI.DrawTexture(new Rect(me.x - a, me.y - a, a * 2f, a * 2f), arrow);
            GUI.matrix = old;
            GUI.EndGroup();

            var coords = new Rect(r.x + 8f * s, r.yMax + 8f * s, r.width - 16f * s, 20f * s);
            Glass.Box(coords, Glass.A(Glass.Fill, 0.66f), 9f * s);
            var small = new GUIStyle(UiKit.Dimmed) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13 * s) };
            small.normal.textColor = Glass.Text;
            GUI.Label(coords, $"{p.x:0}, {p.z:0}   M: map", small);
        }

        static void Px(float x, float y, float w, float h, Color c)
        {
            float x0 = Mathf.Round(x), y0 = Mathf.Round(y);
            UiKit.Fill(new Rect(x0, y0, Mathf.Max(1f, Mathf.Round(x + w) - x0), Mathf.Max(1f, Mathf.Round(y + h) - y0)), c);
        }

        static void DrawMarker(Vector2 c, float r, Color col)
        {
            r = Mathf.Max(3f, Mathf.Round(r));
            Vector2 p = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
            Px(p.x - r - 1f, p.y - r - 1f, r * 2f + 2f, r * 2f + 2f, Color.black);
            Px(p.x - r, p.y - r, r * 2f, r * 2f, col);
        }

        /// <summary>A plain white outline of a house (roof triangle on a box), pixel-snapped so it stays crisp at any zoom.</summary>
        static void DrawHome(Vector2 c, float r)
        {
            r = Mathf.Max(5f, Mathf.Round(r * 1.3f));
            Vector2 p = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
            float t = Mathf.Max(2f, Mathf.Round(r * 0.28f));
            HouseOutline(p, r, t + 2f, Color.black);
            HouseOutline(p, r, t, Color.white);
        }

        static void HouseOutline(Vector2 p, float r, float t, Color col)
        {
            float o = (t - Mathf.Max(2f, Mathf.Round(r * 0.28f))) / 2f; // extra grow for the dark edge
            float left = p.x - r * 0.75f - o, right = p.x + r * 0.75f + o, wallTop = p.y - o * 0 , bottom = p.y + r * 0.85f + o;
            Px(left, wallTop, t, bottom - wallTop, col);                 // left wall
            Px(right - t, wallTop, t, bottom - wallTop, col);            // right wall
            Px(left, bottom - t, right - left, t, col);                  // floor
            float apexY = p.y - r - o, eave = r * 1.1f + o;
            int rows = Mathf.CeilToInt(wallTop - apexY);
            for (int i = 0; i <= rows; i++)                              // roof: two stepped diagonals
            {
                float f = i / (float)Mathf.Max(1, rows), hw = f * eave, y = apexY + i;
                Px(p.x - hw - t * 0.5f, y, t, 1f, col);
                Px(p.x + hw - t * 0.5f, y, t, 1f, col);
            }
        }

        static Texture2D MakeArrow()
        {
            const int n = 48;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // arrow pointing up (y = 0 is the bottom row of the texture)
                    float fx = (x + 0.5f) / n * 2f - 1f, fy = (y + 0.5f) / n * 2f - 1f;
                    bool inside = fy > -0.7f && fy < 0.8f && Mathf.Abs(fx) < (0.8f - fy) * 0.38f;
                    bool edge = !inside && fy > -0.85f && fy < 0.95f && Mathf.Abs(fx) < (0.95f - fy) * 0.38f + 0.06f;
                    t.SetPixel(x, y, inside ? Color.white : edge ? new Color(0f, 0f, 0f, 0.85f) : Color.clear);
                }
            t.Apply(false, true);
            return t;
        }

        // ---------------------------------------------------------------- full map drawing

        Vector2 WorldToScreen(Rect map, float x, float z) => new Vector2(map.center.x + (x - viewCenter.x) * ppb, map.center.y - (z - viewCenter.y) * ppb);

        Vector2 ScreenToWorld(Rect map, Vector2 sp) => new Vector2(viewCenter.x + (sp.x - map.center.x) / ppb, viewCenter.y - (sp.y - map.center.y) / ppb);

        /// <summary>The full map screen (opened with M). Called by the HUD while UiScreen.Map is open.</summary>
        public void DrawFull(float s)
        {
            if (gm == null || !gm.InGame || state == null) return;
            Vector3 pp = gm.Player.transform.position;
            if (!viewInit) { viewCenter = new Vector2(pp.x, pp.z); ppb = Mathf.Max(0.8f, 0.8f * s); viewInit = true; }

            Event e = Event.current;
            if (e.type == EventType.MouseDown && !nameRect.Contains(e.mousePosition)) GUI.FocusControl(null);

            UiKit.Dimmer();
            float m = 22f * s;
            var panel = new Rect(m, m, Screen.width - 2f * m, Screen.height - 2f * m);
            UiKit.Panel(panel);

            float sideW = 320f * s;
            var side = new Rect(panel.x + 12f * s, panel.y + 12f * s, sideW, panel.height - 24f * s);
            var map = new Rect(side.xMax + 12f * s, panel.y + 12f * s, panel.xMax - side.xMax - 24f * s, panel.height - 24f * s);

            DrawMapArea(map, s, pp);
            DrawSidebar(side, s, pp);
        }

        void DrawMapArea(Rect map, float s, Vector3 pp)
        {
            Event e = Event.current;
            UiKit.Fill(map, new Color(0.01f, 0.05f, 0.10f, 0.85f));

            // input first, so the picture of this frame already matches
            if (map.Contains(e.mousePosition) || mouseDownOnMap)
            {
                if (e.type == EventType.ScrollWheel && map.Contains(e.mousePosition))
                {
                    Vector2 before = ScreenToWorld(map, e.mousePosition);
                    ppb = Mathf.Clamp(ppb * (e.delta.y < 0f ? 1.2f : 1f / 1.2f), 0.08f, 8f * Mathf.Max(1f, s));
                    Vector2 after = ScreenToWorld(map, e.mousePosition);
                    viewCenter += before - after;
                    e.Use();
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && map.Contains(e.mousePosition))
                {
                    mouseDownOnMap = true; dragging = false; dragMoved = 0f; dragStart = e.mousePosition;
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && mouseDownOnMap)
                {
                    dragMoved += e.delta.magnitude;
                    if (dragMoved > 5f) dragging = true;
                    if (dragging) { viewCenter.x -= e.delta.x / ppb; viewCenter.y += e.delta.y / ppb; }
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && mouseDownOnMap)
                {
                    if (!dragging) ClickMap(map, e.mousePosition, s);
                    mouseDownOnMap = false; dragging = false;
                    e.Use();
                }
            }
            if (e.type == EventType.MouseUp) mouseDownOnMap = false;
            viewCenter.x = Mathf.Clamp(viewCenter.x, 0f, WorldSettings.SizeBlocks);
            viewCenter.y = Mathf.Clamp(viewCenter.y, 0f, WorldSettings.SizeBlocks);

            if (e.type != EventType.Repaint) return;

            GUI.BeginGroup(map);
            var local = new Vector2(map.x, map.y);
            Vector2 a = WorldToScreen(map, 0f, WorldSettings.SizeBlocks) - local, b = WorldToScreen(map, WorldSettings.SizeBlocks, 0f) - local;
            GUI.DrawTexture(new Rect(a.x, a.y, b.x - a.x, b.y - a.y), full, ScaleMode.StretchToFill, true);

            // world edge
            DrawFrame(new Rect(a.x, a.y, b.x - a.x, b.y - a.y), new Color(0.9f, 0.3f, 0.3f, 0.7f), 2f);

            for (int i = 0; i < waypoints.Count; i++)
            {
                var w = waypoints[i];
                Vector2 sp = WorldToScreen(map, w.x + 0.5f, w.z + 0.5f) - local;
                DrawMarker(sp, (i == selectedWp ? 8f : 6f) * s, WaypointColors[w.color % WaypointColors.Length]);
                var st = new GUIStyle(UiKit.Dimmed) { fontSize = Mathf.RoundToInt(14 * s), fontStyle = i == selectedWp ? FontStyle.Bold : FontStyle.Normal };
                st.normal.textColor = Color.white;
                GUI.Label(new Rect(sp.x + 10f * s, sp.y - 10f * s, 220f * s, 20f * s), w.name, st);
            }
            if (hasHome)
            {
                Vector2 sp = WorldToScreen(map, home.x, home.z) - local;
                DrawHome(sp, 8f * s);
                GUI.Label(new Rect(sp.x + 16f * s, sp.y - 10f * s, 120f * s, 20f * s), "Home", UiKit.Left);
            }
            if (hasPoint)
            {
                Vector2 sp = WorldToScreen(map, point.x + 0.5f, point.y + 0.5f) - local;
                float c = 10f * s;
                UiKit.Fill(new Rect(sp.x - c, sp.y - 1f, c * 2f, 2f), Color.white);
                UiKit.Fill(new Rect(sp.x - 1f, sp.y - c, 2f, c * 2f), Color.white);
            }
            // you
            Vector2 me = WorldToScreen(map, pp.x, pp.z) - local;
            float ar = 10f * s;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(gm.Player.Yaw, me);
            GUI.DrawTexture(new Rect(me.x - ar, me.y - ar, ar * 2f, ar * 2f), arrow);
            GUI.matrix = old;

            // pointer coordinates
            if (map.Contains(e.mousePosition))
            {
                Vector2 w = ScreenToWorld(map, e.mousePosition);
                GUI.Label(new Rect(8f * s, map.height - 28f * s, 400f * s, 24f * s), $"X {w.x:0}   Z {w.y:0}", UiKit.Left);
            }
            GUI.EndGroup();
        }

        static void DrawFrame(Rect r, Color c, float t)
        {
            UiKit.Fill(new Rect(r.x, r.y, r.width, t), c);
            UiKit.Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            UiKit.Fill(new Rect(r.x, r.y, t, r.height), c);
            UiKit.Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void ClickMap(Rect map, Vector2 mouse, float s)
        {
            // a waypoint under the pointer is selected; otherwise the spot is marked
            for (int i = waypoints.Count - 1; i >= 0; i--)
            {
                Vector2 sp = WorldToScreen(map, waypoints[i].x + 0.5f, waypoints[i].z + 0.5f);
                if ((sp - mouse).sqrMagnitude <= (11f * s) * (11f * s)) { selectedWp = i; hasPoint = false; return; }
            }
            Vector2 w = ScreenToWorld(map, mouse);
            int x = Mathf.FloorToInt(w.x), z = Mathf.FloorToInt(w.y);
            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return;
            point = new Vector2Int(x, z);
            hasPoint = true;
            selectedWp = -1;
        }

        void DrawSidebar(Rect side, float s, Vector3 pp)
        {
            float x = side.x, w = side.width, y = side.y, bh = 40f * s, gap = 8f * s;
            GUI.Label(new Rect(x, y, w, 40f * s), "Map", UiKit.Heading);
            y += 44f * s;
            GUI.Label(new Rect(x, y, w, 24f * s), $"You are at  {pp.x:0}, {pp.y:0}, {pp.z:0}", UiKit.Left);
            y += 30f * s;

            if (UiKit.Button(new Rect(x, y, w, bh), ShowMinimap ? "Minimap: ON" : "Minimap: OFF"))
            {
                ShowMinimap = !ShowMinimap;
                PlayerPrefs.SetInt("Autonomia.Minimap", ShowMinimap ? 1 : 0);
            }
            y += bh + gap * 1.5f;

            // home: only one, setting it again moves it
            GUI.Label(new Rect(x, y, w, 24f * s), hasHome ? $"Home  {home.x:0}, {home.z:0}   ({Distance(pp, home.x, home.z):0} m)" : "Home  not set", UiKit.Left);
            y += 28f * s;
            float half = (w - gap) / 2f;
            if (UiKit.Button(new Rect(x, y, half, bh), hasHome ? "Move home here" : "Set home here")) SetHome();
            if (UiKit.Button(new Rect(x + half + gap, y, half, bh), "Go home", hasHome && !gm.Dead)) GoHome();
            y += bh + gap * 1.5f;

            // waypoints
            GUI.Label(new Rect(x, y, w, 24f * s), $"Waypoints  ({waypoints.Count}/{MaxWaypoints})", UiKit.Left);
            y += 28f * s;
            nameRect = new Rect(x, y, w, 34f * s);
            GUI.SetNextControlName("wpname");
            newName = GUI.TextField(nameRect, newName, 24);
            TextFocused = GUI.GetNameOfFocusedControl() == "wpname";
            if (TextFocused && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
            {
                AddWaypoint(Mathf.FloorToInt(pp.x), Mathf.FloorToInt(pp.y), Mathf.FloorToInt(pp.z));
                Event.current.Use();
            }
            y += 34f * s + gap;
            if (UiKit.Button(new Rect(x, y, half, bh), "Add here"))
                AddWaypoint(Mathf.FloorToInt(pp.x), Mathf.FloorToInt(pp.y), Mathf.FloorToInt(pp.z));
            if (UiKit.Button(new Rect(x + half + gap, y, half, bh), "Add at mark", hasPoint))
            {
                int gy = gen.Height(point.x, point.y) + 1;
                AddWaypoint(point.x, gy, point.y);
                hasPoint = false;
            }
            y += bh + gap;

            bool sel = selectedWp >= 0 && selectedWp < waypoints.Count;
            if (UiKit.Button(new Rect(x, y, half, bh), "Center on it", sel))
            {
                var wp = waypoints[selectedWp];
                viewCenter = new Vector2(wp.x, wp.z);
            }
            if (UiKit.Button(new Rect(x + half + gap, y, half, bh), "Delete it", sel)) RemoveWaypoint(selectedWp);
            y += bh + gap;

            // list
            float listBottom = side.yMax - (gm.Player.DevMode ? bh + gap : 0f);
            var listRect = new Rect(x, y, w, Mathf.Max(60f * s, listBottom - y));
            UiKit.Fill(listRect, new Color(0f, 0f, 0f, 0.25f));
            float rowH = 28f * s;
            var content = new Rect(0, 0, w - 18f * s, Mathf.Max(listRect.height, waypoints.Count * rowH));
            listScroll = GUI.BeginScrollView(listRect, listScroll, content);
            for (int i = 0; i < waypoints.Count; i++)
            {
                var wp = waypoints[i];
                var row = new Rect(0, i * rowH, content.width, rowH - 2f * s);
                if (i == selectedWp) UiKit.Fill(row, new Color(0.24f, 0.46f, 0.30f, 0.8f));
                UiKit.Fill(new Rect(row.x + 6f * s, row.y + 7f * s, 12f * s, 12f * s), WaypointColors[wp.color % WaypointColors.Length]);
                var st = new GUIStyle(UiKit.Dimmed) { fontSize = Mathf.RoundToInt(15 * s) };
                st.normal.textColor = Color.white;
                GUI.Label(new Rect(row.x + 24f * s, row.y, row.width - 90f * s, row.height), wp.name, st);
                GUI.Label(new Rect(row.xMax - 90f * s, row.y, 86f * s, row.height), $"{Distance(pp, wp.x, wp.z):0} m",
                    new GUIStyle(UiKit.Dimmed) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(14 * s) });
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) { selectedWp = i; hasPoint = false; viewCenter = new Vector2(wp.x, wp.z); }
            }
            GUI.EndScrollView();

            if (gm.Player.DevMode)
            {
                if (UiKit.Button(new Rect(x, side.yMax - bh, w, bh), "Dev: reveal the whole map"))
                {
                    for (int i = 0; i < state.Length; i++) if (state[i] == 0) state[i] = 1;
                    scanIndex = 0;
                    gm.ShowToast("Revealing the map (takes about 20 seconds)");
                }
            }
        }

        static float Distance(Vector3 p, float x, float z)
        {
            float dx = p.x - x, dz = p.z - z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
