using UnityEngine;

namespace Autonomia
{
    /// <summary>Hunter: the big melee spider. Weaver: shoots webs. Scout: the small hunting spider that goes out looking.</summary>
    public enum SpiderKind : byte { None, Hunter, Weaver, Scout }

    /// <summary>
    /// The spider's body and eight legs with real feet. Every foot is planted on the block surface around the spider
    /// (floor, wall, ceiling, round an edge) and stays there while the body moves on; when it is left too far behind it
    /// steps. Two sets of four legs take turns. Knees are worked out from hip and foot (two-bone IK).
    /// </summary>
    sealed class SpiderModel
    {
        static readonly Mesh[,] meshes = new Mesh[3,18];   // by kind: 0 carapace, 1 abdomen, 2-9 upper legs, 10-17 lower legs

        struct Leg
        {
            public Transform Upper, Lower;
            public Vector3 Hip, Rest;            // in the spider's own space
            public float A, B;                   // bone lengths
            public Vector3 Foot, From, To;       // world
            public float Step;                   // 1 = planted, less = in the air on its way to To
            public bool Set;                     // which set of four
        }

        readonly Transform root, torso, abdomen;
        readonly Leg[] legs = new Leg[8];
        static Material eyeMaterial, glowMaterial;
        static Mesh eyeMesh, glowMesh;
        GameObject halo;
        readonly bool web, scout;
        readonly float size;
        float idle, rear, flinch, air, sway, curl, low;
        bool placed;
        Vector3 lastAt, speed;

        /// <summary>How big each kind is drawn and hit (1: the big melee spider).</summary>
        public static float SizeOf(SpiderKind kind) => kind == SpiderKind.Scout ? .68f : kind == SpiderKind.Weaver ? .89f : 1f;

        public SpiderModel(Transform root, SpiderKind kind)
        {
            this.root = root;
            web = kind == SpiderKind.Weaver;
            scout = kind == SpiderKind.Scout;
            size = SizeOf(kind);
            idle = Random.value * 10f;
            torso = Part(root, "Carapace", 0);
            abdomen = Part(torso, "Abdomen", 1);
            abdomen.localPosition = new Vector3(0,.45f,-.12f);
            Eyes();
            torso.localScale = Vector3.one * size;
            for (int i = 0; i < 8; i++)
            {
                Shape(i, out var hip, out var knee, out var toe);
                legs[i] = new Leg
                {
                    Upper = Part(root, "Leg " + i, i+2), Lower = Part(root, "Shin " + i, i+10),
                    Hip = hip, Rest = toe * size, A = Vector3.Distance(hip,knee) * size, B = Vector3.Distance(knee,toe) * size,
                    Step = 1f, Set = (i + i/2) % 2 == 0,
                };
                legs[i].Upper.localScale = legs[i].Lower.localScale = Vector3.one * size;
            }
        }

        /// <summary>A hit: the body jerks down for a moment.</summary>
        public void Flinch() => flinch = 1f;

        /// <summary>rearing: threat pose, front up and forelegs waving. dead: curled up on its back.</summary>
        public void Pose(VoxelWorld world, float attack, bool rearing, bool flying, bool dead, float dt, bool crouch = false)
        {
            low = Mathf.MoveTowards(low, crouch ? 1f : 0f, dt * (crouch ? 5f : 12f));
            var at = root.position;
            if (!placed || (at - lastAt).sqrMagnitude > 9f) { placed = false; lastAt = at; speed = Vector3.zero; }
            if (dt > 0f) speed = Vector3.Lerp(speed, (at - lastAt) / dt, 1f - Mathf.Exp(-18f * dt));
            lastAt = at;
            idle += dt;
            rear = Mathf.MoveTowards(rear, rearing ? 1f : 0f, dt * 6f);
            air = Mathf.MoveTowards(air, flying ? 1f : 0f, dt * 8f);
            curl = Mathf.MoveTowards(curl, dead ? 1f : 0f, dt * 3.5f);
            if (dead && halo.activeSelf) halo.SetActive(false);   // a dead spider no longer glows through the fog
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 5f);
            float pace = speed.magnitude;
            float windup = attack <= 0f ? 0f : web ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(attack / .6f)) : CombatSettings.Raised(attack);
            float strike = attack <= 0f ? 0f : web ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((attack - .32f) / .68f)) : CombatSettings.Blow(attack);
            float raised = Mathf.Max(rear, web ? 0f : windup) * (1f - curl);

            Walk(world, flying, pace, dt);

            // The body leans the way the feet stand.
            Vector3 front = Vector3.zero, back = Vector3.zero, left = Vector3.zero, right = Vector3.zero, mid = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                var f = root.InverseTransformPoint(legs[i].Foot);
                f.y = Mathf.Clamp(f.y, -.5f, .7f);
                mid += f * .125f;
                if (i < 4) front += f * .25f; else back += f * .25f;
                if (i % 2 == 0) left += f * .25f; else right += f * .25f;
            }
            float solid = 1f - Mathf.Max(air, curl);
            float pitch = Mathf.Atan2(back.y - front.y, 1f) * Mathf.Rad2Deg * .55f * solid;
            float roll = Mathf.Atan2(right.y - left.y, 1.6f) * Mathf.Rad2Deg * .55f * solid;
            var side = root.InverseTransformDirection(speed);
            sway = Mathf.Lerp(sway, Mathf.Clamp(side.x, -5f, 5f), 1f - Mathf.Exp(-10f * dt));
            float breath = Mathf.Sin(idle * 2.1f) * .012f * (1f - Mathf.Clamp01(pace));
            float bob = Mathf.Sin(idle * 21f) * .018f * Mathf.Clamp01(pace / 4f);
            torso.localPosition = new Vector3(0,
                breath + bob + mid.y * .45f * solid + .07f * raised - .13f * flinch - (.15f - .012f * Mathf.Sin(idle * 38f)) * low - .05f * Mathf.Clamp01(pace / 6f),
                (web ? -.08f * strike : .36f * strike - .16f * windup) - .08f * rear - .2f * low);
            torso.localRotation = Quaternion.Euler(pitch - 27f * raised + (web ? 0f : 16f * strike) + 10f * flinch + 9f * low,
                0f, roll - sway * 1.6f);
            float pulse = rear * Mathf.Sin(idle * 30f) * 3f;
            abdomen.localRotation = Quaternion.Euler((web ? 38f + 19f * Mathf.Sin(Mathf.PI * attack) : 8f - 9f * strike) + 14f * rear + 26f * low + pulse
                + Mathf.Sin(idle * 1.3f) * 2f, Mathf.Sin(idle * 10f) * 3f * Mathf.Clamp01(pace / 4f), 0);

            var up = root.up;
            for (int i = 0; i < 8; i++)
            {
                var foot = legs[i].Foot;
                if (raised > 0f && i < 4)
                {
                    // Forelegs up and waving in a threat; before a bite the front two are drawn up and back beside the head.
                    var rest = legs[i].Rest;
                    float wave = Mathf.Sin(idle * 17f + i * 1.7f) * .1f * rear;
                    float high = i < 2 ? 1.05f : .62f;
                    var threat = new Vector3(rest.x * (i < 2 ? .72f : .95f), high * size + wave, rest.z * .55f + .55f * size + strike * .3f);
                    if (windup > 0f && i < 2)
                    {
                        var drawn = new Vector3(rest.x * .95f, 1.18f * size + Mathf.Sin(idle * 34f + i) * .025f, rest.z * .15f);
                        threat = Vector3.Lerp(threat, drawn, windup);
                    }
                    foot = Vector3.Lerp(foot, root.TransformPoint(threat), raised * (i < 2 ? 1f : windup > rear ? .15f : .75f));
                }
                Solve(ref legs[i], foot, up);
            }
        }

        void Walk(VoxelWorld world, bool flying, float pace, float dt)
        {
            bool stepA = false, stepB = false;
            foreach (var l in legs) if (l.Step < 1f) { if (l.Set) stepA = true; else stepB = true; }
            float dur = Mathf.Lerp(.17f, .075f, Mathf.Clamp01(pace / 6f));
            var up = root.up;
            for (int i = 0; i < 8; i++)
            {
                ref var leg = ref legs[i];
                if (!placed) { leg.Foot = Plant(world, leg.Rest, Vector3.zero); leg.Step = 1f; continue; }
                if (flying || curl > 0f)
                {
                    // Off the ground: legs spread out, a little back; when dead they fold over the belly.
                    float kick = Mathf.Sin(idle * 26f + i * 2.1f) * .07f * (1f - curl);
                    var free = new Vector3(leg.Rest.x * 1.02f, .3f + kick, leg.Rest.z * 1.15f - .12f);
                    if (curl > 0f) free = Vector3.Lerp(free, new Vector3(leg.Rest.x * .22f, -.06f, leg.Rest.z * .3f), curl);
                    leg.Foot = Vector3.Lerp(leg.Foot, root.TransformPoint(free), 1f - Mathf.Exp(-16f * dt));
                    leg.Step = 1f;
                    continue;
                }
                if (leg.Step < 1f)
                {
                    leg.Step = Mathf.Min(1f, leg.Step + dt / dur);
                    if (leg.Step < .6f) leg.To = Plant(world, leg.Rest, speed * (dur * .8f));
                    float k = leg.Step * leg.Step * (3f - 2f * leg.Step);
                    leg.Foot = Vector3.Lerp(leg.From, leg.To, k) + up * (Mathf.Sin(Mathf.PI * leg.Step) * (.11f + .02f * pace) * size);
                    continue;
                }
                float off = (leg.Foot - root.TransformPoint(leg.Rest)).magnitude;
                bool turn = leg.Set ? !stepB : !stepA;
                if (off > .3f * size && turn || off > .8f * size)
                {
                    var to = Plant(world, leg.Rest, speed * (dur * .8f));
                    if ((to - leg.Foot).sqrMagnitude < .015f) continue;   // the surface gives no better place
                    leg.From = leg.Foot;
                    leg.To = to;
                    leg.Step = .001f;
                    if (leg.Set) stepA = true; else stepB = true;
                }
            }
            placed = true;
        }

        // Where a foot that wants to be at 'rest' (moved on by lead) finds hold on the blocks around the spider.
        Vector3 Plant(VoxelWorld world, Vector3 rest, Vector3 lead)
        {
            var up = root.up;
            var want = root.TransformPoint(rest) + Vector3.ClampMagnitude(lead, .5f);
            if (world == null) return want;
            Vector3 from = root.position + up * .34f, to = want + up * .34f;
            if (March(world, from, to, 9, out var hold)) return hold;             // a wall in the way
            if (March(world, to, to - up * .9f, 9, out hold)) return hold;        // the ground, or a step up or down
            var under = want - up * .3f;
            if (March(world, under, root.position - up * .3f, 9, out hold)) return hold;   // the side of the edge it stands on
            return want;
        }

        static bool March(VoxelWorld world, Vector3 from, Vector3 to, int steps, out Vector3 hold)
        {
            hold = from;
            for (int i = 1; i <= steps; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)steps);
                if (!Rock(world, p)) { hold = p; continue; }
                for (int j = 0; j < 4; j++)
                {
                    var m = (hold + p) * .5f;
                    if (Rock(world, m)) p = m; else hold = m;
                }
                return true;
            }
            return false;
        }

        static bool Rock(VoxelWorld world, Vector3 p) => SpiderGrid.Solid(world, SpiderGrid.CellOf(p));

        void Solve(ref Leg leg, Vector3 foot, Vector3 up)
        {
            Vector3 hip = torso.TransformPoint(leg.Hip), line = foot - hip;
            float d = line.magnitude;
            if (d < .05f) { line = -up * .05f; d = .05f; }
            var dir = line / d;
            d = Mathf.Clamp(d, Mathf.Abs(leg.A - leg.B) + .02f, (leg.A + leg.B) * .995f);
            foot = hip + dir * d;
            float along = (leg.A * leg.A - leg.B * leg.B + d * d) / (2f * d);
            float rise = Mathf.Sqrt(Mathf.Max(0f, leg.A * leg.A - along * along));
            var pole = Vector3.ProjectOnPlane(torso.up + root.TransformDirection(new Vector3(leg.Rest.x * .35f, 0, 0)), dir);
            if (pole.sqrMagnitude < .001f) pole = Vector3.ProjectOnPlane(root.right * Mathf.Sign(leg.Rest.x), dir);
            pole.Normalize();
            var knee = hip + dir * along + pole * rise;
            leg.Upper.SetPositionAndRotation(hip, Bone(knee - hip, pole));
            leg.Lower.SetPositionAndRotation(knee, Bone(foot - knee, pole));
        }

        // Turns a mesh that points up the y axis along a bone.
        static Quaternion Bone(Vector3 along, Vector3 hint) => Quaternion.LookRotation(along, hint) * Quaternion.Euler(90f, 0f, 0f);

        static void Shape(int i, out Vector3 hip, out Vector3 knee, out Vector3 toe)
        {
            float s = i%2==0 ? -1 : 1, spread = 1.5f-i/2;
            float width = 1f - .131f*spread*spread;
            hip = new Vector3(s*.18f,.43f,spread*.12f);
            knee = new Vector3(s*.82f*width,.99f-.065f*Mathf.Abs(spread),spread*.46f);
            toe = new Vector3(s*1.14f*width,.012f,spread*.69f);
        }

        // The eyes are their own meshes: they shine through the cave fog that hides the rest of the spider.
        void Eyes()
        {
            if (!eyeMaterial) eyeMaterial = new Material(Resources.Load<Shader>("SpiderEyes"));
            if (!glowMaterial) glowMaterial = new Material(Resources.Load<Shader>("SpiderGlow"));
            if (!eyeMesh) eyeMesh = BuildEyes();
            if (!glowMesh) glowMesh = BuildGlow();
            Piece("Eyes", eyeMesh, eyeMaterial);
            halo = Piece("Eye glow", glowMesh, glowMaterial);
        }

        GameObject Piece(string name, Mesh mesh, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(torso,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            return go;
        }

        static Mesh BuildEyes()
        {
            var b = new BoxMesh();
            void Eye(int rgb,float x,float y,float z,float w,float h,float d)
            {
                var c = new Vector3(x,y,z);
                var r = new Vector3(w,h,d)*.5f;
                b.Add(c-r,c+r,new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255),false);
            }
            for (int s=-1;s<=1;s+=2)
            {
                Eye(0xff3527,s*.073f,.46f,.61f,.113f,.102f,.04f);
                Eye(0xffad6a,s*.06f,.482f,.633f,.04f,.036f,.012f);
                Eye(0xff3624,s*.193f,.51f,.61f,.056f,.062f,.035f);
                Eye(0xff5836,s*.236f,.42f,.61f,.04f,.044f,.03f);
            }
            return b.ToMesh("Spider eyes");
        }

        static Mesh BuildGlow()
        {
            var vertices = new Vector3[8];
            var corners = new Vector2[8];
            var triangles = new int[12];
            for (int eye=0;eye<2;eye++)
            {
                var at = new Vector3(eye == 0 ? -.105f : .105f, .47f, .635f);
                for (int k=0;k<4;k++)
                {
                    vertices[eye*4+k] = at;
                    corners[eye*4+k] = new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1);
                }
                int v = eye*4;
                new[]{v,v+2,v+1, v,v+3,v+2}.CopyTo(triangles,eye*6);
            }
            var m = new Mesh { name = "Spider eye glow", vertices = vertices, uv = corners, triangles = triangles };
            m.bounds = new Bounds(new Vector3(0,.47f,.635f), Vector3.one*1.2f); // the shader spreads the corners out
            return m;
        }

        Transform Part(Transform parent, string name, int index)
        {
            int row = web ? 1 : scout ? 2 : 0;
            if (!meshes[row,index]) meshes[row,index] = Build(index, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[row,index];
            go.AddComponent<MeshRenderer>().sharedMaterial = SpiderMesh.Material;
            return go.transform;
        }

        Mesh Build(int index, string name)
        {
            var b = new SpiderMesh();
            // The hunting spider is sandy brown with amber marks: easy to tell from the dark red-marked one.
            int shell = web ? 0x126059 : scout ? 0x76552f : 0x392e3c, dark = web ? 0x0b3436 : scout ? 0x40301f : 0x211c28;
            int edge = web ? 0x369682 : scout ? 0xb59255 : 0x75505a, mark = web ? 0x94dabc : scout ? 0xf2b53a : 0xd2523a;
            void Box(int rgb,float x,float y,float z,float w,float h,float d,bool shade=true)
            {
                var c = new Vector3(x,y,z);
                var r = new Vector3(w,h,d)*.5f;
                b.Add(c-r,c+r,rgb,shade,!shade);   // the unshaded ones are the eyes: they glow
            }
            if (index == 0)
            {
                Box(dark,0,.42f,0,.52f,.37f,.55f);
                Box(shell,0,.53f,.04f,.47f,.27f,.47f);
                Box(shell,0,.44f,.38f,.58f,.39f,.39f);
                Box(dark,0,.43f,.57f,.53f,.26f,.06f);
                Box(edge,0,.64f,.37f,.43f,.055f,.31f);
                for (int s=-1;s<=1;s+=2)
                {
                    Box(dark,s*.146f,.302f,.608f,.105f,.147f,.105f);
                    Box(0xdbc69e,s*.135f,.211f,.65f,.067f,.135f,.067f);
                    Box(0xfde5ba,s*.105f,.15f,.65f,.056f,.045f,.053f);
                }
            }
            else if (index == 1)
            {
                float k = web ? 1.31f : 1;
                Box(shell,0,0,-.35f*k,.68f*k,.52f*k,.73f*k);
                Box(dark,0,-.217f*k,-.36f*k,.56f*k,.19f*k,.57f*k);
                Box(edge,0,.245f*k,-.36f*k,.55f*k,.09f*k,.57f*k);
                Box(dark,0,0,-.734f*k,.47f*k,.37f*k,.08f*k);
                for (int s=-1;s<=1;s+=2)
                for (int j=0;j<3;j++)
                {
                    float z = (-.2f-j*.16f)*k;
                    Box(shell,s*.15f*k,.294f*k,z,.23f*k,.02f*k,.09f*k);
                    Box(mark,s*.056f*k,.296f*k,z-.05f*k,.105f*k,.024f*k,.09f*k);
                    Box(j==1 ? mark : edge,s*.34f*k,.095f*k,z,.026f*k,.129f*k,.084f*k);
                }
            }
            else
            {
                // Legs point up the y axis from the hip or the knee; Solve turns them.
                Shape((index-2)%8, out var hip, out var knee, out var toe);
                float a = Vector3.Distance(hip,knee), d = Vector3.Distance(knee,toe);
                if (index < 10)
                {
                    Box(shell,0,a*.5f,0,.115f,a+.05f,.115f);
                    Box(edge,0,a*.82f,0,.123f,.067f,.123f);
                }
                else
                {
                    Box(dark,0,d*.32f,0,.099f,d*.68f,.099f);
                    Box(shell,0,d*.43f,0,.106f,.095f,.106f);
                    Box(dark,0,d*.82f,0,.058f,d*.36f,.058f);
                }
            }
            return b.ToMesh(name);
        }
    }
}
