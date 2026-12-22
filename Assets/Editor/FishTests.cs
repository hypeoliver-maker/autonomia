using UnityEngine;
using System.IO;

namespace Autonomia.EditorTools
{
    public static class FishTests
    {
        static void Check(bool ok,string label)
        {
            if (!ok) throw new System.Exception("Fish check failed: "+label);
        }

        public static void Run()
        {
            Random.InitState(42);
            var w=new GameObject("Fish test").AddComponent<VoxelWorld>();
            w.Init(12345,null);
            bool lake=false,pond=false;
            for(int x=25;x<9980 && !(lake && pond);x+=23)
            for(int z=25;z<9980 && !(lake && pond);z+=23)
            {
                var c=w.Generator.Sample(x,z);
                bool high=c.Water>WorldGenerator.WaterLevel;
                if(c.Water<=c.Ground || (high?pond:lake) || w.Generator.RiverDistance(x,z)<.013f || x%Chunk.S==Chunk.S-1 || z%Chunk.S==Chunk.S-1) continue;
                w.GetChunk(x/Chunk.S,z/Chunk.S);
                if(!PondFish.Spot(w,x,z,out var p)) continue;
                var a=WildAnimal.Spawn(new WildlifeGroup(false,false),p,fish:true);
                a.transform.rotation=Quaternion.identity;
                Check(a.RayHit(p+Vector3.forward,Vector3.back)>0,"hit");
                Check(a.Health==2*Combat.WeaponDamage(0) && a.Health<=Combat.WeaponDamage((ushort)ItemId.FlintKnife),"damage");
                a.Hurt(Combat.WeaponDamage(0));
                Check(a.Health==2,"first punch");
                if(!lake && !pond) Preview(p);
                float distance=0;
                for(int i=0;i<600;i++)
                {
                    var before=a.transform.position;
                    Check(a.Fish.Swim(w,1f/30),"water");
                    distance+=Vector3.Distance(before,a.transform.position);
                }
                Check(distance>1,"movement");
                Debug.Log($"Fish swim {distance} at {p}");
                Object.DestroyImmediate(a.gameObject);
                if(high) pond=true; else lake=true;
            }
            Check(lake && pond,"lake and pond");
            ushort raw=(ushort)ItemId.RawFish, cooked=(ushort)ItemId.CookedFish;
            Check(Recipes.SmeltFor(raw).Output==cooked && ItemInfo.Food(raw)>0 && ItemInfo.Food(cooked)>ItemInfo.Food(raw),"food");
            Object.DestroyImmediate(w.gameObject);
        }

        static void Preview(Vector3 p)
        {
            var cam=new GameObject("Preview").AddComponent<Camera>();
            cam.transform.position=p+new Vector3(2,.8f,1);
            cam.transform.LookAt(p);
            cam.orthographic=true;
            cam.orthographicSize=.45f;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.07f,.2f,.25f);
            var old=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(640,360,24);
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            var img=new Texture2D(640,360,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,640,360),0,0);
            img.Apply();
            File.WriteAllBytes(Path.Combine(Application.dataPath,"../copperfin.png"),img.EncodeToPNG());
            RenderTexture.active=old;
            cam.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(img);
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
