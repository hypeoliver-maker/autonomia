Shader "Autonomia/Figure"
{
    // Players (Assets/Scripts/Character/): a painted picture on boxes, with holes where it is see-through.
    // _Studio 1 = the character screen: an even light from the front, no night, fog, torches or shadows.
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Studio ("On the character screen", Float) = 0
        _Sky ("How much sky reaches this figure", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "VoxelLights.cginc"
            #include "CaveFog.cginc"
            #include "AutoLight.cginc"
            #include "Look.cginc"

            sampler2D _MainTex;
            float _NightDim, _Studio, _Sky;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                centroid float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                float3 wpos : TEXCOORD2;
                float3 n : TEXCOORD3;
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.n = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - 0.5);
                float3 n = normalize(i.n);
                fixed4 c = tex;
                if (_Studio > 0.5)
                {
                    // A soft key light from the upper left, a cool fill from the right and a thin bright rim from behind.
                    float3 toEye = normalize(-i.wpos);
                    float key = saturate(dot(n, normalize(float3(-0.45, 0.62, 0.64))));
                    float fill = saturate(dot(n, normalize(float3(0.85, 0.10, 0.45))));
                    float rim = pow(1.0 - saturate(dot(n, toEye)), 3.0) * saturate(n.y * 0.5 + 0.6);
                    c.rgb *= 0.50 + float3(1.0, 0.95, 0.87) * key * 0.66 + float3(0.55, 0.70, 0.90) * fill * 0.22;
                    c.rgb += float3(0.35, 0.55, 0.65) * rim * 0.16;
                    c.a = 1;
                    return c;
                }
                float shade = 0.80 + 0.20 * n.y + 0.06 * abs(n.x);
                c.rgb *= shade;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim * _Sky);
                if (_Look > 0.5) c.rgb *= LookLight(n, _Sky * saturate(_SunDir.y * 6.0 + 0.6), SHADOW_ATTENUATION(i), _NightDim);
                float deep = DeepAmount(i.wpos);
                c.rgb *= lerp(1.0, DeepSee(i.wpos, 1.0), deep);
                if (_PtCount > 0.5)
                {
                    float dark = saturate(max(max(1.0 - _Sky, _NightDim * _Sky), deep));
                    c.rgb = VoxelApplyPointLight(c.rgb, tex.rgb, VoxelPointLight(i.wpos, n), lerp(0.10, 0.9, dark));
                }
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
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityApplyLinearShadowBias(UnityObjectToClipPos(v.vertex)); o.uv = v.texcoord.xy; return o; }
            fixed4 frag(v2f i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - 0.5); return 0; }
            ENDCG
        }
    }
}
