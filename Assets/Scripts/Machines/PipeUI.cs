using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The panels of the item pump and the tier 2 pipes (Pipes update, 22 Dec 2026): the pump's switch, speed and turn button,
    /// the valve pipe's flow direction, the sorting pipe's filters for each side, the teleport pipes' number. Every change is a
    /// UiOp (UiOpKind.PipeSetting), so a joined friend's click goes through the host like any other panel.
    /// </summary>
    internal static class PipeUI
    {
        static int sortSide;            // the side whose filter the sorting pipe panel shows
        static string typed = "";       // digits typed for a teleport number, applied with Enter
        static Vector3Int typedFor = new Vector3Int(int.MinValue, 0, 0);

        static void Set(int what, int arg, float value = 0f) =>
            ContainerOps.Run(new UiOp { Kind = UiOpKind.PipeSetting, Index = what, Extra = arg, Value = value });

        static string Facing(Vector3Int f)
        {
            int i = Machines.SideIndex(f);
            return i < 0 ? "every side" : Machines.SideNames[i];
        }

        // ---- item pump -------------------------------------------------------------------------------

        public static void Pump(BlockEntity m, Rect area)
        {
            bool on = m.Mode == 0;
            if (Button(At(area, 10, 2, 112, 36), on ? "On" : "Off", on, true, 16)) Set(Machines.PipeMode, on ? 1 : 0);
            var rates = Machines.PumpIntervals;
            int i = System.Array.IndexOf(rates, Machines.PumpInterval(m));
            if (i < 0) i = System.Array.IndexOf(rates, Machines.DefaultPumpInterval);
            int was = i;
            if (Button(At(area, 10, 68, 42, 34), "<", false, i > 0)) i--;
            if (Button(At(area, 248, 68, 42, 34), ">", false, i < rates.Length - 1)) i++;
            if (i != was) ContainerOps.Run(new UiOp { Kind = UiOpKind.PumpInterval, Value = rates[Mathf.Clamp(i, 0, rates.Length - 1)] });
            Text(At(area, 54, 68, 192, 34), $"1 item / {Machines.PumpInterval(m):0.##} s", 16, Ink, 0, true);
            MachineFace.Picture(At(area, 10, 112, 280, 62), PanelArt.Arrow, on && m.Running ? m.Progress / Machines.PumpInterval(m) : 0f, m.Running);
            // The front is where the items go out; it takes from the other sides.
            Text(At(area, 300, 2, 168, 22), "Front", 14, Ink, 0, true);
            if (Button(At(area, 306, 26, 156, 36), Facing(m.Facing), false, true, 16)) Set(Machines.PipeTurn, 0);
            if (At(area, 300, 2, 168, 62).Contains(Event.current.mousePosition)) ContainerUI.Hint("It sends out of the front and takes from the other sides\nNo front: it uses every side");
        }

        // ---- valve pipe ------------------------------------------------------------------------------

        public static void Valve(BlockEntity m, Rect area)
        {
            Text(At(area, 10, 4, 448, 30), m.Facing == Vector3Int.zero ? "Items pass either way" : $"Items flow {Facing(m.Facing)}", 20, Ink, -1, true);
            if (Button(At(area, 10, 46, 200, 40), "Turn", false, true, 17)) Set(Machines.PipeTurn, 0);
            if (At(area, 10, 4, 448, 84).Contains(Event.current.mousePosition)) ContainerUI.Hint("In at the back, out at the front, never the other way");
        }

        // ---- sorting pipe ----------------------------------------------------------------------------

        public static void Sorting(BlockEntity m, Rect area, ItemStack held)
        {
            for (int s = 0; s < 6; s++)
            {
                int count = 0;
                if (m.Filter != null) for (int k = 0; k < Machines.FilterSlots; k++) if (m.Filter[s * Machines.FilterSlots + k] != 0) count++;
                if (Button(At(area, 3 + s * 77, 0, 72, 30), count > 0 ? $"{Machines.SideNames[s]} {count}" : Machines.SideNames[s], s == sortSide, true, 13)) sortSide = s;
            }
            Text(At(area, 10, 36, 448, 22), $"Out to the {Machines.SideNames[sortSide]}", 14, Ink, -1, true);
            for (int k = 0; k < Machines.FilterSlots; k++)
            {
                int index = sortSide * Machines.FilterSlots + k;
                int id = m.Filter != null && index < m.Filter.Length ? m.Filter[index] : 0;
                var cell = At(area, 3 + k * 52, 62, 48, 48);
                if (Button(cell, "", id != 0))
                    Set(Machines.PipeFilter, index, held.IsEmpty ? 0 : held.id);   // an item in hand sets it, an empty hand clears it
                if (id != 0) Icon(Inset(cell, 7), (ushort)id);
            }
            if (At(area, 3, 36, 466, 76).Contains(Event.current.mousePosition)) ContainerUI.Hint("Click with an item in your hand to let it out here, with an empty hand to clear\nA side with no items takes what no other side wants");
        }

        // ---- teleport pipes --------------------------------------------------------------------------

        public static void Teleport(BlockEntity m, Rect area)
        {
            var machines = Machines.Instance;
            bool power = m.Type == BlockType.TeleportCable;
            Text(At(area, 10, 0, 200, 22), power ? "Power number" : "Item number", 14, Ink, -1, true);
            Text(At(area, 10, 22, 170, 52), m.Channel > 0 ? m.Channel.ToString() : "none", 34, m.Channel > 0 ? Ink : Muted, 0, true);
            int[] steps = { -10, -1, 1, 10 };
            for (int i = 0; i < steps.Length; i++)
            {
                int next = Mathf.Clamp(m.Channel + steps[i], 0, Machines.MaxChannel);
                if (Button(At(area, 190 + i * 66, 28, 62, 40), steps[i] > 0 ? "+" + steps[i] : steps[i].ToString(), false, next != m.Channel, 16)) Set(Machines.PipeChannel, next);
            }
            // Typing a number: digits, then Enter.
            if (typedFor != m.Pos) { typedFor = m.Pos; typed = ""; }
            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Backspace && typed.Length > 0) { typed = typed.Substring(0, typed.Length - 1); e.Use(); }
                else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && typed.Length > 0)
                {
                    Set(Machines.PipeChannel, Mathf.Clamp(int.Parse(typed), 0, Machines.MaxChannel));
                    typed = "";
                    e.Use();
                }
                else if (e.character >= '0' && e.character <= '9' && typed.Length < 3) { typed += e.character; e.Use(); }
            }
            Text(At(area, 190, 76, 264, 24), typed.Length > 0 ? $"{typed}   (Enter)" : "", 13, typed.Length > 0 ? Ink : Muted, -1, typed.Length > 0);
            string status;
            if (m.Channel <= 0) status = "Two with the same number are joined";
            else
            {
                var other = Net.IsClient ? null : machines?.PartnerOf(m);
                bool linked = machines != null && machines.Linked(m);
                status = linked ? (other != null ? $"Joined, {Mathf.RoundToInt(Vector3.Distance(m.Pos, other.Pos))} blocks away" : "Joined")
                                : "Waiting for the other one";
            }
            Text(At(area, 10, 104, 448, 40), status, 14, machines != null && m.Channel > 0 && machines.Linked(m) ? Moss : Muted, -1, true);
        }
    }
}
