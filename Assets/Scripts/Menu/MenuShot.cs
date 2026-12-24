using System.Collections;
using System.Reflection;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pictures of the title menu, every page behind it, the character and class screens, the settings and each scene, for a visual check:
    /// "-menushot FOLDER", and "-menupart ui" or "scenes" for one half. Its own test world is deleted again.
    /// </summary>
    public sealed class MenuShot : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static bool Requested => Arg("-menushot") != null;

        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        string dir;
        TitleScreen title;

        void Awake() => Application.runInBackground = true;

        void Page(string page) { var f = typeof(TitleScreen).GetField("page", Any); f.SetValue(title, System.Enum.Parse(f.FieldType, page)); }
        CharacterScreen Character => (CharacterScreen)typeof(TitleScreen).GetField("character", Any).GetValue(title);

        /// <summary>With -batchmode (and without -nographics) no window opens: the camera's picture is saved straight to a file. The menus are not on it.</summary>
        void Quiet(string name)
        {
            MenuScenes.PlaceNow();
            Shader.SetGlobalFloat("_NightDim", FindAnyObjectByType<DayNightCycle>().Night * MenuScenes.Dim);   // the weather sets this only later in the frame
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var was = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            RenderTexture.active = rt;
            var pic = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            pic.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); pic.Apply();
            RenderTexture.active = active;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), pic.EncodeToPNG());
            Destroy(pic); rt.Release(); Destroy(rt);
        }

        IEnumerator Shot(string name, float wait = 0.6f)
        {
            yield return new WaitForSecondsRealtime(wait);
            if (Application.isBatchMode) { Quiet(name); yield return null; yield break; }   // the end of a frame never comes without a window
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
            yield return new WaitForSecondsRealtime(0.25f);
        }

        /// <summary>For picking the places: tries many spots over the map for one scene, prints the best and takes a picture of each.</summary>
        IEnumerator Find(int index)
        {
            var gm = GameManager.Instance;
            var kind = MenuScene.All()[index];
            kind.Lens = Camera.main;
            var best = new System.Collections.Generic.List<(float score, Vector3 spot)>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var rng = new System.Random(int.Parse(Arg("-menurandom") ?? "1"));
            int asked = 0, tried = 0; float nearly = -99f;
            float limit = float.Parse(Arg("-menuseconds") ?? "12") * 1000f;
            // "-menuspots x,yaw,z;x,yaw,z": only these, no search.
            string only = Arg("-menuspots");
            if (only != null)
                foreach (var one in only.Split(';'))
                {
                    var n = System.Array.ConvertAll(one.Split(','), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    best.Add((-best.Count, new Vector3(n[0], n[1], n[2])));
                }
            while (only == null && watch.ElapsedMilliseconds < limit)
            {
                if (++asked % 400 == 0) yield return null;
                var spot = new Vector3(rng.Next(400, 8300) + 0.5f, rng.Next(360), rng.Next(400, 8300) + 0.5f);
                if (!kind.Quick(gm.World, spot)) continue;
                tried++;
                if (kind.Try(gm.World, spot)) best.Add((kind.Score, spot)); else nearly = Mathf.Max(nearly, kind.Score);
                if (tried % 4 == 0) yield return null;
            }
            best.Sort((a, b) => b.score.CompareTo(a.score));
            Debug.Log($"[menushot] {kind.GetType().Name}: {asked} spots, {tried} tried, {best.Count} fit (best of the others {nearly:0.0})");
            for (int i = 0; i < Mathf.Min(best.Count, 4); i++)
            {
                var scene = MenuScene.All()[index];
                scene.Hint = best[i].spot;
                yield return MenuScenes.Show(scene);
                Debug.Log($"[menushot] {i}: ({best[i].spot.x}f, {best[i].spot.y}f, {best[i].spot.z}f) score {best[i].score} broken={scene.Broken}");
                while (scene.T < scene.Length * (index == 0 ? 0.40f : 0.15f)) yield return null;
                yield return Shot("find-" + index + "-" + i, 0f);
            }
        }

        IEnumerator Start()
        {
            dir = Arg("-menushot");
            string part = Arg("-menupart") ?? "all";
            if (Application.isBatchMode) Camera.main.aspect = 16f / 9f;
            System.IO.Directory.CreateDirectory(dir);
            yield return null;
            var gm = GameManager.Instance;
            title = (TitleScreen)typeof(GameHud).GetField("title", Any).GetValue(FindFirstObjectByType<GameHud>());
            if (part == "find") { yield return Find(int.Parse(Arg("-menuscene") ?? "0")); Application.Quit(); yield break; }
            if (part != "ui")
                foreach (var scene in MenuScene.All())
                {
                    if (Arg("-menuscene") != null && !scene.GetType().Name.StartsWith(Arg("-menuscene"))) continue;   // only this one
                    yield return MenuScenes.Show(scene);
                    Debug.Log($"[menushot] {scene.GetType().Name} broken={scene.Broken} eye={scene.Eye} score={scene.Score}");
                    if (scene.Broken) continue;
                    foreach (float at in new[] { 0.06f, 0.30f, 0.55f, 0.90f })
                    {
                        while (scene.T < scene.Length * at) yield return null;
                        yield return Shot("scene-" + scene.GetType().Name + "-" + Mathf.RoundToInt(at * 100), 0f);
                    }
                }
            if (part == "scenes") { Application.Quit(); yield break; }
            // The first page over every scene: the words must be readable on all of them.
            foreach (var scene in MenuScene.All())
            {
                yield return MenuScenes.Show(scene);
                while (!scene.Broken && scene.T < 3f) yield return null;
                yield return Shot("01-main-" + scene.GetType().Name, 0f);
            }
            MenuScenes.Hold = false;
            Page("Worlds"); yield return Shot("02-load");
            Page("Create"); yield return Shot("03-new-world");
            Page("Join"); yield return Shot("04-join");
            Page("Character");
            var c = Character;
            c.Open(); c.Trail = new[] { "World", "Character", "Class" }; c.TrailFrom = 1;
            c.Look = Appearance.Default;
            yield return Shot("05-character");
            c.Look = new Appearance { Female = true, Skin = 5, Eyes = 3, HairColour = 6, Hair = HairStyle.Braids, Face = Expression.Smile };
            FigureStage.Zoom = 1f;
            yield return Shot("06-character-face", 1.6f);
            c.Look = new Appearance { Skin = 1, Eyes = 5, HairColour = 6, Hair = HairStyle.Messy, Face = Expression.Determined, Beard = FacialHair.FullBeard };
            FigureStage.Zoom = 0f;
            c.At = CharacterScreen.Step.Class;
            foreach (var k in Classes.All) { c.Class = k; FigureStage.Swing(); yield return Shot("07-class-" + k, 1.2f); }
            Page("Options");
            OptionsMenu.Reset();
            for (int i = 0; i < 6; i++)
            {
                OptionsMenu.Tab = (OptionsMenu.Page)i; OptionsMenu.Scroll = Vector2.zero;
                yield return Shot("08-settings-" + OptionsMenu.Tab);
                if (i == 2 || i == 5) continue;
                OptionsMenu.Scroll = new Vector2(0f, 9999f);
                yield return Shot("08-settings-" + OptionsMenu.Tab + "-end");
            }
            Page("Main");

            var info = SaveSystem.Create("menushot-temp", 777, Difficulty.Hard);
            info.Data.look = c.Look.Pack(); info.Data.playerClass = (int)PlayerClass.Brawler;
            gm.OpenWorld(info);
            yield return Shot("09-in-the-world", 6f);
            gm.SetInventoryOpen(true); yield return Shot("10-inventory", 1f); gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.4f);
            gm.SetPaused(true); yield return Shot("11-pause"); gm.SetPaused(false);
            gm.Player.Health.Blocked(); yield return Shot("12-blocked", 0.1f);
            gm.ExitToTitle();
            yield return new WaitForSecondsRealtime(1f);
            SaveSystem.Delete(info);
            Debug.Log("[menushot] done");
            Application.Quit();
        }
    }
}
