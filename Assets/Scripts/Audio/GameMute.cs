using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Mutes all game sound with one key (N, unless the player chose another). It sets AudioListener.volume to 0 and keeps it there, and it does
    /// not save anything, so the Master volume slider in GameSettings is unchanged and the mute ends when the
    /// game closes. GameManager calls Toggle on the key and Enforce every frame.
    /// </summary>
    public static class GameMute
    {
        public static KeyCode Key => Keys.Of(KeyCode.N);   // can be changed in Settings, Controls
        public static bool On { get; private set; }

        public static void Toggle()
        {
            On = !On;
            Apply();
        }

        /// <summary>Keeps the mute in force, even if the Master slider moved it back up.</summary>
        public static void Enforce()
        {
            if (On && AudioListener.volume != 0f) AudioListener.volume = 0f;
        }

        static void Apply() => AudioListener.volume = On ? 0f : GameSettings.MasterVolume;
    }
}
