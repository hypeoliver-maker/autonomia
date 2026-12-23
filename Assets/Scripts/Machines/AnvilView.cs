using UnityEngine;

namespace Autonomia
{
    // Only the metal on the face moves. The anvil itself stays in the chunk mesh.
    public sealed class AnvilView : MonoBehaviour
    {
        Material metal;
        Mesh mesh;
        ParticleSystem sparks;
        BlockEntity bench;
        Vector3 size;
        Color colour;
        float heat, punch;
        Color32[] shade, tint;

        internal static void Remove(BlockEntity e)
        {
            if (e.Workpiece == null) return;
            e.Workpiece.gameObject.SetActive(false);
            Destroy(e.Workpiece.gameObject);
            e.Workpiece = null;
        }

        internal static void Refresh(BlockEntity e)
        {
            var gm = GameManager.Instance;
            bool show = !e.Slots[0].IsEmpty && gm != null && gm.InGame &&
                (gm.Player.transform.position-e.Pos).sqrMagnitude < 48*48 &&
                VoxelWorld.Instance.IsLoaded(e.Pos.x/Chunk.S,e.Pos.z/Chunk.S);
            if (!show)
            {
                Remove(e);
                return;
            }
            if (e.Workpiece != null) return;
            e.Workpiece = new GameObject("Anvil workpiece").AddComponent<AnvilView>();
            e.Workpiece.Build(e);
        }

        void Build(BlockEntity e)
        {
            bench = e;
            transform.SetParent(Machines.Instance.transform,false);
            transform.position = e.Pos + new Vector3(.43f,.94f,.5f);
            var shape = new BoxMesh();
            shape.Add(new Vector3(-.5f,0,-.5f),new Vector3(.5f,.69f,.5f),Color.white*.78f);
            shape.Add(new Vector3(-.46f,.69f,-.45f),new Vector3(.46f,1,.45f),Color.white);
            mesh = shape.ToMesh("Worked metal");
            mesh.MarkDynamic();
            shade = mesh.colors32;
            tint = new Color32[shade.Length];
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = metal = BoxMesh.WhiteMaterial();
            SetShape();
            Paint();
        }

        void SetShape()
        {
            ushort id = bench.Slots[0].id;
            float t = Anvil.Ingot(id) != ItemId.None ? 1f : bench.Progress/Anvil.Blows;
            size = Vector3.Lerp(new Vector3(.33f,.112f,.16f),new Vector3(.41f,.028f,.35f),t);
            colour = ItemInfo.Colour(id);
        }

        /// <summary>How many strikes have been shown in this game (tests).</summary>
        public static int Shown;

        internal void Hit(bool finished)
        {
            Shown++;
            SetShape();
            heat = finished ? 1f : .85f;
            punch = 1;
            Paint();
            if (sparks == null)
            {
                var go = new GameObject("Forge sparks");
                go.transform.SetParent(transform,false);
                sparks = go.AddComponent<ParticleSystem>();
                sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sparks.main;
                main.loop=false; main.playOnAwake=false; main.maxParticles=48;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.scalingMode=ParticleSystemScalingMode.Shape;
                main.gravityModifier=1.35f;
                var emission=sparks.emission; emission.enabled=false;
                var shrink = sparks.sizeOverLifetime;
                shrink.enabled=true;
                shrink.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
                var renderer=go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=new Material(Shader.Find("Sprites/Default"));
                renderer.renderMode=ParticleSystemRenderMode.Stretch;
                renderer.lengthScale=1.6f;
                renderer.velocityScale=.026f;
            }
            for (int i=0;i<(finished?26:14);i++)
            {
                if (Random.value>GameSettings.Particles) continue;
                var radial=Random.insideUnitCircle.normalized;
                var v=new Vector3(radial.x,Random.Range(.24f,1.05f),radial.y)*Random.Range(1.3f,3.1f);
                sparks.Emit(new ParticleSystem.EmitParams {
                    position=transform.position+Vector3.up*(size.y+.015f)+new Vector3(radial.x,0,radial.y)*.055f, velocity=v,
                    startColor=Color.Lerp(new Color(1,.32f,.04f),new Color(1,.97f,.54f),Random.value),
                    startLifetime=Random.Range(.12f,.33f),startSize=Random.Range(.016f,.038f)
                },1);
            }
        }

        void Update()
        {
            if (heat <= 0 || Time.deltaTime <= 0) return;
            punch = Mathf.MoveTowards(punch,0,Time.deltaTime*9);
            heat = Mathf.MoveTowards(heat,0,Time.deltaTime*1.65f);
            Paint();
        }

        void Paint()
        {
            float squash = .28f*punch;
            transform.localScale = Vector3.Scale(size,new Vector3(1+squash*.35f,1-squash,1+squash*.35f));
            Color hot = Color.Lerp(new Color(1,.35f,.07f),new Color(1,.95f,.6f),punch);
            Color face = Color.Lerp(colour,hot,heat);
            for (int i=0;i<tint.Length;i++)
            {
                tint[i] = face * (shade[i].r/255f);
                tint[i].a = (byte)(255*(1-heat));
            }
            mesh.colors32 = tint;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (metal != null) { Destroy(metal.mainTexture); Destroy(metal); }
            if (sparks != null) Destroy(sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial);
        }
    }
}
