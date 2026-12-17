Shader "Autonomia/VoxelWater"
{
    // See-through water for the chunk meshes (submesh 1). Same atlas and vertex shading as VoxelUnlit.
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
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "VoxelLights.cginc"

            sampler2D _MainTex;
            float _Alpha;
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
                float2 uv : TEXCOORD0;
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
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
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
                if (_PtCount > 0.5)
                {
                    float dark = saturate(max(1.0 - i.color.a, _NightDim * i.color.a));
                    c.rgb += tex.rgb * VoxelPointLight(i.wpos, VoxelFaceNormal(i.wpos)) * lerp(0.24, 1.42, dark);
                }
                UNITY_APPLY_FOG(i.fogCoord, c);
                c.rgb = lerp(c.rgb, fixed3(0.036, 0.050, 0.068), i.haze);
                c.a = _Alpha * tex.a; // iron pipe windows share this transparent pass
                return c;
            }
            ENDCG
        }
    }
}
