Shader "Autonomia/BreakCrack"
{
    // The cracks drawn over a block while it is being broken: an unlit texture whose alpha says
    // where the cracks are. Pulled slightly towards the camera so it never flickers with the block.
    Properties
    {
        _MainTex ("Cracks", 2D) = "white" {}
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
                float shade = lerp(0.035, 0.88, mask.g);
                float strength = lerp(0.72 + 0.19 * _Progress, 0.21, mask.g);
                return fixed4(shade, shade, shade, mask.a * reveal * strength);
            }
            ENDCG
        }
    }
}
