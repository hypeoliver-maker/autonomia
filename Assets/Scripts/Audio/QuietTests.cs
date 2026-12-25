using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Every automatic check and picture run is silent, whichever it is: it holds the loudness of the game at 0 while the game was started
    /// without a window or with a switch such as -horntest, -mptest or -menushot. The player's saved volume is never changed (CLAUDE.md, "Test quietly").
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class QuietTests : MonoBehaviour
    {
        static bool Testing()
        {
            if (Application.isBatchMode) return true;
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a.StartsWith("-") && (a.EndsWith("test") || a.EndsWith("shot") || a.EndsWith("shots") || a == "-wildcount")) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (!Testing()) return;
            AudioListener.volume = 0f;
            DontDestroyOnLoad(new GameObject("Quiet tests").AddComponent<QuietTests>().gameObject);
            Debug.Log("[Quiet] this is a test run: no sound");
        }

        // The settings set the loudness again when they load and when the window gets the focus back.
        void Update() { AudioListener.volume = 0f; }
        void LateUpdate() { AudioListener.volume = 0f; }
        void OnApplicationFocus(bool front) { AudioListener.volume = 0f; }
    }
}
