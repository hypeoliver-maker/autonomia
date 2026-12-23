using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Where goblins live. Never in dev mode, water or lava, and never where you can see them appear.
    ///
    /// Caves: camps round a fire on a real cave floor. The world is divided in cells of CampCell blocks (in height too), and
    /// a cell in the soft stone (tier 1) has a camp far more often than one in the regular stone (tier 2); none deeper.
    /// A camp's goblins turn up together when you are CampMin..CampMax blocks away. Goblins you kill stay dead: a cleared
    /// camp stays quiet and only gets one goblin back every RefillSeconds of play. That is saved with the world.
    ///
    /// Above ground: now and then a search party of 2 to 5, always with a spearman and a bowman, walks in from far off
    /// (GoblinBand). One at a time near a player, minutes apart, a bit more often at night.
    ///
    /// The kinds are picked by Any(): the elite is the rarest, and a band has one at most.
    /// </summary>
    public sealed class GoblinSpawner : MonoBehaviour
    {
        const float CheckInterval = 2f;
        const float DespawnDistance = 64f, PartyDespawn = 110f;

        // Camps.
        const int MaxCamps = 4;              // living camps round one player
        const int CampCell = 40, CampLevels = WorldSettings.Height / CampCell;
        public const float TierOneChance = 0.62f, TierTwoChance = 0.22f;
        const int Reach = 15;                // how far from its middle a cell is searched
        const float CampMin = 22f, CampMax = 54f, CampRise = 26f;
        const float RefillSeconds = 1200f;   // 20 minutes of play (two game days) per goblin back in a cleared camp
        const int CampIdBase = 0x20000000;   // goblin GuardId = CampIdBase + key * 8 + n (dungeon guards use 0x10000000 up)
        const int KeyBase = 1000000;         // older saves have camps with keys below this: another layout, ignored
        const uint LayerCamps = 140;

        // Search parties: seconds above ground until the next one can set out.
        const float FirstMin = 150f, FirstMax = 330f, NextMin = 330f, NextMax = 660f;
        const float PartyNear = 54f, PartyFar = 82f;

        sealed class Camp
        {
            public int Key;
            public bool Found;
            public Vector3Int Pos;           // the cell the fire stands in
            public List<GoblinKind> Kinds;
            public int Tier;
            public GoblinBand Band;
        }

        sealed class CampState { public int Dead; public float LastKill; }   // Dead: a bit per goblin

        float timer, partyWait;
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
            if (!gm.InGame && MenuScenes.Running && world.Seed == lastSeed) return;   // the goblins there are actors behind the title menu
            if (!gm.InGame || world.Seed != lastSeed) { ClearAll(); lastSeed = world.Seed; if (!gm.InGame) return; }
            if ((gm.Paused && !Net.Online) || Net.IsClient) return;   // goblins live on the host; joined games show copies (Net/NetClient.cs)
            LoadState(gm.CurrentWorld?.Data);
            clock += Time.deltaTime;

            var everyone = WorldPlayers.All();
            GoblinBand.TickAll(world, everyone, Mathf.Min(Time.deltaTime, 0.05f));
            world.Sites?.Guards.FinishGeneration(world, everyone);
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = CheckInterval;
            SaveState();

            // Structure guards live until death or chunk unload. Only camps and parties go when everyone is far away.
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
            {
                var g = Goblin.All[i];
                if (g == null || g.Remote || g.SiteGuard) continue;
                var p = g.transform.position;
                if (WorldPlayers.Nearest(everyone, p) > (g.Band != null && g.Band.Roams ? PartyDespawn : DespawnDistance) ||
                    !world.IsStreamed(Mathf.FloorToInt(p.x) / Chunk.S, Mathf.FloorToInt(p.z) / Chunk.S)) Destroy(g.gameObject);
            }
            surface.Clear();
            WorldPlayer? onMoon = null;
            foreach (var who in everyone)
            {
                if (who.Ignored) continue;
                Vector3 p = who.Feet;
                if (Moon.Contains(p)) { if (who.Remote == null ? !RocketRide.Riding : who.Remote.Ride == 0) onMoon = who; continue; }
                if (world.Sites?.Encounter(p) == true) continue;
                if (p.y < world.Generator.Height(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)) - 6) SpawnCamps(world, p, everyone);
                else surface.Add(who);
            }
            Aliens(world, everyone, onMoon);
            if (surface.Count == 0 || PartyOut()) return;
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            if (partyWait <= 0f) partyWait = Between(FirstMin, FirstMax);
            partyWait -= CheckInterval * (sky != null && sky.Night > 0.6f ? 1.6f : 1f);
            if (partyWait > 0f) return;
            // It may take a few checks to find a hidden place.
            partyWait = SpawnParty(world, everyone, surface[rng.Next(surface.Count)]) != null ? Between(NextMin, NextMax) : CheckInterval;
        }

        readonly List<WorldPlayer> surface = new List<WorldPlayer>();
        float Between(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        /// <summary>For tests: seconds above ground until the next party may set out.</summary>
        internal float PartyWait { get => partyWait; set => partyWait = value; }

        static bool PartyOut()
        {
            foreach (var b in GoblinBand.All) if (b.Roams && b.Peak >= 2 && b.Members.Count > 0 && !b.Members[0].Alien) return true;
            return false;
        }

        // ---- the moon ------------------------------------------------------------------------------------------

        const float AlienFirst = 35f, AlienNextMin = 70f, AlienNextMax = 150f;
        const int MaxAliens = 5;
        float alienWait = AlienFirst;
        /// <summary>For tests: seconds until the next aliens may turn up.</summary>
        internal float AlienWait { get => alienWait; set => alienWait = value; }

        /// <summary>Someone walks on the moon: now and then one to three aliens come over the hills, sword or laser.</summary>
        void Aliens(VoxelWorld world, List<WorldPlayer> everyone, WorldPlayer? who)
        {
            if (who == null) { alienWait = Mathf.Max(alienWait, AlienFirst); return; }
            alienWait -= CheckInterval;
            if (alienWait > 0f) return;
            int here = 0;
            foreach (var g in Goblin.All) if (g != null && g.Alien) here++;
            if (here >= MaxAliens) return;
            int size = rng.Next(1, 4);
            var kinds = new List<GoblinKind>();
            for (int i = 0; i < size; i++) kinds.Add((i & 1) == 0 == rng.NextDouble() < 0.6 ? GoblinKind.Warrior : GoblinKind.Crossbowman);
            alienWait = SpawnParty(world, everyone, who.Value, kinds) != null ? Between(AlienNextMin, AlienNextMax) : CheckInterval;
        }

        // ---- who ----------------------------------------------------------------------------------------------

        /// <summary>A bow, or one time in four a crossbow: rarer, and it hits harder (Oliver, 23 Dec 2026).</summary>
        public static GoblinKind Archer(System.Random r) => r.NextDouble() < 0.75 ? GoblinKind.Bowman : GoblinKind.Crossbowman;

        /// <summary>A random goblin: 44% spearmen, 21% bows, 7% crossbows, 16% TNT goblins, 7% wizards and, rarest, 5% elites.</summary>
        public static GoblinKind Any(System.Random r)
        {
            double x = r.NextDouble();
            return x < 0.44 ? GoblinKind.Warrior : x < 0.65 ? GoblinKind.Bowman : x < 0.72 ? GoblinKind.Crossbowman : x < 0.88 ? GoblinKind.Bomber : x < 0.95 ? GoblinKind.Wizard : GoblinKind.Elite;
        }

        /// <summary>A band: always a spearman, a party also a bowman, the rest random, but never two elites, two wizards or three TNT goblins.</summary>
        public static List<GoblinKind> Compose(System.Random r, int size, bool party)
        {
            var list = new List<GoblinKind> { GoblinKind.Warrior };
            if (party) list.Add(Archer(r));
            while (list.Count < size)
            {
                var k = Any(r);
                if ((k == GoblinKind.Elite || k == GoblinKind.Wizard) && list.Contains(k)) continue;
                if (k == GoblinKind.Bomber && list.FindAll(o => o == k).Count >= 2) continue;
                list.Add(k);
            }
            return list;
        }

        // ---- search parties ------------------------------------------------------------------------------------

        /// <summary>A party somewhere round this player, out of sight. Null if no good place turned up this time.</summary>
        internal GoblinBand SpawnParty(VoxelWorld world, List<WorldPlayer> everyone, WorldPlayer who, List<GoblinKind> kinds = null)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float a = Between(0f, Mathf.PI * 2f), d = Between(PartyNear, PartyFar);
                int x = Mathf.FloorToInt(who.Feet.x + Mathf.Cos(a) * d), z = Mathf.FloorToInt(who.Feet.z + Mathf.Sin(a) * d);
                if (!GoblinBand.SurfaceSpot(world, x, z, out var cell)) continue;
                var at = GoblinPath.Feet(cell);
                if (WorldPlayers.NearestFlat(everyone, at) < PartyNear - 6f) continue;
                if (world.Sites?.Guards.BlocksAmbient(at, everyone) == true) continue;
                bool seen = false;
                foreach (var p in everyone) seen |= InView(world, p, at + Vector3.up * 1.4f);
                if (seen) continue;
                var band = PlaceParty(world, at, kinds ?? Compose(rng, rng.Next(2, 6), true));
                if (band != null) return band;
            }
            return null;
        }

        static readonly List<Vector3> places = new List<Vector3>();

        /// <summary>Puts a party down here, all of it or nothing.</summary>
        internal static GoblinBand PlaceParty(VoxelWorld world, Vector3 at, List<GoblinKind> kinds)
        {
            places.Clear();
            for (int i = 0; i < 40 && places.Count < kinds.Count; i++)
            {
                var off = Random.insideUnitCircle * (1.5f + i * 0.08f);
                if (!GoblinBand.SurfaceSpot(world, Mathf.FloorToInt(at.x + off.x), Mathf.FloorToInt(at.z + off.y), out var c)) continue;
                var p = GoblinPath.Feet(c);
                bool taken = Mathf.Abs(p.y - at.y) > 2.5f || !GoblinPath.Straight(world, at, p);
                foreach (var q in places) taken |= (q - p).sqrMagnitude < 0.9f;
                if (!taken) places.Add(p);
            }
            if (places.Count < kinds.Count) return null;
            var band = new GoblinBand(true, at);
            for (int i = 0; i < kinds.Count; i++) band.Add(Goblin.Spawn(kinds[i], places[i]));
            return band;
        }

        /// <summary>Could this player see something appear there: in front of them with nothing in between?</summary>
        static bool InView(VoxelWorld world, WorldPlayer who, Vector3 spot)
        {
            Vector3 d = spot - who.Eye;
            Vector3 look = who.Remote != null ? who.Remote.Look : GameManager.Instance.Player.CameraPivot != null ? GameManager.Instance.Player.CameraPivot.forward : Vector3.forward;
            return Vector3.Angle(look, d) < 62f && ClearLine(world, who.Eye, spot, 160f);
        }

        // ---- camps ----------------------------------------------------------------------------------------------

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        /// <summary>Brings the goblins of the camps in range that nobody can see. At most one camp per check.</summary>
        void SpawnCamps(VoxelWorld world, Vector3 feet, List<WorldPlayer> everyone)
        {
            int living = 0;
            foreach (var b in GoblinBand.All)
                if (!b.Roams && b.Members.Count > 0 && (b.Home - feet).sqrMagnitude < DespawnDistance * DespawnDistance) living++;
            if (living >= MaxCamps) return;
            budget = 6;
            int cx = FloorDiv(Mathf.FloorToInt(feet.x), CampCell), cy = FloorDiv(Mathf.FloorToInt(feet.y), CampCell), cz = FloorDiv(Mathf.FloorToInt(feet.z), CampCell);
            for (int dy = 0; dy < 3; dy++)
                for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var camp = CampAt(world, cx + dx, cy + (dy == 2 ? -1 : dy), cz + dz);
                        if (camp == null || !camp.Found) continue;
                        if (camp.Band != null && camp.Band.Members.Count > 0) continue;   // at home
                        var home = GoblinPath.Feet(camp.Pos);
                        float dist = Vector3.Distance(home, feet);
                        if (dist < CampMin || dist > CampMax || Mathf.Abs(home.y - feet.y) > CampRise) continue;
                        int dead = Dead(camp.Key), away = Away(camp.Key);
                        if (((dead | away) & (1 << camp.Kinds.Count) - 1) == (1 << camp.Kinds.Count) - 1) continue;
                        if (!GoblinPath.Stands(world, camp.Pos)) continue;                // dug out or built over
                        bool ok = world.Sites?.Guards.BlocksAmbient(home, everyone) != true;
                        foreach (var p in everyone)
                            if (ClearLine(world, p.Eye, home + Vector3.up, 60f) || (p.Feet - home).sqrMagnitude < 18f * 18f) ok = false;   // never pop in where someone looks
                        // The goblins stand round the fire: nobody may be looking at one of their places either.
                        for (int i = 0; ok && i < camp.Kinds.Count; i++)
                        {
                            if (((dead | away) & 1 << i) != 0) continue;
                            var spot = CampSpot(world, home, i);
                            foreach (var p in everyone)
                                if (ClearLine(world, p.Eye, spot + Vector3.up, 60f) || ClearLine(world, p.Eye, spot + Vector3.up * 1.6f, 60f)) ok = false;
                        }
                        if (!ok) continue;
                        Settle(world, camp, dead | away);
                        return;
                    }
        }

        int budget;   // new cells looked at in this check

        void Settle(VoxelWorld world, Camp camp, int missing)
        {
            var home = GoblinPath.Feet(camp.Pos);
            camp.Band?.Close();
            var band = camp.Band = new GoblinBand(false, home);
            band.MakeCamp(world);
            int key = camp.Key;
            for (int i = 0; i < camp.Kinds.Count; i++)
            {
                if ((missing & 1 << i) != 0) continue;
                var g = Goblin.Spawn(camp.Kinds[i], CampSpot(world, home, i));
                g.GuardId = CampIdBase + key * 8 + i;
                g.Post = home;
                g.Leash = 7f;
                int bit = 1 << i;
                g.OnDefeat = () => Killed(key, bit);
                band.Add(g);
            }
        }

        /// <summary>Where goblin i of a camp turns up: spread round the fire, on floor it can walk to.</summary>
        static Vector3 CampSpot(VoxelWorld world, Vector3 home, int i)
        {
            for (int t = 0; t < 12; t++)
            {
                float a = (i * 137f + t * 53f) * Mathf.Deg2Rad, r = 1.6f + (t % 4) * 0.6f;
                if (!GoblinPath.Ground(world, home + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), 1, out var c)) continue;
                var p = GoblinPath.Feet(c);
                if (GoblinPath.Straight(world, home, p)) return p;
            }
            return home;
        }

        /// <summary>This camp's goblins that are alive somewhere (they may have joined another band).</summary>
        static int Away(int key)
        {
            int used = 0, lo = CampIdBase + key * 8;
            foreach (var g in Goblin.All)
                if (g != null && !g.Remote && g.GuardId >= lo && g.GuardId < lo + 8) used |= 1 << (g.GuardId - lo);
            return used;
        }

        static int CellKey(int cx, int cy, int cz) => KeyBase + (cx * (WorldSettings.SizeBlocks / CampCell) + cz) * CampLevels + cy;

        /// <summary>The camp of this cell (made and cached on first use), or null if the cell has none.</summary>
        Camp CampAt(VoxelWorld world, int cx, int cy, int cz)
        {
            const int Side = WorldSettings.SizeBlocks / CampCell;
            if (cx < 0 || cz < 0 || cy < 0 || cx >= Side || cz >= Side || cy >= CampLevels) return null;
            int key = CellKey(cx, cy, cz);
            if (camps.TryGetValue(key, out var camp)) return camp;
            uint h = Noise.Mix(Noise.SubSeed(world.Seed, LayerCamps) ^ Noise.Mix((uint)key * 0x8da6b343u));
            float roll = (h & 0xFFFF) / 65536f;
            if (roll >= TierOneChance) return camps[key] = null;
            int mx = cx * CampCell + CampCell / 2, mz = cz * CampCell + CampCell / 2;
            if (!world.IsStreamed((mx - Reach) / Chunk.S, (mz - Reach) / Chunk.S) || !world.IsStreamed((mx + Reach) / Chunk.S, (mz + Reach) / Chunk.S) ||
                !world.IsStreamed((mx - Reach) / Chunk.S, (mz + Reach) / Chunk.S) || !world.IsStreamed((mx + Reach) / Chunk.S, (mz - Reach) / Chunk.S)) return null;   // look again later
            if (--budget < 0) return null;
            camp = new Camp { Key = key };
            // Every cave floor in the cell with room for a fire and a few goblins: pick one.
            var floors = new List<Vector3Int>();
            for (int oz = -Reach; oz <= Reach; oz += 3)
                for (int ox = -Reach; ox <= Reach; ox += 3)
                {
                    int x = mx + ox, z = mz + oz;
                    int top = Mathf.Min(world.Generator.Height(x, z) - 10, (cy + 1) * CampCell - 1);
                    for (int y = top; y >= Mathf.Max(5, cy * CampCell); y--)
                    {
                        var c = new Vector3Int(x, y, z);
                        if (!GoblinPath.Stands(world, c)) continue;
                        var stone = world.Generator.StoneAt(x, y, z);
                        if (stone != BlockType.SoftStone && (stone != BlockType.Stone || roll >= TierTwoChance)) continue;
                        if (world.TryGetBlock(x, y - 1, z, out var under) && (under == BlockType.Planks || HalfBlocks.IsHalf(under))) continue;   // no camp fire on a wooden walkway, or over a half block
                        if (Roomy(world, c)) floors.Add(c);
                    }
                }
            if (floors.Count > 0)
            {
                camp.Pos = floors[(int)(Noise.Mix(h) % (uint)floors.Count)];
                camp.Found = true;
                camp.Tier = world.Generator.StoneAt(camp.Pos.x, camp.Pos.y, camp.Pos.z) == BlockType.SoftStone ? 1 : 2;
                var r = new System.Random((int)Noise.Mix(h ^ 0x51ab3c97u));
                camp.Kinds = Compose(r, camp.Tier == 1 ? 3 + r.Next(3) : 2 + r.Next(2), false);
            }
            camps[key] = camp;
            return camp;
        }

        static bool Roomy(VoxelWorld world, Vector3Int c)
        {
            if (!world.TryGetBlock(c.x, c.y + 2, c.z, out var above) || above != BlockType.Air) return false;
            int good = 0;
            var at = GoblinPath.Feet(c);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (GoblinPath.Ground(world, at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.6f, 1, out var n) && GoblinPath.Straight(world, at, GoblinPath.Feet(n))) good++;
            }
            return good >= 5;
        }

        /// <summary>For tests: every camp within range of this place, spawned or not: where, how deep and who lives there.</summary>
        internal List<(Vector3 home, int tier, List<GoblinKind> kinds)> CampsNear(VoxelWorld world, Vector3 feet)
        {
            var found = new List<(Vector3, int, List<GoblinKind>)>();
            budget = int.MaxValue;
            int cx = FloorDiv(Mathf.FloorToInt(feet.x), CampCell), cy = FloorDiv(Mathf.FloorToInt(feet.y), CampCell), cz = FloorDiv(Mathf.FloorToInt(feet.z), CampCell);
            for (int y = -1; y <= 1; y++)
                for (int z = -2; z <= 2; z++)
                    for (int x = -2; x <= 2; x++)
                    {
                        var c = CampAt(world, cx + x, cy + y, cz + z);
                        if (c == null || !c.Found) continue;
                        var home = GoblinPath.Feet(c.Pos);
                        if (Vector3.Distance(home, feet) <= CampMax && Mathf.Abs(home.y - feet.y) <= CampRise) found.Add((home, c.Tier, c.Kinds));
                    }
            return found;
        }

        /// <summary>A clear line from the eye to the spot (nothing solid in between, within 'range' blocks)?</summary>
        static bool ClearLine(VoxelWorld world, Vector3 eye, Vector3 spot, float range)
        {
            Vector3 d = spot - eye;
            float len = d.magnitude;
            if (len > range) return false;
            int steps = Mathf.CeilToInt(len / 0.5f);
            for (int i = 1; i < steps; i++)
            {
                var q = eye + d * (i / (float)steps);
                if (world.TryGetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z), out var b) && BlockInfo.IsOpaque(b)) return false;
            }
            return true;
        }

        // ---- killed goblins: who each camp is missing, refilled slowly ------------------------------------------

        int Dead(int key)
        {
            if (!states.TryGetValue(key, out var s) || s.Dead == 0) return 0;
            while (s.Dead != 0 && clock - s.LastKill >= RefillSeconds) { s.Dead &= s.Dead - 1; s.LastKill += RefillSeconds; }
            return s.Dead;
        }

        void Killed(int key, int bit)
        {
            if (!states.TryGetValue(key, out var s)) states[key] = s = new CampState();
            Dead(key);
            s.Dead |= bit;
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
                if (list[i] >= KeyBase) states[list[i]] = new CampState { Dead = list[i + 1], LastKill = list[i + 2] };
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
                if (Dead(kv.Key) == 0) continue;
                list.Add(kv.Key); list.Add(kv.Value.Dead); list.Add(Mathf.FloorToInt(kv.Value.LastKill));
            }
        }

        void ClearAll()
        {
            partyWait = 0f;
            camps.Clear();
            states.Clear();
            loadedFrom = null;
            clock = 0f;
            GoblinBand.CloseAll();
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
                if (Goblin.All[i] != null) Destroy(Goblin.All[i].gameObject);
        }
    }
}
