// Your own grave seen through walls (Player/Graves.cs): drawn only where something stands in front of it, and never over
// the parts of the stone that are seen (GraveStone marks those).
Shader "Autonomia/GraveThrough"
{
    SubShader
    {
        Tags { "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Stencil { Ref 71 Comp NotEqual }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert (float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            fixed4 frag () : SV_Target { return fixed4(0.55, 0.85, 1.0, 0.42 + 0.14 * sin(_Time.y * 3.0)); }
            ENDCG
        }
    }
}
