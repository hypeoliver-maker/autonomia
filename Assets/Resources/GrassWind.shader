Shader "Autonomia/GrassWind"
{
    // The living grass on the grass blocks (Nature/GrassField.cs): small painted tufts, cut out, bending with the wind.
    // Vertex: colour = the ground's own tint, its alpha = how much sky gets there (0 deep under the ground), uv = picture, uv2 = (height over the ground, own number).
    Properties { _MainTex ("Tufts", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "VoxelLights.cginc"
    #include "CaveFog.cginc"
    #include "Look.cginc"
    sampler2D _MainTex;
    float _NightDim;
    float4 _GrassAt; // xyz = the eye, w = how far the grass goes: it shrinks away before the end
    struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; fixed4 color : COLOR; };
    float4 Bend(appdata v)
    {
        float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
        float far = length(w.xz - _GrassAt.xz) / max(_GrassAt.w, 1.0);
        float keep = saturate((1.0 - far) * 5.0 - v.uv2.y * 1.2);
        float h = v.uv2.x;
        w.y -= h * (1.0 - keep);
        h *= keep;
        w += WindBend(w, h, v.uv2.y);
        return float4(w, 1);
    }
    ENDCG
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 rel : TEXCOORD2; float2 tip : TEXCOORD3; UNITY_FOG_COORDS(1) SHADOW_COORDS(4) };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float4 w = Bend(v);
                o.pos = mul(UNITY_MATRIX_VP, w);
                o.uv = v.uv; o.color = v.color;
                o.rel = w.xyz - _WorldSpaceCameraPos;
                o.tip = float2(saturate(v.uv2.x * 1.6), WindGust(w.xyz) * _Wind.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - 0.5);
                float3 c = tex.rgb * i.color.rgb;
                c *= 1.0 + i.tip.x * i.tip.y * 0.22;      // a gust shows as a light wave running over the field
                float3 base = c;
                c *= lerp(float3(1, 1, 1), float3(0.11, 0.14, 0.27), _NightDim * i.color.a);
                if (_Look > 0.5)
                {
                    float day = i.color.a * saturate(_SunDir.y * 6.0 + 0.6), shadow = SHADOW_ATTENUATION(i);
                    c *= LookLight(float3(0, 1, 0), day, shadow, _NightDim);
                    // Sun behind the blades shines through them.
                    float through = pow(saturate(dot(normalize(i.rel), _SunDir.xyz)), 4.0) * i.tip.x * shadow * (1.0 - _NightDim) * day;
                    c += tex.rgb * _SunLight.rgb * float3(0.75, 0.85, 0.25) * through * 0.55 * _SunLight.a;
                }
                float deep = DeepAmount(i.rel);
                c *= lerp(1.0, DeepSee(i.rel, i.color.a), deep);
                if (_PtCount > 0.5) c = VoxelApplyPointLight(c, lerp(tex.rgb, base, i.color.a), VoxelPointLight(i.rel, float3(0, 1, 0)), lerp(0.10, 0.9, saturate(max(max(1.0 - i.color.a, _NightDim * i.color.a), deep))));
                fixed4 o = fixed4(c, 1);
                float3 clear = c;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, o, fixed4(LookFogColour(i.rel, unity_FogColor.rgb), 1));
                o.rgb = lerp(o.rgb, clear, deep);
                o.rgb = ApplyCaveFog(o.rgb, i.rel, i.pos.xy, 0);
                o.a = 1;
                return o;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_shadowcaster
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos = UnityApplyLinearShadowBias(mul(UNITY_MATRIX_VP, Bend(v))); o.uv = v.uv; return o; }
            fixed4 frag(v2f i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - 0.5); return 0; }
            ENDCG
        }
    }
}
