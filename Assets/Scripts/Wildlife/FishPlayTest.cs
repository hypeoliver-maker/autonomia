using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed class FishPlayTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fishtest") >= 0)
                new GameObject("Fish test").AddComponent<FishPlayTest>();
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("fish-test-temp",12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2);
            gm.SetDevMode(true);
            var p = new Vector3(25.5f,540.42f,6327.5f);
            gm.Player.Teleport(p + Vector3.right*5 + Vector3.up*2);
            yield return new WaitForSeconds(4);
            bool ok = PondFish.Spot(gm.World,25,6327,out var spot);
            foreach (ushort held in new ushort[]{0,(ushort)ItemId.FlintKnife})
            {
                var a = WildAnimal.Spawn(new WildlifeGroup(false,false),p,fish:true);
                a.Hurt(Combat.WeaponDamage(held));
                if (held==0)
                {
                    ok &= a.Health==2;
                    a.Hurt(Combat.WeaponDamage(held));
                }
                ok &= a.Health==0;
            }
            yield return new WaitForSeconds(2);
            var drops = new List<(int id, ItemStack stack, Vector3 pos)>();
            DroppedItems.Near(p,16,drops);
            int found=0;
            foreach (var d in drops)
            {
                if (d.stack.id!=(ushort)ItemId.RawFish) continue;
                Debug.Log($"Fish landed at {d.pos} from {p}");
                ok &= d.pos.y<p.y;
                found+=d.stack.count;
                gm.Player.Teleport(d.pos);
            }
            yield return new WaitForSeconds(1);
            int picked=0;
            foreach (var s in gm.Inventory.Slots)
                if (s.id==(ushort)ItemId.RawFish) picked+=s.count;
            ok &= found==2 && picked==2;
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log($"Fish test passed={ok} found={found} picked={picked}");
            Application.Quit(ok ? 0 : 1);
        }
    }
}
