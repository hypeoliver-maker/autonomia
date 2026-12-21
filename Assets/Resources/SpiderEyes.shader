Shader "Autonomia/SpiderEyes"
{
    // A spider's eyes. In the tier 2 cave fog they keep their full colour at any distance, so a pair of red points
    // can look back at you out of the thick fog. Outside it they behave like the rest of the spider.
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float _CaveFog;
            float _NightDim;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(0)
            };

            v2f vert(appdata v)
            {
                v2f o;
                // Far off, the two eyes would melt into one dot: in the fog they draw a little apart with distance.
                float d = distance(mul(unity_ObjectToWorld, v.vertex).xyz, _WorldSpaceCameraPos);
                v.vertex.x += sign(v.vertex.x) * max(0.0, d - 10.0) * 0.006 * _CaveFog;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = i.color;
                c.rgb *= lerp(fixed3(1, 1, 1), fixed3(0.11, 0.14, 0.27), _NightDim * (1.0 - _CaveFog));
                fixed4 fogged = c;
                UNITY_APPLY_FOG(i.fogCoord, fogged);
                c.rgb = lerp(fogged.rgb, c.rgb, _CaveFog);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
