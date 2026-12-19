using UnityEngine;

namespace Autonomia
{
    /// <summary>The small panels of the item pump (its rate), the fluid pump and the tank. Kept short on purpose.</summary>
    public static class TransportUI
    {
        public static bool Handles(BlockType t) => t == BlockType.ItemPump || t == BlockType.FluidPump || t == BlockType.FluidTank ||
                                                   t == BlockType.GroundPump || t == BlockType.Refinery;

        static string Fluid(BlockType f) => f == BlockType.Air ? "Empty" : ItemInfo.Name((ushort)f);

        static string Litres(float l) => Mathf.RoundToInt(l).ToString("N0");

        static void Bar(Rect r, float fraction, Color c)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static Color FluidColour(BlockType f) =>
            f == BlockType.Oil ? new Color(0.25f, 0.22f, 0.30f) : f == BlockType.Lava ? new Color(1f, 0.45f, 0.1f) : new Color(0.3f, 0.6f, 0.9f);

        /// <summary>Draws the panel for m inside area (below the title).</summary>
        public static void Draw(BlockEntity m, Rect area, float s, GUIStyle text)
        {
            float row = 34f * s, x = area.x + area.width / 2f - 230f * s;
            switch (m.Type)
            {
                case BlockType.ItemPump:
                {
                    float interval = Machines.PumpInterval(m);
                    int i = System.Array.IndexOf(Machines.PumpIntervals, interval);
                    if (i < 0) i = System.Array.IndexOf(Machines.PumpIntervals, Machines.DefaultPumpInterval);
                    var y = area.y + 14f * s;
                    if (UiKit.Button(new Rect(x, y, 44f * s, row), "<", i > 0)) i--;
                    GUI.Label(new Rect(x + 54f * s, y + 6f * s, 190f * s, row), $"<b>1 item / {interval:0.#} s</b>", text);
                    if (UiKit.Button(new Rect(x + 250f * s, y, 44f * s, row), ">", i < Machines.PumpIntervals.Length - 1)) i++;
                    m.Interval = Machines.PumpIntervals[Mathf.Clamp(i, 0, Machines.PumpIntervals.Length - 1)];
                    GUI.Label(new Rect(x + 320f * s, y + 6f * s, 140f * s, row), $"{Machines.ItemPumpW(m.Interval):0} W", text);
                    Bar(new Rect(x, y + row + 12f * s, 460f * s, 8f * s), m.Progress / Machines.PumpInterval(m), new Color(0.55f, 0.8f, 0.9f));
                    break;
                }
                case BlockType.FluidPump:
                {
                    var y = area.y + 14f * s;
                    GUI.Label(new Rect(x, y, 460f * s, row), $"<b>{Machines.FluidPumpLps:0} L/s</b>    {Machines.FluidPumpW:0} W" +
                        (m.FluidAmount > 0f ? $"    {Fluid(m.Fluid)} {Litres(m.FluidAmount)} L" : ""), text);
                    break;
                }
                case BlockType.FluidTank:
                {
                    var y = area.y + 10f * s;
                    GUI.Label(new Rect(x, y, 460f * s, row), $"<b>{Fluid(m.Fluid)}</b>    {Litres(m.FluidAmount)} / {Litres(Machines.TankLitres)} L", text);
                    Bar(new Rect(x, y + row + 4f * s, 460f * s, 16f * s), m.FluidAmount / Machines.TankLitres, FluidColour(m.Fluid));
                    break;
                }
                case BlockType.GroundPump:
                {
                    // Tier 2 pump (Machines/GroundPump.cs): what it found below, how far its pipe has got, what it pumped.
                    var y = area.y + 6f * s;
                    var info = Machines.Instance != null ? Machines.Instance.PumpStatus(m.Pos) : null;
                    string found = info == null || info.LiquidDepth < 0
                        ? $"No liquid within {Tier2Settings.PumpDepth} blocks below"
                        : $"{Fluid(info.Liquid)} {info.LiquidDepth} blocks down";
                    string pipe = info == null ? "" : info.Blocked ?? (info.Reached ? "Pipe in the liquid" : info.LiquidDepth >= 0 ? "Laying pipe" : "");
                    GUI.Label(new Rect(x, y, 460f * s, row), $"<b>{found}</b>", text);
                    GUI.Label(new Rect(x, y + row, 460f * s, row), $"Pipe {info?.Pipe ?? 0} blocks    {pipe}", text);
                    GUI.Label(new Rect(x, y + 2 * row, 460f * s, row), $"{Tier2Settings.PumpLps:0} L/s    {Tier2Settings.PumpW:0} W    pumped {Litres(info?.Pumped ?? 0f)} L" +
                        (m.Running ? "    running" : ""), text);
                    break;
                }
                case BlockType.Refinery:
                {
                    var y = area.y + 10f * s;
                    GUI.Label(new Rect(x, y, 460f * s, row), $"<b>{Fluid(m.Fluid)}</b>    {Litres(m.FluidAmount)} / {Litres(Tier2Settings.RefineryLitres)} L    (does nothing yet)", text);
                    Bar(new Rect(x, y + row + 4f * s, 460f * s, 16f * s), m.FluidAmount / Tier2Settings.RefineryLitres, FluidColour(BlockType.Oil));
                    break;
                }
            }
        }
    }
}
