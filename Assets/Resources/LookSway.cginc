// Plants and leaves of the world mesh moving in the wind (VoxelUnlit: needs _Sway, _SwayTiles, _MainTex_TexelSize and BlockAtlas.cginc).
// Tall grass and flower stems use the grass-top tile, but only they have corners between two block rows.
float4 _SwayCrops;   // xy = the crops' tiles (first, last), z = the reeds
float4 Sway(float4 v, float2 uv)
{
    if (_Sway < 0.5 || _StandStill > 0.5 || _MainTex_TexelSize.w < 64.0) return v;   // the small atlas of dropped blocks and pipes has a single row of 16 px
    // Only single tiles, in row zero of the atlas. The rows above hold the sheets of whole blocks: the crown of a tree must
    // stand still like its branches, or the sky shows through between them.
    float2 cell = AtlasCell(uv);
    float tile = cell.y < 0.5 ? cell.x : -1.0;
    float h = frac(v.y);
    float3 w = mul(unity_ObjectToWorld, v).xyz;
    if (h > 0.01 && (tile == 0.0 || tile == _SwayTiles.w)) v.xyz += WindBend(w, h * 0.8, 0.0);
    else if (h > 0.02 && _SwayCrops.y > 0.5 && (tile >= _SwayCrops.x && tile <= _SwayCrops.y || tile == _SwayCrops.z)) v.xyz += WindBend(w, h * (0.25 + 0.75 * h), 0.0);
    else if (tile == _SwayTiles.x || tile == _SwayTiles.y || tile == _SwayTiles.z)
    {
        float s = 0.012 + 0.055 * _Wind.z * (0.4 + 0.6 * WindGust(w));
        v.x += s * sin(_WindPhase.y + w.x * 1.7 + w.y * 1.1 + w.z * 0.6);
        v.z += s * sin(_WindPhase.x * 1.0 + w.z * 1.9 + w.y * 0.8 + 2.0);
    }
    return v;
}
