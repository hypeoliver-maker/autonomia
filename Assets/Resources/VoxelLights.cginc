// Point lights and sun for the voxel shaders (torches, lanterns, the lantern helmet).
// Filled every frame by Assets/Scripts/Lighting/LightSystem.cs. With no lights (_PtCount = 0) nothing changes.
//
// All positions here are CAMERA-RELATIVE ("rel" = world position minus the camera). The world is thousands of
// blocks wide, and screen-space derivatives of big world coordinates are noisy: that made the speckle.
#ifndef AUTONOMIA_VOXEL_LIGHTS
#define AUTONOMIA_VOXEL_LIGHTS

float4 _PtPos[16]; // xyz = world position, w = radius in blocks
float4 _PtCol[16]; // rgb = colour times intensity, a = 1 for the only lights that work in the hard stone (glowbacks)
float _PtCount;
float4 _SunDir;    // xyz = direction towards the sun (always set; y < 0 at night)

// The dark of the hard stone (Assets/Scripts/DeepDark/): no lamp works there, and you see only what is near.
// _Deep: x = height of the top of the hard stone round the camera, y = blocks over which it gets dark (0 = no dark anywhere),
// z = how bright it is right beside you, w = how far you see.
float4 _Deep;
float _DeepEye;    // how far the camera itself is in the dark, 0 to 1
float DeepAmount(float3 rel)
{
    return _Deep.y > 0.01 ? smoothstep(0.0, 1.0, saturate((_Deep.x - rel.y - _WorldSpaceCameraPos.y) / _Deep.y)) : 0.0;
}
// What is left of a colour in the dark. sky: how much daylight the colour has in it (cave walls have none: they are dark already).
float DeepSee(float3 rel, float sky)
{
    float d = length(rel) / max(_Deep.w, 1.0);
    return _Deep.z * lerp(7.0, 1.8, sky) * lerp(0.05, 1.0, 1.0 / (1.0 + d * d * d));
}

// Light arriving at a camera-relative position with a surface normal. Smooth falloff to zero at the radius,
// a soft wrap so faces turned away from the flame are dim, not black. Soft-clamped so stacked lights never
// push a surface past white (that washed the textures out).
float3 VoxelPointLight(float3 rel, float3 n)
{
    float3 sum = float3(0, 0, 0);
    int count = (int)_PtCount;
    float3 wpos = rel + _WorldSpaceCameraPos;
    float deep = DeepAmount(rel);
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
        sum += _PtCol[k].rgb * (a * facing * lerp(1.0, _PtCol[k].a, deep));
    }
    return 1.0 - exp(-sum * 0.9);
}

// Face normal from screen-space derivatives (the meshes have none). Snapped to the nearest axis, since
// every face is flat and square: that removes the per-pixel noise. Flipped to face the camera.
float3 VoxelFaceNormal(float3 rel)
{
    float3 n = cross(ddy(rel), ddx(rel));
    float3 a = abs(n);
    if (a.x >= a.y && a.x >= a.z) n = float3(sign(n.x), 0, 0);
    else if (a.y >= a.z) n = float3(0, sign(n.y), 0);
    else n = float3(0, 0, sign(n.z));
    if (dot(n, -rel) < 0) n = -n;
    return n;
}

// Adds point light to a colour without ever passing white and without losing the texture:
// a "screen" blend of the texture tinted by the light.
float3 VoxelApplyPointLight(float3 c, float3 tex, float3 lit, float strength)
{
    float3 add = saturate(tex * lit * strength);
    return 1.0 - (1.0 - c) * (1.0 - add);
}

#endif
