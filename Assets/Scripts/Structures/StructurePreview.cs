using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Shows structure blueprints so you can judge their look. Put it on an empty GameObject in any
    /// scene (not the world scene), press Play, or right-click the component header and choose Rebuild.
    /// It lays out every structure in a row (buried ones are drawn without the surrounding rock, so
    /// you see their rooms). Green boxes are goblins, magenta is the way in from the surface.
    /// Nothing is placed in the real world.
    /// </summary>
    public class StructurePreview : MonoBehaviour
    {
        public int seed = 1;
        public float spacing = 4f;

        void Start() { Rebuild(); }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            float x = 0f;
            foreach (var kind in StructureCatalog.All)
            {
                var bp = StructureCatalog.Generate(kind, seed);
                var go = Build(bp);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(x, 0f, 0f);
                x += bp.Size.x + spacing;
            }
        }

        public static GameObject Build(StructureBlueprint bp)
        {
            var root = new GameObject(bp.Name + " " + bp.Seed);
            var shader = Shader.Find("Sprites/Default");
            foreach (var blk in bp.Blocks)
            {
                if (blk.Block == BlockType.Air) continue;
                // Buried shells are mostly solid rock; only draw their wall faces facing a room.
                if (bp.Layer != StructureLayer.Surface && !TouchesOpen(bp, blk.Pos)) continue;
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.name = blk.Block.ToString();
                cube.transform.SetParent(root.transform, false);
                cube.transform.localPosition = new Vector3(blk.Pos.x + 0.5f, blk.Pos.y + 0.5f, blk.Pos.z + 0.5f);
                float s = BlockInfo.IsSmallBox(blk.Block) ? 0.3f : 1f;
                cube.transform.localScale = Vector3.one * s;
                Paint(cube, shader, ColorOf(blk.Block));
            }
            foreach (var m in bp.Markers)
            {
                if (m.Kind == MarkerKind.LootCrate) continue;
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.name = m.Kind + " " + m.Tag;
                cube.transform.SetParent(root.transform, false);
                bool goblin = m.Kind == MarkerKind.GoblinSpawn;
                cube.transform.localScale = goblin ? new Vector3(0.6f, 1.2f, 0.6f) : new Vector3(1.6f, 0.4f, 1.6f);
                cube.transform.localPosition = new Vector3(m.Pos.x + 0.5f, m.Pos.y + (goblin ? 0.6f : 0.2f), m.Pos.z + 0.5f);
                Paint(cube, shader, goblin ? new Color(0.2f, 0.8f, 0.2f) : new Color(0.9f, 0.2f, 0.8f));
            }
            return root;
        }

        static bool TouchesOpen(StructureBlueprint bp, Vector3Int p)
        {
            foreach (var d in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) })
            {
                BlockType nb;
                if (bp.TryGet(p + d, out nb) && (nb == BlockType.Air || !BlockInfo.IsOpaque(nb))) return true;
            }
            return false;
        }

        static void Paint(GameObject go, Shader shader, Color c)
        {
            var mat = new Material(shader) { color = c };
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public static Color ColorOf(BlockType b)
        {
            switch (b)
            {
                case BlockType.Planks: return new Color(0.62f, 0.45f, 0.25f);
                case BlockType.Log: return new Color(0.36f, 0.24f, 0.13f);
                case BlockType.Glass: return new Color(0.7f, 0.88f, 0.95f);
                case BlockType.SoftStone: return new Color(0.55f, 0.58f, 0.62f);
                case BlockType.Stone: return new Color(0.42f, 0.42f, 0.44f);
                case BlockType.Crate: return new Color(0.80f, 0.62f, 0.30f);
                case BlockType.Torch: return new Color(1f, 0.85f, 0.2f);
                case BlockType.CraftingTable: return new Color(0.50f, 0.34f, 0.18f);
                default: return Color.gray;
            }
        }
    }
}
