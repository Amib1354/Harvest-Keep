Shader "Harvest/DaySky"
{
    // Sky driven by DayNightCycle.cs: gradient, sun, moon, stars and drifting clouds.
    Properties { _Clouds ("Cloud amount", Range(0,1)) = 0.5 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Clouds;
            CBUFFER_END
            float4 _HarvestSkyTop, _HarvestSkyHorizon, _HarvestSunColor, _HarvestSunDir, _HarvestMoonDir;
            float _HarvestNight;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.dir = v.positionOS.xyz; return o; }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p) { float s = 0.0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * Noise(p); p = p * 2.03 + 17.0; a *= 0.5; } return s; }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                float3 col = lerp(_HarvestSkyHorizon.rgb, _HarvestSkyTop.rgb, pow(h, 0.55));
                col = lerp(col, _HarvestSkyHorizon.rgb * 0.55, smoothstep(0.0, -0.25, d.y));

                float sd = dot(d, normalize(_HarvestSunDir.xyz + float3(0, 0.0001, 0)));
                float day = 1.0 - _HarvestNight;
                col += _HarvestSunColor.rgb * (smoothstep(0.9991, 0.9996, sd) * 4.0 + pow(saturate(sd), 90.0) * 0.35 + pow(saturate(sd), 8.0) * 0.12) * day;

                // Stars: one random point per cell on a cube-ish projection.
                float3 a = abs(d);
                float2 uv = a.y > a.x && a.y > a.z ? d.xz / a.y : (a.x > a.z ? d.zy / a.x + 7.0 : d.xy / a.z + 13.0);
                uv *= 46.0;
                float2 cell = floor(uv);
                float r = Hash(cell);
                float2 centre = 0.25 + 0.5 * float2(Hash(cell + 3.1), Hash(cell + 9.7));
                float star = step(0.90, r) * smoothstep(0.10, 0.0, length(frac(uv) - centre));
                star *= 0.65 + 0.35 * sin(_Time.y * (1.0 + r * 4.0) + r * 60.0);
                col += star * _HarvestNight * smoothstep(0.0, 0.25, d.y) * 1.4;

                float3 moonDir = normalize(_HarvestMoonDir.xyz + float3(0, 0.0001, 0));
                float md = dot(d, moonDir);
                float disc = smoothstep(0.9984, 0.9988, md);
                float craters = 0.82 + 0.18 * Noise(d.xy * 60.0 + d.z * 40.0);
                col = lerp(col, float3(0.95, 0.97, 1.0) * craters, disc * _HarvestNight);
                col += float3(0.45, 0.55, 0.8) * pow(saturate(md), 200.0) * 0.35 * _HarvestNight;

                if (d.y > 0.02)
                {
                    float2 q = d.xz / (d.y + 0.18) * 1.1 + _Time.y * float2(0.010, 0.004);
                    float c = Fbm(q);
                    float cover = smoothstep(1.0 - _Clouds * 0.95, 1.12 - _Clouds * 0.6, c + 0.22) * smoothstep(0.02, 0.22, d.y);
                    float3 bright = lerp(_HarvestSkyHorizon.rgb, float3(1, 1, 1), 0.55 * day) + _HarvestSunColor.rgb * pow(saturate(sd), 6.0) * 0.4 * day;
                    float3 dark = lerp(_HarvestSkyTop.rgb, _HarvestSkyHorizon.rgb, 0.6);
                    col = lerp(col, lerp(bright, dark, saturate(Fbm(q + 0.12) * 0.9)), cover * 0.85);
                }
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
