// The moving, mirroring surface of open water (VoxelWaterFancy.shader).
sampler2D _LookOpaque;
sampler2D_float _CameraDepthTexture;

float3 WaterNormal(float2 p, float far)
{
    // Two sliding layers of ripples and two long swells; flatter far away, choppier in the wind.
    float wind = 0.35 + 0.9 * _Wind.z, t = _Time.y;
    float2 a = p * 0.050 + float2(t * 0.010, t * 0.007), b = p * 0.021 - float2(t * 0.006, -t * 0.009);
    const float e = 0.006;
    float n0 = tex2Dlod(_LookNoise, float4(a, 0, 0)).b, nx = tex2Dlod(_LookNoise, float4(a + float2(e, 0), 0, 0)).b, nz = tex2Dlod(_LookNoise, float4(a + float2(0, e), 0, 0)).b;
    float m0 = tex2Dlod(_LookNoise, float4(b, 0, 0)).b, mx = tex2Dlod(_LookNoise, float4(b + float2(e, 0), 0, 0)).b, mz = tex2Dlod(_LookNoise, float4(b + float2(0, e), 0, 0)).b;
    float2 slope = (float2(nx, nz) - n0) * 0.85 + (float2(mx, mz) - m0) * 1.0;
    slope += 0.012 * float2(cos(p.x * 0.55 + p.y * 0.20 + t * 0.9), cos(p.y * 0.62 - p.x * 0.18 - t * 0.8));
    slope *= wind / (1.0 + far * 0.012);
    return normalize(float3(-slope.x, 1.0, -slope.y));
}

float SceneDepth(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }

// Clip position to the picture's uv (the grab picture and the depth picture share it).
float2 WaterUv(float4 clip)
{
    float4 s = ComputeGrabScreenPos(clip);
    return s.xy / s.w;
}

// Follows the mirrored ray over the screen. a = how sure it is of the hit.
float4 Mirror(float3 from, float3 dir, float dither)
{
    float len = 0.6; float3 at = from;
    float3 last = from;
    [loop]
    for (int k = 0; k < 26; k++)
    {
        last = at;
        at += dir * len * (k == 0 ? dither : 1.0);
        len *= 1.17;
        float4 clip = mul(UNITY_MATRIX_VP, float4(at + _WorldSpaceCameraPos, 1));
        if (clip.w < 0.05) break;
        float2 uv = WaterUv(clip);
        if (any(uv < 0.0) || any(uv > 1.0)) break;
        float behind = clip.w - SceneDepth(uv);
        if (behind > 0.0 && behind < len * 1.6 + 0.6)
        {
            float3 a = last, b = at;
            [unroll]
            for (int j = 0; j < 5; j++)
            {
                float3 mid = (a + b) * 0.5;
                float4 mc = mul(UNITY_MATRIX_VP, float4(mid + _WorldSpaceCameraPos, 1));
                uv = WaterUv(mc);
                if (mc.w > SceneDepth(uv)) b = mid; else a = mid;
            }
            float2 edge = smoothstep(0.0, 0.10, uv) * smoothstep(1.0, 0.90, uv);
            return float4(tex2Dlod(_LookOpaque, float4(uv, 0, 0)).rgb, edge.x * edge.y);
        }
    }
    return float4(0, 0, 0, 0);
}

// rel: the point minus the camera. flat: the old water colour. Returns the finished colour, a = how much it replaces see-through blending.
float4 WaterLook(float3 rel, float4 pix, float3 flat, float nightDim, float sky)
{
    float far = length(rel);
    float3 view = rel / far, w = rel + _WorldSpaceCameraPos;
    float3 n = WaterNormal(w.xz, far);
    float day = saturate(1.0 - nightDim);

    // Look through: the bottom, bent by the waves, turning deep blue-green with depth.
    float4 clip = mul(UNITY_MATRIX_VP, float4(w, 1));
    float2 uv = WaterUv(clip), bent = uv + n.xz * 0.30 / (1.0 + far * 0.06);
    float depth = SceneDepth(bent) - clip.w;
    if (depth < 0.0) { bent = uv; depth = SceneDepth(uv) - clip.w; }
    depth = max(depth, 0.0);
    float3 below = tex2Dlod(_LookOpaque, float4(bent, 0, 0)).rgb;
    float3 deep = float3(0.045, 0.165, 0.235) * lerp(float3(0.13, 0.16, 0.30), float3(1, 1, 1), day);
    float3 clear = exp(-depth * float3(0.34, 0.15, 0.115));
    float3 body = below * clear + deep * (1.0 - clear);

    // The mirror: the world where the ray finds it on the screen, else the sky.
    float3 r = reflect(view, n);
    r.y = abs(r.y) + 0.005;
    float3 mirror = LookSky(normalize(r));
    float4 hit = Mirror(rel, normalize(r), 0.4 + 0.6 * CaveHash(float3(pix.xy, 5.0)));
    mirror = lerp(mirror, hit.rgb, hit.a);
    float fres = 0.025 + 0.975 * pow(1.0 - saturate(dot(-view, n)), 4.2);
    float3 c = lerp(body, mirror, fres * 0.92);

    // Glitter under the sun, or under the moon at night.
    float3 sunny = normalize(_SunDir.xyz);
    float sun = pow(saturate(dot(r, sunny)), 420.0) * 5.0 + pow(saturate(dot(r, sunny)), 60.0) * 0.28;
    c += lerp(_SunLight.rgb, _SkyGlow.rgb, _SkyGlow.a) * sun * _SunLight.a;
    float moon = pow(saturate(dot(r, -sunny)), 260.0) * 0.9 * _SkyNight * (1.0 - _CloudMove.w);
    c += float3(0.62, 0.72, 0.95) * moon;

    // A thin bright line where the water meets the shore.
    c += (1.0 - smoothstep(0.0, 0.22, depth)) * 0.10 * day * saturate(1.0 - far / 60.0);
    return float4(lerp(flat, c, sky), sky);
}
