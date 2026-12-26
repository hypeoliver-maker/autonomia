using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>"-wildshots FOLDER": pictures of the bear and the wolf from every side, in every pose and on the move.</summary>
    public sealed class WildlifeShots : MonoBehaviour
    {
        static string folder;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-wildshots");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            System.IO.Directory.CreateDirectory(folder);
            new GameObject("Wildlife shots").AddComponent<WildlifeShots>();
        }

        const int W = 480, H = 360;
        Texture2D sheet;
        int slot;
        bool polar;

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("wildshots-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>() }) c.enabled = false;
            gm.SetDevMode(true);
            WildlifeArena.Build(gm.World);
            // Bare earth where the pictures are taken, so the paws can be seen.
            gm.World.BeginBatch();
            for (int x = -12; x <= 14; x++)
                for (int z = -6; z <= 14; z++)
                    for (int y = -1; y < 2; y++)
                        if (gm.World.GetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z) == BlockType.Grass) gm.World.SetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z, BlockType.Sand);
            gm.World.EndBatch();
            gm.Player.Teleport(WildlifeArena.At(-14, -14));
            yield return new WaitForSeconds(2f);
            foreach (string n in new[] { "bear", "wolf", "polar" })
            {
                bool bear = n != "wolf";
                polar = n == "polar";
                float far = polar ? 5.7f : bear ? 4.4f : 2.9f, tall = polar ? 1.1f : bear ? .85f : .55f;
                Sheet(4, 3);
                var at = WildlifeArena.At(0, 0);
                Take(bear, at, m => Run(m, 0f, 40), new Vector3(0, .5f, far), tall);                              // front
                Take(bear, at, m => Run(m, 0f, 40), new Vector3(far, .4f, 0), tall);                              // side
                Take(bear, at, m => Run(m, 0f, 40), new Vector3(far * .7f, 1.1f, far * .7f), tall);
                Take(bear, at, m => Run(m, 0f, 40), new Vector3(-far * .6f, .9f, -far * .8f), tall);              // back
                Take(bear, at, m => Run(m, .016f, 47), new Vector3(far, .3f, 0), tall);                           // walk
                Take(bear, at, m => Run(m, .1f, 43, run: true, hunt: true), new Vector3(far, .3f, 0), tall);      // run
                Take(bear, at, m => Run(m, .1f, 46, run: true, hunt: true), new Vector3(far, .3f, 0), tall);
                Take(bear, at, m => { Run(m, 0f, 30, hunt: true); Run(m, 0f, 1, attack: .33f, hunt: true); }, new Vector3(far * .8f, .5f, far * .6f), tall);
                Take(bear, at, m => Run(m, 0f, 60, warn: bear, hunt: !bear), new Vector3(far * .9f, .5f, far * .9f), tall * (bear ? 1.4f : 1f));
                Take(bear, at, m => Run(m, 0f, 120, rest: true), new Vector3(far * .8f, .7f, far * .6f), tall * .6f);
                Take(bear, at, m => { Run(m, 0f, 20); m.Flinch(); Run(m, 0f, 4); }, new Vector3(far * .8f, .5f, far * .6f), tall);
                var dead = WildCorpse.Drop(at, Quaternion.identity, bear, false, polar);
                yield return new WaitForSeconds(1.6f);
                Shoot(at + new Vector3(far * .8f, 1.6f, far * .6f), at + Vector3.up * .3f);
                Destroy(dead.gameObject);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, n + ".png"), sheet.EncodeToPNG());
                yield return null;
            }

            // On the move in the world itself, with the paws on real slopes.
            Sheet(4, 2);
            for (int k = 0; k < 2; k++)
            {
                bool bear = k == 0;
                var g = new WildlifeGroup(bear, !bear) { Home = WildlifeArena.At(-6, 10) };
                WildAnimal.Spawn(g, WildlifeArena.At(-6, 10));
                if (!bear) { WildAnimal.Spawn(g, WildlifeArena.At(-7.6f, 10)); WildAnimal.Spawn(g, WildlifeArena.At(-6, 11.6f)); }
                g.March(WildlifeArena.At(8, 10));
                for (int i = 0; i < 4; i++)
                {
                    float x = new[] { -3.4f, -1.2f, 1.4f, 4.5f }[i], end = Time.time + 14f;
                    while (Time.time < end && g.Members[0].transform.position.x < WildlifeArena.At(x, 0).x)
                    { foreach (var a in g.Members) a.Tick(gm.World, Time.deltaTime); yield return null; }
                    var p = g.Members[0].transform.position;
                    Shoot(p + new Vector3(.6f, .8f, -4.6f), p + Vector3.up * .5f);
                }
                foreach (var a in g.Members.ToArray()) Destroy(a.gameObject);
                yield return null;
            }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "slopes.png"), sheet.EncodeToPNG());
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log("[WildShots] FINISHED");
            Application.Quit(0);
        }

        static void Run(WildlifeModel m, float step, int frames, bool run = false, float attack = 0f, bool warn = false, bool rest = false, bool hunt = false)
        { for (int i = 0; i < frames; i++) { m.Root.position += m.Root.forward * step; m.Pose(step, run, attack, warn, rest, hunt, 1f / 60f); } }

        void Take(bool bear, Vector3 at, System.Action<WildlifeModel> pose, Vector3 from, float tall)
        {
            var go = new GameObject("Model");
            go.transform.position = at;
            pose(new WildlifeModel(go.transform, bear, false, polar));
            at = go.transform.position;
            Shoot(at + Vector3.up * tall + from, at + Vector3.up * tall);
            DestroyImmediate(go);
        }

        void Sheet(int columns, int rows) { sheet = new Texture2D(W * columns, H * rows, TextureFormat.RGB24, false); slot = 0; }

        void Shoot(Vector3 from, Vector3 at)
        {
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.fieldOfView = 38f;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            int columns = sheet.width / W, rows = sheet.height / H;
            sheet.ReadPixels(new Rect(0, 0, W, H), slot % columns * W, (rows - 1 - slot / columns) * H);
            slot++;
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt); DestroyImmediate(go);
        }
    }

    /// <summary>A meadow high in the air for pictures and tests: flat, with a few steps, trunks and a pond on one side.</summary>
    static class WildlifeArena
    {
        public const int X = 5000, Y = 600, Z = 5000, Half = 34;
        public static Vector3 At(float x, float z) => new Vector3(X + x + .5f, Y, Z + z + .5f);

        public static void Build(VoxelWorld world, bool rough = true)
        {
            world.BeginBatch();
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++)
                {
                    // Steps up and down along z 8 to 13.
                    int h = rough && z >= 8 && z <= 13 ? (x >= 3 && x < 7 ? 2 : x >= -2 && x < 11 ? 1 : 0) : 0;
                    world.SetBlock(X + x, Y - 1, Z + z, h > 0 ? BlockType.Dirt : BlockType.Grass);
                    for (int y = 0; y < 6; y++) world.SetBlock(X + x, Y + y, Z + z, y < h - 1 ? BlockType.Dirt : y == h - 1 ? BlockType.Grass : BlockType.Air);
                }
            world.EndBatch();
        }
    }
}
