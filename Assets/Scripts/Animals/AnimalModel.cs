using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The looks of the goat, pig, deer, fox and rabbit: boxes in 1/32 block, facing +z, with the same fur as the bears and
    /// wolves (WildlifeModel). Each kind has a body, a head and four legs that swing from the hip. The rabbit hops.
    /// </summary>
    public sealed class AnimalModel
    {
        const float Unit = 1f / 32f;
        const int Body = 0, Head = 1, Foreleg = 2, Hindleg = 3;
        static readonly Mesh[,] shapes = new Mesh[5, 4];
        static Material fur;

        // Where the head joins the body, and the hips: side, height, front, back.
        static readonly Vector3[] necks = { new Vector3(0, 27, 13), new Vector3(0, 18, 14), new Vector3(0, 32, 13), new Vector3(0, 16, 10), new Vector3(0, 10, 5) };
        static readonly Vector4[] hipsOf = { new Vector4(5, 16, 9, -10), new Vector4(6, 9, 9, -10), new Vector4(5, 24, 10, -12), new Vector4(4, 10, 7, -8), new Vector4(3, 5, 4, -4) };

        readonly Transform body, head;
        readonly Transform[] legs = new Transform[4];
        readonly Vector3[] hips = new Vector3[4];
        readonly float legLength;
        readonly bool hops;
        float phase, weight, graze, grazeTimer;
        bool grazing;

        public AnimalModel(Transform root, AnimalKind kind)
        {
            if (fur == null) fur = WildlifeModel.Fur();
            body = Part(root, kind, "Body", Body, Vector3.zero);
            head = Part(body, kind, "Head", Head, necks[(int)kind]);
            var h = hipsOf[(int)kind];
            legLength = h.y * Unit;
            hops = kind == AnimalKind.Rabbit;
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Part(root, kind, i < 2 ? "Foreleg" : "Hindleg", i < 2 ? Foreleg : Hindleg,
                    new Vector3(i % 2 == 0 ? -h.x : h.x, h.y, i < 2 ? h.z : h.w));
                hips[i] = legs[i].localPosition;
            }
            grazeTimer = Random.Range(1f, 6f);
        }

        /// <summary>Moves the legs by the distance actually travelled; standing still it now and then lowers its head to graze.</summary>
        public void Pose(float distance, bool running, bool alert, float dt)
        {
            weight = Mathf.MoveTowards(weight, distance > 0f ? 1f : 0f, dt * 8f);
            float stride = hops ? (running ? 1.7f : 0.7f) : legLength * (running ? 4.2f : 2.4f);   // a hop is one stride
            phase = Mathf.Repeat(phase + distance * (2f * Mathf.PI / stride), 2f * Mathf.PI);
            if (hops) Hop(running);
            else Walk(running);

            grazeTimer -= dt;
            if (grazeTimer <= 0f) { grazing = !grazing; grazeTimer = grazing ? Random.Range(1.5f, 4f) : Random.Range(3f, 9f); }
            graze = Mathf.MoveTowards(graze, grazing && !running && !alert && weight == 0f ? 1f : 0f, dt * 2.5f);
            float nibble = graze > 0.9f ? Mathf.Sin(Time.time * 9f) * 4f : 0f;
            head.localRotation = Quaternion.Euler(graze * 48f + nibble + Mathf.Sin(phase * 2f) * weight * 3f, 0f, 0f);
        }

        // In the air for the first half of the stride: front legs reach forward, hind legs stretch out behind, then all land.
        void Hop(bool running)
        {
            float air = Mathf.Max(0f, Mathf.Sin(phase)) * weight;
            float lift = air * (running ? 0.28f : 0.12f);
            body.localPosition = Vector3.up * lift;
            body.localRotation = Quaternion.Euler(-Mathf.Cos(phase) * air * 25f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                legs[i].localPosition = hips[i] + Vector3.up * lift;
                legs[i].localRotation = Quaternion.Euler((i < 2 ? -55f : 60f) * air, 0f, 0f);
            }
        }

        void Walk(bool running)
        {
            float swing = (running ? 40f : 24f) * weight;
            for (int i = 0; i < 4; i++)
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase + (i == 0 || i == 3 ? 0f : Mathf.PI)) * swing, 0f, 0f);
            body.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * weight * (running ? 0.06f : 0.02f));
        }

        static Transform Part(Transform parent, AnimalKind kind, string name, int part, Vector3 pivot)
        {
            var mesh = shapes[(int)kind, part];
            if (mesh == null)
            {
                var m = new BoxMesh();
                switch (kind)
                {
                    case AnimalKind.Goat: Goat(m, part); break;
                    case AnimalKind.Pig: Pig(m, part); break;
                    case AnimalKind.Deer: Deer(m, part); break;
                    case AnimalKind.Rabbit: Rabbit(m, part); break;
                    default: Fox(m, part); break;
                }
                shapes[(int)kind, part] = mesh = WildlifeModel.FurMesh(m, kind + " " + name);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot * Unit;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = fur;
            return go.transform;
        }

        static void Box(BoxMesh m, int color, float x, float y, float z, float w, float h, float d) =>
            WildlifeModel.Box(m, color, x, y, z, w, h, d);

        static void Eyes(BoxMesh m, float x, float y, float z)
        {
            for (int s = -1; s <= 1; s += 2) Box(m, 0x1D1715, x * s, y, z, 1, 3, 3);
        }

        static void Goat(BoxMesh m, int part)
        {
            const int wool = 0xD9D0BE, patch = 0x8A6A4C, pale = 0xEFE8DA, horn = 0x5E5348, hoof = 0x3A322D;
            if (part == Body)
            {
                Box(m, wool, 0, 22, -1, 14, 14, 28);
                Box(m, patch, 0, 24, -8, 14.6f, 11, 10);       // a brown saddle
                Box(m, pale, 0, 14.5f, 0, 11, 3, 22);
                Box(m, wool, 0, 27, 12, 8, 10, 7);             // neck
                Box(m, patch, 0, 29, -16, 4, 4, 4);            // short tail, held up
            }
            else if (part == Head)
            {
                Box(m, wool, 0, 6, 5, 9, 9, 10);
                Box(m, pale, 0, 4, 12, 6, 6, 6);
                Box(m, 0x6B4A44, 0, 5.5f, 15.2f, 3, 2, 1);
                Box(m, pale, 0, -1, 11, 3, 6, 3);              // beard
                Eyes(m, 4.6f, 7.5f, 7);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, patch, 7 * s, 7, 3, 6, 3, 2);
                    Box(m, horn, 2.6f * s, 13, 4, 2.4f, 6, 3);
                    Box(m, horn, 2.8f * s, 16, 0.5f, 2.2f, 3, 6); // horns sweep back
                }
            }
            else
            {
                Box(m, part == Foreleg ? wool : patch, 0, -5, 0, 5, 14, 5);
                Box(m, hoof, 0, -14, 0.3f, 5.2f, 4, 5.6f);
            }
        }

        static void Pig(BoxMesh m, int part)
        {
            const int pink = 0xE29A93, rose = 0xCB7C78, light = 0xEFB4AB, spot = 0x7A4F4B, hoof = 0x5A3B38;
            if (part == Body)
            {
                Box(m, pink, 0, 17, -1, 19, 16, 32);
                Box(m, light, 0, 9, -1, 15, 3, 26);
                Box(m, spot, 5, 21, -7, 9.6f, 8.6f, 9);        // muddy spots
                Box(m, spot, -6, 23, 6, 7.6f, 4.6f, 7);
                Box(m, rose, 1, 21, -18, 2, 4, 2);             // curly tail
                Box(m, rose, 2.5f, 23, -19, 3, 2, 2);
            }
            else if (part == Head)
            {
                Box(m, pink, 0, 1, 6, 15, 14, 12);
                Box(m, rose, 0, -2, 13, 9, 7, 4);
                Box(m, spot, -2, -2, 15.1f, 1.5f, 2, 0.5f);
                Box(m, spot, 2, -2, 15.1f, 1.5f, 2, 0.5f);
                Eyes(m, 7.6f, 3, 9);
                for (int s = -1; s <= 1; s += 2) Box(m, rose, 5.5f * s, 8, 9, 5, 4, 3);  // floppy ears
            }
            else
            {
                Box(m, pink, 0, -2.5f, 0, 6, 9, 6);
                Box(m, hoof, 0, -8, 0, 6.2f, 2, 6.2f);
            }
        }

        static void Deer(BoxMesh m, int part)
        {
            const int tan = 0xA8703F, dark = 0x7C4E2C, cream = 0xE9D9BC, antler = 0xCDB48A, hoof = 0x2E241F;
            if (part == Body)
            {
                Box(m, tan, 0, 29, -1, 13, 13, 31);
                Box(m, dark, 0, 35.5f, -1, 7, 1.5f, 28);
                Box(m, cream, 0, 22.5f, -1, 9, 2, 24);
                Box(m, tan, 0, 35, 13, 7, 14, 8);              // neck
                Box(m, cream, 0, 33, 17.2f, 5, 8, 1);
                Box(m, cream, 0, 32, -17, 6, 7, 2.5f);         // white tail
                for (int i = 0; i < 4; i++)                     // a row of pale flecks on each side
                    for (int s = -1; s <= 1; s += 2) Box(m, cream, 6.6f * s, 32 - i % 2 * 3, -11 + i * 5, 0.5f, 1.6f, 1.6f);
            }
            else if (part == Head)
            {
                Box(m, tan, 0, 13, 4, 8, 8, 10);
                Box(m, cream, 0, 11, 11, 5, 5, 6);
                Box(m, hoof, 0, 12.5f, 14.2f, 3.4f, 2.4f, 1);
                Eyes(m, 4.1f, 14.5f, 6);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, dark, 6.5f * s, 16, 1.5f, 6, 4, 2);
                    Box(m, antler, 3 * s, 20, 2, 1.8f, 7, 1.8f);
                    Box(m, antler, 5.5f * s, 23, 1, 5, 1.8f, 1.8f);
                    Box(m, antler, 7.5f * s, 26.5f, 1, 1.8f, 7, 1.8f);
                    Box(m, antler, 5 * s, 25, 4, 1.6f, 1.6f, 6);
                }
            }
            else
            {
                Box(m, tan, 0, -3, 0, 5, 14, part == Foreleg ? 5 : 7);
                Box(m, dark, 0, -14, 0, 3.4f, 13, 3.4f);
                Box(m, hoof, 0, -22, 0.4f, 4, 4, 4.6f);
            }
        }

        static void Rabbit(BoxMesh m, int part)
        {
            const int brown = 0xA58A6A, dark = 0x7F6749, white = 0xF1EADF, pink = 0xD99C95;
            if (part == Body)
            {
                Box(m, brown, 0, 7.5f, 1, 7, 7, 11);
                Box(m, brown, 0, 8, -4, 9, 9, 8);              // round haunches
                Box(m, dark, 0, 12.6f, -3, 5, 1, 8);
                Box(m, white, 0, 3.8f, 2, 5, 1, 8);
                Box(m, white, 0, 9, -9, 4, 4, 3);              // cotton tail
            }
            else if (part == Head)
            {
                Box(m, brown, 0, 3, 3, 7, 7, 7);
                Box(m, white, 0, 1.2f, 7, 4, 3, 1.6f);
                Box(m, pink, 0, 2.8f, 7.6f, 1.6f, 1.2f, 1);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, 0x1D1715, 3.5f * s, 4, 4.5f, 0.6f, 2, 2);
                    Box(m, brown, 2 * s, 10.5f, 1.5f, 2.4f, 9, 1.6f);   // long ears, pink inside
                    Box(m, pink, 2 * s, 10.5f, 2.4f, 1.2f, 7, 0.4f);
                }
            }
            else if (part == Foreleg)
            {
                Box(m, brown, 0, -2, 0, 2.4f, 5, 2.4f);
                Box(m, white, 0, -4.4f, 0.4f, 2.6f, 1.2f, 3.2f);
            }
            else
            {
                Box(m, dark, 0, -1, 0, 3, 5, 5);
                Box(m, white, 0, -4.2f, 1.5f, 2.8f, 1.6f, 7);  // big hind feet
            }
        }

        static void Fox(BoxMesh m, int part)
        {
            const int orange = 0xD9722B, rust = 0xB5551D, white = 0xF2EADC, black = 0x2A211E;
            if (part == Body)
            {
                Box(m, orange, 0, 14, -1, 10, 9, 22);
                Box(m, rust, 0, 18.7f, -1, 6, 1, 20);
                Box(m, white, 0, 10, 5, 7, 2.5f, 10);
                Box(m, orange, 0, 15, -15, 6, 6, 8);           // a thick brush with a white tip
                Box(m, rust, 0, 15, -20, 7.6f, 7.6f, 6);
                Box(m, white, 0, 15, -24.5f, 5, 5, 4);
            }
            else if (part == Head)
            {
                Box(m, orange, 0, 3, 5, 11, 9, 9);
                Box(m, white, 0, 0, 8.5f, 11.4f, 3.4f, 3);     // white cheeks
                Box(m, white, 0, 0.5f, 12, 4.4f, 3.4f, 6);
                Box(m, orange, 0, 2.6f, 11.6f, 4, 1.4f, 5);
                Box(m, black, 0, 2.4f, 15, 2, 2, 1);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(m, black, 3 * s, 4, 9.6f, 2, 2, 0.6f);
                    Box(m, orange, 3.7f * s, 9.5f, 4, 3.6f, 5, 2.4f);
                    Box(m, black, 3.7f * s, 12.5f, 4, 2, 2, 2);
                }
            }
            else
            {
                Box(m, orange, 0, -1.5f, 0, 4, 7, 4);
                Box(m, black, 0, -7.5f, 0.2f, 3.6f, 5, 4);
            }
        }
    }
}
