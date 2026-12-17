using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Shows tree blueprints so you can judge their look. Put it on an empty GameObject in any
    /// scene (not the world scene's generator), press Play, or right-click the component header and
    /// choose Rebuild. It spawns a row of trees with different seeds. Nothing is placed in the real world.
    /// </summary>
    public class TreePreview : MonoBehaviour
    {
        public TreeSpecies species = TreeSpecies.Oak;
        public int firstSeed = 1;
        [Range(1, 12)] public int count = 5;
        public float spacing = 16f;
        public float blockSize = 1f;

        static readonly Color Bark = new Color(0.36f, 0.24f, 0.13f);
        static readonly Color BranchWood = new Color(0.45f, 0.31f, 0.18f);
        static readonly Color Leaf = new Color(0.20f, 0.46f, 0.17f);
        static readonly Color LeafLight = new Color(0.36f, 0.62f, 0.22f);
        static readonly Color PineLeaf = new Color(0.10f, 0.33f, 0.20f);
        static readonly Color PineLeafLight = new Color(0.18f, 0.45f, 0.26f);

        void Start() { Rebuild(); }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            for (int i = 0; i < count; i++)
            {
                var tree = TreeBlueprint.Generate(species, firstSeed + i);
                var go = BuildTree(tree, blockSize);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(i * spacing, 0f, 0f);
            }
        }

        /// <summary>Builds a visible tree object from a blueprint. Origin = the south-west corner of the trunk, on the ground.</summary>
        public static GameObject BuildTree(TreeBlueprint tree, float blockSize)
        {
            var root = new GameObject("Tree " + tree.Species + " " + tree.Seed);
            bool pine = tree.Species == TreeSpecies.Pine;

            var all = new HashSet<Vector3Int>();
            var byPart = new Dictionary<TreePart, List<Vector3Int>>();
            foreach (var v in tree.Voxels)
            {
                all.Add(v.Pos);
                List<Vector3Int> list;
                if (!byPart.TryGetValue(v.Part, out list)) byPart[v.Part] = list = new List<Vector3Int>();
                list.Add(v.Pos);
            }

            foreach (var kv in byPart)
            {
                Color col;
                switch (kv.Key)
                {
                    case TreePart.Trunk: col = Bark; break;
                    case TreePart.Branch: col = BranchWood; break;
                    case TreePart.LeavesLight: col = pine ? PineLeafLight : LeafLight; break;
                    default: col = pine ? PineLeaf : Leaf; break;
                }
                var part = new GameObject(kv.Key.ToString());
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = BlockMesh.Build(kv.Value, all, blockSize, Vector3.zero);
                part.AddComponent<MeshRenderer>().sharedMaterial = BlockMesh.MakeMaterial(col);
            }
            return root;
        }
    }
}
