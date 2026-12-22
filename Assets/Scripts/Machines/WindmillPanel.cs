using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The windmill's screen (the turbine slot itself is drawn by UI/ContainerUI.cs): a wind icon in the middle that tells
    /// more when the mouse is over it, the wind's strength, the power made and how much turbine is left.
    /// </summary>
    public static class WindmillPanel
    {
        // A little picture of wind: three gusts, the outer two curling. One letter is one square.
        static readonly string[] Gusts =
        {
            "..........###.....",
            ".........#...#....",
            ".............#....",
            "############.#....",
            "..................",
            "################..",
            "...............##.",
            "................#.",
            "#########.....##..",
            ".........#........",
            ".....#...#........",
            "......###.........",
        };

        public static string Strength(float wind) =>
            wind < 0.1f ? "Calm" : wind < 0.3f ? "Light breeze" : wind < 0.5f ? "Breeze" : wind < 0.7f ? "Strong wind" : "Gale";

        public static void Draw(BlockEntity m, Rect top)
        {
            var world = VoxelWorld.Instance;
            float wind = Wind.Strength;
            bool fitted = m.Slots[Machines.TurbineSlot].id == (ushort)ItemId.WindTurbine;
            bool loaded = world != null && world.IsLoaded(m.Pos.x / Chunk.S, m.Pos.z / Chunk.S);
            string blocked = loaded ? Machines.WindmillBlocked(world, m.Pos, m.Facing) : null;
            int up = loaded ? Machines.WindmillHeight(world, m.Pos) : 0;
            float output = m.PowerW;

            Text(At(top, 4, 6, 100, 22), "Turbine", 14, Ink, 0, true);
            int left = fitted ? WindmillSettings.TurbineSeconds - m.Slots[Machines.TurbineSlot].wear : 0;
            Text(At(top, 4, 92, 100, 22), fitted ? $"{Mathf.CeilToInt(100f * left / WindmillSettings.TurbineSeconds)}% left" : "Empty", 14, fitted ? Moss : Red, 0, true);

            // The wind icon: hover it for the numbers.
            var icon = At(top, 150, 4, 168, 112);
            Bevel(icon, new Color(0.13f, 0.20f, 0.23f), true);
            var colour = Color.Lerp(new Color(0.55f, 0.68f, 0.72f), new Color(0.75f, 1f, 0.92f), wind);
            float drift = Mathf.Sin(Time.unscaledTime * (1f + 4f * wind)) * (1f + 4f * wind);
            for (int y = 0; y < Gusts.Length; y++)
                for (int x = 0; x < Gusts[y].Length; x++)
                    if (Gusts[y][x] == '#') Fill(At(icon, 17 + x * 7.4f + drift, 14 + y * 7f, 7.4f, 7f), colour);
            if (icon.Contains(Event.current.mousePosition))
            {
                float minutes = output > 0f ? left * WindmillSettings.PeakW / output / 60f : 0f;
                ContainerUI.Hint($"Wind: {Strength(wind)} ({wind:P0})\nOutput: {output:0} of {WindmillSettings.PeakW:0} W\nHeight: {up} blocks up ({Machines.WindmillHeightShare(up):P0}, best at {WindmillSettings.FullHeight})" +
                    (output > 0f && fitted ? $"\nTurbine: about {minutes:0} min left in this wind" : ""));
            }

            Text(At(top, 334, 16, 130, 22), "Power output", 14, Muted, 0);
            Text(At(top, 334, 40, 130, 34), $"{output:0} W", 24, Moss, 0, true);
            Text(At(top, 334, 76, 130, 22), Strength(wind), 14, Ink, 0, true);

            Text(At(top, 4, 126, 110, 20), "Wind", 14, Ink, -1, true);
            Meter(At(top, 110, 128, 354, 14), wind, false);
            Text(At(top, 4, 148, 110, 20), "Power", 14, Ink, -1, true);
            Meter(At(top, 110, 150, 354, 14), output / WindmillSettings.PeakW);

            string state = !fitted ? "Put a wind turbine in the slot" : blocked ?? (up >= WindmillSettings.FullHeight ? "At its best height" :
                $"{up} blocks up: {WindmillSettings.FullHeight} is best");
            Text(At(top, 4, 172, 460, 22), state, 14, !fitted || blocked != null ? Red : Muted, 0);
        }
    }
}
