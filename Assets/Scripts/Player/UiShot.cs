using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Screenshots of every kind of screen, for a visual check: start with "-uishot" (not with -nographics).
    /// "-shotdir FOLDER" chooses where the pictures go.
    /// </summary>
    public sealed class UiShot : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-uishot") >= 0;

        string dir = ".";

        void Awake() => Application.runInBackground = true;   // the check must run even if another window is in front

        // The title screen's pages are private: the check flips them by reflection.
        static void TitlePage(string page)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var hud = FindFirstObjectByType<GameHud>();
            var title = typeof(GameHud).GetField("title", any).GetValue(hud);
            var field = typeof(TitleScreen).GetField("page", any);
            field.SetValue(title, System.Enum.Parse(field.FieldType, page));
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.8f);   // the pause menu stops game time
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
            yield return new WaitForSecondsRealtime(0.4f);
        }

        IEnumerator Start()
        {
            yield return null;
            var gm = GameManager.Instance;
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-shotdir");
            if (k >= 0 && k + 1 < args.Length) dir = args[k + 1];
            yield return new WaitForSeconds(2f);
            yield return Shot("01-title");
            foreach (var page in new[] { "Create", "Options", "Join" })
            {
                TitlePage(page);
                yield return Shot("01-" + page);
            }
            TitlePage("Main");

            var info = SaveSystem.Create("uishot-temp", 777);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(3f);
            var bag = gm.Inventory;
            bag.Add(BlockType.Log, 40); bag.Add(BlockType.Planks, 30); bag.Add(ItemId.FlintSaw, 1); bag.Add(ItemId.Stick, 12);
            bag.Add(ItemId.IronIngot, 24); bag.Add(ItemId.Coal, 8); bag.Add(ItemId.Gasoline, 3); bag.Add(ItemId.BasicDrill, 1);
            bag.Add(ItemId.Cheeseburger, 5);
            var eq = gm.Local.Equip;
            eq[(int)EquipSlot.Head] = ItemStack.Of(ItemId.PlatinumHelmet, 1);
            eq[(int)EquipSlot.Torso] = ItemStack.Of(ItemId.KelvarChestplate, 1);
            eq[(int)EquipSlot.Pack] = new ItemStack { id = (ushort)ItemId.Jetpack, count = 1, wear = 26000 };
            yield return Shot("02-hud");

            gm.SetInventoryOpen(true);
            yield return Shot("03-inventory");
            gm.Local.Held = ItemStack.Of(ItemId.IronIngot, 24);   // on the mouse: only the item, no slot behind it
            yield return Shot("03-dragging");
            gm.Local.Held = default;
            ItemBook.ShowList(ItemBook.AllTiers);
            yield return Shot("03-panel-all-locked");
            bag.Add(BlockType.SoftStone, 1);   // the first stone of tier 1
            ItemBook.ShowList(ItemBook.MyTier);
            yield return Shot("03-panel-tier1-unlocked");
            ItemBook.ShowList(ItemBook.MyTier, "iron");
            yield return Shot("03-panel-search");
            ItemBook.ShowList(ItemBook.MyTier);
            SkillsPanel.Open = true;
            yield return Shot("03-skills");
            SkillsPanel.Open = false;
            ItemBook.Show((ushort)BlockType.Planks);
            yield return Shot("04-recipe-planks");
            ItemBook.Show((ushort)ItemId.IronChestplate);
            yield return Shot("05-recipe-chestplate");
            ItemBook.Show((ushort)ItemId.IronIngot);
            yield return Shot("06-recipe-smelt");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);

            gm.OpenScreen(UiScreen.CraftingTable, null);
            yield return Shot("07-crafting-table");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);

            // A furnace and a crate next to the player.
            var world = gm.World;
            var p = gm.Player.transform.position;
            var at = new Vector3Int(Mathf.FloorToInt(p.x) + 2, Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
            int i = 0;
            foreach (var type in new[] { BlockType.ClayKiln, BlockType.IronCrate, BlockType.BatteryBox, BlockType.TitaniumFurnace, BlockType.TitaniumRefinery, BlockType.TitaniumGenerator, BlockType.TitaniumChargingTable, BlockType.TitaniumCrate })
            {
                var pos = at + new Vector3Int(0, 0, i++);
                world.SetBlock(pos.x, pos.y, pos.z, type);
                yield return new WaitForSeconds(0.5f);
                var entity = Machines.Instance.Get(pos);
                if (entity == null) continue;
                gm.OpenScreen(UiScreen.Machine, entity);
                yield return Shot("08-" + type);
                gm.SetInventoryOpen(false);
                yield return new WaitForSeconds(0.3f);
            }

            gm.OpenScreen(UiScreen.CraftingTable4, null);
            yield return new WaitForSeconds(0.3f);
            ItemBook.Show((ushort)BlockType.LargeCraftingTable);
            yield return Shot("07-recipe-table4");
            ItemBook.Close();
            yield return Shot("07-table4");
            gm.SetInventoryOpen(false);
            gm.Player.DevMode = true;
            gm.SetInventoryOpen(true);
            yield return Shot("07-dev-inventory");
            gm.SetInventoryOpen(false);
            gm.Player.DevMode = false;
            yield return new WaitForSeconds(0.3f);

            gm.OpenScreen(UiScreen.Map, null);
            yield return Shot("08-map");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.3f);

            gm.SetPaused(true);
            yield return Shot("09-pause");
            gm.SetPaused(false);
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Application.Quit();
        }
    }
}
