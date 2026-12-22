using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The fire goblins sit around. Not a block: it burns nothing, nobody bumps into it, and it is gone when they are. The
    /// host lights and puts out fires; joined games get copies (Net). It lights its surroundings (Lighting/LightSystem).
    /// </summary>
    public sealed class Campfire : MonoBehaviour
    {
        public static readonly List<Campfire> All = new List<Campfire>();
        public const float LightRadius = 9f;
        public static readonly Color LightColour = new Color(1f, .55f, .22f);

        public int NetId;
        readonly Transform[] flames = new Transform[3];
        float phase;

        public static Campfire Create(Vector3 feet, int netId = 0)
        {
            var f = new GameObject("Goblin campfire").AddComponent<Campfire>();
            f.transform.position = feet;
            f.NetId = netId;
            f.phase = feet.x * 1.7f + feet.z * 2.3f;
            f.Build();
            return f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Strength of its light now (it flickers).</summary>
        public float Glow => 1.35f * (1f + .1f * Mathf.Sin(Time.time * 11f + phase) + .06f * Mathf.Sin(Time.time * 23f + phase * 1.7f));

        public void PutOut()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        Transform Part(string label, SpiderMesh mesh, Vector3 at, float turn)
        {
            var t = new GameObject(label).transform;
            t.SetParent(transform, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, turn, 0f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(label);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = SpiderMesh.Material;
            return t;
        }

        void Build()
        {
            for (int i = 0; i < 6; i++)
            {
                var stone = new SpiderMesh();
                stone.Add(new Vector3(-.09f, 0f, -.07f), new Vector3(.09f, .1f + (i % 3) * .02f, .07f), i % 2 == 0 ? 0x77777a : 0x606064);
                float a = i * 60f * Mathf.Deg2Rad;
                Part("Stone", stone, new Vector3(Mathf.Sin(a) * .38f, 0f, Mathf.Cos(a) * .38f), i * 60f + 8f);
            }
            for (int i = 0; i < 3; i++)
            {
                var log = new SpiderMesh();
                log.Add(new Vector3(-.05f, .02f + i * .03f, -.3f), new Vector3(.05f, .12f + i * .03f, .3f), i == 1 ? 0x5a3a1e : 0x6b4626);
                Part("Log", log, Vector3.zero, i * 60f + 15f);
            }
            var big = new SpiderMesh();
            big.Add(new Vector3(-.13f, 0f, -.13f), new Vector3(.13f, .34f, .13f), 0xff7a1c, false, true);
            flames[0] = Part("Flame", big, new Vector3(0f, .1f, 0f), 20f);
            var mid = new SpiderMesh();
            mid.Add(new Vector3(-.085f, 0f, -.085f), new Vector3(.085f, .5f, .085f), 0xffa52e, false, true);
            flames[1] = Part("Flame", mid, new Vector3(.03f, .1f, -.02f), 50f);
            var tip = new SpiderMesh();
            tip.Add(new Vector3(-.045f, 0f, -.045f), new Vector3(.045f, .66f, .045f), 0xffe07a, false, true);
            flames[2] = Part("Flame", tip, new Vector3(-.02f, .1f, .02f), 5f);
            Update();
        }

        void Update()
        {
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                float t = Time.time * (7f + i * 2.3f) + phase + i * 2f;
                flames[i].localScale = new Vector3(1f + .12f * Mathf.Sin(t * 1.3f), .8f + .28f * Mathf.Sin(t), 1f + .12f * Mathf.Cos(t * 1.1f));
                flames[i].localRotation = Quaternion.Euler(4f * Mathf.Sin(t * .7f), 20f * i + Time.time * 25f, 4f * Mathf.Cos(t * .8f));
            }
        }
    }
}
