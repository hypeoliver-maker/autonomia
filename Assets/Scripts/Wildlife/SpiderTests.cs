using System.Collections;
using UnityEngine;

namespace Autonomia
{
    // -spidertest runs only in a disposable world. Keep the combat arena away from natural spawns.
    public sealed class SpiderTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spidertest") >= 0)
                new GameObject("Spider tests").AddComponent<SpiderTests>();
        }

        int failed;
        void Check(bool ok,string label)
        {
            if (!ok) failed++;
            Debug.Log("[Spider] " + (ok ? "PASS " : "FAIL ") + label);
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("spidertest-temp",4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2);
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.SetDevMode(false);
            Time.captureDeltaTime = 1f/60;
            var world = gm.World;
            for (int x=4997;x<=5003;x++)
            for (int z=4997;z<=5015;z++)
            {
                world.SetBlock(x,608,z,BlockType.Stone);
                for (int h=1;h<=4;h++) world.SetBlock(x,608+h,z,BlockType.Air);
            }
            var centre = new Vector3(5000.5f,609.001f,5000.5f);
            float hunterSpeed = 0;
            foreach (var kind in new[]{SpiderKind.Hunter,SpiderKind.Weaver})
            {
                gm.Player.Teleport(centre);
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                yield return new WaitForSeconds(1);
                var group = new WildlifeGroup(false,true);
                var start = centre + Vector3.forward*12;
                var a = WildAnimal.Spawn(group,start,kind);
                a.transform.rotation = Quaternion.Euler(0,180,0);
                bool shot = false;
                for (int frame=0;frame<158;frame++)
                {
                    if (frame%10==0) group.Think(world,WorldPlayers.All(),Time.time);
                    a.Tick(world,Time.deltaTime);
                    if (frame==14)
                    {
                        float speed = (start.z-a.transform.position.z)*4;
                        if (kind==SpiderKind.Hunter) hunterSpeed = speed;
                        else Check(speed>0 && hunterSpeed>speed && hunterSpeed<speed*1.25f,"hunter slightly faster");
                    }
                    if (!shot && FindFirstObjectByType<SpiderWeb>() != null) shot = true;
                    yield return null;
                }
                bool web = kind==SpiderKind.Weaver;
                Check(shot==web,kind+" attack type");
                Check((a.transform.position.z-centre.z>6)==web,kind+" attack range");
                Check(gm.Player.Health.Current==PlayerHealth.Max-(web?2:3),kind+" damage");
                Destroy(a.gameObject);
                yield return null;
            }
            Time.captureDeltaTime = 0;
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[Spider] FINISHED failures="+failed);
            Application.Quit(failed==0 ? 0 : 1);
        }
    }
}
