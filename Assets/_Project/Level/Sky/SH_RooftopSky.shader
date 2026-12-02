// Rooftops sky: a stylised, flat-shaded sky to match the greybox city.
//  - slate-blue zenith fading to a pale, slightly warm haze at the horizon;
//  - a warm sun and glow (direction set from the scene's sun by Tools > Level > Apply Rooftop Sky);
//  - stepped, flat-shaded clouds drifting slowly;
//  - three layers of blocky city silhouettes on the horizon, hazier with distance, so the skyline carries on
//    past the playable blocks. The fog colour is set to the far haze so real buildings melt into it.
Shader "Showrunner/RooftopSky"
{
    Properties
    {
        [Header(Sky)]
        _ZenithColor ("Zenith", Color) = (0.30, 0.42, 0.60, 1)
        _MidColor ("Mid sky", Color) = (0.56, 0.67, 0.80, 1)
        _HorizonColor ("Horizon haze", Color) = (0.86, 0.85, 0.82, 1)
        _GroundColor ("Below horizon", Color) = (0.47, 0.50, 0.56, 1)

        [Header(Sun)]
        _SunDirection ("Sun direction (towards the sun)", Vector) = (0.33, 0.77, -0.55, 0)
        _SunColor ("Sun", Color) = (1.0, 0.95, 0.86, 1)
        _GlowColor ("Sun glow", Color) = (1.0, 0.80, 0.52, 1)
        _SunSize ("Sun size", Range(0.005, 0.1)) = 0.028
        _GlowStrength ("Glow strength", Range(0, 1)) = 0.3

        [Header(Clouds)]
        _CloudLit ("Cloud lit", Color) = (0.97, 0.95, 0.92, 1)
        _CloudShade ("Cloud shade", Color) = (0.68, 0.73, 0.80, 1)
        _CloudCover ("Cover", Range(0, 1)) = 0.45
        _CloudScale ("Scale", Float) = 0.9
        _CloudSpeed ("Drift speed", Float) = 0.004
        _CloudSteps ("Shading steps", Range(1, 6)) = 3

        [Header(Skyline)]
        _SkylineNear ("Near skyline", Color) = (0.50, 0.54, 0.61, 1)
        _SkylineFar ("Far skyline", Color) = (0.70, 0.74, 0.80, 1)
        _SkylineHeight ("Skyline height", Range(0, 0.25)) = 0.085
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _MidColor, _HorizonColor, _GroundColor;
                float4 _SunDirection;
                half4 _SunColor, _GlowColor;
                half _SunSize, _GlowStrength;
                half4 _CloudLit, _CloudShade;
                half _CloudCover, _CloudScale, _CloudSpeed, _CloudSteps;
                half4 _SkylineNear, _SkylineFar;
                half _SkylineHeight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;
                return o;
            }

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash2(i), b = Hash2(i + float2(1, 0)), c = Hash2(i + float2(0, 1)), d = Hash2(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            // Height (as elevation, sin of the angle) of a row of blocky buildings at azimuth a (0..1).
            float Skyline(float a, float cells, float seed, float tall)
            {
                float x = a * cells;
                float cell = floor(x), f = frac(x);
                float r = Hash(cell + seed);
                float width = 0.55 + 0.4 * Hash(cell * 1.7 + seed);          // gaps between buildings
                float h = (0.25 + 0.75 * r * r) * tall;
                if (Hash(cell * 3.1 + seed) > 0.9) h *= 1.7;                   // the odd tower
                float stepped = (f > 0.3 && f < width - 0.15 && r > 0.6) ? h * 1.15 : h;   // a raised middle on some
                float mast = (abs(f - width * 0.5) < 0.025 && Hash(cell * 5.3 + seed) > 0.75) ? h * 1.35 : 0.0;
                return f < width ? max(stepped, mast) : h * 0.15;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;

                // Gradient.
                half3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.22, h));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.18, 0.85, h));

                // Sun and its warm glow, stronger near the horizon on the sun's side.
                float3 sunDir = normalize(_SunDirection.xyz);
                float sd = dot(dir, sunDir);
                half glow = pow(saturate(sd), 6.0) * _GlowStrength + pow(saturate(sd * 0.5 + 0.5), 3.0) * (1.0 - saturate(h * 4.0)) * 0.25 * _GlowStrength;
                col = saturate(col + _GlowColor.rgb * saturate(glow) * 0.55);   // brightens rather than greys the blue

                // Clouds: a flat layer projected onto a dome, stepped shading for a flat-shaded look.
                if (h > 0.0)
                {
                    float2 uv = dir.xz / (h + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = Fbm(uv);
                    float cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.12, n);
                    float lit = saturate((Fbm(uv + sunDir.xz * 0.08) - n) * 6.0 + 0.55);
                    lit = floor(lit * _CloudSteps + 0.5) / _CloudSteps;
                    half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, lit);
                    cloud = lerp(cloud, _GlowColor.rgb, saturate(glow) * 0.5);
                    float fade = smoothstep(0.02, 0.2, h);                       // thin out towards the horizon
                    col = lerp(col, cloud, cover * fade * 0.9);
                }

                // Sun disc on top of the clouds' gaps.
                half disc = smoothstep(cos(_SunSize), cos(_SunSize * 0.7), sd);
                col = lerp(col, _SunColor.rgb, disc);

                // Skyline: three rows, the furthest palest.
                float a = atan2(dir.x, dir.z) / 6.2831853 + 0.5;
                float far = Skyline(a, 260.0, 3.0, _SkylineHeight * 0.55);
                float mid = Skyline(a + 0.37, 170.0, 11.0, _SkylineHeight * 0.8);
                float near = Skyline(a + 0.71, 110.0, 23.0, _SkylineHeight);
                half3 farCol = lerp(_SkylineFar.rgb, _HorizonColor.rgb, 0.35);
                half3 midCol = lerp(_SkylineNear.rgb, _SkylineFar.rgb, 0.5);
                if (h < far) col = farCol;
                if (h < mid) col = midCol;
                if (h < near) col = _SkylineNear.rgb;

                // Below the skyline's base: hazy ground.
                if (h < 0.0) col = lerp(_SkylineNear.rgb, _GroundColor.rgb, saturate(-h * 6.0));

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
