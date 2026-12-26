using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What you see while breaking a block (a bit like Minecraft, a bit different):
    /// - cracks spreading over the target: on rock and wood in steps, from the first blow on and never with the wrong tool (Player/MineFeel.cs);
    /// - a few chips with every blow, and more when the block breaks. All chips of the game are one mesh, so they cost one draw call.
    /// Your hand and what it holds are in Models/HandView.cs, ToolView.cs and DrillView.cs.
    /// Reads BlockInteraction (BreakProgress, BreakingCell); changes nothing in the world.
    /// </summary>
    public sealed class BreakEffects : MonoBehaviour
    {
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        BlockInteraction blocks;
        GameManager gm;

        GameObject crack;
        Material crackMat;
        Texture2D crackTex;

        struct Chip { public Vector3 P, V, Turn; public Quaternion R; public float Life, Max, Size; public Color32 Colour; }
        const int MostChips = 170;
        readonly Chip[] chips = new Chip[MostChips];
        int flying;
        Mesh chipMesh;
        GameObject chipThing;
        static readonly int RimId = Shader.PropertyToID("_Rim");
        static readonly Vector4 PlainRim = new Vector4(.88f, .88f, .88f, .21f), BarkRim = new Vector4(.66f, .49f, .31f, .8f);
        Vector3[] corners; Color32[] paint;
        Material chipMat;
        Texture2D boardTex, trunkTex;
        MineKind crackKind; bool crackTrunk;
        static BreakEffects instance;
        /// <summary>Tests: chips in the air, chips and bursts made so far, and the step the cracks show (0 = none).</summary>
        internal static int Flying => instance != null ? instance.flying : 0;
        internal static int Made { get; private set; }
        internal static int Bursts { get; private set; }
        internal static int Step { get; private set; }
        float chipTimer;
        Vector3Int lastCell;
        BlockType lastType;
        float lastProgress;

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            chipMat = BoxMesh.WhiteMaterial();
            instance = this;
            BuildChips();
            boardTex = MakeSplits(false); trunkTex = MakeSplits(true);

            // Cracks: a cube a hair bigger than a block.
            var shader = Resources.Load<Shader>("BreakCrack");
            crackMat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            crackMat.mainTexture = crackTex = MakeCracks();
            crack = new GameObject("BreakCracks");
            crack.AddComponent<MeshFilter>().sharedMesh = CrackCube();
            crack.AddComponent<MeshRenderer>().sharedMaterial = crackMat;
            crack.SetActive(false);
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

        // Wood splits along its grain: long cracks side by side, a few splinters between them. Boards lie flat, trunks stand.
        static Texture2D MakeSplits(bool upright)
        {
            const int n = 48;
            var pixels = new Color32[n * n];
            var rng = new System.Random(upright ? 977 : 311);
            void Mark(int x, int y, float at, bool rim)
            {
                if (upright) { int t = x; x = y; y = t; }
                if (x < 0 || y < 0 || x >= n || y >= n) return;
                ref var p = ref pixels[y * n + x];
                byte time = (byte)Mathf.RoundToInt(Mathf.Clamp01(at) * 255);
                if (p.a != 0 && (p.g == 0 && rim || (p.g != 0) == rim && p.r <= time)) return;
                p = new Color32(time, rim ? (byte)255 : (byte)0, 0, 255);
            }
            int[] rows = { 24, 17, 31, 10, 38, 21, 43, 5, 28 };
            for (int i = 0; i < rows.Length; i++)
            {
                float start = .02f + i * .085f;
                int middle = 24 + rng.Next(-8, 9);
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    int y = rows[i], length = rng.Next(i < 3 ? 15 : 8, i < 3 ? 27 : 19), bend = rng.Next(4, 8);
                    for (int k = 0; k < length; k++)
                    {
                        float t = start + k * .021f;
                        if (t > .97f) break;
                        int x = middle + dir * k;
                        Mark(x, y, t, false); Mark(x, y + 1, t, true);
                        if (i < 5 && k < 9) Mark(x, y - 1, .45f + t * .5f, false);
                        if (k % bend == bend - 1) y += rng.Next(-1, 2);
                    }
                }
                for (int k = 0, x = middle + rng.Next(-9, 10), y = rows[i]; k < 5 && i > 1; k++) Mark(x + k / 3, y + k, .5f + i * .045f + k * .02f, false);   // a splinter across
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        void AlignCracks(Vector3Int cell, BlockType type)
        {
            Vector3 scale = Vector3.one, offset = Vector3.zero;
            if (HomeBlocks.IsHome(type)) { var o = Home.Outline(cell); scale = o.size; offset = o.min - cell; }
            else if (BlockInfo.IsCable(type))
            {
                scale *= BlockInfo.IsItemPipe(type) ? .44f : type == BlockType.CopperWire ? .25f : .375f;
                offset = (Vector3.one-scale)*.5f;
            }
            else if (BlockInfo.IsPebble(type))
            {
                ChunkMesher.PebbleLump(type, cell.x%Chunk.S, cell.y, cell.z%Chunk.S, out float ox, out float oz, out float w, out float d, out float ht);
                scale = new Vector3(w, ht*1.45f, d);
                offset = new Vector3(ox, 0, oz);
            }
            else if (HalfBlocks.IsHalf(type)) scale = new Vector3(1f, HalfBlocks.Height, 1f);
            else if (MeadowPlants.Box(type, cell.x, cell.z, out var low, out var high)) { scale = high - low; offset = low; }
            else if (type == BlockType.RoofSpike)
            {
                float r = RoofSpikes.Reach(VoxelWorld.Instance, cell);
                scale = new Vector3(2f*r, 1f, 2f*r);
                offset = new Vector3(.5f-r, 0, .5f-r);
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

        static readonly float[] Shade = { 1f, .5f, .8f, .8f, .65f, .65f };   // top, bottom, sides: as BoxMesh
        static readonly Vector3[] Box = BoxCorners();

        static Vector3[] BoxCorners()
        {
            int[,] c = { { 0, 1, 0, 0, 1, 1, 1, 1, 1, 1, 1, 0 }, { 0, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1 }, { 1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1 },
                { 0, 0, 1, 0, 1, 1, 0, 1, 0, 0, 0, 0 }, { 1, 0, 1, 1, 1, 1, 0, 1, 1, 0, 0, 1 }, { 0, 0, 0, 0, 1, 0, 1, 1, 0, 1, 0, 0 } };
            var v = new Vector3[24];
            for (int f = 0; f < 6; f++) for (int k = 0; k < 4; k++) v[f * 4 + k] = new Vector3(c[f, k * 3] - .5f, c[f, k * 3 + 1] - .5f, c[f, k * 3 + 2] - .5f);
            return v;
        }

        void BuildChips()
        {
            corners = new Vector3[MostChips * 24]; paint = new Color32[MostChips * 24];
            var uv = new Vector2[MostChips * 24]; var tris = new int[MostChips * 36];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.5f, .5f);
            for (int q = 0; q < MostChips * 6; q++) { int t = q * 6, v = q * 4; tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2; tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3; }
            chipMesh = new Mesh { name = "Chips" };
            chipMesh.MarkDynamic();
            chipMesh.vertices = corners; chipMesh.uv = uv; chipMesh.colors32 = paint; chipMesh.triangles = tris;
            chipMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            chipThing = new GameObject("Chips");
            chipThing.AddComponent<MeshFilter>().sharedMesh = chipMesh;
            var mr = chipThing.AddComponent<MeshRenderer>();
            mr.sharedMaterial = chipMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            chipThing.SetActive(false);
        }

        internal void SpawnChip(Vector3 at, Vector3 vel, BlockType type) => Chip1(at, vel, type, Random.Range(.07f, .14f), Random.Range(.45f, .9f));

        void Chip1(Vector3 at, Vector3 vel, BlockType type, float size, float life)
        {
            if (Random.value > GameSettings.Particles) return;
            int i = flying < MostChips ? flying++ : Random.Range(0, MostChips);   // full: an old one makes room
            var c = ItemInfo.Colour((ushort)type); float shade = Random.Range(.84f, 1.1f);
            if (MineFeel.KindOf(type) == MineKind.Wood) { c = Color.Lerp(c, Color.white * c.grayscale, .42f); shade *= .92f; }   // the wood in the world is greyer than its icon
            chips[i] = new Chip
            {
                P = at, V = vel, Turn = Random.insideUnitSphere * 540f, R = Random.rotation, Size = size, Life = life, Max = life,
                Colour = new Color32((byte)(Mathf.Clamp01(c.r * shade) * 255f), (byte)(Mathf.Clamp01(c.g * shade) * 255f), (byte)(Mathf.Clamp01(c.b * shade) * 255f), 255),
            };
            Made++;
        }

        /// <summary>The tool lands on this side of a block: a few chips jump off towards you.</summary>
        internal static void Hit(Vector3Int cell, Vector3Int side, BlockType like)
        {
            if (instance == null) return;
            Vector3 n = side == Vector3Int.zero ? Vector3.up : (Vector3)side, face = cell + Vector3.one * .5f + n * .53f;
            for (int i = 0; i < MineFeel.HitChips; i++)
            {
                var spread = Vector3.ProjectOnPlane(Random.insideUnitSphere, n);
                instance.Chip1(face + spread * .26f, n * Random.Range(.7f, 1.7f) + spread * 1.5f + Vector3.up * Random.Range(.6f, 1.6f), like, Random.Range(.045f, .085f), Random.Range(.35f, .65f));
            }
        }

        /// <summary>A block of rock or wood is gone, whoever broke it: more chips, from where it was.</summary>
        internal static void Burst(Vector3Int cell, BlockType like, int count = MineFeel.BreakChips)
        {
            var cam = Camera.main;
            Vector3 middle = cell + Vector3.one * .5f;
            if (instance == null || cam == null || (cam.transform.position - middle).sqrMagnitude > MineFeel.ChipRange * MineFeel.ChipRange) return;
            Bursts++;
            for (int i = 0; i < count; i++)
                instance.Chip1(middle + Random.insideUnitSphere * .36f, Random.insideUnitSphere * 2.5f + Vector3.up * 1.7f, like, Random.Range(.06f, .125f), Random.Range(.45f, .85f));
        }

        void UpdateChips(VoxelWorld world, float dt, Camera cam)
        {
            if (flying == 0) { if (chipThing.activeSelf) chipThing.SetActive(false); return; }
            for (int i = flying - 1; i >= 0; i--)
            {
                ref var c = ref chips[i];
                c.Life -= dt;
                if (c.Life <= 0f) { chips[i] = chips[--flying]; continue; }
                c.V.y -= 18f * dt;
                Vector3 next = c.P + c.V * dt;
                var cell = Vector3Int.FloorToInt(next);
                if (world != null && HalfBlocks.Blocks(world.GetBlock(cell.x, cell.y, cell.z), cell.y, next.y)) { c.V *= -.25f; c.Turn *= .4f; next = c.P; }
                c.P = next;
                c.R = Quaternion.Euler(c.Turn * dt) * c.R;
            }
            if (flying == 0 || cam == null) return;
            Vector3 from = Vector3Int.FloorToInt(cam.transform.position);   // near zero: far out in the world the corners would jump
            for (int i = 0, v = 0; i < flying; i++)
            {
                ref var c = ref chips[i];
                float size = c.Size * Mathf.Clamp01(c.Life / (c.Max * .4f));
                Vector3 at = c.P - from, x = c.R * new Vector3(size, 0f, 0f), y = c.R * new Vector3(0f, size, 0f), z = c.R * new Vector3(0f, 0f, size);
                for (int f = 0; f < 6; f++)
                {
                    var col = new Color32((byte)(c.Colour.r * Shade[f]), (byte)(c.Colour.g * Shade[f]), (byte)(c.Colour.b * Shade[f]), 255);
                    for (int k = 0; k < 4; k++, v++) { var b = Box[v % 24]; corners[v] = at + x * b.x + y * b.y + z * b.z; paint[v] = col; }
                }
            }
            chipMesh.SetVertices(corners, 0, MostChips * 24, NoWork); chipMesh.SetColors(paint, 0, MostChips * 24, NoWork);
            chipMesh.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, flying * 36), NoWork);
            chipThing.transform.position = from;
            if (!chipThing.activeSelf) chipThing.SetActive(true);
        }

        const UnityEngine.Rendering.MeshUpdateFlags NoWork = UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontNotifyMeshUsers;

        // ---- each frame -------------------------------------------------------------------------

        void LateUpdate()
        {
            if (gm == null || blocks == null) return;
            var world = VoxelWorld.Instance;
            float dt = Time.deltaTime;
            var cam = Camera.main;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;

            float progress = blocks.BreakProgress;
            var cell = blocks.BreakingCell;

            // Block broke this frame? A burst of chips where it was.
            if (lastProgress > 0.6f && progress == 0f && world != null &&
                world.GetBlock(lastCell.x, lastCell.y, lastCell.z) == BlockType.Air && lastType != BlockType.Air && MineFeel.KindOf(lastType) == MineKind.None)   // rock and wood: Burst
            {
                Vector3 centre = lastCell + Vector3.one * 0.5f;
                for (int i = 0; i < 14; i++)
                    SpawnChip(centre + Random.insideUnitSphere * 0.3f, Random.insideUnitSphere * 3.5f + Vector3.up * 2.5f, lastType);
            }

            // Rock and wood: the cracks take a step at a time, and only once the tool has landed.
            bool steps = blocks.BreakingKind != MineKind.None, waiting = blocks.Waiting;
            int step = steps && progress > 0f && (blocks.Blows > 0 || gm.Player.DevMode) ? 1 + Mathf.Min(MineFeel.Steps - 1, Mathf.FloorToInt(progress * MineFeel.Steps)) : 0;
            if (waiting && progress <= 0f) { step = MineFeel.Steps; cell = blocks.SentCell; }   // a friend's game: until the host has taken the block away
            Step = playing ? step : 0;
            if (playing && world != null && (steps || waiting))
            {
                var type = world.GetBlock(cell.x, cell.y, cell.z);
                bool show = step > 0 && type != BlockType.Air;
                if (show)
                {
                    var like = Home.Like(type, cell);
                    if (!crack.activeSelf || cell != lastCell || like != lastType) AlignCracks(cell, type);
                    var kind = MineFeel.KindOf(like); bool trunk = kind == MineKind.Wood && MineFeel.IsTrunk(like);
                    if (kind != crackKind || trunk != crackTrunk) { crackKind = kind; crackTrunk = trunk; crackMat.mainTexture = kind != MineKind.Wood ? crackTex : trunk ? trunkTex : boardTex; }
                    if (trunk) { int cx = Mathf.FloorToInt(cell.x / (float)Chunk.S), cz = Mathf.FloorToInt(cell.z / (float)Chunk.S); var ground = world.GetChunk(cx, cz); bool under = ground != null && ground.GroundAt(cell.x - cx * Chunk.S, cell.z - cz * Chunk.S) > cell.y + 2; crackMat.SetVector(RimId, under ? BarkRim * .35f + new Vector4(0f, 0f, 0f, .4f) : BarkRim); }
                    else crackMat.SetVector(RimId, PlainRim);
                    crackMat.SetFloat(ProgressId, step / (float)MineFeel.Steps * .94f);
                    lastType = like;
                }
                if (crack.activeSelf != show) crack.SetActive(show);
            }
            // Everything else: cracks and chips while digging, as ever.
            else if (playing && progress > 0f && world != null)
            {
                var type = world.GetBlock(cell.x, cell.y, cell.z);
                if (!crack.activeSelf || cell != lastCell || Home.Like(type, cell) != lastType) AlignCracks(cell,type);
                crack.SetActive(type != BlockType.Air);
                if (crackKind != MineKind.None) { crackKind = MineKind.None; crackTrunk = false; crackMat.mainTexture = crackTex; crackMat.SetVector(RimId, PlainRim); }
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

            UpdateChips(world, dt, cam);
        }

        void OnDestroy()
        {
            if (crack != null) { Destroy(crack.GetComponent<MeshFilter>().sharedMesh); Destroy(crack); }
            if (crackMat != null) Destroy(crackMat);
            if (crackTex != null) Destroy(crackTex);
            if (boardTex != null) Destroy(boardTex);
            if (trunkTex != null) Destroy(trunkTex);
            if (chipMesh != null) Destroy(chipMesh);
            if (chipThing != null) Destroy(chipThing);
            if (instance == this) instance = null;
        }
    }
}
