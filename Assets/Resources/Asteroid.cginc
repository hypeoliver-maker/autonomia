// The asteroid that is on its way (Assets/Scripts/Asteroid/Asteroid.cs sets the values). The first nights it is a shooting star
// that hangs far away in the sky: a white-hot square with a long thin tail. As it comes closer you see that it is a rock made
// of blocks, some of them glowing, and the tail turns to fire. Blocky on purpose (Oliver, 25 Dec 2026). By day it is only a pale smudge.
#ifndef AUTONOMIA_ASTEROID
#define AUTONOMIA_ASTEROID

float4 _AsteroidDir;    // xyz = where it is in the sky, w = its radius (tangent of the angle)
float4 _AsteroidLook;   // x = how much of it shows, y = night 0..1, z = length of the tail, w = 0 on the first day, 1 at impact

float2 AsteroidPlane(float3 d, float z)
{
    float3 f = _AsteroidDir.xyz, s = normalize(cross(float3(0, 1, 0), f));
    return float2(dot(d, s), dot(d, cross(f, s))) / z;
}

/// The plain look's stars are drawn after the sky: they must not shine through the rock.
bool AsteroidHides(float3 rel)
{
    if (_AsteroidLook.x < 0.001 || _AsteroidDir.w < 0.008) return false;
    float3 d = normalize(rel);
    float z = dot(d, _AsteroidDir.xyz);
    return z > 0.15 && length(AsteroidPlane(d, z)) < _AsteroidDir.w * 0.9;
}

#ifdef ASTEROID_ROCK
// The rock is made of blocks, like everything else in the game: 16 x 16 x 16 cells (Asteroid.MakeRock).
// rgb = colour, a = 0 nothing, 0.5 stone, 1 glowing.
sampler3D _AsteroidRock;
float4x4 _AsteroidTurn;   // from the sky to the slowly tumbling rock
#define ROCK_CELLS 16.0

// Walks from the eye through the cells. e: -1..1 across the rock. x, y, z = colour, w = 1 when a block is hit.
float4 AsteroidRock(float2 e, float2 front)
{
    float3 from = mul((float3x3)_AsteroidTurn, float3(e, 2.0)), dir = mul((float3x3)_AsteroidTurn, float3(0, 0, -1));
    dir = abs(dir) < 1e-4 ? 1e-4 : dir;
    float3 lo = (-1.0 - from) / dir, hi = (1.0 - from) / dir, near = min(lo, hi), away = max(lo, hi);
    float enter = max(near.x, max(near.y, near.z));
    if (enter > min(away.x, min(away.y, away.z))) return float4(0, 0, 0, 0);
    float3 at = (from + dir * enter) * 0.5 * ROCK_CELLS + 0.5 * ROCK_CELLS, step1 = sign(dir);
    float3 cell = clamp(floor(at), 0.0, ROCK_CELLS - 1.0);
    float3 delta = abs(1.0 / dir), next = (cell + max(step1, 0.0) - at) / dir;
    float3 side = near.x >= near.y && near.x >= near.z ? float3(1, 0, 0) : near.y >= near.z ? float3(0, 1, 0) : float3(0, 0, 1);
    float gone = 0.0;
    [loop] for (int k = 0; k < 46; k++)
    {
        float4 b = tex3Dlod(_AsteroidRock, float4((cell + 0.5) / ROCK_CELLS, 0));
        if (b.a > 0.25)
        {
            float3 n = mul(transpose((float3x3)_AsteroidTurn), -side * step1);        // the face, seen from the sky
            float heat = saturate(dot(n, normalize(float3(front, 0.25))));
            // Each face has 4 x 4 pixels, like a block picture.
            float3 dot4 = floor(frac(at + dir * gone - side * step1 * 0.01) * 4.0) * (1.0 - side);
            float speck = 0.84 + 0.32 * CaveHash(cell * 7.0 + dot4 + side * 3.0 + 1.0);
            if (b.a > 0.75) return float4(b.rgb * (0.85 + 0.35 * speck) * (0.92 + 0.08 * sin(_Time.y * 1.3 + cell.x + cell.y)), 1.0);
            return float4(b.rgb * speck * (0.42 + 0.35 * saturate(n.y * 0.5 + 0.5) + 0.35 * saturate(n.z)) + float3(1.0, 0.40, 0.10) * heat * heat * 0.55 * speck, 1.0);
        }
        side = next.x <= next.y && next.x <= next.z ? float3(1, 0, 0) : next.y <= next.z ? float3(0, 1, 0) : float3(0, 0, 1);
        gone = dot(next, side);
        cell += side * step1; next += side * delta;
        if (any(cell < 0.0) || any(cell > ROCK_CELLS - 1.0)) break;
    }
    return float4(0, 0, 0, 0);
}

// part: how much of it to draw (1, or less for the light that comes through a cloud)
float3 SkyAsteroid(float3 c, float3 d, float part)
{
    if (_AsteroidLook.x * part < 0.001) return c;
    float z = dot(d, _AsteroidDir.xyz);
    if (z < 0.15) return c;
    float size = _AsteroidDir.w, len = _AsteroidLook.z, night = _AsteroidLook.y, age = _AsteroidLook.w;
    float2 p = AsteroidPlane(d, z), t = float2(0.82, 0.572);     // t: where the tail points
    // Tail and glow are drawn in big square pixels.
    float dotSize = max(size * 0.25, 0.0036);
    float2 g = (floor(p / dotSize) + 0.5) * dotSize;
    float a = dot(g, t), b = dot(g, float2(-t.y, t.x)), reach = size * 7.0 + 0.02;
    if (a > len || a < -reach || abs(b) > reach) return c;

    float r = length(g), k = saturate(a / len);
    float warm = smoothstep(0.12, 0.60, age);
    float show = part * _AsteroidLook.x * (1.0 - _CloudMove.w) * lerp(0.20 + 0.20 * age * age, 1.0, night);   // by day hard to see

    // The tail: brightest at the head, with light streaming away along it.
    float wide = max(size * lerp(0.95, 0.30, k), dotSize * 0.75);
    float stream = CaveNoise(float3(a / max(size, 0.008) * 0.9 - _Time.y * 2.2, b / dotSize * 0.6, 5.0));
    float x = b / wide, fade = 1.0 - k;
    float tail = exp(-x * x) * fade * fade * (0.35 + 1.0 * stream) + exp(-x * x * 0.13) * fade * fade * fade * 0.20;
    tail *= smoothstep(-size, size * 0.6, a) * saturate((reach - abs(b)) / (reach * 0.4));
    float3 tint = lerp(lerp(float3(1.0, 0.98, 0.94), float3(0.48, 0.70, 1.0), saturate(k * 2.0)),
                       lerp(float3(1.0, 0.80, 0.46), float3(0.95, 0.26, 0.08), saturate(k * 2.2)), warm);
    // The glow round the head, in steps.
    float glow = exp(-max(r / size - 0.8, 0.0) * 1.1) * saturate(1.0 - r / reach);
    glow = floor(glow * 14.0 + 0.5) / 14.0;

    // Far away the rock is only a square of light; closer you see the blocks.
    float2 e = p / size;
    float far = 1.0 - smoothstep(0.007, 0.026, size);
    float4 rock = float4(0, 0, 0, 0);
    if (far < 0.999 && max(abs(e.x), abs(e.y)) < 1.75) rock = AsteroidRock(e, -t);
    float star = max(abs(e.x), abs(e.y)) < 1.0 ? smoothstep(0.35, 0.9, far) : 0.0;
    // No glow on top of the blocks: seen through a cloud or by day it would show as a pale square on the rock.
    c += (tint * tail + lerp(float3(0.80, 0.90, 1.0), float3(1.0, 0.50, 0.20), warm) * glow * lerp(0.9, 0.55, warm)) * show * (1.0 - rock.a * (1.0 - far));
    c = lerp(c, lerp(rock.rgb, float3(1.5, 1.45, 1.35), far), max(rock.a, star) * show);
    return c;
}
#endif
#endif
