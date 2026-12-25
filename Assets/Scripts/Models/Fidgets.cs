using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What hands do when you stand still for a while.</summary>
    public enum Fidget : byte { None, Look, Edge, Twirl, Flip, Warm, Lift, Smell, Toss, Palm, Stretch, Brush, Shoulder, Wipe }

    /// <summary>
    /// The little scenes of the hands, as key frames: a gem is held up and turned in the light, a hand runs along the edge of a sword, a
    /// knife is flipped, a block tossed, the free hand warms itself at a torch. All in camera space like the poses in ToolView. A key
    /// without a right hand is the ordinary rest pose, so every scene begins and ends there.
    /// </summary>
    public static class Fidgets
    {
        sealed class Key
        {
            public float T;
            public bool Rest;
            public Vector3 P, U, F;                 // the right hand (what it holds points along U and works towards F)
            public float L;                         // how much the left hand takes part (0: at rest, or on its grip)
            public Vector3 LP, LU, LF; public HandShape LS;
            public bool On;                         // LP is a place on the thing you hold (its own space), plus a hand's thickness towards you
            public float Up, Spin;                  // the thing leaves the hand: how high, and how far round (degrees)
            public float Shine; public Vector3 ShineAt;   // a glint, at this place on the thing
            public HandShape RS;                    // an empty right hand
        }

        public struct Frame
        {
            public Vector3 At; public Quaternion Turn;
            public HandReach Left;                  // its weight: how much the left hand takes part
            public float Up, Spin, Shine; public Vector3 ShineAt;
            public HandShape Right;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Key Rest(float t) => new Key { T = t, Rest = true };
        static Key R(float t, Vector3 p, Vector3 u, Vector3 f) => new Key { T = t, P = p, U = u, F = f };
        static Key Left(Key k, Vector3 p, Vector3 u, Vector3 f, HandShape s, float w = 1f) { k.L = w; k.LP = p; k.LU = u; k.LF = f; k.LS = s; return k; }
        static Key OnIt(Key k, Vector3 p, Vector3 u, Vector3 f, HandShape s) { Left(k, p, u, f, s); k.On = true; return k; }
        static Key Shine(Key k, Vector3 at, float much = 1f) { k.Shine = much; k.ShineAt = at; return k; }
        static Key Air(Key k, float up, float spin) { k.Up = up; k.Spin = spin; return k; }
        static Key Shape(Key k, HandShape s) { k.RS = s; return k; }

        static readonly Vector3 Out = V(-0.42f, -0.62f, 0.26f), OutUp = V(0.25f, 0.85f, 0.45f), OutFace = V(0.3f, -0.4f, 0.85f);   // the left hand on its way in or out

        static readonly Dictionary<Fidget, Key[]> scenes = new Dictionary<Fidget, Key[]>
        {
            // Up to your eyes, turned round once with the fingers of the other hand, held against the light.
            [Fidget.Look] = new[]
            {
                Rest(0f),
                Left(R(0.55f, V(0.11f, -0.245f, 0.40f), V(-0.06f, 0.99f, 0.10f), V(-0.95f, -0.05f, 0.25f)), Out, OutUp, OutFace, HandShape.Loose, 0f),
                Shine(Left(R(1.10f, V(0.075f, -0.235f, 0.315f), V(-0.10f, 0.97f, -0.16f), V(-1f, -0.08f, 0.05f)), V(-0.20f, -0.36f, 0.34f), V(0.45f, 0.80f, 0.20f), V(0.80f, -0.35f, 0.35f), HandShape.Loose, 0.8f), V(0f, 0.20f, 0.03f)),
                Left(R(1.65f, V(0.075f, -0.225f, 0.305f), V(0.10f, 0.96f, -0.20f), V(-0.80f, 0.05f, 0.60f)), V(-0.085f, -0.215f, 0.315f), V(0.62f, 0.72f, 0.15f), V(0.72f, -0.55f, 0.35f), HandShape.Loose),
                Shine(Left(R(2.20f, V(0.070f, -0.225f, 0.300f), V(-0.16f, 0.96f, -0.16f), V(-0.85f, -0.05f, -0.52f)), V(-0.080f, -0.190f, 0.300f), V(0.66f, 0.70f, 0.10f), V(0.70f, -0.60f, 0.30f), HandShape.Loose), V(0f, 0.12f, -0.05f)),
                Left(R(2.65f, V(0.080f, -0.200f, 0.320f), V(0.05f, 0.98f, 0.05f), V(-1f, 0f, 0.12f)), V(-0.24f, -0.42f, 0.32f), V(0.45f, 0.80f, 0.30f), V(0.75f, -0.35f, 0.45f), HandShape.Loose, 0.7f),
                Shine(R(3.15f, V(0.105f, -0.095f, 0.380f), V(-0.10f, 0.93f, 0.34f), V(-0.95f, -0.12f, 0.12f)), V(0f, 0.22f, 0f), 1.25f),
                R(3.60f, V(0.115f, -0.110f, 0.395f), V(-0.12f, 0.94f, 0.30f), V(-0.88f, -0.10f, 0.42f)),
                Rest(4.25f),
            },
            // The sword lies across the view, the other hand runs along the blade to the point, then you look down its edge.
            [Fidget.Edge] = new[]
            {
                Rest(0f),
                Left(R(0.60f, V(0.27f, -0.215f, 0.47f), V(-0.95f, 0.27f, 0.12f), V(0.25f, 0.90f, -0.30f)), Out, OutUp, OutFace, HandShape.Open, 0f),
                OnIt(R(1.05f, V(0.265f, -0.180f, 0.43f), V(-0.965f, 0.22f, 0.10f), V(0.22f, 0.86f, -0.42f)), V(0f, 0.17f, 0f), V(0.50f, 0.84f, 0.20f), V(0.05f, -0.22f, 0.97f), HandShape.Open),
                Shine(OnIt(R(1.65f, V(0.262f, -0.172f, 0.42f), V(-0.965f, 0.23f, 0.10f), V(0.22f, 0.84f, -0.46f)), V(0f, 0.34f, 0f), V(0.42f, 0.88f, 0.20f), V(0.05f, -0.22f, 0.97f), HandShape.Open), V(0f, 0.25f, 0f), 0.5f),
                Shine(OnIt(R(2.25f, V(0.260f, -0.170f, 0.42f), V(-0.955f, 0.27f, 0.10f), V(0.26f, 0.84f, -0.44f)), V(0f, 0.52f, 0f), V(0.32f, 0.92f, 0.20f), V(0.05f, -0.22f, 0.97f), HandShape.Open), V(0f, 0.43f, 0f), 0.6f),
                Shine(Left(R(2.70f, V(0.255f, -0.175f, 0.42f), V(-0.930f, 0.34f, 0.12f), V(0.32f, 0.84f, -0.38f)), V(-0.47f, -0.10f, 0.42f), V(-0.10f, 0.96f, 0.25f), V(0.30f, -0.25f, 0.90f), HandShape.Open), V(0f, 0.72f, 0f), 1.4f),
                Left(R(3.20f, V(0.135f, -0.195f, 0.35f), V(-0.20f, 0.26f, 0.95f), V(-0.35f, -0.90f, 0.18f)), Out, OutUp, OutFace, HandShape.Open, 0f),
                R(3.75f, V(0.130f, -0.185f, 0.34f), V(-0.16f, 0.24f, 0.96f), V(0.30f, -0.92f, 0.28f)),
                Rest(4.45f),
            },
            // Once round the wrist.
            [Fidget.Twirl] = new[]
            {
                Rest(0f),
                Air(R(0.30f, V(0.36f, -0.27f, 0.56f), V(-0.10f, 0.95f, 0.20f), V(-0.40f, -0.05f, 0.90f)), 0f, 0f),
                Air(R(0.95f, V(0.36f, -0.25f, 0.56f), V(-0.10f, 0.95f, 0.20f), V(-0.40f, -0.05f, 0.90f)), 0f, 720f),
                Air(R(1.10f, V(0.34f, -0.31f, 0.52f), V(-0.14f, 0.93f, 0.30f), V(-0.55f, -0.05f, 0.80f)), 0f, 720f),
                Air(Rest(1.50f), 0f, 720f),
            },
            // The knife leaves the hand, turns over in the air and comes back.
            [Fidget.Flip] = new[]
            {
                Rest(0f),
                R(0.30f, V(0.23f, -0.31f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)),
                Air(R(0.42f, V(0.22f, -0.22f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.04f, 20f),
                Air(R(0.62f, V(0.22f, -0.27f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.24f, 190f),
                Air(R(0.82f, V(0.22f, -0.25f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.02f, 360f),
                Air(R(0.95f, V(0.23f, -0.32f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0f, 360f),
                Air(R(1.35f, V(0.23f, -0.30f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0f, 360f),
                Air(R(1.47f, V(0.22f, -0.21f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.05f, 385f),
                Air(R(1.72f, V(0.22f, -0.27f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.32f, 740f),
                Air(R(1.98f, V(0.22f, -0.25f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0.02f, 1080f),
                Shine(Air(R(2.12f, V(0.23f, -0.32f, 0.46f), V(-0.12f, 0.95f, 0.22f), V(-0.90f, -0.10f, 0.40f)), 0f, 1080f), V(0f, 0.28f, 0f)),
                Air(Rest(2.70f), 0f, 1080f),
            },
            // The free hand at the flame.
            [Fidget.Warm] = new[]
            {
                Rest(0f),
                Left(R(0.60f, V(0.17f, -0.315f, 0.47f), V(-0.10f, 0.98f, 0.14f), V(-0.70f, -0.10f, 0.70f)), V(-0.30f, -0.36f, 0.40f), V(0.20f, 0.90f, 0.35f), V(0.90f, -0.10f, 0.30f), HandShape.Loose, 0.7f),
                Left(R(1.10f, V(0.16f, -0.320f, 0.47f), V(-0.08f, 0.98f, 0.14f), V(-0.70f, -0.10f, 0.70f)), V(-0.095f, -0.165f, 0.45f), V(0.16f, 0.94f, 0.28f), V(0.97f, -0.12f, 0.10f), HandShape.Open),
                Left(R(1.70f, V(0.16f, -0.310f, 0.47f), V(-0.10f, 0.98f, 0.12f), V(-0.70f, -0.10f, 0.70f)), V(-0.075f, -0.145f, 0.46f), V(0.24f, 0.93f, 0.25f), V(0.95f, -0.22f, -0.05f), HandShape.Open),
                Left(R(2.20f, V(0.16f, -0.320f, 0.47f), V(-0.08f, 0.98f, 0.14f), V(-0.70f, -0.10f, 0.70f)), V(-0.090f, -0.150f, 0.45f), V(0.12f, 0.97f, 0.20f), V(-0.30f, 0.05f, -0.95f), HandShape.Open),
                Left(R(2.90f, V(0.16f, -0.315f, 0.47f), V(-0.10f, 0.98f, 0.12f), V(-0.70f, -0.10f, 0.70f)), V(-0.080f, -0.140f, 0.46f), V(0.10f, 0.97f, 0.20f), V(-0.45f, 0.05f, -0.89f), HandShape.Open),
                Left(R(3.35f, V(0.18f, -0.320f, 0.47f), V(-0.10f, 0.97f, 0.16f), V(-0.72f, -0.10f, 0.68f)), V(-0.26f, -0.36f, 0.38f), V(0.20f, 0.90f, 0.35f), V(0.80f, -0.10f, 0.55f), HandShape.Loose, 0.8f),
                Rest(3.95f),
            },
            // The lantern goes up and round, and swings a little.
            [Fidget.Lift] = new[]
            {
                Rest(0f),
                R(0.70f, V(0.10f, 0.095f, 0.58f), V(0.16f, 0.98f, 0f), V(-0.35f, 0f, 0.94f)),
                R(1.30f, V(-0.08f, 0.100f, 0.56f), V(-0.12f, 0.99f, 0f), V(-0.10f, 0f, 0.99f)),
                R(1.70f, V(-0.10f, 0.095f, 0.56f), V(0.07f, 0.99f, 0f), V(-0.10f, 0f, 0.99f)),
                R(2.50f, V(0.28f, 0.095f, 0.60f), V(0.17f, 0.98f, 0f), V(-0.55f, 0f, 0.84f)),
                R(2.90f, V(0.30f, 0.090f, 0.60f), V(-0.09f, 0.99f, 0f), V(-0.55f, 0f, 0.84f)),
                Rest(3.60f),
            },
            // Is it still good?
            [Fidget.Smell] = new[]
            {
                Rest(0f),
                R(0.60f, V(0.055f, -0.265f, 0.31f), V(-0.10f, 0.94f, -0.30f), V(-0.92f, -0.10f, 0.35f)),
                R(0.90f, V(0.045f, -0.240f, 0.27f), V(-0.10f, 0.90f, -0.42f), V(-0.92f, -0.10f, 0.35f)),
                R(1.10f, V(0.050f, -0.262f, 0.30f), V(-0.10f, 0.94f, -0.30f), V(-0.92f, -0.10f, 0.35f)),
                R(1.35f, V(0.045f, -0.238f, 0.27f), V(-0.06f, 0.90f, -0.42f), V(-0.92f, -0.10f, 0.35f)),
                R(1.90f, V(0.140f, -0.250f, 0.42f), V(0.12f, 0.98f, 0.05f), V(-0.60f, -0.05f, 0.80f)),
                R(2.35f, V(0.145f, -0.245f, 0.42f), V(-0.20f, 0.96f, 0.05f), V(-0.95f, -0.05f, -0.15f)),
                Rest(2.95f),
            },
            // Up in the air and caught again.
            [Fidget.Toss] = new[]
            {
                Rest(0f),
                R(0.30f, V(0.22f, -0.36f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)),
                Air(R(0.42f, V(0.21f, -0.255f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.05f, 15f),
                Air(R(0.66f, V(0.21f, -0.31f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.27f, 100f),
                Air(R(0.90f, V(0.21f, -0.29f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.02f, 180f),
                Air(R(1.02f, V(0.22f, -0.37f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0f, 180f),
                Air(R(1.35f, V(0.22f, -0.36f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0f, 180f),
                Air(R(1.47f, V(0.20f, -0.235f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.06f, 210f),
                Air(R(1.78f, V(0.20f, -0.31f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.40f, 380f),
                Air(R(2.09f, V(0.20f, -0.29f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0.02f, 540f),
                Air(R(2.22f, V(0.21f, -0.38f, 0.48f), V(-0.04f, 0.99f, 0.10f), V(-0.65f, 0f, 0.76f)), 0f, 540f),
                Air(Rest(2.75f), 0f, 540f),
            },
            // Nothing in your hands: a fist in the palm, twice.
            [Fidget.Palm] = new[]
            {
                Rest(0f),
                Left(R(0.50f, V(0.18f, -0.235f, 0.42f), V(-0.10f, 0.92f, 0.38f), V(-0.92f, -0.10f, 0.35f)), V(-0.15f, -0.300f, 0.40f), V(0.12f, 0.86f, 0.48f), V(0.95f, 0f, 0.25f), HandShape.Open, 0.9f),
                Left(R(0.66f, V(0.045f, -0.225f, 0.42f), V(-0.10f, 0.92f, 0.38f), V(-0.97f, -0.10f, 0.20f)), V(-0.055f, -0.290f, 0.40f), V(0.12f, 0.86f, 0.48f), V(0.97f, 0f, 0.20f), HandShape.Loose),
                Left(R(0.95f, V(0.15f, -0.230f, 0.42f), V(-0.10f, 0.92f, 0.38f), V(-0.92f, -0.10f, 0.35f)), V(-0.10f, -0.295f, 0.40f), V(0.12f, 0.86f, 0.48f), V(0.95f, 0f, 0.25f), HandShape.Open),
                Left(R(1.10f, V(0.040f, -0.225f, 0.42f), V(-0.10f, 0.92f, 0.38f), V(-0.97f, -0.10f, 0.20f)), V(-0.060f, -0.290f, 0.40f), V(0.12f, 0.86f, 0.48f), V(0.97f, 0f, 0.20f), HandShape.Loose),
                Left(R(1.45f, V(0.030f, -0.215f, 0.42f), V(-0.22f, 0.90f, 0.38f), V(-0.95f, -0.18f, 0.20f)), V(-0.070f, -0.280f, 0.40f), V(0.05f, 0.88f, 0.46f), V(0.97f, 0f, 0.20f), HandShape.Loose),
                Left(R(1.80f, V(0.045f, -0.225f, 0.42f), V(0.05f, 0.92f, 0.38f), V(-0.97f, 0.05f, 0.20f)), V(-0.055f, -0.290f, 0.40f), V(0.20f, 0.86f, 0.46f), V(0.97f, 0f, 0.20f), HandShape.Loose),
                Left(R(2.15f, V(0.20f, -0.270f, 0.43f), V(-0.25f, 0.88f, 0.30f), V(-0.70f, -0.10f, 0.60f)), V(-0.24f, -0.42f, 0.36f), V(0.15f, 0.86f, 0.48f), V(0.80f, -0.10f, 0.55f), HandShape.Open, 0.7f),
                Rest(2.65f),
            },
            // You look at your hand, turn it over, close it and open it again.
            [Fidget.Stretch] = new[]
            {
                Rest(0f),
                Shape(R(0.45f, V(0.13f, -0.270f, 0.42f), V(-0.12f, 0.96f, 0.22f), V(0.20f, 0.10f, 0.95f)), HandShape.Loose),
                Shape(R(0.95f, V(0.10f, -0.245f, 0.39f), V(-0.10f, 0.98f, 0.10f), V(0.25f, 0.05f, 0.96f)), HandShape.Open),
                Shape(R(1.50f, V(0.10f, -0.245f, 0.39f), V(-0.10f, 0.98f, 0.10f), V(-0.90f, 0.05f, 0.10f)), HandShape.Open),
                Shape(R(1.90f, V(0.10f, -0.240f, 0.38f), V(-0.08f, 0.98f, 0.10f), V(-0.35f, 0.05f, -0.93f)), HandShape.Loose),
                Shape(R(2.25f, V(0.10f, -0.240f, 0.38f), V(-0.12f, 0.98f, 0.10f), V(-0.30f, 0.05f, -0.95f)), HandShape.Open),
                Shape(R(2.75f, V(0.11f, -0.245f, 0.39f), V(-0.10f, 0.98f, 0.12f), V(-0.35f, 0.05f, -0.93f)), HandShape.Loose),
                Rest(3.40f),
            },
            // The head of the tool comes round to you and the other hand wipes it clean.
            [Fidget.Brush] = new[]
            {
                Rest(0f),
                R(0.65f, V(0.29f, -0.310f, 0.46f), V(-0.78f, 0.58f, 0.20f), V(-0.45f, -0.40f, -0.75f)),
                OnIt(R(1.10f, V(0.29f, -0.300f, 0.46f), V(-0.82f, 0.54f, 0.16f), V(-0.40f, -0.45f, -0.78f)), V(0f, 0.44f, 0.02f), V(0.45f, 0.85f, 0.25f), V(0.10f, -0.10f, 0.98f), HandShape.Open),
                OnIt(R(1.50f, V(0.29f, -0.295f, 0.46f), V(-0.82f, 0.54f, 0.16f), V(-0.40f, -0.45f, -0.78f)), V(0f, 0.62f, 0.06f), V(0.20f, 0.94f, 0.25f), V(0.10f, -0.10f, 0.98f), HandShape.Open),
                OnIt(R(1.85f, V(0.29f, -0.300f, 0.46f), V(-0.82f, 0.54f, 0.16f), V(-0.40f, -0.45f, -0.78f)), V(0f, 0.48f, 0.02f), V(0.40f, 0.87f, 0.25f), V(0.10f, -0.10f, 0.98f), HandShape.Open),
                Shine(OnIt(R(2.25f, V(0.29f, -0.295f, 0.46f), V(-0.80f, 0.56f, 0.18f), V(-0.45f, -0.35f, -0.80f)), V(0f, 0.66f, 0.08f), V(0.10f, 0.95f, 0.25f), V(0.10f, -0.10f, 0.98f), HandShape.Open), V(0f, 0.56f, 0.14f)),
                R(2.80f, V(0.28f, -0.290f, 0.45f), V(-0.55f, 0.80f, 0.22f), V(-0.85f, -0.40f, -0.10f)),
                Rest(3.45f),
            },
            // Over the shoulder for a moment.
            [Fidget.Shoulder] = new[]
            {
                Rest(0f),
                Left(R(0.60f, V(0.24f, -0.200f, 0.42f), V(0.20f, 0.92f, -0.20f), V(-0.60f, 0.15f, 0.75f)), Out, OutUp, OutFace, HandShape.Loose, 0.6f),
                Left(R(1.00f, V(0.20f, -0.235f, 0.40f), V(0.54f, 0.40f, -0.74f), V(-0.45f, 0.70f, 0.50f)), Out, OutUp, OutFace, HandShape.Loose),
                Left(R(1.18f, V(0.20f, -0.215f, 0.40f), V(0.53f, 0.46f, -0.71f), V(-0.45f, 0.68f, 0.52f)), Out, OutUp, OutFace, HandShape.Loose),
                Left(R(1.40f, V(0.20f, -0.235f, 0.40f), V(0.54f, 0.40f, -0.74f), V(-0.45f, 0.70f, 0.50f)), Out, OutUp, OutFace, HandShape.Loose),
                Left(R(3.10f, V(0.20f, -0.230f, 0.40f), V(0.34f, 0.63f, -0.69f), V(-0.45f, 0.70f, 0.50f)), Out, OutUp, OutFace, HandShape.Loose),
                Left(R(3.55f, V(0.25f, -0.200f, 0.43f), V(0.12f, 0.95f, -0.10f), V(-0.65f, 0.10f, 0.72f)), Out, OutUp, OutFace, HandShape.Loose, 0.6f),
                Rest(4.10f),
            },
        };

        public static float Length(Fidget f) => f == Fidget.None ? 0f : f == Fidget.Wipe ? 3.6f : scenes[f][scenes[f].Length - 1].T;

        static bool IsFood(ushort id) => Meals.IsFood(id);

        /// <summary>What these hands do with this thing, the n-th time. Two take turns where there are two.</summary>
        public static Fidget For(ushort id, int n)
        {
            if (id == 0) return n % 2 == 0 ? Fidget.Stretch : Fidget.Palm;
            if (HeldModels.IsBlade(id)) return n % 3 == 2 ? Fidget.Twirl : Fidget.Edge;
            if (HeldModels.IsKnife(id)) return Fidget.Flip;
            if (ToolView.IsSwingTool(id)) return n % 2 == 0 ? Fidget.Brush : Fidget.Shoulder;
            if (id == (ushort)ItemId.Chainsaw || DrillModes.IsDrill(id)) return Fidget.Wipe;
            if (id == (ushort)BlockType.Torch) return Fidget.Warm;
            if (id == (ushort)BlockType.Lantern) return Fidget.Lift;
            if (IsFood(id)) return Fidget.Smell;
            if (id < 256 && HeldModels.IsBlockShape(id)) return Fidget.Toss;
            return Fidget.Look;
        }

        // ---- between the keys ----

        /// <summary>The hands 't' seconds into a scene. 'rest' is how the thing is held normally, 'scale' how large it is drawn.</summary>
        public static Frame At(Fidget what, float t, in ToolView.Pose rest)
        {
            var keys = scenes[what];
            int i = 0;
            while (i < keys.Length - 2 && t >= keys[i + 1].T) i++;
            Key a = keys[Mathf.Max(0, i - 1)], b = keys[i], c = keys[i + 1], d = keys[Mathf.Min(keys.Length - 1, i + 2)];
            float u = Mathf.Clamp01((t - b.T) / (c.T - b.T)), soft = u * u * (3f - 2f * u);
            Vector3 rp = rest.Hand, ru = rest.Rot * Vector3.up, rf = rest.Rot * Vector3.forward;
            Vector3 P(Key k) => k.Rest ? rp : k.P;
            Vector3 U(Key k) => k.Rest ? ru : k.U.normalized;
            Vector3 F(Key k) => k.Rest ? rf : k.F.normalized;
            Vector3 Curve(Vector3 pa, Vector3 pb, Vector3 pc, Vector3 pd)
            {
                float h = c.T - b.T;
                Vector3 m1 = a == b ? Vector3.zero : (pc - pa) * (h / (c.T - a.T)), m2 = d == c ? Vector3.zero : (pd - pb) * (h / (d.T - b.T));
                float u2 = u * u, u3 = u2 * u;
                return (2f * u3 - 3f * u2 + 1f) * pb + (u3 - 2f * u2 + u) * m1 + (3f * u2 - 2f * u3) * pc + (u3 - u2) * m2;
            }
            var pose = new ToolView.Pose(Curve(P(a), P(b), P(c), P(d)), Curve(U(a), U(b), U(c), U(d)), Curve(F(a), F(b), F(c), F(d)));
            var f = new Frame
            {
                At = pose.Hand, Turn = pose.Rot, Up = Mathf.Max(0f, Curve(V(a.Up, 0, 0), V(b.Up, 0, 0), V(c.Up, 0, 0), V(d.Up, 0, 0)).x), Spin = Mathf.Lerp(b.Spin, c.Spin, what == Fidget.Twirl ? soft : u),
                Right = u < 0.5f ? b.RS : c.RS,
            };
            // The left hand: only keys where it takes part say where it is.
            if (b.L > 0f || c.L > 0f)
            {
                Vector3 Where(Key k) => k.On ? f.At + f.Turn * (k.LP * ToolView.Scale) - k.LU.normalized * 0.115f + Vector3.back * 0.035f : k.LP;
                Vector3 lb = b.L > 0f || b.LP != Vector3.zero ? Where(b) : c.L > 0f ? Vector3.Lerp(Where(c), Out, 0.8f) : Out, lc = c.L > 0f || c.LP != Vector3.zero ? Where(c) : Vector3.Lerp(lb, Out, 0.8f);
                Vector3 bu = b.LU == Vector3.zero ? c.LU : b.LU, bf = b.LF == Vector3.zero ? c.LF : b.LF, cu = c.LU == Vector3.zero ? b.LU : c.LU, cf = c.LF == Vector3.zero ? b.LF : c.LF;
                f.Left = new HandReach
                {
                    At = Vector3.Lerp(lb, lc, b.On && c.On ? u : soft),
                    Turn = Quaternion.Slerp(new ToolView.Pose(Vector3.zero, bu, bf).Rot, new ToolView.Pose(Vector3.zero, cu, cf).Rot, soft),
                    Shape = (u < 0.5f ? b.L > 0f : c.L <= 0f) ? b.LS : c.LS, Weight = Mathf.Lerp(b.L, c.L, soft),
                };
            }
            // A glint flares up as its key comes and is gone a quarter second later.
            foreach (var k in keys)
            {
                float s = k.Shine * Mathf.Clamp01(1f - Mathf.Abs(t - k.T) / 0.26f);
                if (s > f.Shine) { f.Shine = s; f.ShineAt = k.ShineAt; }
            }
            return f;
        }
    }
}
