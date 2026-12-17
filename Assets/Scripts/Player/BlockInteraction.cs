using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Breaking (left mouse) and placing (right mouse) blocks. Reach is 6 blocks. In survival, broken blocks
    /// go into the inventory and placing uses up the selected item; in dev mode nothing is used up.
    /// </summary>
    public sealed class BlockInteraction : MonoBehaviour
    {
        public const float Reach = 6f;
        const float Repeat = 0.22f;

        public float SwingTimer { get; private set; }   // > 0 while the arm swings (used by the character model)

        GameManager gm;
        PlayerController player;
        GameObject highlight;
        float cooldown;

        void Awake()
        {
            gm = GameManager.Instance;
            player = GetComponent<PlayerController>();

            var box = new BoxMesh();
            const float t = 0.02f, lo = -0.004f, hi = 1.004f;
            for (int a = 0; a < 3; a++)                 // 12 thin edges: 4 along each axis
                for (int i = 0; i < 4; i++)
                {
                    float p = (i & 1) == 0 ? lo : hi - t, q = (i & 2) == 0 ? lo : hi - t;
                    Vector3 min = a == 0 ? new Vector3(lo, p, q) : a == 1 ? new Vector3(p, lo, q) : new Vector3(p, q, lo);
                    Vector3 max = a == 0 ? new Vector3(hi, p + t, q + t) : a == 1 ? new Vector3(p + t, hi, q + t) : new Vector3(p + t, q + t, hi);
                    box.Add(min, max, new Color(0.05f, 0.05f, 0.05f), false);
                }
            highlight = new GameObject("BlockHighlight");
            highlight.AddComponent<MeshFilter>().sharedMesh = box.ToMesh("Highlight");
            highlight.AddComponent<MeshRenderer>().sharedMaterial = BoxMesh.WhiteMaterial();
            highlight.SetActive(false);
        }

        static bool IsSolid(BlockType b) => b != BlockType.Air && b != BlockType.Water;

        /// <summary>Walks a ray through the block grid. Returns the first solid block; 'before' is the cell the ray was in just before it.</summary>
        public static bool Raycast(VoxelWorld world, Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out Vector3Int before)
        {
            cell = Vector3Int.FloorToInt(origin);
            before = cell;
            if (IsSolid(world.GetBlock(cell.x, cell.y, cell.z))) return true;

            var step = new Vector3Int(dir.x > 0 ? 1 : -1, dir.y > 0 ? 1 : -1, dir.z > 0 ? 1 : -1);
            var delta = new Vector3(
                dir.x == 0 ? float.MaxValue : Mathf.Abs(1f / dir.x),
                dir.y == 0 ? float.MaxValue : Mathf.Abs(1f / dir.y),
                dir.z == 0 ? float.MaxValue : Mathf.Abs(1f / dir.z));
            var max = new Vector3(
                dir.x == 0 ? float.MaxValue : (step.x > 0 ? cell.x + 1 - origin.x : origin.x - cell.x) * delta.x,
                dir.y == 0 ? float.MaxValue : (step.y > 0 ? cell.y + 1 - origin.y : origin.y - cell.y) * delta.y,
                dir.z == 0 ? float.MaxValue : (step.z > 0 ? cell.z + 1 - origin.z : origin.z - cell.z) * delta.z);

            for (int i = 0; i < 64; i++)
            {
                int axis = max.x < max.y ? (max.x < max.z ? 0 : 2) : (max.y < max.z ? 1 : 2);
                if (max[axis] > maxDist) return false;
                before = cell;
                cell[axis] += step[axis];
                max[axis] += delta[axis];
                if (IsSolid(world.GetBlock(cell.x, cell.y, cell.z))) return true;
            }
            return false;
        }

        void Update()
        {
            if (SwingTimer > 0f) SwingTimer -= Time.deltaTime;
            cooldown -= Time.deltaTime;

            bool active = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !player.Frozen;
            var world = VoxelWorld.Instance;
            if (!active || world == null || player.CameraPivot == null) { highlight.SetActive(false); return; }

            Vector3 origin = player.CameraPivot.position, dir = player.CameraPivot.forward;
            if (!Raycast(world, origin, dir, Reach, out var cell, out var before))
            {
                highlight.SetActive(false);
                return;
            }
            highlight.SetActive(true);
            highlight.transform.position = new Vector3(cell.x, cell.y, cell.z);

            bool left = Input.GetMouseButton(0), right = Input.GetMouseButton(1);
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) cooldown = 0f;
            if (cooldown > 0f || (!left && !right)) return;

            if (left) Break(world, cell);
            else Place(world, cell, before);
        }

        void Break(VoxelWorld world, Vector3Int cell)
        {
            if (cell.y <= 0) return;                         // the bottom layer of the world cannot be dug
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            if (!world.SetBlock(cell.x, cell.y, cell.z, BlockType.Air)) return;
            if (!player.DevMode) gm.Inventory.Add(type, 1);
            cooldown = Repeat;
            SwingTimer = 0.25f;
        }

        void Place(VoxelWorld world, Vector3Int hit, Vector3Int at)
        {
            var type = gm.Inventory.SelectedBlock;
            if (type == BlockType.Air || type == BlockType.Water) return;
            if (at == hit) return;                           // eye is inside a block: nowhere sensible to place
            if (at.y < 0 || at.y >= Chunk.H) return;
            var existing = world.GetBlock(at.x, at.y, at.z);
            if (existing != BlockType.Air && existing != BlockType.Water) return;
            if (OverlapsPlayer(at)) return;
            if (!world.SetBlock(at.x, at.y, at.z, type)) return;
            if (!player.DevMode) gm.Inventory.TakeSelected();
            cooldown = Repeat;
            SwingTimer = 0.25f;
        }

        bool OverlapsPlayer(Vector3Int b)
        {
            const float hw = 0.3f, height = 1.8f;
            Vector3 p = transform.position;
            return b.x < p.x + hw && b.x + 1 > p.x - hw &&
                   b.z < p.z + hw && b.z + 1 > p.z - hw &&
                   b.y < p.y + height && b.y + 1 > p.y;
        }

        void OnDestroy() { if (highlight != null) Destroy(highlight); }
    }
}
