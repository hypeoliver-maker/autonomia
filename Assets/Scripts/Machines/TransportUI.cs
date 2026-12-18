using UnityEngine;

namespace Autonomia
{
    /// <summary>The small panels of the item pump (its rate), the fluid pump and the tank. Kept short on purpose.</summary>
    public static class TransportUI
    {
        public static bool Handles(BlockType t) => t == BlockType.ItemPump || t == BlockType.FluidPump || t == BlockType.FluidTank;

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
            }
        }
    }
}
