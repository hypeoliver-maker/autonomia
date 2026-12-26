using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What one death left behind: the things that come back, each in the slot it was in. Saved with the world.</summary>
    [Serializable]
    public class Grave
    {
        public int id;
        public string owner;          // "" = the world's own player, else a friend's id
        public float x, y, z;
        public ItemStack[] items;     // by inventory slot
        public ItemStack[] equip;     // by what is worn
        public ItemStack[] extra;     // what was on the mouse or in a crafting grid

        public Vector3 At => new Vector3(x, y, z);
        public bool Empty => None(items) && None(equip) && None(extra);
        static bool None(ItemStack[] a) { if (a != null) foreach (var s in a) if (!s.IsEmpty) return false; return true; }
    }

    /// <summary>
    /// Graves (Oliver, 26 Dec 2026). Dying leaves your things in a grave where you fell, and right-clicking it gives them back.
    /// How much of them depends on the difficulty. You see your own grave through walls, with how far off it is.
    /// The world's owner (single player or host) keeps all graves; a joined friend is only told where their own stand.
    /// </summary>
    public sealed class GraveSystem : MonoBehaviour
    {
        /// <summary>How much of what you carried waits in the grave.</summary>
        public static float Share(Difficulty d) => d == Difficulty.Hard ? 0.1f : d == Difficulty.Normal ? 0.5f : 1f;

        public static GraveSystem Instance { get; private set; }

        readonly List<Grave> graves = new List<Grave>();
        /// <summary>Where the graves of this game's own player stand.</summary>
        readonly List<(int id, Vector3 at)> mine = new List<(int, Vector3)>();
        readonly HashSet<string> down = new HashSet<string>();   // who was already dead last frame
        int nextId = 1;
        /// <summary>Goes up with every change, so the host knows when to tell a friend.</summary>
        public int Version { get; private set; } = 1;

        public IReadOnlyList<(int id, Vector3 at)> Mine => mine;
        public IReadOnlyList<Grave> All => graves;

        GameManager gm;
        WorldInfo world;
        readonly Dictionary<int, GameObject> stones = new Dictionary<int, GameObject>();
        static Mesh mesh;
        static Material solid, through;

        void Awake() { Instance = this; gm = GetComponent<GameManager>(); }

        public void Load(List<Grave> saved)
        {
            // (In a joined game 'mine' is what the host says, which may arrive before the world does: it is left alone.)
            graves.Clear(); down.Clear(); ClearStones();
            nextId = 1;
            if (saved != null)
                foreach (var g in saved)
                {
                    if (g == null) continue;
                    graves.Add(g);
                    nextId = Mathf.Max(nextId, g.id + 1);
                }
            Changed();
        }

        public List<Grave> Export() => new List<Grave>(graves);

        void Changed()
        {
            Version++;
            if (Net.IsClient) return;
            mine.Clear();
            foreach (var g in graves) if (g.owner == "") mine.Add((g.id, g.At));
        }

        /// <summary>A joined game: the host says where your graves stand.</summary>
        public void Received(List<(int, Vector3)> list) { mine.Clear(); mine.AddRange(list); }

        /// <summary>The graves of one friend, for the host to send.</summary>
        public List<Grave> Of(string owner) => graves.FindAll(g => g.owner == owner);

        // ---- dying ---------------------------------------------------------------------------------------------------

        void Update()
        {
            if (gm == null) return;
            if (!gm.InGame)
            {
                if (world != null) { world = null; graves.Clear(); mine.Clear(); down.Clear(); ClearStones(); }
                return;
            }
            world = gm.CurrentWorld;
            Check();
        }

        /// <summary>Has somebody just died? Also asked right before a save, so that a death is never saved without its grave.</summary>
        public void Check()
        {
            if (gm == null || !gm.InGame || !Net.IsAuthority) return;
            Watch(gm.Local, "", gm.Dead, gm.Player.transform.position);
            var server = NetServer.Instance;
            if (server != null)
                foreach (var p in server.Players)
                    if (p.Welcomed) Watch(p, p.Id, p.Dead, p.Position);
        }

        /// <summary>The moment somebody dies, once.</summary>
        void Watch(PlayerState p, string owner, bool dead, Vector3 at)
        {
            if (!dead) { down.Remove(owner); return; }
            if (down.Add(owner)) Die(p, owner, at);
        }

        /// <summary>A third of every skill is lost, and what was carried goes into a grave.</summary>
        void Die(PlayerState p, string owner, Vector3 at)
        {
            p.Skills.Lose(SkillSettings.LostOnDeath);
            if (owner == "") gm.SetInventoryOpen(false);   // puts what is on the mouse and in the grids back first
            float share = Share(Difficulties.Of(gm.CurrentWorld.Data));
            var g = new Grave { id = nextId, owner = owner, items = new ItemStack[Inventory.Size], equip = new ItemStack[Armor.SlotCount] };
            var extra = new List<ItemStack>();
            void Loose(ref ItemStack s) { var kept = Keep(s, share); if (!kept.IsEmpty) extra.Add(kept); s = default; }

            for (int i = 0; i < Inventory.Size; i++) { g.items[i] = Keep(p.Inventory.Slots[i], share); p.Inventory.Slots[i] = default; }
            for (int i = 0; i < Armor.SlotCount; i++) { g.equip[i] = Keep(p.Equip[i], share); p.Equip[i] = default; }
            Loose(ref p.Held);
            foreach (var grid in new[] { p.Grid2, p.Grid3, p.Grid4, p.Grid5 })
                for (int i = 0; i < grid.Length; i++) Loose(ref grid[i]);
            var waiting = owner == "" ? gm.CurrentWorld.Data.pendingReturns : p.PendingReturns;
            if (waiting != null)
            {
                foreach (var s in waiting) { var w = s; Loose(ref w); }
                waiting.Clear();
            }
            g.extra = extra.ToArray();
            if (g.Empty) return;   // nothing to keep: no grave

            Vector3 stand = Settle(gm.World, at);
            g.x = stand.x; g.y = stand.y; g.z = stand.z;
            graves.Add(g);
            nextId++;
            Changed();
        }

        /// <summary>The part of a stack that waits in the grave. What does not come out even is left to chance, so the share holds on average.</summary>
        public static ItemStack Keep(ItemStack s, float share)
        {
            if (s.IsEmpty) return default;
            if (share >= 1f) return s;
            float want = s.count * share;
            int n = Mathf.FloorToInt(want);
            if (UnityEngine.Random.value < want - n) n++;
            if (n <= 0) return default;
            s.count = n;
            return s;
        }

        /// <summary>Down onto the ground: a grave does not hang in the air, and lies on lava or water rather than under it.</summary>
        static Vector3 Settle(VoxelWorld w, Vector3 at)
        {
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y = Mathf.Max(1, Mathf.FloorToInt(at.y + 0.05f));
            bool Buried(BlockType b) => b == BlockType.Lava || BlockInfo.IsSolid(b) && b != BlockType.Air;
            for (int i = 0; i < 48 && y < WorldSettings.Height - 2 && Buried(w.GetBlock(x, y, z)); i++) y++;   // out of the lava (or the rock)
            for (int i = 0; i < 48 && y > 1; i++, y--)
            {
                var below = w.GetBlock(x, y - 1, z);
                if (BlockInfo.IsSolid(below) || BlockInfo.IsLiquid(below)) break;
            }
            return new Vector3(x + 0.5f, y, z + 0.5f);
        }

        // ---- getting it back -----------------------------------------------------------------------------------------

        static Bounds Box(Vector3 at) => new Bounds(at + new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 1.1f, 0.9f));

        /// <summary>Is one of your own graves in front of you?</summary>
        public bool Aimed(Vector3 origin, Vector3 dir, float reach, out int id)
        {
            id = 0;
            float best = reach;
            var ray = new Ray(origin, dir);
            foreach (var g in mine)
                if (Box(g.at).IntersectRay(ray, out float t) && t <= best) { best = t; id = g.id; }
            return id != 0;
        }

        /// <summary>Host: a friend right-clicked a grave.</summary>
        public void TakeRemote(PlayerState p, int id)
        {
            var g = graves.Find(x => x.id == id);
            if (g == null || g.owner != p.Id || (Box(g.At).center - p.Eye).magnitude > BlockInteraction.Reach + 1.5f) return;
            Take(g.id, p, p.Id);
        }

        /// <summary>Everything in the grave goes back, to the slot it was in where that is still free. What has no room stays.</summary>
        public void Take(int id, PlayerState p, string owner)
        {
            var g = graves.Find(x => x.id == id);
            if (g == null || g.owner != owner) return;
            // First what can go straight back where it was, so that the rest does not take those places.
            for (int i = 0; g.equip != null && i < g.equip.Length && i < p.Equip.Length; i++)
                if (!g.equip[i].IsEmpty && p.Equip[i].IsEmpty) { p.Equip[i] = g.equip[i]; g.equip[i] = default; }
            for (int i = 0; g.items != null && i < g.items.Length && i < Inventory.Size; i++)
                if (!g.items[i].IsEmpty && p.Inventory.Slots[i].IsEmpty) { p.Inventory.Slots[i] = g.items[i]; g.items[i] = default; }
            foreach (var list in new[] { g.equip, g.items, g.extra })
                for (int i = 0; list != null && i < list.Length; i++)
                {
                    if (list[i].IsEmpty) continue;
                    list[i].count = p.Inventory.Add(list[i]);
                    if (list[i].count <= 0) list[i] = default;
                }
            if (g.Empty) { graves.Remove(g); gm.ShowToast("You have your things back"); }
            else gm.ShowToast("No room for the rest: it stays in the grave");
            Changed();
            if (p.IsLocal) Sfx.Pickup();
            else NetServer.Instance?.SendSound(p, SfxId.Pickup);
        }

        // ---- the stone and its mark ------------------------------------------------------------------------------------

        static void Build()
        {
            var b = new BoxMesh();
            Color stone = new Color(0.55f, 0.57f, 0.60f), dark = new Color(0.36f, 0.37f, 0.41f), earth = new Color(0.34f, 0.24f, 0.16f);
            b.Add(new Vector3(-0.42f, 0f, -0.42f), new Vector3(0.42f, 0.12f, 0.42f), earth);
            b.Add(new Vector3(-0.34f, 0.12f, 0.02f), new Vector3(0.34f, 0.20f, 0.30f), dark);
            b.Add(new Vector3(-0.28f, 0.20f, 0.08f), new Vector3(0.28f, 0.86f, 0.24f), stone);
            b.Add(new Vector3(-0.20f, 0.86f, 0.08f), new Vector3(0.20f, 0.98f, 0.24f), stone);
            b.Add(new Vector3(-0.04f, 0.42f, 0.04f), new Vector3(0.04f, 0.76f, 0.08f), dark);   // a cross, cut into the front
            b.Add(new Vector3(-0.13f, 0.58f, 0.04f), new Vector3(0.13f, 0.66f, 0.08f), dark);
            mesh = b.ToMesh("Grave");
            solid = new Material(Resources.Load<Shader>("GraveStone"));
            through = new Material(Resources.Load<Shader>("GraveThrough"));
        }

        void ClearStones()
        {
            foreach (var go in stones.Values) if (go != null) Destroy(go);
            stones.Clear();
        }

        static GameObject Stone(Vector3 at)
        {
            if (mesh == null) Build();
            var go = new GameObject("Grave");
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { solid };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var ghost = new GameObject("Through walls");
            ghost.transform.SetParent(go.transform, false);
            ghost.AddComponent<MeshFilter>().sharedMesh = mesh;
            var seen = ghost.AddComponent<MeshRenderer>();
            seen.sharedMaterial = through;
            seen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        readonly List<int> gone = new List<int>();

        void LateUpdate()
        {
            if (gm == null || !gm.InGame) return;
            gone.Clear();
            foreach (var pair in stones) if (!mine.Exists(g => g.id == pair.Key && g.at == pair.Value.transform.position)) gone.Add(pair.Key);
            foreach (int id in gone) { Destroy(stones[id]); stones.Remove(id); }
            foreach (var g in mine) if (!stones.ContainsKey(g.id)) stones[g.id] = Stone(g.at);
        }

        GUIStyle words;
        readonly List<Vector2> marked = new List<Vector2>();

        /// <summary>Over the game: where each grave is and how far, also when it is behind you.</summary>
        void OnGUI()
        {
            if (gm == null || !gm.InGame || gm.Dead || gm.Paused || gm.InventoryOpen || mine.Count == 0 || Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (cam == null) return;
            float s = Mathf.Clamp(Screen.height / 900f, 0.75f, 2.5f);
            if (words == null) words = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            words.fontSize = Mathf.RoundToInt(13 * s);
            marked.Clear();
            foreach (var g in mine)
            {
                Vector3 head = g.at + Vector3.up * 1.45f;
                Vector3 v = cam.WorldToViewportPoint(head);
                var at = new Vector2(v.x, 1f - v.y);
                if (v.z <= 0f) at = new Vector2(v.x < 0.5f ? 1f : 0f, 0.5f);   // behind you: at the side to turn to
                float edge = 46f * s;
                var p = new Vector2(Mathf.Clamp(at.x * Screen.width, edge, Screen.width - edge), Mathf.Clamp(at.y * Screen.height, edge, Screen.height - 4f * edge));
                while (marked.Exists(q => Mathf.Abs(q.x - p.x) < 60f * s && Mathf.Abs(q.y - p.y) < 42f * s)) p.y -= 42f * s;   // two in one line of sight: one above the other
                marked.Add(p);
                float far = Vector3.Distance(gm.Player.transform.position, g.at);
                var icon = new Rect(p.x - 9f * s, p.y - 22f * s, 18f * s, 20f * s);
                Mark(icon);
                var text = new Rect(p.x - 80f * s, p.y, 160f * s, 20f * s);
                string say = Moon.Contains(gm.Player.transform.position) != Moon.Contains(g.at) ? (Moon.Contains(g.at) ? "On the moon" : "On Earth")
                    : far < 4f ? "Right-click" : Mathf.RoundToInt(far) + " m";
                words.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.Label(new Rect(text.x + s, text.y + s, text.width, text.height), say, words);
                words.normal.textColor = Color.white;
                GUI.Label(text, say, words);
            }
        }

        /// <summary>A small gravestone: a rounded stone with a cross.</summary>
        static void Mark(Rect r)
        {
            var was = GUI.color;
            void Part(float x, float y, float w, float h, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height), Texture2D.whiteTexture); }
            var rim = new Color(0f, 0f, 0f, 0.75f);
            var face = new Color(0.86f, 0.90f, 0.96f);
            Part(0.12f, -0.06f, 0.76f, 1.12f, rim);
            Part(0.0f, 0.82f, 1.0f, 0.24f, rim);
            Part(0.22f, 0.02f, 0.56f, 0.16f, face);
            Part(0.16f, 0.14f, 0.68f, 0.76f, face);
            Part(0.04f, 0.88f, 0.92f, 0.12f, face);
            Part(0.45f, 0.24f, 0.10f, 0.46f, rim);
            Part(0.30f, 0.36f, 0.40f, 0.10f, rim);
            GUI.color = was;
        }
    }
}
