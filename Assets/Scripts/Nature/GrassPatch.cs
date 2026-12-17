using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A patch of grass tufts that sit on the ground. Each tuft is two crossed, slightly bent
    /// blades-bundles drawn from both sides. The whole patch is a single mesh per shade of green, so thousands of
    /// tufts cost almost nothing. Standalone: it does not read or change the voxel world.
    /// If a collider is below a tuft it sits on it; otherwise it sits at this object's height.
    /// </summary>
    public class GrassPatch : MonoBehaviour
    {
        public int seed = 1;
        public Vector2 size = new Vector2(20f, 20f);
        [Tooltip("Tufts per square block.")]
        [Range(0.1f, 6f)] public float density = 2f;
        public Vector2 tuftHeight = new Vector2(0.35f, 0.8f);
        public float tuftWidth = 0.45f;
        public bool snapToGround = true;

        static readonly Color[] Greens =
        {
            new Color(0.27f, 0.55f, 0.18f),
            new Color(0.34f, 0.63f, 0.20f),
            new Color(0.22f, 0.47f, 0.16f),
        };

        void Start() { Rebuild(); }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }

            var rng = new System.Random(seed);
            int total = Mathf.RoundToInt(size.x * size.y * density);
            var verts = new List<Vector3>[Greens.Length];
            var tris = new List<int>[Greens.Length];
            for (int i = 0; i < Greens.Length; i++) { verts[i] = new List<Vector3>(); tris[i] = new List<int>(); }

            for (int n = 0; n < total; n++)
            {
                float lx = ((float)rng.NextDouble() - 0.5f) * size.x;
                float lz = ((float)rng.NextDouble() - 0.5f) * size.y;
                float ly = 0f;
                if (snapToGround)
                {
                    Vector3 from = transform.TransformPoint(new Vector3(lx, 50f, lz));
                    RaycastHit hit;
                    if (Physics.Raycast(from, Vector3.down, out hit, 200f))
                        ly = transform.InverseTransformPoint(hit.point).y;
                }
                int shade = rng.Next(Greens.Length);
                float h = Mathf.Lerp(tuftHeight.x, tuftHeight.y, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * Mathf.PI;
                AddTuft(verts[shade], tris[shade], new Vector3(lx, ly, lz), h, yaw, (float)rng.NextDouble() - 0.5f);
            }

            for (int i = 0; i < Greens.Length; i++)
            {
                if (verts[i].Count == 0) continue;
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts[i]);
                mesh.SetTriangles(tris[i], 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject("Grass " + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = BlockMesh.MakeMaterial(Greens[i]);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Two crossed quads. Each is narrow at the top (a pointed blade bundle), leaning a bit.
        void AddTuft(List<Vector3> v, List<int> t, Vector3 p, float h, float yaw, float lean)
        {
            for (int q = 0; q < 2; q++)
            {
                float a = yaw + q * Mathf.PI * 0.5f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (tuftWidth * 0.5f);
                Vector3 bend = new Vector3(-side.z, 0f, side.x).normalized * (lean * h * 0.5f);
                int s = v.Count;
                v.Add(p - side);
                v.Add(p + side);
                v.Add(p + side * 0.15f + Vector3.up * h + bend);
                v.Add(p - side * 0.15f + Vector3.up * h + bend);
                // front
                t.Add(s); t.Add(s + 3); t.Add(s + 2);
                t.Add(s); t.Add(s + 2); t.Add(s + 1);
                // back (so it shows from both sides, with no special shader)
                t.Add(s); t.Add(s + 2); t.Add(s + 3);
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
            }
        }
    }
}
