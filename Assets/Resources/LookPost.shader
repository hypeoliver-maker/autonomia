Shader "Hidden/Autonomia/LookPost"
{
    // Bloom (0 bright parts, 1 smaller, 2 back up), the final light curve (3) and the player's own colours (4: brightness, contrast, colour).
    // Driven by Look/LookEffects.cs.
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _Bloom; float _Amount; float _Glow; float4 _Own;
    float3 Box(float2 uv, float r)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-r, -r, r, r);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }
    float4 Bright(v2f_img i) : SV_Target
    {
        float3 c = min(Box(i.uv, 1.0), 6.0);
        float m = max(c.r, max(c.g, c.b));
        return float4(c * saturate((m - 0.92) / 0.45), 1);
    }
    float4 Down(v2f_img i) : SV_Target { return float4(Box(i.uv, 1.0), 1); }
    float4 Up(v2f_img i) : SV_Target { return float4(Box(i.uv, 0.75) * 0.85, 1); }
    float4 Last(v2f_img i) : SV_Target
    {
        float3 src = tex2D(_MainTex, i.uv).rgb, c = src;
        c += tex2D(_Bloom, i.uv).rgb * 0.16 * _Glow;
        // Bright parts roll off softly instead of clipping; a touch more colour and depth.
        c = c < 0.72 ? c : 0.72 + 0.28 * (1.0 - exp(-(c - 0.72) / 0.28 * 0.92));
        float grey = dot(c, float3(0.30, 0.59, 0.11));
        c = lerp(grey.xxx, c, 1.10);
        c = lerp(c, c * c * (3.0 - 2.0 * c), 0.16);
        float2 e = i.uv - 0.5;
        c *= 1.0 - dot(e, e) * 0.18;
        return float4(lerp(src, max(c, 0.0), _Amount), 1);
    }
    // x brightness, y contrast, z colour. Brightness bends the middle and leaves black black and white white.
    float4 Own(v2f_img i) : SV_Target
    {
        float3 c = pow(saturate(tex2D(_MainTex, i.uv).rgb), 1.0 / _Own.x);
        c = saturate((c - 0.5) * _Own.y + 0.5);
        float grey = dot(c, float3(0.30, 0.59, 0.11));
        return float4(saturate(lerp(grey.xxx, c, _Own.z)), 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Bright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Down
            ENDCG }
        Pass { Blend One One CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Up
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Last
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Own
            ENDCG }
    }
}
