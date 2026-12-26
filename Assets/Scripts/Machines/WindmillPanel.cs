using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The windmill's screen (the turbine slot itself is drawn by UI/MachinePanels.cs): gusts that fill up red with the wind and
    /// drift with it, the power made, and how high the mill stands. Words only when something stops it.
    /// </summary>
    public static class WindmillPanel
    {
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

            float drift = Mathf.Sin(Time.unscaledTime * (1f + 4f * wind)) * (1f + 3f * wind);
            var gusts = MachineFace.Picture(At(top, 100 + drift, 14, 156, 104), PanelArt.Gusts, wind, true);
            if (gusts.Contains(Event.current.mousePosition))
            {
                int left = fitted ? WindmillSettings.TurbineSeconds - m.Slots[Machines.TurbineSlot].wear : 0;
                float minutes = output > 0f ? left * WindmillSettings.PeakW / output / 60f : 0f;
                ContainerUI.Hint(Strength(wind) + (output > 0f && fitted ? $"\nThe turbine lasts about {minutes:0} min in this wind" : ""));
            }
            MachineFace.Output(At(top, 280, 26, 176, 92), output, WindmillSettings.PeakW);

            // How high it stands: more wind up there.
            var height = At(top, 100, 142, 356, 22);
            Fill(At(top, 107, 146, 2, 14), Muted);
            for (int i = 0; i < 4; i++) Fill(At(top, 108 - i, 146 + i, 2 * i, 1), Muted);
            MachineFace.Bar(At(top, 124, 148, 246, 10), up / (float)WindmillSettings.FullHeight);
            Text(At(top, 378, 142, 78, 22), $"{up} / {WindmillSettings.FullHeight}", 15, Ink, 1, true);
            if (height.Contains(Event.current.mousePosition)) ContainerUI.Hint($"{up} blocks up, the wind is best at {WindmillSettings.FullHeight}");
            if (blocked != null) TextToFit(At(top, 4, 170, 460, 22), blocked, 14, Red, 0, true);
        }
    }
}
