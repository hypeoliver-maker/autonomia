Shader "Autonomia/SkyGradient"
{
    // The sky dome: a big sphere seen from the inside. Plain look: a blend from the horizon colour up to the zenith
    // colour (DayNightCycle changes them through the day). Fancy look (_Look = 1, Look.cginc): also the sun, clouds, sunset light,
    // and at night thousands of stars, the milky way, nebula colours and a round moon. The moon world: black sky with the Earth in it.
    Properties
    {
        _Horizon ("Horizon", Color) = (0.6, 0.78, 0.95, 1)
        _Zenith ("Zenith", Color) = (0.25, 0.5, 0.9, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Front
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "CaveFog.cginc"
            #include "Look.cginc"
            #define ASTEROID_ROCK
            #include "Asteroid.cginc"

            fixed4 _Horizon;
            fixed4 _Zenith;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float up : TEXCOORD0;
                float3 rel : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.rel = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.up = normalize(v.vertex.xyz).y; // object space of a unit sphere: +y is up
                return o;
            }

            float Fbm(float3 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * CaveNoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            // One layer of stars: the sky cut into small cells on a cube, one star in some of them.
            float3 Stars(float3 d, float cells, float share, float size, float salt)
            {
                float3 a = abs(d);
                float2 uv; float face;
                if (a.x >= a.y && a.x >= a.z) { uv = d.yz / a.x; face = d.x > 0 ? 1 : 2; }
                else if (a.y >= a.z) { uv = d.xz / a.y; face = d.y > 0 ? 3 : 4; }
                else { uv = d.xy / a.z; face = d.z > 0 ? 5 : 6; }
                float2 g = uv * cells, id = floor(g);
                float h = CaveHash(float3(id, face * 7.0 + salt));
                if (h > share) return float3(0, 0, 0);
                float2 at = 0.2 + 0.6 * float2(CaveHash(float3(id, face + salt + 31.0)), CaveHash(float3(id, face + salt + 57.0)));
                float bright = CaveHash(float3(id, face + salt + 91.0));
                float r = length(frac(g) - at) / (size * (0.55 + bright * bright * 1.1));
                float tone = CaveHash(float3(id, face + salt + 13.0));
                float3 col = tone < 0.25 ? float3(0.65, 0.78, 1.0) : tone > 0.88 ? float3(1.0, 0.82, 0.60) : float3(1, 1, 1);
                float twinkle = 0.86 + 0.14 * sin(_Time.y * (1.0 + tone * 2.5) + h * 900.0);
                return col * saturate(1.15 - r) * (0.25 + 1.1 * bright * bright) * twinkle;
            }

            // d: direction in the turning star sky
            float3 NightSky(float3 d)
            {
                float3 pole = normalize(float3(0.62, 0.55, -0.35));
                float across = dot(d, pole);
                float cloudy = Fbm(d * 3.1);
                float fine = Fbm(d * 9.0 + 4.0);
                float band = exp(-across * across * 15.0);
                float core = exp(-across * across * 70.0);
                float rift = smoothstep(0.40, 0.62, Fbm(d * 5.3 + 9.0)) * core;
                float3 c = band * (0.25 + 1.1 * cloudy * fine) * float3(0.17, 0.19, 0.31);
                c += core * smoothstep(0.32, 0.72, fine) * float3(0.30, 0.27, 0.33) * (1.0 - 0.75 * rift);
                // Nebula colour: violet, rose and a little blue in wide soft patches.
                float neb = smoothstep(0.42, 0.78, Fbm(d * 1.7 + 21.0));
                c += neb * (0.35 + band) * lerp(float3(0.10, 0.045, 0.15), float3(0.16, 0.05, 0.09), smoothstep(0.35, 0.65, Fbm(d * 2.4 + 40.0)));
                c += Stars(d, 34.0, 0.16, 0.085, 0.0) * 1.25;
                c += Stars(d, 78.0, 0.30, 0.13, 100.0) * 0.8;
                c += Stars(d, 150.0, 0.16 + 0.55 * band, 0.22, 200.0) * 0.42;
                return c;
            }

            float _MoonGrow;   // bigger for a scene behind the title menu, 0 in the game
            // A round moon with seas and craters, always full. cover: 1 on the disc.
            float3 Moon(float3 d, out float cover)
            {
                cover = 0.0;
                if (d.z > -0.9) return float3(0, 0, 0);
                float2 p = d.xy / -d.z / (0.070 * (1.0 + _MoonGrow));
                float r = length(p);
                cover = saturate((1.0 - r) * 22.0);
                float glow = exp(-max(r - 1.0, 0.0) * 1.5) * 0.16 + exp(-max(r - 1.0, 0.0) * 0.35) * 0.05;
                float3 face = float3(0, 0, 0);
                if (r < 1.0)
                {
                    float3 q = float3(p, sqrt(1.0 - r * r));
                    float sea = smoothstep(0.42, 0.60, Fbm(q * 1.6 + 3.0));
                    float rough = Fbm(q * 7.0);
                    float v = lerp(1.02, 0.60, sea) * (0.80 + 0.36 * rough);
                    for (int k = 0; k < 7; k++)
                    {
                        float2 at = float2(CaveHash(float3(k, 3, 5)), CaveHash(float3(k, 8, 1))) * 1.5 - 0.75;
                        float size = 0.05 + 0.12 * CaveHash(float3(k, 2, 9));
                        float e = length(p - at) / size;
                        v *= 1.0 - 0.20 * smoothstep(1.0, 0.7, e);
                        v += 0.16 * exp(-pow((e - 1.0) * 5.0, 2.0));
                    }
                    face = v * lerp(0.78, 1.0, q.z) * float3(1.0, 0.985, 0.95);
                }
                return face * cover + glow * float3(0.75, 0.82, 1.0) * (1.0 - cover);
            }

            // The Earth seen from the moon: a big block in the sky, 16 x 16 pixels of sea, land, ice and cloud.
            float3 Earth(float3 d, out float cover)
            {
                float3 f = normalize(float3(0.36, 0.42, 0.83)), s = normalize(cross(float3(0, 1, 0), f)), u = cross(f, s);
                float z = dot(d, f);
                float2 p = float2(dot(d, s), dot(d, u)) / max(z, 0.001) / 0.26;
                float m = max(abs(p.x), abs(p.y));
                cover = z > 0.0 && m < 1.0 ? 1.0 : 0.0;
                float3 halo = z > 0.0 ? exp(-max(m - 1.0, 0.0) * 3.2) * float3(0.07, 0.17, 0.36) : float3(0, 0, 0);
                if (cover < 0.5) return halo;
                float2 id = floor((p * 0.5 + 0.5) * 16.0);
                float land = CaveNoise(float3(id * 0.27, 4.5)) * 0.7 + CaveNoise(float3(id * 0.61, 9.5)) * 0.3;
                float tint = CaveHash(float3(id, 3.0)) * 0.12 + 0.92;
                float3 c = land > 0.53 ? (land > 0.62 ? float3(0.27, 0.52, 0.24) : float3(0.40, 0.66, 0.32)) : (land > 0.43 ? float3(0.23, 0.52, 0.86) : float3(0.14, 0.38, 0.76));
                if (id.y >= 15.0 || (id.y >= 14.0 && land > 0.45) || id.y < 1.0) c = float3(0.88, 0.94, 0.98);
                if (CaveNoise(float3(id.x * 0.33, id.y * 0.8, 21.0)) > 0.66) c = lerp(c, float3(0.95, 0.97, 1.0), 0.7);
                float2 edge = p * 0.5 + 0.5;
                return c * tint * lerp(0.80, 1.05, saturate(edge.x * 0.4 + edge.y * 0.6));
            }

            float _SkyDeep;
            fixed4 frag(v2f i) : SV_Target
            {
                float t = saturate(i.up * 1.6);
                t = sqrt(t); // reach the zenith colour sooner, so the horizon band is thin
                fixed4 c = lerp(_Horizon, _Zenith, t);
                float3 d = normalize(i.rel);
                if (_MoonWorld > 0.5)
                {
                    float at;
                    float3 e = Earth(d, at);
                    c.rgb = lerp(Stars(d, 34.0, 0.13, 0.07, 0.0) * 1.1 + Stars(d, 78.0, 0.20, 0.10, 100.0) * 0.6 + e, e, at);
                    c.rgb = SkyAsteroid(c.rgb, d, 1.0);
                }
                else if (_Look > 0.5)
                {
                    float3 q = normalize(mul((float3x3)_SkySpin, d));
                    float open = 1.0 - _CloudMove.w;
                    if (_SkyNight > 0.02)
                    {
                        float above = smoothstep(-0.02, 0.22, d.y);
                        float on = smoothstep(0.35, 0.95, _SkyNight) * open;
                        float disc;
                        float3 moon = Moon(q, disc);
                        c.rgb += NightSky(q) * on * above * (1.0 - disc);
                        c.rgb = lerp(c.rgb, moon, disc * saturate(on * 1.3)) + moon * (1.0 - disc) * on;
                    }
                    c.rgb += SkySunGlow(d) * open;
                    if (q.z > 0.5)
                    {
                        // A square sun, like the blocks it shines on, with a bright halo.
                        float2 p = abs(q.xy) / q.z / 0.066;
                        float m = max(p.x, p.y), r = length(p);
                        float up = smoothstep(-0.10, 0.02, _SunDir.y) * open;
                        c.rgb += (exp(-r * 0.55) * 0.45 + exp(-r * 0.14) * 0.10) * lerp(float3(1.0, 0.93, 0.78), _SkyGlow.rgb, _SkyGlow.a) * up;
                        if (m < 1.0) c.rgb = lerp(c.rgb, float3(2.6, 2.35, 1.75), up);
                    }
                    c.rgb = SkyAsteroid(c.rgb, d, 1.0);
                    float4 cl = SkyClouds(d, _CloudsOff > 0.2 ? 5 : 14, CaveHash(float3(i.pos.xy, 3.0)));
                    c.rgb = c.rgb * (1.0 - cl.a) + cl.rgb;
                    c.rgb = SkyAsteroid(c.rgb, d, cl.a * _AsteroidLook.y * 0.45);   // at night it still shines through a cloud
                    c.rgb += (CaveHash(float3(i.pos.xy, 7.0)) - 0.5) / 255.0;
                }
                else c.rgb = SkyAsteroid(c.rgb, d, 1.0);
                if (_Look > 0.5) c.rgb *= 1.0 - _SkyDeep;
                c.rgb = CaveFogSky(c.rgb, i.rel, i.pos.xy);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
