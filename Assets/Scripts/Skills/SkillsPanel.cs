using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The Skills button at the top of the inventory opens this, where the character otherwise is: six names and six
    /// levels. On purpose it says nothing about what a skill does or how to raise it (Oliver: the player has to find out).
    /// </summary>
    public static class SkillsPanel
    {
        public static bool Open;

        public static string Name(Skill s) => s.ToString();

        public static void Draw(GameManager gm, Rect at)
        {
            const float top = 72, row = 52;
            var r = At(at, 0, 0, 240, top + SkillSet.Count * row + 14);
            Panel(r, Hex(0xbcc9ce), Hex(0x6985a2));
            Fill(At(r, 8, 10, 224, 48), Hex(0x32484e));
            Text(At(r, 18, 10, 204, 48), "Skills", 21, Ivory, -1, true);
            for (int i = 0; i < SkillSet.Count; i++)
            {
                float y = top + i * row;
                if (i > 0) Fill(At(r, 18, y - 1, 204, 1), Shadow);
                GUI.color = Ink;
                GUI.DrawTexture(At(r, 20, y + 13, 24, 24), Glyph((Skill)i));
                GUI.color = Color.white;
                Text(At(r, 56, y, 116, row), Name((Skill)i), 16, Ink, -1, true);
                Text(At(r, 166, y, 54, row), gm.Local.Skills.Level((Skill)i).ToString(), 22, Ink, 1, true);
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
