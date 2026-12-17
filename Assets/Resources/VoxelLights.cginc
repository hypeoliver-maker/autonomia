// Point lights for the voxel shaders (torches, lanterns, the lantern helmet).
// Filled every frame by Assets/Scripts/Lighting/LightSystem.cs. With no lights (_PtCount = 0) nothing changes.
#ifndef AUTONOMIA_VOXEL_LIGHTS
#define AUTONOMIA_VOXEL_LIGHTS

float4 _PtPos[16]; // xyz = world position, w = radius in blocks
float4 _PtCol[16]; // rgb = colour times intensity
float _PtCount;

// Light arriving at a world position with a surface normal. Smooth falloff to zero at the radius,
// a soft wrap so faces turned away from the flame are dim, not black.
float3 VoxelPointLight(float3 wpos, float3 n)
{
    float3 sum = float3(0, 0, 0);
    int count = (int)_PtCount;
    [loop]
    for (int k = 0; k < 16; k++)
    {
        if (k >= count) break;
        float3 d = _PtPos[k].xyz - wpos;
        float dist2 = dot(d, d);
        if (dist2 >= _PtPos[k].w * _PtPos[k].w) continue;
        float dist = sqrt(dist2);
        float a = saturate(1.0 - dist / _PtPos[k].w);
        a *= a;
        float ndl = dot(n, d / max(dist, 0.0001));
        float facing = saturate(ndl * 0.65 + 0.45);
        sum += _PtCol[k].rgb * (a * facing);
    }
    return sum;
}

// Face normal from screen-space derivatives (the meshes have none), flipped to face the camera.
float3 VoxelFaceNormal(float3 wpos)
{
    float3 n = normalize(cross(ddy(wpos), ddx(wpos)));
    if (dot(n, _WorldSpaceCameraPos - wpos) < 0) n = -n;
    return n;
}

#endif
