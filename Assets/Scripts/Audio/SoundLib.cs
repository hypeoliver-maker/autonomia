using UnityEngine;

namespace Autonomia
{
    public enum SfxMat { Stone, Wood, Dirt, Grass, Sand, Snow, Glass, Metal, Leaves, Water, SoftStone, Clay, Ore, Planks }
    public enum SfxKind { Step, Hit, Break, Place }

    /// <summary>One-off sounds that are not tied to a material.</summary>
    public enum SfxId
    {
        Pickup, Click, Eat, Hurt, Death, ToolBreak, Craft, Land, LandHard, Splash, Jump,
        TreeFall, GoblinHurt, GoblinDie, GoblinGrowl, ChickenCluck, ChickenHurt, Drink,
        WarriorLaugh, CrossbowSnicker, Forge, LandGrass, LandDirt, MachineComplete, Whoosh,
        Gather, Clink, Knock,   // a drop that came to you, the wrong tool on rock or wood, and a bare hand on it
    }

    /// <summary>Hit and break of stone, soft stone and planks, clink and knock: node Tools/MineSounds/render.js. Original effects from Tools/RenderEffects.py and the classic SoundLib (69d2ff2).
    /// Unity owns the clips. SoundManager caches the variants as it warms up.</summary>
    public static class SoundLib
    {
        public const int Variants = 4;
        public enum LoopKind { Furnace, Generator, Electric, Pump, Drill }

        static AudioClip Load(string path)
        {
            var clip = Resources.Load<AudioClip>("Sound/" + path);
            if (clip == null) Debug.LogError("Missing sound " + path);
            return clip;
        }

        public static AudioClip Make(SfxMat mat, SfxKind kind, int variant) => mat == SfxMat.Grass && kind == SfxKind.Step ? NatureSounds.GrassStep(variant) : mat == SfxMat.Planks && kind != SfxKind.Hit && kind != SfxKind.Break ? Make(SfxMat.Wood, kind, variant) : Load($"{mat}/{kind}{variant}");
        public static AudioClip Make(SfxId id, int variant) => id == SfxId.MachineComplete ? CompletionChime(variant) : id == SfxId.Whoosh ? Whoosh(variant) : id == SfxId.Gather ? Make(SfxId.Pickup, variant) : Load($"Events/{id}{variant}");

        // Air rushing past: soft noise that swells and falls (the dash, and the elite goblin's sword).
        static AudioClip Whoosh(int variant)
        {
            const int rate = 22050;
            var samples = new float[(int)(rate * 0.24f)];
            var random = new System.Random(71 + variant);
            float low = 0f, body = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length, swell = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f));
                float open = 0.08f + 0.22f * swell + 0.02f * variant;   // the filter opens as it passes
                low += open * ((float)random.NextDouble() * 2f - 1f - low);
                body += 0.05f * (low - body);
                samples[i] = (low - body) * swell * swell * 0.9f;
            }
            var clip = AudioClip.Create($"Whoosh{variant}", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static AudioClip CompletionChime(int variant)
        {
            const int rate = 44100;
            var samples = new float[(int)(rate * 0.62f)];
            for (int strike = 0; strike < 2; strike++)
            {
                int start = (int)(strike * 0.19f * rate);
                float frequency = (strike == 0 ? 1050f : 1320f) * (1f + 0.012f * variant);
                for (int i = start; i < samples.Length; i++)
                {
                    float t = (i-start)/(float)rate;
                    float envelope = Mathf.Min(1f, t/0.004f) * Mathf.Exp(-15f*t);
                    samples[i] += envelope * (0.32f*Mathf.Sin(2f*Mathf.PI*frequency*t) +
                        0.16f*Mathf.Sin(2f*Mathf.PI*frequency*2.39f*t) + 0.05f*Mathf.Sin(2f*Mathf.PI*frequency*3.71f*t));
                }
            }
            var clip = AudioClip.Create($"MachineComplete{variant}", samples.Length, 1, rate, false);
            clip.SetData(samples,0);
            return clip;
        }
        public static AudioClip MakeLoop(LoopKind kind) => Load($"Loops/{kind}");
        public static AudioClip Thunder(int variant) => Load($"Storm/Thunder{variant}");
        public static AudioClip Rain() => Load("Storm/Rain");
    }
}
