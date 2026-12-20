using UnityEngine;

namespace Autonomia
{
    public enum SfxMat { Stone, Wood, Dirt, Grass, Sand, Snow, Glass, Metal, Leaves, Water, SoftStone, Clay, Ore }
    public enum SfxKind { Step, Hit, Break, Place }

    /// <summary>One-off sounds that are not tied to a material.</summary>
    public enum SfxId
    {
        Pickup, Click, Eat, Hurt, Death, ToolBreak, Craft, Land, LandHard, Splash, Jump,
        TreeFall, GoblinHurt, GoblinDie, GoblinGrowl, ChickenCluck, ChickenHurt, Drink,
        WarriorLaugh, CrossbowSnicker, Forge, LandGrass, LandDirt,
    }

    /// <summary>Original effects from Tools/RenderEffects.py and the classic SoundLib (69d2ff2).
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

        public static AudioClip Make(SfxMat mat, SfxKind kind, int variant) => Load($"{mat}/{kind}{variant}");
        public static AudioClip Make(SfxId id, int variant) => Load($"Events/{id}{variant}");
        public static AudioClip MakeLoop(LoopKind kind) => Load($"Loops/{kind}");
        public static AudioClip Thunder(int variant) => Load($"Storm/Thunder{variant}");
        public static AudioClip Rain() => Load("Storm/Rain");
    }
}
