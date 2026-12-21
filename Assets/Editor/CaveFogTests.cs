using UnityEngine;

namespace Autonomia.EditorTools
{
    // Rules of the cave fog, without graphics. The look is checked in the built game with -fogtest (CaveFogPlayTest.cs).
    public static class CaveFogTests
    {
        public static void Run()
        {
            Check(CaveFog.TierTwo(240, 150, 330) == 1f, "full fog in the regular stone");
            Check(CaveFog.TierTwo(331, 150, 330) == 0f && CaveFog.TierTwo(400, 150, 330) == 0f, "none in the soft stone");
            Check(CaveFog.TierTwo(149, 150, 330) == 0f && CaveFog.TierTwo(40, 150, 330) == 0f, "none in the hard stone");
            float half = CaveFog.TierTwo(328, 150, 330);
            Check(half > 0f && half < 1f, "soft border between the layers");
            float a = 0;
            for (int i = 0; i < 91; i++) a = CaveFog.Fade(a, 1, 1f / 60);
            Check(a == 1f, "fades in within 1.5 s");
            for (int i = 0; i < 91; i++) a = CaveFog.Fade(a, 0, 1f / 60);
            Check(a == 0f, "fades out within 1.5 s");
            foreach (var name in new[] { "VoxelUnlit", "VoxelWater", "FlatUnlit", "SkyUnlit", "SkyGradient", "SpiderEyes", "SpiderGlow", "CaveSprite" })
            {
                var shader = Resources.Load<Shader>(name);
                Check(shader != null && !UnityEditor.ShaderUtil.ShaderHasError(shader), "shader " + name + " compiles");
            }
            Debug.Log("CAVE FOG PASS");
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new System.Exception("[CaveFogTests] FAIL " + label);
            Debug.Log("[CaveFogTests] PASS " + label);
        }
    }
}
