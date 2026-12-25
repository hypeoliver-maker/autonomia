using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Checks that the music follows the player and fades: Autonomia.exe -batchmode -musictest -logFile log.txt</summary>
    public sealed class MusicTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-musictest") >= 0) new GameObject("Music test").AddComponent<MusicTest>();
        }

        int failed;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log("[Music] " + (ok ? "PASS " : "FAIL ") + what); }

        GameManager gm;
        MusicPlayer mp;
        Vector3 hold;
        void LateUpdate() { if (gm != null && gm.InGame && hold != Vector3.zero) gm.Player.Teleport(hold); }

        /// <summary>Goes somewhere and watches the change from the first sign of the new song to the end of the old one.</summary>
        IEnumerator Travel(MusicArea from, MusicArea to, Vector3 at)
        {
            hold = at;
            float started = -1f, t0 = Time.unscaledTime, both = 0f, lastOld = mp.Level(from), jump = 0f, lowest = 9f;
            while (Time.unscaledTime - t0 < 12f)
            {
                yield return null;
                float o = mp.Level(from), n = mp.Level(to);
                if (n > 0f && started < 0f) started = Time.unscaledTime;
                if (o > 0f && n > 0f) { both += Time.unscaledDeltaTime; lowest = Mathf.Min(lowest, Mathf.Pow(Mathf.Sin(o * Mathf.PI / 2f), 2f) + Mathf.Pow(Mathf.Sin(n * Mathf.PI / 2f), 2f)); }
                jump = Mathf.Max(jump, Mathf.Abs(o - lastOld)); lastOld = o;
                if (started > 0f && o <= 0f && n >= 1f) break;
            }
            float took = Time.unscaledTime - started;
            Check(mp.Area == to, $"{from} to {to}: the area is {mp.Area}");
            Check(started > 0f && took > MusicPlayer.FadeSeconds - 0.7f && took < MusicPlayer.FadeSeconds + 2f, $"{from} to {to}: the fade takes {took:0.0} s");
            Check(both > MusicPlayer.FadeSeconds - 1.2f && lowest > 0.9f && jump < 0.1f, $"{from} to {to}: both songs sound for {both:0.0} s, no gap ({lowest:0.00}), biggest step {jump:0.000}");
            yield return new WaitForSecondsRealtime(0.5f);
            Check(!mp.Source(from).isPlaying && mp.Source(to).isPlaying, $"{from} to {to}: only {(mp.Source(to).clip != null ? mp.Source(to).clip.name : "nothing")} plays");
        }

        IEnumerator Start()
        {
            yield return null; yield return null;
            GameSettings.Trial = true; GameSettings.MusicVolume = 0.6f;
            AudioListener.volume = 0f;
            gm = GameManager.Instance; mp = MusicPlayer.Instance;
            Check(mp.Area == MusicArea.None, "no music on the title screen");
            var info = SaveSystem.Create("music-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSecondsRealtime(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            var g = gm.Player.transform.position; int x = Mathf.FloorToInt(g.x), z = Mathf.FloorToInt(g.z);
            int ground = gm.World.Generator.Height(x, z);
            gm.World.Generator.StoneLayers(x, z, out int hardTop, out int softBottom);
            var up = new Vector3(x + .5f, ground + 6f, z + .5f);
            Vector3 Room(int y)
            {
                for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) for (int dy = 0; dy < 5; dy++) gm.World.SetBlock(x + dx, y + dy, z + dz, BlockType.Air);
                return new Vector3(x + .5f, y + .1f, z + .5f);
            }
            hold = up;
            yield return new WaitForSecondsRealtime(7f);
            Check(mp.Area == MusicArea.Above && mp.Level(MusicArea.Above) >= 1f && mp.Source(MusicArea.Above).isPlaying, "above ground has its own music");
            Check(mp.Source(MusicArea.Above).volume > 0.3f, $"and it can be heard ({mp.Source(MusicArea.Above).volume:0.00})");

            yield return Travel(MusicArea.Above, MusicArea.Tier1, Room(softBottom + 25));
            float at = mp.Source(MusicArea.Above).time; string song = mp.Source(MusicArea.Above).clip.name;
            yield return Travel(MusicArea.Tier1, MusicArea.Above, up);
            Check(mp.Source(MusicArea.Above).clip.name == song && mp.Source(MusicArea.Above).time > at, $"coming back soon, {song} goes on where it was ({at:0} s, now {mp.Source(MusicArea.Above).time:0} s)");
            yield return Travel(MusicArea.Above, MusicArea.Tier1, Room(softBottom + 25));
            yield return Travel(MusicArea.Tier1, MusicArea.Tier2, Room(softBottom - 25));
            yield return Travel(MusicArea.Tier2, MusicArea.Tier3, Room(hardTop - 25));
            yield return Travel(MusicArea.Tier3, MusicArea.Tier2, Room(hardTop + 25));

            // Along a border: three blocks up and down must not change anything.
            bool still = true; float end = Time.unscaledTime + 8f; Room(hardTop - 3); Room(hardTop + 1);
            while (Time.unscaledTime < end) { hold = new Vector3(x + .5f, hardTop + (Mathf.Repeat(Time.unscaledTime, 4f) < 2f ? 3f : -3f), z + .5f); still &= mp.Area == MusicArea.Tier2; yield return null; }
            Check(still, "digging along a border keeps the same music");

            // The end of a song: a pause, then the other song of the area.
            hold = Room(hardTop + 25);
            var src = mp.Source(MusicArea.Tier2); song = src.clip.name;
            src.time = src.clip.length - 1.5f;
            yield return new WaitForSecondsRealtime(4f);
            Check(!src.isPlaying, "a pause after the song");
            float t = Time.unscaledTime; while (!src.isPlaying && Time.unscaledTime - t < 30f) yield return null;
            Check(src.isPlaying && src.clip.name != song, $"then the other song ({song}, {src.clip.name}) after {Time.unscaledTime - t + 2.5f:0} s");

            GameSettings.MusicVolume = 0f; yield return null; yield return null;
            Check(src.volume == 0f, "the volume slider turns it off");
            GameSettings.MusicVolume = 0.6f;
            hold = Vector3.zero;
            gm.ExitToTitle();
            yield return new WaitForSecondsRealtime(7f);
            bool quiet = true; for (int i = 0; i < 4; i++) quiet &= !mp.Source((MusicArea)i).isPlaying;
            Check(quiet && mp.Area == MusicArea.None, "it fades away on the title screen");
            SaveSystem.Delete(info);
            Debug.Log("[Music] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
