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
                Mining();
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

        // Stone and wood when mined (Tools/MineSounds/render.js): every one of them must be told apart by ear, so by measuring too.
        static void Mining()
        {
            var stone = Measure(v => SoundLib.Make(SfxMat.Stone, SfxKind.Hit, v)); var stoneBreak = Measure(v => SoundLib.Make(SfxMat.Stone, SfxKind.Break, v));
            var soft = Measure(v => SoundLib.Make(SfxMat.SoftStone, SfxKind.Hit, v)); var softBreak = Measure(v => SoundLib.Make(SfxMat.SoftStone, SfxKind.Break, v));
            var wood = Measure(v => SoundLib.Make(SfxMat.Planks, SfxKind.Hit, v)); var woodBreak = Measure(v => SoundLib.Make(SfxMat.Planks, SfxKind.Break, v));
            var clink = Measure(v => SoundLib.Make(SfxId.Clink, v)); var knock = Measure(v => SoundLib.Make(SfxId.Knock, v));
            Debug.Log($"[Autonomia] mining sounds (pitch, length, loudness): stone {stone} / {stoneBreak}, soft stone {soft} / {softBreak}, wood {wood} / {woodBreak}, clink {clink}, knock {knock}");
            Check(stone.pitch > wood.pitch * 1.6f && soft.pitch > wood.pitch * 1.2f && stone.pitch > soft.pitch * 1.2f, "stone rings higher than soft stone, and that higher than wood");
            Check(stoneBreak.length > stone.length * 2.5f && softBreak.length > soft.length * 2.5f && woodBreak.length > wood.length * 2.5f, "a break lasts clearly longer than a hit");
            Check(stoneBreak.power > stone.power * 1.5f && softBreak.power > soft.power * 1.5f && woodBreak.power > wood.power * 1.5f, "and there is more of it in all");
            Check(clink.rms < stone.rms * .85f && clink.rms < wood.rms * .85f, "the clink of the wrong tool is duller than a hit");
            Check(knock.pitch < wood.pitch * .6f, "a bare hand on rock only knocks");
            Check(Sfx.StruckAs(BlockType.Planks) == SfxMat.Planks && Sfx.StruckAs(BlockType.Log) == SfxMat.Wood && Sfx.StruckAs(BlockType.SoftStone) == SfxMat.SoftStone && Sfx.StruckAs(BlockType.Stone) == SfxMat.Stone
                && Sfx.StruckAs(BlockType.Dirt) == Sfx.MaterialOf(BlockType.Dirt), "every block is struck with its own sound, trees with the chopping sound");
            // The chopping, falling tree and rain sounds stay the ones Oliver knows: 21 files, byte for byte.
            var all = new System.Collections.Generic.List<string>();
            foreach (string f in Directory.GetFiles("Assets/Resources/Sound", "*.*", SearchOption.AllDirectories))
            {
                string n = Path.GetFileName(f), dir = Path.GetFileName(Path.GetDirectoryName(f));
                if ((n.EndsWith(".wav") || n.EndsWith(".ogg") || n.EndsWith(".mp3")) && (dir == "Wood" || n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0)) all.Add(f.Replace('\\', '/'));
            }
            all.Sort(string.CompareOrdinal);
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                foreach (string f in all) { var b = File.ReadAllBytes(f); md5.TransformBlock(b, 0, b.Length, null, 0); }
                md5.TransformFinalBlock(new byte[0], 0, 0);
                string got = BitConverter.ToString(md5.Hash).Replace("-", "").ToLowerInvariant();
                Check(got == "1eecbc2efe9a0a722200876e119c09d4", "chopping and rain are the same files as ever (" + all.Count + " files, " + got + ")");
            }
        }

        struct Heard { public float pitch, length, rms, power; public override string ToString() => $"{pitch:0} Hz {length * 1000f:0} ms {rms:0.000} ({power * 1000f:0.0})"; }

        /// <summary>The middle of its frequencies, how long until nine tenths of it is over, its loudness over the whole clip and all of it added up: the mean of the four variants.</summary>
        static Heard Measure(Func<int, AudioClip> make)
        {
            var h = new Heard();
            for (int v = 0; v < 4; v++)
            {
                var c = make(v); var d = new float[c.samples * c.channels]; c.GetData(d, 0);
                double sum = 0, run = 0; foreach (float s in d) sum += s * s;
                int end = 0; while (end < d.Length && run < sum * .9) { run += d[end] * d[end]; end++; }
                h.length += end / (float)c.frequency / c.channels / 4f; h.rms += (float)Math.Sqrt(sum / d.Length) / 4f; h.power += (float)(sum / c.frequency / c.channels) / 4f;
                int n = Math.Min(d.Length, 6000); double top = 0, all = 0;
                for (double f = 90; f < 9000; f *= 1.06)
                {
                    double re = 0, im = 0, w = 2 * Math.PI * f / c.frequency;
                    for (int i = 0; i < n; i++) { re += d[i] * Math.Cos(w * i); im += d[i] * Math.Sin(w * i); }
                    double power = (re * re + im * im) * f;   // steps grow with the frequency
                    top += power * f; all += power;
                }
                h.pitch += (float)(top / all) / 4f;
            }
            return h;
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
