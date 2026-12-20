using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Goblins underground live in camps (Oliver: they should feel like they belong there, not like they were
    /// spawned behind you). At most one camp per CampCell x CampCell columns, on a real cave floor, with 2 to 4
    /// goblins. A camp's goblins only appear at the camp, when you are CampMin..CampMax blocks from it and
    /// cannot see the spot, and they roam around it. Goblins you kill stay dead: a cleared camp stays quiet and
    /// only gets one goblin back every RefillSeconds of play. That is saved with the world.
    ///
    /// On the surface, one distant encounter after a quiet stretch of night, as before. Never in water, lava or
    /// dev mode. Ambient goblins over 64 blocks away are removed; camp goblins removed that way are still alive and
    /// come back when you return. Mix: half warriors, 30% crossbowmen, 20% bombers.
    /// </summary>
    public sealed class GoblinSpawner : MonoBehaviour
    {
        const int MaxUnderground = 6, MaxSurface = 1;
        const float CheckInterval = 2f, SurfaceDelay = 60f;
        const float DespawnDistance = 64f;

        // Camps.
        const int CampCell = 40;
        const float CampChance = 0.35f;
        const float CampMin = 22f, CampMax = 52f;
        const float RefillSeconds = 1200f;   // 20 minutes of play (two game days) per goblin back in a cleared camp
        const int CampIdBase = 0x20000000;   // goblin GuardId = CampIdBase + key * 8 + n (dungeon guards use 0x10000000 up)
        const uint LayerCamps = 140;

        sealed class Camp
        {
            public int Key, Size;
            public bool Found;
            public Vector3Int Pos;     // the floor block the camp stands on is under this
        }

        sealed class CampState { public int Dead; public float LastKill; }

        float timer, quietNight;
        int lastSeed;
        DayNightCycle sky;
        readonly System.Random rng = new System.Random();
        readonly Dictionary<int, Camp> camps = new Dictionary<int, Camp>();
        readonly Dictionary<int, CampState> states = new Dictionary<int, CampState>();
        SaveData loadedFrom;
        float clock;   // seconds of play in this world (saved), for refilling cleared camps

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || world.Generator == null) return;
            if (!gm.InGame || world.Seed != lastSeed) { ClearAll(); lastSeed = world.Seed; if (!gm.InGame) return; }
            if ((gm.Paused && !Net.Online) || Net.IsClient) return;   // goblins live on the host; joined games show copies (Net/NetClient.cs)
            LoadState(gm.CurrentWorld?.Data);
            clock += Time.deltaTime;

            var everyone = WorldPlayers.All();
            world.Sites?.Guards.FinishGeneration(world, everyone);
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = CheckInterval;
            SaveState();

            // Structure guards live until death or chunk unload. Only ambient mobs despawn at distance.
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
            {
                var g = Goblin.All[i];
                if (g == null || g.Remote || g.SiteGuard) continue;
                if (WorldPlayers.Nearest(everyone, g.transform.position) > DespawnDistance) Destroy(g.gameObject);
            }
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            bool night = sky != null && sky.Night > 0.6f;
            surfaceCandidates.Clear();
            foreach (var who in everyone)
            {
                if (who.Ignored) continue;
                Vector3 p = who.Feet;
                if (world.Sites?.Encounter(p) == true) continue;
                int px = Mathf.FloorToInt(p.x), pz = Mathf.FloorToInt(p.z);
                bool underground = p.y < world.Generator.Height(px, pz) - 6;
                if (underground)
                {
                    if (GoblinsNear(p) < MaxUnderground) SpawnFromCamps(world, who.Eye, p, everyone);
                    continue;
                }
                if (night && GoblinsNear(p) < MaxSurface) surfaceCandidates.Add(p);
            }
            if (surfaceCandidates.Count == 0) { quietNight = 0f; return; }
            quietNight += CheckInterval;
            if (quietNight < SurfaceDelay) return;
            quietNight = 0f;

            var near = surfaceCandidates[rng.Next(surfaceCandidates.Count)];
            int nx = Mathf.FloorToInt(near.x), nz = Mathf.FloorToInt(near.z);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                double a = rng.NextDouble() * System.Math.PI * 2.0;
                float d = 32f + (float)rng.NextDouble() * 20f;
                int x = nx + Mathf.RoundToInt((float)System.Math.Cos(a) * d), z = nz + Mathf.RoundToInt((float)System.Math.Sin(a) * d);
                if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks - 2 || z >= WorldSettings.SizeBlocks - 2) continue;
                int y = world.Generator.Height(x, z) + 1;
                if (!Standable(world, x, y, z)) continue;
                var spot = new Vector3(x + 0.5f, y + 0.01f, z + 0.5f);
                if (world.Sites?.Guards.BlocksAmbient(spot, everyone) == true) continue;
                Goblin.Spawn(RandomKind((float)rng.NextDouble()), spot);
                return;
            }
        }

        readonly List<Vector3> surfaceCandidates = new List<Vector3>();

        /// <summary>How many goblins are within the despawn distance of a player (each player gets their own share).</summary>
        static int GoblinsNear(Vector3 p)
        {
            int n = 0;
            foreach (var g in Goblin.All)
                if (g != null && (g.transform.position - p).sqrMagnitude <= DespawnDistance * DespawnDistance) n++;
            return n;
        }

        static GoblinKind RandomKind(float r) => r < 0.5f ? GoblinKind.Warrior : r < 0.8f ? GoblinKind.Crossbowman : GoblinKind.Bomber;

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        /// <summary>Brings one missing goblin back to the nearest camp in range that you can't see. At most one per check.</summary>
        void SpawnFromCamps(VoxelWorld world, Vector3 eye, Vector3 feet, List<WorldPlayer> everyone)
        {
            int cx = FloorDiv(Mathf.FloorToInt(feet.x), CampCell), cz = FloorDiv(Mathf.FloorToInt(feet.z), CampCell);
            for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    var camp = CampAt(world, cx + dx, cz + dz);
                    if (camp == null || !camp.Found) continue;
                    var home = camp.Pos + new Vector3(0.5f, 0.01f, 0.5f);
                    float dist = Vector3.Distance(home, feet);
                    if (dist < CampMin || dist > CampMax) continue;
                    int living = Living(camp.Key, out int freeSlot);
                    if (freeSlot < 0 || living >= camp.Size - Dead(camp.Key)) continue;
                    if (CanSee(world, eye, home + Vector3.up)) continue;   // never pop in where you are looking
                    if (!Standable(world, camp.Pos.x, camp.Pos.y, camp.Pos.z)) continue;   // dug out or built over

                    int key = camp.Key, id = CampIdBase + key * 8 + freeSlot;
                    // spread the camp's goblins out a little around the fire
                    var spot = home + new Vector3((freeSlot % 2) * 1.2f - 0.6f, 0f, (freeSlot / 2) * 1.2f - 0.6f);
                    if (!Standable(world, Mathf.FloorToInt(spot.x), camp.Pos.y, Mathf.FloorToInt(spot.z))) spot = home;
                    if (world.Sites?.Guards.BlocksAmbient(spot, everyone) == true) continue;
                    var g = Goblin.Spawn(RandomKind((float)rng.NextDouble()), spot);
                    g.GuardId = id;
                    g.Post = home;
                    g.Leash = 7f;   // they roam their camp
                    g.OnDefeat = () => Killed(key);
                    return;
                }
        }

        /// <summary>How many of this camp's goblins are alive now, and a free id slot (0..7) for a new one, or -1.</summary>
        static int Living(int key, out int freeSlot)
        {
            int used = 0, n = 0;
            int lo = CampIdBase + key * 8;
            foreach (var g in Goblin.All)
                if (g != null && g.GuardId >= lo && g.GuardId < lo + 8) { used |= 1 << (g.GuardId - lo); n++; }
            freeSlot = -1;
            for (int i = 0; i < 8; i++) if ((used & (1 << i)) == 0) { freeSlot = i; break; }
            return n;
        }

        /// <summary>The camp of this cell (made and cached on first use), or null if the cell has none.</summary>
        Camp CampAt(VoxelWorld world, int cx, int cz)
        {
            if (cx < 0 || cz < 0 || cx * CampCell >= WorldSettings.SizeBlocks || cz * CampCell >= WorldSettings.SizeBlocks) return null;
            int key = cx * 1000 + cz;
            if (camps.TryGetValue(key, out var camp)) return camp;
            uint h = Noise.Mix(Noise.SubSeed(world.Seed, LayerCamps) ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u));
            if ((h & 0xFFFF) / 65536f >= CampChance) { camps[key] = null; return null; }
            camp = new Camp { Key = key, Size = 2 + (int)((h >> 16) % 3u) };
            // A cave floor near a spot in the middle of the cell: every standable floor in a small square, pick one.
            int mx = cx * CampCell + 8 + (int)((h >> 20) % (uint)(CampCell - 16)), mz = cz * CampCell + 8 + (int)((h >> 26) % (uint)(CampCell - 16));
            var floors = new List<Vector3Int>();
            for (int oz = -4; oz <= 4; oz += 2)
                for (int ox = -4; ox <= 4; ox += 2)
                {
                    int x = mx + ox, z = mz + oz;
                    int top = world.Generator.Height(x, z) - 8;
                    for (int y = Mathf.Min(top, Chunk.H - 3); y > 4; y--)
                        if (Standable(world, x, y, z) && world.GetBlock(x, y + 2, z) == BlockType.Air) floors.Add(new Vector3Int(x, y, z));
                }
            if (floors.Count > 0) { camp.Pos = floors[(int)(Noise.Mix(h) % (uint)floors.Count)]; camp.Found = true; }
            camps[key] = camp;
            return camp;
        }

        /// <summary>A clear line from the eye to the spot (nothing solid in between, within 40 blocks)?</summary>
        static bool CanSee(VoxelWorld world, Vector3 eye, Vector3 spot)
        {
            Vector3 d = spot - eye;
            float len = d.magnitude;
            if (len > 40f) return false;
            int steps = Mathf.CeilToInt(len / 0.5f);
            for (int i = 1; i < steps; i++)
            {
                var q = eye + d * (i / (float)steps);
                if (BlockInfo.IsOpaque(world.GetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z)))) return false;
            }
            return true;
        }

        // ---- killed goblins: how many each camp is missing, refilled slowly ------------------------------------

        int Dead(int key)
        {
            if (!states.TryGetValue(key, out var s) || s.Dead <= 0) return 0;
            int back = Mathf.FloorToInt((clock - s.LastKill) / RefillSeconds);
            if (back > 0) { s.Dead = Mathf.Max(0, s.Dead - back); s.LastKill += back * RefillSeconds; }
            return s.Dead;
        }

        void Killed(int key)
        {
            if (!states.TryGetValue(key, out var s)) states[key] = s = new CampState();
            Dead(key);
            s.Dead++;
            s.LastKill = clock;
            SaveState();
        }

        /// <summary>Reads the camps' state from the world's save the first time we see it.</summary>
        void LoadState(SaveData d)
        {
            if (d == null || d == loadedFrom) return;
            loadedFrom = d;
            states.Clear();
            clock = d.goblinClock;
            var list = d.goblinCamps;
            if (list == null) return;
            for (int i = 0; i + 2 < list.Count; i += 3)
                states[list[i]] = new CampState { Dead = list[i + 1], LastKill = list[i + 2] };
        }

        /// <summary>Writes the camps' state into the save data (written to disk with the rest of the world).</summary>
        void SaveState()
        {
            var d = loadedFrom;
            if (d == null) return;
            d.goblinClock = clock;
            var list = d.goblinCamps ??= new List<int>();
            list.Clear();
            foreach (var kv in states)
            {
                if (Dead(kv.Key) <= 0) continue;
                list.Add(kv.Key); list.Add(kv.Value.Dead); list.Add(Mathf.FloorToInt(kv.Value.LastKill));
            }
        }

        static bool Standable(VoxelWorld world, int x, int y, int z) =>
            BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) &&
            world.GetBlock(x, y, z) == BlockType.Air && world.GetBlock(x, y + 1, z) == BlockType.Air;

        void ClearAll()
        {
            quietNight = 0f;
            camps.Clear();
            states.Clear();
            loadedFrom = null;
            clock = 0f;
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
                if (Goblin.All[i] != null) Destroy(Goblin.All[i].gameObject);
        }
    }
}
