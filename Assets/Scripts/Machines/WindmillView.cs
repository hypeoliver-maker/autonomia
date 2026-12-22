using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The turbine of a windmill: a hub and three blades in front of it, turning as fast as it is making power. Only there
    /// while a turbine is fitted, and only drawn near the player. The mast and housing are the block itself.
    /// </summary>
    public sealed class WindmillView : MonoBehaviour
    {
        const float TurnsPerSecond = 0.75f;   // at full output

        BlockEntity mill;
        Transform rotor;
        Material material;
        Mesh mesh, bladeMesh;
        Vector3Int facing;
        float angle;

        internal static void Remove(BlockEntity e)
        {
            if (e.Rotor == null) return;
            e.Rotor.gameObject.SetActive(false);
            Destroy(e.Rotor.gameObject);
            e.Rotor = null;
        }

        internal static void Refresh(BlockEntity e)
        {
            var gm = GameManager.Instance;
            bool show = gm != null && gm.InGame && gm.Player != null && VoxelWorld.Instance != null &&
                e.Slots[Machines.TurbineSlot].id == (ushort)ItemId.WindTurbine &&
                (gm.Player.transform.position - e.Pos).sqrMagnitude < 96 * 96 &&
                VoxelWorld.Instance.IsLoaded(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S);
            if (!show || (e.Rotor != null && e.Rotor.facing != e.Facing)) Remove(e);
            if (!show || e.Rotor != null) return;
            e.Rotor = new GameObject("Wind turbine").AddComponent<WindmillView>();
            e.Rotor.Build(e);
        }

        void Build(BlockEntity e)
        {
            mill = e;
            facing = e.Facing;
            var forward = (Vector3)(facing == Vector3Int.zero ? Vector3Int.forward : facing);
            transform.SetParent(Machines.Instance.transform, false);
            transform.position = e.Pos + new Vector3(0.5f, 0.5f, 0.5f) + forward * 0.5f;
            transform.rotation = Quaternion.LookRotation(forward);

            Color steel = new Color(0.78f, 0.81f, 0.83f), dark = new Color(0.30f, 0.33f, 0.36f), red = new Color(0.75f, 0.25f, 0.18f);
            var box = new BoxMesh();
            box.Add(new Vector3(-0.07f, -0.07f, 0f), new Vector3(0.07f, 0.07f, 0.20f), dark);      // axle
            box.Add(new Vector3(-0.14f, -0.14f, 0.14f), new Vector3(0.14f, 0.14f, 0.30f), steel);  // hub
            box.Add(new Vector3(-0.06f, -0.06f, 0.30f), new Vector3(0.06f, 0.06f, 0.36f), red);    // nose
            mesh = box.ToMesh("Turbine hub");
            material = BoxMesh.WhiteMaterial();
            var blade = new BoxMesh();
            blade.Add(new Vector3(-0.05f, 0.10f, 0.19f), new Vector3(0.05f, 0.45f, 0.24f), dark);    // spar
            blade.Add(new Vector3(-0.10f, 0.40f, 0.19f), new Vector3(0.11f, 1.20f, 0.23f), steel);   // vane
            blade.Add(new Vector3(-0.10f, 1.20f, 0.19f), new Vector3(0.11f, 1.34f, 0.23f), red);     // tip
            bladeMesh = blade.ToMesh("Turbine blade");

            rotor = new GameObject("Rotor").transform;
            rotor.SetParent(transform, false);
            rotor.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            rotor.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            for (int i = 0; i < 3; i++)
            {
                var part = new GameObject("Blade").transform;
                part.SetParent(rotor, false);
                part.localRotation = Quaternion.Euler(0f, 0f, i * 120f);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            angle = (e.Pos.x * 37 + e.Pos.z * 17) % 120;   // neighbours do not turn in step
            rotor.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (mill == null || gm == null || (gm.Paused && !Net.Online)) return;
            float share = Machines.WindmillOutputW(mill) / WindmillSettings.PeakW;
            if (share <= 0f) return;
            angle = Mathf.Repeat(angle + Time.deltaTime * 360f * TurnsPerSecond * share, 360f);
            rotor.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        void OnDestroy()
        {
            if (bladeMesh != null) Destroy(bladeMesh);
            if (mesh != null) Destroy(mesh);
            if (material != null) { Destroy(material.mainTexture); Destroy(material); }
        }
    }
}
