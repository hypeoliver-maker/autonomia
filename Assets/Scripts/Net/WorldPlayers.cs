using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One player in the world as goblins, chickens and spawners see them: the host's own or a joined friend.</summary>
    public struct WorldPlayer
    {
        public Vector3 Feet, Eye;
        /// <summary>The joined friend, or null for this game's own player.</summary>
        public PlayerState Remote;
        /// <summary>Dev mode or dead: goblins leave them alone and nothing spawns for them.</summary>
        public bool Ignored;
        /// <summary>The item in their hand (0 = nothing): farm animals follow berries.</summary>
        public ushort Held;
        /// <summary>How well they are hidden by sneaking (0 = not at all).</summary>
        public float Hidden;
        /// <summary>Enemies that have not noticed them yet do so at this share of the usual distance (Skills/Skills.cs).</summary>
        public float SeenFrom => 1f - Hidden;
    }

    /// <summary>
    /// Every player in the world, on the game that owns it (single player: just you; host: you and every joined friend).
    /// Goblins go after the nearest one they can see, spawners work around each of them, and damage goes to the right
    /// one: the host's own player directly, a friend through the host (NetServer.HitPlayer).
    /// </summary>
    public static class WorldPlayers
    {
        static readonly List<WorldPlayer> list = new List<WorldPlayer>();

        /// <summary>All players now. The list is reused: read it straight away.</summary>
        public static List<WorldPlayer> All()
        {
            list.Clear();
            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return list;
            var me = gm.Player.transform.position;
            list.Add(new WorldPlayer
            {
                Feet = me,
                Eye = gm.Player.CameraPivot != null ? gm.Player.CameraPivot.position : me + Vector3.up * 1.62f,
                Ignored = gm.Player.DevMode || gm.Dead,
                Held = gm.Local.Inventory.SelectedId,
                Hidden = 1f - Skills.SeenFrom(gm.Local.Skills, gm.Player.Crouching) * Classes.SeenFrom(gm.Local.Class),
            });
            if (NetServer.Instance != null)
                foreach (var p in NetServer.Instance.Players)
                    if (p.Welcomed) list.Add(new WorldPlayer { Feet = p.Position, Eye = p.Eye, Remote = p, Ignored = p.DevMode || p.Dead || p.Choosing, Held = p.Inventory.SelectedId, Hidden = 1f - Skills.SeenFrom(p.Skills, p.Crouching) * Classes.SeenFrom(p.Class) });
            return list;
        }

        /// <summary>An enemy's hit: damage in half-hearts and a push away from 'from'; slow: seconds of slower walking; age: seconds since you
        /// could see this blow coming (a step dodge since then makes it miss); pierce: the share of plain armor it goes through. False if it didn't land.</summary>
        public static bool Hit(WorldPlayer who, int points, Vector3 from, float push, float slow = 0f, float age = 0f, float pierce = 0f)
        {
            if (who.Remote == null)
            {
                var me = GameManager.Instance.Player;
                bool landed = me.Health.Hit(points, from, push, false, age, pierce);
                if (landed) me.Slow(slow);
                return landed;
            }
            return NetServer.Instance != null && NetServer.Instance.HitPlayer(who.Remote, points, from, push, slow, age, pierce);
        }

        /// <summary>How far (flat, ignoring height) the nearest player of the list is from a point.</summary>
        public static float NearestFlat(List<WorldPlayer> players, Vector3 at)
        {
            float best = float.MaxValue;
            foreach (var p in players)
            {
                float dx = p.Feet.x - at.x, dz = p.Feet.z - at.z;
                best = Mathf.Min(best, dx * dx + dz * dz);
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>How far the nearest player of the list is from a point.</summary>
        public static float Nearest(List<WorldPlayer> players, Vector3 at)
        {
            float best = float.MaxValue;
            foreach (var p in players) best = Mathf.Min(best, (p.Feet - at).sqrMagnitude);
            return Mathf.Sqrt(best);
        }
    }
}
