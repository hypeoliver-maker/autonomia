using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What the deep dark update draws over the game: the power armor's battery (bottom right, over the pack's), the night vision (key V), the blue
    /// flicker of the energy shield, the air on the moon, and the Stalker's face when it jumps at you.
    /// </summary>
    public sealed class DeepHud : MonoBehaviour
    {
        static float scaredAt = -10f;
        /// <summary>The jump scare: the screen goes black for a blink and two pale eyes are right in front of you.</summary>
        public static void Scare() => scaredAt = Time.time;
        internal static bool Scaring => Time.time - scaredAt < .6f;

        /// <summary>How well this player's night vision works now: 0 = off, no upgrade or no power.</summary>
        public static float NightSight { get; private set; }

        Texture2D edge, face;
        GUIStyle small, big;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Local == null) { NightSight = 0f; return; }
            int level = PowerSuit.Worn(gm.Local.Equip, Upgrade.NightSight);
            if (!gm.Paused && !gm.InventoryOpen && Input.GetKeyDown(Keys.Of(KeyCode.V)))
            {
                if (level > 0) { gm.Local.NightSight = !gm.Local.NightSight; Sfx.Click(); }
                else if (PowerSuit.IsArmor(gm.Local.Equip[(int)EquipSlot.Head].id))
                    gm.ShowToast(PowerSuit.Level(gm.Local.Equip[(int)EquipSlot.Head], Upgrade.NightSight) > 0 ? "The suit is out of power" : "This helmet has no night vision yet");
            }
            float want = gm.Local.NightSight ? PowerSuit.NightLevels[Mathf.Clamp(level, 0, PowerSuit.NightLevels.Length - 1)] : 0f;
            NightSight = Mathf.MoveTowards(NightSight, want, Time.deltaTime * 1.6f);
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null || gm.Local == null || Event.current.type != EventType.Repaint) return;
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
                big = new GUIStyle(small) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
                small.normal.textColor = big.normal.textColor = Color.white;
            }
            if (!gm.Paused) { Suit(gm); Air(gm); }
            float hit = Time.time - gm.Player.Health.LastShield;
            if (hit < .4f)
            {
                edge ??= Edge();
                GUI.color = new Color(.30f, .72f, 1f, .75f * (1f - hit / .4f));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), edge);
                GUI.color = Color.white;
            }
            float t = Time.time - scaredAt;
            if (t < .6f) Face(t);
        }

        void Suit(GameManager gm)
        {
            var eq = gm.Local.Equip;
            float most = PowerSuit.Capacity(eq);
            if (most <= 0f) return;
            float wh = PowerSuit.Charge(eq), left = Mathf.Clamp01(wh / most);
            bool pack = Packs.Describe(eq[(int)EquipSlot.Pack], out _) != null;
            var r = new Rect(Screen.width - 232f, Screen.height - (pack ? 118f : 70f), 216f, 40f);
            Glass.Box(r, Glass.A(Glass.Fill, .6f), 10f);
            Glass.Ring(r, Glass.A(Glass.Violet, .55f), 1.3f, 10f);
            Glass.Box(new Rect(r.x + 8f, r.yMax - 12f, r.width - 16f, 6f), new Color(0f, .05f, .1f, .7f), 3f);
            Glass.Box(new Rect(r.x + 8f, r.yMax - 12f, (r.width - 16f) * left, 6f), left > .2f ? Glass.Violet : Glass.Red, 3f);
            GUI.color = Color.white;
            string what = wh < .01f ? "Power armor: empty" : "Power armor " + Mathf.CeilToInt(wh) + " / " + Mathf.RoundToInt(most) + " Wh";
            GUI.Label(new Rect(r.x + 8f, r.y + 2f, r.width - 12f, 22f), what, small);
            if (NightSight > 0f && gm.Local.NightSight)
            {
                bool blind = DeepPlace.Below(gm.World, gm.Player.CameraPivot.position) > 0f;
                small.normal.textColor = blind ? Glass.Red : Glass.Green;
                GUI.Label(new Rect(r.x + 8f, r.y - 20f, 200f, 20f), blind ? "Night vision: nothing" : "Night vision", small);
                small.normal.textColor = Color.white;
            }
        }

        void Air(GameManager gm)
        {
            float air = gm.Local.Air;
            if (!Moon.Contains(gm.Player.transform.position) || air > .995f) return;
            var r = new Rect(Screen.width / 2f - 130f, Screen.height * .16f, 260f, 44f);
            bool low = air < .35f && Mathf.Repeat(Time.time, .7f) < .35f;
            Glass.Box(r, Glass.A(Glass.Fill, .7f), 11f);
            Glass.Ring(r, low ? Glass.Red : Glass.A(Glass.Cyan, .6f), 1.6f, 11f);
            Glass.Box(new Rect(r.x + 10f, r.yMax - 14f, r.width - 20f, 7f), new Color(0f, .05f, .1f, .7f), 3f);
            Glass.Box(new Rect(r.x + 10f, r.yMax - 14f, (r.width - 20f) * air, 7f), air < .35f ? Glass.Red : Glass.Cyan, 3f);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x, r.y + 3f, r.width, 24f), air <= 0f ? "No air!" : MoonDanger.Fresh(gm) ? "Air" : "Air is running out", big);
        }

        void Face(float t)
        {
            face ??= MakeFace();
            float s = Mathf.Lerp(.55f, 1.25f, Mathf.Clamp01(t / .13f)) * Screen.height, a = 1f - Mathf.Clamp01((t - .34f) / .26f);
            float jolt = (1f - t / .6f) * Screen.height * .02f;
            GUI.color = new Color(0f, 0f, 0f, .82f * a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect((Screen.width - s * .8f) / 2f + Random.Range(-jolt, jolt), (Screen.height - s) / 2f + Random.Range(-jolt, jolt), s * .8f, s), face);
            GUI.color = Color.white;
        }

        static Texture2D Edge()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - .6f) * 1.7f)));
            }
            tex.Apply();
            return tex;
        }

        // A long narrow head in blocks, black on black, with two pale eyes and a mouth that is much too wide.
        static Texture2D MakeFace()
        {
            const int W = 32, H = 40;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(5);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float dx = Mathf.Abs(x - 15.5f), top = H - 1 - y;
                float half = top < 5 ? 6f + top * .9f : top < 24 ? 11f : 11f - (top - 24) * .42f;
                float v = .035f + .035f * (float)rng.NextDouble();
                var c = dx <= half ? new Color(v, v, v * 1.25f, 1f) : new Color(0f, 0f, 0f, 0f);
                if (dx >= 3f && dx <= 8f && top >= 12 && top <= 16) c = new Color(.01f, .01f, .015f, 1f);
                if (dx >= 4f && dx <= 6.6f && top >= 13 && top <= 15) c = new Color(.93f, .97f, .86f, 1f);
                if (dx <= 9f && top >= 24 && top <= 31 - dx * .35f) c = new Color(.10f, .01f, .02f, 1f);
                if (dx <= 9f && (top == 24 || top == Mathf.Floor(30 - dx * .35f)) && x % 3 != 0) c = new Color(.72f, .70f, .60f, 1f);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }
    }
}
