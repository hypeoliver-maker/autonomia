using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Looks, classes, difficulty, settings and keys: the rules behind the menu, without a game running.
    /// Run with the editor closed: -batchmode -executeMethod Autonomia.EditorTools.MenuTests.Run (not with -nographics: it looks at a drawn picture too)
    /// The same things in a running game: -classtest, and with two players -mptest lookhost and lookclient.
    /// </summary>
    public static class MenuTests
    {
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            bool ok = false;
            try
            {
                passed = failed = 0;
                report.Clear();
                Looks(); ClassScreen(); ClassRules(); DoubleCrafts(); Saves(); Settings(); KeyChoice(); FireLight();
                ok = failed == 0;
                Debug.Log("[MenuTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[MenuTests] PASSED" : "[MenuTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[MenuTests] crashed: " + ex); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, object measured)
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static void Looks()
        {
            int wrong = 0, seen = 0;
            void Same(Appearance a) { seen++; if (a.Pack() == 0 || !Appearance.TryUnpack(a.Pack(), out var b) || !b.Equals(a)) wrong++; }
            for (int f = 0; f < 2; f++)
            {
                for (int i = 0; i < Appearance.SkinTones.Length; i++) for (int j = 0; j < Appearance.EyeColours.Length; j++) for (int k = 0; k < Appearance.HairColours.Length; k++)
                    Same(new Appearance { Female = f == 1, Skin = (byte)i, Eyes = (byte)j, HairColour = (byte)k });
                foreach (HairStyle h in Enum.GetValues(typeof(HairStyle))) foreach (Expression x in Enum.GetValues(typeof(Expression))) foreach (FacialHair b in Enum.GetValues(typeof(FacialHair)))
                    Same(new Appearance { Female = f == 1, Hair = h, Face = x, Beard = b, Skin = 7, Eyes = 7, HairColour = 9 });
            }
            Check(wrong == 0, "every look comes back from its number", seen + " looks, " + wrong + " wrong");
            Check(Appearance.HairNames.Length == Enum.GetValues(typeof(HairStyle)).Length && Appearance.FaceNames.Length == Enum.GetValues(typeof(Expression)).Length && Appearance.BeardNames.Length == Enum.GetValues(typeof(FacialHair)).Length
                && Appearance.SkinNames.Length == Appearance.SkinTones.Length && Appearance.EyeNames.Length == Appearance.EyeColours.Length && Appearance.HairColourNames.Length == Appearance.HairColours.Length, "every choice has a name", "6 lists");
            var rng = new System.Random(3);
            int bad = 0;
            for (int i = 0; i < 5000; i++)
            {
                int n = rng.Next(int.MinValue, int.MaxValue);
                if (Appearance.TryUnpack(n, out var a) && ((int)a.Hair >= Appearance.HairNames.Length || (int)a.Face >= Appearance.FaceNames.Length || (int)a.Beard >= Appearance.BeardNames.Length || !Appearance.TryUnpack(a.Pack(), out var b) || !b.Equals(a))) bad++;
            }
            Check(bad == 0, "nonsense numbers become a look this game has", bad + " of 5000 wrong");
            Check(Appearance.Of(0, "abc").Equals(Appearance.FromId("abc")) && Appearance.FromId("abc").Equals(Appearance.FromId("abc")), "never picked: the look follows from the id", "same twice");
            Check(Enumerable.Range(0, 60).Select(i => Appearance.FromId("player" + i).Pack()).Distinct().Count() > 50, "and different ids look different", Enumerable.Range(0, 60).Select(i => Appearance.FromId("player" + i).Pack()).Distinct().Count() + " of 60");
        }

        static void ClassScreen()
        {
            Check(Classes.Info(PlayerClass.Survivor).Traits.Length == 0 && Classes.Info(PlayerClass.Survivor).HeadStart == null, "a Survivor has nothing at all", "0 traits");
            var specials = new HashSet<string>();
            foreach (var c in Classes.All)
            {
                var i = Classes.Info(c);
                Check(i.Id == c && i.Name.Length > 0 && i.About.Length > 0, c + " has a name and a text", i.About.Length + " letters");
                if (c == PlayerClass.Survivor) continue;
                int special = i.Traits.Count(t => t.Type == Trait.Kind.Special), good = i.Traits.Count(t => t.Type == Trait.Kind.Good), bad = i.Traits.Count(t => t.Type == Trait.Kind.Bad);
                Check(special == 1 && good >= 1 && bad >= 1, c + " has one special trait, something good and something bad", special + " / " + good + " / " + bad);
                Check(specials.Add(i.Traits.First(t => t.Type == Trait.Kind.Special).Name), c + "'s special trait is its own", i.Traits.First(t => t.Type == Trait.Kind.Special).Name);
                var skills = new SkillSet();
                Classes.GiveHeadStart(c, skills);
                int raised = Enumerable.Range(0, SkillSet.Count).Count(s => skills.Level((Skill)s) > new SkillSet().Level((Skill)s));
                Check(i.HeadStart != null && skills.Level(i.HeadStart.Value) == ClassSettings.HeadStart && raised == 1, c + " starts at level " + ClassSettings.HeadStart + " in one skill", i.HeadStart + " " + skills.Level(i.HeadStart.Value) + ", " + raised + " raised");
                Check(i.Traits.Any(t => t.Text.Contains("level " + ClassSettings.HeadStart)), "and its screen says so", "text");
                skills.SetLevel(i.HeadStart.Value, 40);
                Classes.GiveHeadStart(c, skills);
                Check(skills.Level(i.HeadStart.Value) == 40, "a better skill is never lowered", skills.Level(i.HeadStart.Value));
            }
            Check(Classes.From(-1) == PlayerClass.Survivor && Classes.From(99) == PlayerClass.Survivor && Classes.From(3) == PlayerClass.Brawler, "an unknown class number is a Survivor", "-1, 99, 3");
        }

        static float Share(int n, Func<bool> roll) { int hits = 0; for (int i = 0; i < n; i++) if (roll()) hits++; return hits / (float)n; }

        static void ClassRules()
        {
            UnityEngine.Random.InitState(5);
            var s = PlayerClass.Survivor;
            Check(Classes.Health(s) == 0 && Classes.Damage(s) == 1f && Classes.SeenFrom(s) == 1f && Classes.BlockChance(s, 1, 20) == 0f, "a Survivor is as the game was", "health 0, damage 1, seen 1, block 0");
            Check(Classes.Health(PlayerClass.Miner) == 0 && Classes.Damage(PlayerClass.Miner) == 1f, "a Miner is neutral in a fight", "health 0, damage 1");
            Check(Classes.Health(PlayerClass.Engineer) < 0 && Classes.Damage(PlayerClass.Engineer) < 1f && Classes.SeenFrom(PlayerClass.Engineer) < 1f, "an Engineer is weak and a little harder to see", Classes.Health(PlayerClass.Engineer) + ", " + Classes.Damage(PlayerClass.Engineer) + ", " + Classes.SeenFrom(PlayerClass.Engineer));
            Check(Classes.Health(PlayerClass.Brawler) > 0 && Classes.Damage(PlayerClass.Brawler) > 1f, "a Brawler has more health and hits harder", Classes.Health(PlayerClass.Brawler) + ", " + Classes.Damage(PlayerClass.Brawler));
            int cap = PlayerHealth.Max + Classes.Health(PlayerClass.Brawler);
            float full = Share(20000, () => Classes.Blocks(PlayerClass.Brawler, cap, cap)), low = Share(20000, () => Classes.Blocks(PlayerClass.Brawler, cap / 2 - 1, cap));
            Check(Mathf.Abs(full - ClassSettings.Block) < 0.012f && Mathf.Abs(low - ClassSettings.BlockWhenLow) < 0.015f, "it blocks as often as the screen says", $"{full:P1} healthy, {low:P1} hurt");
            Check(Mathf.Approximately(ClassSettings.BlockWhenLow, 2f * ClassSettings.Block), "twice as often below half health", ClassSettings.Block + " and " + ClassSettings.BlockWhenLow);
            Check(Classes.BlockChance(PlayerClass.Brawler, cap / 2, cap) == ClassSettings.Block, "at exactly half it is not doubled yet", cap / 2 + " of " + cap);
            foreach (var c in Classes.All) if (c != PlayerClass.Brawler) Check(Classes.BlockChance(c, 1, 20) == 0f, c + " never blocks", 0);
        }

        static void DoubleCrafts()
        {
            UnityEngine.Random.InitState(11);
            var stick = Recipes.All.First(r => r.Output == (ushort)ItemId.Stick);
            int n = 20000;
            float lucky = Classes.LuckyCrafts(PlayerClass.Engineer, stick, n) / (float)n;
            Check(Mathf.Abs(lucky - ClassSettings.DoubleCraft) < 0.01f, "an Engineer's crafts double as often as the screen says", $"{lucky:P1}");
            foreach (var c in Classes.All) if (c != PlayerClass.Engineer) Check(Classes.LuckyCrafts(c, stick, 5000) == 0, c + " never crafts double", 0);

            // Through the same door as a click in the game: only the host's roll gives anything, the friend's guess never does.
            int Made(PlayerClass c, bool predict)
            {
                int planks = Recipes.All.FindIndex(r => r.Output == (ushort)BlockType.Planks && r.Ingredients != null && r.Ingredients.Contains((ushort)BlockType.Log)), made = 0;
                for (int i = 0; i < 600; i++)
                {
                    var p = new PlayerState(false) { Screen = UiScreen.Inventory, Class = c };
                    p.Inventory.Add(ItemStack.Of((ushort)BlockType.Log, 1));
                    p.Inventory.Add(ItemStack.Of((ushort)ItemId.FlintSaw, 1));
                    ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.CraftRecipe, Extra = planks, Index = 2 }, predict);
                    made += p.Inventory.CountOf((ushort)BlockType.Planks);
                }
                return made;
            }
            int plain = Made(PlayerClass.Survivor, false), host = Made(PlayerClass.Engineer, false), guess = Made(PlayerClass.Engineer, true);
            Check(plain > 0 && host > plain * 1.05f && host < plain * 1.16f, "the extra pieces land in the bag", plain + " planks, an Engineer " + host);
            Check(guess == plain, "a joined game does not guess them", guess);

            // Nothing may come out of nothing: a recipe that can be turned back never doubles.
            var loops = Recipes.All.Where(r => !Classes.CanDouble(r)).Select(r => ItemInfo.Name(r.Output)).Distinct().ToArray();
            int free = 0;
            foreach (var a in Recipes.All) foreach (var b in Recipes.All)
                if (a.Ingredients != null && b.Ingredients != null && a.Ingredients.Contains(b.Output) && b.Ingredients.Contains(a.Output) && (Classes.CanDouble(a) || Classes.CanDouble(b))) free++;
            Check(free == 0, "packing and unpacking never doubles", loops.Length + " kinds left out: " + string.Join(", ", loops.Take(12)));
            Check(Recipes.All.Count(Classes.CanDouble) > Recipes.All.Count * 0.7f, "but nearly everything else can", Recipes.All.Count(Classes.CanDouble) + " of " + Recipes.All.Count);
        }

        static void Saves()
        {
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
            {
                var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { difficulty = Difficulties.Pack(d) }));
                Check(Difficulties.Of(back) == d, "difficulty " + d + " is saved", back.difficulty);
            }
            Check(Difficulties.Names.Length == Enum.GetValues(typeof(Difficulty)).Length, "each has a name", string.Join(", ", Difficulties.Names));
            var look = new Appearance { Female = true, Skin = 5, Eyes = 3, HairColour = 6, Hair = HairStyle.Braids, Face = Expression.Smile };
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { look = look.Pack(), playerClass = (int)PlayerClass.Miner,
                players = new List<PlayerSave> { new PlayerSave { id = "x", look = look.Pack(), playerClass = (int)PlayerClass.Brawler, choosing = true } } }));
            Check(Appearance.TryUnpack(save.look, out var l) && l.Equals(look) && Classes.From(save.playerClass) == PlayerClass.Miner, "look and class are saved", save.look + ", " + save.playerClass);
            Check(save.players[0].look == look.Pack() && save.players[0].playerClass == 3 && save.players[0].choosing, "and a friend's too", save.players[0].playerClass);
            var old = JsonUtility.FromJson<SaveData>("{\"name\":\"Old\",\"seed\":7,\"hasPlayer\":true,\"health\":20}");
            Check(Classes.From(old.playerClass) == PlayerClass.Survivor && Difficulties.Of(old) == Difficulty.Normal && !Appearance.TryUnpack(old.look, out _) && !old.choosing, "an old world: Survivor, Normal, no look picked", "defaults");
        }

        // The editor's own preferences, not the game's; put back afterwards.
        static void Settings()
        {
            GameSettings.ResetAll();
            Check(GameSettings.Preset == GraphicsPreset.Standard, "a new player starts with the look the game was made for", GameSettings.Preset);
            foreach (GraphicsPreset p in new[] { GraphicsPreset.Potato, GraphicsPreset.NasaDatabase, GraphicsPreset.Standard })
            {
                int before = GameSettings.VideoVersion;
                GameSettings.Preset = p;
                Check(GameSettings.Preset == p && GameSettings.VideoVersion > before, "preset " + p, "view " + GameSettings.ViewChunks + ", shadows " + GameSettings.Shadows);
            }
            Check(GameSettings.PresetNames.Length == Enum.GetValues(typeof(GraphicsPreset)).Length, "each preset has a name", string.Join(", ", GameSettings.PresetNames));
            GameSettings.Preset = GraphicsPreset.NasaDatabase;
            Check(GameSettings.ViewChunks == 48, "NASA Database sees 48 chunks", GameSettings.ViewChunks);
            GameSettings.Preset = GraphicsPreset.Potato;
            Check(GameSettings.Shadows == ShadowLevel.Off && GameSettings.GrassDistance >= 10f && GameSettings.Clouds == CloudLevel.Simple && GameSettings.FancyLook && GameSettings.RenderScale == 1f,
                "Potato: no shadows, but some grass, simple clouds and a sharp picture", "view " + GameSettings.ViewChunks);
            GameSettings.Preset = GraphicsPreset.Standard;
            GameSettings.CaveChunks = 5;
            Check(GameSettings.Preset == GraphicsPreset.Custom, "a change on the Optimization page makes it your own", GameSettings.Preset);
            GameSettings.Preset = GraphicsPreset.Standard;
            GameSettings.Bloom = 0.35f;
            Check(GameSettings.Preset == GraphicsPreset.Custom, "one change makes it your own", GameSettings.Preset);

            // Every setting: change it, and look whether it is really written down and read again.
            int kept = 0; var lost = new List<string>();
            foreach (var prop in typeof(GameSettings).GetProperties())
            {
                if (!prop.CanWrite || prop.Name == nameof(GameSettings.Preset) || prop.Name == nameof(GameSettings.Fullscreen) || prop.Name == nameof(GameSettings.VideoVersion)) continue;
                object was = prop.GetValue(null), other;
                if (was is bool b) other = !b; else if (was is float f) other = f > 1.01f ? f - 1f : f > 0.8f ? 0.8f : f + 0.1f; else if (was is int i) other = i == 0 ? 2 : i > 5 ? 6 : 0;
                else if (was is Enum) other = Enum.ToObject(was.GetType(), Convert.ToInt32(was) == 0 ? 1 : 0); else other = new Vector2Int(1600, 900);
                prop.SetValue(null, other);
                Forget();
                if (Equals(prop.GetValue(null), other)) kept++; else lost.Add(prop.Name + " " + prop.GetValue(null) + " not " + other);
            }
            foreach (SoundGroup g in Enum.GetValues(typeof(SoundGroup))) { GameSettings.SetGroupVolume(g, 0.4f); Forget(); if (Mathf.Approximately(GameSettings.GroupVolume(g), 0.4f)) kept++; else lost.Add(g.ToString()); }
            Check(lost.Count == 0 && kept > 25, "every setting is remembered", kept + " kept" + (lost.Count > 0 ? ", lost: " + string.Join("; ", lost) : ""));
            GameSettings.ResetAll();
            Check(GameSettings.Preset == GraphicsPreset.Standard && GameSettings.Fov == 70f && GameSettings.GroupVolume(SoundGroup.Weather) == 1f, "and back to how it was", "reset");
        }

        /// <summary>As after a restart: every value is read from the preferences again.</summary>
        static void Forget()
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            foreach (var field in typeof(GameSettings).GetFields(flags))
            {
                object v = field.GetValue(null);
                foreach (object one in v is Array many ? many.Cast<object>() : new[] { v }) one?.GetType().GetField("read", flags)?.SetValue(one, false);
            }
        }

        /// <summary>A green goblin by a fire at night stays green (it used to turn almost white).</summary>
        static void FireLight()
        {
            var white = Texture2D.whiteTexture;
            var green = new Color(0.30f, 0.55f, 0.18f);
            var painted = BoxMesh.Painted(white);
            var plain = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = white };
            Color far = Lit(painted, green, 30f), near = Lit(painted, green, 1.4f), before = Lit(plain, green, 1.4f), stone = Lit(plain, new Color(0.8f, 0.8f, 0.8f), 1.4f);
            Check(near.g > far.g * 1.5f, "a fire lights up a goblin at night", far.ToString("0.00") + " to " + near.ToString("0.00"));
            Check(near.g > near.b * 2f && near.r < 0.5f && near.g > near.r * 0.75f, "and it keeps its own green", near.ToString("0.00"));
            Check(before.r > near.r * 1.4f, "the old light on plain white was much paler", before.ToString("0.00"));
            Check(stone.r > 0.35f && stone.r > stone.b, "blocks still take the colour of the fire", stone.ToString("0.00"));
            UnityEngine.Object.DestroyImmediate(painted); UnityEngine.Object.DestroyImmediate(plain);
        }

        /// <summary>The colour of a box in deep night, with a fire this far in front of it.</summary>
        static Color Lit(Material m, Color colour, float away)
        {
            var box = new BoxMesh(); box.Add(-Vector3.one * 0.5f, Vector3.one * 0.5f, colour, false);
            var mesh = box.ToMesh("Lit");
            var old = RenderTexture.active;
            var rt = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var go = new GameObject("Lit camera"); var cam = go.AddComponent<Camera>();
            cam.enabled = false; cam.transform.position = new Vector3(0f, 0f, -2f); cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 1 << 30;
            var thing = new GameObject("Lit box") { layer = 30 };
            thing.AddComponent<MeshFilter>().sharedMesh = mesh; thing.AddComponent<MeshRenderer>().sharedMaterial = m;
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            Shader.SetGlobalFloat("_NightDim", 1f); Shader.SetGlobalFloat("_Look", 0f); Shader.SetGlobalFloat("_CaveFog", 0f);
            Shader.SetGlobalVector("_SunDir", new Vector4(0f, -1f, 0f, 0f));
            var at = new Vector4[16]; var what = new Vector4[16];
            at[0] = new Vector4(0f, 0f, -0.5f - away, Campfire.LightRadius); what[0] = (Vector4)(Campfire.LightColour * 1.35f);
            Shader.SetGlobalVectorArray("_PtPos", at); Shader.SetGlobalVectorArray("_PtCol", what); Shader.SetGlobalFloat("_PtCount", 1f);
            cam.Render();
            RenderTexture.active = rt;
            var pic = new Texture2D(16, 16, TextureFormat.RGBA32, false, true); pic.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); pic.Apply();
            var c = pic.GetPixel(8, 8);
            RenderTexture.active = old; RenderSettings.fog = fog;
            Shader.SetGlobalFloat("_NightDim", 0f); Shader.SetGlobalFloat("_PtCount", 0f);
            foreach (var o in new UnityEngine.Object[] { go, thing, mesh, pic }) UnityEngine.Object.DestroyImmediate(o);
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            return c;
        }

        static void KeyChoice()
        {
            Keys.ResetAll();
            Check(Keys.All.All(k => Keys.Of(k.made) == k.made), "every key starts as it was", Keys.All.Length + " keys");
            Keys.Set(KeyCode.E, KeyCode.I);
            Check(Keys.Of(KeyCode.E) == KeyCode.I, "another key for the inventory", Keys.Of(KeyCode.E));
            Keys.Set(KeyCode.M, KeyCode.I);
            Check(Keys.Of(KeyCode.M) == KeyCode.I && Keys.Of(KeyCode.E) == KeyCode.M, "a key in use changes places", "map " + Keys.Of(KeyCode.M) + ", inventory " + Keys.Of(KeyCode.E));
            Check(Keys.All.Select(k => Keys.Of(k.made)).Distinct().Count() == Keys.All.Length, "never two actions on one key", "all different");
            Check(!Keys.Allowed(KeyCode.Escape) && !Keys.Allowed(KeyCode.Alpha3) && !Keys.Allowed(KeyCode.Mouse0) && Keys.Allowed(KeyCode.G), "Esc, the numbers and the mouse keep their jobs", "3 refused");
            Keys.ResetAll();
            Check(Keys.Of(KeyCode.E) == KeyCode.E, "and back", Keys.Of(KeyCode.E));
        }
    }
}
