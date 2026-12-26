using System;
using System.IO;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Headless checks of the generated sounds and the item book list. A machine cannot listen, so this only
    /// checks what can be measured: no clip is silent, broken (NaN) or clipped, lengths are sane, and the
    /// loops join up. Optional: -wavDir folder writes a few clips as .wav files to listen to by hand.
    /// </summary>
    public static class SoundTests
    {
        static int failures, clips;

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            if (!ok) Debug.Log("[Autonomia] FAIL " + what);
        }

        static void Inspect(AudioClip c, float minSec, float maxSec, float minRms)
        {
            clips++;
            var d = new float[c.samples*c.channels];
            Check(c.GetData(d,0),c.name + " loaded");
            double sum = 0; float peak = 0f; bool bad = false;
            foreach (float v in d) { if (float.IsNaN(v) || float.IsInfinity(v)) bad = true; sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
            float rms = (float)Math.Sqrt(sum / d.Length), sec = c.samples / (float)c.frequency;
            Check(!bad, c.name + " has no NaN");
            Check(peak <= 1.0f && peak > 0.2f, c.name + " peak " + peak.ToString("0.00"));
            Check(rms >= minRms, c.name + " is not silent (rms " + rms.ToString("0.000") + ")");
            Check(sec >= minSec && sec <= maxSec, c.name + " length " + sec.ToString("0.00") + " s");
            if (!bad && Math.Abs(d[0]) > 0.35f) Check(false, c.name + " starts with a jump (" + d[0].ToString("0.00") + ")");
        }

        public static void Run()
        {
            failures = 0; clips = 0;
            try
            {
                foreach (SfxMat m in Enum.GetValues(typeof(SfxMat)))
                    foreach (SfxKind k in Enum.GetValues(typeof(SfxKind)))
                        for (int v = 0; v < 4; v++)
                            Inspect(SoundLib.Make(m, k, v), 0.1f, 0.8f, 0.004f);
                foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                    for (int v = 0; v < 4; v++)
                        Inspect(SoundLib.Make(id, v), 0.1f, id == SfxId.TreeFall ? 3f : 2f, 0.004f);
                for (int v=0;v<4;v++)
                {
                    var storm = SoundLib.Thunder(v);
                    Inspect(storm,7f,10f,.006f);
                    Check(storm.channels == 2,"stereo thunder " + v);
                }
                var rain = SoundLib.Rain();
                Inspect(rain,11f,12f,.01f);
                Check(rain.channels == 2,"stereo rain");
                foreach (SoundLib.LoopKind l in Enum.GetValues(typeof(SoundLib.LoopKind)))
                {
                    var c = SoundLib.MakeLoop(l);
                    Inspect(c, 4.5f, 4.7f, 0.025f);
                    var d = new float[c.samples]; c.GetData(d, 0);
                    // the end must flow into the start: the step across the join is no bigger than a normal step
                    float join = Mathf.Abs(d[0] - d[d.Length - 1]);
                    float typical = 0f; for (int i = 1; i < 2000; i++) typical = Mathf.Max(typical, Mathf.Abs(d[i] - d[i - 1]));
                    Check(join <= typical * 1.6f + 0.02f, l + " loop joins smoothly (join " + join.ToString("0.000") + ", normal " + typical.ToString("0.000") + ")");
                }
                // variants differ
                var a1 = SoundLib.Make(SfxMat.Stone, SfxKind.Hit, 0); var a2 = SoundLib.Make(SfxMat.Stone, SfxKind.Hit, 1);
                var s1 = new float[a1.samples]; var s2 = new float[a2.samples]; a1.GetData(s1, 0); a2.GetData(s2, 0);
                int same = 0; int n = Math.Min(s1.Length, s2.Length); for (int i = 0; i < n; i++) if (Mathf.Abs(s1[i] - s2[i]) < 1e-5f) same++;
                Check(same < n / 2, "two variants of a sound are not identical");
                Debug.Log("[Autonomia] inspected " + clips + " clips");

                string dir = Arg("-wavDir");
                if (dir != null)
                {
                    Directory.CreateDirectory(dir);
                    Wav(dir, "stone_break", SoundLib.Make(SfxMat.Stone, SfxKind.Break, 0));
                    Wav(dir, "stone_hit", SoundLib.Make(SfxMat.Stone, SfxKind.Hit, 0));
                    Wav(dir, "wood_hit", SoundLib.Make(SfxMat.Wood, SfxKind.Hit, 0));
                    Wav(dir, "tree_fall", SoundLib.Make(SfxId.TreeFall, 0));
                    Wav(dir, "pickup", SoundLib.Make(SfxId.Pickup, 0));
                    Wav(dir,"warrior",SoundLib.Make(SfxId.WarriorLaugh,0));
                    Wav(dir,"crossbow",SoundLib.Make(SfxId.CrossbowSnicker,0));
                    Wav(dir,"thunder",SoundLib.Thunder(0));
                    Wav(dir, "furnace_loop", SoundLib.MakeLoop(SoundLib.LoopKind.Furnace));
                    Wav(dir, "generator_loop", SoundLib.MakeLoop(SoundLib.LoopKind.Generator));
                }

                // item book list
                var list = ItemBook.Catalogue();
                Check(list.Count > 60, "item book lists " + list.Count + " entries");
                var names = new System.Collections.Generic.HashSet<string>();
                foreach (var id in list)
                {
                    string nm = ItemInfo.Name(id);
                    Check(!string.IsNullOrEmpty(nm), "entry " + id + " has a name");
                    names.Add(nm);
                }
                Check(names.Count > list.Count * 0.9f, "entries have distinct names (" + names.Count + " of " + list.Count + ")");
                Check(list.Contains((ushort)BlockType.Stone) && list.Contains((ushort)ItemId.IronGear), "book has stone and the iron gear");
                Check(!list.Contains((ushort)BlockType.Air) && !list.Contains((ushort)BlockType.Water), "book skips air and water");
            }
            catch (Exception e) { failures++; Debug.LogError("[Autonomia] sound test crashed: " + e); }
            try { Mute(); } catch (Exception e) { failures++; Debug.LogError("[Autonomia] mute check crashed: " + e); }
            Debug.Log(failures == 0 ? "[Autonomia] SOUND TESTS PASSED" : "[Autonomia] SOUND TESTS FAILED (" + failures + ")");
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        // The mute key (Audio/GameMute.cs): off stays off, on brings the player's own loudness back, and nothing is saved.
        static void Mute()
        {
            float before = AudioListener.volume, saved = GameSettings.MasterVolume;
            GameMute.Toggle();
            Check(GameMute.On && AudioListener.volume == 0f, "the mute key turns all sound off");
            AudioListener.volume = 0.5f; GameMute.Enforce();
            Check(AudioListener.volume == 0f, "it stays off when something else sets the loudness");
            GameMute.Toggle();
            Check(!GameMute.On && AudioListener.volume == saved, "the key again brings the player's own loudness back");
            Check(GameSettings.MasterVolume == saved, "the saved loudness is not touched");
            AudioListener.volume = before;
        }

        static void Wav(string dir, string name, AudioClip c)
        {
            var d = new float[c.samples*c.channels]; c.GetData(d, 0);
            using (var f = new FileStream(Path.Combine(dir, name + ".wav"), FileMode.Create))
            using (var w = new BinaryWriter(f))
            {
                int bytes = d.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency); w.Write(c.frequency * 2*c.channels); w.Write((short)(2*c.channels)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (float v in d) w.Write((short)Mathf.Clamp(v * 32767f, -32768f, 32767f));
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
