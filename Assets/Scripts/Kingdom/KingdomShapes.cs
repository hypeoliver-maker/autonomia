using static Autonomia.ShapeArt;

namespace Autonomia
{
    /// <summary>The goblin totem's carved body, in the measure of World/MachineShapes.cs (32 to a block, y down): a wooden goblin head with
    /// a heavy brow, hollow eyes that glow, tusks and war paint, the same on all four sides.</summary>
    static class KingdomShapes
    {
        internal static MachineShapes.Quad[] Totem(MachineShapes.Relief r, int kind)
        {
            if (kind == 1) return null;
            if (kind == 0)
            {
                r.Frame(2, 2, 30, 30, 4f, 1.2f, WoodDark);
                foreach (float x in new[] { 4f, 23f }) foreach (float y in new[] { 4f, 23f }) r.Box(x, y, x + 5, y + 5, 0f, 1.6f, Cream);   // four stumps of horn
                return r.Box(12, 12, 20, 20, 0f, 1.4f, Red).Done();
            }
            r.Sink(5, 11, 13, 17, 2.4f, Black, 0.7f); r.Sink(19, 11, 27, 17, 2.4f, Black, 0.7f);
            r.Box(7.4f, 12.6f, 10.6f, 15.4f, -2.2f, -1.2f, Hot, 1f, true).Box(21.4f, 12.6f, 24.6f, 15.4f, -2.2f, -1.2f, Hot, 1f, true);          // eyes
            r.Box(3, 7.4f, 29, 11, 0f, 1.8f, WoodDark).Box(14, 6, 18, 12, 0f, 2.1f, WoodDark);                                                  // brow
            r.Box(13.4f, 12, 18.6f, 19, 0f, 1.9f, Wood).Box(12, 17.4f, 20, 19.6f, 0f, 2.2f, Wood);                                               // nose
            r.Sink(6, 21.4f, 26, 27, 1.8f, Black, 0.7f);
            foreach (float x in new[] { 11.4f, 15f, 18.6f }) r.Box(x, 21.4f, x + 2.2f, 23.6f, -1.6f, 0.2f, Cream);
            r.Box(6.6f, 18.6f, 9.6f, 27, 0f, 2.1f, Cream).Box(22.4f, 18.6f, 25.4f, 27, 0f, 2.1f, Cream);                                         // tusks
            r.Box(1, 1, 31, 4, 0f, 1.2f, Red).Box(1, 28.6f, 31, 31, 0f, 1.2f, WoodDark);
            r.Box(1, 12, 3.4f, 20, 0f, 0.7f, Red).Box(28.6f, 12, 31, 20, 0f, 0.7f, Red);
            return r.Done();
        }
    }
}
