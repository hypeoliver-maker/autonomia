using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Every number of the zip line.</summary>
    public static class ZipSettings
    {
        public const float Height = 2.3f;          // the cable above the floor of an anchor
        public const float Hang = 2.1f;            // your feet below the cable (your eyes are 0.48 below it)
        public const float MinLength = 3f, MaxLength = 160f;
        public const int MostCables = 3;           // on one anchor

        // the ride, in blocks per second (and per second per second)
        public const float SlopeSpeed = 12f, SteepSpeed = 19f;       // gravity takes you down
        public const float FlatSpeed = 9f, ClimbSpeed = 8f;          // the trolley's own motor, level and up
        public const float PullAway = 5f, SlopePull = 13f;           // acceleration, and what a steeper cable adds
        public const float MotorPull = 6f;
        public const float Braking = 11f, BrakedSpeed = 3f, CreepSpeed = 1.4f;
        public const float Widen = 14f;            // degrees added to the view at full speed
    }

    /// <summary>
    /// Zip lines (Oliver, 25 Dec 2026): a steel cable between two anchors, to get down into your mine and back up. The anchors are
    /// building pieces (Home/, shape ZipAnchor); this keeps which pairs are joined, checks there is room to ride, and is saved with
    /// the world and sent to friends. The ride is ZipRide.cs, the drawing ZipView.cs.
    /// </summary>
    public static class ZipLines
    {
        public struct Line { public Vector3Int A, B; public Vector3Int Other(Vector3Int p) => p == A ? B : A; public bool At(Vector3Int p) => p == A || p == B; }

        public static readonly List<Line> All = new List<Line>();
        /// <summary>Goes up with every change, for whoever draws or sends the cables.</summary>
        public static int Version { get; private set; } = 1;
        /// <summary>On a joined friend's game: the anchor your next cable starts from, told by the host.</summary>
        public static Vector3Int? Told;

        static ZipLines() => Home.Changed += OnPiece;

        public static bool IsAnchor(Vector3Int p) => Home.DefAt(p)?.Shape == HomeShape.ZipAnchor;
        public static bool IsAnchorItem(ushort item) => HomeBlocks.OfItem(item)?.Shape == HomeShape.ZipAnchor;

        /// <summary>Where the cable is fixed at this anchor.</summary>
        public static Vector3 Point(Vector3Int anchor) => anchor + new Vector3(0.5f, ZipSettings.Height, 0.5f);

        /// <summary>The anchor your next cable starts from, or null.</summary>
        public static Vector3Int? Pending
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null) return null;
                var p = Net.IsClient ? Told : gm.Local.ZipStart;
                return p is Vector3Int at && IsAnchor(at) ? p : null;
            }
        }

        public static int CountAt(Vector3Int p)
        {
            int n = 0;
            foreach (var l in All) if (l.At(p)) n++;
            return n;
        }

        public static bool Joined(Vector3Int a, Vector3Int b)
        {
            foreach (var l in All) if (l.At(a) && l.At(b)) return true;
            return false;
        }

        public static void Add(Vector3Int a, Vector3Int b)
        {
            if (a == b || Joined(a, b)) return;
            All.Add(new Line { A = a, B = b });
            Version++;
        }

        static void RemoveAt(Vector3Int p)
        {
            if (All.RemoveAll(l => l.At(p)) > 0) Version++;
        }

        // An anchor was taken away (broken, blown up...): its cables go with it. Friends get the new list from the host.
        static void OnPiece(Vector3Int p, ushort before, ushort after)
        {
            if (Net.IsClient || before == 0) return;
            if (HomeBlocks.Def(before)?.Shape != HomeShape.ZipAnchor) return;
            if (after != 0 && HomeBlocks.Def(after)?.Shape == HomeShape.ZipAnchor) return;
            RemoveAt(p);
        }

        public static void Clear() { All.Clear(); Told = null; Version++; }

        public static int[] Export()
        {
            var a = new int[All.Count * 6];
            for (int i = 0; i < All.Count; i++)
            {
                var l = All[i];
                a[i * 6] = l.A.x; a[i * 6 + 1] = l.A.y; a[i * 6 + 2] = l.A.z; a[i * 6 + 3] = l.B.x; a[i * 6 + 4] = l.B.y; a[i * 6 + 5] = l.B.z;
            }
            return a;
        }

        public static void Import(int[] a)
        {
            All.Clear(); Version++;
            if (a == null) return;
            for (int i = 0; i + 5 < a.Length; i += 6)
                All.Add(new Line { A = new Vector3Int(a[i], a[i + 1], a[i + 2]), B = new Vector3Int(a[i + 3], a[i + 4], a[i + 5]) });
        }

        // ---- is there room? ----

        static readonly List<Bounds> boxes = new List<Bounds>();
        public static bool SolidAt(VoxelWorld world, Vector3 p)
        {
            var c = Vector3Int.FloorToInt(p);
            if (c.y < 0 || c.y >= Chunk.H) return false;
            boxes.Clear();
            Home.Solids(world, c.x, c.y, c.z, boxes);
            foreach (var b in boxes) if (b.Contains(p)) return true;
            return false;
        }

        // the trolley, your eyes, your chest and your hips, below the cable
        static readonly float[] Down = { 0.05f, 0.48f, 0.95f, 1.35f };

        /// <summary>Would somebody hanging from the cable at this point be inside something?</summary>
        public static bool Blocked(VoxelWorld world, Vector3 cable, Vector3 dir)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
            foreach (float d in Down)
                for (int k = -1; k <= 1; k++)
                    if (SolidAt(world, cable + Vector3.down * d + side * (k * 0.28f))) return true;
            return false;
        }

        /// <summary>Why no cable can go from a to b, or null if it can.</summary>
        public static string Check(VoxelWorld world, Vector3Int a, Vector3Int b)
        {
            var from = Point(a);
            var to = Point(b);
            var d = to - from;
            float length = d.magnitude;
            if (length < ZipSettings.MinLength) return "Too close to the other anchor";
            if (length > ZipSettings.MaxLength) return "Too long: " + Mathf.RoundToInt(length) + " blocks, a cable reaches " + ZipSettings.MaxLength;
            if (new Vector2(d.x, d.z).magnitude < Mathf.Abs(d.y) * 0.25f) return "Too steep: move further out";
            if (Joined(a, b)) return "These two are joined already";
            if (CountAt(a) >= ZipSettings.MostCables || CountAt(b) >= ZipSettings.MostCables) return "That anchor cannot hold another cable";
            var dir = d / length;
            for (float s = 0f; s <= length; s += 0.2f)
            {
                var p = from + dir * s;
                var c = Vector3Int.FloorToInt(p);
                if (!world.IsLoaded(c.x / Chunk.S, c.z / Chunk.S)) return "Too far away to see the whole way";
                if (Blocked(world, p, dir)) return "Something is in the way, " + Mathf.RoundToInt(s) + " blocks along";
            }
            return null;
        }
    }
}
