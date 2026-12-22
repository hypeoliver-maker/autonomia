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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "CaveFog.cginc"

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
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = _Color;
                c.rgb *= i.shade;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim); // deep night: dark blue
                UNITY_APPLY_FOG(i.fogCoord, c);
                c.rgb = ApplyCaveFog(c.rgb, i.wpos, i.pos.xy, 0);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
