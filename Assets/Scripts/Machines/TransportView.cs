using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Draws what moves through pipes without a GameObject per thing: every item in an item pipe near the
    /// player is one billboard quad in a single mesh (rebuilt each frame, only items within 1.6 times GameSettings.MachineRange),
    /// and the fluid in tanks and in the pipes of running fluid pumps is one mesh rebuilt only when a level
    /// changes (at most 10 times a second). Both are drawn with Graphics.DrawMesh.
    /// </summary>
    public sealed partial class Machines
    {
        const float ItemSize = 0.32f;
        const int MaxDrawnItems = 2048;

        Mesh itemMesh, fluidMesh;
        Material itemMat, fluidMat;
        float fluidRebuildAt;
        readonly List<Vector3> mv = new List<Vector3>();
        readonly List<Vector2> muv = new List<Vector2>();
        readonly List<Color32> mcol = new List<Color32>();
        readonly List<int> mtri = new List<int>();
        readonly HashSet<Vector3Int> lit = new HashSet<Vector3Int>();

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null) return;
            var eye = gm.Player.CameraPivot;
            DrawItems(eye, gm.Paused ? 0f : tickTimer);
            if (fluidViewDirty && Time.unscaledTime >= fluidRebuildAt)
            {
                fluidViewDirty = false;
                fluidRebuildAt = Time.unscaledTime + 0.1f;
                RebuildFluids();
            }
            if (fluidMesh != null && fluidMesh.vertexCount > 0)
                Graphics.DrawMesh(fluidMesh, Matrix4x4.identity, fluidMat, 0, null, 0, null, false, false);
        }

        void DrawItems(Transform eye, float sinceTick)
        {
            mv.Clear(); muv.Clear(); mcol.Clear(); mtri.Clear();
            Vector3 right = eye.right * (ItemSize * 0.5f), up = eye.up * (ItemSize * 0.5f), at = eye.position;
            float night = Shader.GetGlobalFloat("_NightDim");
            var tint = (Color32)Color.Lerp(Color.white, new Color(0.30f, 0.33f, 0.45f), night);
            float far = GameSettings.MachineRange * 1.6f;   // 48 blocks unless changed
            foreach (var it in moving)
            {
                if (mv.Count >= MaxDrawnItems * 4) break;
                int seg = Mathf.Min(it.Seg, it.Path.Length - 2);
                float t = Mathf.Min(1f, it.T + sinceTick * PipeSpeed);   // smooth between the 10 Hz ticks
                var a = it.Path[seg];
                if ((it.Path[seg + 1] - a).sqrMagnitude > 1) a = it.Path[seg + 1];   // joined by a teleport pipe: it is already there
                var pos = Vector3.Lerp(a, it.Path[seg + 1], t) + Vector3.one * 0.5f;
                if ((pos - at).sqrMagnitude > far * far) continue;
                if (!ItemIcons.TryGet(it.Stack.id, out var uv)) continue;
                int start = mv.Count;
                mv.Add(pos - right - up); mv.Add(pos - right + up); mv.Add(pos + right + up); mv.Add(pos + right - up);
                muv.Add(new Vector2(uv.xMin, uv.yMin)); muv.Add(new Vector2(uv.xMin, uv.yMax));
                muv.Add(new Vector2(uv.xMax, uv.yMax)); muv.Add(new Vector2(uv.xMax, uv.yMin));
                for (int k = 0; k < 4; k++) mcol.Add(tint);
                mtri.Add(start); mtri.Add(start + 1); mtri.Add(start + 2);
                mtri.Add(start); mtri.Add(start + 2); mtri.Add(start + 3);
            }
            if (mv.Count == 0) return;
            if (itemMesh == null)
            {
                itemMesh = new Mesh { name = "Items in pipes" };
                itemMesh.MarkDynamic();
                itemMat = new Material(Resources.Load<Shader>("CaveSprite")) { mainTexture = ItemIcons.Atlas, renderQueue = 2900 };
            }
            itemMesh.Clear();
            itemMesh.SetVertices(mv);
            itemMesh.SetUVs(0, muv);
            itemMesh.SetColors(mcol);
            itemMesh.SetTriangles(mtri, 0);
            itemMesh.RecalculateBounds();
            // Drawn before the see-through chunk pass, so the pipe glass lies over the items.
            Graphics.DrawMesh(itemMesh, Matrix4x4.identity, itemMat, 0, null, 0, null, false, false);
        }

        // ---- fluid in tanks and pipes ----------------------------------------------------------------

        static readonly float[] FaceShade = { 1f, 0.5f, 0.8f, 0.8f, 0.65f, 0.65f };
        static readonly int[,,] BoxCorners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };

        void FluidBox(Vector3 lo, Vector3 hi, BlockType fluid)
        {
            float tileW = 1f / BlockInfo.TileCount, pad = 0.05f;
            int tile = BlockInfo.Tile(fluid, 0);
            float u0 = (tile + pad) * tileW, u1 = (tile + 1 - pad) * tileW;
            byte glow = (byte)(fluid == BlockType.Lava ? 0 : 255);
            for (int f = 0; f < 6; f++)
            {
                byte sh = (byte)Mathf.RoundToInt(FaceShade[f] * 255f);
                int start = mv.Count;
                for (int k = 0; k < 4; k++)
                {
                    mv.Add(new Vector3(BoxCorners[f, k, 0] == 1 ? hi.x : lo.x, BoxCorners[f, k, 1] == 1 ? hi.y : lo.y, BoxCorners[f, k, 2] == 1 ? hi.z : lo.z));
                    muv.Add(BlockAtlas.PlainPlace(new Vector2(k < 2 ? u0 : u1, k == 1 || k == 2 ? 1f - pad : pad)));
                    mcol.Add(new Color32(sh, sh, sh, glow));
                }
                mtri.Add(start); mtri.Add(start + 1); mtri.Add(start + 2);
                mtri.Add(start); mtri.Add(start + 2); mtri.Add(start + 3);
            }
        }

        bool TankFull(Vector3Int p, BlockType fluid) =>
            entities.TryGetValue(p, out var t) && t.Type == BlockType.FluidTank && t.Fluid == fluid && t.FluidAmount >= TankLitres - 1f;

        bool TankHas(Vector3Int p, BlockType fluid) =>
            entities.TryGetValue(p, out var t) && t.Type == BlockType.FluidTank && t.Fluid == fluid && t.FluidAmount > 0f;

        void RebuildFluids()
        {
            mv.Clear(); muv.Clear(); mcol.Clear(); mtri.Clear();
            const float wall = 0.09f, floor = 0.07f;
            foreach (var t in tanks)
            {
                if (t.FluidAmount <= 0f || !entities.ContainsKey(t.Pos)) continue;
                float fill = Mathf.Clamp01(t.FluidAmount / TankLitres);
                // In a stack, full tanks join the fluid above and below into one column.
                float y0 = TankFull(t.Pos + Vector3Int.down, t.Fluid) ? 0f : floor;
                float y1 = fill >= 0.999f && TankHas(t.Pos + Vector3Int.up, t.Fluid) ? 1f : Mathf.Lerp(y0 + 0.02f, 1f - floor, fill);
                FluidBox(t.Pos + new Vector3(wall, y0, wall), t.Pos + new Vector3(1f - wall, y1, 1f - wall), t.Fluid);
            }
            foreach (var kv in reach)
            {
                var pump = kv.Key;
                if (!pump.Running) continue;
                var fluid = PipeFluid(pump);
                if (!Pipeable(fluid)) continue;
                lit.Clear();
                foreach (var c in kv.Value.Cells) lit.Add(c);
                const float a = 0.41f, b = 0.59f;
                foreach (var c in kv.Value.Cells)
                {
                    FluidBox(c + new Vector3(a, a, a), c + new Vector3(b, b, b), fluid);
                    foreach (var side in Sides)
                    {
                        var q = c + side;
                        bool joined = lit.Contains(q) || q == pump.Pos ||
                                      entities.TryGetValue(q, out var t) && (t.Type == BlockType.FluidTank || IsExtractor(t.Type));
                        if (!joined) continue;
                        // An arm from the core to this side of the cell; the neighbour draws its own half.
                        Vector3 lo = new Vector3(a, a, a), hi = new Vector3(b, b, b);
                        for (int i = 0; i < 3; i++)
                        {
                            if (side[i] > 0) { lo[i] = b; hi[i] = 1f; }
                            else if (side[i] < 0) { lo[i] = 0f; hi[i] = a; }
                        }
                        FluidBox(c + lo, c + hi, fluid);
                    }
                }
            }
            if (fluidMesh == null)
            {
                fluidMesh = new Mesh { name = "Fluid in pipes and tanks", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                fluidMesh.MarkDynamic();
                fluidMat = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create() };
            }
            fluidMesh.Clear();
            fluidMesh.SetVertices(mv);
            fluidMesh.SetUVs(0, muv);
            fluidMesh.SetColors(mcol);
            fluidMesh.SetTriangles(mtri, 0);
            fluidMesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (itemMesh != null) Destroy(itemMesh);
            if (fluidMesh != null) Destroy(fluidMesh);
            if (itemMat != null) Destroy(itemMat);
            if (fluidMat != null) { Destroy(fluidMat.mainTexture); Destroy(fluidMat); }
        }
    }
}
