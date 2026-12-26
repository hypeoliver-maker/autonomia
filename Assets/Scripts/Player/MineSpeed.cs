using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// How fast does the game run while you mine? Autonomia.exe -batchmode -minespeedtest OUT.txt. A closed room down in the stone, one wall that grows
    /// back, and every frame drawn at 1920 x 1080 and waited for, so the graphics card counts too. Only compare two builds that ran right after each other.
    /// </summary>
    public sealed class MineSpeed : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Arg("-minespeedtest") != null) new GameObject("Mine speed").AddComponent<MineSpeed>(); }

        const int Wide = 3, High = 5;   // the wall: 7 wide, 5 high
        readonly StringBuilder report = new StringBuilder();
        GameManager gm; VoxelWorld world; Vector3Int o; RenderTexture screen; Texture2D dot;

        void Say(string s) { report.AppendLine(s); Debug.Log("[MineSpeed] " + s); }

        IEnumerator Start()
        {
            yield return null; yield return null;
            Application.runInBackground = true; AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            GameSettings.Trial = true;
            gm = GameManager.Instance;
            var info = SaveSystem.Create("minespeed-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            world = gm.World; gm.SetDevMode(false);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            var p = world.SpawnPoint();
            o = new Vector3Int(Mathf.FloorToInt(p.x), world.Generator.Height(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)) - 25, Mathf.FloorToInt(p.z));
            screen = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            dot = new Texture2D(1, 1, TextureFormat.RGB24, false);
            world.BeginBatch();
            for (int x = -7; x <= 7; x++) for (int y = -3; y <= 8; y++) for (int z = -5; z <= 9; z++)
                world.SetBlock(o.x + x, o.y + y, o.z + z, Mathf.Abs(x) <= 3 && y >= 0 && y < High && z >= 0 && z <= 5 ? BlockType.Air : BlockType.SoftStone);
            world.EndBatch();
            world.SetBlock(o.x - 3, o.y, o.z + 1, BlockType.Torch); world.SetBlock(o.x + 3, o.y, o.z + 1, BlockType.Torch);
            gm.Player.Teleport(new Vector3(o.x + .5f, o.y + .01f, o.z + 2.2f)); gm.Player.Yaw = 180f; gm.Player.Pitch = 4f;
            for (float t = 0; t < 12f; t += Time.unscaledDeltaTime) yield return null;

            yield return Run("looking at the wall", default, BlockType.SoftStone, false);
            yield return Run("iron pickaxe, soft stone", ItemStack.Of(ItemId.IronPickaxe), BlockType.SoftStone, true);
            yield return Run("Voltite drill, soft stone", Full(ItemId.VoltiteDrill), BlockType.SoftStone, true);
            yield return Run("Voltite drill 3 x 3, stone", Full(ItemId.VoltiteDrill), BlockType.Stone, true, DrillMode.Wide3x3);
            yield return Run("iron axe, planks", ItemStack.Of(ItemId.IronAxe), BlockType.Planks, true);
            yield return Run("looking at the wall again", default, BlockType.SoftStone, false);
            DrillModes.Current = DrillMode.Single; BlockInteraction.TestDig = false;
            gm.ExitToTitle(); yield return null; SaveSystem.Delete(info);
            File.WriteAllText(Arg("-minespeedtest"), report.ToString());
            Debug.Log("[MineSpeed] FINISHED");
            Application.Quit(0);
        }

        static ItemStack Full(ItemId id) { var s = ItemStack.Of(id); s.ChargeWh = 100000f; return s; }

        /// <summary>The wall is whole again: how many blocks were gone?</summary>
        int Mend(BlockType block)
        {
            int n = 0;
            for (int x = -Wide; x <= Wide; x++) for (int y = 0; y < High; y++)
                if (world.GetBlock(o.x + x, o.y + y, o.z - 1) != block) { if (n++ == 0) world.BeginBatch(); world.SetBlock(o.x + x, o.y + y, o.z - 1, block); }
            if (n > 0) world.EndBatch();
            return n;
        }

        IEnumerator Run(string name, ItemStack held, BlockType block, bool dig, DrillMode mode = DrillMode.Single)
        {
            BlockInteraction.TestDig = false; DrillModes.Current = mode; DroppedItems.ClearAll();
            void Fresh() { gm.Inventory.Clear(); gm.Inventory.Slots[0] = held; gm.Inventory.Selected = 0; }
            Fresh(); Mend(block);
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { Draw(); yield return null; }
            BlockInteraction.TestDig = dig;
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { Draw(); Mend(block); yield return null; }   // the first swing, first sounds and pictures do not count
            var ms = new List<float>(20000); int broken = 0, collected = System.GC.CollectionCount(0); float from = Time.realtimeSinceStartup, fresh = from, most = 0;
            while (Time.realtimeSinceStartup - from < 9f)
            {
                Draw(); yield return null;
                ms.Add(Time.unscaledDeltaTime * 1000f);
                broken += Mend(block); most = Mathf.Max(most, DroppedItems.Count);
                if (Time.realtimeSinceStartup - fresh > 2f) { fresh = Time.realtimeSinceStartup; Fresh(); }
            }
            float took = Time.realtimeSinceStartup - from; collected = System.GC.CollectionCount(0) - collected;
            BlockInteraction.TestDig = false;
            ms.Sort(); float sum = 0; foreach (float f in ms) sum += f;
            float worst = 0; int tail = Mathf.Max(1, ms.Count / 100); for (int i = ms.Count - tail; i < ms.Count; i++) worst += ms[i];
            Say($"{name}: {1000f * ms.Count / sum:0} fps, middle {ms[ms.Count / 2]:0.00} ms, slowest hundredth {worst / tail:0.00} ms, longest {ms[ms.Count - 1]:0.0} ms, {broken / took:0.00} blocks a second, {collected} garbage runs, at most {most:0} drops");
        }

        void Draw()
        {
            var cam = Camera.main; var was = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = screen; cam.Render();
            RenderTexture.active = screen; dot.ReadPixels(new Rect(960, 540, 1, 1), 0, 0);   // waits for the graphics card
            cam.targetTexture = was; RenderTexture.active = active;
        }
    }
}
