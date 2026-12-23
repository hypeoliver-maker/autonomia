using UnityEngine;

namespace Autonomia
{
    public enum SpiderCry : byte { Hiss, Screech, Death }

    /// <summary>The spiders' voices, made in code: a short hiss, the screech that wakes the nest, and a dying rattle.</summary>
    static class SpiderSound
    {
        const int Rate = 22050;
        static readonly AudioClip[] clips = new AudioClip[3];
        static float quietUntil;

        public static void Play(SpiderCry cry, Vector3 at)
        {
            if (GameSettings.Volume(SoundGroup.Creatures) <= 0f) return;
            // A whole swarm hissing at once is only noise.
            if (cry == SpiderCry.Hiss) { if (Time.time < quietUntil && quietUntil - Time.time < 1f) return; quietUntil = Time.time + .18f; }
            int i = (int)cry;
            if (clips[i] == null) clips[i] = Make(cry);
            var go = new GameObject("Spider voice");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clips[i];
            s.volume = GameSettings.Volume(SoundGroup.Creatures) * (cry == SpiderCry.Screech ? .75f : .5f);
            s.pitch = Random.Range(.88f, 1.14f);
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = cry == SpiderCry.Screech ? 42f : 24f;
            s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clips[i].length / s.pitch + .1f);
        }

        static AudioClip Make(SpiderCry cry)
        {
            float length = cry == SpiderCry.Hiss ? .32f : cry == SpiderCry.Screech ? .8f : .6f;
            var data = new float[(int)(length * Rate)];
            var rng = new System.Random(7 + (int)cry);
            float low = 0f, last = 0f, phase = 0f, phase2 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, k = t / length;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                low += (noise - low) * .55f;
                float bright = low - last;            // the high part of the noise
                last = low;
                float v;
                if (cry == SpiderCry.Hiss) v = bright * .8f * Mathf.Sin(Mathf.PI * Mathf.Pow(k, .5f));
                else
                {
                    // Fast clicks (a chitter) over two rough tones that slide.
                    float chitter = Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * (cry == SpiderCry.Screech ? 31f : Mathf.Lerp(28f, 9f, k)) * t), 3f);
                    float tone = cry == SpiderCry.Screech ? Mathf.Lerp(1500f, 2350f, Mathf.Sin(Mathf.PI * k)) : Mathf.Lerp(1300f, 420f, k);
                    phase += tone / Rate;
                    phase2 += tone * 1.37f / Rate;
                    float voice = (phase % 1f * 2f - 1f) * .28f + Mathf.Sin(2f * Mathf.PI * phase2) * .22f;
                    float body = Mathf.Min(1f, k * 14f) * Mathf.Pow(1f - k, cry == SpiderCry.Screech ? .7f : 1.3f);
                    v = (voice + bright * .5f) * (.25f + .75f * chitter) * body;
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create("Spider " + cry, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>A dead spider for a few seconds: it lets go, lands on its back and curls up. Only looks; every game makes its own.</summary>
    sealed class SpiderCorpse : MonoBehaviour
    {
        SpiderModel model;
        Vector3 speed;
        float age;
        Quaternion from, to;
        bool down;

        public static void Drop(Vector3 at, Quaternion turn, SpiderKind kind, Vector3 push)
        {
            var c = new GameObject("Dead spider").AddComponent<SpiderCorpse>();
            c.transform.SetPositionAndRotation(at + turn * Vector3.up * .3f, turn);
            c.model = new SpiderModel(c.transform, kind);
            c.speed = push + Vector3.up * 2f;
            c.from = turn;
            var flat = Vector3.ProjectOnPlane(turn * Vector3.forward, Vector3.up);
            if (flat.sqrMagnitude < .01f) flat = Vector3.forward;
            c.to = Quaternion.LookRotation(-flat, Vector3.down);
            SpiderSound.Play(SpiderCry.Death, at);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            age += Time.deltaTime;
            if (gm == null || !gm.InGame || age > 5f) { Destroy(gameObject); return; }
            float dt = Mathf.Min(Time.deltaTime, .05f);
            transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, age * 2.6f));
            if (!down)
            {
                speed += Vector3.down * SpiderMover.Gravity * dt;
                var p = transform.position;
                var flat = p + new Vector3(speed.x, 0f, speed.z) * dt;
                if (SpiderGrid.Open(gm.World, SpiderGrid.CellOf(flat))) p = flat;
                float y = p.y + speed.y * dt;
                // On its back the shell, not the feet, is what lies on the floor.
                var below = SpiderGrid.CellOf(new Vector3(p.x, y - .72f, p.z));
                if (speed.y < 0f && !SpiderGrid.Open(gm.World, below) && age > .2f) { y = Mathf.Max(y, below.y + 1.72f); down = true; }
                p.y = y;
                transform.position = p;
            }
            // Sinks away at the end.
            else if (age > 4f) transform.position += Vector3.down * dt * .9f;
            model.Pose(null, 0f, false, true, true, dt);
        }
    }
}
