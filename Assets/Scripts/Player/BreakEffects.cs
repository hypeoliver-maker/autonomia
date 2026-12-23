using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What you see while breaking a block (a bit like Minecraft, a bit different):
    /// - your hand (and what it holds) in the bottom right of the view, swinging while you dig;
    /// - a continuous fracture mask spreading over the target;
    /// - chips of the block flying off while you dig, and a burst of them when it breaks.
    /// Reads BlockInteraction (BreakProgress, BreakingCell, SwingTimer); changes nothing in the world.
    /// </summary>
    public sealed class BreakEffects : MonoBehaviour
    {
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        BlockInteraction blocks;
        GameManager gm;

        GameObject crack;
        Material crackMat;
        Texture2D crackTex;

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
            chipMat = BoxMesh.WhiteMaterial();

            // Cracks: a cube a hair bigger than a block.
            var shader = Resources.Load<Shader>("BreakCrack");
            crackMat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            crackMat.mainTexture = crackTex = MakeCracks();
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

        internal static Mesh CrackCube()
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

        // Red stores arrival time, green identifies the chipped lip. Branches grow
        // from their parent's arrival time, so progress can never erase older cracks.
        internal static Texture2D MakeCracks()
        {
            const int n = 48;
            var pixels = new Color32[n*n];
            var rng = new System.Random(4242);
            void Mark(int x, int y, float at, bool rim)
            {
                if (x < 0 || y < 0 || x >= n || y >= n) return;
                ref var p = ref pixels[y*n+x];
                byte time = (byte)Mathf.RoundToInt(Mathf.Clamp01(at)*255);
                if (p.a != 0 && (p.g == 0 && rim || (p.g != 0) == rim && p.r <= time)) return;
                p = new Color32(time, rim ? (byte)255 : (byte)0, 0, 255);
            }
            void Grow(Vector2 point, float angle, float start, int length, bool main)
            {
                float heading = angle;
                for (int i=0; i<length; i++)
                {
                    float t = start + i * (main ? .023f : .03f);
                    if (t > .97f) break;
                    int x = Mathf.RoundToInt(point.x), y = Mathf.RoundToInt(point.y);
                    if (x < 0 || y < 0 || x >= n || y >= n) break;
                    Mark(x,y,t,false);
                    Mark(x,y+1,t,true);
                    if (main && i < 13) Mark(x+1,y,.65f+t*.3f,false);
                    if (main && (i == 6 || i == 14 || i == 20))
                        Grow(point, angle+(i==14 ? -.94f : 1.07f), t+.09f, rng.Next(8,19), false);
                    if (i%3 == 0) heading = angle + (float)(rng.NextDouble()-.5)*1.45f;
                    point += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                }
            }
            for (int i=0; i<7; i++)
                Grow(new Vector2(23,24), .18f+i*Mathf.PI*2/7, (i*3%7)*.043f, 42, true);
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false,true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return tex;
        }

        void AlignCracks(Vector3Int cell, BlockType type)
        {
            Vector3 scale = Vector3.one, offset = Vector3.zero;
            if (HomeBlocks.IsHome(type)) { var o = Home.Outline(cell); scale = o.size; offset = o.min - cell; }
            else if (BlockInfo.IsCable(type))
            {
                scale *= type == BlockType.TransportPipe ? .4f : type == BlockType.CopperWire ? .25f : .375f;
                offset = (Vector3.one-scale)*.5f;
            }
            else if (BlockInfo.IsPebble(type))
            {
                ChunkMesher.PebbleLump(type, cell.x%Chunk.S, cell.y, cell.z%Chunk.S, out float ox, out float oz, out float w, out float d, out float ht);
                scale = new Vector3(w, ht*1.45f, d);
                offset = new Vector3(ox, 0, oz);
            }
            else if (type == BlockType.AutoTreeTap)
            {
                scale = Vector3.one*.52f;   // its canister
                offset = new Vector3(.24f,.22f,.24f);
            }
            else if (type == BlockType.TreeTapBlock)
            {
                var mount = Machines.Instance?.TapOffset(cell) ?? Vector3Int.zero;
                // Keep damage on the bucket, whose walls run .10 to .60 from the log.
                scale = new Vector3(.5f,.44f,.5f);
                offset = new Vector3(.25f,.02f,.25f) + (Vector3)mount*.15f;
            }
            else if (BlockInfo.IsSmallBox(type))
            {
                scale = type == BlockType.Torch ? new Vector3(.14f,.62f,.14f) :
                        type == BlockType.Lantern ? new Vector3(.4f,.5f,.4f) : new Vector3(.36f,.42f,.36f);
                offset = new Vector3((1-scale.x)/2, BlockInfo.IsLight(type) ? 0 : .3f, (1-scale.z)/2);
            }
            crack.transform.localScale = scale;
            crack.transform.position = cell + offset;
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

        internal void SpawnChip(Vector3 at, Vector3 vel, BlockType type)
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
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding;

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
                if (!crack.activeSelf || cell != lastCell || Home.Like(type, cell) != lastType) AlignCracks(cell,type);
                crack.SetActive(type != BlockType.Air);
                crackMat.SetFloat(ProgressId, progress);
                chipTimer -= dt;
                if (chipTimer <= 0f && cam != null && !BlockInfo.IsPebble(type))
                {
                    chipTimer = 0.19f;
                    Vector3 centre = cell + Vector3.one * 0.5f;
                    Vector3 toEye = (cam.transform.position - centre).normalized;
                    Vector3 face = centre + toEye * 0.55f;
                    SpawnChip(face + Random.insideUnitSphere * 0.2f, toEye * 1.5f + Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f, Home.Like(type, cell));
                }
                lastType = Home.Like(type, cell);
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
            hand.gameObject.SetActive(playing && !DrillView.Showing && !ToolView.Showing);
            if (!hand.gameObject.activeSelf) return;

            // What's in the hand: a small cube in the item's colour (a tool is drawn longer).
            ushort held = gm.Inventory.SelectedId;
            if (held != heldShown)
            {
                heldShown = held;
                bool piece = HomeBlocks.OfItem(held) != null;   // a building piece: a small model of itself
                heldItem.localScale = Vector3.one * (piece ? 0.24f : 1f);
                heldItem.localPosition = piece ? new Vector3(-0.02f, 0.12f, 0.16f) : new Vector3(0f, 0.02f, 0.13f);
                heldItem.localRotation = piece ? Quaternion.Euler(-4f, 38f, 0f) : Quaternion.identity;
                heldItem.GetComponent<MeshRenderer>().sharedMaterial = piece ? HomeArt.ItemMaterial : chipMat;
                if (piece) heldFilter.sharedMesh = HomeArt.Model(held);
                else if (held == 0 || held == (ushort)ItemId.RecipeBook) heldFilter.sharedMesh = null;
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
            if (crack != null) { Destroy(crack.GetComponent<MeshFilter>().sharedMesh); Destroy(crack); }
            if (crackMat != null) Destroy(crackMat);
            if (crackTex != null) Destroy(crackTex);
            foreach (var c in chips) if (c.T != null) Destroy(c.T.gameObject);
        }
    }
}
