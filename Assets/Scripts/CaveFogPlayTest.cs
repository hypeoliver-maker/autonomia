using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// -fogtest [-fogout folder] [-fogpart caverns|tunnel|cost]: opens a disposable world, stands in tier 2 caves and renders the player's view with and
    /// without the cave fog. Saves the pictures and checks them: fog only in the regular stone, near blocks unchanged,
    /// the distance closed, spider eyes shining through. Needs graphics (run with -batchmode but not -nographics).
    /// </summary>
    public sealed class CaveFogPlayTest : MonoBehaviour
    {
        const int Width = 1280, Height = 720;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fogtest") >= 0)
                new GameObject("Cave fog test").AddComponent<CaveFogPlayTest>();
        }

        int failed;
        string folder;
        GameManager gm;
        CaveFog fog;
        Camera cam;
        RenderTexture target;
        Texture2D shot;

        void Check(bool ok, string label)
        {
            if (!ok) failed++;
            Debug.Log("[Fog] " + (ok ? "PASS " : "FAIL ") + label);
        }

        Color32[] Render(Vector3 lookAt, bool withFog, string name)
        {
            fog.enabled = withFog;
            var keep = cam.transform.localRotation;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - cam.transform.position);
            cam.Render();
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            cam.transform.localRotation = keep;
            fog.enabled = true;
            if (name != null) File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            return shot.GetPixels32();
        }

        /// <summary>Milliseconds to draw one 1920x1080 frame of this view, waiting for the graphics card.</summary>
        double Cost(Vector3 lookAt, bool withFog)
        {
            var big = new RenderTexture(1920, 1080, 24);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var keep = cam.transform.localRotation;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - cam.transform.position);
            cam.targetTexture = big;
            fog.enabled = withFog;
            var clock = new System.Diagnostics.Stopwatch();
            for (int i = -20; i < 200; i++)
            {
                if (i == 0) clock.Start();
                cam.Render();
                RenderTexture.active = big;
                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            }
            clock.Stop();
            RenderTexture.active = null;
            cam.targetTexture = target;
            cam.transform.localRotation = keep;
            fog.enabled = true;
            Destroy(big);
            Destroy(one);
            return clock.Elapsed.TotalMilliseconds / 200.0;
        }

        /// <summary>Screen pixel of a world point, for the view that looks at lookAt.</summary>
        Vector2Int Pixel(Vector3 lookAt, Vector3 point)
        {
            var keep = cam.transform.localRotation;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - cam.transform.position);
            var v = cam.WorldToViewportPoint(point);
            cam.transform.localRotation = keep;
            return new Vector2Int(Mathf.RoundToInt(v.x * Width), Mathf.RoundToInt(v.y * Height));
        }

        static int RedPixels(Color32[] image, Vector2Int at, int reach)
        {
            int n = 0;
            for (int y = at.y - reach; y <= at.y + reach; y++)
            for (int x = at.x - reach; x <= at.x + reach; x++)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                var c = image[y * Width + x];
                if (c.r > 90 && c.r > c.g * 2.2f && c.r > c.b * 2.2f) n++;
            }
            return n;
        }

        static float Brightness(Color32[] image, Vector2Int at, int reach)
        {
            float sum = 0; int n = 0;
            for (int y = at.y - reach; y <= at.y + reach; y++)
            for (int x = at.x - reach; x <= at.x + reach; x++)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                var c = image[y * Width + x];
                sum += (c.r + c.g + c.b) / 765f; n++;
            }
            return sum / Mathf.Max(1, n);
        }

        static float Difference(Color32[] a, Color32[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++)
                sum += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
            return (float)(sum / a.Length / 765.0);
        }

        IEnumerator Stand(Vector3 feet)
        {
            gm.Player.Teleport(feet);
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !gm.World.IsStreamed((int)feet.x / Chunk.S, (int)feet.z / Chunk.S)) yield return null;
            yield return new WaitForSecondsRealtime(7f);   // the chunks around mesh, and the fog fades in
        }

        /// <summary>A straight tunnel going +z from (x, floor, z), 7 wide and 4 high, with a few pillars to judge distance by.</summary>
        void Tunnel(int x, int floor, int z, int length)
        {
            var w = gm.World;
            for (int dz = -2; dz <= length; dz++)
            for (int dx = -4; dx <= 4; dx++)
            for (int h = -1; h <= 4; h++)
            {
                bool shell = Mathf.Abs(dx) == 4 || h == -1 || h == 4 || dz == -2 || dz == length;
                bool pillar = h < 3 && dz > 3 && dz % 7 == 0 && Mathf.Abs(dx) == 3;
                var stone = (dx + h + dz) % 11 == 0 && shell ? BlockType.IronOre : BlockType.Stone;
                w.SetBlock(x + dx, floor + h, z + dz, shell || pillar ? stone : BlockType.Air);
            }
        }

        /// <summary>The roomiest natural regular-stone cavern near the spawn: a floor to stand on and a long view.</summary>
        bool FindCavern(Vector3 near, int seed, out Vector3 feet, out Vector3 view)
        {
            var gen = gm.World.Generator;
            var random = new System.Random(seed);
            feet = view = default;
            float best = 0;
            for (int i = 0; i < 30000 && best < 110; i++)
            {
                int x = (int)near.x + random.Next(-260, 261), z = (int)near.z + random.Next(-260, 261);
                gen.StoneLayers(x, z, out int hard, out int soft);
                int y = random.Next(hard + 12, soft - 16);
                if (!gen.Caves.RegularCaveExact(x, y, z, hard, soft)) continue;
                int down = 0;
                while (down < 24 && gen.Caves.RegularCaveExact(x, y - 1, z, hard, soft)) { y--; down++; }
                if (down >= 24 || y < hard + 6 || !gen.Caves.RegularCaveExact(x, y + 3, z, hard, soft)) continue;
                for (int d = 0; d < 16; d++)
                {
                    var dir = Quaternion.Euler(0, d * 22.5f, 0) * Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, dir);
                    float length = 0, wide = 0;
                    for (int s = 2; s <= 60; s += 2)
                    {
                        var p = new Vector3(x + .5f, y + 2.5f, z + .5f) + dir * s;
                        if (!gen.Caves.RegularCaveExact(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z), hard, soft)) break;
                        length = s;
                        foreach (int k in new[] { -4, 4 })
                        {
                            var q = p + side * k;
                            if (gen.Caves.RegularCaveExact(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z), hard, soft)) wide += 1;
                        }
                    }
                    float score = length + wide;
                    if (score <= best) continue;
                    best = score;
                    feet = new Vector3(x + .5f, y + .01f, z + .5f);
                    view = dir;
                }
            }
            Debug.Log($"[Fog] cavern {feet} looking {view} score {best}");
            return best > 30;
        }

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-fogout");
            folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : Path.Combine(Application.persistentDataPath, "fogtest");
            Directory.CreateDirectory(folder);

            // Layer limits, without a world.
            Check(CaveFog.TierTwo(240, 150, 330) == 1f, "full fog in the middle of the regular stone");
            Check(CaveFog.TierTwo(360, 150, 330) == 0f && CaveFog.TierTwo(331, 150, 330) == 0f, "no fog in the soft stone (tier 1)");
            Check(CaveFog.TierTwo(148, 150, 330) == 0f && CaveFog.TierTwo(60, 150, 330) == 0f, "no fog in the hard stone (tier 3)");

            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            int partAt = System.Array.IndexOf(args, "-fogpart");      // parts can run side by side, each in its own world
            string part = partAt >= 0 && partAt + 1 < args.Length ? args[partAt + 1] : "";
            bool caverns = part != "tunnel", tunnel = part == "" || part == "tunnel", cost = part == "" || part == "cost";
            var info = SaveSystem.Create("fogtest-temp" + part, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSecondsRealtime(3);
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.SetDevMode(true);
            gm.Player.Frozen = true;
            fog = FindFirstObjectByType<CaveFog>();
            cam = gm.Player.CameraPivot.GetComponentInChildren<Camera>();
            target = new RenderTexture(Width, Height, 24);
            shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = target;
            var spawn = gm.World.SpawnPoint();

            yield return Stand(spawn);
            Check(CaveFog.Current == 0f, "no fog on the surface");

            // A natural cavern of tier 2.
            Vector3 feet = default, dir = default;
            bool found = caverns && FindCavern(spawn, 7, out feet, out dir);
            Check(found || !caverns, "found a natural regular-stone cavern");
            if (found)
            {
                yield return Stand(feet);
                Check(CaveFog.Current > .9f, "fog in a natural tier 2 cavern, amount " + CaveFog.Current);
                var ahead = cam.transform.position + dir * 20 - Vector3.up * 1.5f;
                Render(ahead, false, "1-cavern-without");
                Render(ahead, true, "2-cavern-fog");
                var side = Vector3.Cross(Vector3.up, dir);
                foreach (var spot in new[] { (6, -2), (13, 3), (23, -2) })
                {
                    var p = feet + dir * spot.Item1 + side * spot.Item2;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y = Mathf.FloorToInt(feet.y) + 6;
                    while (y > feet.y - 8 && !BlockInfo.IsSolid(gm.World.GetBlock(x, y - 1, z))) y--;
                    gm.World.SetBlock(x, y, z, BlockType.Torch);
                }
                yield return new WaitForSecondsRealtime(2);
                Render(ahead, false, "3-cavern-torches-without");
                Render(ahead, true, "4-cavern-torches-fog");
                if (cost)
                {
                double plain = Cost(ahead, false), misty3 = Cost(ahead, true);
                Debug.Log($"[Fog] frame time at 1920x1080: {plain:F2} ms without, {misty3:F2} ms with, on {SystemInfo.graphicsDeviceName}");
                Check(misty3 - plain < 3.0, "the fog costs under 3 ms a frame");
                }
            }

            foreach (int seed in new[] { 21, 33, 58 })
            {
                if (!caverns || part == "cost" || !FindCavern(spawn, seed, out var f2, out var d2)) continue;
                yield return Stand(f2);
                Render(cam.transform.position + d2 * 20 - Vector3.up, false, "c" + seed + "-without");
                Render(cam.transform.position + d2 * 20 - Vector3.up, true, "c" + seed + "-fog");
            }

            if (tunnel) yield return TunnelChecks(spawn);

            cam.targetTexture = null;
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[Fog] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        /// <summary>A measured tunnel in the middle of tier 2, with torches and spiders, and the layers above and below.</summary>
        IEnumerator TunnelChecks(Vector3 spawn)
        {
            int tx = (int)spawn.x + 40, tz = (int)spawn.z + 40;
            gm.World.Generator.StoneLayers(tx, tz, out int hardTop, out int softBottom);
            int floor = (hardTop + softBottom) / 2;
            var stand = new Vector3(tx + .5f, floor + .01f, tz + .5f);
            gm.Player.Teleport(stand);
            yield return new WaitForSecondsRealtime(6);
            Tunnel(tx, floor, tz, 46);
            yield return new WaitForSecondsRealtime(4);
            Check(CaveFog.Current > .99f, "fog in a dug tier 2 tunnel");
            var down = cam.transform.position + Vector3.forward * 20 - Vector3.up * .8f;
            var clear = Render(down, false, "5-tunnel-without");
            var misty = Render(down, true, "6-tunnel-fog");
            var nearFloor = Pixel(down, stand + new Vector3(0, 0, 3.5f));
            Check(Mathf.Abs(Brightness(clear, nearFloor, 6) - Brightness(misty, nearFloor, 6)) < .012f, "the floor just ahead looks as before");
            var far = Pixel(down, stand + new Vector3(0, 1.6f, 45f));
            float farFog = Brightness(misty, far, 4), thick = (CaveFog.Thick.r + CaveFog.Thick.g + CaveFog.Thick.b) / 3f;
            Check(farFog > Brightness(clear, far, 4) + .08f && farFog < thick + .02f, $"the far end pales in the fog ({farFog:F3}, the fog itself {thick:F3})");
            var middle = Pixel(down, stand + new Vector3(3.9f, 1.6f, 18f));
            float midFog = Brightness(misty, middle, 4) - Brightness(clear, middle, 4);
            Check(midFog > .02f && midFog < farFog, $"a lighter mist hangs in the middle distance (+{midFog:F3})");

            foreach (var (dx, dz) in new[] { (-3, 5), (3, 16), (-3, 27) })
                gm.World.SetBlock(tx + dx, floor, tz + dz, BlockType.Torch);
            yield return new WaitForSecondsRealtime(2);
            Render(down, false, "7-tunnel-torches-without");
            Render(down, true, "8-tunnel-torches-fog");
            var lit = new List<WildAnimal>();
            foreach (var (x, z) in new[] { (-.9f, 9f), (1.2f, 16f) })
            {
                var a = WildAnimal.Spawn(new WildlifeGroup(false, true), stand + new Vector3(x, 0, z), SpiderKind.Hunter);
                a.transform.rotation = Quaternion.LookRotation(Vector3.back);
                lit.Add(a);
            }
            yield return new WaitForSecondsRealtime(1);
            Render(down, true, "8b-tunnel-torches-spiders");
            foreach (var a in lit) Destroy(a.gameObject);
            foreach (var (dx, dz) in new[] { (-3, 5), (3, 16), (-3, 27) })
                gm.World.SetBlock(tx + dx, floor, tz + dz, BlockType.Air);
            yield return new WaitForSecondsRealtime(2);

            // Spiders in the fog: eyes shine through, bodies are only faint shapes.
            var animals = new List<WildAnimal>();
            foreach (var (kind, x, z) in new[] { (SpiderKind.Hunter, -.9f, 11f), (SpiderKind.Weaver, 1.2f, 19f), (SpiderKind.Hunter, -.4f, 30f) })
            {
                var a = WildAnimal.Spawn(new WildlifeGroup(false, true), stand + new Vector3(x, 0, z), kind);
                a.transform.rotation = Quaternion.LookRotation(Vector3.back);
                animals.Add(a);
            }
            yield return new WaitForSecondsRealtime(1);
            var eyes = Render(down, true, "9-spiders-fog");
            var plainEyes = Render(down, false, "10-spiders-without");
            int number = 0;
            foreach (var a in animals)
            {
                var p = Pixel(down, a.transform.position + new Vector3(0, .47f, -.63f));
                int red = RedPixels(eyes, p, 14);
                Check(red >= 4, $"spider {++number} eyes show at {(a.transform.position.z - stand.z):F0} blocks ({red} red pixels)");
            }
            var farthest = Pixel(down, animals[2].transform.position + new Vector3(0, .47f, -.63f));
            var back = Pixel(down, animals[2].transform.position + new Vector3(.75f, .1f, 0));
            Check(Brightness(eyes, back, 2) > Brightness(plainEyes, back, 2) + .05f, "the far spider's body fades into the fog");

            animals[2].transform.rotation = Quaternion.LookRotation(Vector3.forward);
            var away = Render(down, true, null);
            Check(RedPixels(away, farthest, 14) == 0, "no eyes when the spider looks away");

            animals[2].transform.rotation = Quaternion.LookRotation(Vector3.back);
            for (int dx = -3; dx <= 3; dx++)
            for (int h = 0; h < 4; h++)
                gm.World.SetBlock(tx + dx, floor + h, tz + 24, BlockType.Stone);
            yield return new WaitForSecondsRealtime(2);
            var walled = Render(down, true, null);
            Check(RedPixels(walled, farthest, 14) == 0, "rock hides the eyes");
            foreach (var a in animals) Destroy(a.gameObject);

            // The other stone layers get no fog.
            foreach (var (layer, y) in new[] { ("tier 1", softBottom + 30), ("tier 3", hardTop - 30) })
            {
                gm.Player.Teleport(new Vector3(tx + .5f, y + .01f, tz + .5f));
                yield return new WaitForSecondsRealtime(6);
                Tunnel(tx, y, tz, 46);
                yield return new WaitForSecondsRealtime(4);
                var look = cam.transform.position + Vector3.forward * 20 - Vector3.up * .8f;
                var without = Render(look, false, null);
                var with = Render(look, true, layer == "tier 1" ? "11-tier1" : "12-tier3");
                Check(CaveFog.Current == 0f && Difference(without, with) < .004f, "no fog in " + layer);
            }
        }
    }
}
