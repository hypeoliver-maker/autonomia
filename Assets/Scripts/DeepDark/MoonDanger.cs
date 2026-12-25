using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What lies in the moon (Oliver, 25 Dec 2026): platinum in the rock, helium-3 ice just under the dust, and lunite crystals standing out of
    /// the ground where the aliens keep watch. Part of the moon's ground itself (World/Moon.cs). Iridium only comes with the meteors.
    /// </summary>
    public static class MoonOres
    {
        const int S = Chunk.S, Cell = 110;
        // Veins for each chunk, blocks in one, and how deep under the surface.
        public static float PlatinumVeins = 2.6f, HeliumVeins = 1.7f, LuniteVeins = .5f;

        static uint Hash(uint s, int a, int b, int c) => Noise.Mix(s ^ Noise.Mix((uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u ^ (uint)c * 0xC2B2AE3Du));

        public static void Stamp(Chunk c, int seed)
        {
            uint s = Noise.SubSeed(seed, 9401);
            // A vein can reach into the next chunk: every chunk looks at the veins of the ones round it.
            for (int cx = c.X - 1; cx <= c.X + 1; cx++)
                for (int cz = c.Z - 1; cz <= c.Z + 1; cz++)
                {
                    Veins(c, seed, s, cx, cz, 0, BlockType.PlatinumOre, PlatinumVeins, 6, 44, 1.9f);
                    Veins(c, seed, s, cx, cz, 1, BlockType.HeliumOre, HeliumVeins, 3, 11, 1.7f);
                    Veins(c, seed, s, cx, cz, 2, BlockType.LuniteOre, LuniteVeins, 22, 50, 1.4f);
                }
            for (int gx = (c.X * S - 8) / Cell; gx <= (c.X * S + S + 8) / Cell; gx++)
                for (int gz = (c.Z * S - 8) / Cell; gz <= (c.Z * S + S + 8) / Cell; gz++)
                    if (Camp(seed, gx, gz) is Vector3Int camp) Crystals(c, seed, s, camp);
        }

        static void Veins(Chunk c, int seed, uint s, int cx, int cz, int kind, BlockType ore, float many, int from, int to, float wide)
        {
            uint h = Hash(s, cx, cz, kind);
            int n = (int)many + ((h & 0xFFFF) / 65536f < many - (int)many ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                uint v = Hash(s, cx * 64 + i, cz, kind + 16);
                int x = cx * S + (int)(v % S), z = cz * S + (int)(v / 97u % S), y = Moon.Height(seed, x, z) - from - (int)(v / 7919u % (uint)(to - from));
                Lump(c, new Vector3(x, y, z), wide * (.8f + .4f * ((v >> 24) / 255f)), ore, s + (uint)kind);
            }
        }

        static void Lump(Chunk c, Vector3 at, float r, BlockType ore, uint s)
        {
            int far = Mathf.CeilToInt(r) + 1, x0 = c.X * S, z0 = c.Z * S;
            if (at.x + far < x0 || at.x - far >= x0 + S || at.z + far < z0 || at.z - far >= z0 + S) return;
            for (int z = Mathf.Max(z0, (int)at.z - far); z <= Mathf.Min(z0 + S - 1, (int)at.z + far); z++)
                for (int x = Mathf.Max(x0, (int)at.x - far); x <= Mathf.Min(x0 + S - 1, (int)at.x + far); x++)
                    for (int y = Mathf.Max(2, (int)at.y - far); y <= (int)at.y + far; y++)
                    {
                        if ((new Vector3(x, y, z) - at).magnitude > r * (.72f + .4f * ((Hash(s, x, y, z) & 255) / 255f))) continue;
                        int i = Chunk.Index(x - x0, y, z - z0);
                        if (c.Blocks[i] == (byte)BlockType.MoonRock || c.Blocks[i] == (byte)BlockType.MoonDust) c.Blocks[i] = (byte)ore;
                    }
        }

        /// <summary>The middle of the crystal field in this square of the moon (on the ground), or null.</summary>
        public static Vector3Int? Camp(int seed, int gx, int gz)
        {
            uint h = Hash(Noise.SubSeed(seed, 9402), gx, gz, 0);
            if ((h & 0xFF) / 256f > .72f) return null;
            int x = gx * Cell + 15 + (int)(h / 257u % (Cell - 30)), z = gz * Cell + 15 + (int)(h / 65537u % (Cell - 30));
            if (x < Moon.WalkMin + 12 || z < Moon.WalkMin + 12 || x > Moon.WalkMax - 12 || z > Moon.WalkMax - 12) return null;
            return new Vector3Int(x, Moon.Height(seed, x, z), z);
        }

        public static IEnumerable<Vector3Int> CampsNear(int seed, Vector3 at, float within)
        {
            for (int gx = (int)(at.x - within) / Cell; gx <= (int)(at.x + within) / Cell; gx++)
                for (int gz = (int)(at.z - within) / Cell; gz <= (int)(at.z + within) / Cell; gz++)
                    if (Camp(seed, gx, gz) is Vector3Int c && new Vector2(c.x - at.x, c.z - at.z).magnitude < within) yield return c;
        }

        // Seven spikes of lunite standing out of the dust, one to four high, with more below, and platinum under all of it.
        static void Crystals(Chunk c, int seed, uint s, Vector3Int camp)
        {
            int x0 = c.X * S, z0 = c.Z * S;
            if (camp.x + 7 < x0 || camp.x - 7 >= x0 + S || camp.z + 7 < z0 || camp.z - 7 >= z0 + S) return;
            Lump(c, camp + Vector3.down * 6f, 2.8f, BlockType.PlatinumOre, s + 40u);
            for (int i = 0; i < 7; i++)
            {
                uint h = Hash(s, camp.x + i, camp.z, 50);
                float a = i * .9f + (h & 255) / 255f, r = i == 0 ? 0f : 2f + (h >> 8 & 255) / 255f * 3.4f;
                int x = camp.x + Mathf.RoundToInt(Mathf.Cos(a) * r), z = camp.z + Mathf.RoundToInt(Mathf.Sin(a) * r);
                if (x < x0 || z < z0 || x >= x0 + S || z >= z0 + S) continue;
                int ground = Moon.Height(seed, x, z), high = i == 0 ? 4 : 1 + (int)((h >> 16) % 3);
                for (int y = ground - 2; y <= ground + high; y++) c.Blocks[Chunk.Index(x - x0, y, z - z0)] = (byte)BlockType.LuniteOre;
                c.MaxY = Mathf.Max(c.MaxY, ground + high);
            }
        }
    }

    /// <summary>
    /// The three dangers of the moon. Air: without the oxygen upgrade of a power armor helmet, or without power, the air in your own helmet lasts
    /// DeepSettings.AirSeconds; beside a standing rocket you breathe from its tank. Meteor showers: an alarm first, then the rocks come down round
    /// somebody up there; they break what they hit and leave iridium in the crater. Guards: aliens at every field of lunite crystals.
    /// Every game minds its own player's air; the host runs the rest.
    /// </summary>
    public sealed class MoonDanger : MonoBehaviour
    {
        internal static MoonDanger Instance { get; private set; }
        /// <summary>Seconds until the next shower may begin, or that this one still lasts (Showering).</summary>
        internal float Wait = -1f;
        internal bool Showering { get; private set; }

        WorldInfo active;
        float gasp, nextFall, alarmed, nextCamp;
        int left;
        sealed class Camp { public readonly List<Goblin> Guards = new List<Goblin>(); public float Back = -1f; }
        readonly Dictionary<Vector3Int, Camp> camps = new Dictionary<Vector3Int, Camp>();

        void Awake() => Instance = this;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null || gm.Local == null) { active = null; return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Breathe(gm, dt);
            var current = Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current) { active = current; Wait = -1f; Showering = false; camps.Clear(); }
            if (current == null) return;
            var up = new List<WorldPlayer>();
            foreach (var p in WorldPlayers.All()) if (Moon.Contains(p.Feet)) up.Add(p);
            Meteors(gm.World, up, dt);
            if (Time.time > nextCamp) { nextCamp = Time.time + 1.1f; Guards(gm.World, up); }
        }

        // ---- air ----------------------------------------------------------------------------------------------------------------------

        /// <summary>Is this player's air being paid for by the suit, a rocket or developer mode?</summary>
        internal static bool Fresh(GameManager gm)
        {
            var me = gm.Local; var at = gm.Player.transform.position;
            if (!Moon.Contains(at) || me.Ride != 0 || gm.Player.DevMode || PowerSuit.Worn(me.Equip, Upgrade.Oxygen) > 0) return true;
            var c = Vector3Int.FloorToInt(at);
            for (int y = -2; y <= 3; y++) for (int z = -3; z <= 3; z++) for (int x = -3; x <= 3; x++)
                if (gm.World.TryGetBlock(c.x + x, c.y + y, c.z + z, out var b) && Rockets.IsRocket(b)) return true;
            return false;
        }

        void Breathe(GameManager gm, float dt)
        {
            var me = gm.Local;
            if (gm.Player.Health.IsDead) { me.Air = 1f; return; }
            if (Fresh(gm)) { me.Air = Mathf.Min(1f, me.Air + dt / 3f); gasp = 0f; return; }
            me.Air = Mathf.Max(0f, me.Air - dt / DeepSettings.AirSeconds);
            if (me.Air > 0f) return;
            gasp += dt;
            if (gasp < 1f) return;
            gasp -= 1f;
            gm.Player.Health.Damage(DeepSettings.AirDamage);
        }

        // ---- meteors ------------------------------------------------------------------------------------------------------------------

        void Meteors(VoxelWorld world, List<WorldPlayer> up, float dt)
        {
            if (up.Count == 0) { if (Showering) { Showering = false; Wait = -1f; } return; }   // the clock stands still while nobody is there
            if (Wait < 0f && !Showering) Wait = Random.Range(DeepSettings.MeteorMinutesMin, DeepSettings.MeteorMinutesMax) * 60f;
            Wait -= dt;
            if (!Showering)
            {
                if (Wait > 0f) return;
                Showering = true; left = DeepSettings.MeteorsPerShower; Wait = DeepSettings.MeteorSeconds + DeepSettings.MeteorWarning; nextFall = DeepSettings.MeteorSeconds; alarmed = -10f;
                foreach (var p in up)
                {
                    const string say = "Meteor shower! Take cover";
                    if (p.Remote == null) GameManager.Instance.ShowToast(say); else NetServer.Instance?.SendToast(p.Remote, say);
                }
            }
            if (Wait > DeepSettings.MeteorSeconds - 2f && Time.time - alarmed > 1.8f) { alarmed = Time.time; foreach (var p in up) DeepSound.Out(DeepNoise.Alarm, p.Eye); }
            if (Wait <= 0f) { Showering = false; Wait = -1f; return; }
            if (left > 0 && Wait < nextFall)
            {
                left--; nextFall = Wait - DeepSettings.MeteorSeconds / DeepSettings.MeteorsPerShower * Random.Range(.6f, 1.3f);
                var who = up[Random.Range(0, up.Count)];
                var off = Random.insideUnitCircle * DeepSettings.MeteorReach;
                Drop(world, new Vector3(who.Feet.x + off.x, 0f, who.Feet.z + off.y));
            }
        }

        /// <summary>One meteor on its way to this column (x, z).</summary>
        internal static bool Drop(VoxelWorld world, Vector3 to)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(to.x), Moon.WalkMin - 30, Moon.WalkMax + 30), z = Mathf.Clamp(Mathf.FloorToInt(to.z), Moon.WalkMin - 30, Moon.WalkMax + 30);
            if (!world.IsLoaded(x / Chunk.S, z / Chunk.S)) return false;
            int y = Mathf.Min(Chunk.H - 2, world.GetChunk(x / Chunk.S, z / Chunk.S).MaxY + 40);
            while (y > 5 && !BlockInfo.IsSolid(world.GetBlock(x, y, z))) y--;
            var at = new Vector3(x + .5f, y + .5f, z + .5f);
            Meteor.Fall(at, true);
            NetServer.Instance?.MobEvent(NetServer.MeteorComes, -1, at, Vector3.zero);
            return true;
        }

        /// <summary>It strikes (host): a crater, damage, and iridium at the bottom. What stood there is gone.</summary>
        internal static void Strike(VoxelWorld world, Vector3 at)
        {
            var c = Vector3Int.FloorToInt(at);
            float r = DeepSettings.MeteorCrater; int far = Mathf.CeilToInt(r);
            world.BeginBatch();
            try
            {
                for (int y = -far; y <= far + 1; y++) for (int z = -far; z <= far; z++) for (int x = -far; x <= far; x++)
                {
                    var p = c + new Vector3Int(x, y, z);
                    if (p.y < 3 || p.y >= Chunk.H - 1 || new Vector3(x, y * 1.25f, z).magnitude > r) continue;
                    var b = world.GetBlock(p.x, p.y, p.z);
                    if (b == BlockType.Air || Mining.Unbreakable(b) || Rockets.IsRocket(b)) continue;   // it never takes your way home
                    world.SetBlock(p.x, p.y, p.z, BlockType.Air);
                }
                int put = 3 + Random.Range(0, 4);
                for (int k = 0; k < 40 && put > 0; k++)
                {
                    int x = c.x + Random.Range(-1, 2), z = c.z + Random.Range(-1, 2), y = c.y + 1;
                    while (y > 3 && !BlockInfo.IsSolid(world.GetBlock(x, y, z))) y--;
                    var b = world.GetBlock(x, y, z);
                    if (b != BlockType.MoonDust && b != BlockType.MoonRock) continue;
                    world.SetBlock(x, y, z, BlockType.IridiumOre); put--;
                }
            }
            finally { world.EndBatch(); }
            foreach (var who in WorldPlayers.All())
            {
                float d = Vector3.Distance(at, who.Feet + Vector3.up * .9f);
                if (d < 5.5f && GolemSpot.Sees(world, at + Vector3.up * 1.5f, who.Eye)) WorldPlayers.Hit(who, Mathf.Max(1, Mathf.RoundToInt(DeepSettings.MeteorDamage * (1f - d / 6f))), at, 9f);
            }
        }

        // ---- guards --------------------------------------------------------------------------------------------------------------------

        void Guards(VoxelWorld world, List<WorldPlayer> up)
        {
            foreach (var who in up)
                foreach (var at in MoonOres.CampsNear(world.Generator.Seed, who.Feet, 62f))
                {
                    if (!camps.TryGetValue(at, out var camp)) camps[at] = camp = new Camp();
                    camp.Guards.RemoveAll(g => g == null || g.Health <= 0);
                    if (camp.Guards.Count > 0 || Time.time < camp.Back) continue;
                    if (WorldPlayers.Nearest(up, at) < 24f || !world.IsLoaded(at.x / Chunk.S, at.z / Chunk.S)) continue;
                    int made = 0;
                    for (int i = 0; i < DeepSettings.GuardsPerCamp; i++)
                    {
                        var spot = at + Quaternion.Euler(0f, i * 360f / DeepSettings.GuardsPerCamp + 40f, 0f) * Vector3.forward * 7.5f + Vector3.up * 3f;
                        if (!GoblinPath.Ground(world, spot, 9, out var cell)) continue;
                        var g = Goblin.Spawn(i % 3 == 1 ? GoblinKind.Crossbowman : GoblinKind.Warrior, GoblinPath.Feet(cell));
                        g.Post = GoblinPath.Feet(cell); g.Leash = 5f;
                        var mine = camp;
                        g.OnDefeat = () => { mine.Back = Time.time + 900f; };
                        camp.Guards.Add(g); made++;
                    }
                    if (made == 0) camp.Back = Time.time + 20f;
                }
        }
    }

    /// <summary>A meteor as you see it: a glowing rock with a tail, a second and a half from the sky to the ground. The host's one strikes.</summary>
    public sealed class Meteor : MonoBehaviour
    {
        const float Seconds = 1.5f;
        static Mesh rock, tail;
        static Material hot;
        Vector3 to, from;
        float t;
        bool real;

        public static void Fall(Vector3 at, bool real)
        {
            if (rock == null)
            {
                var m = new PixelMesh(61);
                Color core = new Color(1f, .80f, .42f), edge = new Color(.95f, .42f, .12f);
                m.Flat(0f, 0f, 0f, 1.3f, 1.3f, 1.3f, core); m.Flat(0f, 0f, 0f, 1.7f, .8f, .8f, edge); m.Flat(0f, 0f, 0f, .8f, 1.7f, .8f, edge); m.Flat(0f, 0f, 0f, .8f, .8f, 1.7f, edge);
                rock = m.ToMesh("Meteor");
                m = new PixelMesh(62);
                for (int i = 1; i <= 9; i++) m.Flat(0f, 0f, -i * 1.15f, 1.1f - i * .11f, 1.1f - i * .11f, .8f, Color.Lerp(edge, new Color(.35f, .10f, .05f), i / 9f));
                tail = m.ToMesh("Meteor tail");
                hot = new Material(Resources.Load<Shader>("Glow"));
            }
            var go = new GameObject("Meteor");
            var f = go.AddComponent<Meteor>();
            f.to = at; f.real = real;
            f.from = at + new Vector3(34f, 95f, 22f);
            go.transform.position = f.from;
            go.transform.rotation = Quaternion.LookRotation(at - f.from);
            foreach (var mesh in new[] { rock, tail })
            {
                var part = new GameObject(mesh.name); part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh; part.AddComponent<MeshRenderer>().sharedMaterial = hot;
            }
            DeepSound.Say(DeepNoise.MeteorFall, at + Vector3.up * 6f);
        }

        void Update()
        {
            t += Time.deltaTime;
            transform.position = Vector3.Lerp(from, to, t / Seconds);
            transform.GetChild(0).localRotation = Quaternion.Euler(t * 300f, t * 210f, 0f);
            if (t < Seconds) return;
            Blast.Show(to);
            DeepSound.Say(DeepNoise.MeteorHit, to);
            if (real && VoxelWorld.Instance != null && Net.IsAuthority) MoonDanger.Strike(VoxelWorld.Instance, to);
            Destroy(gameObject);
        }
    }
}
