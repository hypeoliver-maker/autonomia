using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Another player as seen in your world: their own figure (Character/PlayerFigure.cs) with the look, class, armor and item they have,
    /// and their name above it. It slides smoothly toward the positions the network sends and walks by how fast it moves.
    /// </summary>
    public sealed class RemoteAvatar : MonoBehaviour
    {
        string playerName, playerId;
        Vector3 target, last;
        float targetYaw, pitch, nextSky;
        bool crouching, dead, placed;
        PlayerFigure figure;
        Vector2 walk;
        float up;

        public static RemoteAvatar Create(string name, string id)
        {
            var go = new GameObject("Player " + name);
            var a = go.AddComponent<RemoteAvatar>();
            a.playerName = name;
            a.playerId = id;
            a.figure = PlayerFigure.Create(name, go.transform, Appearance.Of(0, id), PlayerClass.Survivor);
            return a;
        }

        /// <summary>What this player wears (item ids by EquipSlot), as the host last reported it.</summary>
        public ushort[] Equip = new ushort[Armor.SlotCount];
        public string DisplayName => playerName;
        public PlayerFigure Figure => figure;

        public static readonly System.Collections.Generic.List<RemoteAvatar> All = new System.Collections.Generic.List<RemoteAvatar>();
        /// <summary>The look and class it is drawn with.</summary>
        public Appearance Shown { get; private set; }
        public PlayerClass ShownClass { get; private set; }
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        /// <summary>0 on foot, 1 sitting in a standing rocket, 2 flying: then they are inside it, and in the air this carries the model.</summary>
        public byte Ride;
        GameObject ship, trolley;

        /// <summary>Who they are and what they hold. swinging: their arm is hitting or using something.</summary>
        public void Show(int look, PlayerClass cls, ushort held, bool swinging)
        {
            Shown = Appearance.Of(look, playerId); ShownClass = cls;
            figure.Dress(Shown, cls);
            figure.Wear(Equip);
            figure.Hold(held);
            if (swinging && !figure.Swinging) figure.Swing();
        }

        public void Set(Vector3 position, float yaw, float lookPitch, bool crouch, bool isDead, bool block = false)
        {
            blocking = block;
            target = position;
            targetYaw = yaw;
            pitch = lookPitch;
            crouching = crouch;
            dead = isDead;
            if (!placed) { placed = true; transform.position = last = position; transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
        }

        void Update()
        {
            float dt = Time.deltaTime, k = 1f - Mathf.Exp(-dt * 14f);
            if ((target - transform.position).sqrMagnitude > 60f * 60f) transform.position = last = target;   // gone somewhere else (a rocket, home): no gliding through the world
            transform.position = Vector3.Lerp(transform.position, target, k);
            bool seen = Ride == 0 || Ride == 3;   // 3: on a zip line, hanging in plain view
            if (figure.gameObject.activeSelf != seen) figure.gameObject.SetActive(seen);
            if (Ride == 3 && trolley == null) { trolley = ZipView.Trolley(true); trolley.transform.SetParent(transform, false); trolley.transform.localPosition = Vector3.up * ZipSettings.Hang; }
            else if (Ride != 3 && trolley != null) { Destroy(trolley); trolley = null; }
            if (Ride == 2)
            {
                if (ship == null) { ship = RocketView.Build("Rocket"); ship.transform.SetParent(transform, false); }
                ship.transform.rotation = Quaternion.identity;
                RocketView.Burn(ship, 0.9f);
            }
            else if (ship != null) { Destroy(ship); ship = null; }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, targetYaw, 0f), k);
            if (dt > 0.0001f)
            {
                var v = Quaternion.Inverse(transform.rotation) * ((transform.position - last) / dt);
                walk = Vector2.Lerp(walk, Vector2.ClampMagnitude(new Vector2(v.x, v.z), 9f), 1f - Mathf.Exp(-dt * 12f));
                up = Mathf.Lerp(up, Mathf.Clamp(v.y, -20f, 20f), 1f - Mathf.Exp(-dt * 12f));
                last = transform.position;
            }
            if (Ride != 0 && Ride != 3) return;
            if (Ride == 3) { walk = Vector2.zero; up = 0f; }
            figure.Animate(new PlayerFigure.Motion { Walk = walk, Up = up, Pitch = pitch, Crouching = crouching || Ride == 3, Blocking = blocking, Dead = dead }, dt);
            if (Time.time >= nextSky)
            {
                nextSky = Time.time + 0.4f;
                figure.SetSky(SkyOver(VoxelWorld.Instance, transform.position + Vector3.up));
                if (trolley != null) trolley.GetComponent<MeshFilter>().sharedMesh = ZipView.TrolleyMesh(true, ZipView.Under(transform.position + Vector3.up));
            }
        }

        /// <summary>1 on the ground, 0 from about nine blocks under it.</summary>
        static float SkyOver(VoxelWorld w, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            if (w == null || w.Generator == null || (uint)x >= WorldSettings.SizeBlocks || (uint)z >= WorldSettings.SizeBlocks || !w.IsLoaded(x / Chunk.S, z / Chunk.S)) return 1f;
            return 1f - Mathf.InverseLerp(2f, 9f, w.GetChunk(x / Chunk.S, z / Chunk.S).GroundAt(x % Chunk.S, z % Chunk.S) - p.y);
        }

        bool blocking;
        static GUIStyle nameStyle;

        /// <summary>The name above the head (called from OnGUI).</summary>
        public void DrawName()
        {
            var cam = Camera.main;
            if (cam == null || !isActiveAndEnabled) return;
            var world = transform.position + Vector3.up * (crouching ? 1.85f : 2.15f);
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f || sp.z > 64f) return;
            float w = 160f;
            var r = new Rect(sp.x - w / 2f, Screen.height - sp.y - 12f, w, 24f);
            var style = nameStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 14 };
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), playerName, style);
            style.normal.textColor = Color.white;
            GUI.Label(r, playerName, style);
        }

        void OnDestroy()
        {
            if (ship != null) { ship.transform.SetParent(null); Destroy(ship); }   // its mesh is shared by all rockets
        }
    }
}
