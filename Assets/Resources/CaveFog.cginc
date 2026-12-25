// Cave fog in the regular stone (tier 2), in two layers (Oliver, 21 Dec 2026). Assets/Scripts/CaveFog.cs sets _CaveFog
// while the player's own camera renders: 0 = no fog at all, 1 = fully inside a tier 2 cave.
//
//   thin fog       a light mist that gathers in the air from a few blocks away, in slowly drifting banks
//   thick fog      builds up behind it from about 25 blocks and pales the far end of a cavern
//
// The fog is LIGHTER than the rock, so far walls, pillars and creatures stand in it as faint dark shapes. It is there
// for the mood and to make things hard to make out, not to black out the view (Oliver, 22 Dec 2026).
//
// Distance is measured along the ray (not view depth), so turning your head does not move the fog.
#ifndef AUTONOMIA_CAVE_FOG
#define AUTONOMIA_CAVE_FOG

#include "VoxelLights.cginc"

float _CaveFog;

// The far colour is the same as CaveFog.Thick (CaveFog.cs paints the background behind the world with it).
#define CAVE_THICK_COLOUR float3(0.262, 0.332, 0.388)
#define CAVE_THIN_COLOUR  float3(0.195, 0.248, 0.294)
#define CAVE_CLEAR   3.0    // blocks in front of the eyes without any fog
#define CAVE_DENSITY 0.046  // thin fog per block
#define CAVE_MOST    0.90   // the fog never covers more than this, so even far shapes stay just visible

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
float CaveThin(float d) { return 1.0 - exp(-max(0.0, d - CAVE_CLEAR) * CAVE_DENSITY); }
float CaveThick(float d) { return smoothstep(24.0, 80.0, d) * 0.85; }

// colour: the lit surface. rel: its position minus the camera. pixel: screen position (dithering, so the dark
// gradient has no bands). glows: 0..1 for things that make their own light, which show a little through the fog.
float3 ApplyCaveFog(float3 colour, float3 rel, float2 pixel, float glows)
{
    if (_CaveFog <= 0.001) return colour;
    float d = length(rel);
    float3 dir = rel / max(d, 0.001);

    // Walk along the ray and add up the mist on the way: banks hang in the air and slide past as you move.
    float3 drift = _Time.y * float3(0.045, 0.008, 0.030);
    float reach = min(d, 46.0), banks = 0.0;
    [unroll]
    for (int s = 0; s < 6; s++)
    {
        float3 at = _WorldSpaceCameraPos + dir * (reach * (s + 0.5) / 6.0);
        banks += smoothstep(0.22, 0.78, CaveNoise(at * float3(0.11, 0.17, 0.11) + drift));
    }
    banks = 0.50 + banks * (1.2 / 6.0); // about 1 on average

    float keep = 1.0 - 0.5 * glows;
    float thin = 1.0 - exp(-max(0.0, d - CAVE_CLEAR) * CAVE_DENSITY * banks);
    float thick = CaveThick(d);
    float3 mist = lerp(CAVE_THIN_COLOUR, CAVE_THICK_COLOUR, smoothstep(6.0, 48.0, d));
    mist *= 1.0 + (banks - 1.0) * 0.40 * smoothstep(8.0, 30.0, d); // lighter and darker banks, not one flat colour
    float3 c = lerp(colour, mist, (1.0 - (1.0 - thin) * (1.0 - thick)) * CAVE_MOST * keep);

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

// The sky dome behind the world, seen through gaps in the far rock: the same mist as that rock, so no gap stands out.
float3 CaveFogSky(float3 colour, float3 rel, float2 pixel)
{
    colour *= 1.0 - _DeepEye;   // no sky behind gaps in the far rock of the hard stone
    if (_CaveFog <= 0.001) return colour;
    return lerp(colour, ApplyCaveFog(float3(0.03, 0.03, 0.03), normalize(rel) * 120.0, pixel, 0.0), _CaveFog);
}

#endif
