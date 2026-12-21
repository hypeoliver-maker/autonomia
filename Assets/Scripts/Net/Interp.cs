using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Smooth movement for things the host moves (drops, goblins, chickens) on a joined game. Each update from the host
    /// is stored with the host's clock; the thing is drawn a little in the past (NetClient.RenderTime), between the two
    /// updates around that moment. So a lower update rate, late packets or a lost packet only cost smoothness, never jumps.
    /// </summary>
    public sealed class Interp
    {
        struct Point { public double t; public Vector3 pos; public float yaw; public Quaternion turn; }

        const int Size = 16;
        readonly Point[] buf = new Point[Size];
        int count, newest = -1;

        public bool Empty => count == 0;
        public Vector3 Latest => count == 0 ? Vector3.zero : buf[newest].pos;
        /// <summary>Host time of the newest update (0 when there is none).</summary>
        public double NewestTime => count == 0 ? 0 : buf[newest].t;

        /// <summary>Adds the host's position at host time t. Older or repeated times are ignored.</summary>
        public void Add(double t, Vector3 pos, float yaw = 0f) => Add(t, pos, yaw, Quaternion.identity);

        /// <summary>The same for things that turn every way (spiders on walls).</summary>
        public void Add(double t, Vector3 pos, float yaw, Quaternion turn)
        {
            if (count > 0)
            {
                var last = buf[newest];
                if (t <= last.t) return;
                // After a quiet spell (a drop lying still is not resent) the thing starts moving from where it lay,
                // not in a slow slide that began at the last update seconds ago.
                if (t - last.t > 0.3) Push(t - 0.1, last.pos, last.yaw, last.turn);
            }
            Push(t, pos, yaw, turn);
        }

        void Push(double t, Vector3 pos, float yaw, Quaternion turn)
        {
            newest = (newest + 1) % Size;
            buf[newest] = new Point { t = t, pos = pos, yaw = yaw, turn = turn };
            if (count < Size) count++;
        }

        /// <summary>Where it is at host time t (held at the oldest or newest update outside the stored range).</summary>
        public void Sample(double t, out Vector3 pos, out float yaw) => Sample(t, out pos, out yaw, out _);

        public void Sample(double t, out Vector3 pos, out float yaw, out Quaternion turn)
        {
            pos = Vector3.zero; yaw = 0f; turn = Quaternion.identity;
            if (count == 0) return;
            var after = buf[newest];
            if (t >= after.t) { pos = after.pos; yaw = after.yaw; turn = after.turn; return; }
            for (int i = 1; i < count; i++)
            {
                var before = buf[(newest - i + Size) % Size];
                if (before.t <= t)
                {
                    float k = (float)((t - before.t) / (after.t - before.t));
                    // A jump of many blocks (a teleport) is not drawn as a flight.
                    if ((after.pos - before.pos).sqrMagnitude > 64f) k = 1f;
                    pos = Vector3.LerpUnclamped(before.pos, after.pos, k);
                    yaw = Mathf.LerpAngle(before.yaw, after.yaw, k);
                    turn = Quaternion.Slerp(before.turn, after.turn, k);
                    return;
                }
                after = before;
            }
            pos = after.pos; yaw = after.yaw; turn = after.turn;   // older than everything stored
        }
    }
}
