using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Checks wind, echo and cave sounds in the running game: Autonomia.exe -batchmode -nographics -ambiencetest -logFile log.txt</summary>
    public sealed class AmbienceTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ambiencetest") >= 0) new GameObject("Ambience test").AddComponent<AmbienceTest>();
        }

        int failed;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log("[Ambience] " + (ok ? "PASS " : "FAIL ") + what); }

        IEnumerator Start()
        {
            yield return null; yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("ambience-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            var weather = FindAnyObjectByType<WeatherSystem>();
            var at = gm.Player.transform.position + Vector3.up * 30f;
            gm.Player.Teleport(at);
            weather.Set(WeatherSystem.Kind.Clear);
            // Quietest and windiest moments of clear weather, and a storm.
            float low = 9f, high = 0f, lowS = 0f, highS = 0f;
            for (float t = 0; t < 2400f; t += 10f) { float w = Wind.Spell(t); if (w < low) { low = w; lowS = t; } if (w > high) { high = w; highS = t; } }
            Check(high > low * 2f, $"clear weather has calm ({low:0.00}) and windy ({high:0.00}) spells");
            float quiet = 0f, loud = 0f;
            foreach (bool windy in new[] { false, true })
            {
                float sum = 0f; int n = 0;
                float until = Time.time + 9f;
                while (Time.time < until) { SharedClock.Seconds = (windy ? highS : lowS) + (Time.time % 3f); gm.Player.Teleport(at); if (until - Time.time < 3f) { sum += Ambience.WindVolume; n++; } yield return null; }
                if (windy) loud = sum / n; else quiet = sum / n;
            }
            Check(loud > quiet + 0.08f, $"a windy spell is louder ({loud:0.00}) than a calm one ({quiet:0.00})");
            weather.Set(WeatherSystem.Kind.Storm);
            float storm = 0f; float end = Time.time + 14f;
            while (Time.time < end) { gm.Player.Teleport(at); storm = Mathf.Max(storm, Ambience.WindVolume); yield return null; }
            Check(storm > 0.3f, $"a storm is heard ({storm:0.00})");
            Check(Ambience.Cave < 0.05f, $"no echo outside ({Ambience.Cave:0.00})");

            // A room under the ground.
            var g = gm.Player.transform.position; int x = Mathf.FloorToInt(g.x), z = Mathf.FloorToInt(g.z), y = gm.World.Generator.Sample(x, z).Ground - 40;
            for (int dx = -8; dx <= 8; dx++) for (int dz = -8; dz <= 8; dz++) for (int dy = 0; dy < 6; dy++) gm.World.SetBlock(x + dx, y + dy, z + dz, BlockType.Air);
            gm.Player.Teleport(new Vector3(x + .5f, y + .01f, z + .5f));
            Ambience.Drips = Ambience.Stones = 0;
            Time.timeScale = 10f;
            yield return new WaitForSeconds(200f);
            Time.timeScale = 1f;
            Check(Ambience.Cave > 0.95f, $"echo in a cave ({Ambience.Cave:0.00})");
            Check(Ambience.WindVolume < 0.02f, $"no wind in a cave ({Ambience.WindVolume:0.00})");
            Check(Ambience.Drips >= 10 && Ambience.Drips <= 60, $"water drips in 200 seconds: {Ambience.Drips}");
            Check(Ambience.Stones >= 1 && Ambience.Stones <= 8, $"small stone falls in 200 seconds: {Ambience.Stones}");
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[Ambience] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
