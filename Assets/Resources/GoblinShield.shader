Shader "Autonomia/GoblinShield"
{
    // The bubble round a goblin its wizard protects: clear in the middle, bright at the rim, in small squares like
    // everything else. It shines by itself, so you also see it at night and in caves.
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 ball : TEXCOORD0; float3 eye : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ball = vertex.xyz;
                o.eye = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 cell = floor(i.ball * 9.0);
                float3 n = normalize(UnityObjectToWorldNormal(normalize((cell + 0.5) / 9.0)));
                float rim = 1.0 - saturate(dot(n, normalize(i.eye)));
                float dice = frac(sin(dot(cell, float3(12.99, 78.23, 37.72))) * 43758.5);
                float shimmer = 0.5 + 0.5 * sin(_Time.y * 3.0 + dice * 6.283);
                float a = 0.10 + 0.70 * rim * rim + 0.10 * shimmer;
                float3 c = lerp(float3(0.38, 0.66, 1.0), float3(0.85, 0.97, 1.0), rim * rim * 0.7 + 0.25 * step(0.9, dice) * shimmer);
                return fixed4(c, saturate(a));
            }
            ENDCG
        }
    }
}
