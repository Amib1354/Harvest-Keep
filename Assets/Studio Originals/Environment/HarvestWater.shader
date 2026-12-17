Shader "Harvest/PondWater"
{
    // Pond surface. UV.x runs from 0 in the middle of the pond to 1 at the shore.
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.24,0.62,0.58,0.45)
        _Deep ("Deep colour", Color) = (0.03,0.22,0.30,0.90)
        _Foam ("Foam colour", Color) = (0.90,0.97,0.95,1)
        _Ripple ("Ripple size", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Shallow, _Deep, _Foam;
                float _Ripple;
            CBUFFER_END
            float4 _HarvestSkyTop, _HarvestSkyHorizon;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Slope of one travelling wave.
            float2 Wave(float2 p, float2 dir, float freq, float speed)
            {
                return dir * cos(dot(p, dir) * freq + _Time.y * speed);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float2 slope = Wave(p, float2(0.80, 0.60), 3.1, 1.1) + Wave(p, float2(-0.55, 0.84), 4.7, 1.5) * 0.7
                             + Wave(p, float2(0.26, -0.97), 8.3, 2.2) * 0.45 + Wave(p, float2(-0.95, -0.31), 13.1, 2.9) * 0.25;
                float3 n = normalize(float3(slope.x * _Ripple * 0.16, 1.0, slope.y * _Ripple * 0.16));
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.55, 1.0, sun.shadowAttenuation);

                float shore = saturate(i.uv.x);
                float4 body = lerp(_Deep, _Shallow, smoothstep(0.45, 0.98, shore));
                float3 light = sun.color * saturate(sun.direction.y * 0.8 + 0.2) * shadow + max(SampleSH(n), 0.0);
                float3 col = body.rgb * light;

                float fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, view)), 5.0);
                float3 r = reflect(-view, n);
                float3 sky = lerp(_HarvestSkyHorizon.rgb, _HarvestSkyTop.rgb, saturate(r.y));
                col = lerp(col, sky, saturate(fresnel));
                float glint = pow(saturate(dot(r, sun.direction)), 420.0);
                col += sun.color * glint * 3.0 * sun.shadowAttenuation;

                float wobble = sin(p.x * 5.0 + _Time.y * 0.9) * sin(p.y * 4.3 - _Time.y * 0.7) * 0.02;
                float foam = smoothstep(0.915, 0.95, shore + wobble) * (1.0 - smoothstep(0.95, 1.0, shore + wobble));
                col = lerp(col, _Foam.rgb * light, foam * 0.55);
                float alpha = saturate(lerp(body.a, 1.0, fresnel) + glint + foam * 0.3);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
