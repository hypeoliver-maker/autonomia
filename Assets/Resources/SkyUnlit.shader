Shader "Autonomia/SkyUnlit"
{
    // Sun, moon, stars and asteroids. Drawn before the terrain with no depth writing, so the terrain
    // simply paints over them. No fog (they are far away) and no night dimming (they are the light).
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background+10" "RenderType"="Opaque" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CaveFog.cginc"
            float4 _CloudMove;   // set by Look.cs, read by Asteroid.cginc
            #include "Asteroid.cginc"

            sampler2D _MainTex;
            fixed4 _Color;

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
                float3 rel : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.rel = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (AsteroidHides(i.rel)) discard;
                fixed4 c = tex2D(_MainTex, i.uv) * _Color * i.color;
                c.rgb = CaveFogSky(c.rgb, i.rel, i.pos.xy); // no sun or sky glimpsed through gaps in a foggy cave
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
