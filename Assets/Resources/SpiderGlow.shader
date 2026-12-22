Shader "Autonomia/SpiderGlow"
{
    // The soft red glow around a spider's eyes in the cave fog: without it two small eyes are lost at a distance.
    // Each quad has all four corners at the eye; the corner (uv) is pushed out towards the camera here.
    // Rock still hides it, and it goes out when the spider looks away.
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _CaveFog;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half strength : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                // The same drawing apart as the eyes themselves (SpiderEyes.shader).
                float range = distance(mul(unity_ObjectToWorld, v.vertex).xyz, _WorldSpaceCameraPos);
                v.vertex.x += sign(v.vertex.x) * max(0.0, range - 10.0) * 0.006 * _CaveFog;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 toCamera = _WorldSpaceCameraPos - world;
                float d = max(length(toCamera), 0.001);
                float3 forward = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, 1)));
                float facing = saturate(dot(forward, toCamera / d) * 1.6 + 0.15);
                o.strength = _CaveFog * facing * lerp(0.28, 1.0, saturate((d - 4.0) / 16.0));

                float radius = 0.08 + d * 0.0055; // grows a little with distance, so far eyes can still be seen
                float3 view = UnityObjectToViewPos(v.vertex);
                view.xy += v.uv * radius * (o.strength > 0.001 ? 1.0 : 0.0);
                view.z += min(0.3, d * 0.5); // towards the camera, so the spider's own head does not cut the glow
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float a = saturate(1.0 - length(i.uv));
                a = a * sqrt(a) * i.strength;
                return fixed4(float3(1.0, 0.16, 0.09) * a * 1.35, 0);
            }
            ENDCG
        }
    }
}
