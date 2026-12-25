using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>How much a drill takes out at once. Every kind of drill has the same modes.</summary>
    public enum DrillMode { Single, Wide3x3, Tunnel3x4, Vein }   // Vein: only the power claw (DeepDark/PowerSuit.cs)

    /// <summary>
    /// The drill's mode (press R while holding a drill): 1 x 1 is one block, 3 x 3 takes a square of nine
    /// blocks out of the wall (for strip mining), and 3 x 4 digs a tunnel 3 wide and 4 deep (12 blocks).
    /// The bigger modes take longer and cost much more power. The mode is remembered between games.
    /// </summary>
    public static class DrillModes
    {
        public static DrillMode Current = (DrillMode)Mathf.Clamp(PlayerPrefs.GetInt("Autonomia.DrillMode", 0), 0, 3);

        /// <summary>Power per block compared with a single block: bigger modes burn more per block.</summary>
        const float Wide3x3Power = 1.5f, Tunnel3x4Power = 1.25f, VeinPower = 1.25f;
        /// <summary>How much longer the whole job takes than breaking one block.</summary>
        const float Wide3x3Time = 1.6f, Tunnel3x4Time = 2.0f, VeinTime = 0.15f;   // the vein: this much for every block after the first

        public static bool IsDrill(ushort id) =>
            id == (ushort)ItemId.BasicDrill || id == (ushort)ItemId.IndustrialDrill || id == (ushort)ItemId.VoltiteDrill || id == (ushort)ItemId.DiamondDrill || id == (ushort)ItemId.QuantumDrill || PowerSuit.IsClaw(id);

        /// <summary>Can this drill dig in this mode? The power claw only in the modes that are built into it.</summary>
        static bool Has(ItemStack held, DrillMode m) => PowerSuit.IsClaw(held.id) ? PowerSuit.Allows(held, m) : m != DrillMode.Vein;

        /// <summary>The mode this thing in hand digs in now.</summary>
        public static DrillMode For(ItemStack held) => IsDrill(held.id) && Has(held, Current) ? Current : DrillMode.Single;

        /// <summary>The next mode this drill has (key R).</summary>
        public static void Cycle(ItemStack held)
        {
            Current = For(held);
            do Current = (DrillMode)(((int)Current + 1) % 4); while (!Has(held, Current));
            PlayerPrefs.SetInt("Autonomia.DrillMode", (int)Current);
        }

        public static string Name(DrillMode m) => m == DrillMode.Single ? "1 x 1" : m == DrillMode.Wide3x3 ? "3 x 3" : m == DrillMode.Vein ? "vein" : "3 x 4 tunnel";

        public static string Describe(DrillMode m) =>
            m == DrillMode.Single ? "1 block" : m == DrillMode.Vein ? "all the ore that hangs together" : m == DrillMode.Wide3x3 ? "9 blocks, uses much more power" : "12 blocks, 3 wide and 4 deep, uses much more power";

        public static float PowerFactor(DrillMode m) => m == DrillMode.Wide3x3 ? Wide3x3Power : m == DrillMode.Tunnel3x4 ? Tunnel3x4Power : m == DrillMode.Vein ? VeinPower : 1f;

        public static float TimeFactor(DrillMode m, int blocks = 1) => m == DrillMode.Wide3x3 ? Wide3x3Time : m == DrillMode.Tunnel3x4 ? Tunnel3x4Time : m == DrillMode.Vein ? 1f + VeinTime * (blocks - 1) : 1f;

        /// <summary>
        /// The blocks of the mode, the one you aim at first. 'normal' points out of the face you hit (so the
        /// tunnel goes the other way, into the wall); 'look' is where the player faces (used when digging
        /// straight up or down, to pick which way the width runs).
        /// </summary>
        public static void Cells(Vector3Int target, Vector3Int normal, Vector3 look, DrillMode mode, List<Vector3Int> into)
        {
            into.Clear();
            into.Add(target);
            if (mode == DrillMode.Single || mode == DrillMode.Vein) return;
            if (normal == Vector3Int.zero)   // eye inside a block: use the way you look
            {
                int ax = Mathf.Abs(look.x) > Mathf.Abs(look.y) ? (Mathf.Abs(look.x) > Mathf.Abs(look.z) ? 0 : 2) : (Mathf.Abs(look.y) > Mathf.Abs(look.z) ? 1 : 2);
                normal = new Vector3Int(ax == 0 ? -(int)Mathf.Sign(look.x) : 0, ax == 1 ? -(int)Mathf.Sign(look.y) : 0, ax == 2 ? -(int)Mathf.Sign(look.z) : 0);
            }
            bool vertical = normal.y != 0;
            Vector3Int u, v;   // the two sideways directions of the face
            if (vertical)
            {
                bool alongX = Mathf.Abs(look.x) > Mathf.Abs(look.z);
                u = alongX ? Vector3Int.forward : Vector3Int.right;   // width runs across where you look
                v = alongX ? Vector3Int.right : Vector3Int.forward;
            }
            else
            {
                u = normal.x != 0 ? Vector3Int.forward : Vector3Int.right;
                v = Vector3Int.up;
            }

            if (mode == DrillMode.Wide3x3)
            {
                for (int b = -1; b <= 1; b++)
                    for (int a = -1; a <= 1; a++)
                        if (a != 0 || b != 0) into.Add(target + u * a + v * b);
            }
            else
            {
                for (int d = 0; d < 4; d++)
                    for (int a = -1; a <= 1; a++)
                        if (a != 0 || d != 0) into.Add(target + u * a - normal * d);
            }
        }
    }
}
