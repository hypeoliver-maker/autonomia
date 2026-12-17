using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Grass tufts on the voxel world's grass blocks around the player. Each tuft is two crossed,
    /// bent blades-bundles, drawn from both sides, darker at the foot and lighter at the tip. All tufts are
    /// one mesh, rebuilt when the player has walked a good bit away from where it was last built.
    /// Where a tuft goes depends only on block coordinates, so the grass stays put when you come back.
    /// Added to the game by NatureManager.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        public int radius = 30;                 // blocks around the player that get grass
        public float rebuildDistance = 10f;     // rebuild after the player moves this far
        public Vector2 tuftHeight = new Vector2(0.35f, 0.75f);
        public float tuftWidth = 0.5f;

        static readonly Color[] Greens =
        {
            new Color(0.30f, 0.58f, 0.20f),
            new Color(0.36f, 0.66f, 0.22f),
            new Color(0.26f, 0.50f, 0.18f),
        };

        Transform player;
        Mesh mesh;
        MeshFilter mf;
        Vector3 builtAt;
        bool built;
        float cooldown;

        readonly List<Vector3> verts = new List<Vector3>(16384);
        readonly List<Color> colors = new List<Color>(16384);
        readonly List<int> tris = new List<int>(32768);

        void Start()
        {
            var go = new GameObject("Grass");
            go.transform.SetParent(transform, false);
            mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // Same shader as the terrain, so grass gets the same fog and night dimming. A white texture, tinted by vertex colours.
            var shader = Resources.Load<Shader>("VoxelUnlit");
            mr.sharedMaterial = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { mainTexture = Texture2D.whiteTexture };
            mesh = new Mesh { name = "Grass", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mf.sharedMesh = mesh;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.World == null || gm.World.Generator == null) return;
            if (player == null) { player = gm.Player != null ? gm.Player.transform : null; if (player == null) return; }

            cooldown -= Time.unscaledDeltaTime;
            if (cooldown > 0f) return;
            Vector3 p = player.position;
            if (built && (p - builtAt).sqrMagnitude < rebuildDistance * rebuildDistance && gm.World.Seed == builtSeed) return;
            cooldown = 0.4f;
            Rebuild(gm.World, p);
            builtAt = p;
            builtSeed = gm.World.Seed;
            built = true;
        }

        int builtSeed;

        void Rebuild(VoxelWorld world, Vector3 center)
        {
            verts.Clear(); colors.Clear(); tris.Clear();
            int cx = Mathf.FloorToInt(center.x), cz = Mathf.FloorToInt(center.z);
            uint seed = Noise.SubSeed(world.Seed, 110);
            int r2 = radius * radius;

            for (int z = cz - radius; z <= cz + radius; z++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx, dz = z - cz;
                    if (dx * dx + dz * dz > r2) continue;
                    uint h = Noise.Mix(seed ^ Noise.Mix(unchecked((uint)x * 0x27d4eb2du + 5u)) ^ Noise.Mix(unchecked((uint)z * 0x165667b1u + 9u)));
                    int count = (int)(h & 3u); // 0..3 tufts in this block
                    if (count == 0) continue;

                    BlockType surface; int y;
                    if (!NatureGround.TopSurface(world, x, z, out surface, out y)) continue;
                    if (surface != BlockType.Grass) continue;

                    for (int k = 0; k < count; k++)
                    {
                        uint hk = Noise.Mix(h + (uint)k * 0x9E3779B9u + 1u);
                        float fx = x + (hk & 0xFF) / 256f;
                        float fz = z + ((hk >> 8) & 0xFF) / 256f;
                        float height = Mathf.Lerp(tuftHeight.x, tuftHeight.y, ((hk >> 16) & 0xFF) / 255f);
                        float yaw = ((hk >> 24) & 0xFF) / 255f * Mathf.PI;
                        int shade = (int)((hk >> 3) % (uint)Greens.Length);
                        AddTuft(new Vector3(fx, y, fz), height, yaw, Greens[shade]);
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        // Two crossed quads, narrow at the top, each leaning a little; both sides drawn.
        void AddTuft(Vector3 p, float h, float yaw, Color green)
        {
            Color foot = green * 0.7f; foot.a = 1f;
            Color tip = green * 1.15f; tip.a = 1f;
            for (int q = 0; q < 2; q++)
            {
                float a = yaw + q * Mathf.PI * 0.5f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (tuftWidth * 0.5f);
                Vector3 bend = new Vector3(-side.z, 0f, side.x).normalized * (0.12f * h);
                int s = verts.Count;
                verts.Add(p - side); colors.Add(foot);
                verts.Add(p + side); colors.Add(foot);
                verts.Add(p + side * 0.15f + Vector3.up * h + bend); colors.Add(tip);
                verts.Add(p - side * 0.15f + Vector3.up * h + bend); colors.Add(tip);
                tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }
        }
    }
}
