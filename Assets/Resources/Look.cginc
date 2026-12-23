// The game's look (Assets/Scripts/Look/): wind, sun and sky colours shared by the world, grass, water and sky shaders.
// _Look is 0 when "Fancy graphics" is off in the options: then the old, light shading is used.
#ifndef AUTONOMIA_LOOK
#define AUTONOMIA_LOOK

float _Look;
float4 _Wind;        // xy = direction it blows to (x, z), z = strength 0..1
float4 _WindPhase;
float4 _SkyHor, _SkyZen;   // sky colours after weather
float4 _SkyGlow;     // rgb = colour round a low sun, a = how much (0 at noon and at night)
float4 _SunLight;    // rgb = colour of direct sunlight, a = strength
float4 _CloudMove;   // xy = drift, z = cover 0..1, w = overcast 0..1
float4x4 _SkySpin;   // world direction to the turning star sky (sun at +z, moon at -z)
float _SkyNight;     // 0 day, 1 night (without weather)
float _MoonWorld;    // 1 on the moon: black sky, no clouds
float _LookOut;      // 1 outdoors, 0 underground (the camera)
sampler2D _LookNoise;

// ---- wind ----
float WindGust(float3 w)
{
    float a = sin(w.x * 0.085 + w.z * 0.050 - _WindPhase.x);
    float b = sin(w.x * -0.047 + w.z * 0.120 - _WindPhase.y + 1.3);
    return saturate(0.5 + 0.32 * a + 0.22 * b);
}

// How far something of height h (0 = foot) is pushed at a world position.
float _StandStill;   // 1 = nothing moves in the wind (Settings)
float3 WindBend(float3 w, float h, float jitter)
{
    if (_StandStill > 0.5) return float3(0, 0, 0);
    float gust = WindGust(w);
    float s = _Wind.z;
    float lean = s * (0.10 + 0.95 * gust * gust);
    float flutter = (0.030 + 0.11 * s) * sin(_WindPhase.z * 1.0 + jitter * 6.283 + w.x * 0.9 + w.z * 1.3) + 0.03 * sin(_WindPhase.y + jitter * 9.0);
    float2 push = _Wind.xy * (lean + flutter) + float2(-_Wind.y, _Wind.x) * flutter * 0.5;
    push *= h;
    return float3(push.x, -0.38 * dot(push, push) / max(h, 0.15), push.y);
}

// ---- sky ----
float3 SkyGradientColour(float3 d)
{
    float t = sqrt(saturate(d.y * 1.6));
    return lerp(_SkyHor.rgb, _SkyZen.rgb, t);
}

// The warm light round a rising or setting sun, wide along the horizon.
float3 SkySunGlow(float3 d)
{
    float s = saturate(dot(d, _SunDir.xyz) * 0.5 + 0.5);
    float low = exp(-max(d.y, 0.0) * 4.5);
    return _SkyGlow.rgb * _SkyGlow.a * (pow(s, 5.0) * low * 0.75 + pow(s, 48.0) * 0.55);
}

float3 LookFogColour(float3 dir, float3 flat)
{
    dir.y = 0.02;
    return lerp(flat, flat + SkySunGlow(normalize(dir)), _Look);
}

float CloudShape(float2 p)
{
    float n = tex2Dlod(_LookNoise, float4(p * 0.055 + _CloudMove.xy, 0, 0)).r;
    float d = tex2Dlod(_LookNoise, float4(p * 0.21 + _CloudMove.xy * 1.6 + 0.37, 0, 0)).g;
    return n * 0.80 + d * 0.20;
}

// Clouds as a layer with thickness: walk up through it. Returns premultiplied colour and cover.
float _CloudsOff;    // 1 = no clouds, 0.5 = simple ones (Settings, Menu/VideoSettings.cs)
float4 SkyClouds(float3 d, int steps, float dither)
{
    if (d.y < 0.015 || _MoonWorld > 0.5 || _CloudsOff > 0.9) return float4(0, 0, 0, 0);
    float need = lerp(0.67, 0.36, _CloudMove.z);
    float2 slope = d.xz / (d.y + 0.10);
    float2 toSun = _SunDir.xz * 0.22;
    float seen = 0.0, light = 0.0, gone = 1.0;
    [loop]
    for (int k = 0; k < steps; k++)
    {
        float h = (k + dither) / steps;
        float2 p = slope * (2.2 + h * 0.75);
        // Flat below, round on top.
        float edge = need + h * h * 0.24 + saturate(0.12 - h) * 0.8;
        float dens = saturate((CloudShape(p) - edge) * 7.0);
        if (dens <= 0.0) continue;
        float block = saturate((CloudShape(p + toSun) - edge) * 5.0);
        float lit = lerp(1.0, 0.35, block) * lerp(0.60, 1.0, h);
        float a = 1.0 - exp(-dens * 7.0 / steps * 2.2);
        light += gone * a * lit;
        gone *= 1.0 - a;
    }
    seen = 1.0 - gone;
    if (seen <= 0.001) return float4(0, 0, 0, 0);
    light /= seen;
    float day = 1.0 - _SkyNight;
    float3 bright = lerp(float3(0.115, 0.125, 0.19), float3(1.05, 1.04, 1.02), day);
    float3 dark = lerp(float3(0.045, 0.05, 0.09), float3(0.60, 0.67, 0.78), day);
    float towards = saturate(dot(d, _SunDir.xyz) * 0.5 + 0.5);
    // Evening: gold and rose near the sun, fading to violet grey on the other side of the sky.
    float3 away = lerp(float3(0.70, 0.52, 0.64), float3(0.30, 0.24, 0.38), saturate(_SkyNight * 1.4));
    float3 rose = lerp(away, _SkyGlow.rgb * 1.10 + float3(0.12, 0.10, 0.10), towards * towards);
    bright = lerp(bright, rose, _SkyGlow.a * 0.85);
    dark = lerp(dark, rose * float3(0.46, 0.42, 0.62) + 0.03, _SkyGlow.a * 0.80);
    float3 c = lerp(dark, bright, light);
    c = lerp(c, _SkyHor.rgb * lerp(0.82, 1.08, light), _CloudMove.w * 0.85);
    seen *= smoothstep(0.015, 0.16, d.y);
    return float4(c * seen, seen);
}

// What a reflection sees: gradient, glow and a cheap version of the clouds.
float3 LookSky(float3 d)
{
    float3 c = SkyGradientColour(d) + SkySunGlow(d);
    float4 cl = SkyClouds(d, 5, 0.5);
    return c * (1.0 - cl.a) + cl.rgb;
}

// ---- light on the ground ----
// up: how much sky reaches the face (vertex alpha). shadow: 1 in the sun.
float3 LookLight(float3 n, float up, float shadow, float nightDim)
{
    float day = saturate(1.0 - nightDim) * up;
    float facing = saturate(dot(n, _SunDir.xyz));
    float direct = lerp(facing, saturate(facing * 0.8 + 0.2), 0.35) * shadow * _SunLight.a;
    float3 shade = float3(0.73, 0.80, 0.93);
    float3 light = shade + _SunLight.rgb * direct * 0.66;
    return lerp(float3(1, 1, 1), light, day);
}
#endif
