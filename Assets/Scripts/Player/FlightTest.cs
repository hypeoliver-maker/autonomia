using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of back pack flight in the running game, used when the built game is started with "-flighttest"
    /// (Autonomia.exe -batchmode -nographics -flighttest -logFile log.txt). Opens a throwaway world, puts a pack on the player,
    /// "presses" keys through PlayerController.TestHeld / TestDown and measures how the player moves and what the pack uses up.
    /// </summary>
    public sealed class FlightTest : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-flighttest") >= 0;

        int passed, failed;
        GameManager gm;
        Vector3 spawn;

        void Check(bool ok, string what, string measured)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[FlightTest] " + (ok ? "PASS " : "FAIL ") + what + "   [" + measured + "]");
        }

        PlayerController Player => gm.Player;
        ref ItemStack Pack => ref gm.Local.Equip[(int)EquipSlot.Pack];

        // A fresh start high in the air, nothing pressed.
        IEnumerator Launch(ItemStack pack)
        {
            PlayerController.TestHeld.Clear();
            Pack = pack;
            Player.Health.Heal(PlayerHealth.Max);
            Player.Teleport(new Vector3(spawn.x, spawn.y + 70f, spawn.z));
            yield return new WaitForSeconds(0.15f);
        }

        IEnumerator Tap(KeyCode k)
        {
            PlayerController.TestDown.Add(k);
            yield return null;
            PlayerController.TestDown.Remove(k);
        }

        IEnumerator Start()
        {
            yield return null;
            gm = GameManager.Instance;
            var info = SaveSystem.Create("flighttest-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            PlayerController.TestHeld = new HashSet<KeyCode>();
            PlayerController.TestDown = new HashSet<KeyCode>();
            spawn = Player.transform.position;
            Debug.Log("[FlightTest] world open, player at " + spawn);

            // ---- jetpack: thrust, fuel, momentum -----------------------------------------------------
            int full = Mathf.RoundToInt(PackSettings.JetpackFuelSeconds * 1000f);
            var jetpack = new ItemStack { id = (ushort)ItemId.Jetpack, count = 1, wear = full };
            yield return Launch(jetpack);
            float y0 = Player.transform.position.y;
            PlayerController.TestHeld.Add(KeyCode.Space);
            yield return new WaitForSeconds(0.4f);
            Check(Player.Thrusting && gm.Local.Thrusting, "holding Space in the air with fuel thrusts", "thrusting");
            yield return new WaitForSeconds(1.1f);
            float rose = Player.transform.position.y - y0;
            float burnt = (full - Pack.wear) / 1000f;
            PlayerController.TestHeld.Clear();
            Check(rose > 3f, "the jetpack lifts the player (instead of falling 11 m in 1.5 s)", rose.ToString("0.0") + " m up in 1.5 s");
            Check(burnt > 1.0f && burnt < 2.0f, "it burns about as much fuel as it thrusted", burnt.ToString("0.00") + " s of fuel for 1.5 s");
            yield return new WaitForSeconds(0.3f);
            float fuelIdle = Pack.wear;
            yield return new WaitForSeconds(0.5f);
            Check(Pack.wear == fuelIdle && !Player.Thrusting, "without Space it burns nothing", Packs.FuelSeconds(Pack).ToString("0.0") + " s left");

            // Momentum: let go of W in the air, the jetpack carries on sideways; without a jetpack the player stops at once.
            yield return Launch(jetpack);
            PlayerController.TestHeld.Add(KeyCode.W);
            yield return new WaitForSeconds(1.2f);
            PlayerController.TestHeld.Clear();
            var from = Player.transform.position;
            yield return new WaitForSeconds(0.4f);
            float carried = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(Player.transform.position.x, Player.transform.position.z));
            yield return Launch(default);
            PlayerController.TestHeld.Add(KeyCode.W);
            yield return new WaitForSeconds(1.2f);
            PlayerController.TestHeld.Clear();
            from = Player.transform.position;
            yield return new WaitForSeconds(0.4f);
            float stopped = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(Player.transform.position.x, Player.transform.position.z));
            Check(carried > 1.2f && stopped < 0.3f, "with the jetpack the sideways speed carries on after you let go (momentum); without it you stop at once", carried.ToString("0.0") + " m with, " + stopped.ToString("0.0") + " m without");

            // A hit in the air: the push fades within half a second, jetpack or not. It used to be added again every frame, a hundred blocks far.
            float[] thrown = new float[2];
            for (int i = 0; i < 2; i++)
            {
                yield return Launch(i == 0 ? jetpack : default);
                from = Player.transform.position;
                Player.Knockback(new Vector3(8f, 5f, 0f));
                yield return new WaitForSeconds(1f);
                thrown[i] = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(Player.transform.position.x, Player.transform.position.z));
            }
            Check(thrown[0] > 0.8f && thrown[0] < 3f && Mathf.Abs(thrown[0] - thrown[1]) < 0.6f, "a hit in the air pushes you as far with a jetpack as without", thrown[0].ToString("0.0") + " m with, " + thrown[1].ToString("0.0") + " m without");

            // No fuel: no thrust.
            yield return Launch(new ItemStack { id = (ushort)ItemId.Jetpack, count = 1, wear = 0 });
            y0 = Player.transform.position.y;
            PlayerController.TestHeld.Add(KeyCode.Space);
            yield return new WaitForSeconds(0.7f);
            bool thrustedEmpty = Player.Thrusting;
            PlayerController.TestHeld.Clear();
            Check(!thrustedEmpty && Player.transform.position.y < y0 - 1f, "an empty jetpack does not fly (the player falls)", (Player.transform.position.y - y0).ToString("0.0") + " m");

            // ---- hoverpack: hang still, climb, sink, uses power -----------------------------------------
            var hover = new ItemStack { id = (ushort)ItemId.Hoverpack, count = 1 };
            hover.ChargeWh = ItemInfo.CapacityWh(hover.id);
            float charge0 = hover.ChargeWh;
            yield return Launch(hover);
            yield return Tap(KeyCode.Space);
            yield return new WaitForSeconds(0.2f);
            float hy = Player.transform.position.y;
            yield return new WaitForSeconds(1.0f);
            float drift = Player.transform.position.y - hy;
            float usedWh = charge0 - Pack.ChargeWh;
            Check(Mathf.Abs(drift) < 0.3f && Player.Thrusting, "Space again in the air makes the hoverpack hang still", drift.ToString("0.00") + " m in 1 s");
            Check(usedWh > 0.1f && usedWh < 0.6f, "hovering uses power (1200 W is 0.33 Wh a second)", usedWh.ToString("0.00") + " Wh");
            hy = Player.transform.position.y;
            PlayerController.TestHeld.Add(KeyCode.Space);
            yield return new WaitForSeconds(1.0f);
            PlayerController.TestHeld.Clear();
            float climbed = Player.transform.position.y - hy;
            hy = Player.transform.position.y;
            PlayerController.TestHeld.Add(PlayerController.CrouchKey);
            yield return new WaitForSeconds(1.0f);
            PlayerController.TestHeld.Clear();
            float sank = hy - Player.transform.position.y;
            Check(climbed > 2.5f && sank > 2.5f, "while hovering Space climbs and Left Ctrl sinks", climbed.ToString("0.0") + " m up, " + sank.ToString("0.0") + " m down");
            hy = Player.transform.position.y;
            yield return Tap(KeyCode.Space);
            yield return new WaitForSeconds(0.6f);
            Check(Player.transform.position.y < hy - 0.8f && !Player.Thrusting, "Space again switches it off and the player falls", (Player.transform.position.y - hy).ToString("0.0") + " m");

            var flat = new ItemStack { id = (ushort)ItemId.Hoverpack, count = 1 };
            yield return Launch(flat);
            hy = Player.transform.position.y;
            yield return Tap(KeyCode.Space);
            yield return new WaitForSeconds(0.6f);
            Check(Player.transform.position.y < hy - 0.8f && !Player.Thrusting, "an empty hoverpack does not hover", (Player.transform.position.y - hy).ToString("0.0") + " m");

            // ---- no pack at all: Space in the air does nothing ------------------------------------------
            yield return Launch(default);
            hy = Player.transform.position.y;
            PlayerController.TestHeld.Add(KeyCode.Space);
            yield return new WaitForSeconds(0.6f);
            PlayerController.TestHeld.Clear();
            Check(Player.transform.position.y < hy - 0.8f && !Player.Thrusting, "with no pack Space does nothing in the air", (Player.transform.position.y - hy).ToString("0.0") + " m");

            PlayerController.TestHeld = null;
            PlayerController.TestDown = null;
            Debug.Log("[FlightTest] RESULT " + (failed == 0 ? "OK" : "FAILED") + ": " + passed + " passed, " + failed + " failed");
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[FlightTest] FLIGHTTEST FINISHED");
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
