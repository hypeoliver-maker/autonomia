Shader "Autonomia/FlatUnlit"
{
    // One flat colour with the same simple face shading as the voxel blocks (top bright, bottom dark,
    // sides in between). Used for chickens and other small models. Fog and night dimming match the world.
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "CaveFog.cginc"
            #include "AutoLight.cginc"
            #include "Look.cginc"

            fixed4 _Color;
            float _NightDim; // global, set by DayNightCycle

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half shade : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                float3 wpos : TEXCOORD2;
                float3 n : TEXCOORD3;
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 a = abs(n);
                half s = n.y > 0.5 ? 1.0 : (n.y < -0.5 ? 0.5 : (a.x > a.z ? 0.8 : 0.65));
                o.shade = s;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.n = n;
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = _Color;
                c.rgb *= i.shade;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim); // deep night: dark blue
                if (_Look > 0.5) c.rgb *= lerp(float3(1, 1, 1), LookLight(normalize(i.n), saturate(_SunDir.y * 6.0 + 0.6), SHADOW_ATTENUATION(i), _NightDim), _LookOut);
                float deep = DeepAmount(i.wpos);
                c.rgb *= lerp(1.0, DeepSee(i.wpos, 1.0), deep);
                float3 clear = c.rgb;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(LookFogColour(i.wpos, unity_FogColor.rgb), 1));
                c.rgb = lerp(c.rgb, clear, deep);
                c.rgb = ApplyCaveFog(c.rgb, i.wpos, i.pos.xy, 0);
                c.a = 1;
                return c;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityApplyLinearShadowBias(UnityObjectToClipPos(v)); }
            fixed4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
