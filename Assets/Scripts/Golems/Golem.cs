using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum GolemState : byte { Hidden, Peeking, Running, Settling }

    /// <summary>
    /// A very shy creature that passes for a block. Left alone with its back to nobody's eyes, it lifts itself on its legs
    /// and peeks; look its way and it drops; walk up to it and it sprints off to hide somewhere else. It hurts nobody and
    /// cannot be hurt. The host runs it; joined games show copies. Numbers in GolemSettings.
    /// </summary>
    public sealed class Golem : MonoBehaviour
    {
        public static readonly List<Golem> All = new List<Golem>();

        public GolemKind Kind { get; private set; }
        public GolemState State { get; private set; }
        /// <summary>The block it passes for.</summary>
        public BlockType Disguise { get; private set; }
        /// <summary>The cell it hides in (on the run: the one it is in now).</summary>
        public Vector3Int Cell { get; private set; }
        /// <summary>0 a block, 1 up on its legs.</summary>
        public float Rise { get; private set; }
        /// <summary>Its eyes: 0 shut, 1 open, a little over when startled.</summary>
        public float Open { get; private set; }
        public int Side { get; private set; } = 4;
        /// <summary>How long it has been left alone, and how long it wants to be before it peeks (tests).</summary>
        internal float Calm, Wait;
        public int NetId;

        GolemModel model;
        Interp path;
        public bool Remote => path != null;

        float nextLook, peekLeft, lonely, blink = 2f, phase, stride, cornered, nextRoute, nextFooting, lit;
        bool watched;
        WorldPlayer curious, threat;
        bool hasCurious, hasThreat;
        Vector3Int litCell;
        readonly List<Vector3Int> route = new List<Vector3Int>();
        int step;

        public static Golem Spawn(GolemKind kind, Vector3Int cell, BlockType disguise)
        {
            var g = new GameObject(kind == GolemKind.Wood ? "Wood golem" : "Stone golem").AddComponent<Golem>();
            g.Kind = kind;
            g.Disguise = disguise;
            g.Cell = cell;
            g.transform.position = Middle(cell);
            g.model = new GolemModel(g.transform, kind);
            g.model.Dress(VoxelWorld.Instance, cell, disguise, true);
            g.litCell = cell;
            g.NewWait(0f);
            return g;
        }

        public static Golem SpawnRemote(int id, GolemKind kind, Vector3 feet, BlockType disguise)
        {
            var g = Spawn(kind, Vector3Int.FloorToInt(feet + Vector3.up * .01f), disguise);
            g.transform.position = feet;
            g.path = new Interp();
            g.NetId = id;
            return g;
        }

        static Vector3 Middle(Vector3Int c) => new Vector3(c.x + .5f, c.y, c.z + .5f);
        // Where its feet belong in this cell: half a block lower over a half block (World/HalfBlocks.cs).
        static float Foot(VoxelWorld world, Vector3Int c) => c.y + HalfBlocks.Sink(world, c.x, c.y, c.z);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void OnDestroy() => model?.Destroy();

        void NewWait(float extra)
        {
            Calm = 0f;
            Wait = Random.Range(GolemSettings.WaitMin, GolemSettings.WaitMax) + extra;
        }

        // ---- what joined games get ----------------------------------------------------------------------------------

        public byte Flags => (byte)((int)State | (Side - 2) << 2 | (Open > 1.05f ? 3 : Open > .5f ? 1 : 0) << 4);

        public void ApplyRemote(double time, Vector3 feet, float yaw, byte flags, byte disguise, byte rise)
        {
            path.Add(time, feet, yaw);
            var state = (GolemState)(flags & 3);
            if (state != State) Voice(state);
            State = state;
            Side = ((flags >> 2) & 3) + 2;
            shownOpen = ((flags >> 4) & 3) == 3 ? 1.15f : ((flags >> 4) & 3) == 1 ? 1f : 0f;
            Rise = rise / 250f;
            if ((BlockType)disguise != Disguise) { Disguise = (BlockType)disguise; redress = true; }
        }

        float shownOpen;
        bool redress;

        // ---- every frame --------------------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.deltaTime;
            var world = VoxelWorld.Instance;
            if (dt <= 0f || world == null) return;
            Vector3 before = transform.position;
            if (Remote)
            {
                if (path.Empty) return;
                path.Sample(NetClient.RenderTime, out var feet, out float yaw);
                transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
                Cell = Vector3Int.FloorToInt(feet + Vector3.up * .01f);
                Open = Mathf.MoveTowards(Open, shownOpen, dt * 6f);
            }
            else Tick(world, dt);
            Draw(world, before, dt);
        }

        void Draw(VoxelWorld world, Vector3 before, float dt)
        {
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            float travel = moved.magnitude;
            stride = Mathf.MoveTowards(stride, travel > dt * .5f ? 1f : 0f, dt * 8f);
            float was = phase;
            phase = Mathf.Repeat(phase + Mathf.Min(travel, 1f) * (2f * Mathf.PI / 1.1f), 2f * Mathf.PI);
            if (stride > .5f && (was < Mathf.PI) != (phase < Mathf.PI)) GolemSound.Patter(transform.position);

            // Light and texture: a new hiding place gets the texture of that place, on the move only the light changes.
            bool still = State == GolemState.Hidden || State == GolemState.Settling;
            if (redress && still) { model.Dress(world, Cell, Disguise, true); litCell = Cell; redress = false; lit = Time.time; }
            else if (Cell != litCell || Time.time >= lit + .5f)
            {
                // A hidden one is dressed anew now and then: the blocks round it may have changed.
                model.Dress(world, Cell, Disguise, still && State == GolemState.Hidden);
                litCell = Cell;
                lit = Time.time;
            }
            model.Face(Side);
            model.Pose(Rise, Open, phase, stride);
        }

        // ---- thinking (host) ----------------------------------------------------------------------------------------

        Vector3 Heart => transform.position + Vector3.up * (.5f + Rise * GolemModel.LegLift);

        void Look(VoxelWorld world)
        {
            watched = hasCurious = hasThreat = false;
            float nearCurious = float.MaxValue, nearThreat = float.MaxValue;
            Vector3 heart = Heart, feet = transform.position;
            var gm = GameManager.Instance;
            foreach (var who in WorldPlayers.All())   // dev mode counts too, as for animals
            {
                if (who.Remote == null ? gm.Dead : who.Remote.Dead) continue;
                Vector3 to = heart - who.Eye;
                float far = to.magnitude;
                if (far > GolemSettings.WatchRange) continue;
                bool sees = GolemSpot.Sees(world, who.Eye, heart + Vector3.up * .35f) || GolemSpot.Sees(world, who.Eye, heart);
                var pivot = gm.Player.CameraPivot;
                Vector3 look = who.Remote != null ? who.Remote.Look : pivot != null ? pivot.forward : Vector3.forward;
                float size = Mathf.Asin(Mathf.Min(1f, .6f / Mathf.Max(.6f, far))) * Mathf.Rad2Deg;
                if (sees && Vector3.Angle(look, to) - size < GolemSettings.WatchAngle) watched = true;
                if (sees && far < GolemSettings.CuriousRange && far < nearCurious) { nearCurious = far; curious = who; hasCurious = true; }

                Vector3 flat = who.Feet - feet;
                float up = Mathf.Abs(flat.y);
                flat.y = 0f;
                float d = flat.magnitude;
                float shy = Mathf.Max(GolemSettings.SneakFleeRange, GolemSettings.FleeRange * (1f - who.Hidden));
                if (d < shy && up < 2.5f && (sees || d < 2f) && d < nearThreat) { nearThreat = d; threat = who; hasThreat = true; }
            }
        }

        void Tick(VoxelWorld world, float dt)
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .05f;
                Look(world);
            }
            switch (State)
            {
                case GolemState.Hidden: Hide(world, dt); break;
                case GolemState.Peeking: Peek(world, dt); break;
                case GolemState.Running: Run(world, dt); break;
                case GolemState.Settling: Settle(world, dt); break;
            }
        }

        void Become(GolemState next)
        {
            if (next == State) return;
            State = next;
            Voice(next);
        }

        void Voice(GolemState next)
        {
            if (next == GolemState.Peeking) GolemSound.Creak(transform.position + Vector3.up * .3f, Kind);
            else if (next == GolemState.Running) GolemSound.Squeak(transform.position + Vector3.up * .6f, Kind);
        }

        void Turn(float yaw, float speed, float dt) =>
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), speed * dt);

        void Hide(VoxelWorld world, float dt)
        {
            Open = Mathf.MoveTowards(Open, 0f, dt * 12f);
            if (Open < .3f) Rise = Mathf.MoveTowards(Rise, 0f, dt / GolemSettings.HideSeconds);
            Turn(0f, 500f, dt);

            if (Time.time >= nextFooting)
            {
                nextFooting = Time.time + .4f;
                // Somebody dug it up or built where it sits.
                if (!GolemSpot.Stand(world, Cell) && Time.time >= cornered) { Flee(world); return; }
            }
            if (hasThreat && Time.time >= cornered) { Flee(world); return; }
            if (watched) Calm = 0f;
            else if (hasCurious) { if (Time.time >= cornered) Calm += dt; }
            else Calm = Mathf.Max(0f, Calm - dt * .5f);
            if (Calm >= Wait && Rise <= 0f) PeekNow();
        }

        /// <summary>Starts a peek (also tests and pictures).</summary>
        internal void PeekNow()
        {
            peekLeft = Random.Range(GolemSettings.PeekMin, GolemSettings.PeekMax);
            lonely = 0f;
            if (hasCurious) Side = GolemModel.SideToward(curious.Feet - transform.position);
            peeked = 0f;
            Become(GolemState.Peeking);
        }

        float peeked;

        void Peek(VoxelWorld world, float dt)
        {
            if (hasThreat) { Flee(world); return; }
            if (watched)
            {
                // Seen! Down at once, and warier for a while.
                NewWait(GolemSettings.WaryExtra);
                Become(GolemState.Hidden);
                return;
            }
            peekLeft -= dt;
            lonely = hasCurious ? 0f : lonely + dt;
            if (peekLeft <= 0f || lonely > 1.5f)
            {
                NewWait(0f);
                Become(GolemState.Hidden);
                return;
            }
            // First it only just leaves the ground, waits, and then comes right up to look.
            peeked += dt;
            float k = peeked / GolemSettings.RiseSeconds;
            Rise = k < .35f ? Mathf.SmoothStep(0f, .42f, k / .35f) : k < .75f ? .42f : Mathf.SmoothStep(.42f, 1f, (k - .75f) / .45f);
            blink -= dt;
            if (blink <= -.13f) blink = Random.Range(1.5f, 4.5f);
            Open = Mathf.MoveTowards(Open, k < .5f || blink < 0f ? 0f : 1f, dt * 8f);
            if (hasCurious && k > .9f)
            {
                Vector3 to = curious.Feet - transform.position;
                Turn(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - GolemModel.SideYaw(Side), 55f, dt);
            }
        }

        /// <summary>Somebody came too close, or hit it: up and away to a new hiding place.</summary>
        public void Scare()
        {
            if (Remote) return;
            var world = VoxelWorld.Instance;
            if (world == null || State == GolemState.Running) return;
            cornered = 0f;
            Look(world);
            Flee(world);
        }

        void Flee(VoxelWorld world)
        {
            nextRoute = Time.time + .7f;
            if (!GolemRoute.Find(world, this, Cell, route))
            {
                // Nowhere to go: sit tight and hope.
                cornered = Time.time + 3f;
                NewWait(GolemSettings.WaryExtra);
                Become(GolemState.Hidden);
                return;
            }
            step = 0;
            NewWait(GolemSettings.WaryExtra);
            Become(GolemState.Running);
        }

        void Run(VoxelWorld world, float dt)
        {
            Rise = Mathf.MoveTowards(Rise, 1f, dt * 7f);
            Open = Mathf.MoveTowards(Open, 1.15f, dt * 10f);
            // Somebody in the way or on its heels: think again.
            if (hasThreat && Time.time >= nextRoute) { nextRoute = Time.time + .7f; if (GolemRoute.Find(world, this, Cell, route)) step = 0; }

            Vector3 p = transform.position;
            float move = GolemSettings.RunSpeed * dt * Mathf.Lerp(.35f, 1f, Rise);
            Vector3 heading = Vector3.zero;
            while (step < route.Count && move > 0f)
            {
                var next = route[step];
                if (!GolemSpot.Stand(world, next))
                {
                    route.Clear();
                    if (GolemRoute.Find(world, this, Cell, route)) step = 0;
                    break;
                }
                Vector3 goal = Middle(next), flat = goal - p;
                flat.y = 0f;
                float left = flat.magnitude;
                if (left > .001f) heading = flat / left;
                // Up a step it jumps before it gets to the edge, down it falls after it.
                float nextFoot = Foot(world, next);
                if (nextFoot > p.y + .05f) { p.y = Mathf.MoveTowards(p.y, nextFoot, dt * 12f); if (nextFoot - p.y > .35f) break; }
                if (left <= move)
                {
                    p.x = goal.x; p.z = goal.z;
                    move -= left;
                    Cell = next;
                    step++;
                }
                else
                {
                    p += heading * move;
                    move = 0f;
                    if (left < .5f) Cell = next;
                }
            }
            float foot = Foot(world, Cell);
            if (p.y > foot) p.y = Mathf.MoveTowards(p.y, foot, dt * 9f);
            transform.position = p;
            if (heading != Vector3.zero) Turn(Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg - GolemModel.SideYaw(Side), 900f, dt);

            if (step < route.Count) return;
            transform.position = new Vector3(Cell.x + .5f, foot, Cell.z + .5f);
            if (hasThreat) { Flee(world); return; }
            if (GolemSpot.Hiding(world, Cell, Kind, out var disguise) && disguise != Disguise) { Disguise = disguise; redress = true; }
            Become(GolemState.Settling);
        }

        void Settle(VoxelWorld world, float dt)
        {
            if (hasThreat) { Flee(world); return; }
            Open = Mathf.MoveTowards(Open, 0f, dt * 5f);
            Turn(0f, 360f, dt);
            Rise = Mathf.MoveTowards(Rise, 0f, dt / GolemSettings.SettleSeconds);
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, Foot(world, Cell), dt * 9f);
            transform.position = p;
            if (Rise <= 0f) Become(GolemState.Hidden);
        }

        // ---- being clicked on ---------------------------------------------------------------------------------------

        /// <summary>Distance along the ray to it, or -1.</summary>
        public float RayHit(Vector3 origin, Vector3 dir)
        {
            Vector3 p = transform.position;
            return Combat.RayBox(origin, dir, new Vector3(p.x - .5f, p.y, p.z - .5f), new Vector3(p.x + .5f, p.y + 1f + Rise * GolemModel.LegLift, p.z + .5f));
        }
    }
}
