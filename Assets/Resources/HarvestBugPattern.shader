Shader "Harvest/BugPattern"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,0.38,0.055,1)
        _Kind ("Kind", Float) = 2
        _Center ("Center", Vector) = (0,0,0,0)
        _Extents ("Extents", Vector) = (1,1,1,0)
        _AxisU ("Across", Vector) = (1,0,0,0)
        _AxisV ("Along", Vector) = (0,0,1,0)
        _AxisUp ("Up", Vector) = (0,1,0,0)
        _Phase ("Phase", Float) = 0
        _Walk ("Walk", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Tint, _Center, _Extents, _AxisU, _AxisV, _AxisUp;
            float _Kind, _Phase, _Walk;
            float4 _HarvestLight; // set by DayNightCycle; alpha 0 means no day cycle in this scene
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 q : TEXCOORD0; float3 normal : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                float3 p = v.vertex.xyz - _Center.xyz;
                float3 n = p / max(_Extents.xyz, 0.00001);
                float u = dot(n, _AxisU.xyz);
                float w = dot(n, _AxisV.xyz);
                float h = dot(n, _AxisUp.xyz);
                o.q = float3(u,w,h);
                if (_Kind > 1.5 && _Kind < 2.5)
                {
                    float hinge = smoothstep(0.10, 0.32, abs(u));
                    float flap = lerp(0.95, sin(_Time.y * 11.5 + _Phase) * 0.55, _Walk); // wings fold up when resting
                    float span = dot(p, _AxisU.xyz);
                    v.vertex.xyz += _AxisUp.xyz * abs(span) * flap * hinge;
                    v.vertex.xyz -= _AxisU.xyz * span * (1.0 - cos(flap)) * hinge;
                }
                else if (_Kind > 4.5 && _Kind < 5.5)
                {
                    // Spider: eight legs, alternating-tripod gait. Each leg is a sector of the
                    // body outline; neighbours move in opposite phase, tips lift then swing.
                    float r = length(float2(u, w));
                    float tip = smoothstep(0.38, 0.95, r) * (1.0 - smoothstep(-0.15, 0.45, h));
                    float sector = floor((atan2(w, u) + 3.14159) / 0.785398);
                    float legPhase = _Time.y * (5.0 + 9.0 * _Walk) + fmod(sector, 2.0) * 3.14159 + _Phase;
                    float lift = max(0.0, sin(legPhase));
                    float swing = cos(legPhase);
                    float gain = 0.18 + 0.82 * _Walk;
                    float width = max(dot(abs(_AxisU.xyz), _Extents.xyz), dot(abs(_AxisV.xyz), _Extents.xyz));
                    float2 tangent = normalize(float2(-w, u) + float2(0.00001, 0.0));
                    v.vertex.xyz += _AxisUp.xyz * lift * 0.30 * width * tip * gain;
                    v.vertex.xyz += (_AxisU.xyz * tangent.x + _AxisV.xyz * tangent.y) * swing * 0.16 * width * tip * gain;
                }
                else if (_Kind > 2.5 && _Kind < 5.5)
                {
                    float stride = sin(_Time.y * 16.0 + w * 12.0 + (u < 0 ? 3.14159 : 0));
                    float legs = smoothstep(0.30, 0.80, abs(u)) * (1.0 - smoothstep(-0.5, 0.1, h));
                    float width = dot(abs(_AxisU.xyz), _Extents.xyz);
                    v.vertex.xyz += (_AxisUp.xyz * 0.055 + _AxisV.xyz * stride * 0.035)
                        * stride * legs * width;
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float spot(float2 p, float2 center, float radius)
            {
                float d = length(p - center);
                return 1.0 - smoothstep(radius - 0.025, radius + 0.025, d);
            }
            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                float u = abs(i.q.x), v = i.q.y;
                float3 ink = float3(0.025,0.018,0.032);
                float3 col = _Tint.rgb;
                if (_Kind > 1.5 && _Kind < 2.5)
                {
                    float body = 1.0 - smoothstep(0.09,0.17,u);
                    float edge = smoothstep(0.78,0.98,u);
                    float vein = pow(abs(sin(atan2(v + 0.15, u + 0.12) * 15.0)), 22.0);
                    col = lerp(col * (0.75 + 0.25 * u), ink, max(body, max(edge * 0.85, vein * 0.55)));
                    float dots = spot(float2(u,v),float2(0.82,0.48),0.065)
                               + spot(float2(u,v),float2(0.72,-0.50),0.06)
                               + spot(float2(u,v),float2(0.91,-0.05),0.05);
                    col = lerp(col, float3(1,0.82,0.48), saturate(dots));
                }
                else if (_Kind > 3.5 && _Kind < 4.5)
                {
                    float2 p = float2(u,v);
                    float dots = spot(p,float2(0.36,0.35),0.17)
                               + spot(p,float2(0.70,-0.05),0.16)
                               + spot(p,float2(0.32,-0.50),0.18);
                    float seam = 1.0 - smoothstep(0.025,0.065,u);
                    float head = smoothstep(0.60,0.75,v);
                    float underside = 1.0 - smoothstep(-0.65,-0.30,i.q.z);
                    col = lerp(col, ink, saturate(max(max(max(dots,seam),head),underside)));
                }
                else col *= 0.72 + 0.28 * saturate(i.q.z * 0.5 + 0.5);
                float3 normal = normalize(i.normal) * (facing >= 0 ? 1 : -1);
                float light = 0.48 + 0.52 * saturate(dot(normal,normalize(float3(0.35,0.85,0.4))));
                col *= light * lerp(float3(1,1,1), _HarvestLight.rgb, _HarvestLight.a);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
