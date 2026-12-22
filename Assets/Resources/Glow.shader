Shader "Autonomia/Glow"
{
    // Things that shine by themselves (laser, energy sword, rocket flame): one colour, never darkened by night or cave.
    Properties { _Color ("Color", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            v2f vert(float4 vertex : POSITION, fixed4 color : COLOR) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.color = color * _Color; return o; }
            fixed4 frag(v2f i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
