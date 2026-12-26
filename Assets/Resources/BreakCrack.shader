Shader "Autonomia/BreakCrack"
{
    // The cracks drawn over a block while it is being broken: an unlit texture whose alpha says
    // where the cracks are. Pulled slightly towards the camera so it never flickers with the block.
    Properties
    {
        _MainTex ("Cracks", 2D) = "white" {}
        _Rim ("Light edge of a crack: colour and strength (bark splits down to the pale wood)", Vector) = (0.88, 0.88, 0.88, 0.21)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Progress;
            float4 _Rim;
            float _NightDim;   // 0 = day, 1 = deep night

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 mask = tex2D(_MainTex, i.uv);
                float reveal = smoothstep(mask.r, mask.r + 0.055, _Progress + 0.055);
                float3 rim = _Rim.rgb * (_Rim.a > 0.3 ? lerp(1.0, 0.16, _NightDim) : 1.0);
                float3 shade = lerp(float3(0.035, 0.035, 0.035), rim, mask.g);
                float strength = lerp(0.72 + 0.19 * _Progress, _Rim.a, mask.g);
                return fixed4(shade, mask.a * reveal * strength);
            }
            ENDCG
        }
    }
}
