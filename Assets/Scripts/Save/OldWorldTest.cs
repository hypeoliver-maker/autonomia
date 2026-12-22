using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Opens COPIES of every world on this computer in this version, plays each a few seconds, saves and opens it again, and checks that
    /// nothing was lost: Autonomia.exe -batchmode -nographics -oldworldtest -logFile log.txt. The real worlds are only read.
    /// </summary>
    public sealed class OldWorldTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldworldtest") >= 0) new GameObject("Old world test").AddComponent<OldWorldTest>();
        }

        int failed;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log("[OldWorld] " + (ok ? "PASS " : "FAIL ") + what); }

        static string Bag(ItemStack[] s) => s == null ? "" : string.Join(",", s.Select(i => i.IsEmpty ? "-" : i.id + "x" + i.count));

        IEnumerator Start()
        {
            yield return null; yield return null;
            AudioListener.volume = 0f;
            var gm = GameManager.Instance;
            bool error = false;
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception) error = true; };
            var worlds = SaveSystem.List().Where(w => !w.Folder.Contains("-temp") && !w.Folder.StartsWith("bandtest") && !w.Folder.StartsWith("oldworld")).ToList();
            foreach (var real in worlds)
            {
                string file = Path.Combine(SaveSystem.Root, real.Folder, "world.json");
                long size = new FileInfo(file).Length; var written = File.GetLastWriteTimeUtc(file);
                string folder = "oldworld-temp";
                Directory.CreateDirectory(Path.Combine(SaveSystem.Root, folder));
                File.Copy(file, Path.Combine(SaveSystem.Root, folder, "world.json"), true);
                var before = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                var copy = new WorldInfo { Folder = folder, Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(file)) };
                error = false;
                gm.OpenWorld(copy);
                Check(Bag(gm.Inventory.Slots) == Bag(before.items) || !before.hasPlayer, real.Folder + ": the bag is the same (" + gm.Inventory.Slots.Count(i => !i.IsEmpty) + " stacks)");
                yield return new WaitForSeconds(4f);
                int machines = Machines.Instance.Export()?.Length ?? 0;
                Check(machines >= (before.machines?.Length ?? 0), real.Folder + ": machines and crates " + (before.machines?.Length ?? 0) + " -> " + machines);
                gm.ExitToTitle();
                yield return null;
                var after = JsonUtility.FromJson<SaveData>(File.ReadAllText(Path.Combine(SaveSystem.Root, folder, "world.json")));
                Check((after.edits?.Length ?? 0) >= (before.edits?.Length ?? 0), real.Folder + ": changed blocks " + (before.edits?.Length ?? 0) + " -> " + (after.edits?.Length ?? 0));
                gm.OpenWorld(new WorldInfo { Folder = folder, Data = after });
                yield return new WaitForSeconds(1f);
                Check(gm.InGame && !error, real.Folder + ": opens, saves and opens again without errors");
                gm.ExitToTitle();
                SaveSystem.Delete(copy);
                Check(new FileInfo(file).Length == size && File.GetLastWriteTimeUtc(file) == written, real.Folder + ": the real world was not touched");
            }
            Debug.Log("[OldWorld] FINISHED worlds=" + worlds.Count + " failures=" + failed);
            Application.Quit(failed == 0 && worlds.Count > 0 ? 0 : 1);
        }
    }
}
