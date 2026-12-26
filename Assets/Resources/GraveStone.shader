// A gravestone (Player/Graves.cs). It keeps its own soft light, so it can be found in the dark, and it marks the pixels it
// is seen on, so that GraveThrough leaves them alone. Drawn after everything solid: then only what is really seen is marked.
Shader "Autonomia/GraveStone"
{
    SubShader
    {
        Tags { "Queue" = "Geometry+490" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Stencil { Ref 71 Comp Always Pass Replace }
            Cull Back
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f { float4 pos : SV_POSITION; fixed4 col : COLOR; };
            v2f vert (float4 v : POSITION, fixed4 col : COLOR) { v2f o; o.pos = UnityObjectToClipPos(v); o.col = col; return o; }
            fixed4 frag (v2f i) : SV_Target { return fixed4(i.col.rgb * 0.78, 1.0); }
            ENDCG
        }
    }
}
