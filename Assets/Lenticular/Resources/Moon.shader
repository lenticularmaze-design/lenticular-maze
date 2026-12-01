// The full moon over the Vampiric castle (a sphere, far off), and the soft halo round it (a
// bigger sphere with a steeper falloff). The night's haze would swallow an ordinary lit moon at
// that distance, so this one ignores fog and lighting: it is simply added to the sky, brightest
// in the middle and fading to its edge, with a few dark seas. Whatever stands or flies in front
// of it (peaks, towers, bats) still hides it. Lives in Resources so it is always in builds.
Shader "Lenticular/Moon"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.95, 0.85, 1)
        _Power ("Edge falloff", Float) = 0.4
        _Seas ("Dark seas", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Moon"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Power;
                float _Seas;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 spot : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                o.spot = normalize(v.positionOS.xyz);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float glow = pow(facing, _Power);
                // The seas: a few broad dark patches, fixed on the moon's face.
                float3 p = i.spot * 3.1;
                float patch = sin(p.x * 1.7 + sin(p.y * 2.3) * 1.3) * sin(p.y * 1.9 + sin(p.z * 2.1) * 1.1) + 0.5 * sin(p.z * 2.7 + p.x * 1.3);
                float seas = smoothstep(0.1, 0.7, patch) * _Seas;
                return half4(_Color.rgb * glow * (1.0 - seas), 1.0);
            }
            ENDHLSL
        }
    }
}
