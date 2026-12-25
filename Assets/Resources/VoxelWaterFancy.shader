Shader "Autonomia/VoxelWaterFancy"
{
    // VoxelWater with waves, reflections of the world and sky, and depth. Used while "Fancy graphics" is on (Look/Look.cs).
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Alpha ("Opacity", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off // the surface is also visible from under water
        GrabPass { "_LookOpaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "VoxelLights.cginc"
            #include "CaveFog.cginc"
            #include "BlockAtlas.cginc"
            #include "LiquidRise.cginc"
            #include "Look.cginc"
            #include "LookWater.cginc"

            sampler2D _MainTex;
            float _Alpha;
            float _NightDim; // global, set by DayNightCycle: 0 = day (also the default), 1 = deep night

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
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float3 wpos : TEXCOORD2;
                half haze : TEXCOORD3;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                v.vertex = LiquidRise(v.vertex, v.rise);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos; // camera-relative: precise derivatives
                // Compute depth haze once per vertex. Exclude bright emissive faces such as lava.
                o.haze = saturate((o.pos.w - 8.0) / 42.0) * (1.0 - v.color.a) * saturate(2.0 - 2.0 * v.color.r);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed4 c = tex * i.color;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim * i.color.a); // deep night: dark blue. Vertex alpha = how much sky reaches the face (0 in deep caves and on glowing blocks)
                float3 n = VoxelFaceNormal(i.wpos);
                float day = (1.0 - _NightDim) * i.color.a;
                float alpha = _Alpha * tex.a; // iron pipe windows share this transparent pass
                // Tile 4 is water. Cool steel and glass can also be blue in this shared pass.
                bool surface = n.y > 0.5 && AtlasIn(AtlasCell(i.uv), _WaterSheet);
                float sky = i.color.a;
                if (surface && sky > 0.02)
                {
                    float4 look = WaterLook(i.wpos, i.pos, c.rgb, _NightDim, sky);
                    c.rgb = look.rgb;
                    alpha = lerp(alpha, 1.0, look.a);
                }
                else if (surface)
                {
                    // Slow ripples and a soft sun glint on the surface, plus a sky reflection at grazing angles.
                    float3 w = i.wpos + _WorldSpaceCameraPos;
                    float t = _Time.y;
                    float r = sin(w.x * 1.9 + t * 1.2) + sin(w.z * 1.6 - t * 0.9) + sin((w.x + w.z) * 2.7 + t * 1.9);
                    c.rgb *= 1.0 + r * 0.025;
                    float glint = pow(saturate(r * 0.30 + 0.2), 5.0) * saturate(_SunDir.y * 2.0) * day;
                    c.rgb += float3(1.0, 0.95, 0.8) * glint * 0.35;
                    float fres = pow(1.0 - saturate(dot(n, normalize(-i.wpos))), 3.0);
                    c.rgb = lerp(c.rgb, unity_FogColor.rgb, fres * 0.4 * day);
                    alpha = saturate(alpha + fres * 0.2);
                }
                if (n.y < 0.997 && n.y > -0.3 && AtlasIn(AtlasCell(i.uv), _WaterSheet))
                {
                    float stream = LiquidStream(i.wpos + _WorldSpaceCameraPos, n);
                    float lit = lerp(0.10, 1.0, day);
                    c.rgb = lerp(c.rgb, float3(0.74, 0.90, 0.97) * lit, stream * 0.34);
                    alpha = saturate(alpha + stream * 0.25);
                }
                float deep = DeepAmount(i.wpos);
                c.rgb *= lerp(1.0, DeepSee(i.wpos, i.color.a), deep);
                if (_PtCount > 0.5)
                {
                    float dark = saturate(max(max(1.0 - i.color.a, _NightDim * i.color.a), deep));
                    c.rgb = VoxelApplyPointLight(c.rgb, tex.rgb, VoxelPointLight(i.wpos, n), lerp(0.10, 0.9, dark));
                }
                float3 clear = c.rgb;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(LookFogColour(i.wpos, unity_FogColor.rgb), 1));
                c.rgb = lerp(c.rgb, fixed3(0.036, 0.050, 0.068), i.haze * (1.0 - _CaveFog));
                c.rgb = lerp(c.rgb, clear, deep);
                c.rgb = ApplyCaveFog(c.rgb, i.wpos, i.pos.xy, 0);
                c.a = alpha;
                return c;
            }
            ENDCG
        }
    }
}
