using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Keeps a few golems hidden round every player: wood golems against the trees of the woods, stone golems against the
    /// rock of caves. They appear out of sight and are put away when everybody has left. Golems are not saved.
    /// Developer mode: F3 hides one close by, to try them out.
    /// </summary>
    public sealed class GolemSpawner : MonoBehaviour
    {
        WorldInfo active;
        float next;
        int turn;

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current)
            {
                Clear();
                active = current;
                next = Time.time + 4f;
            }
            if (current == null || Time.deltaTime <= 0f) return;
            var world = gm.World;
            if (gm.Player.DevMode && !gm.Paused && !gm.InventoryOpen && Input.GetKeyDown(KeyCode.F3)) DevHide(gm);
            if (Time.time < next) return;
            next = Time.time + GolemSettings.SpawnEvery;

            var players = WorldPlayers.All();
            if (players.Count == 0) return;
            for (int i = Golem.All.Count - 1; i >= 0; i--)
            {
                var g = Golem.All[i];
                var at = g.transform.position;
                if (g.Remote) continue;
                if (WorldPlayers.NearestFlat(players, at) > GolemSettings.Despawn || !world.IsStreamed(g.Cell.x / Chunk.S, g.Cell.z / Chunk.S)) Remove(g);
            }
            var who = players[turn++ % players.Count];
            for (int k = 0; k < 2; k++)
            {
                var kind = (GolemKind)k;
                int have = 0;
                foreach (var g in Golem.All)
                    if (g.Kind == kind && (g.transform.position - who.Feet).sqrMagnitude <= GolemSettings.Despawn * GolemSettings.Despawn) have++;
                if (have >= (kind == GolemKind.Wood ? GolemSettings.WoodEach : GolemSettings.StoneEach)) continue;
                if (FindNew(world, players, who.Feet, kind, out var cell, out var disguise)) Golem.Spawn(kind, cell, disguise);
            }
        }

        /// <summary>A free hiding place nobody is looking at, some way from this player.</summary>
        internal static bool FindNew(VoxelWorld world, List<WorldPlayer> players, Vector3 around, GolemKind kind, out Vector3Int cell, out BlockType disguise)
        {
            bool under = around.y < world.Generator.Height(Mathf.FloorToInt(around.x), Mathf.FloorToInt(around.z)) - 6f;
            for (int i = 0; i < 90; i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var spot = around + way * Random.Range(GolemSettings.SpawnMin, GolemSettings.SpawnMax);
                if (!Column(world, Mathf.FloorToInt(spot.x), Mathf.FloorToInt(spot.z), around.y, under, kind, out cell, out disguise)) continue;
                var feet = new Vector3(cell.x + .5f, cell.y, cell.z + .5f);
                if (!Free(feet) || !WildlifeDirector.Hidden(world, players, feet, GolemSettings.SpawnMin)) continue;
                return true;
            }
            cell = default;
            disguise = default;
            return false;
        }

        static bool Free(Vector3 at)
        {
            foreach (var g in Golem.All)
                if ((g.transform.position - at).sqrMagnitude < GolemSettings.Apart * GolemSettings.Apart) return false;
            return true;
        }

        // A hiding place in this column: on the surface, or, for somebody underground, on a cave floor at about their depth.
        internal static bool Column(VoxelWorld world, int x, int z, float near, bool under, GolemKind kind, out Vector3Int cell, out BlockType disguise)
        {
            cell = default;
            disguise = default;
            if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks - 2 || z >= WorldSettings.SizeBlocks - 2 ||
                !world.IsStreamed(x / Chunk.S, z / Chunk.S)) return false;
            int ground = world.Generator.Height(x, z);
            int top = under ? Mathf.FloorToInt(near) + 7 : ground + 4;
            int bottom = under ? Mathf.FloorToInt(near) - 7 : ground - 1;
            // Start at a different height each time, so a cave with floors above each other uses them all.
            int span = top - bottom + 1, first = Random.Range(0, span);
            for (int i = 0; i < span; i++)
            {
                cell = new Vector3Int(x, top - (first + i) % span, z);
                if (GolemSpot.Hiding(world, cell, kind, out disguise)) return true;
            }
            return false;
        }

        // ---- trying them out ----------------------------------------------------------------------------------------

        void DevHide(GameManager gm)
        {
            var world = gm.World;
            Vector3 feet = gm.Player.transform.position, look = gm.Player.CameraPivot.forward;
            look.y = 0f;
            look.Normalize();
            bool cave = GolemSpot.InCave(world, Vector3Int.FloorToInt(feet + Vector3.up * .1f));
            var kind = cave ? GolemKind.Stone : GolemKind.Wood;
            {
                Vector3Int best = default;
                BlockType bestDisguise = default;
                float bestScore = float.MinValue;
                for (int x = -16; x <= 16; x++)
                    for (int z = -16; z <= 16; z++)
                        for (int y = -4; y <= 4; y++)
                        {
                            var cell = Vector3Int.FloorToInt(feet) + new Vector3Int(x, y, z);
                            var at = new Vector3(cell.x + .5f, cell.y, cell.z + .5f);
                            var to = at - feet;
                            float far = to.magnitude;
                            if (far < 6f || far > 16f || !GolemSpot.Hiding(world, cell, kind, out var disguise) || !Free(at)) continue;
                            float score = Vector3.Dot(to / far, look) * 4f - Mathf.Abs(far - 8f) * .3f +
                                (GolemSpot.Sees(world, gm.Player.CameraPivot.position, at + Vector3.up * .7f) ? 6f : 0f);
                            if (score > bestScore) { bestScore = score; best = cell; bestDisguise = disguise; }
                        }
                if (bestScore == float.MinValue)
                {
                    gm.ShowToast(cave ? "No room for a stone golem near you" : "Golems: stand in a forest for a wood golem, or in a cave for a stone one");
                    return;
                }
                Golem.Spawn(kind, best, bestDisguise);
                var d = new Vector3(best.x + .5f, best.y, best.z + .5f) - feet;
                float turnBy = Vector3.SignedAngle(look, new Vector3(d.x, 0f, d.z), Vector3.up);
                string side = Mathf.Abs(turnBy) < 30f ? "ahead" : Mathf.Abs(turnBy) > 140f ? "behind you" : turnBy > 0f ? "to your right" : "to your left";
                gm.ShowToast($"A {kind.ToString().ToLowerInvariant()} golem is hiding {Mathf.RoundToInt(d.magnitude)} blocks {side}");
            }
        }

        static void Remove(Golem g)
        {
            g.gameObject.SetActive(false);   // off the list at once
            Destroy(g.gameObject);
        }

        void Clear()
        {
            for (int i = Golem.All.Count - 1; i >= 0; i--)
                if (!Golem.All[i].Remote) Remove(Golem.All[i]);
        }

        void OnDestroy() => Clear();
    }
}
