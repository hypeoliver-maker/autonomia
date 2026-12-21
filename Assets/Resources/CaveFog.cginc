// Cave fog in the regular stone (tier 2), in two layers (Oliver, 21 Dec 2026). Assets/Scripts/CaveFog.cs sets _CaveFog
// while the player's own camera renders: 0 = no fog at all, 1 = fully inside a tier 2 cave.
//
//   clear          the first few blocks: walking and mining look as before
//   thin fog       you can still see into it, but everything is hazy and drifting
//   thick fog      from about 20 blocks it closes up; past about 34 there is nothing to see
//
// Distance is measured along the ray (not view depth), so turning your head does not move the fog.
#ifndef AUTONOMIA_CAVE_FOG
#define AUTONOMIA_CAVE_FOG

#include "VoxelLights.cginc"

float _CaveFog;

// The same colour as CaveFog.Thick (CaveFog.cs paints the background behind the world with it).
#define CAVE_THICK_COLOUR float3(0.030, 0.039, 0.053)
#define CAVE_THIN_COLOUR  float3(0.118, 0.142, 0.172)

float CaveHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float CaveNoise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(CaveHash(i), CaveHash(i + float3(1, 0, 0)), f.x);
    float b = lerp(CaveHash(i + float3(0, 1, 0)), CaveHash(i + float3(1, 1, 0)), f.x);
    float c = lerp(CaveHash(i + float3(0, 0, 1)), CaveHash(i + float3(1, 0, 1)), f.x);
    float d = lerp(CaveHash(i + float3(0, 1, 1)), CaveHash(i + float3(1, 1, 1)), f.x);
    return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
}

// How much of each layer lies in front of something d blocks away.
float CaveThin(float d) { return smoothstep(4.5, 11.0, d) * 0.54 + smoothstep(11.0, 24.0, d) * 0.18; }
float CaveThick(float d) { return smoothstep(19.0, 34.0, d); }

// colour: the lit surface. rel: its position minus the camera. pixel: screen position (dithering, so the dark
// gradient has no bands). glows: 0..1 for things that make their own light, which show a little through the fog.
float3 ApplyCaveFog(float3 colour, float3 rel, float2 pixel, float glows)
{
    if (_CaveFog <= 0.001) return colour;
    float d = length(rel);
    float3 dir = rel / max(d, 0.001);

    // Drifting patches: three samples along the ray, so near and far wisps slide past each other as you move.
    float3 drift = _Time.y * float3(0.075, 0.018, 0.048);
    float mist = CaveNoise((_WorldSpaceCameraPos + dir * min(d, 8.0)) * 0.24 + drift)
               + CaveNoise((_WorldSpaceCameraPos + dir * min(d, 14.0)) * 0.19 - drift)
               + CaveNoise((_WorldSpaceCameraPos + dir * min(d, 22.0)) * 0.13 + drift);
    mist = clamp(mist / 3.0 - 0.5, -0.3, 0.3);

    float keep = 1.0 - 0.5 * glows;
    float thin = saturate(CaveThin(d) * (1.0 + mist * 2.2));
    float thick = CaveThick(d + mist * 9.0);
    float3 c = lerp(colour, CAVE_THIN_COLOUR * (1.0 + mist * 1.3), thin * keep);
    c = lerp(c, CAVE_THICK_COLOUR, thick * keep);

    // Torches and lanterns light up the mist around them: a soft warm ball in the dark.
    float3 glow = float3(0, 0, 0);
    int count = (int)_PtCount;
    [loop]
    for (int k = 0; k < 16; k++)
    {
        if (k >= count) break;
        float3 light = _PtPos[k].xyz - _WorldSpaceCameraPos;
        float along = dot(light, dir);
        float t = clamp(along, 0.0, d);
        float3 off = dir * t - light;
        float near = dot(off, off) / 12.25; // 3.5 blocks
        if (near >= 1.0) continue;
        float g = (1.0 - near) * (1.0 - near);
        g *= saturate(1.0 - (along - d));       // a flame behind the rock does not shine through it
        g *= saturate(dot(light, light) - 2.0); // not the lamp on your own head
        glow += _PtCol[k].rgb * (g * (CaveThin(t) + 0.5 * CaveThick(t)));
    }
    c += (1.0 - exp(-glow)) * 0.17;

    c += (CaveHash(float3(pixel, 7.0)) - 0.5) / 255.0;
    return lerp(colour, c, _CaveFog);
}

#endif
