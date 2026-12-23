using UnityEngine;

namespace Autonomia
{
    // One static mesh for the entire frame. Each moving assembly is a separate
    // mesh. Neither the frame nor the head occupies editable voxel cells.
    public sealed class QuarryRig : MonoBehaviour
    {
        static readonly Color Iron = new Color32(58,67,70,255), Steel = new Color32(141,150,145,255),
            Copper = new Color32(183,94,46,255), Edge = new Color32(235,152,70,255),
            Coal = new Color32(26,32,34,255), Warning = new Color32(232,176,49,255);

        internal static void PaintController(Color32[] pixels)
        {
            const int n = BlockAtlas.Size;
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
            {
                int a = Mathf.Min(x,31-x), b = Mathf.Min(y,31-y);
                Color c = b==0 || a==0 ? Coal : b==1 || a==1 ? Steel : Iron;
                if (a<5 && b>2) c = a==3 ? Edge : Copper;
                if (a==3 && (b==4 || b==11)) c = Coal;
                if (a>5 && y>=5 && y<=8) c = (x+y)%8 < 4 ? Warning : Coal;
                if (a>6 && y>=11 && y<26) c = a==7 || y==25 || y==11 ? Steel : Coal;
                if (y>=15 && y<=21 && Mathf.Abs(x-16)<= (y-14)/2)
                    c = (x+y)%3==0 ? Copper : Edge;
                if (y==22 && a>=11 || y==23 && a>=13) c = Steel;
                if (y==28 && a>=9) c = x<14 ? Edge : Coal;
                float light = .92f + .12f*BlockAtlas.Hash(x,y,64);
                pixels[(y*BlockInfo.TileCount+BlockInfo.QuarryTile)*n+x] =
                    new Color(c.r*light,c.g*light,c.b*light,1);
            }
        }

        Quarry quarry;
        Material metal, fracture;
        Transform bridge, motor, rod, head, damage;
        Vector3 tip;
        float rail;
        ParticleSystem dust;

        static void Box(BoxMesh mesh, float x,float y,float z,float w,float h,float d,Color c)
        {
            var centre = new Vector3(x,y,z);
            var extent = new Vector3(w,h,d)*.5f;
            mesh.Add(centre-extent,centre+extent,c);
        }

        Transform Part(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        public void Build(Quarry q)
        {
            quarry = q;
            var bounds = Quarry.Bounds(q.Origin,q.Forward);
            rail = Mathf.Max(q.Origin.y+6,q.StartY+3);
            transform.position = new Vector3(bounds.xMin,rail,bounds.yMin);
            metal = BoxMesh.WhiteMaterial();
            const int width = Quarry.Width;
            var frame = new BoxMesh();
            for (int i=0;i<4;i++)
            {
                float x=(i&1)==0 ? -.18f : width+.18f;
                float z=i<2 ? -.18f : width+.18f;
                int wx=Mathf.Clamp(bounds.xMin+Mathf.FloorToInt(x),0,WorldSettings.SizeBlocks-1);
                int wz=Mathf.Clamp(bounds.yMin+Mathf.FloorToInt(z),0,WorldSettings.SizeBlocks-1);
                var world = VoxelWorld.Instance;
                int foot = Mathf.Min(Chunk.H-1,(int)rail-2);
                // Rest on the actual terrain, including platforms built above ground.
                if (world.IsLoaded(wx/Chunk.S,wz/Chunk.S))
                {
                    while (foot > 0 && world.TryGetBlock(wx,foot-1,wz,out var b) && !BlockInfo.IsSolid(b)) foot--;
                }
                else foot = Mathf.Min(foot,world.Generator.Height(wx,wz)+1);
                float bottom = foot-rail;
                Box(frame,x,bottom+.2f,z,.74f,.48f,.74f,Iron);
                Box(frame,x,bottom+.08f,z,.8f,.08f,.8f,Steel);
                for (int j=-1;j<=1;j+=2)
                    Box(frame,x+j*.19f,bottom+.29f,z,.14f,.12f,.76f,Warning);
                for (int k=0;k<4;k++)
                    Box(frame,x+((k&1)==0?-.18f:.18f),bottom*.5f,z+(k<2?-.18f:.18f),.085f,1-bottom,.085f,Copper);
                for (float h=.19f;h>bottom+.35f;h-=Mathf.Max(.72f,-bottom/36))
                {
                    Box(frame,x,h,z,.46f,.085f,.46f,Edge);
                    Box(frame,x,h-.075f,z,.44f,.065f,.44f,Iron);
                }
                Box(frame,x,.44f,z,.56f,.2f,.56f,Iron);
                if (i>=2) continue;
                for (int j=0;j<2;j++)
                {
                    float y=j==0?-.22f:.25f;
                    Box(frame,x,y,width*.5f,.19f,.13f,width+.36f,j==0?Iron:Copper);
                    Box(frame,width*.5f,y,i==0?-.18f:width+.18f,width+.36f,.13f,.19f,j==0?Iron:Copper);
                }
                for (int j=0;j<width*2;j++)
                {
                    float pos=j*.5f+.25f;
                    Color c=j%4==0 ? Edge : Copper;
                    Box(frame,x,0,pos,.13f,.43f,.078f,c);
                    Box(frame,pos,0,i==0?-.18f:width+.18f,.078f,.43f,.13f,c);
                }
            }
            Part("Copper truss",frame.ToMesh("Quarry frame"),metal);
            var gantry = new BoxMesh();
            Box(gantry,width*.5f,0,0,width+.44f,.23f,.4f,Iron);
            for (int j=-1;j<=1;j+=2)
            {
                Box(gantry,width*.5f,.09f,.21f*j,width,.09f,.055f,Edge);
                Box(gantry,j<0?-.18f:width+.18f,0,0,.62f,.59f,.88f,Steel);
            }
            for (int i=0;i<width;i++) Box(gantry,i+.5f,.15f,0,.26f,.13f,.51f,Copper);
            bridge=Part("Gantry",gantry.ToMesh("Rails"),metal);
            var carriage=new BoxMesh();
            Box(carriage,0,0,0,1.22f,.72f,1.08f,Iron);
            Box(carriage,0,.41f,0,1,.23f,.85f,Copper);
            Box(carriage,0,-.39f,0,.92f,.16f,.92f,Steel);
            for (int i=-2;i<=2;i++)
            {
                Box(carriage,i*.21f,.54f,0,.1f,.06f,.65f,Coal);
                Box(carriage,i*.21f,-.1f,0,.13f,.17f,1.12f,Warning);
            }
            motor=Part("Winch",carriage.ToMesh("Winch"),metal);
            var shaft=new BoxMesh();
            Box(shaft,0,0,0,.17f,1,.17f,Steel);
            Box(shaft,.12f,0,0,.065f,1,.075f,Copper);
            rod=Part("Feed shaft",shaft.ToMesh("Feed shaft"),metal);
            var bit=new BoxMesh();
            Box(bit,0,.81f,0,.7f,.28f,.7f,Copper);
            Box(bit,0,.59f,0,.76f,.19f,.76f,Coal);
            for(int j=0;j<4;j++)
            {
                float size=.22f+j*.14f;
                Box(bit,0,j*.13f+.065f,0,size,.13f,size,j%2==0?Steel:Iron);
                Box(bit,size*.5f,j*.13f+.08f,0,.08f,.12f,.18f,Warning);
            }
            head=Part("Cutter",bit.ToMesh("Cutter"),metal);
            fracture=new Material(Resources.Load<Shader>("BreakCrack")) { mainTexture=BreakEffects.MakeCracks() };
            damage=Part("Fracture",BreakEffects.CrackCube(),fracture);
            damage.gameObject.SetActive(false);
            tip=q.Target+new Vector3(.5f,1,.5f);
            tip.y=q.Started && !q.Complete ? Mathf.Min(rail-1.6f,tip.y+.08f) : rail-2;
            var cloud=new GameObject("Rock dust");
            cloud.transform.SetParent(transform,false);
            dust=cloud.AddComponent<ParticleSystem>();
            dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dust.main;
            main.loop=false; main.playOnAwake=false; main.maxParticles=32;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=dust.emission; emission.enabled=false;
            cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial=new Material(Shader.Find("Sprites/Default"));
            Update();
        }

        public void Cut(Vector3Int p,BlockType type)
        {
            if (!isActiveAndEnabled || (GameManager.Instance.Player.transform.position-p).sqrMagnitude>40*40) return;
            Vector3 at=p+new Vector3(.5f,.85f,.5f);
            Sfx.Break(type,at);
            var fx=GameManager.Instance.Player.GetComponent<BreakEffects>();
            for(int i=0;i<4;i++) fx?.SpawnChip(at,Random.insideUnitSphere*1.6f+Vector3.up*2,type);
            Color tint=ItemInfo.Colour((ushort)type);
            tint.a=.32f;
            for(int i=0;i<7;i++) if(Random.value<=GameSettings.Particles)
                dust.Emit(new ParticleSystem.EmitParams { position=at, velocity=Vector3.up*.6f+Random.insideUnitSphere,
                    startColor=tint, startLifetime=.36f,startSize=Random.Range(.06f,.18f) },1);
        }

        void Update()
        {
            var gm=GameManager.Instance;
            if (gm==null || gm.Paused || !gm.InGame || quarry==null) return;
            var q=quarry;
            var cell=q.Target;
            bool cutting=q.Moving && q.TargetType!=BlockType.Air && !q.Complete;
            if (cutting)
            {
                Vector3 goal=cell+new Vector3(.5f,1.05f-.08f*q.Stroke/Quarry.Seconds,.5f);
                tip=Vector3.MoveTowards(tip,goal,Time.deltaTime*32);
                head.Rotate(0,Time.deltaTime*350,0);
            }
            else if(q.Complete) tip.y=Mathf.MoveTowards(tip.y,rail-2,Time.deltaTime*6);
            bool contact=cutting && (tip-(cell+new Vector3(.5f,1,.5f))).sqrMagnitude<.1f;
            damage.gameObject.SetActive(contact);
            if(contact)
            {
                damage.position=cell;
                fracture.SetFloat("_Progress",q.Stroke/Quarry.Seconds);
            }
            bridge.position=new Vector3(transform.position.x,rail,tip.z);
            motor.position=new Vector3(tip.x,rail,tip.z);
            head.position=tip;
            float length=Mathf.Max(.1f,rail-tip.y-.8f);
            rod.localScale=new Vector3(1,length,1);
            rod.position=tip+Vector3.up*(.8f+length*.5f);
        }

        void OnDestroy()
        {
            foreach(var filter in GetComponentsInChildren<MeshFilter>(true)) Destroy(filter.sharedMesh);
            if(dust!=null) Destroy(dust.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            if(metal!=null) { Destroy(metal.mainTexture); Destroy(metal); }
            if(fracture!=null) { Destroy(fracture.mainTexture); Destroy(fracture); }
        }
    }
}
