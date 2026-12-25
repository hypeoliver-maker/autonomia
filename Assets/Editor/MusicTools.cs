using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>Imports the songs so they play from disk instead of filling the memory, and checks them (-executeMethod Autonomia.EditorTools.MusicTools.Run).</summary>
    public sealed class MusicTools : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f;
            importer.defaultSampleSettings = s;
        }

        public static void Run()
        {
            int failures = 0;
            void Check(bool ok, string what) { if (!ok) failures++; Debug.Log("[Autonomia] " + (ok ? "PASS " : "FAIL ") + what); }
            foreach (var n in MusicPlayer.AllSongs)
            {
                var c = Resources.Load<AudioClip>("Music/" + n);
                Check(c != null && c.length > 90f && c.length < 130f && c.channels == 2 && c.loadType == AudioClipLoadType.Streaming, "song " + n + (c != null ? " " + c.length.ToString("0") + " s" : " is missing"));
            }
            // ground 400, soft stone down to 330, hard stone from 150
            MusicArea At(MusicArea now, float y) => MusicPlayer.AreaAt(now, y, 400, 150, 330);
            Check(At(MusicArea.None, 401) == MusicArea.Above && At(MusicArea.None, 380) == MusicArea.Tier1 && At(MusicArea.None, 250) == MusicArea.Tier2 && At(MusicArea.None, 60) == MusicArea.Tier3, "every depth has its area");
            Check(At(MusicArea.Above, 395) == MusicArea.Above && At(MusicArea.Tier1, 395) == MusicArea.Tier1 && At(MusicArea.Tier1, 398) == MusicArea.Above, "a hole or a cellar is still above ground");
            Check(At(MusicArea.Tier1, 328) == MusicArea.Tier1 && At(MusicArea.Tier2, 332) == MusicArea.Tier2 && At(MusicArea.Tier2, 335) == MusicArea.Tier1, "the soft stone border holds on to you");
            Check(At(MusicArea.Tier2, 148) == MusicArea.Tier2 && At(MusicArea.Tier3, 152) == MusicArea.Tier3 && At(MusicArea.Tier3, 155) == MusicArea.Tier2, "the hard stone border holds on to you");
            Debug.Log(failures == 0 ? "[Autonomia] MUSIC TESTS PASSED" : "[Autonomia] MUSIC TESTS FAILED (" + failures + ")");
            if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
