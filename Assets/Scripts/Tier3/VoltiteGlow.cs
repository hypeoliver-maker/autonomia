using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Uncovered Voltite gives off a faint pale blue light (Oliver, 21 Dec 2026: "it should illuminate a little bit, so you
    /// can see it from far"). The block itself is drawn at full brightness (BlockInfo.Glows), so it shows from far away in a
    /// dark tunnel; this adds a small light on the stone around it.
    ///
    /// Voltite never touches cave air, so a block only lights up once it is dug into. Every half second the blocks within
    /// Tier3Settings.GlowSearch of the eye are scanned for Voltite with an open face; the nearest GlowLights of them are
    /// handed to Lighting/LightSystem.cs as point lights. Numbers in Tier3Settings.
    /// </summary>
    public static class VoltiteGlow
    {
        static readonly List<Vector3> found = new List<Vector3>(32);
        static readonly List<(float d, Vector3 p)> sorted = new List<(float, Vector3)>(32);
        static float nextScan;
        static Vector3Int scannedAt = new Vector3Int(int.MinValue, 0, 0);

        public static Color Colour => new Color(0.70f, 0.86f, 1f) * Tier3Settings.GlowStrength;

        /// <summary>The light positions near 'eye' (at most GlowLights, the nearest first).</summary>
        public static List<Vector3> Near(VoxelWorld world, Vector3 eye)
        {
            var here = Vector3Int.FloorToInt(eye);
            if (Time.unscaledTime < nextScan && (here - scannedAt).sqrMagnitude < 9) return found;
            nextScan = Time.unscaledTime + 0.5f;
            scannedAt = here;
            sorted.Clear();
            int r = Tier3Settings.GlowSearch;
            for (int y = Mathf.Max(1, here.y - r); y <= Mathf.Min(Chunk.H - 2, here.y + r); y++)
                for (int z = here.z - r; z <= here.z + r; z++)
                    for (int x = here.x - r; x <= here.x + r; x++)
                    {
                        if (world.GetBlock(x, y, z) != BlockType.Voltite) continue;
                        if (!Open(world, x + 1, y, z) && !Open(world, x - 1, y, z) && !Open(world, x, y + 1, z) &&
                            !Open(world, x, y - 1, z) && !Open(world, x, y, z + 1) && !Open(world, x, y, z - 1)) continue;
                        var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
                        sorted.Add(((p - eye).sqrMagnitude, p));
                    }
            sorted.Sort((a, b) => a.d.CompareTo(b.d));
            found.Clear();
            for (int i = 0; i < sorted.Count && found.Count < Tier3Settings.GlowLights; i++) found.Add(sorted[i].p);
            return found;
        }

        static bool Open(VoxelWorld world, int x, int y, int z) => !BlockInfo.IsOpaque(world.GetBlock(x, y, z));
    }
}
