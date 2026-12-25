using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The shape of flowing water, oil and lava. Every corner of a surface is the middle of the up to four blocks round it, so a
    /// stream runs down in slopes and two blocks at different levels always meet: no gap to look through the ground.
    /// When a level changes the surface glides there: the corners remember where they were (LiquidSystem.Moved), and the
    /// shaders (Resources/LiquidRise.cginc) take them from the old height to the new one. A falling stream grows downwards.
    /// </summary>
    public static partial class ChunkMesher
    {
        const float LowestSurface = 0.03f;   // never in the ground below it
        const float Topped = 2f, Shut = -1f; // a block with more of its liquid on top; a block that is no part of the surface

        [ThreadStatic] static float[] liquidNow, liquidWas;

        /// <summary>The four top corners of a liquid block ([x + 2 * z]): where they are, and where they were when they began to move.</summary>
        struct LiquidTop
        {
            public float A, B, C, D, OldA, OldB, OldC, OldD;
            public float Start, Pace;      // when it began to move (Time.timeSinceLevelLoad) and 1 / how long it takes; Pace 0 = it stands still
            public bool Falling;           // a stream on its way down: its foot moves instead
            public float Now(int x, int z) => z == 0 ? (x == 0 ? A : B) : (x == 0 ? C : D);
            public float Old(int x, int z) => z == 0 ? (x == 0 ? OldA : OldB) : (x == 0 ? OldC : OldD);
            public bool Flat => A > 0.999f && B > 0.999f && C > 0.999f && D > 0.999f;
        }

        /// <summary>How high the liquid in this block stands by itself, before the corners are worked out.</summary>
        static float LiquidHeight(Chunk c, Around world, BlockType liquid, int x, int y, int z, out float was, ref float start, ref bool moving)
        {
            var b = Neighbour(c, world, x, y, z);
            int wx = c.X * S + x, wz = c.Z * S + z;
            if (b != liquid)
            {
                bool open = b == BlockType.Air || !BlockInfo.IsSolid(b) && !BlockInfo.IsLiquid(b);
                return was = open ? 0f : Shut;
            }
            var above = Neighbour(c, world, x, y + 1, z);
            if (above == liquid) return was = Topped;
            float now;
            byte raw = LiquidSystem.LevelAt(wx, y, wz);
            if (raw == 0) now = liquid == BlockType.Water && (above == BlockType.Air || above == BlockType.Reeds || above == BlockType.RoofSpike) ? WaterSurface : 1f;
            else now = LiquidSystem.SurfaceHeight(liquid, wx, y, wz, WaterSurface);
            was = now;
            if (LiquidSystem.Moved(wx, y, wz, out float from, out float at) && from >= 0f) { was = from; start = Mathf.Max(start, at); moving = true; }
            return now;
        }

        static LiquidTop TopOf(Chunk c, Around world, BlockType liquid, int x, int y, int z)
        {
            var top = new LiquidTop { A = 1f, B = 1f, C = 1f, D = 1f, OldA = 1f, OldB = 1f, OldC = 1f, OldD = 1f };
            int wx = c.X * S + x, wz = c.Z * S + z;
            var kind = LiquidSettings.For(liquid);
            // A little longer than the next step of the flow takes, so one glide runs into the next.
            float pace = LiquidSettings.TicksPerSecond / (kind.TickDelay * 1.35f);
            if (LiquidSystem.Moved(wx, y, wz, out float own, out float since) && own < 0f) { top.Falling = true; top.Start = since; top.Pace = pace; }
            if (Neighbour(c, world, x, y + 1, z) == liquid) return top;

            var now = liquidNow ??= new float[9];
            var was = liquidWas ??= new float[9];
            float start = 0f;
            bool moving = false;
            for (int k = 0; k < 9; k++) now[k] = LiquidHeight(c, world, liquid, x + k % 3 - 1, y, z + k / 3 - 1, out was[k], ref start, ref moving);
            top.A = LiquidCorner(now, 0); top.B = LiquidCorner(now, 1); top.C = LiquidCorner(now, 3); top.D = LiquidCorner(now, 4);
            if (moving && !top.Falling)
            {
                top.OldA = LiquidCorner(was, 0); top.OldB = LiquidCorner(was, 1); top.OldC = LiquidCorner(was, 3); top.OldD = LiquidCorner(was, 4);
                top.Start = start; top.Pace = pace;
            }
            return top;
        }

        /// <summary>The middle of the four blocks round a corner. Still liquid counts ten times: a lake stays level right up to where it runs off.</summary>
        static float LiquidCorner(float[] h, int first)
        {
            float sum = 0f, count = 0f;
            for (int k = 0; k < 4; k++)
            {
                float v = h[first + (k & 1) + (k >> 1) * 3];
                if (v == Topped) return 1f;
                if (v == Shut) continue;
                float weight = v >= WaterSurface - 0.001f ? 10f : 1f;
                sum += v * weight; count += weight;
            }
            return count == 0f ? 1f : Mathf.Max(LowestSurface, sum / count);
        }

        /// <summary>Tells the shader how the corner that was just added moves. Only meshes with moving liquid carry this list.</summary>
        static void Glide(Scratch s, float up, float start, float pace)
        {
            while (s.Rise.Count < s.Verts.Count - 1) s.Rise.Add(Vector3.zero);
            s.Rise.Add(new Vector3(up, start, pace));
        }
    }
}
