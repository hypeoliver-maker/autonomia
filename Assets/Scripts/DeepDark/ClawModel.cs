using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The power claw in your own hand: a dark gauntlet over the whole forearm with a lamp for its mode, and three tungsten blades
    /// at the knuckles. It does not spin like a drill, it tears: left, right, left, for as long as you hold the button.
    /// </summary>
    public sealed partial class DrillView
    {
        static readonly Vector3 ClawPos = new Vector3(0.25f, -0.235f, 0.42f), Knuckles = new Vector3(-0.005f, 0.015f, 0.115f);
        internal static readonly Color ClawPlate = new Color(0.23f, 0.29f, 0.38f), ClawDark = new Color(0.10f, 0.12f, 0.16f), ClawEdge = new Color(0.50f, 0.58f, 0.70f),
            ClawSteel = new Color(0.42f, 0.52f, 0.47f), ClawBright = new Color(0.76f, 0.86f, 0.80f), ClawGlow = new Color(0.45f, 0.95f, 1f), ClawAmber = new Color(0.92f, 0.62f, 0.22f);

        Vector3 clawAt;
        Quaternion clawTurn = Quaternion.identity;
        float tear, reach, lastSwing;

        void BuildClaw(DrillMode mode)
        {
            spinner.localPosition = Knuckles;
            var m = new ModelBuilder();
            gripR = Wrist; turnR = Quaternion.identity; gripL = Vector3.zero; turnL = Quaternion.identity;
            // the hand's shell: a broad plate with ribs, side cheeks, fingers closed round a bar underneath
            m.Box(new Vector3(0f, 0.020f, -0.01f), new Vector3(0.170f, 0.075f, 0.20f), ClawPlate);
            m.Box(new Vector3(0f, 0.062f, -0.02f), new Vector3(0.125f, 0.016f, 0.15f), ClawEdge);
            for (int i = 0; i < 3; i++) m.Box(new Vector3(0f, 0.072f, -0.075f + i * 0.05f), new Vector3(0.105f, 0.010f, 0.020f), ClawDark);
            m.Box(new Vector3(0.088f, 0.012f, -0.01f), new Vector3(0.016f, 0.050f, 0.16f), ClawDark);
            m.Box(new Vector3(-0.088f, 0.012f, -0.01f), new Vector3(0.016f, 0.050f, 0.16f), ClawDark);
            m.Box(new Vector3(-0.097f, 0.014f, -0.01f), new Vector3(0.006f, 0.014f, 0.12f), ClawGlow);
            m.Box(new Vector3(0.097f, 0.014f, -0.01f), new Vector3(0.006f, 0.014f, 0.12f), ClawGlow);
            for (int i = 0; i < 4; i++) m.Box(new Vector3(-0.057f + i * 0.038f, -0.045f, 0.055f), new Vector3(0.033f, 0.060f, 0.060f), HandColours.Hand);
            m.Box(new Vector3(0f, -0.040f, 0.02f), new Vector3(0.150f, 0.026f, 0.030f), ClawDark);
            m.Box(new Vector3(-0.092f, -0.030f, 0.045f), new Vector3(0.032f, 0.036f, 0.080f), HandColours.Hand);   // the thumb
            // the lamp that tells the mode, and the knuckle rail the blades sit in
            m.Box(new Vector3(0f, 0.082f, 0.052f), new Vector3(0.060f, 0.012f, 0.024f), ModeLight(mode));
            m.Box(new Vector3(0f, 0.018f, 0.100f), new Vector3(0.176f, 0.062f, 0.030f), ClawDark);
            for (int i = -1; i <= 1; i++) m.Box(new Vector3(i * 0.056f, 0.056f, 0.095f), new Vector3(0.030f, 0.020f, 0.040f), ClawAmber);
            var old = bodyFilter.sharedMesh;
            bodyFilter.sharedMesh = m.ToMesh("ClawBody");
            if (old != null) Destroy(old);

            var b = new ModelBuilder();
            Blades(b, Vector3.zero, Quaternion.identity, 1f);
            var oldBit = bitFilter.sharedMesh;
            bitFilter.sharedMesh = b.ToMesh("ClawBlades");
            if (oldBit != null) Destroy(oldBit);

            // the shell over the forearm: a plate with a ridge and a dark ring behind it, the wrist at the origin, the hand towards +z
            var c = new ModelBuilder();
            c.Box(new Vector3(0f, 0f, -0.125f), new Vector3(0.150f, 0.134f, 0.20f), ClawPlate);
            c.Box(new Vector3(0f, 0.076f, -0.130f), new Vector3(0.090f, 0.024f, 0.18f), ClawEdge);
            c.Box(new Vector3(0f, 0f, -0.255f), new Vector3(0.165f, 0.149f, 0.06f), ClawDark);
            c.Box(new Vector3(0f, 0f, -0.005f), new Vector3(0.116f, 0.100f, 0.085f), ClawDark);   // the joint at the wrist
            var oldCuff = teethFilter.sharedMesh;
            teethFilter.sharedMesh = c.ToMesh("ClawCuff");
            if (oldCuff != null) Destroy(oldCuff);
        }

        static readonly Vector3 Wrist = new Vector3(0f, -0.005f, -0.085f);

        /// <summary>The forearm shell sits on the arm (Models/Arms.cs), however it bends.</summary>
        void CuffOn(ArmRig arm, Vector3 pos, Quaternion rot)
        {
            Vector3 along = pos + rot * Wrist - arm.ElbowAt;
            if (along.sqrMagnitude < 1e-6f) return;
            teeth.localPosition = Wrist;
            teeth.localRotation = Quaternion.Inverse(rot) * Quaternion.LookRotation(along, rot * Vector3.up);
        }

        /// <summary>Three blades that run out along +z and bend down at the tip, the outer two spread a little.</summary>
        internal static void Blades(ModelBuilder b, Vector3 foot, Quaternion turn, float size)
        {
            for (int i = -1; i <= 1; i++)
            {
                var spread = turn * Quaternion.Euler(0f, i * 7f, 0f);
                Vector3 at = foot + turn * new Vector3(i * 0.056f * size, 0f, 0f);
                float bend = -7f, wide = 0.052f;
                for (int k = 0; k < 5; k++)
                {
                    var way = spread * Quaternion.Euler(bend, 0f, 0f);
                    float len = (i == 0 ? 0.082f : 0.072f) * size;
                    var mid = at + way * new Vector3(0f, 0f, len * 0.5f);
                    b.Box(mid, new Vector3(0.017f, wide, len * 1.12f / size) * size, way, k % 2 == 0 ? ClawSteel : Color.Lerp(ClawSteel, ClawDark, 0.18f));
                    b.Box(mid - way * new Vector3(0f, wide * 0.5f * size, 0f), new Vector3(0.007f, 0.011f, len * 1.12f / size) * size, way, ClawBright);   // the edge
                    at += way * new Vector3(0f, 0f, len);
                    bend += 8.5f; wide *= 0.78f;
                }
            }
        }

        /// <summary>The tearing: a swing across the picture and back. A blow at somebody is one such swing.</summary>
        void Swipe(float dt, bool trigger, bool biting)
        {
            float swing = blocks.SwingTimer;
            if (swing > lastSwing + 0.05f && !trigger) tear = Mathf.Repeat(tear, 2f) < 1f ? 0f : 1f;
            lastSwing = swing;
            bool working = trigger || swing > 0.02f;
            reach = Mathf.MoveTowards(reach, working ? 1f : 0f, dt * (working ? 7f : 3.5f));
            if (working) tear += dt * (biting ? 3.4f : 2.8f);
            float way = Mathf.Cos(tear * Mathf.PI), drive = Mathf.Abs(Mathf.Sin(tear * Mathf.PI));
            clawAt = new Vector3(way * 0.10f - 0.10f, 0.05f + way * 0.035f, drive * 0.13f) * reach;
            clawTurn = Quaternion.Slerp(Quaternion.Euler(-8f, -12f, 6f), Quaternion.Euler(-14f + drive * 26f, -14f + way * 30f, -way * 34f), reach);
            spinner.localRotation = Quaternion.Euler(-6f * reach, 0f, 0f);
        }
    }
}
