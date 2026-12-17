using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What you see while breaking a block (a bit like Minecraft, a bit different):
    /// - your hand (and what it holds) in the bottom right of the view, swinging while you dig;
    /// - cracks spreading over the block in 8 stages;
    /// - chips of the block flying off while you dig, and a burst of them when it breaks.
    /// Reads BlockInteraction (BreakProgress, BreakingCell, SwingTimer); changes nothing in the world.
    /// </summary>
    public sealed class BreakEffects : MonoBehaviour
    {
        const int Stages = 8;

        BlockInteraction blocks;
        PlayerModel model;
        GameManager gm;

        GameObject crack;
        Material crackMat;
        readonly Texture2D[] crackTex = new Texture2D[Stages];

        Transform hand, heldItem;
        MeshFilter heldFilter;
        ushort heldShown = ushort.MaxValue;
        float digPhase;

        sealed class Chip { public Transform T; public Vector3 V; public float Life, Max; }
        readonly List<Chip> chips = new List<Chip>();
        readonly Dictionary<int, Mesh> chipMeshes = new Dictionary<int, Mesh>();
        Material chipMat;
        float chipTimer;
        Vector3Int lastCell;
        BlockType lastType;
        float lastProgress;

        static readonly Color Skin = new Color(0.86f, 0.66f, 0.50f);
        static readonly Color Sleeve = new Color(0.25f, 0.42f, 0.62f);

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            model = GetComponent<PlayerModel>();
            chipMat = BoxMesh.WhiteMaterial();

            // Cracks: a cube a hair bigger than a block.
            var shader = Resources.Load<Shader>("BreakCrack");
            crackMat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            for (int i = 0; i < Stages; i++) crackTex[i] = MakeCracks(i);
            crack = new GameObject("BreakCracks");
            crack.AddComponent<MeshFilter>().sharedMesh = CrackCube();
            crack.AddComponent<MeshRenderer>().sharedMaterial = crackMat;
            crack.SetActive(false);

            // First-person hand: an arm sticking in from the bottom right, holding the current item.
            var cam = Camera.main;
            if (cam != null)
            {
                var arm = new BoxMesh();
                arm.Add(new Vector3(-0.06f, -0.06f, -0.42f), new Vector3(0.06f, 0.06f, 0f), Sleeve);
                arm.Add(new Vector3(-0.065f, -0.065f, 0f), new Vector3(0.065f, 0.065f, 0.12f), Skin);
                hand = new GameObject("FirstPersonHand").transform;
                hand.SetParent(cam.transform, false);
                hand.localPosition = new Vector3(0.32f, -0.30f, 0.46f);
                hand.localRotation = Quaternion.Euler(8f, -12f, 0f);
                hand.gameObject.AddComponent<MeshFilter>().sharedMesh = arm.ToMesh("Hand");
                hand.gameObject.AddComponent<MeshRenderer>().sharedMaterial = chipMat;

                heldItem = new GameObject("HeldItem").transform;
                heldItem.SetParent(hand, false);
                heldItem.localPosition = new Vector3(0f, 0.02f, 0.13f);
                heldFilter = heldItem.gameObject.AddComponent<MeshFilter>();
                heldItem.gameObject.AddComponent<MeshRenderer>().sharedMaterial = chipMat;
            }
        }

        // ---- cracks -------------------------------------------------------------------------------

        static Mesh CrackCube()
        {
            const float lo = -0.003f, hi = 1.003f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Vector3[,] faces =
            {
                { new Vector3(lo, hi, lo), new Vector3(lo, hi, hi), new Vector3(hi, hi, hi), new Vector3(hi, hi, lo) },
                { new Vector3(lo, lo, lo), new Vector3(hi, lo, lo), new Vector3(hi, lo, hi), new Vector3(lo, lo, hi) },
                { new Vector3(hi, lo, lo), new Vector3(hi, hi, lo), new Vector3(hi, hi, hi), new Vector3(hi, lo, hi) },
                { new Vector3(lo, lo, hi), new Vector3(lo, hi, hi), new Vector3(lo, hi, lo), new Vector3(lo, lo, lo) },
                { new Vector3(hi, lo, hi), new Vector3(hi, hi, hi), new Vector3(lo, hi, hi), new Vector3(lo, lo, hi) },
                { new Vector3(lo, lo, lo), new Vector3(lo, hi, lo), new Vector3(hi, hi, lo), new Vector3(hi, lo, lo) },
            };
            for (int f = 0; f < 6; f++)
            {
                int s = v.Count;
                for (int k = 0; k < 4; k++) v.Add(faces[f, k]);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            var m = new Mesh { name = "CrackCube" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            return m;
        }

        /// <summary>Crack stage 0..7: more and longer dark cracks spreading from the middle each stage.</summary>
        static Texture2D MakeCracks(int stage)
        {
            const int N = 16;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
            var rng = new System.Random(4242); // same cracks every time, each stage adds to the last
            int lines = 2 + stage * 2;
            for (int l = 0; l < lines; l++)
            {
                int len = 3 + stage + rng.Next(0, 3);
                float x = 7.5f + (float)(rng.NextDouble() - 0.5) * 3f, y = 7.5f + (float)(rng.NextDouble() - 0.5) * 3f;
                double a = rng.NextDouble() * System.Math.PI * 2.0;
                for (int s = 0; s < len; s++)
                {
                    int ix = Mathf.Clamp((int)x, 0, N - 1), iy = Mathf.Clamp((int)y, 0, N - 1);
                    px[iy * N + ix] = new Color(0.05f, 0.04f, 0.03f, 0.55f + 0.05f * stage);
                    a += (rng.NextDouble() - 0.5) * 1.1;
                    x += (float)System.Math.Cos(a); y += (float)System.Math.Sin(a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // ---- chips ------------------------------------------------------------------------------

        Mesh ChipMesh(BlockType type)
        {
            int key = (int)type;
            if (chipMeshes.TryGetValue(key, out var m)) return m;
            var c = ItemInfo.Colour((ushort)type);
            var b = new BoxMesh();
            b.Add(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), c);
            m = b.ToMesh("Chip");
            chipMeshes[key] = m;
            return m;
        }

        void SpawnChip(Vector3 at, Vector3 vel, BlockType type)
        {
            var go = new GameObject("Chip");
            go.AddComponent<MeshFilter>().sharedMesh = ChipMesh(type);
            go.AddComponent<MeshRenderer>().sharedMaterial = chipMat;
            go.transform.position = at;
            float size = Random.Range(0.07f, 0.14f);
            go.transform.localScale = Vector3.one * size;
            go.transform.rotation = Random.rotation;
            float life = Random.Range(0.45f, 0.9f);
            chips.Add(new Chip { T = go.transform, V = vel, Life = life, Max = life });
        }

        void UpdateChips(VoxelWorld world, float dt)
        {
            for (int i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                c.Life -= dt;
                if (c.Life <= 0f || c.T == null) { if (c.T != null) Destroy(c.T.gameObject); chips.RemoveAt(i); continue; }
                c.V.y -= 18f * dt;
                Vector3 next = c.T.position + c.V * dt;
                var cell = Vector3Int.FloorToInt(next);
                if (world != null && BlockInfo.IsSolid(world.GetBlock(cell.x, cell.y, cell.z))) { c.V *= -0.25f; next = c.T.position; }
                c.T.position = next;
                c.T.Rotate(c.V * 40f * dt, Space.World);
                float k = Mathf.Clamp01(c.Life / (c.Max * 0.4f));
                if (k < 1f) c.T.localScale = Vector3.one * 0.1f * k;
            }
        }

        // ---- each frame -------------------------------------------------------------------------

        void LateUpdate()
        {
            if (gm == null || blocks == null) return;
            var world = VoxelWorld.Instance;
            float dt = Time.deltaTime;
            var cam = Camera.main;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead;

            float progress = blocks.BreakProgress;
            var cell = blocks.BreakingCell;

            // Block broke this frame? A burst of chips where it was.
            if (lastProgress > 0.6f && progress == 0f && world != null &&
                world.GetBlock(lastCell.x, lastCell.y, lastCell.z) == BlockType.Air && lastType != BlockType.Air)
            {
                Vector3 centre = lastCell + Vector3.one * 0.5f;
                for (int i = 0; i < 14; i++)
                    SpawnChip(centre + Random.insideUnitSphere * 0.3f, Random.insideUnitSphere * 3.5f + Vector3.up * 2.5f, lastType);
            }

            // Cracks + chips while digging.
            if (playing && progress > 0f && world != null)
            {
                var type = world.GetBlock(cell.x, cell.y, cell.z);
                crack.SetActive(true);
                crack.transform.position = new Vector3(cell.x, cell.y, cell.z);
                crackMat.mainTexture = crackTex[Mathf.Clamp((int)(progress * Stages), 0, Stages - 1)];
                chipTimer -= dt;
                if (chipTimer <= 0f && cam != null && !BlockInfo.IsPebble(type))
                {
                    chipTimer = 0.11f;
                    Vector3 centre = cell + Vector3.one * 0.5f;
                    Vector3 toEye = (cam.transform.position - centre).normalized;
                    Vector3 face = centre + toEye * 0.55f;
                    SpawnChip(face + Random.insideUnitSphere * 0.2f, toEye * 1.5f + Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f, type);
                }
                lastType = type;
            }
            else crack.SetActive(false);
            lastCell = cell;
            lastProgress = progress;

            UpdateChips(world, dt);
            UpdateHand(playing, progress, dt);
        }

        void UpdateHand(bool playing, float progress, float dt)
        {
            if (hand == null) return;
            bool firstPerson = model == null || model.Current == PlayerModel.View.First;
            hand.gameObject.SetActive(playing && firstPerson);
            if (!hand.gameObject.activeSelf) return;

            // What's in the hand: a small cube in the item's colour (a tool is drawn longer).
            ushort held = gm.Inventory.SelectedId;
            if (held != heldShown)
            {
                heldShown = held;
                if (held == 0 || held == (ushort)ItemId.RecipeBook) heldFilter.sharedMesh = null;
                else
                {
                    var b = new BoxMesh();
                    var c = ItemInfo.Colour(held);
                    if (ItemInfo.IsTool(held)) { b.Add(new Vector3(-0.02f, -0.02f, -0.02f), new Vector3(0.02f, 0.02f, 0.26f), new Color(0.45f, 0.32f, 0.18f)); b.Add(new Vector3(-0.06f, -0.03f, 0.2f), new Vector3(0.06f, 0.03f, 0.3f), c); }
                    else b.Add(new Vector3(-0.08f, -0.08f, -0.02f), new Vector3(0.08f, 0.08f, 0.14f), c);
                    heldFilter.sharedMesh = b.ToMesh("Held");
                }
            }

            // Swing: steady chopping while you hold to break, one swing per click otherwise.
            float swing = 0f;
            if (progress > 0f) { digPhase += dt * 11f; swing = Mathf.Abs(Mathf.Sin(digPhase)) * 55f; }
            else
            {
                digPhase = 0f;
                if (blocks.SwingTimer > 0f) swing = Mathf.Sin((1f - blocks.SwingTimer / 0.25f) * Mathf.PI) * 60f;
            }
            float bob = Mathf.Sin(Time.time * 2f) * 0.006f;
            hand.localPosition = new Vector3(0.32f, -0.30f + bob - swing * 0.0012f, 0.46f + swing * 0.0016f);
            hand.localRotation = Quaternion.Euler(8f + swing, -12f - swing * 0.25f, 0f);
        }

        void OnDestroy()
        {
            if (crack != null) Destroy(crack);
            foreach (var c in chips) if (c.T != null) Destroy(c.T.gameObject);
        }
    }
}
