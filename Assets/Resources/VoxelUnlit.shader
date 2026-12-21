Shader "Autonomia/VoxelUnlit"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "VoxelLights.cginc"
            #include "CaveFog.cginc"

            sampler2D _MainTex;
            float _NightDim; // global, set by DayNightCycle: 0 = day (also the default), 1 = deep night

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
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
            };

            v2f vert(appdata v)
            {
                v2f o;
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
                // Gentle sun: faces turned to the sun get a warm touch, faces in the shade a cool, slightly darker one.
                // Only in daylight and only where the sky reaches (vertex alpha), so caves are untouched.
                float day = (1.0 - _NightDim) * i.color.a * saturate(_SunDir.y * 3.0 + 0.4);
                float sunAmt = saturate(dot(n, _SunDir.xyz));
                float3 sunTint = lerp(float3(0.88, 0.92, 1.0), float3(1.03, 1.0, 0.93), sunAmt);
                c.rgb *= lerp(float3(1, 1, 1), sunTint, day);
                if (_PtCount > 0.5)
                {
                    // Torch light adds warm colour on top of the dark: strong at night and in caves, faint in daylight.
                    float dark = saturate(max(1.0 - i.color.a, _NightDim * i.color.a));
                    float3 lit = VoxelPointLight(i.wpos, n);
                    c.rgb = VoxelApplyPointLight(c.rgb, tex.rgb, lit, lerp(0.10, 0.9, dark));
                }
                UNITY_APPLY_FOG(i.fogCoord, c);
                c.rgb = lerp(c.rgb, fixed3(0.036, 0.050, 0.068), i.haze * (1.0 - _CaveFog)); // the two-layer cave fog takes over from this
                float glows = (1.0 - i.color.a) * saturate(i.color.r * 4.0 - 3.0); // lava, flames
                c.rgb = ApplyCaveFog(c.rgb, i.wpos, i.pos.xy, glows);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
