using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The moving part of a crank: a shaft down into the grinder, and an arm with a wooden handle that turns
    /// 360 / CrankClicksPerTurn degrees per right click (one full turn = one ground ingot). The steel hub stays in
    /// the chunk mesh (a small box, see BlockInfo.IsSmallBox). Only drawn near the player, like the anvil's workpiece.
    /// </summary>
    public sealed class CrankView : MonoBehaviour
    {
        BlockEntity crank;
        Transform head;
        Material material;
        Mesh shaftMesh, headMesh;
        float angle, target;

        internal static void Remove(BlockEntity e)
        {
            if (e.CrankArm == null) return;
            e.CrankArm.gameObject.SetActive(false);
            Destroy(e.CrankArm.gameObject);
            e.CrankArm = null;
        }

        internal static void Refresh(BlockEntity e)
        {
            var gm = GameManager.Instance;
            bool show = gm != null && gm.InGame && gm.Player != null && VoxelWorld.Instance != null &&
                (gm.Player.transform.position - e.Pos).sqrMagnitude < 48 * 48 &&
                VoxelWorld.Instance.IsLoaded(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S);
            if (!show) { Remove(e); return; }
            if (e.CrankArm == null)
            {
                e.CrankArm = new GameObject("Crank arm").AddComponent<CrankView>();
                e.CrankArm.Build(e);
            }
            e.CrankArm.target = StepAngle(e);
        }

        static float StepAngle(BlockEntity e) => Mathf.Repeat(Mathf.Round(e.Progress) * 360f / Mathf.Max(1, PowerSettings.CrankClicksPerTurn), 360f);

        /// <summary>Called right after a click so the arm starts turning at once (not at the next machine tick).</summary>
        internal static void Turned(BlockEntity e)
        {
            if (e.CrankArm != null) e.CrankArm.target = StepAngle(e);
            else Refresh(e);
        }

        void Build(BlockEntity e)
        {
            crank = e;
            transform.SetParent(Machines.Instance.transform, false);
            transform.position = e.Pos + new Vector3(0.5f, 0f, 0.5f);
            Color steel = new Color(0.62f, 0.64f, 0.68f), dark = new Color(0.32f, 0.34f, 0.38f), wood = new Color(0.55f, 0.38f, 0.20f);

            var shaft = new BoxMesh();
            shaft.Add(new Vector3(-0.05f, -0.06f, -0.05f), new Vector3(0.05f, 0.31f, 0.05f), dark);   // into the grinder's lid
            shaftMesh = shaft.ToMesh("Crank shaft");
            gameObject.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material = BoxMesh.WhiteMaterial();

            var arm = new BoxMesh();
            arm.Add(new Vector3(-0.06f, 0.71f, -0.06f), new Vector3(0.06f, 0.80f, 0.06f), dark);     // spindle out of the hub
            arm.Add(new Vector3(-0.08f, 0.80f, -0.055f), new Vector3(0.44f, 0.87f, 0.055f), steel);  // the arm
            arm.Add(new Vector3(0.355f, 0.87f, -0.045f), new Vector3(0.445f, 1.10f, 0.045f), wood);  // the handle
            arm.Add(new Vector3(0.34f, 1.10f, -0.06f), new Vector3(0.46f, 1.14f, 0.06f), new Color(0.44f, 0.30f, 0.16f));
            headMesh = arm.ToMesh("Crank arm");
            head = new GameObject("Turning arm").transform;
            head.SetParent(transform, false);
            head.gameObject.AddComponent<MeshFilter>().sharedMesh = headMesh;
            head.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            angle = target = StepAngle(e);
            head.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        void Update()
        {
            if (crank == null) return;
            // Always turn forward, never back, to the next step (a quick, easing turn).
            float left = Mathf.Repeat(target - angle, 360f);
            if (left < 0.01f) return;
            angle = Mathf.Repeat(angle + Mathf.Min(left, Mathf.Max(left * 10f, 90f) * Time.deltaTime), 360f);
            head.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        void OnDestroy()
        {
            if (shaftMesh != null) Destroy(shaftMesh);
            if (headMesh != null) Destroy(headMesh);
            if (material != null) { Destroy(material.mainTexture); Destroy(material); }
        }
    }
}
