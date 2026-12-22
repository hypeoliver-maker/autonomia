using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Takes two screenshots of the running game for a visual check, when started with "-armorshot" (not with -nographics):
    /// the inventory with the character screen (worn Kelvar set, jetpack, wristwatch), and the HUD with the pack gauge.
    /// Folder: "-shotdir <path>" (default: the working folder).
    /// </summary>
    public sealed class ArmorShot : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-armorshot") >= 0;

        IEnumerator Start()
        {
            yield return null;
            var gm = GameManager.Instance;
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-shotdir");
            string dir = k >= 0 && k + 1 < args.Length ? args[k + 1] : ".";
            var info = SaveSystem.Create("armorshot-temp", 777);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(3f);
            var eq = gm.Local.Equip;
            eq[(int)EquipSlot.Head] = ItemStack.Of(ItemId.PlatinumHelmet, 1);
            eq[(int)EquipSlot.Torso] = ItemStack.Of(ItemId.KelvarChestplate, 1);
            eq[(int)EquipSlot.Legs] = ItemStack.Of(ItemId.SapphireGreaves, 1);
            eq[(int)EquipSlot.Pack] = new ItemStack { id = (ushort)ItemId.Jetpack, count = 1, wear = 26000 };
            eq[(int)EquipSlot.Watch] = ItemStack.Of(ItemId.Wristwatch, 1);
            gm.Local.Inventory.Add(ItemId.Gasoline, 3);
            gm.Local.Inventory.Add(ItemId.BatteryPack, 1);
            gm.SetInventoryOpen(true);
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "armor-inventory.png"));
            yield return new WaitForSeconds(1f);
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "armor-hud.png"));
            yield return new WaitForSeconds(1f);
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Application.Quit();
        }
    }
}
