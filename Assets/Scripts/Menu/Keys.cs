using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The keys the player chose (Settings, Controls). The game's code keeps asking for the key an action was made for:
    /// Input.GetKeyDown(Keys.Of(KeyCode.E)) is "open the inventory", whatever key that is now.
    /// </summary>
    public static class Keys
    {
        public static readonly (KeyCode made, string name)[] All =
        {
            (KeyCode.W, "Walk forward"), (KeyCode.S, "Walk back"), (KeyCode.A, "Walk left"), (KeyCode.D, "Walk right"),
            (KeyCode.Space, "Jump, swim up"), (KeyCode.LeftShift, "Sprint"), (KeyCode.LeftControl, "Crouch, sneak"),
            (KeyCode.E, "Inventory"), (KeyCode.M, "Map"), (KeyCode.R, "Drill mode"), (KeyCode.H, "Helmet lamp"), (KeyCode.V, "Night vision"), (KeyCode.N, "Sound on and off"),
            (KeyCode.F1, "Dev mode"), (KeyCode.F11, "Fullscreen on and off"),
        };

        static Dictionary<KeyCode, KeyCode> chosen;
        static string Pref(KeyCode made) => "key." + made;

        static void Load()
        {
            chosen = new Dictionary<KeyCode, KeyCode>();
            foreach (var (made, _) in All) chosen[made] = (KeyCode)PlayerPrefs.GetInt(Pref(made), (int)made);
        }

        /// <summary>The key that does now what this one was made for.</summary>
        public static KeyCode Of(KeyCode made)
        {
            if (chosen == null) Load();
            return chosen.TryGetValue(made, out var now) ? now : made;
        }

        /// <summary>Another key for an action. If a second action has that key, the two swap.</summary>
        public static void Set(KeyCode made, KeyCode key)
        {
            var was = Of(made);
            if (key == was) return;
            foreach (var (other, _) in All) if (other != made && Of(other) == key) Store(other, was);
            Store(made, key);
        }

        static void Store(KeyCode made, KeyCode key)
        {
            chosen[made] = key;
            if (key == made) PlayerPrefs.DeleteKey(Pref(made)); else PlayerPrefs.SetInt(Pref(made), (int)key);
        }

        /// <summary>Keys that keep their own job: Esc, the hotbar numbers, the dev mode tools.</summary>
        public static bool Allowed(KeyCode k) => k != KeyCode.None && k != KeyCode.Escape && !(k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) &&
            !(k >= KeyCode.F2 && k <= KeyCode.F10) && k < KeyCode.JoystickButton0 && k != KeyCode.Mouse0 && k != KeyCode.Mouse1;

        public static void ResetAll()
        {
            foreach (var (made, _) in All) PlayerPrefs.DeleteKey(Pref(made));
            chosen = null;
        }

        public static string Name(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.LeftShift: return "Left Shift"; case KeyCode.RightShift: return "Right Shift";
                case KeyCode.LeftControl: return "Left Ctrl"; case KeyCode.RightControl: return "Right Ctrl";
                case KeyCode.LeftAlt: return "Left Alt"; case KeyCode.RightAlt: case KeyCode.AltGr: return "Right Alt";
                case KeyCode.UpArrow: return "Arrow up"; case KeyCode.DownArrow: return "Arrow down"; case KeyCode.LeftArrow: return "Arrow left"; case KeyCode.RightArrow: return "Arrow right";
                case KeyCode.Return: return "Enter"; case KeyCode.CapsLock: return "Caps Lock"; case KeyCode.BackQuote: return "Key left of 1";
                case KeyCode.Mouse2: return "Mouse wheel click"; case KeyCode.Mouse3: return "Mouse button 4"; case KeyCode.Mouse4: return "Mouse button 5";
            }
            string s = k.ToString();
            return s.StartsWith("Alpha") ? s.Substring(5) : s.StartsWith("Keypad") ? "Num " + s.Substring(6) : s;
        }
    }
}
