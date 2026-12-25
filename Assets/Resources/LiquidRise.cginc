// Moving water, oil and lava glide to their new level (World/LiquidSurface.cs). rise: x = how far off the corner still was, y = when it
// began to move, z = 1 / how long it takes. A mesh without it reads zero and stands still.
float4 LiquidRise(float4 v, float3 rise)
{
    if (rise.z <= 0.0) return v;
    float left = 1.0 - saturate((_Time.y - rise.y) * rise.z);
    v.y += rise.x * left * left * (1.0 + 0.5 * (1.0 - left));
    return v;
}

float StreamNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    i = fmod(i, 289.0);
    float4 h = frac(sin(float4(dot(i, float2(12.99, 78.23)), dot(i + float2(1, 0), float2(12.99, 78.23)), dot(i + float2(0, 1), float2(12.99, 78.23)), dot(i + float2(1, 1), float2(12.99, 78.23)))) * 43758.55);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}

// Bright streaks that run with the water: down a slope, or straight down a fall. 0 on a still surface.
float LiquidStream(float3 w, float3 n)
{
    float slope = 1.0 - abs(n.y);
    if (slope < 0.003) return 0.0;
    float along, across;
    if (abs(n.y) < 0.3) { along = -w.y; across = abs(n.x) > abs(n.z) ? w.z : w.x; }
    else { float2 d = normalize(n.xz); along = dot(w.xz, d); across = dot(w.xz, float2(-d.y, d.x)); }
    float v = StreamNoise(float2(across * 7.0, along * 1.5 - _Time.y * 3.0)) * 0.6 + StreamNoise(float2(across * 15.0 + 9.0, along * 3.0 - _Time.y * 4.6)) * 0.4;
    return smoothstep(0.50, 0.88, v) * saturate(slope * 9.0);
}
