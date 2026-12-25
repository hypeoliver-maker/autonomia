using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    // The three goblin huts, where the world really puts them: pictures by day and night, and the rules they have to keep.
    public sealed partial class AliveShot
    {
        /// <summary>The nearest hut of this look that the world has room for. Loads the chunks it tries.</summary>
        bool FindHut(GoblinHuts.Look look, HashSet<int> tried, out Vector3Int origin, out uint seed, out int key)
        {
            const int S = Chunk.S;
            var w = gm.World;
            int mx = Mathf.FloorToInt(gm.Player.transform.position.x) / S, mz = Mathf.FloorToInt(gm.Player.transform.position.z) / S;
            for (int r = 3; r < 160; r++)
            for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                int cx = mx + dx, cz = mz + dz; key = cx * WorldSettings.ChunksPerSide + cz;
                if (cx < 3 || cz < 3 || cx > WorldSettings.ChunksPerSide - 3 || cz > WorldSettings.ChunksPerSide - 3 || tried.Contains(key)) continue;
                seed = WorldSites.SiteSeed(w.Seed, cx, cz, out bool buried);
                if (seed == 0 || buried || GoblinHuts.Wanted(seed) != look) continue;
                tried.Add(key);
                w.GetBlock(cx * S + 9, 1, cz * S + 9);
                if (!w.Sites.IsNewHut(key)) continue;
                for (int y = WorldSettings.Height - 1; y > 1; y--)
                    if (w.GetBlock(cx * S + 5, y, cz * S + 5) == BlockType.Grass || w.GetBlock(cx * S + 13, y, cz * S + 13) == BlockType.Grass) { origin = new Vector3Int(cx * S + 5, y, cz * S + 5); return true; }
            }
            origin = default; seed = 0; key = 0;
            return false;
        }

        IEnumerator Huts()
        {
            var w = gm.World; var tried = new HashSet<int>();
            foreach (GoblinHuts.Look look in System.Enum.GetValues(typeof(GoblinHuts.Look)))
            {
                if (!FindHut(look, tried, out var o, out uint seed, out int key)) { Check(false, look + ": no place found for one"); continue; }
                int turns = (int)(seed >> 30);
                var plan = GoblinHuts.Make(unchecked((int)seed), look, turns);
                int pieces = 0, wrong = 0, hard = 0, crates = 0;
                foreach (var kv in plan.Cells)
                {
                    var p = o + kv.Key; var b = w.GetBlock(p.x, p.y, p.z);
                    if (b == BlockType.Crate) { crates++; continue; }
                    if (kv.Key.y == 1 && plan.Yard.Exists(t => t.X == kv.Key.x && t.Z == kv.Key.z)) continue;
                    if (kv.Value.Home != 0) pieces++;
                    if (b != kv.Value.Block || Home.Get(p) != kv.Value.Home) wrong++;
                    if (b != BlockType.Air && Mining.Unbreakable(b)) hard++;
                }
                Debug.Log($"[Alive] {look} at {o}, turned {turns}, {pieces} pieces, {wrong} differ, {crates} crate, tried {tried.Count}");
                Check(wrong == 0, look + ": stands as drawn");
                Check(hard == 0, look + ": every block of it can be broken");
                Check(gm.World.Sites.Guards != null && plan.Guards.Count == 2, look + ": two goblins");
                foreach (var g in plan.Guards)
                {
                    var p = o + g;
                    Check(w.GetBlock(p.x, p.y, p.z) == BlockType.Air && w.GetBlock(p.x, p.y + 1, p.z) == BlockType.Air && BlockInfo.IsSolid(w.GetBlock(p.x, p.y - 1, p.z)), look + ": room for a goblin at " + g);
                }
                // The way the door looks: towards -z, turned with the hut.
                var door = Vector3.back; for (int i = 0; i < turns; i++) door = new Vector3(door.z, 0, -door.x);
                var side = new Vector3(-door.z, 0, door.x); var mid = o + new Vector3(4.5f, 1f, 4.5f);
                float yaw = Mathf.Atan2(-door.x, -door.z) * Mathf.Rad2Deg;
                string n = "hut-" + look.ToString().ToLowerInvariant();
                gm.Player.Teleport(mid + door * 13 + Vector3.up * 3);
                yield return new WaitForSeconds(5f);
                Vector3 From(float d, float s, float up) => mid + door * d + side * s + Vector3.up * up;
                void Look(Vector3 from, Vector3 to, out float y, out float p) { var v = to - from; y = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; p = -Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg; }
                var a = From(12.5f, 5.5f, 3.2f); Look(a, mid + Vector3.up * 2.4f, out float ya, out float pa); yield return Shot(n + "-1", a, ya, pa, 0.40f, 1.5f);
                a = From(7.5f, -5.5f, 1.4f); Look(a, mid + Vector3.up * 2.6f, out ya, out pa); yield return Shot(n + "-2", a, ya, pa, 0.40f, 1f);
                a = From(-10f, 7f, 6f); Look(a, mid + Vector3.up * 2f, out ya, out pa); yield return Shot(n + "-3-back", a, ya, pa, 0.40f, 1f);
                float floor = look == GoblinHuts.Look.Stilts ? 3f : 0f;
                a = From(look == GoblinHuts.Look.Stilts ? 0.6f : 1.8f, look == GoblinHuts.Look.Tent ? 0f : 0.4f, floor + 1.6f); Look(a, mid - door * 2f + Vector3.up * (floor + 0.9f), out ya, out pa); yield return Shot(n + "-4-inside", a, ya, pa, 0.40f, 1f);
                a = From(11f, 4f, 2.4f); Look(a, mid + Vector3.up * 2f, out ya, out pa); yield return Shot(n + "-5-night", a, ya, pa, 0.93f, 2f);
                // It comes back the same, and what was broken stays broken.
                Vector3Int gone = default; foreach (var kv in plan.Cells) if (kv.Value.Home != 0) { gone = o + kv.Key; break; }
                w.SetBlock(gone.x, gone.y, gone.z, BlockType.Air);
                gm.Player.Teleport(mid + new Vector3(o.x > 5000 ? -900 : 900, 30, 0)); at = gm.Player.transform.position;
                float until = Time.time + 25f;
                while (w.IsLoaded(o.x / Chunk.S, o.z / Chunk.S) && Time.time < until) yield return new WaitForSeconds(0.5f);
                bool left = !w.IsLoaded(o.x / Chunk.S, o.z / Chunk.S);
                int same = 0, other = 0;
                foreach (var kv in plan.Cells)
                {
                    var p = o + kv.Key; var b = w.GetBlock(p.x, p.y, p.z);
                    if (b == BlockType.Crate || kv.Key.y == 1 && plan.Yard.Exists(t => t.X == kv.Key.x && t.Z == kv.Key.z)) continue;
                    bool ok = p == gone ? b == BlockType.Air && Home.Get(p) == 0 : b == kv.Value.Block && Home.Get(p) == kv.Value.Home;
                    if (ok) same++; else other++;
                }
                Check(left && other == 0, $"{look}: the same after coming back ({same} same, {other} different, unloaded {left})");
            }
        }
    }
}
