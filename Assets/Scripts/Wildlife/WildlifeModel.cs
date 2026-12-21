using UnityEngine;

namespace Autonomia
{
    // One shared set of meshes per species. All dimensions below are in 1/32 block units, facing +Z.
    public sealed class WildlifeModel
    {
        const float Unit = 1f / 32f;
        static Material coat;
        static readonly Mesh[,] shapes = new Mesh[2, 5];
        readonly Transform body, head, jaw;
        readonly Transform[] legs = new Transform[4];
        readonly Vector3[] hips = new Vector3[4];
        readonly bool bear;
        float phase, weight;
        bool striking;

        // Advance only by distance actually travelled. The return stroke lifts the paw.
        // Attack progress goes from 0 to 1, with contact just past halfway.
        public void Pose(float distance, bool running, float attack, float dt)
        {
            if (distance == 0f && weight == 0f && attack == 0f && !striking) return;
            striking = attack > 0f;
            weight = Mathf.MoveTowards(weight, distance > 0f ? 1f : 0f, dt * 10f);
            float stride = running ? (bear ? 2.45f : 2.05f) : (bear ? 1.15f : .96f);
            phase = Mathf.Repeat(phase + distance * (2f * Mathf.PI / stride), 2f * Mathf.PI);
            float swing = (running ? 35f : 18f) * weight;
            float windup = Mathf.Sin(Mathf.PI * Mathf.Clamp01(attack / .55f));
            float hit = Mathf.Sin(Mathf.PI * Mathf.Clamp01((attack - .24f) / .72f));
            float bob = Mathf.Sin(phase * 2f) * weight * (running ? .035f : .016f);
            body.localPosition = new Vector3(0, bob, hit * (bear ? .16f : .2f));
            head.localRotation = Quaternion.Euler(hit * 15f - windup * 12f - bob * 60f, 0, 0);
            if (!bear) jaw.localRotation = Quaternion.Euler(windup * 38f, 0, 0);
            for (int i = 0; i < 4; i++)
            {
                float step = phase + (i == 0 || i == 3 ? 0f : Mathf.PI);
                if (!running && i >= 2) step += .65f;
                float angle = Mathf.Sin(step) * swing;
                float lift = Mathf.Max(0, -Mathf.Cos(step)) * weight * (running ? .09f : .045f);
                // Allow for the leading edge of each blocky paw as it rolls onto the ground.
                float toe = (bear ? (angle > 0 ? 10.5f : 6.5f) : (i < 2 == (angle > 0) ? 4.5f : 2.5f)) * Unit;
                float tilt = Mathf.Abs(angle) * Mathf.Deg2Rad;
                lift += toe * Mathf.Sin(tilt) - hips[i].y * (1f - Mathf.Cos(tilt));
                if (bear && i == 1) angle -= 95f * windup + 42f * hit;
                legs[i].localRotation = Quaternion.Euler(angle, 0, 0);
                legs[i].localPosition = hips[i] + Vector3.up * lift;
            }
        }

        public WildlifeModel(Transform root, bool bear)
        {
            this.bear = bear;
            if (coat == null) coat = Fur();
            body = Part(root, "Body", Vector3.zero, 0);
            head = Part(body, "Head", (bear ? new Vector3(0,39,23) : new Vector3(0,29,14)) * Unit, 1);
            if (!bear) jaw = Part(head, "Jaw", new Vector3(0,-2,8) * Unit, 4);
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
            int species = bear ? 0 : 1;
            if (shapes[species, part] == null)
            {
                var boxes = new BoxMesh();
                if (bear) Bear(boxes, part); else Wolf(boxes, part);
                shapes[species, part] = FurMesh(boxes, (bear ? "Bear " : "Wolf ") + name);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = shapes[species, part];
            go.AddComponent<MeshRenderer>().sharedMaterial = coat;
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
            return new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = tex };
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
                Box(m, dark, 0,-9,19, 13,3,10);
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
            else
            {
                bool front = part == 2;
                Box(m, front ? brown : 0x85482C, 0,0,0, 15,front ? 28 : 23,18);
                Box(m, umber, 0,-16,front ? 0 : -2, 12,17,13);
                Box(m, dark, 0,-25,2, 13,6,17);
                for (int x = -4; x <= 4; x += 4) Box(m, 0xBD976F, x,-26,11, 2,2,3);
            }
        }

        static void Wolf(BoxMesh m, int part)
        {
            const int grey = 0x928C84, saddle = 0x5C5958, smoke = 0x746F6B, cream = 0xE2D6BF, tan = 0xB6A38A;
            if (part == 0)
            {
                Box(m, grey, 0,20,-2, 13,12,30);
                Box(m, saddle, 0,25,-2, 12,5,27);
                Box(m, tan, 0,15,0, 11,4,21);
                Box(m, smoke, 0,22,10, 16,16,12);
                Box(m, grey, 0,27,13, 15,11,10);
                Box(m, cream, 0,21,16, 11,12,5);
                Box(m, tan, 0,15,15, 8,5,4);
                // Drooping brush, dark upper edge, pale underside and charcoal tip.
                Box(m, smoke, 0,22,-18, 7,8,8);
                Box(m, grey, 0,18,-23, 8,9,8);
                Box(m, tan, 0,14,-26, 7,6,7);
                Box(m, saddle, 0,12,-30, 5,6,5);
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
                    Box(m, tan, s*7,0,3, 4,8,9);
                    Box(m, cream, s*5,-2,7, 6,5,9);
                    Box(m, saddle, s*4.5f,2.5f,11, 5,3,1);
                    Box(m, 0xFFBB42, s*4.5f,2.5f,11.6f, 3,2,.5f);
                    Box(m, 0x211F20, s*4,2.5f,12, 1.4f,2,.5f);
                    Box(m, smoke, s*5,8,3, 6,6,5);
                    Box(m, saddle, s*5.5f,12,3, 4,4,4);
                    Box(m, saddle, s*6,14.5f,3, 2,3,3);
                    Box(m, tan, s*5,9,5.5f, 3,4,1);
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
                Box(m, front ? grey : smoke, 0,-2,0, 7,14,front ? 8 : 10);
                Box(m, tan, 0,-10,front ? 0 : -2, 5,8,6);
                Box(m, cream, 0,-16,front ? 0 : -2, 4,7,4);
                Box(m, 0xCEBCA2, 0,-19.5f,front ? 1 : -1, 5,3,7);
            }
        }
    }
}
