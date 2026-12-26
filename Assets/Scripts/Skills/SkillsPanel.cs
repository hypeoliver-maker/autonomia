using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The Skills button at the top of the inventory opens this, where the character and hand crafting otherwise are: six names and six
    /// levels, each with a bar for how far it is to the next. On purpose it says nothing about what a skill does or how to raise it
    /// (Oliver: the player has to find out).
    /// </summary>
    public static class SkillsPanel
    {
        public static bool Open;

        public static string Name(Skill s) => s.ToString();

        /// <summary>Two columns of three, in the upper part of the inventory window.</summary>
        public static void Draw(GameManager gm, Rect top)
        {
            const float w = 222, row = 58, high = 46;
            float x0 = (top.width / Scale - 2 * w - 16) / 2, y0 = (top.height / Scale - 3 * row + row - high) / 2;
            for (int i = 0; i < SkillSet.Count; i++)
            {
                var r = At(top, x0 + i / 3 * (w + 16), y0 + i % 3 * row, w, high);
                Glass.Box(r, Paper, 6 * Scale);
                GUI.color = Cyan;
                GUI.DrawTexture(At(r, 13, 11, 24, 24), Glyph((Skill)i));
                GUI.color = Color.white;
                Text(At(r, 50, 0, 110, high - 8), Name((Skill)i), 16, Ink, -1, true);
                Text(At(r, 158, 0, 50, high - 8), gm.Local.Skills.Level((Skill)i).ToString(), 22, Ink, 1, true);
                var bar = At(r, 50, high - 11, w - 62, 5);
                Glass.Box(bar, new Color(0f, 0.05f, 0.10f, 0.66f), bar.height / 2f);
                float done = gm.Local.Skills.Progress((Skill)i);
                if (done > 0f) Glass.Box(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * done), bar.height), Cyan, bar.height / 2f);
            }
        }

        // ---- the small pictures ------------------------------------------------------------------------------------

        static readonly string[][] Shapes =
        {
            new[] { "..........##", ".........###", "........###.", ".......###..", "......###...", ".#...###....", ".##.###.....", "..####......", "...##.......", "..####......", "###..##.....", "##.........." },   // a sword
            new[] { "......###...", ".....###....", "....###.....", "...###......", "..########..", ".########...", "....####....", "....###.....", "...###......", "...##.......", "..##........", "..#........." },   // a bolt of energy
            new[] { "....#####...", "....#####...", "....#####...", "##..#####...", "....#####...", "....######..", "###.########", "....########", "....########", "............", "##..########", "............" },   // a boot on the move
            new[] { "............", "............", "............", "............", "##........##", ".##......##.", "..########..", "....####....", ".#.......#..", "..#.#..#....", "....#..#....", "............" },   // a closed eye
            new[] { "..######....", "...#######..", ".......####.", "......#####.", ".....###.###", "....###..###", "...###....##", "..###.....##", ".###......#.", "###.........", "##..........", "............" },   // a pickaxe
            new[] { ".....##.....", ".....##.....", "..#..##..#..", "..##.##.##..", "...######...", "..#..##..#..", "..##.##.##..", "...######...", ".....##.....", ".....##.....", ".....##.....", ".....##....." },   // an ear of wheat
        };
        static readonly Texture2D[] glyphs = new Texture2D[Shapes.Length];

        public static Texture2D Glyph(Skill s)
        {
            ref var tex = ref glyphs[(int)s];
            if (tex != null) return tex;
            const int n = 12;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) tex.SetPixel(x, n - 1 - y, Shapes[(int)s][y][x] == '#' ? Color.white : Color.clear);
            tex.Apply();
            return tex;
        }
    }
}
