using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which way a placed machine faces (Oliver, 20 Dec 2026): its front turns toward the side the player placed it
    /// from, instead of always looking along z. Stored on the block entity (saved with it); machines from older saves
    /// have no facing and keep the old look (front on both z sides). The mesher asks FrontFace for the face to draw
    /// the front picture on; the other three sides get the service panel.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>The horizontal side facing the player who stands looking along 'look' (the opposite of where they look).</summary>
        public static Vector3Int TowardViewer(Vector3 look) => Mathf.Abs(look.x) > Mathf.Abs(look.z)
            ? (look.x > 0 ? Vector3Int.left : Vector3Int.right)
            : (look.z > 0 ? Vector3Int.back : Vector3Int.forward);

        /// <summary>Remembers the facing of the machine at pos (call right after placing it, inside a world batch).</summary>
        public void SetFacing(Vector3Int pos, Vector3Int facing)
        {
            if (entities.TryGetValue(pos, out var e)) e.Facing = facing;
        }

        /// <summary>The facing of the machine at pos, zero if none was stored (older saves, blocks without a front).</summary>
        public Vector3Int FacingAt(Vector3Int pos)
        {
            lock (Guard) return entities.TryGetValue(pos, out var e) ? e.Facing : Vector3Int.zero;
        }

        /// <summary>
        /// The mesher face (2 +x, 3 -x, 4 +z, 5 -z) that shows this block's front, or -1 for the old look.
        /// Meshing must not create entities, so this only reads.
        /// </summary>
        public static int FrontFace(BlockType type, int x, int y, int z)
        {
            if (Instance == null || !IsEntityBlock(type)) return -1;
            return FaceOf(Instance.FacingAt(new Vector3Int(x, y, z)));
        }

        /// <summary>The mesher face (2 +x, 3 -x, 4 +z, 5 -z) for a facing, -1 for none.</summary>
        public static int FaceOf(Vector3Int f) => f.x > 0 ? 2 : f.x < 0 ? 3 : f.z > 0 ? 4 : f.z < 0 ? 5 : -1;
    }
}
