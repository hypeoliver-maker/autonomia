Shader "Autonomia/SkyGradient"
{
    // The sky dome: a big sphere seen from the inside, blending from the horizon colour up to the
    // zenith colour. DayNightCycle changes the two colours through the day.
    Properties
    {
        _Horizon ("Horizon", Color) = (0.6, 0.78, 0.95, 1)
        _Zenith ("Zenith", Color) = (0.25, 0.5, 0.9, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Front
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CaveFog.cginc"

            fixed4 _Horizon;
            fixed4 _Zenith;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float up : TEXCOORD0;
                float3 rel : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.rel = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.up = normalize(v.vertex.xyz).y; // object space of a unit sphere: +y is up
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = saturate(i.up * 1.6);
                t = sqrt(t); // reach the zenith colour sooner, so the horizon band is thin
                fixed4 c = lerp(_Horizon, _Zenith, t);
                c.rgb = CaveFogSky(c.rgb, i.rel, i.pos.xy);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
