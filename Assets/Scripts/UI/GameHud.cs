using UnityEngine;

namespace Autonomia
{
    /// <summary>Hearts, crosshair, debug text, pause menu (with dev mode and seed) and death screen. Uses IMGUI so no UI assets are needed.</summary>
    public sealed class GameHud : MonoBehaviour
    {
        GameManager gm;
        Texture2D heartFull, heartHalf, heartEmpty;
        GUIStyle label, big;
        string seedText = "";
        float fps;

        // 9 x 8 heart shape, top row first.
        static readonly string[] HeartRows =
        {
            ".##...##.",
            "####.####",
            "#########",
            "#########",
            ".#######.",
            "..#####..",
            "...###...",
            "....#....",
        };

        void Awake()
        {
            gm = GetComponent<GameManager>();
            heartFull = MakeHeart(9, new Color(0.85f, 0.1f, 0.12f), new Color(0.85f, 0.1f, 0.12f));
            heartHalf = MakeHeart(4, new Color(0.85f, 0.1f, 0.12f), new Color(0.2f, 0.2f, 0.22f));
            heartEmpty = MakeHeart(0, new Color(0.85f, 0.1f, 0.12f), new Color(0.2f, 0.2f, 0.22f));
        }

        static Texture2D MakeHeart(int filledColumns, Color fill, Color empty)
        {
            var tex = new Texture2D(9, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int row = 0; row < 8; row++)
            {
                for (int x = 0; x < 9; x++)
                {
                    bool on = HeartRows[row][x] == '#';
                    Color c = !on ? Color.clear : (x < filledColumns ? fill : empty);
                    tex.SetPixel(x, 7 - row, c);
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        void Update()
        {
            float instant = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            fps = Mathf.Lerp(fps, instant, 0.05f);
        }

        void EnsureStyles(float s)
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { richText = true };
                label.normal.textColor = Color.white;
                big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                big.normal.textColor = Color.white;
            }
            label.fontSize = Mathf.RoundToInt(14 * s);
            big.fontSize = Mathf.RoundToInt(36 * s);
        }

        void OnGUI()
        {
            if (gm == null || gm.Player == null) return;
            float s = Mathf.Max(1f, Screen.height / 900f);
            EnsureStyles(s);

            DrawHearts(s);

            if (!gm.Paused && !gm.Dead)
            {
                float cx = Screen.width / 2f, cy = Screen.height / 2f, len = 8f * s, th = 2f * s;
                GUI.color = new Color(1, 1, 1, 0.8f);
                GUI.DrawTexture(new Rect(cx - len, cy - th / 2f, len * 2f, th), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - th / 2f, cy - len, th, len * 2f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            DrawInfo(s);

            if (gm.Dead) DrawDeath(s);
            else if (gm.Paused) DrawPause(s);
        }

        void DrawHearts(float s)
        {
            int hp = gm.Player.Health.Current;
            float size = 30f * s, gap = 3f * s;
            float total = 10 * size + 9 * gap;
            float x0 = (Screen.width - total) / 2f, y = Screen.height - size - 24f * s;
            for (int i = 0; i < 10; i++)
            {
                int left = hp - i * 2;
                Texture2D tex = left >= 2 ? heartFull : left == 1 ? heartHalf : heartEmpty;
                GUI.DrawTexture(new Rect(x0 + i * (size + gap), y, size, size * 8f / 9f), tex);
            }
        }

        void DrawInfo(float s)
        {
            Vector3 p = gm.Player.transform.position;
            string mode = gm.Player.DevMode ? "<color=#ffd24a>DEV MODE: creative / fly (Space up, Ctrl down, Shift fast)</color>" : "Survival";
            string text =
                $"Autonomia\n{mode}\nSeed {gm.World.Seed}   World {WorldSettings.SizeBlocks}x{WorldSettings.SizeBlocks}\n" +
                $"XYZ {p.x:0.0} / {p.y:0.0} / {p.z:0.0}   {fps:0} fps   chunks {gm.World.LoadedMeshCount}\n" +
                "F1 dev mode   Esc menu";
            GUI.Label(new Rect(10f * s, 8f * s, 900f * s, 140f * s), text, label);
        }

        void DrawPause(float s)
        {
            float w = 420f * s, h = 330f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.Box(r, "");
            float x = r.x + 20f * s, y = r.y + 16f * s, bw = w - 40f * s, bh = 44f * s;
            GUI.Label(new Rect(x, y, bw, bh), "<b>Paused</b>", big);
            y += bh + 8f * s;

            if (GUI.Button(new Rect(x, y, bw, bh), "Resume")) gm.SetPaused(false);
            y += bh + 8f * s;

            bool dev = gm.Player.DevMode;
            if (GUI.Button(new Rect(x, y, bw, bh), dev ? "Dev mode: ON (click to turn off)" : "Dev mode: OFF (click to turn on)"))
                gm.SetDevMode(!dev);
            y += bh + 14f * s;

            GUI.Label(new Rect(x, y, bw, 24f * s), "Seed for a new world (empty = random):", label);
            y += 24f * s;
            seedText = GUI.TextField(new Rect(x, y, bw * 0.55f, 34f * s), seedText, 20);
            if (GUI.Button(new Rect(x + bw * 0.58f, y, bw * 0.42f, 34f * s), "New world"))
            {
                gm.StartWorld(ParseSeed(seedText));
                gm.SetPaused(false);
            }
        }

        void DrawDeath(float s)
        {
            GUI.color = new Color(0.4f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 70f * s), "You died", big);
            float bw = 260f * s, bh = 48f * s;
            if (GUI.Button(new Rect((Screen.width - bw) / 2f, Screen.height * 0.3f + 90f * s, bw, bh), "Respawn"))
                gm.Respawn();
        }

        static int ParseSeed(string text)
        {
            text = text.Trim();
            if (text.Length == 0) return new System.Random().Next(1, int.MaxValue);
            if (int.TryParse(text, out int n)) return n;
            // stable hash so the same word always gives the same world
            unchecked
            {
                int h = 17;
                foreach (char ch in text) h = h * 31 + ch;
                return h;
            }
        }
    }
}
