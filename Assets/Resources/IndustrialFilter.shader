Shader "Hidden/Autonomia/IndustrialFilter"
{
    // Full-screen filter for the game camera (Scripts/Rendering/IndustrialFilter.cs).
    // A grey, gritty industrial mood: less colour, a little more contrast, cold shadows and warm
    // highlights, fewer colour steps (with a fixed dither so it does not band), film grain and a
    // dark vignette. Runs on a lower-resolution copy of the screen, so the pixels come out chunky.
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;   // set by Unity: x,y = 1/size, z,w = size in pixels
            float _Saturation;           // 1 = original colour, 0 = grey
            float _Contrast;             // 1 = unchanged
            float _Levels;               // colour steps per channel; 0 = no posterize
            float _Grain;                // film grain strength
            float _GrainSeed;            // changes a few times a second
            float _Vignette;             // how dark the corners get
            float4 _ShadowTint;          // multiplied into the darks
            float4 _HighlightTint;       // multiplied into the lights

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // 4x4 ordered dither, -0.5..0.5: a fixed pattern, so still images do not shimmer.
            float Bayer(float2 p)
            {
                int2 q = int2(fmod(p, 4.0));
                int i = q.x + q.y * 4;
                static const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                return m[i] / 16.0 - 0.5;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c = LinearToGammaSpace(c);
            #endif
                float2 px = floor(i.uv * _MainTex_TexelSize.zw);

                // Wash the colour out a bit and push the contrast.
                float l = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                c = (c - 0.5) * _Contrast + 0.5;

                // Cold shadows, warm (sodium-lamp) highlights.
                c *= lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(l * 1.5));

                // Film grain, stronger in the darks.
                c += (Hash(px + _GrainSeed) - 0.5) * _Grain * (1.2 - l);

                // Fewer colour steps, dithered.
                if (_Levels > 1.0)
                    c = floor(c * _Levels + 0.5 + Bayer(px) * 0.9) / _Levels;

                // Vignette.
                float2 v = i.uv - 0.5;
                c *= saturate(1.0 - dot(v, v) * _Vignette * 2.0);

                c = saturate(c);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c = GammaToLinearSpace(c);
            #endif
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
