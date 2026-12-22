// Plants and leaves of the world mesh moving in the wind (VoxelUnlit: needs _Sway, _SwayTiles and _MainTex_TexelSize).
// Tall grass and flower stems use the grass-top tile, but only they have corners between two block rows.
float4 Sway(float4 v, float2 uv)
{
    if (_Sway < 0.5) return v;
    float tile = floor(uv.x * _MainTex_TexelSize.z / 32.0);
    float h = frac(v.y);
    float3 w = mul(unity_ObjectToWorld, v).xyz;
    if (h > 0.01 && (tile == 0.0 || tile == _SwayTiles.w)) v.xyz += WindBend(w, h * 0.8, 0.0);
    else if (tile == _SwayTiles.x || tile == _SwayTiles.y || tile == _SwayTiles.z)
    {
        float s = 0.012 + 0.055 * _Wind.z * (0.4 + 0.6 * WindGust(w));
        v.x += s * sin(_WindPhase.y + w.x * 1.7 + w.y * 1.1 + w.z * 0.6);
        v.z += s * sin(_WindPhase.x * 1.0 + w.z * 1.9 + w.y * 0.8 + 2.0);
    }
    return v;
}
