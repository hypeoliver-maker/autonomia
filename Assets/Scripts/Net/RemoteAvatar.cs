using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Another player as seen in your world: a plain blocky figure (body, head, arms) in a colour picked from their id,
    /// with their name above it. Placeholder look; it slides smoothly toward the positions the network sends.
    /// </summary>
    public sealed class RemoteAvatar : MonoBehaviour
    {
        string playerName;
        Vector3 target;
        float targetYaw, pitch;
        bool crouching, dead, placed;
        Transform head;
        static Material material;

        public static RemoteAvatar Create(string name, string id)
        {
            var go = new GameObject("Player " + name);
            var a = go.AddComponent<RemoteAvatar>();
            a.playerName = name;
            a.Build(ColourFor(id));
            return a;
        }

        static Color ColourFor(string id)
        {
            int h = 17;
            unchecked { foreach (char c in id ?? "") h = h * 31 + c; }
            return Color.HSVToRGB(((h & 0x7fffffff) % 360) / 360f, 0.55f, 0.85f);
        }

        void Build(Color shirt)
        {
            if (material == null) material = BoxMesh.WhiteMaterial();
            var skin = new Color(0.85f, 0.68f, 0.52f);
            var trousers = new Color(0.22f, 0.25f, 0.38f);
            var body = new BoxMesh();
            body.Add(new Vector3(-0.25f, 0f, -0.12f), new Vector3(-0.01f, 0.75f, 0.12f), trousers);    // legs
            body.Add(new Vector3(0.01f, 0f, -0.12f), new Vector3(0.25f, 0.75f, 0.12f), trousers);
            body.Add(new Vector3(-0.25f, 0.75f, -0.14f), new Vector3(0.25f, 1.45f, 0.14f), shirt);     // body
            body.Add(new Vector3(-0.42f, 0.8f, -0.1f), new Vector3(-0.26f, 1.45f, 0.1f), shirt);      // arms
            body.Add(new Vector3(0.26f, 0.8f, -0.1f), new Vector3(0.42f, 1.45f, 0.1f), shirt);
            Part("Body", body, transform);

            head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0f, 1.47f, 0f);
            var h = new BoxMesh();
            h.Add(new Vector3(-0.22f, 0f, -0.22f), new Vector3(0.22f, 0.44f, 0.22f), skin);
            h.Add(new Vector3(-0.13f, 0.22f, 0.221f), new Vector3(-0.05f, 0.29f, 0.23f), Color.black);   // eyes, so you see where they look
            h.Add(new Vector3(0.05f, 0.22f, 0.221f), new Vector3(0.13f, 0.29f, 0.23f), Color.black);
            Part("Face", h, head);
        }

        static void Part(string name, BoxMesh box, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = box.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>What this player wears (item ids by EquipSlot), as the host last reported it.</summary>
        public ushort[] Equip = new ushort[Armor.SlotCount];
        public string DisplayName => playerName;

        public static readonly System.Collections.Generic.List<RemoteAvatar> All = new System.Collections.Generic.List<RemoteAvatar>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        /// <summary>0 on foot, 1 sitting in a standing rocket, 2 flying: then they are inside it, and in the air this carries the model.</summary>
        public byte Ride;
        GameObject ship;

        public void Set(Vector3 position, float yaw, float lookPitch, bool crouch, bool isDead)
        {
            target = position;
            targetYaw = yaw;
            pitch = lookPitch;
            crouching = crouch;
            dead = isDead;
            if (!placed) { placed = true; transform.position = position; transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime * 14f);
            if ((target - transform.position).sqrMagnitude > 60f * 60f) transform.position = target;   // gone somewhere else (a rocket, home): no gliding through the world
            transform.position = Vector3.Lerp(transform.position, target, k);
            foreach (Transform part in transform) if (ship == null || part != ship.transform) { if (part.gameObject.activeSelf != (Ride == 0)) part.gameObject.SetActive(Ride == 0); }
            if (Ride == 2)
            {
                if (ship == null) { ship = RocketView.Build("Rocket"); ship.transform.SetParent(transform, false); }
                ship.transform.rotation = Quaternion.identity;
                RocketView.Burn(ship, 0.9f);
            }
            else if (ship != null) { Destroy(ship); ship = null; }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, targetYaw, 0f), k);
            transform.localScale = new Vector3(1f, dead ? 0.15f : crouching ? 0.85f : 1f, 1f);
            if (head != null) head.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f), 0f, 0f);
        }

        /// <summary>The name above the head (called from OnGUI).</summary>
        public void DrawName()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var world = transform.position + Vector3.up * 2.15f;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f || sp.z > 64f) return;
            float w = 160f;
            var r = new Rect(sp.x - w / 2f, Screen.height - sp.y - 12f, w, 24f);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 14 };
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), playerName, style);
            style.normal.textColor = Color.white;
            GUI.Label(r, playerName, style);
        }

        void OnDestroy()
        {
            if (ship != null) ship.transform.SetParent(null); if (ship != null) Destroy(ship);   // its mesh is shared by all rockets
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
        }
    }
}
