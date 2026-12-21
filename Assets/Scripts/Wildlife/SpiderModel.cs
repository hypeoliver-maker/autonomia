using UnityEngine;

namespace Autonomia
{
    public enum SpiderKind : byte { None, Hunter, Weaver }

    // One cached mesh per moving part. The eight legs pivot in alternating sets of four.
    sealed class SpiderModel
    {
        static readonly Mesh[,] meshes = new Mesh[2,10];
        static Material material, eyeMaterial, glowMaterial;
        static Mesh eyeMesh, glowMesh;
        readonly Transform torso, abdomen;
        readonly Transform[] legs = new Transform[8];
        readonly bool web;
        float phase, weight;

        public SpiderModel(Transform root, bool weaver)
        {
            web = weaver;
            if (!material) material = BoxMesh.WhiteMaterial();
            torso = Part(root, "Carapace", 0);
            abdomen = Part(torso, "Abdomen", 1);
            abdomen.localPosition = new Vector3(0,.45f,-.12f);
            Eyes();
            for (int i = 0; i < 8; i++) legs[i] = Part(torso, "Leg " + i, i+2);
            torso.localScale = Vector3.one * (web ? .89f : 1f);
            Pose(0,0,0);
        }

        public void Pose(float distance, float attack, float dt)
        {
            phase = Mathf.Repeat(phase + distance * 4.4f, Mathf.PI*2);
            weight = Mathf.MoveTowards(weight, distance > 0 ? 1 : 0, dt*12);
            float strike = Mathf.Sin(Mathf.PI * attack);
            float bob = .022f * weight * Mathf.Sin(phase*2);
            torso.localPosition = new Vector3(0,bob,web ? 0 : .18f*strike);
            abdomen.localRotation = Quaternion.Euler(web ? 38 + 19*strike : 8 - 7*strike,0,0);
            for (int i = 0; i < 8; i++)
            {
                float t = phase + ((i + i/2) % 2)*Mathf.PI;
                float side = i%2 == 0 ? -1 : 1;
                legs[i].localRotation = Quaternion.Euler(0, side*13*weight*Mathf.Sin(t),
                    side*9*weight*Mathf.Max(0,Mathf.Cos(t)));
                legs[i].localPosition = Vector3.up * -bob;
            }
        }

        // The eyes are their own meshes: they shine through the cave fog that hides the rest of the spider.
        void Eyes()
        {
            if (!eyeMaterial) eyeMaterial = new Material(Resources.Load<Shader>("SpiderEyes"));
            if (!glowMaterial) glowMaterial = new Material(Resources.Load<Shader>("SpiderGlow"));
            if (!eyeMesh) eyeMesh = BuildEyes();
            if (!glowMesh) glowMesh = BuildGlow();
            Piece("Eyes", eyeMesh, eyeMaterial);
            Piece("Eye glow", glowMesh, glowMaterial);
        }

        void Piece(string name, Mesh mesh, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(torso,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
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
            int row = web ? 1 : 0;
            if (!meshes[row,index]) meshes[row,index] = Build(index, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[row,index];
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        Mesh Build(int index, string name)
        {
            var b = new BoxMesh();
            int shell = web ? 0x126059 : 0x392e3c, dark = web ? 0x0b3436 : 0x211c28;
            int edge = web ? 0x369682 : 0x75505a, mark = web ? 0x94dabc : 0xd2523a;
            void Box(int rgb,float x,float y,float z,float w,float h,float d,bool shade=true)
            {
                var c = new Vector3(x,y,z);
                var r = new Vector3(w,h,d)*.5f;
                b.Add(c-r,c+r,new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255),shade);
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
                int i = index-2;
                float s = i%2==0 ? -1 : 1, spread = 1.5f-i/2;
                float width = 1f - .131f*spread*spread;
                var hip = new Vector3(s*.18f,.43f,spread*.12f);
                var knee = new Vector3(s*.82f*width,.99f-.065f*Mathf.Abs(spread),spread*.46f);
                var toe = new Vector3(s*1.14f*width,.012f,spread*.69f);
                float a = Vector3.Distance(hip,knee), d = Vector3.Distance(knee,toe);
                Box(shell,0,a*.5f,0,.115f,a+.05f,.115f);
                Box(edge,0,a*.82f,0,.123f,.067f,.123f);
                Box(dark,0,d*.32f,0,.099f,d*.68f,.099f);
                Box(shell,0,d*.43f,0,.106f,.095f,.106f);
                Box(dark,0,d*.82f,0,.058f,d*.36f,.058f);
                var leg = b.ToMesh(name);
                var v = leg.vertices;
                var upper = Quaternion.FromToRotation(Vector3.up,knee-hip);
                var lower = Quaternion.FromToRotation(Vector3.up,toe-knee);
                for (int j=0;j<v.Length;j++) v[j] = j<48 ? hip+upper*v[j] : knee+lower*v[j];
                leg.vertices = v;
                leg.RecalculateBounds();
                return leg;
            }
            return b.ToMesh(name);
        }
    }
}
