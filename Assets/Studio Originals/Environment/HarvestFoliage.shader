Shader "Harvest/Foliage"
{
    // One shader for flowers, trees, grass, rocks and ground.
    // Vertex colour RGB = colour, vertex colour A = how far the wind moves it, UV.x = night glow.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Wind ("Wind strength", Range(0,2)) = 1
        _FlipBack ("Light back faces separately", Range(0,1)) = 1
        _Translucency ("Light through leaves", Range(0,1)) = 0.35
        _Glow ("Night glow", Range(0,4)) = 1.6
        _Wilt ("Wilt (set by PlantHealth)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Wind, _FlipBack, _Translucency, _Glow, _Wilt;
        CBUFFER_END

        float3 HarvestPosition(float3 positionOS, float sway)
        {
            float3 ws = TransformObjectToWorld(positionOS);
            float t = _Time.y;
            float phase = dot(ws.xz, float2(0.35, 0.22));
            float gust = sin(t * 1.1 + phase) + 0.5 * sin(t * 2.3 + phase * 2.1);
            float flutter = sin(t * 5.3 + dot(ws, float3(3.1, 2.3, 4.7)));
            float amount = sway * _Wind;
            ws.xz += float2(0.85, 0.52) * (gust * 0.13 + flutter * 0.025) * amount;
            ws.y += (flutter * 0.018 - abs(gust) * 0.03) * amount;
            // A sick plant sags: the parts that move most in the wind droop the most.
            ws.y -= _Wilt * sway * 0.55;
            return ws;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _HarvestNight;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2; float fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = HarvestPosition(v.positionOS.xyz, v.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = float4(pow(abs(v.color.rgb), 2.2), v.uv.x);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 albedo = i.color.rgb * _Tint.rgb;
                float grey = dot(albedo, float3(0.3, 0.6, 0.1));
                albedo = lerp(albedo, grey * float3(1.15, 0.85, 0.45), _Wilt * 0.8);

                float3 n = normalize(i.normalWS);
                n *= (front || _FlipBack < 0.5) ? 1.0 : -1.0;
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                float shadow = sun.shadowAttenuation * sun.distanceAttenuation;
                float ndl = dot(n, sun.direction);
                float lit = saturate((ndl + 0.25) / 1.25);
                float through = saturate(-ndl) * _Translucency;
                float3 light = sun.color * (lit + through) * shadow + max(SampleSH(n), 0.0);
                float3 col = albedo * light;
                col += albedo * i.color.a * _HarvestNight * _Glow * (1.0 - _Wilt);
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = HarvestPosition(v.positionOS.xyz, v.color.a);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                n *= dot(n, _LightDirection) < 0.0 ? -1.0 : 1.0;
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformWorldToHClip(HarvestPosition(v.positionOS.xyz, v.color.a));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(HarvestPosition(v.positionOS.xyz, v.color.a));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
}
