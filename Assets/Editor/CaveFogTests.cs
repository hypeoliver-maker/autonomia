using UnityEngine;
using System.IO;

namespace Autonomia.EditorTools
{
    // Batch-only preview. Use a graphics device, not -nographics.
    public static class CaveFogTests
    {
        public static void Run()
        {
            var w = new GameObject("Test").AddComponent<VoxelWorld>();
            var m = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(true) };
            w.Init(12345,m);
            var positions = new Vector4[16];
            var colours = new Vector4[16];
            for (int j=0; j<3; j++)
            {
                var chunk = w.GetChunk(200,200+j);
                for (int y=394; y<=406; y++)
                for (int z=0; z<20; z++)
                for (int x=3; x<=17; x++)
                {
                    int d = j*20+z;
                    int width = d%12 < 3 ? 3 : 5;
                    bool wall = Mathf.Abs(x-10)>=width || y<399 || y>403 || d>54;
                    var b = wall ? (y==400 && d%6<2 ? BlockType.IronOre : BlockType.SoftStone) : BlockType.Air;
                    if (x==8 && y==399 && d%10==7)
                    {
                        b=BlockType.Torch;
                        positions[d/10]=new Vector4(4008.5f,399.7f,4000.5f+d,10);
                        colours[d/10]=new Vector4(1.5f,0.87f,0.36f,0);
                    }
                    chunk.Blocks[Chunk.Index(x,y,z)]=(byte)b;
                }
                chunk.UpdateOpenSlices();
            }
            for (int j=0; j<3; j++)
            {
                var go = new GameObject("Tunnel");
                go.transform.position=new Vector3(4000,0,4000+j*20);
                go.AddComponent<MeshFilter>().sharedMesh=ChunkMesher.Build(w.GetChunk(200,200+j),w,390,410);
                go.AddComponent<MeshRenderer>().sharedMaterials=new[]{m,m};
            }
            var cam = new GameObject("View").AddComponent<Camera>();
            cam.transform.position=new Vector3(4010.5f,400.62f,4002.5f);
            cam.targetTexture=new RenderTexture(720,405,24);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=Color.black;
            if (CaveFog.Shelter(w,cam.transform.position)!=1 || CaveFog.Shelter(w,cam.transform.position+Vector3.up*230)!=0)
                throw new System.Exception("Underground or surface detection failed");
            float a=0;
            for (int i=0;i<91;i++) a=CaveFog.Fade(a,1,1f/60);
            if (a!=1) throw new System.Exception("Entry");
            for (int i=0;i<91;i++) a=CaveFog.Fade(a,0,1f/60);
            if (a!=0) throw new System.Exception("Exit");
            Shader.SetGlobalVectorArray("_PtPos",positions);
            Shader.SetGlobalVectorArray("_PtCol",colours);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            var img=new Texture2D(720,405,TextureFormat.RGB24,false);
            Color near = default, distant = default;
            for (int i=0;i<4;i++)
            {
                Shader.SetGlobalFloat("_PtCount",i==3 ? 0 : 6);
                RenderSettings.fogColor=Color.gray;
                RenderSettings.fogStartDistance=88;
                RenderSettings.fogEndDistance=155;
                CaveFog.Blend(Mathf.Min(1,i*0.5f));
                cam.Render();
                RenderTexture.active=cam.targetTexture;
                img.ReadPixels(new Rect(0,0,720,405),0,0);
                img.Apply();
                var close = img.GetPixel(218,120);
                var far = Color.black;
                for (int x=337;x<=348;x++)
                for (int y=183;y<=200;y++)
                    if (img.GetPixel(x,y).r > far.r) far=img.GetPixel(x,y);
                Debug.Log($"FOG FRAME {i} near {close.r:F3} far {far.r:F3}");
                if (i==0) { near = close; distant = far; }
                if (i==2 && (Mathf.Abs(near.r-close.r)>0.01f || far.r >= distant.r))
                    throw new System.Exception("Near or distant visibility changed unexpectedly");
                File.WriteAllBytes(Path.Combine(Application.dataPath,"../fog"+i+".png"),img.EncodeToPNG());
            }
            Debug.Log("CAVE FOG PASS");
        }
    }
}
