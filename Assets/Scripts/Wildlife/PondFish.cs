using UnityEngine;

namespace Autonomia
{
    // A small freshwater perch. Host movement stays in loaded water cells.
    public sealed class PondFish
    {
        static Mesh bodyMesh, tailMesh;
        static Material scales;
        readonly Transform root, tail;
        float phase, change, yaw, drift;
        /// <summary>Its school wants it this way (FishSchools.cs). Without one it wanders.</summary>
        internal Vector3? Toward;

        public PondFish(Transform root)
        {
            this.root = root;
            phase = Random.value*6f;
            if (scales == null) scales = BoxMesh.Painted(Texture2D.whiteTexture);
            if (bodyMesh == null) Build();
            Part(root,bodyMesh);
            tail = Part(root,tailMesh);
            tail.localPosition = Vector3.back*.28f;
        }

        static Transform Part(Transform parent, Mesh mesh)
        {
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(parent,false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = scales;
            return obj.transform;
        }

        static void Build()
        {
            var m = new BoxMesh();
            void Box(int rgb,float x,float y,float z,float w,float h,float l)
            {
                var p = new Vector3(x,y,z)/32;
                var r = new Vector3(w,h,l)/64;
                m.Add(p-r,p+r,new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            }
            const int fin=0xE98B48, dark=0x214D55;
            Box(0x519A91,0,0,1,7,8,18);
            Box(dark,0,4,0,6,2,16);
            Box(0xE6D8AE,0,-4,2,6,2,15);
            Box(0x6EAB99,0,0,11,6,6,3);
            Box(0x357675,0,0,-9,4,5,4);
            Box(fin,0,6,-2,1,3,7);
            Box(0xB45A37,0,7,0,1.25f,2,3);
            foreach (int side in new[]{-1,1})
            {
                Box(0xF5C472,side*3.55f,1,7,0.5f,3,3);
                Box(0x101D2C,side*3.9f,1,7.3f,.5f,2,2);
                Box(fin,side*4,-2,1,2,2,5);
                Box(0xBA6139,side*5,-3,-1,1,2,3);
                for (int i=0;i<3;i++) Box(dark,side*3.55f,2,2-i*3,.4f,4-i,1);
            }
            bodyMesh=m.ToMesh("Copperfin");
            m=new BoxMesh();
            Box(dark,0,0,-2,2,4,5);
            foreach (int s in new[]{-1,1})
            {
                Box(fin,0,s*2,-5,1.5f,4,4);
                Box(0xF9B567,0,s*4,-7,1,3,2);
            }
            tailMesh=m.ToMesh("Forked tail");
        }

        public void Pose(float dt)
        {
            phase+=dt*8f;
            tail.localRotation=Quaternion.Euler(0,Mathf.Sin(phase)*26,0);
        }

        static bool Wet(VoxelWorld w, Vector3 p)
        {
            var c=Vector3Int.FloorToInt(p);
            return w.TryGetBlock(c.x,c.y,c.z,out var b) && b==BlockType.Water;
        }

        public bool Swim(VoxelWorld w,float dt)
        {
            var p=root.position;
            if (!Wet(w,p)) return false;
            Pose(dt);
            change-=dt;
            if (change<=0)
            {
                change=Random.Range(1.5f,4f);
                yaw=root.eulerAngles.y+Random.Range(-75f,75f);
                if (Toward is Vector3 to) { yaw=Mathf.Atan2(to.x-p.x,to.z-p.z)*Mathf.Rad2Deg+Random.Range(-35f,35f); change=Random.Range(1.2f,2.6f); }
                drift=Random.Range(-.15f,.15f);
                if (Toward is Vector3 up) drift=Mathf.Clamp((up.y-p.y)*.3f,-.25f,.25f);   // and up to where the way is, over the shallows
            }
            root.rotation=Quaternion.RotateTowards(root.rotation,Quaternion.Euler(0,yaw,0),120*dt);
            var next=p+(root.forward*.85f+Vector3.up*drift)*Mathf.Min(.1f,dt);
            if (!Wet(w,next+Vector3.up*.29f) || !Wet(w,next-Vector3.up*.22f))
            {
                next.y=p.y;
                drift=-drift;
            }
            if (!Wet(w,next+root.forward*.48f) || !Wet(w,next) ||
                !Wet(w,next+Vector3.up*.25f) || !Wet(w,next-Vector3.up*.2f))
            {
                if (Mathf.Abs(Mathf.DeltaAngle(yaw,root.eulerAngles.y))<85)
                { yaw=root.eulerAngles.y+155; change=2; }
            }
            else root.position=next;
            return true;
        }

        public static bool Spot(VoxelWorld w,int x,int z,out Vector3 p)
        {
            p=default;
            if ((uint)x>=WorldSettings.SizeBlocks || (uint)z>=WorldSettings.SizeBlocks ||
                !w.IsStreamed(x/Chunk.S,z/Chunk.S)) return false;
            var col=w.Generator.Sample(x,z);
            if (col.Water<=col.Ground || w.Generator.RiverDistance(x,z)<.013f) return false;
            p=new Vector3(x+.5f,col.Water+.42f,z+.5f);
            return Wet(w,p) && Wet(w,p+Vector3.right) && Wet(w,p+Vector3.forward);
        }
    }
}
