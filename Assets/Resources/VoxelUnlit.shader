Shader "Autonomia/VoxelUnlit"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Sway ("Plants and leaves move in the wind (the world only)", Float) = 0
        _InFront ("Drawn in front of the world (your own hands)", Float) = 0
        _Painted ("Its colours are on its corners, not in the picture", Float) = 0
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
            #include "VoxelLights.cginc"
            #include "CaveFog.cginc"
            #include "AutoLight.cginc"
            #include "Look.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _NightDim; // global, set by DayNightCycle: 0 = day (also the default), 1 = deep night
            float _Sway;
            float _Painted;
            float _InFront;
            float4 _SwayTiles;   // xyz = leaf tiles, w = the flower head

            #include "BlockAtlas.cginc"
            #include "LookSway.cginc"
            #include "LiquidRise.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 rise : TEXCOORD1;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                // At a multisampled silhouette the pixel centre can lie outside this quad.
                // Keep point samples inside the covered face and its atlas region.
                centroid float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float3 wpos : TEXCOORD2;
                half haze : TEXCOORD3;
                UNITY_FOG_COORDS(1)
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                v.vertex = LiquidRise(Sway(v.vertex, v.uv), v.rise);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos; // camera-relative: precise derivatives
                // Compute depth haze once per vertex. Exclude bright emissive faces such as lava.
                #if defined(UNITY_REVERSED_Z)
                o.pos.z = lerp(o.pos.z, o.pos.w, _InFront);
                #else
                o.pos.z = lerp(o.pos.z, -o.pos.w, _InFront);
                #endif
                o.haze = saturate((o.pos.w - 8.0) / 42.0) * (1.0 - v.color.a) * saturate(2.0 - 2.0 * v.color.r);
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = AtlasColour(_MainTex, i.uv, _MainTex_TexelSize.zw);
                fixed4 c = tex * i.color;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim * i.color.a); // deep night: dark blue. Vertex alpha = how much sky reaches the face (0 in deep caves and on glowing blocks)
                float3 n = VoxelFaceNormal(i.wpos);
                // Gentle sun: faces turned to the sun get a warm touch, faces in the shade a cool, slightly darker one.
                // Only in daylight and only where the sky reaches (vertex alpha), so caves are untouched.
                float day = (1.0 - _NightDim) * i.color.a * saturate(_SunDir.y * 3.0 + 0.4);
                float sunAmt = saturate(dot(n, _SunDir.xyz));
                float3 sunTint = lerp(float3(0.88, 0.92, 1.0), float3(1.03, 1.0, 0.93), sunAmt);
                if (_Look > 0.5) c.rgb *= LookLight(n, i.color.a * saturate(_SunDir.y * 6.0 + 0.6), SHADOW_ATTENUATION(i), _NightDim);
                else c.rgb *= lerp(float3(1, 1, 1), sunTint, day);
                float glows = (1.0 - i.color.a) * saturate(i.color.r * 4.0 - 3.0); // lava, flames
                float deep = DeepAmount(i.wpos) * (1.0 - glows);
                c.rgb *= lerp(1.0, DeepSee(i.wpos, i.color.a), deep);
                if (_PtCount > 0.5)
                {
                    // Torch light adds warm colour on top of the dark: strong at night and in caves, faint in daylight.
                    float dark = saturate(max(max(1.0 - i.color.a, _NightDim * i.color.a), deep));
                    float3 lit = VoxelPointLight(i.wpos, n);
                    // A fire brings out the thing's own colour. Models without a picture have it on their corners (_Painted): the
                    // light would otherwise fall on plain white and turn a green goblin pale. On blocks the corners hold shade only.
                    float3 own = tex.rgb * lerp(float3(1, 1, 1), i.color.rgb, _Painted);
                    c.rgb = VoxelApplyPointLight(c.rgb, own, lit, lerp(0.10, 0.9, dark));
                }
                float3 clear = c.rgb;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(LookFogColour(i.wpos, unity_FogColor.rgb), 1));
                c.rgb = lerp(c.rgb, fixed3(0.036, 0.050, 0.068), i.haze * (1.0 - _CaveFog)); // the two-layer cave fog takes over from this
                c.rgb = lerp(c.rgb, clear, deep);
                c.rgb = ApplyCaveFog(c.rgb, i.wpos, i.pos.xy, glows);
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
            #include "VoxelLights.cginc"
            #include "Look.cginc"
            float _Sway;
            float4 _SwayTiles;
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            #include "BlockAtlas.cginc"
            #include "LookSway.cginc"
            #include "LiquidRise.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 rise : TEXCOORD1; };
            float4 vert(appdata v) : SV_POSITION { return UnityApplyLinearShadowBias(UnityObjectToClipPos(LiquidRise(Sway(v.vertex, v.uv), v.rise))); }
            fixed4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
