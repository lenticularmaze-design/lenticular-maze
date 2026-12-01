// A boat's wake: a ribbon of foam laid along the water where the boat has just been (see
// WakeTrail). Across it (UV.x, -1..1) and along it by age (UV.y: 0 at the stern .. 1 where it has
// gone): bright lines of foam down its two spreading edges, churned white water close behind the
// stern, all broken up by moving foam and fading as it ages and spreads. Lives in Resources so it
// is always in builds.
Shader "Lenticular/Wake"
{
    Properties
    {
        _Color ("Foam", Color) = (0.93, 0.97, 1, 1)
        _Strength ("Strength", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Wake"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 strength : TEXCOORD1;   // x: this boat's wake strength
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                float strength : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.world = p.xz;
                o.strength = v.strength.x;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float x = abs(i.uv.x), age = saturate(i.uv.y);
                float t = _Time.y;
                // Moving foam: blotches that drift and churn (on the water, so they stay put as the boat goes).
                float2 w = i.world;
                float n = Noise(w * 1.3 + float2(t * 0.35, -t * 0.22)) * 0.6 + Noise(w * 3.1 - float2(t * 0.6, t * 0.4)) * 0.4;
                // The two edges: lines of foam that thin and break up as they spread.
                float edge = exp(-pow((1.0 - x) * (5.0 + age * 3.0), 2.0)) * (0.55 + 0.6 * n);
                // The churn right behind the stern: white water across the middle, fading fast.
                float churn = (1.0 - smoothstep(0.0, 0.35, age)) * (1.0 - smoothstep(0.3, 0.95, x)) * (0.6 + 0.6 * n);
                // A wash of paler water between, broken into patches.
                float wash = (1.0 - x) * 0.22 * smoothstep(0.35, 0.75, n);
                float foam = saturate(edge + churn + wash);
                float fade = smoothstep(0.0, 0.04, age) * pow(1.0 - age, 1.6);
                return half4(_Color.rgb, foam * fade * i.strength * _Strength);
            }
            ENDHLSL
        }
    }
}
