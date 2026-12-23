using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The physics of one spider. It clings to one block face at a time (Face is that face's outward direction, the
    /// spider's own "up"), so floor, walls and ceiling are all just ground to it:
    /// - Walking into a block, it climbs onto it (floor to wall, wall to ceiling).
    /// - Walking off an edge, it goes round the edge onto the side of the block.
    /// - It can walk one way and look another (Look), so it can run sideways round you.
    /// - Leap, Drop and Knock let go of the surface: then it falls under gravity and grabs the first face it touches.
    /// - If the block it holds is dug away it falls.
    /// Position and turn are smoothed, so changing surface looks like a climb and not a snap.
    /// </summary>
    public sealed class SpiderMover
    {
        public const float Gravity = 20f, Radius = .32f;

        public Vector3 Point { get; private set; }        // on the surface; in the air the middle of the body
        public int Face { get; private set; } = SpiderGrid.Floor;
        public Vector3 Forward { get; private set; } = Vector3.forward;
        public bool Air { get; private set; }
        public Vector3 Velocity { get; private set; }     // in the air
        public bool Drowned { get; private set; }
        public Vector3 Up => SpiderGrid.Dir[Face];
        public SurfaceNode Node => new SurfaceNode(SpiderGrid.CellOf(Point + Up * .5f), Face);

        /// <summary>What is drawn and sent to joined games.</summary>
        public Vector3 DrawnPoint => Shown + sink;
        Vector3 Shown => (Air ? Point - turn * Vector3.up * .35f : Point) + lag;
        Vector3 sink;     // on a half block: half a block lower than the face it thinks it holds (World/HalfBlocks.cs)
        public Quaternion DrawnTurn => turn;

        Vector3 lag;
        Quaternion turn = Quaternion.identity;
        float airTime;

        public void Place(SurfaceNode at, Vector3 forward)
        {
            Face = at.Face;
            Point = at.Point;
            Air = false;
            SetForward(forward);
            turn = Quaternion.LookRotation(Forward, Up);
            lag = Vector3.zero;
        }

        void SetForward(Vector3 want)
        {
            var f = Vector3.ProjectOnPlane(want, Up);
            if (f.sqrMagnitude < .0004f) f = Vector3.ProjectOnPlane(Forward, Up);
            if (f.sqrMagnitude < .0004f) f = Vector3.ProjectOnPlane(turn * Vector3.up, Up);
            if (f.sqrMagnitude < .0004f) f = SpiderGrid.Dir[(Face + 2) % 6];
            Forward = f.normalized;
        }

        /// <summary>Lets go and flies. The surface no longer matters until it touches something again.</summary>
        public void Launch(Vector3 velocity)
        {
            if (!Air)
            {
                var drawn = Shown;
                Point += Up * .4f;
                Air = true;
                airTime = 0f;
                lag = drawn - (Point - turn * Vector3.up * .35f);
            }
            Velocity = velocity;
        }

        /// <summary>wish: which way and how fast (blocks a second, any direction: only the part along the surface counts).
        /// look: where to face (zero: the way it walks).</summary>
        public void Tick(VoxelWorld world, Vector3 wish, Vector3 look, float dt)
        {
            if (Air) Fly(world, dt);
            else
            {
                if (!SpiderGrid.Solid(world, Node.Cell - SpiderGrid.Dir[Face]) || !SpiderGrid.Open(world, Node.Cell)) Lost(world);
                if (!Air) Walk(world, wish, look, dt);
            }
            lag *= Mathf.Exp(-15f * dt);
            var cell = Node.Cell;
            var low = !Air && Face == SpiderGrid.Floor ? Vector3.up * HalfBlocks.Sink(world, cell.x, cell.y, cell.z) : Vector3.zero;
            sink = Vector3.Lerp(sink, low, 1f - Mathf.Exp(-15f * dt));
            var upright = Air ? Vector3.Slerp(turn * Vector3.up, Vector3.up, Mathf.Clamp01(airTime * 2f)) : Up;
            var ahead = Air ? (Velocity.x * Velocity.x + Velocity.z * Velocity.z > .5f ? Velocity : turn * Vector3.forward) : Forward;
            ahead = Vector3.ProjectOnPlane(ahead, upright);
            if (ahead.sqrMagnitude > .001f)
                turn = Quaternion.Slerp(turn, Quaternion.LookRotation(ahead, upright), 1f - Mathf.Exp(-14f * dt));
        }

        // The block under it is gone, or a block was put where it stands.
        void Lost(VoxelWorld world)
        {
            if (SpiderGrid.Open(world, Node.Cell)) { Launch(Up * 1.2f); return; }
            if (!SpiderGrid.Nearest(world, Point + Up * .4f, 2, out var near)) return;
            var drawn = Shown;
            Face = near.Face;
            Point = near.Point;
            SetForward(Forward);
            lag = drawn - Point;
        }

        void Walk(VoxelWorld world, Vector3 wish, Vector3 look, float dt)
        {
            var dir = Vector3.ProjectOnPlane(wish, Up);
            float left = Mathf.Min(dir.magnitude * dt, 1f);
            if (left > .0001f)
            {
                dir.Normalize();
                while (left > .0001f)
                {
                    float s = Mathf.Min(left, .12f);
                    if (!Step(world, ref dir, s)) break;
                    left -= s;
                }
                if (look == Vector3.zero) SetForward(dir);
            }
            if (look != Vector3.zero) SetForward(look);
        }

        // One short step. A change of surface turns 'dir' with it, so the walk goes on up the wall or down the side.
        bool Step(VoxelWorld world, ref Vector3 dir, float s)
        {
            Vector3 up = Up, centre = Point + up * .5f;
            int upAxis = Face >> 1;
            Vector3 go = dir;
            for (int k = 0; k < 3; k++)
            {
                if (k == upAxis || Mathf.Abs(dir[k]) < .001f) continue;
                bool plus = dir[k] > 0f;
                var probe = centre;
                probe[k] += dir[k] * s + (plus ? Radius : -Radius);
                var cell = SpiderGrid.CellOf(probe);
                if (SpiderGrid.Open(world, cell)) continue;
                if (SpiderGrid.Solid(world, cell) && Mathf.Abs(dir[k]) > .5f)
                {
                    // Up the wall.
                    var p = Point + up * Radius;
                    p[k] = plus ? cell[k] : cell[k] + 1;
                    TurnOnto(SpiderGrid.FaceOf(k, !plus), p, ref dir);
                    return true;
                }
                go[k] = 0f;                                      // slides along it (or along water and lava)
            }
            if (go.sqrMagnitude < .0001f) return false;
            for (int k = 0; k < 3; k++)
            {
                if (k == upAxis || Mathf.Abs(go[k]) < .001f) continue;
                var one = Point;
                one[k] += go[k] * s;
                var under = SpiderGrid.CellOf(one - up * .5f);
                if (SpiderGrid.Solid(world, under)) continue;
                bool plus = go[k] > 0f;
                if (Mathf.Abs(go[k]) > .4f && SpiderGrid.Open(world, under) && SpiderGrid.Open(world, SpiderGrid.CellOf(one + up * .5f)))
                {
                    // Over the edge and down the side.
                    var p = Point - up * Radius;
                    p[k] = plus ? under[k] : under[k] + 1;
                    TurnOnto(SpiderGrid.FaceOf(k, plus), p, ref dir);
                    return true;
                }
                go[k] = 0f;
            }
            if (go.sqrMagnitude < .0001f) return false;
            var to = Point + go * s;
            // Both ways were fine alone; the corner between them may still be a hole or a block.
            if (!SpiderGrid.Solid(world, SpiderGrid.CellOf(to - up * .5f)) || !SpiderGrid.Open(world, SpiderGrid.CellOf(to + up * .5f)))
            {
                int k = Mathf.Abs(go[(upAxis + 1) % 3]) > Mathf.Abs(go[(upAxis + 2) % 3]) ? (upAxis + 1) % 3 : (upAxis + 2) % 3;
                to = Point;
                to[k] += go[k] * s;
            }
            Point = to;
            return true;
        }

        void TurnOnto(int face, Vector3 point, ref Vector3 dir)
        {
            var drawn = Shown;
            var swing = Quaternion.FromToRotation(Up, SpiderGrid.Dir[face]);
            Face = face;
            Point = point;
            dir = Vector3.ProjectOnPlane(swing * dir, Up).normalized;
            SetForward(swing * Forward);
            lag = drawn - Point;
        }

        void Fly(VoxelWorld world, float dt)
        {
            airTime += dt;
            var v = Velocity + Vector3.down * Gravity * dt;
            v.y = Mathf.Max(v.y, -28f);
            Velocity = v;
            Vector3 move = v * dt;
            int n = Mathf.Max(1, Mathf.CeilToInt(move.magnitude / .15f));
            move /= n;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    if (move[k] == 0f) continue;
                    bool plus = move[k] > 0f;
                    var p = Point;
                    p[k] += move[k];
                    var probe = p;
                    probe[k] += plus ? Radius : -Radius;
                    var cell = SpiderGrid.CellOf(probe);
                    if (!world.TryGetBlock(cell.x, cell.y, cell.z, out var b))
                    { v[k] = 0f; move[k] = 0f; Velocity = v; continue; }           // the edge of the loaded world
                    if (!BlockInfo.IsSolid(b))
                    {
                        Point = p;
                        if (BlockInfo.IsLiquid(b)) { Drowned = true; return; }
                        continue;
                    }
                    // Grabs hold.
                    var drawn = Shown;
                    int face = SpiderGrid.FaceOf(k, !plus);
                    var at = Point;
                    at[k] = plus ? cell[k] : cell[k] + 1;
                    if (!SpiderGrid.Open(world, SpiderGrid.CellOf(at + (Vector3)SpiderGrid.Dir[face] * .5f)) ||
                        !SpiderGrid.Solid(world, SpiderGrid.CellOf(at - (Vector3)SpiderGrid.Dir[face] * .5f)))
                    { v[k] = 0f; move[k] = 0f; Velocity = v; continue; }
                    Face = face;
                    Point = at;
                    Air = false;
                    SetForward(turn * Vector3.forward);
                    lag = drawn - Point;
                    Velocity = Vector3.zero;
                    return;
                }
        }
    }
}
