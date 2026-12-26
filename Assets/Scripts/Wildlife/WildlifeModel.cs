using UnityEngine;

namespace Autonomia
{
    // One shared set of meshes per species. All dimensions below are in 1/32 block units, facing +Z.
    public sealed class WildlifeModel
    {
        const float Unit = 1f / 32f;
        static readonly Material[] coats = new Material[4];
        static readonly Mesh[,] shapes = new Mesh[4, 6];
        internal readonly Transform Root;
        readonly Transform body, head, jaw, tail;
        readonly Transform[] legs = new Transform[4];
        readonly Vector3[] hips = new Vector3[4];
        readonly Vector3 neck, tailAt;
        readonly bool bear;
        readonly int species;      // 0 bear, 1 wolf, 2 dire wolf: a wolf in darker, colder grey, and larger; 3 polar bear: larger, white, a longer head and small ears
        const float DireSize = 1.24f;
        readonly float size = 1f;
        /// <summary>The height of the ground under a point (null: flat, at the animal's own height).</summary>
        internal System.Func<Vector3, float> Ground;
        // Each paw is planted at a spot in the world and stays there until it takes its next step.
        readonly Vector3[] plant = new Vector3[4], from = new Vector3[4], sole = new Vector3[4];
        readonly float[] step = { -1f, -1f, -1f, -1f };   // how far through its step, or -1 on the ground
        bool stood;
        float still, height, slope;
        float phase, weight, gallop, warn, rest, hunt, flinch, clock, lookYaw, lookPitch, wantYaw, wantPitch, nextLook;

        public void Flinch() => flinch = 1f;
        public bool Flinching => flinch > 0f;

        // The gaits: when in a stride each paw takes its step. The phase only advances by the distance really
        // travelled, and 'duty' is the part of a stride a paw stands.
        static readonly float[] WalkBeat = { 0f, .5f, .75f, .25f }, RunBeat = { 0f, .14f, .5f, .64f };

        public void Pose(float distance, bool running, float attack, bool warning, bool resting, bool hunting, float dt)
        {
            clock += dt;
            distance /= size;
            weight = Mathf.MoveTowards(weight, distance > .0005f ? 1f : 0f, dt * 7f);
            gallop = Mathf.MoveTowards(gallop, running ? 1f : 0f, dt * 5f);
            warn = Mathf.MoveTowards(warn, warning ? 1f : 0f, dt * (warning ? 2.2f : 3.5f));
            rest = Mathf.MoveTowards(rest, resting ? 1f : 0f, dt * (resting ? 1.1f : 2.6f));
            hunt = Mathf.MoveTowards(hunt, hunting ? 1f : 0f, dt * 4f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 2.8f);
            float standing = Mathf.SmoothStep(0f, 1f, warn), lying = Mathf.SmoothStep(0f, 1f, rest), jolt = flinch * flinch;

            float stride = bear ? Mathf.Lerp(1.25f, 2.7f, gallop) : Mathf.Lerp(.98f, 2.2f, gallop);
            float duty = Mathf.Lerp(.64f, .36f, gallop);
            float before = phase, on = distance / stride;
            phase = Mathf.Repeat(phase + on, 1f);
            still = distance > .0005f ? 0f : still + dt;
            Paws(before, on, stride, duty, dt);

            // Looks about when nothing is going on.
            if (clock > nextLook)
            {
                nextLook = clock + Random.Range(1.4f, 4.5f);
                wantYaw = Random.value < .35f ? 0f : Random.Range(-38f, 38f);
                wantPitch = Random.Range(-6f, 14f);
            }
            float calm = (1f - weight * .7f) * (1f - hunt) * (1f - warn);
            lookYaw = Mathf.Lerp(lookYaw, wantYaw * calm, 1f - Mathf.Exp(-dt * 4f));
            lookPitch = Mathf.Lerp(lookPitch, wantPitch * calm, 1f - Mathf.Exp(-dt * 4f));

            float windup = CombatSettings.Raised(attack), hit = CombatSettings.Blow(attack);   // drawn back and held, then the blow
            float beat = phase * 2f * Mathf.PI, breath = Mathf.Sin(clock * (rest > .5f ? 1.3f : 2f));
            float bob = Mathf.Sin(beat * 2f) * weight * (1f - gallop) * .014f + Mathf.Sin(beat) * weight * gallop * .045f + breath * .007f * (1f - weight);

            // The body turns about the hind hips: a bear that warns stands up, a gallop rocks, a blow throws it back.
            float sway = Mathf.Sin(clock * 1.9f) * 3f * standing;
            float pitch = -standing * (bear ? 56f : 0f) + sway + Mathf.Sin(beat + .9f) * weight * gallop * 4.5f - windup * (bear ? 20f : -9f) + hit * (bear ? 9f : -6f) - jolt * 9f;
            var lean = Quaternion.Euler(pitch + slope, 0f, jolt * 7f);
            Vector3 pivot = new Vector3(0f, hips[2].y, hips[2].z);
            float down = lying * (bear ? 14f : 12.5f) * Unit;
            Vector3 shift = new Vector3(0f, bob - down + height, hit * (bear ? .26f : .42f) - windup * (bear ? .06f : .24f));
            body.localRotation = lean;
            body.localPosition = pivot - lean * pivot + shift;

            head.localPosition = neck;
            head.localRotation = Quaternion.Euler(-pitch * .8f + hit * 16f - windup * (bear ? 14f : 24f) + lookPitch - jolt * 24f + hunt * (1f - gallop) * 9f + lying * 7f - bob * 70f, lookYaw, 0f);
            float growl = standing * (13f + 9f * Mathf.Sin(clock * 7f));
            jaw.localRotation = Quaternion.Euler(windup * (bear ? 34f : 46f) + growl + hunt * (1f - hit) * 7f + jolt * 16f, 0f, 0f);
            if (tail != null)
            {
                tail.localPosition = tailAt;
                tail.localRotation = Quaternion.Euler(-gallop * 38f - hunt * 16f - lying * 42f + Mathf.Sin(beat) * gallop * 9f, Mathf.Sin(clock * 1.7f) * 9f * (1f - gallop) + Mathf.Sin(beat) * weight * 7f, 0f);
            }

            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float length = hips[i].y;
                // From the hip to where the paw is.
                Vector3 leg = new Vector3(sole[i].x - hips[i].x, 0f, sole[i].z - hips[i].z);
                leg = Vector3.ClampMagnitude(leg, length * .85f);
                leg.y = -Mathf.Sqrt(length * length - leg.x * leg.x - leg.z * leg.z);
                float angle = -Mathf.Atan2(leg.z, -leg.y) * Mathf.Rad2Deg;
                // Allow for the leading edge of each blocky paw as it rolls onto the ground.
                float toe = (bear ? (angle > 0 ? 10.5f : 6.5f) : (front == (angle > 0) ? 4.5f : 2.5f)) * Unit;
                Vector3 hip = new Vector3(hips[i].x, sole[i].y - leg.y + toe * Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad)), hips[i].z);
                // A paw up on a step bends the leg, one down a step stretches it a little: the shoulder stays in the body.
                float high = hips[i].y + height;
                hip.y = Mathf.Clamp(hip.y, high - .22f, high + .14f);
                hip.y = Mathf.Clamp(hip.y, sole[i].y + length * .3f, sole[i].y + length * 1.3f);   // the paw always wins
                leg.y = sole[i].y - hip.y;
                float fold = leg.magnitude / length;
                var turn = Quaternion.FromToRotation(Vector3.down, leg);
                float hang = 0f;
                if (front && standing > 0f)
                {
                    // Up on its hind legs the forelegs hang from the shoulders and paw the air.
                    hip = Vector3.Lerp(hip, pivot + lean * (hips[i] - pivot) + shift, standing);
                    hang = -38f - Mathf.Sin(clock * 3.1f + i * 2.4f) * 13f;
                }
                if (front) turn = Quaternion.Slerp(turn, Quaternion.Euler(hang, 0f, 0f), standing);
                if (bear && i == 1 && (windup > 0f || hit > 0f))
                {
                    // One paw high and out to the side, held there, and then across you.
                    hip = Vector3.Lerp(hip, pivot + lean * (hips[i] - pivot) + shift, windup);
                    turn = Quaternion.Euler(-138f * windup - 62f * hit, 0f, 26f * windup - 38f * hit) * turn;
                }
                if (!bear && front) turn = Quaternion.Euler(-16f * hit, 0f, 0f) * turn;
                if (lying > 0f)
                {
                    // Lying down: the body sinks over its folded legs, the paws stay flat and come out a little in front.
                    fold = Mathf.Lerp(fold, (length - down) / length, lying);
                    hip = Vector3.Lerp(hip, new Vector3(hips[i].x * (front ? .95f : 1.1f), hip.y, hips[i].z + (front ? 7f : 5f) * Unit), lying);
                    hip.y = Mathf.Lerp(hip.y, length - down, lying);
                    turn = Quaternion.Slerp(turn, Quaternion.identity, lying);
                }
                legs[i].localPosition = hip;
                legs[i].localRotation = turn;
                legs[i].localScale = new Vector3(1f, fold, 1f);
            }
        }

        float Floor(Vector3 local)
        {
            local.y = 0f;
            return Ground == null ? 0f : Mathf.Clamp((Ground(Root.TransformPoint(local)) - Root.position.y) / size, -1.05f, 1.05f);
        }

        // Which paws are on the ground, which are stepping, and where they all are ('sole', in the animal's own space).
        void Paws(float before, float on, float stride, float duty, float dt)
        {
            float half = stride * duty * .5f;
            bool idle = still > .12f, busy = false;
            if (!stood)
                for (int i = 0; i < 4; i++) { var p = new Vector3(hips[i].x, 0f, hips[i].z); p.y = Floor(p); plant[i] = Root.TransformPoint(p); }
            stood = true;
            for (int i = 0; i < 4; i++) busy |= step[i] >= 0f;
            for (int i = 0; i < 4; i++)
            {
                float beat = Mathf.Lerp(WalkBeat[i], RunBeat[i], gallop), u = Mathf.Repeat(phase + beat, 1f), was = Mathf.Repeat(before + beat, 1f);
                Vector3 rest = new Vector3(hips[i].x, 0f, hips[i].z);
                if (step[i] < 0f)
                {
                    Vector3 p = Root.InverseTransformPoint(plant[i]);
                    float off = new Vector2(p.x - rest.x, p.z - rest.z).magnitude;
                    if (off > half + .7f) { p = rest; p.y = Floor(p); plant[i] = Root.TransformPoint(p); off = 0f; }   // it was moved
                    sole[i] = p;
                    // Its turn in the gait, or left too far behind. Standing still they come back under the body one by one.
                    bool turn = !idle && u >= duty && (was < duty || was > u);
                    if (turn || off > half + .1f || idle && !busy && off > .06f) { step[i] = 0f; from[i] = p; busy = true; }
                    else continue;
                }
                step[i] += Mathf.Max(on / (1f - duty), idle ? dt / .26f : 0f);
                float land = Mathf.Repeat(u + Mathf.Max(0f, 1f - step[i]) * (1f - duty), 1f), ahead = 0f;
                if (!idle) ahead = land >= duty ? half : Mathf.Clamp(stride * (duty - land) - half, -half * .5f, half);
                Vector3 to = rest + Vector3.forward * ahead;
                float k = Mathf.Clamp01(step[i]);
                to.y = Floor(to);
                Vector3 at = Vector3.Lerp(from[i], to, k * k * (3f - 2f * k));
                // Up before it goes over a step, and down only after.
                at.y = Mathf.Lerp(from[i].y, to.y, to.y > from[i].y ? k * 2.5f : k * 2.5f - 1.5f);
                at.y = Mathf.Max(at.y, Floor(at));
                if (k >= 1f) { step[i] = -1f; at.y = Floor(at); plant[i] = Root.TransformPoint(at); }
                else at.y += Mathf.Sin(Mathf.PI * k) * (idle ? .06f : Mathf.Lerp(bear ? .1f : .08f, .2f, gallop));
                sole[i] = at;
            }
            // Halfway up a step the body leans with the ground under its paws.
            float front = (GroundOf(0) + GroundOf(1)) * .5f, hind = (GroundOf(2) + GroundOf(3)) * .5f, ease = 1f - Mathf.Exp(-dt * 14f);
            // It heaves itself up as soon as a paw is on the higher block.
            float top = Mathf.Max(Mathf.Max(sole[0].y, sole[1].y), Mathf.Max(sole[2].y, sole[3].y));
            height = Mathf.Lerp(height, Mathf.Clamp(Mathf.Max((front + hind) * .5f, top - .5f), -.6f, .5f), ease);
            slope = Mathf.Lerp(slope, Mathf.Clamp((hind - front) * 18f, -16f, 16f), ease);
        }

        float GroundOf(int i) => step[i] < 0f ? sole[i].y : from[i].y;

        public bool Planted(int leg) => step[leg] < 0f;

        /// <summary>Where the sole of a paw is now (for tests).</summary>
        public Vector3 Sole(int leg) => legs[leg].TransformPoint(new Vector3(0f, -hips[leg].y, 0f));

        /// <summary>A dead one on its side: legs and head go limp.</summary>
        public void Limp(float k)
        {
            head.localRotation = Quaternion.Euler(18f * k, 0f, 12f * k);
            jaw.localRotation = Quaternion.Euler(16f * k, 0f, 0f);
            if (tail != null) tail.localRotation = Quaternion.Euler(14f * k, 0f, 0f);
            for (int i = 0; i < 4; i++) legs[i].localRotation = Quaternion.Euler((i < 2 ? -24f : 20f) * k * (i % 2 == 0 ? 1f : .45f), 0f, 0f);
        }

        public WildlifeModel(Transform root, bool bear, bool dire = false, bool polar = false)
        {
            this.bear = bear;
            species = polar ? 3 : bear ? 0 : dire ? 2 : 1;
            if (dire || polar) root.localScale = Vector3.one * (size = polar ? WildlifeSettings.PolarSize : DireSize);
            Root = root;
            if (coats[species] == null) coats[species] = Coat(bear, polar);
            nextLook = Random.Range(0f, 3f);
            clock = Random.Range(0f, 2f);
            body = Part(root, "Body", Vector3.zero, 0);
            head = Part(body, "Head", neck = (bear ? new Vector3(0,39,23) : new Vector3(0,29,14)) * Unit, 1);
            jaw = Part(head, "Jaw", (bear ? new Vector3(0,-7,14) : new Vector3(0,-2,8)) * Unit, 4);
            if (!bear) tail = Part(body, "Tail", tailAt = new Vector3(0,24,-16) * Unit, 5);
            for (int i = 0; i < legs.Length; i++)
            {
                bool front = i < 2;
                int side = i % 2 == 0 ? -1 : 1;
                hips[i] = (bear ? new Vector3(12 * side, 28, front ? 16 : -16)
                                : new Vector3(5 * side, 21, front ? 10 : -11)) * Unit;
                legs[i] = Part(root, front ? "Foreleg" : "Hindleg", hips[i], front ? 2 : 3);
            }
        }

        Transform Part(Transform parent, string name, Vector3 pivot, int part)
        {
            if (shapes[species, part] == null)
            {
                var boxes = new BoxMesh();
                if (species == 3) Polar(boxes, part); else if (bear) Bear(boxes, part); else Wolf(boxes, part, species == 2);
                shapes[species, part] = FurMesh(boxes, (bear ? "Bear " : "Wolf ") + name);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = shapes[species, part];
            go.AddComponent<MeshRenderer>().sharedMaterial = coats[species];
            return go.transform;
        }

        // Project the same pixel scale onto each face, including the sides of the legs (Animals/AnimalModel uses this too).
        internal static Mesh FurMesh(BoxMesh boxes, string name)
        {
            var mesh = boxes.ToMesh(name);
            var v = mesh.vertices;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int axis = i / 8 % 3; // BoxMesh pairs: Y, X, Z
                uv[i] = new Vector2(axis == 1 ? v[i].z : v[i].x, axis == 0 ? v[i].z : v[i].y);
            }
            mesh.uv = uv;
            return mesh;
        }

        // Fur in strands: short tufts that hang down, light at the root and dark at the tip, as fine as the blocks' own
        // pixels (32 to a block). The bear is shaggier, with golden tips; the wolf has dark guard hairs.
        static Material Coat(bool bear, bool polar = false)
        {
            const int N = 32;
            var rng = new System.Random(bear ? 77 : 462);
            var tex = new Texture2D(N, N, TextureFormat.RGB24, true) { filterMode = FilterMode.Point, name = bear ? "Bear fur" : "Wolf fur" };
            var tone = new float[N, N];
            for (int x = 0; x < N; x++)
            {
                int y = rng.Next(N), left = N;
                while (left > 0)
                {
                    int length = Mathf.Min(left, rng.Next(bear ? 4 : 3, bear ? 9 : 7));
                    float lock_ = (float)rng.NextDouble() * (bear ? .16f : .13f);
                    for (int i = 0; i < length; i++, y = (y + N - 1) % N)
                        tone[x, y] = .98f - lock_ - .17f * i / length - (i == length - 1 ? .09f : 0f);
                    left -= length;
                }
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = tone[x, y] * .8f + tone[(x + 1) % N, y] * .2f, gold = bear && !polar ? Mathf.Clamp01((v - .74f) * 1.4f) * .1f : 0f;
                    if (polar) { v = Mathf.Lerp(v, 1f, .45f); tex.SetPixel(x, y, new Color(v, v * .995f, v * .97f)); continue; }   // paler strands, creamy at the tips
                    tex.SetPixel(x, y, new Color(Mathf.Min(1f, v + gold), Mathf.Min(1f, v + gold * .45f), v * (bear ? .97f : 1f)));
                }
            tex.Apply(true, true);
            return BoxMesh.Painted(tex);
        }

        internal static Material Fur()
        {
            var rng = new System.Random(462);
            var tex = new Texture2D(16, 16, TextureFormat.RGB24, true) { filterMode = FilterMode.Point, name = "Wildlife fur" };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    byte value = (byte)rng.Next(216, 256);
                    tex.SetPixel(x, y, new Color32(value, value, value, 255));
                }
            tex.Apply(true, true);
            return BoxMesh.Painted(tex);
        }

        internal static void Box(BoxMesh m, int color, float x, float y, float z, float w, float h, float d)
        {
            Vector3 center = new Vector3(x,y,z) * Unit, half = new Vector3(w,h,d) * (Unit * .5f);
            m.Add(center - half, center + half, new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255));
        }

        static void Bear(BoxMesh m, int part)
        {
            const int brown = 0x965934, umber = 0x754229, gold = 0xAD6C3D, dark = 0x513124;
            if (part == 0)
            {
                Box(m, brown, 0,30,-5, 33,26,41);
                Box(m, umber, 0,18,-3, 28,7,36);
                Box(m, 0x884A2E, 0,30,-23, 30,23,11);
                Box(m, brown, 0,42,-10, 28,5,26);
                Box(m, 0xA16339, 0,34,13, 37,29,24); // deep chest and raised withers
                Box(m, gold, 0,48,11, 29,7,20);
                Box(m, umber, 0,30,23, 27,18,9);
                Box(m, brown, 0,35,-29, 8,7,5);
            }
            else if (part == 1)
            {
                Box(m, brown, 0,1,7, 26,21,21);
                Box(m, 0xA96338, 0,11,6, 21,5,17);
                Box(m, 0xD6A36B, 0,-4,19, 15,10,12);
                Box(m, 0x241C1B, 0,-1,25, 9,5,4);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, umber, 12*s,-3,8, 5,13,13);
                    Box(m, 0x231815, 8*s,3,17.6f, 3,3,1);
                    Box(m, gold, 8*s,5.5f,17, 7,2,3);
                    Box(m, umber, 10*s,13,3, 8,8,6);
                    Box(m, brown, 10*s,17,3, 5,3,5);
                    Box(m, 0x4F2A20, 10*s,14,6, 4,4,1);
                }
            }
            else if (part == 4)
            {
                Box(m, dark, 0,-2,5, 13,3,10);
                Box(m, 0x7A2E2A, 0,-.4f,5, 9,1,8);
                for (int s = -1; s <= 1; s += 2) Box(m, 0xE9DFC8, 4.5f*s,.6f,8.6f, 1.5f,2.4f,1.5f);
            }
            else
            {
                bool front = part == 2;
                Box(m, front ? brown : 0x8B4F2F, 0,front ? 0 : -2.5f,0, 15,front ? 28 : 19,18);
                Box(m, umber, 0,-16,front ? 0 : -2, 12,17,13);
                Box(m, dark, 0,-25,2, 13,6,17);
                for (int x = -4; x <= 4; x += 4) Box(m, 0xBD976F, x,-26,11, 2,2,3);
            }
        }

        // The bear of the north: cream white, a longer neck and a narrower head, small round ears, a black nose and black claws.
        static void Polar(BoxMesh m, int part)
        {
            const int white = 0xFBF8F0, cream = 0xF0EADC, shade = 0xE0D9CA, snow = 0xFFFEFA, skin = 0x2A2A2E;
            if (part == 0)
            {
                Box(m, white, 0,30,-5, 33,26,41);
                Box(m, shade, 0,18,-3, 28,7,36);
                Box(m, cream, 0,31,-23, 31,24,11);
                Box(m, white, 0,43,-13, 27,5,24);
                Box(m, snow, 0,34,13, 35,27,24);
                Box(m, snow, 0,45,10, 25,5,20);
                Box(m, cream, 0,32,24, 24,18,13);   // the long neck
                Box(m, white, 0,35,-29, 8,7,5);
            }
            else if (part == 1)
            {
                Box(m, white, 0,1,8, 22,19,22);
                Box(m, snow, 0,9.5f,7, 17,4,17);
                Box(m, cream, 0,-3.5f,20, 13,9,15);
                Box(m, skin, 0,-.5f,27.6f, 7,4.5f,3);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, cream, 10*s,-3,8, 5,12,13);
                    Box(m, 0x17171A, 6.8f*s,3.5f,18.8f, 2.6f,2.6f,1);
                    Box(m, snow, 6.8f*s,6,18, 6,2,3);
                    Box(m, cream, 9*s,11,3, 6,6,5);
                    Box(m, white, 9*s,13.6f,3, 4,2,4);
                    Box(m, shade, 9*s,11.4f,5.6f, 3,3,1);
                }
            }
            else if (part == 4)
            {
                Box(m, cream, 0,-2,6, 11,3,12);
                Box(m, 0x5A2A33, 0,-.4f,6, 8,1,10);
                for (int s = -1; s <= 1; s += 2) Box(m, 0xF3EEDD, 4*s,.8f,10.6f, 1.5f,2.8f,1.5f);
            }
            else
            {
                bool front = part == 2;
                Box(m, front ? white : cream, 0,front ? 0 : -2.5f,0, 15,front ? 28 : 19,18);
                Box(m, cream, 0,-16,front ? 0 : -2, 13,17,14);
                Box(m, shade, 0,-25,2, 15,6,18);
                for (int x = -5; x <= 5; x += 5) Box(m, skin, x,-26,11.6f, 2,2,3);
            }
        }

        static void Wolf(BoxMesh m, int part, bool dire)
        {
            int grey = dire ? 0x6F747C : 0x928C84, saddle = dire ? 0x33363D : 0x5C5958, smoke = dire ? 0x4E535C : 0x746F6B, cream = dire ? 0xA9AEB6 : 0xE2D6BF, tan = dire ? 0x868B94 : 0xB6A38A;
            if (dire && part == 0)   // a mane that stands up along its back
                for (int i = 0; i < 6; i++) Box(m, saddle, 0,33 - i * .9f,13 - i * 5, 5 - i * .4f,7 - i * .8f,4);
            if (dire && part == 1) for (int s = -1; s <= 1; s += 2) Box(m, cream, s*3.2f,-4.2f,15.5f, 1.2f,4,1.2f);   // fangs
            if (part == 0)
            {
                Box(m, grey, 0,20,-2, 13,12,30);
                Box(m, saddle, 0,25,-2, 12,5,27);
                Box(m, tan, 0,15,0, 11,4,21);
                Box(m, smoke, 0,22,10, 16,16,12);
                Box(m, grey, 0,27,13, 15,11,10);
                Box(m, cream, 0,21,16, 11,12,5);
                Box(m, tan, 0,15,15, 8,5,4);
            }
            else if (part == 5)
            {
                // Drooping brush, dark upper edge, pale underside and charcoal tip.
                Box(m, smoke, 0,-2,-2, 7,8,8);
                Box(m, grey, 0,-6,-7, 8,9,8);
                Box(m, tan, 0,-10,-10, 7,6,7);
                Box(m, saddle, 0,-12,-14, 5,6,5);
            }
            else if (part == 1)
            {
                Box(m, grey, 0,1,5, 14,12,12);
                Box(m, smoke, 0,6,4, 12,4,10);
                Box(m, cream, 0,-1,13, 8,5,9);
                Box(m, tan, 0,1,12, 6,3,7);
                Box(m, 0x201F24, 0,0,17, 6,3,3);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, dire ? 0x7C818A : 0xA79C8C, s*7,0,3, 3,8,8);
                    Box(m, cream, s*5,-2,7, 6,5,9);
                    Box(m, saddle, s*4.5f,2.5f,11, 5,3,1);
                    Box(m, dire ? 0xFF5A2A : 0xFFBB42, s*4.5f,2.5f,11.6f, 3,2,.5f);
                    Box(m, 0x211F20, s*4,2.5f,12, 1.4f,2,.5f);
                    Box(m, smoke, s*4.8f,8,2.5f, 5,4,4);
                    Box(m, saddle, s*5.2f,10.5f,2.5f, 4,3,3);
                    Box(m, saddle, s*5.6f,12.5f,2.5f, 2,2,2);
                    Box(m, tan, s*4.8f,8.8f,4.6f, 3,3,.6f);
                }
            }
            else if (part == 4)
            {
                Box(m, 0x392D2A, 0,-1.8f,5, 7,1,8);
                Box(m, cream, 0,-3.3f,4, 7,2,9);
            }
            else
            {
                bool front = part == 2;
                Box(m, front ? grey : smoke, 0,front ? -2.5f : -4,0, 7,front ? 13 : 11,front ? 8 : 9);
                Box(m, tan, 0,-10,front ? 0 : -2, 5,8,6);
                Box(m, cream, 0,-16,front ? 0 : -2, 4,7,4);
                Box(m, dire ? 0x8E939B : 0xCEBCA2, 0,-19.5f,front ? 1 : -1, 5,3,7);
            }
        }
    }
}
