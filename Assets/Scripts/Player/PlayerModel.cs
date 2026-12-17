using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The blocky "dude" and the camera views. F5 cycles first person, third person (behind) and
    /// third person (front). The body is hidden in first person.
    /// </summary>
    public sealed class PlayerModel : MonoBehaviour
    {
        public enum View { First, ThirdBack, ThirdFront }
        public View Current { get; private set; } = View.First;

        const float Distance = 4.2f;

        Camera cam;
        PlayerController player;
        BlockInteraction interaction;
        Transform root, head, armL, armR, legL, legR;
        Vector3 lastPos;
        float phase, speedBlend;

        public void Init(Camera camera, BlockInteraction blocks)
        {
            cam = camera;
            interaction = blocks;
            player = GetComponent<PlayerController>();
            Build();
            lastPos = transform.position;
        }

        public void CycleView() => SetView((View)(((int)Current + 1) % 3));

        public void SetView(View v)
        {
            Current = v;
            root.gameObject.SetActive(v != View.First);
        }

        static readonly Color Skin = new Color(0.86f, 0.66f, 0.50f);
        static readonly Color Hair = new Color(0.30f, 0.19f, 0.10f);
        static readonly Color Shirt = new Color(0.22f, 0.62f, 0.72f);
        static readonly Color Pants = new Color(0.25f, 0.28f, 0.60f);
        static readonly Color Shoes = new Color(0.30f, 0.30f, 0.32f);
        static readonly Color Eye = new Color(0.10f, 0.10f, 0.14f);

        Transform Part(string name, Transform parent, Vector3 pivotPos, BoxMesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivotPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        void Build()
        {
            var mat = BoxMesh.WhiteMaterial();
            root = new GameObject("Dude").transform;
            root.SetParent(transform, false);
            root.localScale = Vector3.one * 0.9f;   // 2.0 tall model -> 1.8 tall player

            // Proportions like the classic blocky character: 1.8 tall. Parts pivot at the hip, shoulder and neck.
            var legM = new BoxMesh();
            legM.Add(new Vector3(-0.125f, -0.75f, -0.125f), new Vector3(0.125f, -0.12f, 0.125f), Pants);
            legM.Add(new Vector3(-0.125f, -0.75f, -0.125f), new Vector3(0.125f, -0.62f, 0.125f), Shoes);
            legL = Part("LegL", root, new Vector3(-0.125f, 0.75f, 0f), legM, mat);
            legR = Part("LegR", root, new Vector3(0.125f, 0.75f, 0f), legM, mat);

            var body = new BoxMesh();
            body.Add(new Vector3(-0.25f, 0.75f, -0.125f), new Vector3(0.25f, 1.5f, 0.125f), Shirt);
            Part("Body", root, Vector3.zero, body, mat);

            var armM = new BoxMesh();
            armM.Add(new Vector3(-0.125f, -0.75f, -0.125f), new Vector3(0.125f, 0f, 0.125f), Shirt);
            armM.Add(new Vector3(-0.125f, -0.75f, -0.125f), new Vector3(0.125f, -0.55f, 0.125f), Skin);
            armL = Part("ArmL", root, new Vector3(-0.375f, 1.5f, 0f), armM, mat);
            armR = Part("ArmR", root, new Vector3(0.375f, 1.5f, 0f), armM, mat);

            var headM = new BoxMesh();
            headM.Add(new Vector3(-0.25f, 0f, -0.25f), new Vector3(0.25f, 0.5f, 0.25f), Skin);
            headM.Add(new Vector3(-0.26f, 0.36f, -0.26f), new Vector3(0.26f, 0.52f, 0.26f), Hair);       // hair cap
            headM.Add(new Vector3(-0.26f, 0.05f, -0.26f), new Vector3(0.26f, 0.36f, -0.2f), Hair);       // back of the head (facing -z is the back)
            headM.Add(new Vector3(-0.15f, 0.22f, 0.25f), new Vector3(-0.06f, 0.29f, 0.265f), Eye);      // eyes on the front (+z)
            headM.Add(new Vector3(0.06f, 0.22f, 0.25f), new Vector3(0.15f, 0.29f, 0.265f), Eye);
            head = Part("Head", root, new Vector3(0f, 1.5f, 0f), headM, mat);

            root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (cam == null || gm == null) return;

            if (!gm.InGame)
            {
                if (Current != View.First) SetView(View.First);
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;
                return;
            }

            Animate();
            PlaceCamera();
        }

        void Animate()
        {
            if (root == null || !root.gameObject.activeSelf) { lastPos = transform.position; return; }

            Vector3 d = transform.position - lastPos;
            lastPos = transform.position;
            float speed = Time.deltaTime > 0f ? new Vector2(d.x, d.z).magnitude / Time.deltaTime : 0f;
            speedBlend = Mathf.Lerp(speedBlend, Mathf.Clamp01(speed / 4f), 10f * Time.deltaTime);
            phase += speed * Time.deltaTime * 2.2f;

            float swing = Mathf.Sin(phase) * 50f * speedBlend;
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float armRight = swing;
            if (interaction != null && interaction.SwingTimer > 0f)
                armRight = -Mathf.Sin((1f - interaction.SwingTimer / 0.25f) * Mathf.PI) * 100f - 20f;   // punch / place swing
            armR.localRotation = Quaternion.Euler(armRight, 0f, 0f);

            // Head follows where the camera pivot looks up and down.
            float pitch = player.CameraPivot != null ? player.CameraPivot.localEulerAngles.x : 0f;
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            // The model is parked at the feet, so stand it on the player position.
            root.localPosition = Vector3.zero;
        }

        void PlaceCamera()
        {
            var pivot = player.CameraPivot;
            if (Current == View.First || pivot == null)
            {
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;
                return;
            }

            // Pull the camera back along the view direction, but stop in front of any wall or hill.
            float sign = Current == View.ThirdBack ? -1f : 1f;
            Vector3 back = pivot.forward * sign;
            float dist = Distance;
            var world = VoxelWorld.Instance;
            if (world != null)
            {
                for (float t = 0.3f; t <= Distance; t += 0.1f)
                {
                    Vector3 p = pivot.position + back * (t + 0.25f);
                    var b = world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                    if (b != BlockType.Air && b != BlockType.Water) { dist = Mathf.Max(0.3f, t - 0.1f); break; }
                }
            }
            cam.transform.position = pivot.position + back * dist;
            cam.transform.rotation = Quaternion.LookRotation(-back, Vector3.up);
        }
    }
}
